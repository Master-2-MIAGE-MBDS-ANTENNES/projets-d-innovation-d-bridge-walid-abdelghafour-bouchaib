from ultralytics import YOLO
import os

yaml_path = r"C:\dataset_chu_nice_2020_2021\scan\SF103E8_10.241.3.232_20210118173900817_CT\SF103E8_10.241.3.232_20210118173900817\1.2.840.113619.2.55.3.2148147470.648.1353479279.648\carotid_project\data\data.yaml"

def train_yolo():
    model = YOLO('yolov8n.pt')
    
    results = model.train(
        data=yaml_path,
        epochs=100,
        imgsz=640,
        batch=16,
        patience=20,
        device='0',
        project='carotid_detection',
        name='train2'
    )
    
    model.val()

if __name__ == "__main__":
    train_yolo()
