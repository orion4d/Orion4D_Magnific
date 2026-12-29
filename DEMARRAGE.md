# Orion4D Upscaler Pro Portable · Windows x64

1. Extrais tout le dossier dans un chemin court et accessible en écriture, par exemple D:\Orion. Conserve ensemble le programme, ses DLL et ses sous-dossiers.
2. Ouvre **Orion4D_Upscaler_Pro.exe**. Le premier démarrage du moteur peut prendre plusieurs minutes.
3. **Modèles** ouvre l’assistant. Sélectionne une bibliothèque existante ou un dossier vide. Clique sur l’usage souhaité et sur **Télécharger** pour obtenir les fichiers manquants. Le téléchargement ne démarre qu’à ta demande.
4. **Suspendre** conserve les fichiers partiels. **Actualiser** détecte les fichiers installés manuellement. Consulte [le guide de téléchargement](LIRE-MOI.txt) pour les volumes, les sources et les solutions en cas de problème.
5. Le dossier **output_orion** accueille les rendus. Le dossier **Data** contient les préférences, caches et journaux. Les chemins internes à la distribution restent relatifs. Si la lettre d’un lecteur externe change, sélectionne à nouveau sa bibliothèque.

Le programme inclut CPython 3.13, les bibliothèques IA, PyTorch CUDA 13.0, les modules du moteur ComfyUI 0.46 et .NET Desktop 9. Aucun serveur ComfyUI, venv, SDK .NET ou Python système à installer. Prévoir Windows x64, un GPU NVIDIA adapté et son pilote compatible CUDA 13.0. Configuration de référence RTX 4060 Ti 16 Go. Le logiciel est local et non signé. Pour changer de machine, copie le dossier complet ou extrais l’archive, puis reconnecte les modèles.

**GB** — Extract the complete folder to a short writable path. Run Orion4D_Upscaler_Pro.exe and click Models to point to your existing model directory. Hover over the count to see missing files. Keep the NVIDIA driver up to date. No separate ComfyUI, Python or .NET installation is needed.

## Vérification facultative depuis PowerShell

Depuis le dossier portable, la première commande consigne les chemins .NET dans Data/interface.log. La deuxième vérifie les imports locaux et la bibliothèque. La troisième calcule un vrai rendu SAM + Qwen et écrit les résultats dans check_output. Ferme d’abord les autres moteurs pour libérer la VRAM.

```powershell
.\Orion4D_Upscaler_Pro.exe --diagnostic
.\python\python.exe -s -X utf8 -B tests/diagnostic.py
.\python\python.exe -s -X utf8 -B tests/bench_local.py 1024
```

Les sources de l’interface et du moteur sont dans src, Engine et Core. Les licences et notices sont fournies avec les composants, notamment Core/LICENSE, python/LICENSE.txt, les répertoires dist-info de Python, dotnet/LICENSE.txt, dotnet/ThirdPartyNotices.txt et Engine/Orion4D_Upscaler_Pro/LICENSE.

## Affiner le masque

Crée une sélection avec SAM, le cadre ou le pinceau. Clique sur **Contours…** sous la photo ou appuie sur **M**.

- Déplace le premier curseur vers la gauche pour réduire la zone (érosion) ou vers la droite pour l’étendre (dilatation). Le rayon circulaire va de −48 à +48 px.
- **Adoucissement** règle la transition de 0 à 32 px après le changement de taille. Les valeurs sont exprimées en pixels du masque, dont le grand côté est limité à 4 096 px.
- Chaque aperçu repart du masque à l’ouverture du panneau. **Masque initial** sert à comparer. **Noir et blanc** montre les niveaux de sélection, du noir protégé au blanc sélectionné. Utilise la molette pour zoomer et glisse pour déplacer la vue.
- **↺** remet les curseurs à zéro. **Fermer** ou **Échap** abandonne les changements. **Appliquer** enregistre le masque ajusté et termine la série de points SAM. **Ctrl+Z** revient au masque précédent. Une sélection vide ne peut pas être validée.

