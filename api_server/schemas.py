
from typing import List, Optional
from pydantic import BaseModel, Field

class BoundingBox(BaseModel):
    x1: float = Field(..., description="Coordonnée x du coin supérieur gauche")
    y1: float = Field(..., description="Coordonnée y du coin supérieur gauche")
    x2: float = Field(..., description="Coordonnée x du coin inférieur droit")
    y2: float = Field(..., description="Coordonnée y du coin inférieur droit")

class Point(BaseModel):
    x: float
    y: float

class Detection(BaseModel):
    class_name: str = Field(..., description="Nom de la classe détectée (ex: 'carotide gauche')")
    class_id: int = Field(..., description="ID numérique de la classe")
    confidence: float = Field(..., ge=0, le=1, description="Score de confiance [0-1]")
    bbox: BoundingBox = Field(..., description="Bounding box de la détection")
    center: Point = Field(..., description="Centre de la bounding box")

class ImageSize(BaseModel):
    width: int
    height: int

class DetectionResponse(BaseModel):
    success: bool = True
    detections: List[Detection] = Field(default_factory=list)
    num_detections: int = Field(..., description="Nombre de carotides détectées")
    image_size: ImageSize
    confidence_threshold_used: float = Field(..., description="Seuil de confiance utilisé")
    processing_time_ms: float = Field(..., description="Temps de traitement en millisecondes")

class SegmentationResponse(BaseModel):
    success: bool = True
    mask_base64: str = Field(..., description="Masque de segmentation encodé en base64 (PNG)")
    mask_size: ImageSize = Field(..., description="Dimensions du masque")
    carotid_area_pixels: int = Field(..., description="Surface des carotides en pixels")
    carotid_area_percentage: float = Field(..., description="Pourcentage de l'image occupé par les carotides")
    processing_time_ms: float = Field(..., description="Temps de traitement en millisecondes")

class AnalysisResponse(BaseModel):
    success: bool = True
    detections: List[Detection] = Field(default_factory=list)
    num_detections: int = Field(0, description="Nombre de carotides détectées")
    segmentation: Optional[SegmentationResponse] = None
    image_size: ImageSize
    total_processing_time_ms: float = Field(..., description="Temps total de traitement")

class CarotidStenosisSchema(BaseModel):
    side: str = Field(..., description="'droite' | 'gauche' | 'indéterminée'")
    nascet_percent: float = Field(..., description="Score NASCET [0-100]")
    ecst_percent: float = Field(..., description="Score ECST [0-100]")
    severity: str = Field(..., description="légère | modérée | sévère | occlusion")
    residual_lumen_mm: float = Field(..., description="Diamètre lumière résiduelle (mm)")
    reference_diameter_mm: float = Field(..., description="Diamètre de référence distal (mm)")
    bulb_diameter_mm: float = Field(..., description="Diamètre du bulbe carotidien (mm)")
    stenosed_area_pixels: int = Field(..., description="Pixels de la zone sténosée")
    confidence: float = Field(..., description="Confiance du calcul [0-1]")
    notes: str = Field("", description="Commentaires et avertissements")

class StenosisRequest(BaseModel):
    mask_base64: str = Field(..., description="Masque de segmentation en base64 (PNG)")
    detections: List[Detection] = Field(default_factory=list, description="Détections YOLOv8 associées")
    pixel_spacing: float = Field(1.0, gt=0, description="Espacement pixel DICOM en mm")
    image_width: int = Field(512, description="Largeur de l'image originale")
    image_height: int = Field(512, description="Hauteur de l'image originale")

class StenosisResponse(BaseModel):
    success: bool = True
    right_carotid: Optional[CarotidStenosisSchema] = None
    left_carotid: Optional[CarotidStenosisSchema] = None
    combined_involvement_percent: float = Field(
        ..., description="Pourcentage d'atteinte combiné des deux carotides"
    )
    processing_time_ms: float

class PatientContextSchema(BaseModel):
    age: int = Field(65, ge=0, le=120, description="Âge du patient")
    sex: str = Field("M", description="Sexe : 'M' ou 'F'")
    symptomatic: bool = Field(False, description="Symptômes neurologiques < 6 mois")
    recent_tia: bool = Field(False, description="AIT récent (< 2 semaines)")
    recent_stroke: bool = Field(False, description="AVC récent (< 6 mois)")
    amaurosis_fugax: bool = Field(False, description="Amaurose fugace")
    hypertension: bool = Field(False, description="Hypertension artérielle")
    diabetes: bool = Field(False, description="Diabète")
    smoking: bool = Field(False, description="Tabagisme actif")
    dyslipidemia: bool = Field(False, description="Dyslipidémie")
    coronary_disease: bool = Field(False, description="Coronaropathie")
    heart_failure: bool = Field(False, description="Insuffisance cardiaque")
    renal_insufficiency: bool = Field(False, description="Insuffisance rénale")
    contralateral_occlusion: bool = Field(False, description="Occlusion carotide controlatérale")
    surgical_risk_score: int = Field(0, ge=0, le=2, description="Score risque chirurgical (0=faible, 1=modéré, 2=élevé)")
    patient_id: str = Field("", description="Identifiant patient")
    patient_name: str = Field("", description="Nom du patient")

class RecommendationRequest(BaseModel):
    stenosis: StenosisResponse = Field(..., description="Résultats de sténose NASCET/ECST")
    patient_context: PatientContextSchema = Field(..., description="Contexte clinique patient")

class RecommendationResponse(BaseModel):
    success: bool = True
    surgery_recommended: bool = Field(..., description="True si chirurgie recommandée")
    recommendation_label: str = Field(..., description="Décision clinique courte")
    urgency: str = Field(..., description="urgente | rapide | programmée | non indiquée")
    procedure: str = Field(..., description="Procédure recommandée")
    success_rate_percent: float = Field(..., description="Taux de réussite estimé (%)")
    complication_risk_percent: float = Field(..., description="Risque de complication (%)")
    stroke_risk_medical_5y: float = Field(..., description="Risque AVC à 5 ans sans chirurgie (%)")
    arguments_for: List[str] = Field(default_factory=list, description="Arguments en faveur")
    arguments_against: List[str] = Field(default_factory=list, description="Arguments contre")
    justification: str = Field(..., description="Justification clinique détaillée")
    right_stenosis_text: str = Field("", description="Qualification carotide droite")
    left_stenosis_text: str = Field("", description="Qualification carotide gauche")
    combined_involvement_percent: float = Field(..., description="Atteinte combinée %")
    guidelines_reference: str = Field(..., description="Référence des guidelines utilisés")
    confidence_level: str = Field(..., description="Niveau de confiance : élevée | modérée | faible")
    recommend_multidisciplinary: bool = Field(False, description="Discussion RCP recommandée")

class ModelStatus(BaseModel):
    name: str
    loaded: bool
    path: str
    type: str = Field(..., description="Type du modèle (YOLOv8, U-Net, etc.)")

class HealthResponse(BaseModel):
    status: str = Field(..., description="'healthy' ou 'degraded'")
    models: List[ModelStatus]
    gpu_available: bool
    gpu_name: Optional[str] = None

class ErrorResponse(BaseModel):
    success: bool = False
    error: str
    detail: Optional[str] = None
