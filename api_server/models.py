
import logging
import numpy as np
import cv2
import time
from typing import List, Dict, Any, Optional, Tuple

from . import config
from . import preprocessing

logger = logging.getLogger(__name__)

class YOLODetector:

    def __init__(self):
        self.model = None
        self.loaded = False
        self.model_path = config.YOLO_MODEL_PATH

    def load(self) -> bool:
        try:
            from ultralytics import YOLO
            logger.info(f"Chargement du modèle YOLOv8 depuis {self.model_path}...")
            self.model = YOLO(self.model_path)
            self.loaded = True
            logger.info("Modèle YOLOv8 chargé avec succès.")
            return True
        except FileNotFoundError:
            logger.error(f"Fichier modèle introuvable : {self.model_path}")
            return False
        except Exception as e:
            logger.error(f"Erreur lors du chargement du modèle YOLOv8 : {e}")
            return False

    def detect_and_segment(
        self,
        image: np.ndarray,
        confidence_threshold: float = 0.25
    ) -> Dict[str, Any]:
        if not self.loaded:
            raise RuntimeError("Le modèle YOLOv8 n'est pas chargé.")

        start_time = time.time()

        enhanced = preprocessing.enhance_for_detection(image)
        rgb_image = preprocessing.grayscale_to_rgb(enhanced)

        h, w = image.shape[:2]

        thresholds = [t for t in config.DETECTION_CONFIDENCE_THRESHOLDS if t >= confidence_threshold]
        if not thresholds:
            thresholds = [confidence_threshold]

        best_result = None
        used_threshold = thresholds[0]

        for conf_thresh in thresholds:
            result = self.model.predict(
                source=rgb_image,
                conf=conf_thresh,
                verbose=False,
                iou=config.DETECTION_IOU_THRESHOLD,
                retina_masks=True
            )[0]

            if len(result.boxes) > 0:
                if best_result is None or len(result.boxes) > len(best_result.boxes):
                    best_result = result
                    used_threshold = conf_thresh

                if len(result.boxes) >= 2:
                    break

        detections = []
        global_mask = np.zeros((h, w), dtype=np.uint8)
        
        if best_result is not None:
            num_detections = len(best_result.boxes)
            indices_to_keep = list(range(num_detections))
            
            if num_detections > 2:
                confs = best_result.boxes.conf.cpu().numpy()
                indices_to_keep = np.argsort(confs)[::-1][:2].tolist()

            for idx in indices_to_keep:
                box = best_result.boxes[idx]
                coords = box.xyxy[0].tolist()
                conf = float(box.conf)
                class_id = int(box.cls[0])
                class_name = self.model.names[class_id]

                detections.append({
                    "class_name": class_name,
                    "class_id": class_id,
                    "confidence": round(conf, 4),
                    "bbox": {
                        "x1": round(coords[0], 1),
                        "y1": round(coords[1], 1),
                        "x2": round(coords[2], 1),
                        "y2": round(coords[3], 1),
                    },
                    "center": {
                        "x": round((coords[0] + coords[2]) / 2, 1),
                        "y": round((coords[1] + coords[3]) / 2, 1),
                    }
                })
                
            if best_result.masks is not None:
                masks_data = best_result.masks.data.cpu().numpy()
                
                if masks_data.shape[1:] != (h, w):
                    for idx in indices_to_keep:
                        mask = masks_data[idx]
                        mask_resized = cv2.resize(mask, (w, h), interpolation=cv2.INTER_NEAREST)
                        global_mask = np.maximum(global_mask, (mask_resized * 255).astype(np.uint8))
                else:
                    for idx in indices_to_keep:
                        mask = masks_data[idx]
                        global_mask = np.maximum(global_mask, (mask * 255).astype(np.uint8))
                        
        _, mask_png = cv2.imencode('.png', global_mask)
        mask_bytes = mask_png.tobytes()

        carotid_pixels = int(np.sum(global_mask > 0))
        total_pixels = h * w
        carotid_percentage = round((carotid_pixels / total_pixels) * 100, 2)

        processing_time = (time.time() - start_time) * 1000

        return {
            "detections": detections,
            "num_detections": len(detections),
            "segmentation": {
                "mask_bytes": mask_bytes,
                "mask_size": {"width": w, "height": h},
                "carotid_area_pixels": carotid_pixels,
                "carotid_area_percentage": carotid_percentage,
            },
            "image_size": {"width": w, "height": h},
            "confidence_threshold_used": used_threshold,
            "processing_time_ms": round(processing_time, 1),
        }

yolo_detector = YOLODetector()

def load_all_models() -> Dict[str, bool]:
    results = {}
    results["yolo_seg"] = yolo_detector.load()
    return results

def get_gpu_info() -> Tuple[bool, Optional[str]]:
    try:
        import torch
        if torch.cuda.is_available():
            return True, torch.cuda.get_device_name(0)
    except ImportError:
        pass

    return False, None