Pour un liseré comme celui du disque rouge, commence par +8 px et 2 px d’adoucissement. Vérifie le contour en zoomant. Le réglage **Bord doux** du rendu Qwen intervient séparément. Mets-le à 0 pour conserver exactement la transition du masque à 100 % d’intensité.

**GB** — Press **M** or click **Edges…**. Negative values erode the mask and positive values dilate it. Adjust **Feather**, then compare with **Original mask** or inspect in **Black and white**. Click **Apply** to commit. Esc discards changes and Ctrl+Z undoes an applied adjustment.

## Sélection SAM et inpainting local HD

1. Ouvre la photo et choisis **Éditer · Qwen**. Active **SAM** (S). Clique sur l’objet à garder dans le masque. Les points verts incluent, les points orange au clic droit excluent. Affine le même objet par plusieurs clics. **Objet suivant** conserve le masque et commence une nouvelle sélection. Ctrl+Z restaure le masque précédent et termine la série de points. Le pinceau, le cadre et la gomme permettent les corrections.
2. Coche **Inpainting local HD** sous **Application**. Le mode impose Zone peinte et propose 1 536 px si le réglage était à 1 024. Une sélection est obligatoire. Le masque délimite les pixels modifiables. Pour effacer un objet, inclus son ombre. La marge de contexte ajoute des pixels visibles par le modèle, sans étendre le masque.
3. Commence avec 25 % de contexte et le cache Auto. La marge est calculée de chaque côté par rapport à la plus grande dimension de la sélection. Toutes les zones sélectionnées partagent un recadrage. Traite des objets très éloignés séparément pour conserver le bénéfice du zoom local. La résolution IA s’applique au recadrage. Le PNG et le PSD finaux conservent les dimensions de la source.
4. Décris la transformation dans la consigne. Teste **Aperçu**, puis **Retoucher**. Pour une modification globale, décoche Inpainting local HD et choisis Image entière.

Le moteur utilise le paquet sam2 du Python embarqué et models/sam2/sam2.1_hiera_tiny-fp16.safetensors. Le téléchargement est facultatif. Les points suivants réutilisent l’encodage de la photo. Une nouvelle image passe sur CPU si moins de 3 Gio sont disponibles, avec repli CPU en cas de saturation CUDA. Orion libère son modèle SAM avant Qwen. Ferme les autres moteurs ou libère leur VRAM avant le rendu HD.

### Smart selection and local editing

In Qwen, press S and click the object. Right-click to exclude an area. Select **Next object** to keep the current mask and add another object. Enable **Inpainting local HD**, start with 25% context and 1,536 px, enter a prompt and choose **Edit**. Context is visible to the model but protected in the final image.

Les modèles sont décrits dans [le catalogue](Engine/catalog.json).

## Langue, destination et sélection

Choisis **FR** ou **GB** en haut de la fenêtre. La langue et le dossier de sortie sont mémorisés. Le changement de langue conserve le texte saisi et les réglages. Les consignes prédéfinies envoyées au modèle restent en anglais.

**Dossier de sortie** et le bouton au-dessus de **PSD à calques** permettent de choisir la destination. Survole le nom pour lire le chemin complet. Le bouton **↺** rétablit **output_orion**, à côté du fichier EXE. Les anciens rendus ne sont pas déplacés. Si le dossier de l’application est en lecture seule, choisis un dossier accessible en écriture.

**Cadre (R)** ajoute une sélection rectangulaire au masque. Glisse avec le bouton droit pour retirer une zone. Échap annule un tracé en cours, Ctrl+Z annule une opération terminée. Affine au pinceau ou à la gomme. Dans Qwen, choisis Auto ou Zone peinte pour limiter la retouche à la sélection. Image entière ignore le masque.

## Quick guide (GB)

Choose **GB** in the top bar. Click **Output folder** to choose a destination, or **↺** to restore **output_orion** beside the executable. Hover over the folder name to see its full path. In **Rectangle** mode (R), drag to add to the mask and right-drag to subtract. Use B for the brush, E for the eraser and Ctrl+Z to undo. In Qwen, choose **Selected area** to restrict the edit to the mask.

## Éditer avec Qwen Image 2.1 Turbo

