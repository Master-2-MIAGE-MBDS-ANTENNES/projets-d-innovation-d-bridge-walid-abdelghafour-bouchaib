
import base64
import logging
import time
from contextlib import asynccontextmanager
from typing import Optional

from fastapi import FastAPI, File, UploadFile, Query, HTTPException
from fastapi.middleware.cors import CORSMiddleware
from fastapi.responses import JSONResponse

from . import config
from . import preprocessing
from .models import yolo_detector, load_all_models, get_gpu_info
from .stenosis import analyze_stenosis_from_analysis_result, compute_stenosis_for_mask, _decode_mask
from .recommender import generate_recommendation, PatientContext
from .schemas import (
    DetectionResponse,
    Detection,
    SegmentationResponse,
    AnalysisResponse,
    HealthResponse,
    ModelStatus,
    ErrorResponse,
    BoundingBox,
    Point,
    ImageSize,
    StenosisRequest,
    StenosisResponse,
    CarotidStenosisSchema,
    RecommendationRequest,
    RecommendationResponse,
)

logging.basicConfig(
    level=logging.INFO,
    format="%(asctime)s - %(name)s - %(levelname)s - %(message)s",
)
logger = logging.getLogger("deepbridge-api")

@asynccontextmanager
async def lifespan(app: FastAPI):
    logger.info("=" * 60)
    logger.info("Démarrage de l'API DeepBridge (Phase 3 - YOLOv8-Seg)...")
    logger.info("=" * 60)

    results = load_all_models()

    for model_name, success in results.items():
        status = "✅ chargé" if success else "❌ échec"
        logger.info(f"  Modèle {model_name}: {status}")

    gpu_available, gpu_name = get_gpu_info()
    if gpu_available:
        logger.info(f"  GPU disponible: {gpu_name}")
    else:
        logger.info("  GPU: non disponible (mode CPU)")

    logger.info("=" * 60)
    logger.info(f"API prête sur http://{config.API_HOST}:{config.API_PORT}")
    logger.info(f"Documentation Swagger: http://localhost:{config.API_PORT}/docs")
    logger.info("=" * 60)

    yield

    logger.info("Arrêt de l'API DeepBridge.")

app = FastAPI(
    title=config.API_TITLE,
    description=config.API_DESCRIPTION,
    version=config.API_VERSION,
    lifespan=lifespan,
)

app.add_middleware(
    CORSMiddleware,
    allow_origins=["*"],
    allow_credentials=True,
    allow_methods=["*"],
    allow_headers=["*"],
)

async def _read_image(file: UploadFile):
    file_bytes = await file.read()
    filename = file.filename or "unknown"

    input_format = preprocessing.detect_input_format(file_bytes, filename)

    if input_format == "dicom":
        image = preprocessing.dicom_bytes_to_image(file_bytes)
        if image is None:
            raise HTTPException(
                status_code=400,
                detail="Impossible de lire le fichier DICOM."
            )
    else:
        image = preprocessing.image_bytes_to_numpy(file_bytes)
        if image is None:
            raise HTTPException(
                status_code=400,
                detail="Impossible de lire l'image."
            )

    return image

