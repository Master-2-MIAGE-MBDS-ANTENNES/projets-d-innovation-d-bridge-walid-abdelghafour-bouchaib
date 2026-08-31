import os
import cv2
import numpy as np
import matplotlib.pyplot as plt
import albumentations as A
import random
from pathlib import Path

INPUT_DIR = "/Users/moneillon/Programmes/TPI-RQCL-DeepBridge/IACarotideU-Net/imagesdata/images"        
MASK_DIR = "/Users/moneillon/Programmes/TPI-RQCL-DeepBridge/IACarotideU-Net/imagesdata/masks"
OUTPUT_DIR = "./imagesbaba"

os.makedirs(OUTPUT_DIR, exist_ok=True)
os.makedirs(os.path.join(OUTPUT_DIR, "images"), exist_ok=True)
os.makedirs(os.path.join(OUTPUT_DIR, "masks"), exist_ok=True)

NUM_AUGMENTATIONS = 5

def create_augmentation_pipeline():
    return A.Compose([
        A.Rotate(limit=30, p=1.0),
        
        A.RandomBrightnessContrast(brightness_limit=0.1, contrast_limit=0.1, p=0.5),
        A.GaussianBlur(blur_limit=(3, 5), p=0.2),
    ])

def apply_augmentation(image, mask, transform):
    augmented = transform(image=image, mask=mask)
    return augmented['image'], augmented['mask']

def augment_dataset():
    image_files = [f for f in os.listdir(INPUT_DIR) if f.endswith(('.png', '.jpg', '.tif'))]
    print(f"Nombre d'images trouvées: {len(image_files)}")
    
    transform = create_augmentation_pipeline()
    
    for img_file in image_files:
        img_path = os.path.join(INPUT_DIR, img_file)
        mask_file = img_file
        mask_path = os.path.join(MASK_DIR, mask_file)
        
        if not os.path.exists(mask_path):
            print(f"Masque non trouvé pour {img_file}, on passe...")
            continue
        
        image = cv2.imread(img_path, cv2.IMREAD_UNCHANGED)
        if image is None:
            print(f"Impossible de charger l'image {img_file}")
            continue
            
        if len(image.shape) == 3 and image.shape[2] == 3:
            image = cv2.cvtColor(image, cv2.COLOR_BGR2RGB)
        
        mask = cv2.imread(mask_path, cv2.IMREAD_UNCHANGED)
        if mask is None:
            print(f"Impossible de charger le masque {mask_file}")
            continue
        
        original_img_out = os.path.join(OUTPUT_DIR, "images", f"original_{img_file}")
        original_mask_out = os.path.join(OUTPUT_DIR, "masks", f"original_{mask_file}")
        cv2.imwrite(original_img_out, image if len(image.shape) < 3 else cv2.cvtColor(image, cv2.COLOR_RGB2BGR))
        cv2.imwrite(original_mask_out, mask)
        
        for i in range(NUM_AUGMENTATIONS):
            aug_img, aug_mask = apply_augmentation(image, mask, transform)
            
            aug_img_filename = f"{Path(img_file).stem}_aug{i}{Path(img_file).suffix}"
            aug_mask_filename = f"{Path(mask_file).stem}_aug{i}{Path(mask_file).suffix}"
            
            aug_img_path = os.path.join(OUTPUT_DIR, "images", aug_img_filename)
            aug_mask_path = os.path.join(OUTPUT_DIR, "masks", aug_mask_filename)
            
            cv2.imwrite(aug_img_path, aug_img if len(aug_img.shape) < 3 else cv2.cvtColor(aug_img, cv2.COLOR_RGB2BGR))
            cv2.imwrite(aug_mask_path, aug_mask)
            
            print(f"Augmentation {i+1}/{NUM_AUGMENTATIONS} créée pour {img_file}")
        
        print(f"Terminé pour {img_file}")

def visualize_results(num_samples=3):
    aug_images = [f for f in os.listdir(os.path.join(OUTPUT_DIR, "images")) if "aug" in f]
    
    if not aug_images:
        print("Aucune image augmentée trouvée.")
        return
    
    samples = random.sample(aug_images, min(num_samples, len(aug_images)))
    
    plt.figure(figsize=(15, 5 * len(samples)))
    
    for i, sample in enumerate(samples):
        img_path = os.path.join(OUTPUT_DIR, "images", sample)
        image = cv2.imread(img_path)
        image = cv2.cvtColor(image, cv2.COLOR_BGR2RGB)
        
        mask_name = sample.replace("images", "masks")
        mask_path = os.path.join(OUTPUT_DIR, "masks", mask_name)
        mask = cv2.imread(mask_path, cv2.IMREAD_UNCHANGED)
        
        plt.subplot(len(samples), 2, i*2+1)
        plt.imshow(image, cmap='gray' if len(image.shape) == 2 else None)
        plt.title(f"Image augmentée: {sample}")
        plt.axis('off')
        
        plt.subplot(len(samples), 2, i*2+2)
        plt.imshow(mask, cmap='viridis')
        plt.title(f"Masque augmenté: {mask_name}")
        plt.axis('off')
    
    plt.tight_layout()
    plt.show()

if __name__ == "__main__":
    print("Démarrage de l'augmentation du dataset...")
    augment_dataset()
    print(f"Augmentation terminée! Les résultats sont dans: {OUTPUT_DIR}")
    
