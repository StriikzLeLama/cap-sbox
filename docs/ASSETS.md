# Assets convertis (CAP → s&box)

Généré par `python tools/assets/convert.py docs` (ne pas éditer à la main : modifier `tools/assets/ASSETS_header.md` ou le script).
Pipeline et outils : `tools/assets/README.md`.

Chemins : un modèle CAP `models/a/b.mdl` devient `cap_sbox/Assets/models/a/b.vmdl` (tout en minuscules) ; dans le code on écrit `Model.Load( "models/a/b.vmdl" )`.
Les skins CAP deviennent des groupes de matériaux `skin1`, `skin2`… (`ModelRenderer.MaterialGroup`), les bodygroups gardent leur nom CAP, les séquences gardent leur nom CAP.
La colonne « taille » est la boîte englobante CAP en unités (pouces) : si le modèle ouvert dans ModelDoc n'a pas cette taille, corriger `IMPORT_SCALE` dans `convert.py` et relancer.

## Modèles (47)

| CAP | s&box | Notes |
|---|---|---|
| `models/madman07/stargate/base.mdl` | `models/madman07/stargate/base.vmdl` | 2 skins (skin0..skin1); taille 18.3×280.5×280.5 |
| `models/madman07/stargate/chevron.mdl` | `models/madman07/stargate/chevron.vmdl` | anims: idle, LockUnlock, LockUnlockLong, LockUnlockMovie, Lock, UnLock; 7 skins (skin0..skin6); taille 17.3×144.7×155.3 |
| `models/madman07/stargate/ring_sg1.mdl` | `models/madman07/stargate/ring_sg1.vmdl` | 2 skins (skin0..skin1); taille 4.1×248.0×248.0 |
| `models/markjaw/dhd_new/buttons/b1.mdl` | `models/markjaw/dhd_new/buttons/b1.vmdl` | 8 skins (skin0..skin7); taille 24.3×19.1×52.1 |
| `models/markjaw/dhd_new/buttons/b10.mdl` | `models/markjaw/dhd_new/buttons/b10.vmdl` | 8 skins (skin0..skin7); taille 13.5×16.1×50.7 |
| `models/markjaw/dhd_new/buttons/b11.mdl` | `models/markjaw/dhd_new/buttons/b11.vmdl` | 8 skins (skin0..skin7); taille 9.9×14.7×50.0 |
| `models/markjaw/dhd_new/buttons/b12.mdl` | `models/markjaw/dhd_new/buttons/b12.vmdl` | 8 skins (skin0..skin7); taille 7.6×11.4×49.5 |
| `models/markjaw/dhd_new/buttons/b13.mdl` | `models/markjaw/dhd_new/buttons/b13.vmdl` | 8 skins (skin0..skin7); taille 7.3×6.7×49.1 |
| `models/markjaw/dhd_new/buttons/b14.mdl` | `models/markjaw/dhd_new/buttons/b14.vmdl` | 8 skins (skin0..skin7); taille 6.3×5.7×48.9 |
| `models/markjaw/dhd_new/buttons/b15.mdl` | `models/markjaw/dhd_new/buttons/b15.vmdl` | 8 skins (skin0..skin7); taille 7.3×10.2×49.1 |
| `models/markjaw/dhd_new/buttons/b16.mdl` | `models/markjaw/dhd_new/buttons/b16.vmdl` | 8 skins (skin0..skin7); taille 7.6×14.9×49.5 |
| `models/markjaw/dhd_new/buttons/b17.mdl` | `models/markjaw/dhd_new/buttons/b17.vmdl` | 8 skins (skin0..skin7); taille 9.9×18.1×50.0 |
| `models/markjaw/dhd_new/buttons/b18.mdl` | `models/markjaw/dhd_new/buttons/b18.vmdl` | 8 skins (skin0..skin7); taille 13.5×19.6×50.7 |
| `models/markjaw/dhd_new/buttons/b19.mdl` | `models/markjaw/dhd_new/buttons/b19.vmdl` | 8 skins (skin0..skin7); taille 19.0×19.7×51.4 |
| `models/markjaw/dhd_new/buttons/b2.mdl` | `models/markjaw/dhd_new/buttons/b2.vmdl` | 8 skins (skin0..skin7); taille 28.6×16.7×52.6 |
| `models/markjaw/dhd_new/buttons/b20.mdl` | `models/markjaw/dhd_new/buttons/b20.vmdl` | 8 skins (skin0..skin7); taille 20.4×12.7×53.5 |
| `models/markjaw/dhd_new/buttons/b21.mdl` | `models/markjaw/dhd_new/buttons/b21.vmdl` | 8 skins (skin0..skin7); taille 23.1×11.2×53.8 |
| `models/markjaw/dhd_new/buttons/b22.mdl` | `models/markjaw/dhd_new/buttons/b22.vmdl` | 8 skins (skin0..skin7); taille 24.9×8.6×54.0 |
| `models/markjaw/dhd_new/buttons/b23.mdl` | `models/markjaw/dhd_new/buttons/b23.vmdl` | 8 skins (skin0..skin7); taille 25.5×5.3×54.1 |
| `models/markjaw/dhd_new/buttons/b24.mdl` | `models/markjaw/dhd_new/buttons/b24.vmdl` | 8 skins (skin0..skin7); taille 25.5×3.5×54.1 |
| `models/markjaw/dhd_new/buttons/b25.mdl` | `models/markjaw/dhd_new/buttons/b25.vmdl` | 8 skins (skin0..skin7); taille 24.9×5.1×54.0 |
| `models/markjaw/dhd_new/buttons/b26.mdl` | `models/markjaw/dhd_new/buttons/b26.vmdl` | 8 skins (skin0..skin7); taille 23.1×7.7×53.8 |
| `models/markjaw/dhd_new/buttons/b27.mdl` | `models/markjaw/dhd_new/buttons/b27.vmdl` | 8 skins (skin0..skin7); taille 20.4×9.2×53.5 |
| `models/markjaw/dhd_new/buttons/b28.mdl` | `models/markjaw/dhd_new/buttons/b28.vmdl` | 8 skins (skin0..skin7); taille 17.0×9.5×53.2 |
| `models/markjaw/dhd_new/buttons/b29.mdl` | `models/markjaw/dhd_new/buttons/b29.vmdl` | 8 skins (skin0..skin7); taille 13.7×9.5×52.8 |
| `models/markjaw/dhd_new/buttons/b3.mdl` | `models/markjaw/dhd_new/buttons/b3.vmdl` | 8 skins (skin0..skin7); taille 31.4×12.7×53.0 |
| `models/markjaw/dhd_new/buttons/b30.mdl` | `models/markjaw/dhd_new/buttons/b30.vmdl` | 8 skins (skin0..skin7); taille 11.8×8.6×52.5 |
| `models/markjaw/dhd_new/buttons/b31.mdl` | `models/markjaw/dhd_new/buttons/b31.vmdl` | 8 skins (skin0..skin7); taille 10.2×6.5×52.2 |
| `models/markjaw/dhd_new/buttons/b32.mdl` | `models/markjaw/dhd_new/buttons/b32.vmdl` | 8 skins (skin0..skin7); taille 9.0×4.3×52.0 |
| `models/markjaw/dhd_new/buttons/b33.mdl` | `models/markjaw/dhd_new/buttons/b33.vmdl` | 8 skins (skin0..skin7); taille 8.4×3.6×51.9 |
| `models/markjaw/dhd_new/buttons/b34.mdl` | `models/markjaw/dhd_new/buttons/b34.vmdl` | 8 skins (skin0..skin7); taille 9.0×7.0×52.0 |
| `models/markjaw/dhd_new/buttons/b35.mdl` | `models/markjaw/dhd_new/buttons/b35.vmdl` | 8 skins (skin0..skin7); taille 10.2×10.0×52.2 |
| `models/markjaw/dhd_new/buttons/b36.mdl` | `models/markjaw/dhd_new/buttons/b36.vmdl` | 8 skins (skin0..skin7); taille 11.8×12.1×52.5 |
| `models/markjaw/dhd_new/buttons/b37.mdl` | `models/markjaw/dhd_new/buttons/b37.vmdl` | 8 skins (skin0..skin7); taille 13.7×13.0×52.8 |
| `models/markjaw/dhd_new/buttons/b38.mdl` | `models/markjaw/dhd_new/buttons/b38.vmdl` | 8 skins (skin0..skin7); taille 17.0×13.0×53.2 |
| `models/markjaw/dhd_new/buttons/b4.mdl` | `models/markjaw/dhd_new/buttons/b4.vmdl` | 8 skins (skin0..skin7); taille 32.4×7.5×53.2 |
| `models/markjaw/dhd_new/buttons/b5.mdl` | `models/markjaw/dhd_new/buttons/b5.vmdl` | 8 skins (skin0..skin7); taille 32.4×5.6×53.2 |
| `models/markjaw/dhd_new/buttons/b6.mdl` | `models/markjaw/dhd_new/buttons/b6.vmdl` | 8 skins (skin0..skin7); taille 31.4×9.2×53.0 |
| `models/markjaw/dhd_new/buttons/b7.mdl` | `models/markjaw/dhd_new/buttons/b7.vmdl` | 8 skins (skin0..skin7); taille 28.6×13.2×52.6 |
| `models/markjaw/dhd_new/buttons/b8.mdl` | `models/markjaw/dhd_new/buttons/b8.vmdl` | 8 skins (skin0..skin7); taille 24.3×15.6×52.1 |
| `models/markjaw/dhd_new/buttons/b9.mdl` | `models/markjaw/dhd_new/buttons/b9.vmdl` | 8 skins (skin0..skin7); taille 19.0×16.2×51.4 |
| `models/markjaw/dhd_new/buttons/dialorb.mdl` | `models/markjaw/dhd_new/buttons/dialorb.vmdl` | 8 skins (skin0..skin7); taille 18.9×9.7×55.7 |
| `models/markjaw/dhd_new/dhd.mdl` | `models/markjaw/dhd_new/dhd.vmdl` | 8 skins (skin0..skin7); taille 59.5×63.4×55.7 |
| `models/markjaw/dhd_new/dhd_base.mdl` | `models/markjaw/dhd_new/dhd_base.vmdl` | 4 skins (skin0..skin3); taille 59.5×63.4×54.5 |
| `models/markjaw/dhd_new/dhd_open.mdl` | `models/markjaw/dhd_new/dhd_open.vmdl` | 4 skins (skin0..skin3); taille 60.9×63.9×52.9 |
| `models/zup/stargate/iris.mdl` | `models/zup/stargate/iris.vmdl` | anims: iris_01_idle, iris_open_idle, iris_open, iris_close, iris_closed_idle; taille 1.9×321.8×321.9 |
| `models/zup/stargate/stargate_horizon.mdl` | `models/zup/stargate/stargate_horizon.vmdl` | taille 1.5×213.4×213.4 |

## Matériaux à reprendre à la main (1 sur 56 convertis)

| CAP | s&box | Pourquoi |
|---|---|---|
| `materials/zup/stargate/effect_02.vmt` | `materials/zup/stargate/effect_02.vmat` | proxies animatedtexture: not converted; animated VTF (46 frames): frame 0 only |
