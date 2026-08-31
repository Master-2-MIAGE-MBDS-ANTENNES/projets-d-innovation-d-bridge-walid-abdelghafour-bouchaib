
import base64
import io
import logging
from dataclasses import dataclass
from typing import Optional, Tuple

import cv2
import numpy as np
from PIL import Image

logger = logging.getLogger(__name__)

@dataclass
class CarotidStenosisResult:
    side: str
    nascet_percent: float
    ecst_percent: float
    severity: str
    residual_lumen_mm: float
    reference_diameter_mm: float
    bulb_diameter_mm: float
    stenosed_area_pixels: int
    confidence: float
    notes: str = ""

@dataclass
class StenosisAnalysisResult:
    right_carotid: Optional[CarotidStenosisResult]
    left_carotid: Optional[CarotidStenosisResult]
    combined_involvement_percent: float
    processing_time_ms: float

def _decode_mask(mask_base64: str) -> Optional[np.ndarray]:
    try:
        mask_bytes = base64.b64decode(mask_base64)
        image = Image.open(io.BytesIO(mask_bytes)).convert("L")
        mask = np.array(image)
        return (mask > 127).astype(np.uint8)
    except Exception as exc:
        logger.error(f"Erreur décodage masque: {exc}")
        return None

def _width_profile(mask: np.ndarray) -> np.ndarray:
    return mask.sum(axis=1).astype(float)

def _find_stenosis_and_reference(
    profile: np.ndarray,
    pixel_spacing: float,
) -> Tuple[float, float, float]:
    if len(profile) < 10:
        return 0.0, 0.0, 0.0

    smoothed = np.convolve(profile, np.ones(5) / 5, mode="same")

    distal_zone = smoothed[: len(smoothed) // 3]
    if len(distal_zone) == 0:
        distal_zone = smoothed

    min_width_px = float(np.percentile(smoothed[smoothed > 0], 5)) if np.any(smoothed > 0) else 0.0
    ref_width_px = float(np.median(distal_zone[distal_zone > 0])) if np.any(distal_zone > 0) else 0.0
    bulb_width_px = float(np.max(smoothed))

    spacing = pixel_spacing if pixel_spacing > 0 else 1.0
    min_mm = min_width_px * spacing
    ref_mm = ref_width_px * spacing
    bulb_mm = bulb_width_px * spacing

    return min_mm, ref_mm, bulb_mm

def _classify_severity(nascet_percent: float) -> str:
    if nascet_percent >= 100:
        return "occlusion"
    elif nascet_percent >= 70:
        return "sévère"
    elif nascet_percent >= 50:
        return "modérée"
    else:
        return "légère"

def compute_stenosis_for_mask(
    mask_array: np.ndarray,
    bbox: Optional[dict],
    pixel_spacing: float,
    side: str = "indéterminée",
) -> CarotidStenosisResult:
    h, w = mask_array.shape[:2]

    if bbox is not None:
        x1 = max(0, int(bbox.get("x1", 0)))
        y1 = max(0, int(bbox.get("y1", 0)))
        x2 = min(w, int(bbox.get("x2", w)))
        y2 = min(h, int(bbox.get("y2", h)))
        roi = mask_array[y1:y2, x1:x2]
    else:
        roi = mask_array
        x1, y1 = 0, 0

    if roi.size == 0 or roi.sum() == 0:
        return CarotidStenosisResult(
            side=side, nascet_percent=0.0, ecst_percent=0.0,
            severity="légère", residual_lumen_mm=0.0,
            reference_diameter_mm=0.0, bulb_diameter_mm=0.0,
            stenosed_area_pixels=0, confidence=0.0,
            notes="Masque vide ou ROI invalide."
        )

    profile = _width_profile(roi)
    min_mm, ref_mm, bulb_mm = _find_stenosis_and_reference(profile, pixel_spacing)

    if ref_mm > 0:
        nascet = max(0.0, min(100.0, (1.0 - min_mm / ref_mm) * 100.0))
    else:
        nascet = 0.0

    if bulb_mm > 0:
        ecst = max(0.0, min(100.0, (1.0 - min_mm / bulb_mm) * 100.0))
    else:
        ecst = 0.0

    width_range = float(np.max(profile) - np.min(profile[profile > 0])) if np.any(profile > 0) else 0
    confidence = min(1.0, width_range / max(float(np.max(profile)), 1.0))

    stenosed_pixels = int(roi.sum())
    severity = _classify_severity(nascet)

    notes = ""
    if confidence < 0.3:
        notes = "Confiance faible : le masque présente peu de variation de largeur."
    if ref_mm < 1.0:
        notes += " Diamètre de référence < 1 mm, vérifier le pixel spacing."

    return CarotidStenosisResult(
        side=side,
        nascet_percent=round(nascet, 1),
        ecst_percent=round(ecst, 1),
        severity=severity,
        residual_lumen_mm=round(min_mm, 2),
        reference_diameter_mm=round(ref_mm, 2),
        bulb_diameter_mm=round(bulb_mm, 2),
        stenosed_area_pixels=stenosed_pixels,
        confidence=round(confidence, 3),
        notes=notes.strip(),
    )

def analyze_stenosis_from_analysis_result(
    yolo_result: dict,
    pixel_spacing: float = 1.0,
) -> StenosisAnalysisResult:
    import time
    start = time.time()

    mask_b64 = yolo_result.get("segmentation", {}).get("mask_base64", "")
    if not mask_b64:
        mask_bytes = yolo_result.get("segmentation", {}).get("mask_bytes", b"")
        if mask_bytes:
            mask_b64 = base64.b64encode(mask_bytes).decode()

    global_mask = _decode_mask(mask_b64) if mask_b64 else None

    if global_mask is None:
        elapsed = (time.time() - start) * 1000
        return StenosisAnalysisResult(
            right_carotid=None, left_carotid=None,
            combined_involvement_percent=0.0,
            processing_time_ms=round(elapsed, 1)
        )

    right_result: Optional[CarotidStenosisResult] = None
    left_result:  Optional[CarotidStenosisResult] = None

    detections = yolo_result.get("detections", [])

    for det in detections:
        class_name = det.get("class_name", "").lower()
        bbox       = det.get("bbox")

        if "droit" in class_name or "right" in class_name:
            side = "droite"
        elif "gauche" in class_name or "left" in class_name:
            side = "gauche"
        else:
            side = "indéterminée"

        result = compute_stenosis_for_mask(global_mask, bbox, pixel_spacing, side)

        if side == "droite" and right_result is None:
            right_result = result
        elif side == "gauche" and left_result is None:
            left_result = result
        elif right_result is None:
            right_result = result
        elif left_result is None:
            left_result = result

    scores = []
    if right_result:
        scores.append(right_result.nascet_percent)
    if left_result:
        scores.append(left_result.nascet_percent)
    combined = round(float(np.mean(scores)), 1) if scores else 0.0

    elapsed = (time.time() - start) * 1000
    return StenosisAnalysisResult(
        right_carotid=right_result,
        left_carotid=left_result,
        combined_involvement_percent=combined,
        processing_time_ms=round(elapsed, 1),
    )
