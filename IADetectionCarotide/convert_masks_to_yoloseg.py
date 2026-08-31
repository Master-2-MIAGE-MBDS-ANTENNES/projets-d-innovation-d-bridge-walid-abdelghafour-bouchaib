import os
import cv2
import numpy as np
import shutil
import random
from pathlib import Path

PROJECT_ROOT = Path(r"c:\Users\User\OneDrive\Bureau\projet PFA c# cuda")
IMAGES_DIR = PROJECT_ROOT / "IACarotideU-Net" / "imagesdata" / "images"
MASKS_DIR = PROJECT_ROOT / "IACarotideU-Net" / "imagesdata" / "corrected_masks"

YOLO_DATASET_DIR = PROJECT_ROOT / "IADetectionCarotide" / "dataset_seg"
TRAIN_IMAGES = YOLO_DATASET_DIR / "images" / "train"
VAL_IMAGES = YOLO_DATASET_DIR / "images" / "val"
TRAIN_LABELS = YOLO_DATASET_DIR / "labels" / "train"
VAL_LABELS = YOLO_DATASET_DIR / "labels" / "val"

for d in [TRAIN_IMAGES, VAL_IMAGES, TRAIN_LABELS, VAL_LABELS]:
    d.mkdir(parents=True, exist_ok=True)

CLASS_ID = 0

def extract_polygons(mask_path):
    mask = cv2.imread(str(mask_path), cv2.IMREAD_GRAYSCALE)
    if mask is None:
        return []
        
    H, W = mask.shape
    
    _, thresh = cv2.threshold(mask, 127, 255, cv2.THRESH_BINARY)
    
    contours, _ = cv2.findContours(thresh, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
    
    polygons = []
    for contour in contours:
        if cv2.contourArea(contour) < 50:
            continue
            
        epsilon = 0.005 * cv2.arcLength(contour, True)
        approx = cv2.approxPolyDP(contour, epsilon, True)
        
        poly = []
        for point in approx:
            x, y = point[0]
            poly.append(f"{x / W:.6f}")
            poly.append(f"{y / H:.6f}")
            
        if len(poly) >= 6:
            polygons.append(f"{CLASS_ID} " + " ".join(poly))
            
    return polygons

def main():
    print("Démarrage de la conversion des masques en polygones YOLO-seg...")
    
    image_files = list(IMAGES_DIR.glob("*.png"))
    random.shuffle(image_files)
    
    split_idx = int(len(image_files) * 0.8)
    train_files = image_files[:split_idx]
    val_files = image_files[split_idx:]
    
    processed_count = 0
    
    for split_files, img_dir, lbl_dir in [(train_files, TRAIN_IMAGES, TRAIN_LABELS), 
                                          (val_files, VAL_IMAGES, VAL_LABELS)]:
        for img_path in split_files:
            img_name = img_path.stem
            
            mask_paths = [
                MASKS_DIR / f"{img_name}_mask_mask.png",
                MASKS_DIR / f"{img_name}_mak_mask.png",
                MASKS_DIR / f"{img_name}__mask_mask.png"
            ]
            
            valid_mask_path = None
            for mp in mask_paths:
                if mp.exists():
                    valid_mask_path = mp
                    break
                    
            if not valid_mask_path:
                print(f"[!] Masque introuvable pour {img_name}")
                continue
                
            polygons = extract_polygons(valid_mask_path)
            
            if not polygons:
                print(f"[!] Aucun contour trouve dans {valid_mask_path.name}")
                continue
                
            shutil.copy2(img_path, img_dir / img_path.name)
            
            lbl_path = lbl_dir / f"{img_name}.txt"
            with open(lbl_path, "w") as f:
                f.write("\n".join(polygons))
                
            processed_count += 1
            
    yaml_path = YOLO_DATASET_DIR / "dataset_seg.yaml"
    with open(yaml_path, "w", encoding='utf-8') as f:
        f.write(f"path: {str(YOLO_DATASET_DIR.absolute())}\n")
        f.write(f"train: images/train\n")
        f.write(f"val: images/val\n\n")
        f.write(f"names:\n")
        f.write(f"  0: carotide\n")
        
    print(f"[OK] Conversion terminee ! {processed_count} images traitees.")
    print(f"Dataset pret dans : {YOLO_DATASET_DIR}")
    
if __name__ == "__main__":
    main()
