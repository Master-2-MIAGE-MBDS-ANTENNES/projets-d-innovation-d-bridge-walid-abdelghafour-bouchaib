
import os
from pathlib import Path

PROJECT_ROOT = Path(__file__).parent.parent.resolve()

YOLO_MODEL_PATH = str(
    PROJECT_ROOT / "IADetectionCarotide" / "runs" / "segment" / "runs_seg" / "carotid_seg" / "weights" / "best.pt"
)

DETECTION_CLAHE_CLIP_LIMIT = 2.0
DETECTION_CLAHE_GRID_SIZE = (8, 8)

DETECTION_CONFIDENCE_THRESHOLDS = [0.25, 0.15, 0.10]
DETECTION_IOU_THRESHOLD = 0.3

API_HOST = "0.0.0.0"
API_PORT = 8000
API_TITLE = "DeepBridge AI API"
API_DESCRIPTION = "API REST pour la détection et segmentation des carotides"
API_VERSION = "1.0.0"