Ouvre une photo puis choisis **Éditer · Qwen**. Ce mode travaille à dimensions constantes. Pour enchaîner avec une restauration ou un agrandissement, termine la retouche, clique sur **Utiliser ce résultat** puis sur **Agrandir**.

1. Choisis l’une des neuf retouches proposées ou saisis ta propre consigne. Les modèles de texte sont modifiables. Précise l’objet, son emplacement, la transformation et ce que tu souhaites conserver. Exemple pour un changement de matière : « Remplace le cuir noir du fauteuil de gauche par du velours bleu nuit. Conserve les coutures, les ombres et le cadrage. »
2. Pour guider la retouche avec une autre image, clique sur **Image de référence**. Dans la consigne, `<image_1>` désigne la photo à modifier et `<image_2>` la référence facultative. Orion les ajoute automatiquement au besoin. Retire la référence avec × pour revenir à une seule image.
3. **Peindre** active le pinceau. Choisis Auto, Image entière, Zone peinte ou Hors zone peinte. En Auto, un masque vide applique la retouche à toute l’image. Qwen reçoit la scène entière, sans tracé de pinceau. Le masque détermine ensuite les pixels du résultat à conserver. Pour effacer un objet, nomme-le explicitement et couvre aussi son ombre. Le bord doux se fait à l’intérieur de la zone. Diminue-le pour les traits fins.
4. **Intensité** mélange l’original et la proposition de Qwen. Pour remplacer un objet, commence à 100 %. **Résolution IA** est un budget de pixels autour de la valeur au carré. Le modèle respecte le rapport largeur/hauteur au pas de 32 px puis Orion ramène la proposition aux dimensions source. Une photo très grande peut perdre du détail dans les zones remplacées. Limite de 17 Mpx pour le fichier final.
5. Commence à 1 024 et laisse **Cache Qwen** sur **Auto**. **Aperçu** plafonne le budget IA à 640 et le grand côté de la photo de travail à 1 024. Le rendu peut varier avec la résolution, surtout avec une deuxième image.
6. **Retoucher** exporte le PNG et, si demandé, le PSD. Dans le PSD, « Base fidele » contient l’original et « Creation » la proposition complète, avec un masque modifiable qui inclut l’intensité. Le comparateur permet d’examiner le résultat. **Utiliser ce résultat** ouvre le dernier rendu sélectionné comme nouvelle source, remet le masque à zéro et vide la bande de miniatures. Les fichiers restent dans le dossier de sortie. **Source initiale** revient au fichier d’origine. Un aperçu temporaire ne peut pas servir de nouvelle source.

## Gestion de la VRAM dans Éditer

Sur NVIDIA, Orion mesure la mémoire libre avant le rendu et choisit une marge de 1 à 2 Gio pour ComfyUI. En mode Auto, il place le cache Qwen sur CPU en INT8 et découpe le travail du VAE en tuiles dès 1 280 px, avec une référence supplémentaire ou sous 14 Gio libres. Sous 9 Gio libres ou avec deux images à partir de 1 536 px, il privilégie INT4 et des tuiles de 512 px. Le transfert sur CPU utilise de la RAM. Sous 4 Gio libres après nettoyage, le calcul s’arrête avec un message.

Après une erreur de mémoire GPU détectée, Orion décharge les modèles et essaie à nouveau à la même résolution en INT4, même si tu avais choisi INT8. **Réduire la résolution IA si nécessaire** autorise ensuite des essais aux tailles inférieures jusqu’à 512 px. Décoche cette case pour imposer la résolution choisie. Le panneau affiche la résolution IA utilisée et le pic observé sur la carte quand il est disponible. La taille du fichier final reste celle de la source.

Entre deux rendus, **Libérer la VRAM d’Orion** arrête le moteur privé. Il redémarre automatiquement au prochain calcul.

## Modèles Qwen

L’édition utilise les huit pas Euler du modèle de workflow Turbo installé, avec CFG 1, sans LoRA supplémentaire. Les trois poids locaux requis sont les suivants.

```
models/diffusion_models/qwen_image_2.1_turbo_int8_convrot.safetensors
models/text_encoders/qwen3vl_8b_int8_convrot.safetensors
models/vae/qwen_image_2.1_vae_bf16.safetensors
```


