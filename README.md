# Orion4D Magnific · V1

**Retouchez une zone, restaurez une photo ou agrandissez une image sur votre PC.** Orion4D Magnific associe une interface Windows en français et en anglais à un moteur ComfyUI embarqué. Aucun serveur à démarrer, aucun workflow à importer.

![Comparaison dans Orion4D Magnific, du disque rouge au velours bleu avec le carré de droite préservé](docs/orion.png)

## Installation sous Windows

Prévoyez Windows x64, un GPU NVIDIA avec un pilote compatible CUDA 13, et environ **9 Go disponibles avant les modèles**. La configuration de référence est une RTX 4060 Ti 16 Go. Le premier chargement peut prendre plusieurs minutes.

1. Clonez le dépôt avec GitHub Desktop ou extrayez **Code → Download ZIP** dans un chemin court et accessible en écriture, par exemple `D:\Orion`.
2. Double-cliquez sur **[Installer_Python.bat](Installer_Python.bat)**. Laissez la fenêtre ouverte pendant le téléchargement d’environ **2,4 Go** et l’installation. PyTorch représente à lui seul près de 1,93 Go.
3. Double-cliquez sur **[Lancer_Orion.bat](Lancer_Orion.bat)**. Sélectionnez une bibliothèque de modèles existante ou choisissez les fonctions à installer.

Le script télécharge Python 3.13.11 depuis python.org, .NET Desktop 9 depuis Microsoft, PyTorch et torchvision CUDA 13 depuis PyTorch, SAM 2 depuis le dépôt de Meta et les autres paquets depuis PyPI. Il vérifie les empreintes des fichiers avant utilisation. Les URL et empreintes sont dans [le manifeste](scripts/direct.json) et [le script PowerShell](scripts/Installer-Python.ps1).

L’application et les bibliothèques Visual C++ se trouvent dans [desktop](desktop). L’installation crée un dossier autonome dans `dist\Orion4D_Portable`. Le Python du système reste intact. Aucun SDK, compte GitHub ou serveur ComfyUI à configurer. L’application Windows est non signée.

### Réutiliser les téléchargements hors ligne

Après une première installation, copiez le dépôt et son cache `archives\direct` sur un autre PC. Depuis la racine du dépôt, exécutez `.\Installer_Python.bat -Offline` dans PowerShell. Vous pouvez aussi copier directement le dossier complet `dist\Orion4D_Portable` et lancer `Orion4D_Magnific.exe`. Les poids des modèles restent séparés.

Une fois l’installation vérifiée, vous pouvez supprimer le cache pour libérer environ 2,4 Go si vous ne prévoyez pas de réinstallation hors ligne.

## Choisir les modèles

Le bouton **Modèles** affiche le nombre de fichiers détectés. Choisissez le dossier parent qui contient `diffusion_models`, `text_encoders`, `vae`, etc. Vous pouvez partager la bibliothèque d’une installation ComfyUI existante. Les fichiers sont utilisés sur place.

| Usage | Modèles | Volume depuis un dossier vide |
| --- | --- | ---: |
| Retouche et sélection | Qwen Image 2.1 Turbo + SAM 2.1 Tiny | 17,36 Go |
| Agrandissement | SeedVR2 + FLUX.2 Klein + FaceXLib | 19,04 Go |
| Agrandissement | Kandinsky ImageSR + FLUX.2 Klein + FaceXLib | 18,30 Go |
| Toutes les fonctions | 13 fichiers, composants communs comptés une fois | 44,50 Go |

Le téléchargement des modèles démarre à votre demande. Orion vérifie les nouvelles installations par SHA-256. Les fichiers existants sont détectés par leur nom et leur taille. [Guide des téléchargements et sources](LIRE-MOI.txt).

## Première retouche

1. Ouvrez une image et choisissez **Éditer · Qwen**.
2. Appuyez sur **S** puis cliquez sur l’objet. Un clic droit exclut une zone. Ajustez la sélection avec **B** (pinceau), **E** (gomme), **R** (cadre) ou **M** (contours).
3. Activez **Inpainting local HD**. Commencez à 1 024 px avec 25 % de contexte. Décrivez le changement et lancez **Aperçu**, puis **Retoucher**.
4. Faites glisser le séparateur avant/après. Le PNG et le PSD à calques facultatif sont enregistrés dans `output_orion` ou le dossier choisi.

Pour restaurer une photo, ouvrez **Agrandir** et essayez le préréglage **Photo ancienne**. Conservez toujours l’original. Les modèles génératifs peuvent modifier les détails ou les traits d’un visage.

## Dépannage

- **Téléchargement interrompu** — relancez le script. Il réutilise les fichiers vérifiés et tente de reprendre les transferts partiels. Si une empreinte est invalide ou si le serveur refuse la reprise, déplacez uniquement le fichier signalé, puis relancez.
- **Échec de l’installation** — vérifiez l’espace disponible et utilisez un chemin court. Une fois le script fermé, les dossiers temporaires `dist\setup-*` d’une installation interrompue peuvent être retirés. Conservez votre dossier portable et vos modèles.
- **Mémoire insuffisante** — fermez les autres applications GPU, laissez le cache Qwen sur Auto et réduisez la résolution. Le bouton **Libérer la VRAM d’Orion** arrête le moteur privé.
- **Diagnostic** — consultez `Data\moteur.log` dans le dossier portable et le [guide détaillé](DEMARRAGE.md). L’installateur préserve une installation existante.

## Développement

Les sources de l’interface se trouvent dans [src](src), le moteur Orion dans [Engine](Engine), les composants ComfyUI dans [Core](Core) et les tests dans [tests](tests). Les poids IA, environnements Python et .NET et images utilisateur restent hors du dépôt.

Après installation de la V1 et du SDK .NET 9 x64, fermez Orion puis exécutez depuis la racine du dépôt sous PowerShell :

```powershell
.\scripts\Construire.ps1
.\dist\Orion4D_Portable\python\python.exe -B tests\test_vram.py
.\dist\Orion4D_Portable\python\python.exe -s -X utf8 -B dist\Orion4D_Portable\tests\diagnostic.py
```

[Versions embarquées](docs/runtime-versions.txt) · [Composants et licences](THIRD_PARTY.md) · [Notes de version](RELEASES.md)

## English quick start

On Windows x64 with a compatible NVIDIA driver, clone or extract this repository and run **Installer_Python.bat**, then **Lancer_Orion.bat**. The installer downloads about 2.4 GB directly from upstream providers and verifies the files. To install offline, transfer the populated `archives\direct` cache with the source tree and run `Installer_Python.bat -Offline`. Close the initial model window and choose **GB** in the top bar. Open **Models** to select an existing model directory or download the files you need.
