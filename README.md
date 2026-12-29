# Orion4D Upscaler Pro · V1

[Français](#français) · [English](#english)

**FR** · Retouchez, restaurez et agrandissez vos photos par IA sur votre PC Windows. Sélectionnez un objet en un clic, comparez le résultat à l’original et exportez un PSD à calques.

**EN** · Edit, restore and upscale photos with AI on your Windows PC. Select an object with a click, compare your edit with the original and export a layered PSD.

## Français

Orion4D Upscaler Pro associe une interface Windows en français et en anglais à un moteur ComfyUI embarqué. Aucun serveur à démarrer, aucun workflow à importer.

<img width="2540" height="1360" alt="image" src="https://github.com/user-attachments/assets/32281f20-0fdb-4f61-89e0-343038d42a96" />


### Installation sous Windows

Prévoyez Windows x64, un GPU NVIDIA avec un pilote compatible CUDA 13, et environ **9 Go disponibles avant les modèles**. La configuration de référence est une RTX 4060 Ti 16 Go. Le premier chargement peut prendre plusieurs minutes.

1. Téléchargez et extrayez le **ZIP WebSetup** de la V1 ou clonez le dépôt avec GitHub Desktop dans un chemin court et accessible en écriture, par exemple `D:\Orion`.
2. Double-cliquez sur **[Installer_Python.bat](Installer_Python.bat)**. Laissez la fenêtre ouverte pendant le téléchargement d’environ **2,4 Go** et l’installation. PyTorch représente à lui seul près de 1,93 Go.
3. Double-cliquez sur **[Lancer_Orion.bat](Lancer_Orion.bat)**. Sélectionnez une bibliothèque de modèles existante ou choisissez les fonctions à installer.

Le script télécharge Python 3.13.11 depuis python.org, .NET Desktop 9 depuis Microsoft, PyTorch et torchvision CUDA 13 depuis PyTorch, SAM 2 depuis le dépôt de Meta et les autres paquets depuis PyPI. Il vérifie les empreintes des fichiers avant utilisation. Les URL et empreintes sont dans [le manifeste](scripts/direct.json) et [le script PowerShell](scripts/Installer-Python.ps1).

L’application et les bibliothèques Visual C++ se trouvent dans [desktop](desktop). L’installation crée un dossier autonome dans `dist\Orion4D_Portable`. Le Python du système reste intact. Aucun SDK, compte GitHub ou serveur ComfyUI à configurer. L’application Windows est non signée.

### Réutiliser les téléchargements hors ligne

Après une première installation, copiez le dépôt et son cache `archives\direct` sur un autre PC. Depuis la racine du dépôt, exécutez `.\Installer_Python.bat -Offline` dans PowerShell. Vous pouvez aussi copier directement le dossier complet `dist\Orion4D_Portable` et lancer `Orion4D_Upscaler_Pro.exe`. Les poids des modèles restent séparés.

Une fois l’installation vérifiée, vous pouvez supprimer le cache pour libérer environ 2,4 Go si vous ne prévoyez pas de réinstallation hors ligne.

### Choisir les modèles

Le bouton **Modèles** affiche le nombre de fichiers détectés. Choisissez le dossier parent qui contient `diffusion_models`, `text_encoders`, `vae`, etc. Vous pouvez partager la bibliothèque d’une installation ComfyUI existante. Les fichiers sont utilisés sur place.

| Usage | Modèles | Volume depuis un dossier vide |
| --- | --- | ---: |
| Retouche et sélection | Qwen Image 2.1 Turbo + SAM 2.1 Tiny | 17,36 Go |
| Agrandissement | SeedVR2 + FLUX.2 Klein + FaceXLib | 19,04 Go |
| Agrandissement | Kandinsky ImageSR + FLUX.2 Klein + FaceXLib | 18,30 Go |
| Toutes les fonctions | 13 fichiers, composants communs comptés une fois | 44,50 Go |

Le téléchargement des modèles démarre à votre demande. Orion vérifie les nouvelles installations par SHA-256. Les fichiers existants sont détectés par leur nom et leur taille. [Guide des téléchargements et sources](LIRE-MOI.txt).

### Première retouche

1. Ouvrez une image et choisissez **Éditer · Qwen**.
2. Appuyez sur **S** puis cliquez sur l’objet. Un clic droit exclut une zone. Ajustez la sélection avec **B** (pinceau), **E** (gomme), **R** (cadre) ou **M** (contours).
3. Activez **Inpainting local HD**. Commencez à 1 024 px avec 25 % de contexte. Décrivez le changement et lancez **Aperçu**, puis **Retoucher**.
4. Faites glisser le séparateur avant/après. Le PNG et le PSD à calques facultatif sont enregistrés dans `output_orion` ou le dossier choisi.

Pour restaurer une photo, ouvrez **Agrandir** et essayez le préréglage **Photo ancienne**. Conservez toujours l’original. Les modèles génératifs peuvent modifier les détails ou les traits d’un visage.

### Dépannage

- **Téléchargement interrompu** — relancez le script. Il réutilise les fichiers vérifiés et tente de reprendre les transferts partiels. Si une empreinte est invalide ou si le serveur refuse la reprise, déplacez uniquement le fichier signalé, puis relancez.
- **Échec de l’installation** — vérifiez l’espace disponible et utilisez un chemin court. Une fois le script fermé, les dossiers temporaires `dist\setup-*` d’une installation interrompue peuvent être retirés. Conservez votre dossier portable et vos modèles.
- **Mémoire insuffisante** — fermez les autres applications GPU, laissez le cache Qwen sur Auto et réduisez la résolution. Le bouton **Libérer la VRAM d’Orion** arrête le moteur privé.
- **Diagnostic** — consultez `Data\moteur.log` dans le dossier portable et le [guide détaillé](DEMARRAGE.md). L’installateur préserve une installation existante.

### Développement

Les sources de l’interface se trouvent dans [src](src), le moteur Orion dans [Engine](Engine), les composants ComfyUI dans [Core](Core) et les tests dans [tests](tests). Les poids IA, environnements Python et .NET et images utilisateur restent hors du dépôt.

Après installation de la V1 et du SDK .NET 9 x64, fermez Orion puis exécutez depuis la racine du dépôt sous PowerShell.

```powershell
.\scripts\Construire.ps1
.\dist\Orion4D_Portable\python\python.exe -B tests\test_vram.py
.\dist\Orion4D_Portable\python\python.exe -s -X utf8 -B dist\Orion4D_Portable\tests\diagnostic.py
```

[Versions de l’archive initiale](docs/runtime-versions.txt) · [Composants et licences](THIRD_PARTY.md) · [Notes de version](RELEASES.md)

## English

Orion4D Upscaler Pro combines a desktop interface in English and French with an embedded ComfyUI engine. Image processing runs locally. You can start editing without setting up a server or importing a workflow.

### Windows setup

You’ll need Windows x64, an NVIDIA GPU with a CUDA 13 compatible driver and about **9 GB of free space before downloading models**. The test system used a GeForce RTX 4060 Ti with 16 GB of VRAM. The first launch can take several minutes.

1. Extract the V1 **WebSetup ZIP** or clone the repository with GitHub Desktop. Choose a short, writable path such as `D:\Orion`.
2. Double-click **[Installer_Python.bat](Installer_Python.bat)**. Keep the window open while the installer downloads about **2.4 GB** and sets up the app. PyTorch alone accounts for about 1.93 GB.
3. Double-click **[Lancer_Orion.bat](Lancer_Orion.bat)**. To switch to English, close the initial model window and select **GB** in the top bar. Open **Models** to choose an existing library or download the files you need.

The installer fetches Python 3.13.11 from python.org, .NET Desktop 9 from Microsoft, CUDA 13 builds of PyTorch and torchvision from PyTorch, SAM 2 from Meta’s repository and the other packages from PyPI. It checks each download against the hashes in the [manifest](scripts/direct.json) and [PowerShell installer](scripts/Installer-Python.ps1).

The [desktop](desktop) folder contains the Windows app and Visual C++ libraries. The installer creates a self-contained folder at `dist\Orion4D_Portable` and leaves your system Python untouched. No SDK, GitHub account or separate ComfyUI installation is required. The Windows app is unsigned.

### Offline installation

After the first installation, copy the repository and its `archives\direct` cache to another PC. Run `.\Installer_Python.bat -Offline` in PowerShell from the repository root. Alternatively, copy the entire `dist\Orion4D_Portable` folder and start `Orion4D_Upscaler_Pro.exe`. Model weights are stored separately.

Once the app works, you can delete the download cache to recover about 2.4 GB if you don’t need it for offline installation.

### Choose your models

**Models** shows how many files Orion detected. Select the parent directory containing `diffusion_models`, `text_encoders` and `vae`. Orion can use an existing ComfyUI model library without copying the files.

| Task | Models | Download for an empty library |
| --- | --- | ---: |
| Editing and selection | Qwen Image 2.1 Turbo + SAM 2.1 Tiny | 17.36 GB |
| Upscaling | SeedVR2 + FLUX.2 Klein + FaceXLib | 19.04 GB |
| Upscaling | Kandinsky ImageSR + FLUX.2 Klein + FaceXLib | 18.30 GB |
| All features | 13 files, counting shared components once | 44.50 GB |

Model downloads start only when you request them. Orion verifies new downloads using SHA-256 and identifies existing files by name and size. See the [download guide and sources in French](LIRE-MOI.txt).

### Make your first edit

1. Open a photo and select **Edit · Qwen**.
2. Press **S** and click an object. Right-click to exclude an area. Refine the selection with **B** for the brush, **E** for the eraser, **R** for a rectangle or **M** for mask edges.
3. Enable local HD inpainting. Start at 1,024 px with 25% context. Describe the change, choose **Preview**, then **Edit**.
4. Drag the divider to compare the result with the original. Orion saves the PNG and optional layered PSD in `output_orion` or your chosen folder.

For restoration, open **Upscale** and try the **Old photo** preset. Keep the original, as generative models can change facial features or other details.

### Troubleshooting

- **Interrupted download** — Run the installer again. It reuses verified files and attempts to resume partial downloads. If a checksum fails or the server refuses to resume, move only the file named in the error and retry.
- **Installation failed** — Check free space and use a short path. After closing the installer, you can remove temporary `dist\setup-*` folders left by interrupted installations. Keep your portable folder and model library.
- **Out of GPU memory** — Close other GPU applications, leave the Qwen cache on Auto and lower the resolution. **Release Orion VRAM** stops the local engine.
- **Diagnostics** — Check `Data\moteur.log` in the portable folder or see the [detailed French guide](DEMARRAGE.md). The installer preserves existing installations.

### Development

The repository includes the [desktop UI source](src), [Orion engine](Engine), [ComfyUI components](Core) and [tests](tests). Model weights, Python and .NET runtimes and user images stay outside the repository.

Install V1 and the .NET 9 x64 SDK, close Orion and run these commands from the repository root in PowerShell.

```powershell
.\scripts\Construire.ps1
.\dist\Orion4D_Portable\python\python.exe -B tests\test_vram.py
.\dist\Orion4D_Portable\python\python.exe -s -X utf8 -B dist\Orion4D_Portable\tests\diagnostic.py
```

[Original archive versions](docs/runtime-versions.txt) · [Components and licenses](THIRD_PARTY.md) · [Release notes](RELEASES.md)
