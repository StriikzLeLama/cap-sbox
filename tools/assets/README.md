# Conversion des assets CAP (Source 1) → s&box

```powershell
python tools/assets/convert.py models models/madman07/stargate/base.mdl models/markjaw/dhd_new   # fichiers ou dossiers CAP
python tools/assets/convert.py models --all
python tools/assets/convert.py sounds
python tools/assets/convert.py docs        # régénère docs/ASSETS.md depuis manifest.json
python tools/assets/mdl.py <chemin>.mdl    # contrôle d'un modèle (lecture + bornes)
```

Les fichiers CAP sont lus dans `S:\Logiciel\CodingProject\AllCodingProject\CAP_S&BOX\reference\cap_resources\` (variable `CAP_RESOURCES` pour changer). Les sorties vont dans `cap_sbox/Assets/{models,materials,sounds}/`, chemins en minuscules. Un modèle déjà converti est réécrit. Une texture PNG déjà présente est gardée : il faut l'effacer pour la regénérer.

## Chaîne

| Étape | Outil |
|---|---|
| `.mdl` + `.vvd` + `.dx90.vtx` → géométrie, os, attachments, skins, bodygroups, séquences | `mdl.py` (Python pur, `struct`) |
| géométrie → `.fbx` (+ un `.fbx` par séquence dans `<modèle>_anims/`) | `blender_fbx.py`, lancé dans un Blender **séparé** : `blender -b --factory-startup` (ne touche jamais au Blender ouvert de l'utilisateur, ni à ses add-ons) |
| `.vmdl` (ModelDoc) à côté du `.fbx` | `convert.py` |
| `.vtf` → `.png`, `.vmt` → `.vmat` (shader `standard.vfx`) | `convert.py` + `srctools` |
| `.wav`/`.mp3` copiés, `.sound` créés pour les sons joués par le Lua des portes, du DHD, de l'horizon et de l'iris | `convert.py sounds` |

Le `.vmdl_c` est compilé par l'éditeur s&box à l'ouverture du projet : on ne livre que les sources.

### Pourquoi ce chemin

- ModelDoc n'importe que `.fbx`, `.obj` et `.dmx` (pas de `.smd` : absent de `resourcecompiler`/`modeldoc`). Seul le FBX est utilisé par les `.vmdl` livrés avec s&box ; c'est le choix le plus sûr.
- SourceIO n'est pas installé dans Blender, et `srctools` ne lit pas la géométrie des MDL, d'où `mdl.py`.
- `resourcecompiler.exe` ne compile pas hors de l'éditeur (« Couldn't convert … to full content path for mod '' ») : la compilation n'est donc **pas vérifiée** ici. Les FBX ont été vérifiés en les réimportant dans Blender (taille, orientation, sens des faces, animation de l'iris).

### Détails

- **Pose de référence :** Source affiche les sommets déformés par la 1re image de la 1re séquence, pas par la pose de repos des os (sur `base.mdl`, l'os racine a 90° de lacet de différence). `mdl.bake()` applique cette pose. Le squelette FBX est dans cette pose.
- **Unités et axes :** la scène Blender est réglée à 1 unité = 1 pouce et exportée avec `FBX_SCALE_UNITS`. Le FBX déclare des pouces et contient les valeurs en pouces. Les axes ne sont pas modifiés (Z en haut, X en avant). `IMPORT_SCALE` dans `convert.py` sert à corriger l'échelle si ModelDoc ne l'applique pas comme prévu.
- **Faces :** Source définit les faces avant dans le sens horaire. L'ordre des sommets est inversé pour le FBX. Le V des UV est inversé.
- **Modèles statiques** (un seul os, pas d'animation) : mesh seul, attachments exprimés dans l'espace du modèle. **Modèles animés** : armature et poids, un `AnimFile` par séquence.
- **Skins** CAP → `MaterialGroup` `skin1`, `skin2`… ; **bodygroups** → `BodyGroup` avec un mesh par choix.
- **Collision :** seulement si CAP a un `.phy`. `PhysicsMeshFile` (concave) pour les portes et les anneaux (on doit pouvoir passer au travers), `PhysicsHullFile` (une enveloppe convexe du rendu) pour le reste. Le `.phy` n'est pas lu.
- **Matériaux :** `$basetexture` → `TextureColor` (alpha conservé), `$bumpmap` → `TextureNormal` (canal vert inversé : DirectX → OpenGL), `$translucent`/`$additive`/`$alphatest`/`$nocull` → features, `$selfillum` → masque = alpha de la texture de base, `UnlitGeneric` → self-illum avec toute la couleur. Le phong, les envmaps, `Refract` et les **proxies** (textures animées, défilement) ne sont pas convertis : la liste est dans `docs/ASSETS.md`.
- `manifest.json` garde l'état de chaque conversion ; `docs/ASSETS.md` est généré à partir de lui et de `ASSETS_header.md`.

## Outils installés

| Outil | Version | Source | Usage |
|---|---|---|---|
| `srctools` | 2.7.0 | PyPI (`pip install srctools`, global) | lecture VTF/VMT |
| Pillow, numpy | déjà installés | PyPI | écriture PNG |
| Blender | 5.x déjà installé (`G:\SteamLibrary\steamapps\common\Blender\blender.exe`) | Steam | export FBX, sans add-on |
