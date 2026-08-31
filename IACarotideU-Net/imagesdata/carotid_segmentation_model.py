import os
import numpy as np
import cv2
import matplotlib.pyplot as plt
import tensorflow as tf
from tensorflow.keras.models import Model, load_model
from tensorflow.keras.layers import Input, Conv2D, MaxPooling2D, Dropout, concatenate, UpSampling2D
from tensorflow.keras.optimizers import Adam
from tensorflow.keras.callbacks import ModelCheckpoint, EarlyStopping, ReduceLROnPlateau
from sklearn.model_selection import train_test_split
import argparse
import glob

BASE_DIR = "/Users/moneillon/Programmes/TPI-RQCL-DeepBridge/IACarotideU-Net/imagesdata"
IMAGE_DIR = os.path.join(BASE_DIR, "images")
MASK_DIR = os.path.join(BASE_DIR, "corrected_masks")
OUTPUT_DIR = os.path.join(BASE_DIR, "predictions")
MODEL_PATH = os.path.join(BASE_DIR, "carotide_detector_v2.h5")
TEST_DIR = os.path.join(BASE_DIR, "test_images")

os.makedirs(OUTPUT_DIR, exist_ok=True)
os.makedirs(TEST_DIR, exist_ok=True)

IMG_WIDTH = 256
IMG_HEIGHT = 256
IMG_CHANNELS = 1
BATCH_SIZE = 4
EPOCHS = 30
THRESHOLD = 0.5
CLASS_WEIGHT = 70.0

def weighted_binary_crossentropy(y_true, y_pred):
    pos_weight = CLASS_WEIGHT
    
    epsilon = tf.keras.backend.epsilon()
    y_pred = tf.clip_by_value(y_pred, epsilon, 1.0 - epsilon)
    bce = -(y_true * tf.math.log(y_pred) + (1.0 - y_true) * tf.math.log(1.0 - y_pred))
    
    weighted_bce = bce * (y_true * pos_weight + (1.0 - y_true))
    
    return tf.reduce_mean(weighted_bce)

def dice_coefficient(y_true, y_pred, smooth=1.0):
    y_true_f = tf.cast(tf.keras.backend.flatten(y_true), tf.float32)
    y_pred_f = tf.keras.backend.flatten(y_pred)
    intersection = tf.keras.backend.sum(y_true_f * y_pred_f)
    return (2. * intersection + smooth) / (tf.keras.backend.sum(y_true_f) + tf.keras.backend.sum(y_pred_f) + smooth)

