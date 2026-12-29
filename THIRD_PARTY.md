# Composants tiers de la V1

Les sources et notices fournies par les éditeurs restent associées à leurs composants. Aucune licence générale n’est attribuée ici au code original d’Orion4D.

| Composant | Origine et fichiers |
| --- | --- |
| Moteur ComfyUI 0.46.0 | [ComfyUI](https://github.com/Comfy-Org/ComfyUI), sous-ensemble des sources dans [Core](Core), [licence GPL v3](Core/LICENSE) |
| Kandinsky ImageSR | [Référence](https://github.com/kandinskylab/kandinsky-image-sr), [notice MIT du module](Engine/Orion4D_Upscaler_Pro/LICENSE) |
| CPython 3.13.11 | [Python](https://www.python.org/), `python/LICENSE.txt` dans l’archive |
| .NET Desktop 9.0.23 (installation directe), 9.0.5 (archive initiale) | [Runtime .NET](https://github.com/dotnet/runtime), `dotnet/LICENSE.txt` et `dotnet/ThirdPartyNotices.txt` |
| PyTorch 2.12.0+cu130 et bibliothèques NVIDIA | [PyTorch](https://pytorch.org/), [CUDA](https://developer.nvidia.com/cuda-toolkit), répertoire `python/Lib/site-packages/torch` et métadonnées des distributions |
| Visual C++ | Microsoft Visual C++ Runtime x64 dans `desktop` |
| SAM 2 | [facebookresearch/sam2](https://github.com/facebookresearch/sam2/tree/2b90b9f5ceec907a1c18123530e92e794ad901a4) |
| Autres dépendances Python | [Inventaire de l’archive initiale](docs/runtime-versions.txt), [installation directe](scripts/direct.json), licences dans les dossiers `*.dist-info` de la distribution |

Les fichiers de vocabulaire et les paramètres des tokeniseurs font partie du moteur. Les poids IA sont externes. Le [catalogue](Engine/catalog.json) indique les pages des éditeurs, les versions de téléchargement et les empreintes des fichiers. Les conditions d’utilisation des modèles dépendent de chaque éditeur.
