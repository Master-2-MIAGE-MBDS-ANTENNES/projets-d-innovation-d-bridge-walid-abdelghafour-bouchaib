import os
import cv2
import numpy as np
import matplotlib.pyplot as plt
from sklearn.cluster import KMeans

def detect_annotation_colors(image_path, base_color_hex="#aa0003", k=5):
    image = cv2.imread(image_path)
    
    if image is None:
        print(f"Impossible de charger l'image: {image_path}")
        return []
    
    base_r = int(base_color_hex[1:3], 16)
    base_g = int(base_color_hex[3:5], 16)
    base_b = int(base_color_hex[5:7], 16)
    base_color = np.array([base_b, base_g, base_r])
    
    pixels = image.reshape(-1, 3)
    
    non_gray_pixels = []
    for pixel in pixels:
        b, g, r = pixel
        if not (abs(r - g) < 15 and abs(r - b) < 15 and abs(g - b) < 15):
            if 10 < r < 245 or 10 < g < 245 or 10 < b < 245:
                non_gray_pixels.append([b, g, r])
    
    if len(non_gray_pixels) < 100:
        print(f"Pas assez de pixels colorés dans l'image, utilisation de la couleur de base")
        return [base_color]
    
    non_gray_pixels = np.array(non_gray_pixels)
    
    kmeans = KMeans(n_clusters=k, n_init=10, random_state=42)
    kmeans.fit(non_gray_pixels)
    
    colors = kmeans.cluster_centers_.astype(int)
    
    distances = [np.sqrt(np.sum((color - base_color)**2)) for color in colors]
    sorted_indices = np.argsort(distances)
    sorted_colors = colors[sorted_indices]
    
    print("Couleurs dominantes (BGR) dans l'image, triées par proximité avec #aa0003:")
    for i, color in enumerate(sorted_colors):
        b, g, r = color
        hex_color = "#{:02x}{:02x}{:02x}".format(r, g, b)
        print(f"Couleur {i+1}: BGR({b}, {g}, {r}) / RGB({r}, {g}, {b}) / HEX: {hex_color} - Distance: {distances[sorted_indices[i]]:.1f}")
    
    annotation_colors = []
    for color in sorted_colors:
        b, g, r = color
        distance = np.sqrt(np.sum((color - base_color)**2))
        if distance < 100 or (r > b + 50 and r > g + 50):
            annotation_colors.append(color)
    
    if not annotation_colors:
        annotation_colors.append(sorted_colors[0])
    
    return annotation_colors

