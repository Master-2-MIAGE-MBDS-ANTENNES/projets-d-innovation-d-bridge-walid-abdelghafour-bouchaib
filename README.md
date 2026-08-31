# 🏥 DeepBridge — Plateforme d'Analyse des Carotides par IA

Plateforme médicale intelligente pour la **détection**, **segmentation** et **analyse de sténose** des artères carotides à partir d'images DICOM, avec **recommandation thérapeutique automatisée** basée sur les guidelines ESC/ESVS 2023 et AHA/ASA 2021.

> **📄 Note Importante :** Ce `README.md` se concentre sur le **guide d'installation et de déploiement technique** pour pouvoir lancer le projet à 100%. 
> Pour consulter les détails théoriques, l'architecture complète, l'état de l'art et les fonctionnalités cliniques, veuillez vous référer au rapport du projet : **[RAPPORT_TPI_DEEPBRIDGE.pdf](./RAPPORT_TPI_DEEPBRIDGE.pdf)** situé à la racine du projet.

---

## 📋 Table des matières

- [Architecture du projet](#-architecture-du-projet)
- [Prérequis](#-prérequis)
- [Installation complète](#-installation-complète)
  - [1. Cloner le dépôt](#1-cloner-le-dépôt)
  - [2. Serveur API Python](#2-serveur-api-python-api_server)
  - [3. Application C# Windows](#3-application-c-windows)
- [Lancement du projet](#-lancement-du-projet)
- [Modules IA (entraînement)](#-modules-ia-entraînement)
- [Structure du projet](#-structure-du-projet)
- [Technologies utilisées](#-technologies-utilisées)
- [Auteurs](#-auteurs)

---

## 🏗 Architecture du projet

```
┌──────────────────────────────────────────────────────────┐
│              Application Windows (C# / .NET 8)           │
│   ┌──────────┐  ┌──────────────┐  ┌──────────────────┐  │
│   │ MainForm │  │DicomViewer   │  │  RenderDicomForm  │  │
│   │ (Scan    │  │(Affichage    │  │  (Reconstruction  │  │
│   │  DICOM)  │  │ + Analyse IA)│  │   3D OpenGL)      │  │
│   └──────────┘  └──────┬───────┘  └──────────────────┘  │
│                        │ HTTP                            │
│         CUDA/ILGPU ────┤                                 │
│         (GPU accel.)   │                                 │
└────────────────────────┼─────────────────────────────────┘
                         │
                         ▼
┌──────────────────────────────────────────────────────────┐
│              API FastAPI (Python)                         │
│   ┌─────────────┐  ┌────────────┐  ┌─────────────────┐  │
│   │ /api/analyze │  │/api/stenosis│ │ /api/recommend  │  │
│   │ (YOLOv8-Seg)│  │(NASCET/ECST)│ │(Thérapeutique)  │  │
│   └─────────────┘  └────────────┘  └─────────────────┘  │
└──────────────────────────────────────────────────────────┘
```

---

## ⚙ Prérequis

### Système
- **Windows 10/11** (64-bit)
- **GPU NVIDIA** avec CUDA (recommandé, fonctionne en CPU mais plus lent)

### Logiciels requis
| Logiciel | Version | Téléchargement |
|----------|---------|----------------|
| .NET SDK | 8.0+ | https://dotnet.microsoft.com/download/dotnet/8.0 |
| Python | 3.10+ | https://www.python.org/downloads/ |
| Git | 2.x+ | https://git-scm.com/downloads |
| CUDA Toolkit | 11.8+ | https://developer.nvidia.com/cuda-downloads |
| Visual Studio 2022 | (optionnel) | https://visualstudio.microsoft.com/ |

### Fichier modèle YOLOv8 (obligatoire)

Le modèle pré-entraîné `best.pt` doit être placé à cet emplacement :
```
IADetectionCarotide/runs/segment/runs_seg/carotid_seg/weights/best.pt
```

> ⚠️ Ce fichier n'est pas inclus dans le dépôt Git (trop volumineux). Contactez l'équipe pour l'obtenir ou ré-entraînez le modèle avec les scripts fournis dans `IADetectionCarotide/`.

---

## 🚀 Installation complète

### 1. Cloner le dépôt

```bash
git clone https://github.com/Master-2-MIAGE-MBDS/projets-d-innovation-24-25-rocamora-quatela-lafaire-canavaggio.git
cd projets-d-innovation-24-25-rocamora-quatela-lafaire-canavaggio
```

---

### 2. Serveur API Python (`api_server`)

Le serveur FastAPI fournit les endpoints d'IA (détection, segmentation, sténose, recommandation).

#### a) Créer un environnement virtuel

```bash
python -m venv .venv
```

#### b) Activer l'environnement

```powershell
# PowerShell
.\.venv\Scripts\Activate.ps1

# CMD
.\.venv\Scripts\activate.bat
```

#### c) Installer les dépendances

```bash
pip install -r api_server/requirements.txt
```

#### d) Installer PyTorch avec support CUDA (recommandé)

Si vous avez un GPU NVIDIA, installez PyTorch avec CUDA pour des performances optimales :

```bash
# CUDA 11.8
pip install torch torchvision --index-url https://download.pytorch.org/whl/cu118

# CUDA 12.1
pip install torch torchvision --index-url https://download.pytorch.org/whl/cu121
```

Si vous n'avez pas de GPU :
```bash
pip install torch torchvision --index-url https://download.pytorch.org/whl/cpu
```

#### e) Lancer le serveur API

```bash
uvicorn api_server.main:app --host 0.0.0.0 --port 8000 --reload
```

✅ Le serveur est prêt quand vous voyez :
```
API prête sur http://0.0.0.0:8000
Documentation Swagger: http://localhost:8000/docs
```

#### f) Vérifier le fonctionnement

Ouvrez dans votre navigateur : **http://localhost:8000/docs**

Vous devriez voir la documentation Swagger interactive avec les endpoints :
- `POST /api/analyze` — Analyse complète (détection + segmentation)
- `POST /api/stenosis` — Calcul NASCET/ECST
- `POST /api/recommend` — Recommandation thérapeutique
- `GET /api/health` — État du serveur

---

### 3. Application C# Windows

L'application de bureau Windows permet de charger des dossiers DICOM, visualiser les images, lancer l'analyse IA et générer des rapports cliniques.

#### a) Restaurer les dépendances NuGet

```bash
cd DeepBridgeWindowsAppCore
dotnet restore
```

#### b) Compiler le projet

```bash
dotnet build --configuration Release
```

#### c) Lancer l'application

```bash
dotnet run --configuration Release
```

> **Alternative avec Visual Studio 2022** : Ouvrez le fichier `DeepBridgeWindowsAppCore.csproj` dans Visual Studio et appuyez sur `F5`.

---

## 🎯 Lancement du projet

Pour utiliser le projet complet, vous devez lancer **les deux composants** :

### Étape 1 — Démarrer le serveur API (Terminal 1)

```powershell
cd "chemin/vers/le/projet"
.\.venv\Scripts\Activate.ps1
uvicorn api_server.main:app --host 0.0.0.0 --port 8000 --reload
```

### Étape 2 — Démarrer l'application C# (Terminal 2)

```powershell
cd "chemin/vers/le/projet/DeepBridgeWindowsAppCore"
dotnet run
```

### Utilisation

1. L'application s'ouvre avec **MainForm** — cliquez sur **Parcourir** pour sélectionner un dossier contenant des fichiers DICOM
2. L'arborescence des séries DICOM s'affiche dans le panneau gauche
3. Double-cliquez sur une série pour ouvrir le **DicomViewer**
4. Dans le viewer, cliquez sur **Analyser (IA)** pour lancer la détection/segmentation des carotides
5. Les résultats (bounding boxes, masques de segmentation) s'affichent sur l'image
6. Cliquez sur **Rapport clinique** pour générer un rapport avec recommandation thérapeutique
7. Utilisez le bouton **3D** pour visualiser la reconstruction volumétrique OpenGL

---

## 🧠 Modules IA (entraînement)

Ces modules sont utilisés pour **entraîner** les modèles IA. Ils ne sont **pas nécessaires** pour utiliser l'application.

### IADetectionCarotide — Détection & Segmentation YOLOv8

```bash
cd IADetectionCarotide
pip install -r requirements.txt

# Entraîner le modèle YOLOv8-Seg
python train_yoloseg.py

# Tester la détection
python detect_carotide.py --source chemin/vers/image.png
```

### IACarotideU-Net — Segmentation U-Net (module alternatif)

```bash
cd IACarotideU-Net
pip install -r requirements.txt

# Entraîner le modèle U-Net
cd imagesdata
python carotid_segmentation_trainer.py

# Prédire avec un modèle entraîné
python u_net_predict.py
```

---

## 📂 Structure du projet

```
📦 projet-deepbridge/
│
├── 📁 DeepBridgeWindowsAppCore/     ← Application C# Windows (.NET 8)
│   ├── 📁 CUDA/                     ← Traitement GPU (ILGPU)
│   │   ├── CudaBatchProcessor.cs
│   │   ├── CudaDicomProcessor.cs
│   │   └── CudaProcessor.cs
│   ├── 📁 Dicom/                    ← Lecture & gestion DICOM
│   │   ├── CarotidApiClient.cs      ← Client HTTP vers l'API Python
│   │   ├── Dicom3D.cs               ← Reconstruction 3D
│   │   ├── DicomDisplayManager.cs
│   │   ├── DicomImageProcessor.cs
│   │   ├── DicomObject.cs
│   │   ├── DicomReader.cs
│   │   └── FoDicomFolderScanner.cs
│   ├── 📁 UI/                       ← Thème visuel
│   │   └── UiTheme.cs
│   ├── 📁 Utils/                    ← Utilitaires
│   │   ├── CoreExtension.cs
│   │   └── CsvPatientDataProvider.cs
│   ├── MainForm.cs                  ← Écran principal (scan dossiers)
│   ├── DicomViewerForm.cs           ← Visualisateur DICOM + analyse IA
│   ├── RenderDicomForm.cs           ← Rendu 3D OpenGL
│   ├── ClinicalReportForm.cs        ← Rapport clinique
│   ├── PatientContextForm.cs        ← Saisie contexte patient
│   ├── Program.cs                   ← Point d'entrée
│   └── DeepBridgeWindowsAppCore.csproj
│
├── 📁 api_server/                   ← API FastAPI (Python)
│   ├── main.py                      ← Endpoints REST
│   ├── config.py                    ← Configuration
│   ├── models.py                    ← Wrapper YOLOv8
│   ├── preprocessing.py             ← Prétraitement images
│   ├── stenosis.py                  ← Calcul NASCET/ECST
│   ├── recommender.py               ← Moteur de recommandation
│   ├── schemas.py                   ← Modèles Pydantic
│   └── requirements.txt
│
├── 📁 IADetectionCarotide/          ← Entraînement YOLOv8-Seg
│   ├── train_yoloseg.py
│   ├── detect_carotide.py
│   ├── process_dicom.py
│   ├── convert_annotations.py
│   ├── convert_masks_to_yoloseg.py
│   ├── runs/segment/.../best.pt     ← Poids du modèle (non Git)
│   └── requirements.txt
│
├── 📁 IACarotideU-Net/              ← Entraînement U-Net
│   ├── imagesdata/
│   │   ├── carotid_segmentation_trainer.py
│   │   ├── carotid_segmentation_model.py
│   │   └── u_net_predict.py
│   └── requirements.txt
│
├── 📁 resources/                    ← Données cliniques
│   └── BaseCarotideAnonymisée.csv
│
├── .gitignore
└── README.md
```

---

## 🛠 Technologies utilisées

### Application de bureau
| Technologie | Usage |
|-------------|-------|
| **C# / .NET 8** | Langage et framework principal |
| **Windows Forms** | Interface graphique |
| **ILGPU** | Accélération GPU CUDA depuis C# |
| **OpenTK 4.9** | Rendu 3D OpenGL |
| **fo-dicom 5.2** | Lecture des fichiers DICOM |
| **EvilDICOM 3.0** | Extraction des métadonnées DICOM |

### API IA
| Technologie | Usage |
|-------------|-------|
| **Python 3.10+** | Langage backend IA |
| **FastAPI** | Framework API REST |
| **YOLOv8-Seg** (Ultralytics) | Détection + segmentation des carotides |
| **PyTorch** | Framework deep learning |
| **OpenCV** | Traitement d'image |
| **NumPy** | Calcul numérique |

### Modèles IA entraînés
| Modèle | Tâche |
|--------|-------|
| **YOLOv8-Seg** | Détection & segmentation des carotides (modèle principal) |
| **U-Net** | Segmentation sémantique (modèle alternatif TensorFlow) |

---

## 🩺 Fonctionnalités cliniques

- **Calcul automatique NASCET/ECST** — Scores de sténose standardisés
- **Classification de sévérité** — Légère / Modérée / Sévère / Occlusion
- **Recommandation thérapeutique** — Chirurgie (CEA/CAS) vs traitement médical
- **Estimation des risques** — Taux de réussite, risque de complication, risque AVC à 5 ans
- **Rapport clinique exportable** — Format texte structuré
- **Reconstruction 3D** — Visualisation volumétrique des séries DICOM

---

## 👥 Auteurs et Membres du projet

**Titre du rapport associé :** RAPPORT TPI DEEPBRIDGE

**Membres de l'équipe :**
- **ELMOBARAKY Abdelghafour**
- **NAMIR Bouchaib**
- **BOUGHEDDA Walid**

*(Avec la contribution de l'équipe initiale : Rocamora, Quatela, Lafaire, Canavaggio - Master 2 MIAGE MBDS 2024-2025)*
