# Conversion des assets CAP (Source 1) → s&box

```powershell
python tools/assets/convert.py models models/madman07/stargate/base.mdl models/markjaw/dhd_new   # fichiers ou dossiers CAP
python tools/assets/convert.py models --all            # saute les modèles dont le .vmdl existe ; --force pour tout refaire
python tools/assets/convert.py sounds
python tools/assets/convert.py docs        # régénère docs/ASSETS.md depuis manifest.json
python tools/assets/convert.py textures glebqip/select       # une .vtf seule → .png
python tools/assets/convert.py materials effects/shielda     # un .vmt sans modèle → .vmat et ses textures
python tools/assets/convert.py phys [modèles…] # refait la seule collision, plus fine (par défaut la liste collision_fine de pbr_config.json)
python tools/assets/glyphs.py              # les 40 symboles de la Voie lactée, dessinés depuis l'anneau de CAP (materials/cap/glyphs_sg1.png)
python tools/assets/mdl.py <chemin>.mdl    # contrôle d'un modèle (lecture + bornes)
```

Les fichiers CAP sont lus dans `reference/cap_resources/`, non versionné (variable `CAP_RESOURCES` pour changer). Les sorties vont dans `cap_sbox/Assets/{models,materials,sounds}/`, chemins en minuscules. Un modèle déjà converti est sauté (un FBX réexporté change d'octets même sans changement réel, ce qui salirait git) ; `--force` le refait. Une texture PNG déjà présente est gardée : il faut l'effacer pour la regénérer.

## Chaîne

| Étape | Outil |
|---|---|
| `.mdl` + `.vvd` + `.dx90.vtx` → géométrie, os, attachments, skins, bodygroups, séquences | `mdl.py` (Python pur, `struct`) |
| géométrie → `.fbx` (+ un `.fbx` par séquence dans `<modèle>_anims/`) | `blender_fbx.py`, lancé dans un Blender **séparé** : `blender -b --factory-startup` (ne touche jamais au Blender ouvert de l'utilisateur, ni à ses add-ons) |
| `.vmdl` (ModelDoc) à côté du `.fbx` | `convert.py` |
| `.vtf` → `.png`, `.vmt` → `.vmat` (shader `standard.vfx`) | `convert.py` + `srctools` |
| entrées PBR (rugosité, métal, normale générée) | `pbr.py`, règles dans `pbr_config.json` |
| collision : décomposition convexe du mesh de rendu → `<modèle>_phys.fbx` | `convert.py` + `coacd` (cache dans `tools/assets/.cache/`, non versionné) |
| `.wav`/`.mp3` copiés, `.sound` créés pour les sons joués par le Lua des portes, du DHD, de l'horizon et de l'iris | `convert.py sounds` |

Le `.vmdl_c` est compilé par l'éditeur s&box à l'ouverture du projet : on ne livre que les sources.

### Pourquoi ce chemin

- ModelDoc n'importe que `.fbx`, `.obj` et `.dmx` (pas de `.smd` : absent de `resourcecompiler`/`modeldoc`). Seul le FBX est utilisé par les `.vmdl` livrés avec s&box ; c'est le choix le plus sûr.
- SourceIO n'est pas installé dans Blender, et `srctools` ne lit pas la géométrie des MDL, d'où `mdl.py`.
- Le mount Source 1 de s&box (`mounts/SourceEngine`) lit les `.mdl` des jeux Steam installés à l'exécution ; il ne sert pas à livrer les assets d'un addon et n'a pas été évalué plus loin.
- `resourcecompiler.exe` ne compile pas hors de l'éditeur (« Couldn't convert … to full content path for mod '' ») : la compilation n'est donc **pas vérifiée** ici. Les FBX ont été vérifiés en les réimportant dans Blender (taille, orientation, sens des faces, animation de l'iris).

### Détails

