
import numpy as np
import cv2
import pydicom
import io
from typing import Optional, Tuple

from . import config

def dicom_bytes_to_image(dicom_bytes: bytes) -> Optional[np.ndarray]:
    try:
        dicom = pydicom.dcmread(io.BytesIO(dicom_bytes), force=True)
        if not hasattr(dicom, 'pixel_array'):
            return None
        return dicom.pixel_array
    except Exception:
        return None

def image_bytes_to_numpy(image_bytes: bytes) -> Optional[np.ndarray]:
    try:
        nparr = np.frombuffer(image_bytes, np.uint8)
        image = cv2.imdecode(nparr, cv2.IMREAD_GRAYSCALE)
        return image
    except Exception:
        return None

def normalize_to_uint8(image: np.ndarray) -> np.ndarray:
    image_float = image.astype(np.float32)
    
    if image_float.max() == image_float.min():
        return np.zeros_like(image, dtype=np.uint8)
    
    p2, p98 = np.percentile(image_float, (2, 98))
    if p98 - p2 == 0:
        return np.zeros_like(image, dtype=np.uint8)
    
    image_norm = (image_float - p2) / (p98 - p2)
    image_norm = np.clip(image_norm, 0, 1)
    
    return (image_norm * 255).astype(np.uint8)

def enhance_for_detection(image: np.ndarray) -> np.ndarray:
    if image.dtype != np.uint8:
        image_uint8 = normalize_to_uint8(image)
    else:
        image_uint8 = image
    
    clahe = cv2.createCLAHE(
        clipLimit=config.DETECTION_CLAHE_CLIP_LIMIT,
        tileGridSize=config.DETECTION_CLAHE_GRID_SIZE
    )
    image_enhanced = clahe.apply(image_uint8)
    
    return image_enhanced

def enhance_for_segmentation(image: np.ndarray) -> np.ndarray:
    if image.dtype != np.uint8:
        image_uint8 = normalize_to_uint8(image)
    else:
        image_uint8 = image
    
    image_resized = cv2.resize(
        image_uint8,
        (config.UNET_IMG_WIDTH, config.UNET_IMG_HEIGHT)
    )
    
    clahe = cv2.createCLAHE(
        clipLimit=config.SEGMENTATION_CLAHE_CLIP_LIMIT,
        tileGridSize=config.SEGMENTATION_CLAHE_GRID_SIZE
    )
    image_enhanced = clahe.apply(image_resized)
    
    image_normalized = image_enhanced.astype(np.float32) / 255.0
    
    return image_normalized

def grayscale_to_rgb(image: np.ndarray) -> np.ndarray:
    if len(image.shape) == 2:
        return cv2.cvtColor(image, cv2.COLOR_GRAY2RGB)
    elif image.shape[2] == 1:
        return cv2.cvtColor(image.squeeze(), cv2.COLOR_GRAY2RGB)
    return image

def detect_input_format(file_bytes: bytes, filename: str) -> str:
    lower_name = filename.lower()
    if lower_name.endswith(('.dcm', '.dicom')):
        return 'dicom'
    if lower_name.endswith(('.png', '.jpg', '.jpeg', '.bmp', '.tif', '.tiff')):
        return 'image'
    
    if len(file_bytes) > 132 and file_bytes[128:132] == b'DICM':
        return 'dicom'
    
    return 'image'