@app.post(
    "/api/analyze",
    response_model=AnalysisResponse,
    responses={400: {"model": ErrorResponse}, 503: {"model": ErrorResponse}},
    summary="Analyse complète (Détection + Segmentation unifiée)",
    description="Exécute la détection et la segmentation en une seule passe via YOLOv8-Seg.",
)
async def analyze_carotids(
    file: UploadFile = File(..., description="Image à analyser (DICOM, PNG, JPEG, BMP)"),
    confidence: float = Query(
        0.25,
        ge=0.01,
        le=1.0,
        description="Seuil de confiance pour la détection"
    ),
):
    if not yolo_detector.loaded:
        raise HTTPException(
            status_code=503,
            detail="Le modèle YOLOv8-Seg n'est pas chargé. Vérifiez les logs du serveur."
        )

    start_time = time.time()
    image = await _read_image(file)
    
    result = yolo_detector.detect_and_segment(image, confidence_threshold=confidence)

    mask_b64 = base64.b64encode(result["segmentation"]["mask_bytes"]).decode("utf-8")
    
    segmentation_response = SegmentationResponse(
        success=True,
        mask_base64=mask_b64,
        mask_size=ImageSize(**result["segmentation"]["mask_size"]),
        carotid_area_pixels=result["segmentation"]["carotid_area_pixels"],
        carotid_area_percentage=result["segmentation"]["carotid_area_percentage"],
        processing_time_ms=result["processing_time_ms"],
    )

    detections = [
        Detection(
            class_name=d["class_name"],
            class_id=d["class_id"],
            confidence=d["confidence"],
            bbox=BoundingBox(**d["bbox"]),
            center=Point(**d["center"]),
        )
        for d in result["detections"]
    ]

    total_time = (time.time() - start_time) * 1000

    return AnalysisResponse(
        success=True,
        detections=detections,
        num_detections=result["num_detections"],
        segmentation=segmentation_response,
        image_size=ImageSize(**result["image_size"]),
        total_processing_time_ms=round(total_time, 1),
    )

@app.post(
    "/api/stenosis",
    response_model=StenosisResponse,
    responses={400: {"model": ErrorResponse}},
    summary="Calcul des scores de sténose NASCET et ECST",
    description=(
        "À partir du masque de segmentation YOLOv8-Seg et des bounding boxes, "
        "calcule les scores NASCET et ECST pour chaque carotide. "
        "Le pixel_spacing DICOM permet la conversion en millimètres réels."
    ),
)
async def compute_stenosis(request: StenosisRequest):
    start_time = time.time()

    import numpy as np
    mask = _decode_mask(request.mask_base64)
    if mask is None:
        raise HTTPException(status_code=400, detail="Masque de segmentation invalide ou illisible.")

    right_carotid = None
    left_carotid  = None

    if request.detections:
        for det in request.detections:
            class_name = det.class_name.lower()
            bbox_dict = {
                "x1": det.bbox.x1, "y1": det.bbox.y1,
                "x2": det.bbox.x2, "y2": det.bbox.y2,
            }
            if "droit" in class_name or "right" in class_name:
                side = "droite"
            elif "gauche" in class_name or "left" in class_name:
                side = "gauche"
            else:
                side = "indéterminée"

            result = compute_stenosis_for_mask(mask, bbox_dict, request.pixel_spacing, side)

            if side == "droite" and right_carotid is None:
                right_carotid = result
            elif side == "gauche" and left_carotid is None:
                left_carotid = result
            elif right_carotid is None:
                right_carotid = result
            elif left_carotid is None:
                left_carotid = result
    else:
        result = compute_stenosis_for_mask(mask, None, request.pixel_spacing, "indéterminée")
        right_carotid = result

    scores = []
    if right_carotid:
        scores.append(right_carotid.nascet_percent)
    if left_carotid:
        scores.append(left_carotid.nascet_percent)
    combined = round(float(np.mean(scores)), 1) if scores else 0.0

    def _to_schema(r) -> Optional[CarotidStenosisSchema]:
        if r is None:
            return None
        return CarotidStenosisSchema(
            side=r.side,
            nascet_percent=r.nascet_percent,
            ecst_percent=r.ecst_percent,
            severity=r.severity,
            residual_lumen_mm=r.residual_lumen_mm,
            reference_diameter_mm=r.reference_diameter_mm,
            bulb_diameter_mm=r.bulb_diameter_mm,
            stenosed_area_pixels=r.stenosed_area_pixels,
            confidence=r.confidence,
            notes=r.notes,
        )

    total_time = (time.time() - start_time) * 1000

    return StenosisResponse(
        success=True,
        right_carotid=_to_schema(right_carotid),
        left_carotid=_to_schema(left_carotid),
        combined_involvement_percent=combined,
        processing_time_ms=round(total_time, 1),
    )