def create_unet_model():
    inputs = Input((IMG_HEIGHT, IMG_WIDTH, IMG_CHANNELS), name='input_layer')
    
    c1 = Conv2D(32, (3, 3), activation='relu', kernel_initializer='he_normal', padding='same')(inputs)
    c1 = Dropout(0.1)(c1)
    c1 = Conv2D(32, (3, 3), activation='relu', kernel_initializer='he_normal', padding='same')(c1)
    p1 = MaxPooling2D((2, 2))(c1)
    
    c2 = Conv2D(64, (3, 3), activation='relu', kernel_initializer='he_normal', padding='same')(p1)
    c2 = Dropout(0.1)(c2)
    c2 = Conv2D(64, (3, 3), activation='relu', kernel_initializer='he_normal', padding='same')(c2)
    p2 = MaxPooling2D((2, 2))(c2)
    
    c3 = Conv2D(128, (3, 3), activation='relu', kernel_initializer='he_normal', padding='same')(p2)
    c3 = Dropout(0.2)(c3)
    c3 = Conv2D(128, (3, 3), activation='relu', kernel_initializer='he_normal', padding='same')(c3)
    p3 = MaxPooling2D((2, 2))(c3)
    
    c4 = Conv2D(256, (3, 3), activation='relu', kernel_initializer='he_normal', padding='same')(p3)
    c4 = Dropout(0.2)(c4)
    c4 = Conv2D(256, (3, 3), activation='relu', kernel_initializer='he_normal', padding='same')(c4)
    
    u5 = UpSampling2D((2, 2))(c4)
    u5 = concatenate([u5, c3])
    c5 = Conv2D(128, (3, 3), activation='relu', kernel_initializer='he_normal', padding='same')(u5)
    c5 = Dropout(0.2)(c5)
    c5 = Conv2D(128, (3, 3), activation='relu', kernel_initializer='he_normal', padding='same')(c5)
    
    u6 = UpSampling2D((2, 2))(c5)
    u6 = concatenate([u6, c2])
    c6 = Conv2D(64, (3, 3), activation='relu', kernel_initializer='he_normal', padding='same')(u6)
    c6 = Dropout(0.1)(c6)
    c6 = Conv2D(64, (3, 3), activation='relu', kernel_initializer='he_normal', padding='same')(c6)
    
    u7 = UpSampling2D((2, 2))(c6)
    u7 = concatenate([u7, c1])
    c7 = Conv2D(32, (3, 3), activation='relu', kernel_initializer='he_normal', padding='same')(u7)
    c7 = Dropout(0.1)(c7)
    c7 = Conv2D(32, (3, 3), activation='relu', kernel_initializer='he_normal', padding='same')(c7)
    
    outputs = Conv2D(1, (1, 1), activation='sigmoid')(c7)
    
    model = Model(inputs=inputs, outputs=outputs)
    
    model.compile(
        optimizer=Adam(learning_rate=0.0001),
        loss=weighted_binary_crossentropy,
        metrics=['accuracy', dice_coefficient, tf.keras.metrics.IoU(num_classes=2, target_class_ids=[1])]
    )
    
    return model

def load_data():
    print("Chargement des données...")
    
    image_files = [f for f in os.listdir(IMAGE_DIR) if f.endswith('.png')]
    
    valid_pairs = []
    
    for img_file in image_files:
        img_num = img_file.replace('carotide', '').replace('.png', '')
        
        possible_mask_names = [
            f"carotide{img_num}_mask_mask.png",
            f"carotide{img_num}_mask.png"
        ]
        
        for mask_file in possible_mask_names:
            mask_path = os.path.join(MASK_DIR, mask_file)
            if os.path.exists(mask_path):
                mask = cv2.imread(mask_path, cv2.IMREAD_GRAYSCALE)
                if mask is not None and np.sum(mask) > 0:
                    valid_pairs.append((img_file, mask_file))
                    print(f"Paire valide trouvée: {img_file} - {mask_file}")
                    break
                else:
                    print(f"ATTENTION: Masque vide ignoré: {mask_file}")
    
    print(f"Nombre de paires image-masque valides: {len(valid_pairs)}")
    
    if len(valid_pairs) == 0:
        raise ValueError("Aucune paire image-masque valide trouvée. Vérifiez vos masques!")
    
    X_data = []
    Y_masks = []
    
    for img_file, mask_file in valid_pairs:
        img_path = os.path.join(IMAGE_DIR, img_file)
        img = cv2.imread(img_path, cv2.IMREAD_GRAYSCALE)
        img = cv2.resize(img, (IMG_WIDTH, IMG_HEIGHT))
        img = img / 255.0
        
        mask_path = os.path.join(MASK_DIR, mask_file)
        mask = cv2.imread(mask_path, cv2.IMREAD_GRAYSCALE)
        mask = cv2.resize(mask, (IMG_WIDTH, IMG_HEIGHT))
        mask = (mask > 127).astype(np.float32)
        
        white_pixels = np.sum(mask)
        total_pixels = IMG_HEIGHT * IMG_WIDTH
        percentage = (white_pixels / total_pixels) * 100
        print(f"Masque {mask_file}: {white_pixels} pixels blancs ({percentage:.4f}% de l'image)")
        
        X_data.append(img)
        Y_masks.append(mask)
    
    if Y_masks:
        total_white_pixels = sum(np.sum(mask) for mask in Y_masks)
        total_pixels = len(Y_masks) * IMG_HEIGHT * IMG_WIDTH
        ratio = (total_pixels - total_white_pixels) / total_white_pixels if total_white_pixels > 0 else 100
        print(f"Ratio de déséquilibre des classes (noir/blanc): {ratio:.2f}")
        print(f"Poids de classe recommandé: {ratio:.2f}")
        global CLASS_WEIGHT
        CLASS_WEIGHT = min(max(ratio, 10), 100)
    
    X_data = np.array(X_data).reshape(-1, IMG_HEIGHT, IMG_WIDTH, 1)
    Y_masks = np.array(Y_masks).reshape(-1, IMG_HEIGHT, IMG_WIDTH, 1)
    
    print(f"Forme des données: {X_data.shape}")
    print(f"Forme des masques: {Y_masks.shape}")
    
    return X_data, Y_masks, valid_pairs