- **Pose de référence :** Source affiche les sommets déformés par la 1re image de la 1re séquence, pas par la pose de repos des os (sur `base.mdl`, l'os racine a 90° de lacet de différence). `mdl.bake()` applique cette pose. Le squelette FBX est dans cette pose.
- **Unités et axes :** la scène Blender est réglée à 1 unité = 1 pouce et exportée avec `FBX_SCALE_UNITS`. Le FBX déclare des pouces et contient les valeurs en pouces. Les axes ne sont pas modifiés (Z en haut, X en avant). `IMPORT_SCALE` dans `convert.py` sert à corriger l'échelle si ModelDoc ne l'applique pas comme prévu.
- **Faces :** Source définit les faces avant dans le sens horaire. L'ordre des sommets est inversé pour le FBX. Le V des UV est inversé.
- **Modèles statiques** (un seul os, pas d'animation) : mesh seul, attachments exprimés dans l'espace du modèle. **Modèles animés** : armature et poids, un `AnimFile` par séquence.
- **Skins** CAP → `MaterialGroup` `skin1`, `skin2`… ; **bodygroups** → `BodyGroup` avec un mesh par choix.
- **Collision** (seulement pour les modèles qui ont un `.phy` dans CAP, réglages dans `pbr_config.json` › `collision`) :
  1. décomposition convexe du mesh de rendu par `coacd` (`seed` 0, donc le même résultat à chaque fois) : plusieurs enveloppes, les formes creuses restent creuses (l'anneau de la porte est ouvert, l'intérieur des vaisseaux reste praticable quand CAP l'avait) ;
  2. repli si la décomposition échoue ou si le mesh dépasse `max_triangles` : les enveloppes du `.phy` CAP (lu par `mdl.read_phy`), si leurs bornes coïncident avec le rendu ;
  3. sinon une seule enveloppe du rendu.
  Modèles animés (iris) : le `.phy` CAP directement, parce qu'il correspond à la bonne pose. `skip` exclut l'horizon (CAP le traite comme une zone de passage). La source de chaque collision est dans `docs/ASSETS.md`. Le vmdl utilise `PhysicsHullFile` avec `import_mode = HullPerElement` (un morceau connexe = une enveloppe). Pas de collider maillé : s&box ne l'accepte que pour un corps statique ou piloté, et les props CAP sont dynamiques.
- **Matériaux :** `$basetexture` → `TextureColor` (alpha conservé), `$bumpmap` → `TextureNormal` (canal vert inversé : DirectX → OpenGL), `$translucent`/`$additive`/`$alphatest`/`$nocull` → features, `$selfillum` → masque = alpha de la texture de base, `UnlitGeneric` → self-illum avec toute la couleur. `Refract` et les **proxies** (textures animées, défilement) ne sont pas convertis : la liste est dans `docs/ASSETS.md`.
- **PBR** (`pbr.py`, règles dans `pbr_config.json`, tout est déterministe, résolution native, **aucune IA**) :
  - rugosité : exposant phong *n* → `sqrt(sqrt(2/(n+2)))`, modulée par le masque phong de Source (alpha de la normal map, ou de la base avec `$basemapalphaphongmask`) ; `unmasked` là où le masque vaut 0 ; constante si la carte est uniforme ;
  - métal : table `material_types` (premier mot trouvé dans le chemin du matériau ; métal des portes 0,85, pierre du DHD 0…) ; sans type connu, teinte de l'envmap × masque d'envmap ;
  - normale : celle de CAP ; sinon générée par un filtre de Sobel sur la luminance de la base, sauf pour les textures de texte, glyphes et décors (`skip_match`), les matériaux auto-illuminés et transparents ;
  - albédo : la texture de base telle quelle (aucune règle sûre pour retirer le spéculaire peint) ; AO : aucune, CAP n'a pas de masque d'AO ;
  - `overrides` règle un matériau précis. Après une modification : `convert.py models <chemin> --force`.
- `manifest.json` garde l'état de chaque conversion ; `docs/ASSETS.md` est généré à partir de lui et de `ASSETS_header.md`.

## Corps des PNJ

`python tools/assets/bodies.py` convertit les 4 corps de PNJ de CAP (squelette ValveBiped) en « vêtements » pour l'humain de s&box : chaque os est posé, tourné et étiré sur celui de l'humain (`human_skeleton.json`, relevé par `Model.GetBoneTransform`), et les poids passent sur ses os. Le prefab du PNJ (`tools/gen_npcs.py`) cache l'humain (`BodyGroups=0`) et lui attache le corps (`BoneMergeTarget`) : il garde ainsi les animations de Sandbox. Ne pas repasser ces 4 modèles dans `convert.py models … --force` : ils reprendraient leur squelette d'origine.

## Horizon des portes

`python tools/assets/flipbook.py` lit les `.vtf` animés de CAP (`sgorlin/horizon_new`, `sgu/horizon_new`, `cos/stargate/horizon_new`, `sgs/supergate`, `zup/stargate/eh_closing`) et range leurs images dans une planche par horizon (`Assets/materials/cap/horizon/`). `Assets/shaders/cap_horizon.shader` les joue en les fondant l'une dans l'autre ; `cap/stargate/HorizonSurface.csx` lui donne l'état de la porte (ouverture, déchirure, remous, couleur) par `renderer.Attributes`. L'éditeur compile le shader et les `.vmat` tout seul.

## Limites connues

- Séquences delta (additives), séquences dans un `.ani` externe ou venant d'un `$includemodel` : ignorées (4 modèles, notés dans `docs/ASSETS.md`).
- Animations de sommets (flex/VTA) : ignorées.
- Matériaux absents de CAP (`glass`, `metal`… pris dans HL2/GMod) : pas de remap, le modèle aura le matériau par défaut à ces endroits ; `STOCK_STANDINS` (`convert.py`) en remplace quelques-uns.
- Rimlight, teinte phong, cubemaps propres au matériau : non convertis. `Refract`, proxies (textures animées, défilement) : à refaire à la main (liste dans `docs/ASSETS.md`). L'horizon des portes est fait : voir ci-dessous.
- `sound/stargate/universe/long_gate_roll` existe en `.wav` et en `.mp3` : les deux donnent le même `.vsnd`.
- Les sorties sont dans `Assets/models|materials|sounds` (chemins identiques à CAP), alors que `docs/CONVENTIONS.md` montre `Assets/cap/models…`.

## Outils installés

| Outil | Version | Source | Usage |
|---|---|---|---|
| `srctools` | 2.7.0 | PyPI (`pip install srctools`, global) | lecture VTF/VMT |
| `coacd` | 1.0.14 | PyPI (`pip install coacd`, global) | décomposition convexe des collisions |
| Pillow, numpy | déjà installés | PyPI | écriture PNG |
| Blender | 5.x déjà installé (`G:\SteamLibrary\steamapps\common\Blender\blender.exe`) | Steam | export FBX, sans add-on |