@app.post(
    "/api/recommend",
    response_model=RecommendationResponse,
    responses={400: {"model": ErrorResponse}},
    summary="Recommandation thérapeutique (chirurgie vs traitement médical)",
    description=(
        "Croise les résultats de sténose (NASCET/ECST) avec le contexte clinique du patient "
        "pour générer une recommandation thérapeutique argumentée basée sur les guidelines "
        "ESC/ESVS 2023 et AHA/ASA 2021."
    ),
)
async def recommend_therapy(request: RecommendationRequest):
    from .stenosis import StenosisAnalysisResult, CarotidStenosisResult

    def _schema_to_dataclass(schema) -> Optional[CarotidStenosisResult]:
        if schema is None:
            return None
        return CarotidStenosisResult(
            side=schema.side,
            nascet_percent=schema.nascet_percent,
            ecst_percent=schema.ecst_percent,
            severity=schema.severity,
            residual_lumen_mm=schema.residual_lumen_mm,
            reference_diameter_mm=schema.reference_diameter_mm,
            bulb_diameter_mm=schema.bulb_diameter_mm,
            stenosed_area_pixels=schema.stenosed_area_pixels,
            confidence=schema.confidence,
            notes=schema.notes,
        )

    stenosis_result = StenosisAnalysisResult(
        right_carotid=_schema_to_dataclass(request.stenosis.right_carotid),
        left_carotid=_schema_to_dataclass(request.stenosis.left_carotid),
        combined_involvement_percent=request.stenosis.combined_involvement_percent,
        processing_time_ms=request.stenosis.processing_time_ms,
    )

    ctx_schema = request.patient_context
    ctx = PatientContext(
        age=ctx_schema.age,
        sex=ctx_schema.sex,
        symptomatic=ctx_schema.symptomatic,
        recent_tia=ctx_schema.recent_tia,
        recent_stroke=ctx_schema.recent_stroke,
        amaurosis_fugax=ctx_schema.amaurosis_fugax,
        hypertension=ctx_schema.hypertension,
        diabetes=ctx_schema.diabetes,
        smoking=ctx_schema.smoking,
        dyslipidemia=ctx_schema.dyslipidemia,
        coronary_disease=ctx_schema.coronary_disease,
        heart_failure=ctx_schema.heart_failure,
        renal_insufficiency=ctx_schema.renal_insufficiency,
        contralateral_occlusion=ctx_schema.contralateral_occlusion,
        surgical_risk_score=ctx_schema.surgical_risk_score,
        patient_id=ctx_schema.patient_id,
        patient_name=ctx_schema.patient_name,
    )

    rec = generate_recommendation(stenosis_result, ctx)

    return RecommendationResponse(
        success=True,
        surgery_recommended=rec.surgery_recommended,
        recommendation_label=rec.recommendation_label,
        urgency=rec.urgency,
        procedure=rec.procedure,
        success_rate_percent=rec.success_rate_percent,
        complication_risk_percent=rec.complication_risk_percent,
        stroke_risk_medical_5y=rec.stroke_risk_medical_5y,
        arguments_for=rec.arguments_for,
        arguments_against=rec.arguments_against,
        justification=rec.justification,
        right_stenosis_text=rec.right_stenosis_text,
        left_stenosis_text=rec.left_stenosis_text,
        combined_involvement_percent=rec.combined_involvement_percent,
        guidelines_reference=rec.guidelines_reference,
        confidence_level=rec.confidence_level,
        recommend_multidisciplinary=rec.recommend_multidisciplinary,
    )

@app.get(
    "/api/health",
    response_model=HealthResponse,
    summary="État du serveur",
    description="Vérifie le statut du serveur, des modèles chargés, et la disponibilité GPU.",
)
async def health_check():
    gpu_available, gpu_name = get_gpu_info()

    models = [
        ModelStatus(
            name="YOLOv8-Seg Carotid Model",
            loaded=yolo_detector.loaded,
            path=yolo_detector.model_path,
            type="YOLOv8 (detection + segmentation)",
        )
    ]

    return HealthResponse(
        status="healthy" if yolo_detector.loaded else "degraded",
        models=models,
        gpu_available=gpu_available,
        gpu_name=gpu_name,
    )

if __name__ == "__main__":
    import uvicorn
    uvicorn.run(
        "api_server.main:app",
        host=config.API_HOST,
        port=config.API_PORT,
        reload=True,
    )
