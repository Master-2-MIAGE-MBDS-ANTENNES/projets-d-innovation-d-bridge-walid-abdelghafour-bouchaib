from ultralytics import YOLO
import os
from pathlib import Path

def main():
    print("Chargement du modele yolov8n-seg.pt (segmentation)...")
    model = YOLO("yolov8n-seg.pt")
    
    yaml_path = Path("dataset_seg/dataset_seg.yaml").absolute()
    
    print(f"Demarrage de l'entrainement sur {yaml_path}")
    print("Cela peut prendre quelques minutes...")
    
    results = model.train(
        data=str(yaml_path),
        epochs=50,
        imgsz=256,
        batch=4,
        device=0,
        project="runs_seg",
        name="carotid_seg",
        verbose=False
    )
    
    print("Entrainement termine avec succes !")
    print("Poids sauvegardes dans : runs_seg/carotid_seg/weights/best.pt")

if __name__ == "__main__":
    main()