## Premier rendu en mode Agrandir

1. Clique sur **Ouvrir une photo** ou dépose un PNG, JPEG, TIFF ou BMP. Le traitement se fait en RVB 8 bits. L’orientation de la photo est prise en compte. Le masque est dessiné dans Orion, indépendamment de la transparence d’origine.
2. Choisis un préréglage. Commence avec **Photo équilibrée** et ×2. **Précision** désactive la création de textures, **Portrait** renforce la fidélité, **Photo ancienne** active la réparation, **Illustration** privilégie les contours et **Réinvention créative** lance Klein sur l’ensemble de la photo.
3. **Aperçu** génère un essai à résolution réduite, jusqu’à environ 1 024 pixels sur le grand côté de la sortie. La grille et les détails peuvent différer du rendu final. Les aperçus temporaires sont supprimés à la fermeture.
4. Fais glisser la poignée centrale pour comparer. Utilise la molette pour zoomer autour du pointeur, puis déplace l’image. **Ajuster** recadre la vue. Le pourcentage indique le zoom sur la source. Les miniatures rappellent les 18 derniers résultats de la photo ouverte.
5. **Générer** écrit le PNG et, si la case est cochée, le PSD à deux calques et masque de fusion. **Mes rendus** ouvre le dossier ou sélectionne le dernier fichier. Destination initiale dans le sous-dossier output_orion de l’application. **Dossier de sortie** change la destination.

## Commandes

- **Rendu**. Choisis Auto, SeedVR2 ou Kandinsky. Auto privilégie Kandinsky sur une image peu compressée avec une carte CUDA compatible BF16. À partir de +8 en créativité, la réinvention automatique agit avant l’agrandissement. À −6 ou moins la passe créative locale est coupée. La fractalité modifie la taille des tuiles de ±25 %. Le texte libre complète les consignes, de préférence en anglais. Au-delà de 20 mots, seule la passe globale le reçoit. Le HDR est un effet de contraste SDR. Le grain automatique vaut 22 en mode Net et 0 autrement.
- **Retouche**. Répare les photos anciennes, règle le débruitage, protège les visages ou sélectionne les zones créatives. En mode Auto, sans peinture, toute la photo est traitée. Dès que tu peins, la création est limitée à la peinture. La réparation possède sa propre règle de sélection sur ce même masque. Les réglages de la base fidèle restent appliqués à toute la photo. Le masque est limité à 4 096 px sur son grand côté.
- **Avancé**. La graine détermine le bruit généré. La réparation ajoute 500 à cette graine. Les réglages de tuiles, de recouvrement, de VAE et de couleur sont indépendants pour chaque étape. En cas de mémoire insuffisante, réduis les tuiles Klein à 768 ou 512, choisis SeedVR2, et passe en ×2. Limite de sortie de 17 Mpx après arrondi des dimensions à 16 px.
- **Raccourcis**. Ctrl+O ouvre une photo. B active le pinceau, E la gomme, R le cadre. Ctrl+Z annule la dernière modification du masque. Le clic droit gomme, Espace + glisser déplace la vue. Échap quitte la peinture. Le bouton Arrêter termine le calcul et libère le moteur, qui redémarre au prochain rendu.

## Environnement



Le rendu est une adaptation de la branche créative étudiée. L’interface Orion est originale. Le type photo ou illustration se choisit manuellement. Un aperçu réduit ne garantit pas la fidélité du grand format. La génération peut modifier les traits d’un visage ou les détails d’une archive. Conserve les originaux.


```
models/diffusion_models/kandinsky_imagesr_2_0_bf16.safetensors
models/vae/kandinsky_imagesr_2_0_vae.safetensors
models/diffusion_models/seedvr2_7b_int8_convrot.safetensors
models/vae/seedvr2_ema_vae_fp16.safetensors
models/diffusion_models/flux-2-klein-4b-fp8.safetensors
models/text_encoders/qwen_3_4b_fp8_mixed.safetensors
models/vae/flux2-vae.safetensors
models/facexlib/detection_Resnet50_Final.pth
models/facexlib/parsing_bisenet.pth
```