def create_mask_from_colors(image_path, output_path, colors, tolerance=30):
    image = cv2.imread(image_path)
    
    if image is None:
        print(f"Impossible de charger l'image: {image_path}")
        return False
    
    height, width = image.shape[:2]
    mask = np.zeros((height, width), dtype=np.uint8)
    
    for color in colors:
        color_mask = np.zeros((height, width), dtype=np.uint8)
        
        for y in range(height):
            for x in range(width):
                pixel = image[y, x]
                distance = np.sqrt(np.sum((pixel - color)**2))
                if distance < tolerance:
                    color_mask[y, x] = 255
        
        hsv = cv2.cvtColor(image, cv2.COLOR_BGR2HSV)
        
        target_pixel = np.uint8([[color]])
        target_hsv = cv2.cvtColor(target_pixel, cv2.COLOR_BGR2HSV)[0][0]
        
        h_value = target_hsv[0]
        s_value = target_hsv[1]
        v_value = target_hsv[2]
        
        if h_value < 15 or h_value > 165:
            lower_hsv1 = np.array([0, max(0, s_value - 50), max(0, v_value - 50)])
            upper_hsv1 = np.array([15, 255, 255])
            mask_hsv1 = cv2.inRange(hsv, lower_hsv1, upper_hsv1)
            
            lower_hsv2 = np.array([165, max(0, s_value - 50), max(0, v_value - 50)])
            upper_hsv2 = np.array([180, 255, 255])
            mask_hsv2 = cv2.inRange(hsv, lower_hsv2, upper_hsv2)
            
            mask_hsv = cv2.bitwise_or(mask_hsv1, mask_hsv2)
        else:
            lower_hsv = np.array([max(0, h_value - 10), max(0, s_value - 50), max(0, v_value - 50)])
            upper_hsv = np.array([min(180, h_value + 10), 255, 255])
            mask_hsv = cv2.inRange(hsv, lower_hsv, upper_hsv)
        
        color_mask = cv2.bitwise_or(color_mask, mask_hsv)
        
        mask = cv2.bitwise_or(mask, color_mask)
    
    kernel = np.ones((3, 3), np.uint8)
    mask = cv2.morphologyEx(mask, cv2.MORPH_OPEN, kernel)
    mask = cv2.morphologyEx(mask, cv2.MORPH_CLOSE, kernel)
    
    contours, _ = cv2.findContours(mask, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
    for contour in contours:
        area = cv2.contourArea(contour)
        if area < 10:
            cv2.drawContours(mask, [contour], -1, 0, -1)
    
    white_pixels = np.sum(mask > 0)
    percentage = (white_pixels / (height * width)) * 100
    print(f"Masque: {white_pixels} pixels détectés ({percentage:.4f}% de l'image)")
    
    if white_pixels < 10 and tolerance < 100:
        print(f"Très peu de pixels détectés. Essai avec tolérance={tolerance*1.5}")
        return create_mask_from_colors(image_path, output_path, colors, int(tolerance*1.5))
    
    cv2.imwrite(output_path, mask)
    
    return True

def process_all_images_adaptive(images_dir, output_dir, base_color="#aa0003", tolerance=30):
    os.makedirs(output_dir, exist_ok=True)
    
    image_files = [f for f in os.listdir(images_dir) if f.endswith(('.png', '.jpg', '.jpeg'))]
    
    for img_file in image_files:
        input_path = os.path.join(images_dir, img_file)
        
        mask_name = img_file.replace('.png', '_mask.png')
        output_path = os.path.join(output_dir, mask_name)
        
        print(f"\nTraitement de {img_file}...")
        
        annotation_colors = detect_annotation_colors(input_path, base_color)
        
        if not annotation_colors:
            print(f"Aucune couleur d'annotation trouvée dans {img_file}")
            continue
        
        if create_mask_from_colors(input_path, output_path, annotation_colors, tolerance):
            print(f"Masque créé: {output_path}")
        else:
            print(f"Échec de traitement: {input_path}")

def visualize_mask(image_path, mask_path, output_path=None):
    image = cv2.imread(image_path)
    mask = cv2.imread(mask_path, cv2.IMREAD_GRAYSCALE)
    
    if image is None or mask is None:
        print("Impossible de charger l'image ou le masque")
        return
    
    image_rgb = cv2.cvtColor(image, cv2.COLOR_BGR2RGB)
    
    overlay = image_rgb.copy()
    overlay[mask > 0] = [255, 0, 0]
    
    alpha = 0.7
    blended = cv2.addWeighted(image_rgb, 1 - alpha, overlay, alpha, 0)
    
    plt.figure(figsize=(15, 5))
    
    plt.subplot(1, 3, 1)
    plt.imshow(image_rgb)
    plt.title('Image originale')
    plt.axis('off')
    
    plt.subplot(1, 3, 2)
    plt.imshow(mask, cmap='gray')
    plt.title('Masque binaire')
    plt.axis('off')
    
    plt.subplot(1, 3, 3)
    plt.imshow(blended)
    plt.title('Superposition')
    plt.axis('off')
    
    plt.tight_layout()
    
    if output_path:
        plt.savefig(output_path)
        print(f"Visualisation sauvegardée: {output_path}")
    else:
        plt.show()

def process_single_image(image_path, output_path, base_color="#aa0003", tolerance=30):
    print(f"Traitement de {os.path.basename(image_path)}...")
    
    annotation_colors = detect_annotation_colors(image_path, base_color)
    
    if not annotation_colors:
        print("Aucune couleur d'annotation trouvée")
        return False
    
    success = create_mask_from_colors(image_path, output_path, annotation_colors, tolerance)
    
    if success:
        print(f"Masque créé: {output_path}")
    else:
        print("Échec de création du masque")
    
    return success

if __name__ == "__main__":
    BASE_DIR = "/Users/moneillon/Programmes/TPI-RQCL-DeepBridge/IACarotideU-Net/imagesdata"
    IMAGES_DIR = os.path.join(BASE_DIR, "masks")
    CORRECTED_MASKS_DIR = os.path.join(BASE_DIR, "corrected_masks")
    VISUALIZATION_DIR = os.path.join(BASE_DIR, "mask_verification")
    
    os.makedirs(CORRECTED_MASKS_DIR, exist_ok=True)
    os.makedirs(VISUALIZATION_DIR, exist_ok=True)
    
    process_all_images_adaptive(IMAGES_DIR, CORRECTED_MASKS_DIR, "#aa0003", tolerance=30)
    
    for i in range(10, 20):
        img_file = f"carotide{i}.png"
        img_path = os.path.join(IMAGES_DIR, img_file)
        mask_path = os.path.join(CORRECTED_MASKS_DIR, f"carotide{i}_mask.png")
        
        if os.path.exists(img_path) and os.path.exists(mask_path):
            output_path = os.path.join(VISUALIZATION_DIR, f"verify_carotide{i}.png")
            visualize_mask(img_path, mask_path, output_path)
    
    print("Traitement terminé!")