def augment_data(X_train, Y_train, num_augmentations=15):
    print("Augmentation des données...")
    
    X_augmented = []
    Y_augmented = []
    
    X_augmented.extend(X_train)
    Y_augmented.extend(Y_train)
    
    for i in range(len(X_train)):
        image = X_train[i].reshape(IMG_HEIGHT, IMG_WIDTH)
        mask = Y_train[i].reshape(IMG_HEIGHT, IMG_WIDTH)
        
        if np.sum(mask) < 10:
            print(f"ATTENTION: Masque #{i} presque vide, ignoré pour l'augmentation")
            continue
        
        for j in range(num_augmentations):
            angle = np.random.uniform(-20, 20)
            M = cv2.getRotationMatrix2D((IMG_WIDTH//2, IMG_HEIGHT//2), angle, 1)
            
            rotated_image = cv2.warpAffine(
                image, 
                M, 
                (IMG_WIDTH, IMG_HEIGHT),
                flags=cv2.INTER_LINEAR,
                borderMode=cv2.BORDER_REFLECT
            )
            
            rotated_mask = cv2.warpAffine(
                mask, 
                M, 
                (IMG_WIDTH, IMG_HEIGHT),
                flags=cv2.INTER_NEAREST,
                borderMode=cv2.BORDER_REFLECT
            )
            
            if np.random.random() > 0.5:
                rotated_image = cv2.flip(rotated_image, 1)
                rotated_mask = cv2.flip(rotated_mask, 1)
            
            alpha = 1.0 + np.random.uniform(-0.2, 0.2)
            beta = np.random.uniform(-0.1, 0.1)
            adjusted_image = np.clip(rotated_image * alpha + beta, 0, 1)
            
            if np.random.random() > 0.5:
                zoom_factor = np.random.uniform(0.9, 1.1)
                h, w = rotated_image.shape
                h_new, w_new = int(zoom_factor * h), int(zoom_factor * w)
                
                h_start = max(0, (h_new - h) // 2)
                w_start = max(0, (w_new - w) // 2)
                h_end = min(h_new, h_start + h)
                w_end = min(w_new, w_start + w)
                
                if zoom_factor > 1:
                    adjusted_image = cv2.resize(adjusted_image, (w_new, h_new))
                    adjusted_image = adjusted_image[h_start:h_end, w_start:w_end]
                    adjusted_image = cv2.resize(adjusted_image, (w, h))
                    
                    rotated_mask = cv2.resize(rotated_mask, (w_new, h_new), interpolation=cv2.INTER_NEAREST)
                    rotated_mask = rotated_mask[h_start:h_end, w_start:w_end]
                    rotated_mask = cv2.resize(rotated_mask, (w, h), interpolation=cv2.INTER_NEAREST)
                else:
                    h_start = max(0, (h - h_new) // 2)
                    w_start = max(0, (w - w_new) // 2)
                    h_end = min(h, h_start + h_new)
                    w_end = min(w, w_start + w_new)
                    
                    adjusted_image = adjusted_image[h_start:h_end, w_start:w_end]
                    adjusted_image = cv2.resize(adjusted_image, (w, h))
                    
                    rotated_mask = rotated_mask[h_start:h_end, w_start:w_end]
                    rotated_mask = cv2.resize(rotated_mask, (w, h), interpolation=cv2.INTER_NEAREST)
            
            rotated_mask = (rotated_mask > 0.5).astype(np.float32)
            
            if np.sum(rotated_mask) > 10:
                X_augmented.append(adjusted_image.reshape(IMG_HEIGHT, IMG_WIDTH, 1))
                Y_augmented.append(rotated_mask.reshape(IMG_HEIGHT, IMG_WIDTH, 1))
    
    X_augmented = np.array(X_augmented)
    Y_augmented = np.array(Y_augmented)
    
    print(f"Données après augmentation: {X_augmented.shape}")
    return X_augmented, Y_augmented

def visualize_results(image, true_mask=None, pred_mask=None, title="", output_path=None):
    if true_mask is not None:
        plt.figure(figsize=(12, 4))
        
        plt.subplot(1, 3, 1)
        plt.imshow(image.reshape(IMG_HEIGHT, IMG_WIDTH), cmap='gray')
        plt.title('Image originale')
        plt.axis('off')
        
        plt.subplot(1, 3, 2)
        plt.imshow(true_mask.reshape(IMG_HEIGHT, IMG_WIDTH), cmap='viridis')
        plt.title('Masque réel')
        plt.axis('off')
        
        plt.subplot(1, 3, 3)
        plt.imshow(pred_mask.reshape(IMG_HEIGHT, IMG_WIDTH), cmap='viridis')
        plt.title(f'Masque prédit ({title})')
        plt.axis('off')
    else:
        plt.figure(figsize=(8, 4))
        
        plt.subplot(1, 2, 1)
        plt.imshow(image.reshape(IMG_HEIGHT, IMG_WIDTH), cmap='gray')
        plt.title('Image originale')
        plt.axis('off')
        
        plt.subplot(1, 2, 2)
        plt.imshow(pred_mask.reshape(IMG_HEIGHT, IMG_WIDTH), cmap='viridis')
        plt.title(f'Masque prédit ({title})')
        plt.axis('off')
    
    plt.tight_layout()
    
    if output_path:
        plt.savefig(output_path)
        print(f"Visualisation sauvegardée: {output_path}")
    else:
        plt.show()

def overlay_mask(image, mask, alpha=0.7):
    if len(image.shape) == 2 or image.shape[2] == 1:
        image_rgb = cv2.cvtColor((image * 255).astype(np.uint8).reshape(IMG_HEIGHT, IMG_WIDTH), cv2.COLOR_GRAY2RGB)
    else:
        image_rgb = (image * 255).astype(np.uint8)
    
    overlay = image_rgb.copy()
    binary_mask = (mask > THRESHOLD).astype(np.uint8)
    
    if len(binary_mask.shape) == 3 and binary_mask.shape[2] == 1:
        binary_mask = binary_mask.reshape(IMG_HEIGHT, IMG_WIDTH)
    
    overlay[binary_mask > 0] = [255, 0, 0]
    
    blended = cv2.addWeighted(image_rgb, 1 - alpha, overlay, alpha, 0)
    
    return blended

def save_prediction_overlay(image, pred_mask, filename):
    overlay = overlay_mask(image, pred_mask)
    cv2.imwrite(filename, cv2.cvtColor(overlay, cv2.COLOR_RGB2BGR))

def preprocess_image(image_path):
    image = cv2.imread(image_path, cv2.IMREAD_GRAYSCALE)
    
    if image is None:
        print(f"Erreur: Impossible de charger l'image {image_path}")
        return None
    
    image = cv2.resize(image, (IMG_WIDTH, IMG_HEIGHT))
    
    image = image / 255.0
    
    clahe = cv2.createCLAHE(clipLimit=2.0, tileGridSize=(8, 8))
    image = clahe.apply((image * 255).astype(np.uint8)) / 255.0
    
    return image

def load_trained_model(model_path):
    print(f"Chargement du modèle {model_path}...")
    
    try:
        model = load_model(model_path, custom_objects={
            'weighted_binary_crossentropy': weighted_binary_crossentropy,
            'dice_coefficient': dice_coefficient
        })
        print("Modèle chargé avec succès!")
        return model
    except Exception as e:
        print(f"Erreur lors du chargement du modèle: {e}")
        
        try:
            model = load_model(model_path, compile=False)
            model.compile(
                optimizer=Adam(learning_rate=0.0001),
                loss=weighted_binary_crossentropy,
                metrics=['accuracy', dice_coefficient]
            )
            print("Modèle chargé avec succès (méthode alternative)!")
            return model
        except Exception as e2:
            print(f"Échec de chargement du modèle: {e2}")
            return None

def predict_on_image(model, image_path, output_dir):
    os.makedirs(output_dir, exist_ok=True)
    
    image = preprocess_image(image_path)
    
    if image is None:
        return
    
    input_image = image.reshape(1, IMG_HEIGHT, IMG_WIDTH, 1)
    
    prediction = model.predict(input_image)[0]
    
    binary_pred = (prediction > THRESHOLD).astype(np.uint8)
    
    base_name = os.path.splitext(os.path.basename(image_path))[0]
    
    mask_path = os.path.join(output_dir, f"{base_name}_mask.png")
    cv2.imwrite(mask_path, binary_pred.reshape(IMG_HEIGHT, IMG_WIDTH) * 255)
    
    overlay_path = os.path.join(output_dir, f"{base_name}_overlay.png")
    save_prediction_overlay(image, binary_pred, overlay_path)
    
    visualization_path = os.path.join(output_dir, f"{base_name}_visualization.png")
    visualize_results(image, None, binary_pred, f"Seuil: {THRESHOLD}", visualization_path)
    
    print(f"Prédiction pour {os.path.basename(image_path)} sauvegardée dans {output_dir}")

def predict_on_directory(model, input_dir, output_dir):
    os.makedirs(output_dir, exist_ok=True)
    
    image_extensions = ['*.jpg', '*.jpeg', '*.png', '*.tif', '*.tiff', '*.bmp']
    image_paths = []
    for ext in image_extensions:
        image_paths.extend(glob.glob(os.path.join(input_dir, ext)))
        image_paths.extend(glob.glob(os.path.join(input_dir, ext.upper())))
    
    if not image_paths:
        print(f"Aucune image trouvée dans {input_dir}")
        return
    
    print(f"Traitement de {len(image_paths)} images...")
    
    for i, image_path in enumerate(image_paths):
        print(f"[{i+1}/{len(image_paths)}] Traitement de {os.path.basename(image_path)}...")
        predict_on_image(model, image_path, output_dir)
    
    print(f"Toutes les prédictions ont été sauvegardées dans {output_dir}")

def test_mode(model_path=MODEL_PATH, test_dir=TEST_DIR):
    print("=== MODE TEST ===")
    
    if not os.path.exists(model_path):
        print(f"Erreur: Le modèle {model_path} n'existe pas.")
        return
    
    if not os.path.exists(test_dir):
        print(f"Erreur: Le répertoire de test {test_dir} n'existe pas.")
        return
    
    model = load_trained_model(model_path)
    
    if model is None:
        return
    
    test_output_dir = os.path.join(OUTPUT_DIR, "test_results")
    os.makedirs(test_output_dir, exist_ok=True)
    
    predict_on_directory(model, test_dir, test_output_dir)

def main():
    parser = argparse.ArgumentParser(description='Entraîner ou tester un modèle de détection de carotides')
    parser.add_argument('--mode', type=str, default='train', choices=['train', 'test'], help='Mode: train ou test')
    parser.add_argument('--model', type=str, default=MODEL_PATH, help='Chemin vers le modèle pré-entraîné (pour le mode test)')
    parser.add_argument('--test_dir', type=str, default=TEST_DIR, help='Répertoire contenant les images de test (pour le mode test)')
    
    args = parser.parse_args()
    
    if args.mode == 'test':
        test_mode(args.model, args.test_dir)
    else:
        try:
            X_data, Y_masks, valid_pairs = load_data()
        except ValueError as e:
            print(f"ERREUR: {e}")
            return
        
        X_train, X_val, Y_train, Y_val = train_test_split(X_data, Y_masks, test_size=0.2, random_state=42)
        
        X_augmented, Y_augmented = augment_data(X_train, Y_train, num_augmentations=15)
        
        model = create_unet_model()
        print(model.summary())
        
        callbacks = [
            ModelCheckpoint(MODEL_PATH, verbose=1, save_best_only=True, monitor='val_dice_coefficient', mode='max'),
            EarlyStopping(patience=20, verbose=1, monitor='val_dice_coefficient', mode='max', restore_best_weights=True),
            ReduceLROnPlateau(factor=0.5, patience=8, min_lr=1e-6, verbose=1, monitor='val_dice_coefficient', mode='max')
        ]
        
        print("Début de l'entraînement...")
        print(f"Poids de classe utilisé pour les carotides: {CLASS_WEIGHT}")
        
        history = model.fit(
            X_augmented, Y_augmented,
            validation_data=(X_val, Y_val),
            batch_size=BATCH_SIZE,
            epochs=EPOCHS,
            callbacks=callbacks
        )
        
        plt.figure(figsize=(15, 5))
        
        plt.subplot(1, 3, 1)
        plt.plot(history.history['loss'], label='Train')
        plt.plot(history.history['val_loss'], label='Validation')
        plt.title('Loss')
        plt.xlabel('Epoch')
        plt.legend()
        
        plt.subplot(1, 3, 2)
        plt.plot(history.history['accuracy'], label='Train')
        plt.plot(history.history['val_accuracy'], label='Validation')
        plt.title('Accuracy')
        plt.xlabel('Epoch')
        plt.legend()
        
        plt.subplot(1, 3, 3)
        plt.plot(history.history['dice_coefficient'], label='Train')
        plt.plot(history.history['val_dice_coefficient'], label='Validation')
        plt.title('Dice Coefficient')
        plt.xlabel('Epoch')
        plt.legend()
        
        plt.tight_layout()
        plt.savefig(os.path.join(BASE_DIR, 'training_history_v2.png'))
        
        print("Évaluation du modèle...")
        evaluation = model.evaluate(X_val, Y_val)
        metrics = model.metrics_names
        for i, metric in enumerate(metrics):
            print(f"{metric}: {evaluation[i]}")
        
        print("Génération des prédictions de validation...")
        Y_pred_val = model.predict(X_val)
        
        os.makedirs(os.path.join(BASE_DIR, 'validation_results_v2'), exist_ok=True)
        
        num_samples = min(5, len(X_val))
        for i in range(num_samples):
            binary_pred = (Y_pred_val[i] > THRESHOLD).astype(np.uint8)
            
            visualize_results(
                X_val[i],
                Y_val[i],
                binary_pred,
                f"Seuil: {THRESHOLD}",
                os.path.join(BASE_DIR, f'validation_results_v2/sample_{i}.png')
            )
            
            save_prediction_overlay(
                X_val[i],
                binary_pred,
                os.path.join(BASE_DIR, f'validation_results_v2/overlay_{i}.png')
            )
    
    print("Traitement terminé!")

if __name__ == "__main__":
    try:
        main()
    except Exception as e:
        print(f"Une erreur s'est produite: {e}")
        import traceback
        traceback.print_exc()
