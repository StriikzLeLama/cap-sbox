# Assets convertis (CAP → s&box)

Généré par `python tools/assets/convert.py docs` (ne pas éditer à la main : modifier `tools/assets/ASSETS_header.md` ou le script).
Pipeline et outils : `tools/assets/README.md`.

Chemins : un modèle CAP `models/a/b.mdl` devient `cap_sbox/Assets/models/a/b.vmdl` (tout en minuscules) ; dans le code on écrit `Model.Load( "models/a/b.vmdl" )`.
Les skins CAP deviennent des groupes de matériaux `skin1`, `skin2`… (`ModelRenderer.MaterialGroup`), les bodygroups gardent leur nom CAP, les séquences gardent leur nom CAP.
La colonne « taille » est la boîte englobante CAP en unités (pouces) : si le modèle ouvert dans ModelDoc n'a pas cette taille, corriger `IMPORT_SCALE` dans `convert.py` et relancer.

**Versionné dans git :** la porte SG-1 (`models/madman07/stargate/base`, `ring_sg1`, `chevron`), l'horizon (`models/zup/stargate/stargate_horizon`), le DHD (`models/markjaw/dhd_new/…`), l'iris (`models/zup/stargate/iris`), leurs matériaux, et tous les sons.
Les autres modèles du tableau sont convertis mais **pas versionnés** : modèles et textures font ~800 Mo, au-dessus de la limite de 500 Mo fixée pour le dépôt (voir la décision Git LFS dans le rapport). Pour les obtenir en local : `python tools/assets/convert.py models --all`.
