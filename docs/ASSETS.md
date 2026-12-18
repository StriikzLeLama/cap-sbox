# Assets convertis (CAP → s&box)

Généré par `python tools/assets/convert.py docs` (ne pas éditer à la main : modifier `tools/assets/ASSETS_header.md` ou le script).
Pipeline et outils : `tools/assets/README.md`.

Chemins : un modèle CAP `models/a/b.mdl` devient `cap_sbox/Assets/models/a/b.vmdl` (tout en minuscules) ; dans le code on écrit `Model.Load( "models/a/b.vmdl" )`.
Les skins CAP deviennent des groupes de matériaux `skin1`, `skin2`… (`ModelRenderer.MaterialGroup`), les bodygroups gardent leur nom CAP, les séquences gardent leur nom CAP.
La colonne « taille » est la boîte englobante CAP en unités (pouces) : si le modèle ouvert dans ModelDoc n'a pas cette taille, corriger `IMPORT_SCALE` dans `convert.py` et relancer.

**Versionné dans git :** la porte SG-1 (`models/madman07/stargate/base`, `ring_sg1`, `chevron`), l'horizon (`models/zup/stargate/stargate_horizon`), le DHD (`models/markjaw/dhd_new/…`), l'iris (`models/zup/stargate/iris`), leurs matériaux, et tous les sons.
Les autres modèles du tableau sont convertis mais **pas versionnés** : modèles et textures font ~800 Mo, au-dessus de la limite de 500 Mo fixée pour le dépôt (voir la décision Git LFS dans le rapport). Pour les obtenir en local : `python tools/assets/convert.py models --all`.

## Modèles (530)

| CAP | s&box | Notes |
|---|---|---|
| `models/alexalx/stargate_cebt/sgtbase.mdl` | `models/alexalx/stargate_cebt/sgtbase.vmdl` | anims: idle; collision : décomposition convexe (9 pièces); taille 11.7×257.3×257.3 |
| `models/alexalx/stargate_cebt/sgtchev.mdl` | `models/alexalx/stargate_cebt/sgtchev.vmdl` | anims: idle; 2 skins (groupes skin1..skin1); collision : décomposition convexe (1 pièces); taille 12.2×10.3×130.6 |
| `models/assassin21/agv/agv.mdl` | `models/assassin21/agv/agv.vmdl` | collision : décomposition convexe (7 pièces); taille 12.9×20.9×2.3 |
| `models/assassin21/agv/v_agv.mdl` | `models/assassin21/agv/v_agv.vmdl` | taille 17.5×24.1×6.8 |
| `models/assassin21/apple_core/core.mdl` | `models/assassin21/apple_core/core.vmdl` | anims: idle; attachments: Console, Screen1, Screen2; 2 skins (groupes skin1..skin1); collision : modèle animé : enveloppes du .phy CAP (5); taille 178.0×178.0×143.3 |
| `models/assassin21/dial_device/dial_device.mdl` | `models/assassin21/dial_device/dial_device.vmdl` | collision : décomposition convexe (22 pièces); taille 25.4×8.6×3.4 |
| `models/assassin21/wraith_bomb/stunner_bomb.mdl` | `models/assassin21/wraith_bomb/stunner_bomb.vmdl` | anims: idle; collision : modèle animé : enveloppes du .phy CAP (11); taille 31.1×31.1×31.1 |
| `models/assassin21/wraith_bomb/v_stunner_bomb.mdl` | `models/assassin21/wraith_bomb/v_stunner_bomb.vmdl` | anims: idle, drop; taille 27.1×15.9×12.2 |
| `models/boba_fett/catwalk_build/bunker.mdl` | `models/boba_fett/catwalk_build/bunker.vmdl` | collision : décomposition convexe (17 pièces); taille 480.5×531.5×170.3 |
| `models/boba_fett/catwalk_build/bunker_platform.mdl` | `models/boba_fett/catwalk_build/bunker_platform.vmdl` | collision : décomposition convexe (5 pièces); taille 1024.4×717.7×141.9 |
| `models/boba_fett/catwalk_build/catwalk_corner.mdl` | `models/boba_fett/catwalk_build/catwalk_corner.vmdl` | collision : décomposition convexe (8 pièces); taille 275.4×275.4×35.8 |
| `models/boba_fett/catwalk_build/catwalk_end.mdl` | `models/boba_fett/catwalk_build/catwalk_end.vmdl` | collision : décomposition convexe (7 pièces); taille 275.8×200.9×35.8 |
| `models/boba_fett/catwalk_build/catwalk_light.mdl` | `models/boba_fett/catwalk_build/catwalk_light.vmdl` | collision : décomposition convexe (24 pièces); taille 40.5×40.5×40.5 |
| `models/boba_fett/catwalk_build/catwalk_long.mdl` | `models/boba_fett/catwalk_build/catwalk_long.vmdl` | collision : décomposition convexe (1 pièces); taille 676.7×201.1×35.8 |
| `models/boba_fett/catwalk_build/catwalk_med.mdl` | `models/boba_fett/catwalk_build/catwalk_med.vmdl` | collision : décomposition convexe (3 pièces); taille 345.0×201.1×35.8 |
| `models/boba_fett/catwalk_build/catwalk_short.mdl` | `models/boba_fett/catwalk_build/catwalk_short.vmdl` | collision : décomposition convexe (3 pièces); taille 178.5×201.1×35.8 |
| `models/boba_fett/catwalk_build/catwalk_t.mdl` | `models/boba_fett/catwalk_build/catwalk_t.vmdl` | collision : décomposition convexe (8 pièces); taille 275.4×349.7×35.8 |
| `models/boba_fett/catwalk_build/catwalk_x.mdl` | `models/boba_fett/catwalk_build/catwalk_x.vmdl` | collision : décomposition convexe (11 pièces); taille 349.6×349.7×35.8 |
| `models/boba_fett/catwalk_build/catwalk_x_big.mdl` | `models/boba_fett/catwalk_build/catwalk_x_big.vmdl` | collision : décomposition convexe (17 pièces); taille 469.1×469.0×35.8 |
| `models/boba_fett/catwalk_build/gate_platform.mdl` | `models/boba_fett/catwalk_build/gate_platform.vmdl` | collision : décomposition convexe (8 pièces); taille 661.9×661.9×67.3 |
| `models/boba_fett/catwalk_build/hide_block.mdl` | `models/boba_fett/catwalk_build/hide_block.vmdl` | 2 skins (groupes skin1..skin1); collision : décomposition convexe (1 pièces); taille 40.5×144.3×41.6 |
| `models/boba_fett/catwalk_build/hiding_circle.mdl` | `models/boba_fett/catwalk_build/hiding_circle.vmdl` | collision : décomposition convexe (8 pièces); taille 214.8×221.5×50.4 |
| `models/boba_fett/catwalk_build/hiding_circle_half.mdl` | `models/boba_fett/catwalk_build/hiding_circle_half.vmdl` | collision : décomposition convexe (4 pièces); taille 111.1×221.8×50.4 |
| `models/boba_fett/catwalk_build/hiding_circle_rings.mdl` | `models/boba_fett/catwalk_build/hiding_circle_rings.vmdl` | collision : décomposition convexe (8 pièces); taille 247.5×255.1×50.4 |
| `models/boba_fett/catwalk_build/hover_ramp.mdl` | `models/boba_fett/catwalk_build/hover_ramp.vmdl` | collision : décomposition convexe (14 pièces); taille 985.1×514.9×218.5 |
| `models/boba_fett/catwalk_build/landing_platform.mdl` | `models/boba_fett/catwalk_build/landing_platform.vmdl` | collision : décomposition convexe (11 pièces); taille 1512.9×1411.6×146.9 |
| `models/boba_fett/catwalk_build/nanog_big.mdl` | `models/boba_fett/catwalk_build/nanog_big.vmdl` | collision : décomposition convexe (4 pièces); taille 783.0×746.3×69.7 |
| `models/boba_fett/catwalk_build/nanog_end.mdl` | `models/boba_fett/catwalk_build/nanog_end.vmdl` | collision : décomposition convexe (10 pièces); taille 572.7×581.6×69.1 |
| `models/boba_fett/catwalk_build/nanog_mid.mdl` | `models/boba_fett/catwalk_build/nanog_mid.vmdl` | collision : décomposition convexe (4 pièces); taille 608.9×619.7×69.1 |
| `models/boba_fett/kino/kino.mdl` | `models/boba_fett/kino/kino.vmdl` | collision : décomposition convexe (1 pièces); taille 6.2×6.1×6.3 |
| `models/boba_fett/ori_staff/v_ori_staff.mdl` | `models/boba_fett/ori_staff/v_ori_staff.vmdl` | anims: idle; taille 83.9×26.2×13.1 |
| `models/boba_fett/ori_staff/w_ori_staff.mdl` | `models/boba_fett/ori_staff/w_ori_staff.vmdl` | anims: idle; collision : décomposition convexe (1 pièces); taille 85.6×3.9×2.3 |
| `models/boba_fett/p90/attachments/kull-zapper.mdl` | `models/boba_fett/p90/attachments/kull-zapper.vmdl` | collision : décomposition convexe (2 pièces); taille 6.7×2.1×2.2 |
| `models/boba_fett/p90/attachments/laserex.mdl` | `models/boba_fett/p90/attachments/laserex.vmdl` | collision : décomposition convexe (1 pièces); taille 0.9×1.6×1.7 |
| `models/boba_fett/p90/v_smg_p90.mdl` | `models/boba_fett/p90/v_smg_p90.vmdl` | anims: idle, reload, reload2, draw_first, draw, draw2, zoomin, zoomout, shoot1, shoot2, shoot3; attachments: muzzle, Kull, LaserEx; 2 skins (groupes skin1..skin1); taille 25.3×10.4×16.3 |
| `models/boba_fett/p90/w_smg_p90.mdl` | `models/boba_fett/p90/w_smg_p90.vmdl` | attachments: muzzle_flash, Kull, LaserEx; collision : décomposition convexe (10 pièces); taille 23.8×4.1×9.5 |
| `models/boba_fett/portable_dhd/portable_dhd.mdl` | `models/boba_fett/portable_dhd/portable_dhd.vmdl` | collision : décomposition convexe (3 pièces); taille 8.5×12.8×3.7 |
| `models/boba_fett/portable_dhd/v_portable_dhd.mdl` | `models/boba_fett/portable_dhd/v_portable_dhd.vmdl` | anims: idle; taille 20.1×22.6×5.3 |
| `models/boba_fett/props/asgard_console/asgard_console.mdl` | `models/boba_fett/props/asgard_console/asgard_console.vmdl` | collision : décomposition convexe (6 pièces); taille 44.3×50.5×76.2 |
| `models/boba_fett/props/brazier.mdl` | `models/boba_fett/props/brazier.vmdl` | collision : décomposition convexe (5 pièces); taille 24.5×24.4×62.3 |
| `models/boba_fett/props/brazier2.mdl` | `models/boba_fett/props/brazier2.vmdl` | collision : décomposition convexe (5 pièces); taille 24.5×24.4×62.3 |
| `models/boba_fett/props/buttons/atlantis_button.mdl` | `models/boba_fett/props/buttons/atlantis_button.vmdl` | 2 skins (groupes skin1..skin1); collision : décomposition convexe (1 pièces); taille 18.1×6.0×3.3 |
| `models/boba_fett/props/goauld_brazier.mdl` | `models/boba_fett/props/goauld_brazier.vmdl` | collision : décomposition convexe (10 pièces); taille 28.5×28.1×56.1 |
| `models/boba_fett/props/goauldbomb/goauldbomb.mdl` | `models/boba_fett/props/goauldbomb/goauldbomb.vmdl` | collision : décomposition convexe (1 pièces); taille 37.9×37.9×32.4 |
| `models/boba_fett/props/jaffa_brazier.mdl` | `models/boba_fett/props/jaffa_brazier.vmdl` | collision : décomposition convexe (6 pièces); taille 27.4×27.4×69.3 |
| `models/boba_fett/props/lucian_bomb/lucian_bomb.mdl` | `models/boba_fett/props/lucian_bomb/lucian_bomb.vmdl` | collision : décomposition convexe (9 pièces); taille 57.0×90.4×54.5 |
| `models/boba_fett/props/nq_brick.mdl` | `models/boba_fett/props/nq_brick.vmdl` | collision : décomposition convexe (1 pièces); taille 11.9×21.8×5.6 |
| `models/boba_fett/props/obelisk.mdl` | `models/boba_fett/props/obelisk.vmdl` | collision : décomposition convexe (2 pièces); taille 209.2×209.2×686.9 |
| `models/boba_fett/props/obelisk2.mdl` | `models/boba_fett/props/obelisk2.vmdl` | collision : décomposition convexe (1 pièces); taille 47.7×47.7×162.2 |
| `models/boba_fett/props/orb.mdl` | `models/boba_fett/props/orb.vmdl` | collision : décomposition convexe (1 pièces); taille 11.1×11.1×11.1 |
| `models/boba_fett/props/orb_pedestal.mdl` | `models/boba_fett/props/orb_pedestal.vmdl` | collision : décomposition convexe (6 pièces); taille 18.9×19.0×56.2 |
| `models/boba_fett/props/ori_brazier.mdl` | `models/boba_fett/props/ori_brazier.vmdl` | collision : décomposition convexe (11 pièces); taille 25.3×25.3×81.0 |
| `models/boba_fett/props/ori_brazier2.mdl` | `models/boba_fett/props/ori_brazier2.vmdl` | collision : décomposition convexe (9 pièces); taille 25.3×25.3×81.0 |
| `models/boba_fett/props/sodan_ring.mdl` | `models/boba_fett/props/sodan_ring.vmdl` | collision : décomposition convexe (13 pièces); taille 363.0×363.0×27.3 |
| `models/boba_fett/ramps/icarus_front_ramp/icarus_front_ramp.mdl` | `models/boba_fett/ramps/icarus_front_ramp/icarus_front_ramp.vmdl` | collision : décomposition convexe (6 pièces); taille 230.1×250.5×55.6 |
| `models/boba_fett/ramps/moebius_ramp/moebius_ramp.mdl` | `models/boba_fett/ramps/moebius_ramp/moebius_ramp.vmdl` | collision : décomposition convexe (20 pièces); taille 208.9×416.8×68.3 |
| `models/boba_fett/ramps/ramp.mdl` | `models/boba_fett/ramps/ramp.vmdl` | collision : décomposition convexe (8 pièces); taille 200.7×322.1×150.9 |
| `models/boba_fett/ramps/ramp10.mdl` | `models/boba_fett/ramps/ramp10.vmdl` | collision : décomposition convexe (3 pièces); taille 470.8×305.4×81.1 |
| `models/boba_fett/ramps/ramp11.mdl` | `models/boba_fett/ramps/ramp11.vmdl` | collision : décomposition convexe (1 pièces); taille 460.9×262.9×57.9 |
| `models/boba_fett/ramps/ramp12.mdl` | `models/boba_fett/ramps/ramp12.vmdl` | collision : décomposition convexe (2 pièces); taille 221.4×288.5×49.4 |
| `models/boba_fett/ramps/ramp2.mdl` | `models/boba_fett/ramps/ramp2.vmdl` | collision : décomposition convexe (7 pièces); taille 320.9×480.7×77.5 |
| `models/boba_fett/ramps/ramp3.mdl` | `models/boba_fett/ramps/ramp3.vmdl` | collision : décomposition convexe (13 pièces); taille 274.3×320.6×150.6 |
| `models/boba_fett/ramps/ramp4.mdl` | `models/boba_fett/ramps/ramp4.vmdl` | collision : décomposition convexe (11 pièces); taille 396.9×297.0×89.7 |
| `models/boba_fett/ramps/ramp5.mdl` | `models/boba_fett/ramps/ramp5.vmdl` | collision : décomposition convexe (3 pièces); taille 900.3×500.5×160.2 |
| `models/boba_fett/ramps/ramp6.mdl` | `models/boba_fett/ramps/ramp6.vmdl` | collision : décomposition convexe (4 pièces); taille 360.9×423.6×94.3 |
| `models/boba_fett/ramps/ramp7.mdl` | `models/boba_fett/ramps/ramp7.vmdl` | collision : décomposition convexe (4 pièces); taille 287.3×421.8×90.7 |
| `models/boba_fett/ramps/ramp8.mdl` | `models/boba_fett/ramps/ramp8.vmdl` | collision : décomposition convexe (5 pièces); taille 560.5×560.5×189.6 |
| `models/boba_fett/ramps/ramp9.mdl` | `models/boba_fett/ramps/ramp9.vmdl` | collision : décomposition convexe (3 pièces); taille 492.6×366.0×73.6; normals disagree with winding (check faces in ModelDoc) |
| `models/boba_fett/ramps/ring_ramps/ring_ramp.mdl` | `models/boba_fett/ramps/ring_ramps/ring_ramp.vmdl` | collision : décomposition convexe (5 pièces); taille 307.2×298.7×132.0 |
| `models/boba_fett/ramps/ring_ramps/ring_ramp2.mdl` | `models/boba_fett/ramps/ring_ramps/ring_ramp2.vmdl` | collision : décomposition convexe (13 pièces); taille 320.8×283.9×92.9 |
| `models/boba_fett/ramps/ring_ramps/ring_ramp3.mdl` | `models/boba_fett/ramps/ring_ramps/ring_ramp3.vmdl` | collision : décomposition convexe (3 pièces); taille 333.1×333.1×79.9 |
| `models/boba_fett/ramps/sgu_ramp/floor_chev.mdl` | `models/boba_fett/ramps/sgu_ramp/floor_chev.vmdl` | 4 skins (groupes skin1..skin3); collision : décomposition convexe (2 pièces); taille 26.5×103.9×0.6 |
| `models/boba_fett/ramps/sgu_ramp/sgu_ramp.mdl` | `models/boba_fett/ramps/sgu_ramp/sgu_ramp.vmdl` | 3 skins (groupes skin1..skin2); collision : décomposition convexe (2 pièces); taille 359.1×314.5×80.7 |
| `models/boba_fett/ramps/sgu_ramp/sgu_ramp_old.mdl` | `models/boba_fett/ramps/sgu_ramp/sgu_ramp_old.vmdl` | 3 skins (groupes skin1..skin2); collision : décomposition convexe (2 pièces); taille 359.1×314.5×80.7 |
| `models/boba_fett/ramps/sgu_ramp/sgu_ramp_small.mdl` | `models/boba_fett/ramps/sgu_ramp/sgu_ramp_small.vmdl` | 6 skins (groupes skin1..skin5); collision : décomposition convexe (2 pièces); taille 303.9×266.1×69.1 |
| `models/boba_fett/rings/ori_base.mdl` | `models/boba_fett/rings/ori_base.vmdl` | anims: idle, down, up; collision : modèle animé : enveloppes du .phy CAP (10); taille 222.1×222.1×20.5 |
| `models/boba_fett/rings/ori_ring.mdl` | `models/boba_fett/rings/ori_ring.vmdl` | anims: idle; 2 skins (groupes skin1..skin1); collision : décomposition convexe (10 pièces); taille 162.3×161.1×13.8 |
| `models/boba_fett/rings/ring_platform.mdl` | `models/boba_fett/rings/ring_platform.vmdl` | collision : décomposition convexe (11 pièces); taille 337.5×337.5×110.5 |
| `models/boba_fett/tac/tac.mdl` | `models/boba_fett/tac/tac.vmdl` | anims: idle, pullpin, throw, draw; taille 20.2×22.5×14.6 |
| `models/boba_fett/tac/w_tac.mdl` | `models/boba_fett/tac/w_tac.vmdl` | anims: idle; collision : modèle animé : enveloppes du .phy CAP (1); taille 4.1×4.2×4.2 |
| `models/boba_fett/tac/w_tacthrown.mdl` | `models/boba_fett/tac/w_tacthrown.vmdl` | anims: idle; collision : décomposition convexe (12 pièces); taille 5.8×5.8×5.6 |
| `models/boba_fett/tk-427/models/hide_block.mdl` | `models/boba_fett/tk-427/models/hide_block.vmdl` | 2 skins (groupes skin1..skin1); collision : décomposition convexe (1 pièces); taille 50.5×180.5×52.0 |
| `models/cebt/sga_pwnode.mdl` | `models/cebt/sga_pwnode.vmdl` | collision : décomposition convexe (16 pièces); taille 36.0×23.9×23.5 |
| `models/cos/stargate/iris.mdl` | `models/cos/stargate/iris.vmdl` | anims: iris_01_idle, iris_open_idle, iris_open, iris_close, iris_closed_idle; collision : modèle animé : enveloppes du .phy CAP (1); taille 1.9×321.8×321.9 |
| `models/cryptalchemy_models/destiny/bridge_door/bridge_door.mdl` | `models/cryptalchemy_models/destiny/bridge_door/bridge_door.vmdl` | anims: idle, open, close; collision : modèle animé : enveloppes du .phy CAP (1); taille 21.0×215.5×130.0 |
| `models/cryptalchemy_models/destiny/bridge_door/bridge_door_frame.mdl` | `models/cryptalchemy_models/destiny/bridge_door/bridge_door_frame.vmdl` | collision : décomposition convexe (7 pièces); taille 40.7×237.7×149.5 |
| `models/gmod4phun/atl_frame3.mdl` | `models/gmod4phun/atl_frame3.vmdl` | 3 skins (groupes skin1..skin2); collision : décomposition convexe (5 pièces); taille 10.5×150.6×150.9 |
| `models/gmod4phun/c_lucian_door_opener.mdl` | `models/gmod4phun/c_lucian_door_opener.vmdl` | anims: c_lucian_idle, c_lucian_holster, c_lucian_draw, c_lucian_apply_device; taille 27.4×15.4×12.1 |
| `models/gmod4phun/lucian_door_opener.mdl` | `models/gmod4phun/lucian_door_opener.vmdl` | collision : décomposition convexe (12 pièces); taille 5.2×5.2×1.4 |
| `models/gmod4phun/props/atlantis_door_frame_2.mdl` | `models/gmod4phun/props/atlantis_door_frame_2.vmdl` | collision : décomposition convexe (4 pièces); taille 10.5×317.5×144.5 |
| `models/iziraider/artifacts/ancient_pallet.mdl` | `models/iziraider/artifacts/ancient_pallet.vmdl` | collision : décomposition convexe (2 pièces); taille 20.5×17.7×2.6 |
| `models/iziraider/artifacts/asgard_stone.mdl` | `models/iziraider/artifacts/asgard_stone.vmdl` | collision : décomposition convexe (1 pièces); taille 7.3×6.1×3.2 |
| `models/iziraider/artifacts/eye_ra.mdl` | `models/iziraider/artifacts/eye_ra.vmdl` | collision : décomposition convexe (1 pièces); taille 10.5×13.1×2.3 |
| `models/iziraider/artifacts/quantum_mirror.mdl` | `models/iziraider/artifacts/quantum_mirror.vmdl` | collision : décomposition convexe (4 pièces); taille 23.8×67.6×94.2 |
| `models/iziraider/asuransat/asuran_sat.mdl` | `models/iziraider/asuransat/asuran_sat.vmdl` | collision : décomposition convexe (24 pièces); taille 283.2×523.4×527.7 |
| `models/iziraider/asuransat/gibs/gib1.mdl` | `models/iziraider/asuransat/gibs/gib1.vmdl` | collision : décomposition convexe (8 pièces); taille 279.6×245.9×263.5 |
| `models/iziraider/asuransat/gibs/gib2.mdl` | `models/iziraider/asuransat/gibs/gib2.vmdl` | collision : décomposition convexe (4 pièces); taille 278.0×257.6×187.1 |
| `models/iziraider/asuransat/gibs/gib3.mdl` | `models/iziraider/asuransat/gibs/gib3.vmdl` | collision : décomposition convexe (5 pièces); taille 170.4×182.4×180.0 |
| `models/iziraider/asuransat/gibs/gib4.mdl` | `models/iziraider/asuransat/gibs/gib4.vmdl` | collision : décomposition convexe (4 pièces); taille 278.0×237.0×263.5 |
| `models/iziraider/asuransat/gibs/gib5.mdl` | `models/iziraider/asuransat/gibs/gib5.vmdl` | collision : décomposition convexe (6 pièces); taille 282.0×188.7×187.8 |
| `models/iziraider/asuransat/gibs/gib6.mdl` | `models/iziraider/asuransat/gibs/gib6.vmdl` | collision : décomposition convexe (12 pièces); taille 278.1×257.6×256.1 |
| `models/iziraider/aurora/aurora.mdl` | `models/iziraider/aurora/aurora.vmdl` | collision : décomposition convexe (7 pièces); taille 8172.8×2893.8×1573.7 |
| `models/iziraider/capbuild/building1.mdl` | `models/iziraider/capbuild/building1.vmdl` | collision : décomposition convexe (24 pièces); taille 545.8×761.9×272.6 |
| `models/iziraider/capbuild/building2.mdl` | `models/iziraider/capbuild/building2.vmdl` | collision : décomposition convexe (7 pièces); taille 1088.3×761.9×272.6 |
| `models/iziraider/capbuild/bulding_l.mdl` | `models/iziraider/capbuild/bulding_l.vmdl` | collision : décomposition convexe (24 pièces); taille 923.7×925.4×272.6 |
| `models/iziraider/capbuild/bulding_t.mdl` | `models/iziraider/capbuild/bulding_t.vmdl` | collision : décomposition convexe (20 pièces); taille 1088.4×922.9×272.6 |
| `models/iziraider/capbuild/bulding_x.mdl` | `models/iziraider/capbuild/bulding_x.vmdl` | collision : décomposition convexe (24 pièces); taille 1088.5×1087.5×272.6 |
| `models/iziraider/capbuild/capc.mdl` | `models/iziraider/capbuild/capc.vmdl` | collision : décomposition convexe (2 pièces); taille 55.1×750.2×272.6 |
| `models/iziraider/capbuild/capo.mdl` | `models/iziraider/capbuild/capo.vmdl` | collision : décomposition convexe (7 pièces); taille 55.1×750.2×272.6 |
| `models/iziraider/capbuild/end.mdl` | `models/iziraider/capbuild/end.vmdl` | collision : décomposition convexe (24 pièces); taille 571.6×761.9×272.6 |
| `models/iziraider/capbuild/hangar.mdl` | `models/iziraider/capbuild/hangar.vmdl` | 5 skins (groupes skin1..skin4); collision : décomposition convexe (24 pièces); taille 1374.7×2021.8×639.3; missing material body |
| `models/iziraider/capbuild/hangardoor.mdl` | `models/iziraider/capbuild/hangardoor.vmdl` | collision : décomposition convexe (1 pièces); taille 26.6×441.1×384.1 |
| `models/iziraider/capbuild/pipe.mdl` | `models/iziraider/capbuild/pipe.vmdl` | collision : décomposition convexe (5 pièces); taille 601.7×465.2×276.1 |
| `models/iziraider/capbuild/railguntower.mdl` | `models/iziraider/capbuild/railguntower.vmdl` | collision : décomposition convexe (14 pièces); taille 677.5×390.5×155.0 |
| `models/iziraider/capbuild/runway1.mdl` | `models/iziraider/capbuild/runway1.vmdl` | collision : décomposition convexe (1 pièces); taille 536.8×1037.1×19.3 |
| `models/iziraider/capbuild/runway2.mdl` | `models/iziraider/capbuild/runway2.vmdl` | collision : décomposition convexe (1 pièces); taille 1073.1×1037.1×19.3 |
| `models/iziraider/capbuild/runway3.mdl` | `models/iziraider/capbuild/runway3.vmdl` | collision : décomposition convexe (1 pièces); taille 1623.7×1037.1×19.3 |
| `models/iziraider/capbuild/runway4.mdl` | `models/iziraider/capbuild/runway4.vmdl` | collision : décomposition convexe (1 pièces); taille 2145.7×1037.1×19.3 |
| `models/iziraider/capbuild/runway_end.mdl` | `models/iziraider/capbuild/runway_end.vmdl` | collision : décomposition convexe (1 pièces); taille 1330.4×1037.1×19.3 |
| `models/iziraider/capbuild/runway_t.mdl` | `models/iziraider/capbuild/runway_t.vmdl` | collision : décomposition convexe (2 pièces); taille 1330.4×1623.7×19.3 |
| `models/iziraider/capbuild/runway_x.mdl` | `models/iziraider/capbuild/runway_x.vmdl` | collision : décomposition convexe (3 pièces); taille 1623.7×1623.7×19.3 |
| `models/iziraider/dakara/console.mdl` | `models/iziraider/dakara/console.vmdl` | anims: push1, push2, push3, push4, push5, random, reset, secreto, secretc; collision : modèle animé : enveloppes du .phy CAP (7); taille 81.5×156.3×89.6 |
| `models/iziraider/dakara/dakara.mdl` | `models/iziraider/dakara/dakara.vmdl` | anims: idle, open, close; collision : modèle animé : enveloppes du .phy CAP (79); taille 2255.5×1870.3×4117.7 |
| `models/iziraider/dakara/door_main.mdl` | `models/iziraider/dakara/door_main.vmdl` | anims: idle, open, close; collision : modèle animé : enveloppes du .phy CAP (1); taille 20.8×210.5×170.5 |
| `models/iziraider/dakara/door_secret.mdl` | `models/iziraider/dakara/door_secret.vmdl` | anims: idle, open, close; collision : décomposition convexe (3 pièces); taille 536.2×305.2×390.0 |
| `models/iziraider/deathglider/deathglider.mdl` | `models/iziraider/deathglider/deathglider.vmdl` | collision : décomposition convexe (5 pièces); taille 292.9×561.9×155.0 |
| `models/iziraider/destiny_dhd/body.mdl` | `models/iziraider/destiny_dhd/body.vmdl` | anims: idle; 2 skins (groupes skin1..skin1); collision : modèle animé : enveloppes du .phy CAP (8); taille 35.8×91.8×52.8 |
| `models/iziraider/destiny_dhd/body2.mdl` | `models/iziraider/destiny_dhd/body2.vmdl` | anims: idle; 2 skins (groupes skin1..skin1); collision : modèle animé : enveloppes du .phy CAP (7); taille 35.8×91.8×51.3 |
| `models/iziraider/destiny_dhd/butt_1.mdl` | `models/iziraider/destiny_dhd/butt_1.vmdl` | 2 skins (groupes skin1..skin1); taille 1.5×41.6×3.6 |
| `models/iziraider/destiny_dhd/butt_2.mdl` | `models/iziraider/destiny_dhd/butt_2.vmdl` | 2 skins (groupes skin1..skin1); taille 1.9×38.9×3.6 |
| `models/iziraider/destiny_dhd/butt_3.mdl` | `models/iziraider/destiny_dhd/butt_3.vmdl` | 2 skins (groupes skin1..skin1); taille 3.2×36.2×3.6 |
| `models/iziraider/destiny_dhd/butt_4.mdl` | `models/iziraider/destiny_dhd/butt_4.vmdl` | 2 skins (groupes skin1..skin1); taille 4.5×33.6×3.6 |
| `models/iziraider/destiny_dhd/butt_5.mdl` | `models/iziraider/destiny_dhd/butt_5.vmdl` | 2 skins (groupes skin1..skin1); taille 3.0×41.1×3.6 |
| `models/iziraider/destiny_dhd/butt_6.mdl` | `models/iziraider/destiny_dhd/butt_6.vmdl` | 2 skins (groupes skin1..skin1); taille 1.6×38.4×3.6 |
| `models/iziraider/destiny_dhd/butt_7.mdl` | `models/iziraider/destiny_dhd/butt_7.vmdl` | 2 skins (groupes skin1..skin1); taille 1.5×35.7×3.6 |
| `models/iziraider/destiny_dhd/butt_8.mdl` | `models/iziraider/destiny_dhd/butt_8.vmdl` | 2 skins (groupes skin1..skin1); taille 2.6×33.0×3.6 |
| `models/iziraider/destiny_dhd/butt_a.mdl` | `models/iziraider/destiny_dhd/butt_a.vmdl` | 2 skins (groupes skin1..skin1); taille 4.7×39.1×3.6 |
| `models/iziraider/destiny_dhd/butt_b.mdl` | `models/iziraider/destiny_dhd/butt_b.vmdl` | 2 skins (groupes skin1..skin1); taille 2.6×35.0×3.6 |
| `models/iziraider/destiny_dhd/butt_dhd.mdl` | `models/iziraider/destiny_dhd/butt_dhd.vmdl` | 2 skins (groupes skin1..skin1); taille 5.7×34.5×3.5 |
| `models/iziraider/destiny_dhd/butt_k1.mdl` | `models/iziraider/destiny_dhd/butt_k1.vmdl` | 2 skins (groupes skin1..skin1); taille 8.8×26.6×3.6 |
| `models/iziraider/destiny_dhd/butt_k2.mdl` | `models/iziraider/destiny_dhd/butt_k2.vmdl` | 2 skins (groupes skin1..skin1); taille 6.0×25.4×3.6 |
| `models/iziraider/destiny_dhd/butt_k3.mdl` | `models/iziraider/destiny_dhd/butt_k3.vmdl` | 2 skins (groupes skin1..skin1); taille 3.1×24.2×3.6 |
| `models/iziraider/destiny_dhd/butt_k4.mdl` | `models/iziraider/destiny_dhd/butt_k4.vmdl` | 2 skins (groupes skin1..skin1); taille 2.6×23.0×3.6 |
| `models/iziraider/destiny_dhd/butt_s1.mdl` | `models/iziraider/destiny_dhd/butt_s1.vmdl` | 2 skins (groupes skin1..skin1); taille 10.1×25.0×3.9 |
| `models/iziraider/destiny_dhd/butt_s2.mdl` | `models/iziraider/destiny_dhd/butt_s2.vmdl` | 2 skins (groupes skin1..skin1); taille 7.9×24.0×3.9 |
| `models/iziraider/destiny_dhd/screen.mdl` | `models/iziraider/destiny_dhd/screen.vmdl` | attachments: ScreenCenter; 2 skins (groupes skin1..skin1); taille 20.8×25.5×8.3 |
| `models/iziraider/destinybutton/destinybutton.mdl` | `models/iziraider/destinybutton/destinybutton.vmdl` | 4 skins (groupes skin1..skin3); collision : décomposition convexe (2 pièces); taille 10.9×6.4×2.5 |
| `models/iziraider/destinytimer/timer.mdl` | `models/iziraider/destinytimer/timer.vmdl` | collision : décomposition convexe (1 pièces); taille 21.9×41.5×3.3 |
| `models/iziraider/disabler/disabler.mdl` | `models/iziraider/disabler/disabler.vmdl` | collision : décomposition convexe (12 pièces); taille 4.0×11.6×3.5 |
| `models/iziraider/gatebearing/bearing.mdl` | `models/iziraider/gatebearing/bearing.vmdl` | 2 skins (groupes skin1..skin1); collision : décomposition convexe (14 pièces); taille 76.0×105.5×92.3 |
| `models/iziraider/gateglider/gateglider.mdl` | `models/iziraider/gateglider/gateglider.vmdl` | collision : décomposition convexe (14 pièces); taille 270.7×194.5×176.1 |
| `models/iziraider/gateweapon/gateweapon.mdl` | `models/iziraider/gateweapon/gateweapon.vmdl` | anims: open, close; attachments: emitter0, emitter1, emitter2, emitter3, emitter4; collision : modèle animé : enveloppes du .phy CAP (6); taille 350.1×240.6×130.9 |
| `models/iziraider/horizon/cover1.mdl` | `models/iziraider/horizon/cover1.vmdl` | taille 245.8×62.2×62.2 |
| `models/iziraider/horizon/cover2.mdl` | `models/iziraider/horizon/cover2.vmdl` | taille 245.8×62.2×63.7 |
| `models/iziraider/horizon/cover3.mdl` | `models/iziraider/horizon/cover3.vmdl` | taille 245.8×62.2×62.2 |
| `models/iziraider/horizon/cover4.mdl` | `models/iziraider/horizon/cover4.vmdl` | taille 245.8×62.2×63.7 |
| `models/iziraider/horizon/horizon.mdl` | `models/iziraider/horizon/horizon.vmdl` | anims: idle; attachments: Engine01, Engine02, Engine03, Rocket01, Rocket02, Rocket03, Rocket04, Rocket05, Rocket06, Rocket07, Rocket08, Rocket09, Rocket10; taille 279.3×125.8×127.2 |
| `models/iziraider/horizon/warhead.mdl` | `models/iziraider/horizon/warhead.vmdl` | anims: idle; attachments: Engine; taille 58.7×16.6×26.9 |
| `models/iziraider/ioncannon/ioncannon_cann.mdl` | `models/iziraider/ioncannon/ioncannon_cann.vmdl` | anims: idle, Fire; attachments: Fire1, Fire2, Fire3, Fire4; collision : modèle animé : enveloppes du .phy CAP (18); taille 570.0×167.4×103.5 |
| `models/iziraider/ioncannon/ioncannon_stand.mdl` | `models/iziraider/ioncannon/ioncannon_stand.vmdl` | collision : décomposition convexe (1 pièces); taille 573.9×581.5×23.5 |
| `models/iziraider/ioncannon/ioncannon_turn.mdl` | `models/iziraider/ioncannon/ioncannon_turn.vmdl` | collision : décomposition convexe (10 pièces); taille 464.5×304.4×168.5; normals disagree with winding (check faces in ModelDoc) |
| `models/iziraider/jumper/gibs/backdoor.mdl` | `models/iziraider/jumper/gibs/backdoor.vmdl` | collision : décomposition convexe (1 pièces); taille 254.8×64.9×96.1 |
| `models/iziraider/jumper/gibs/front.mdl` | `models/iziraider/jumper/gibs/front.vmdl` | collision : décomposition convexe (11 pièces); taille 224.5×123.8×110.6 |
| `models/iziraider/jumper/gibs/internal.mdl` | `models/iziraider/jumper/gibs/internal.vmdl` | collision : décomposition convexe (1 pièces); taille 37.2×50.6×109.0 |
| `models/iziraider/jumper/gibs/wepleft.mdl` | `models/iziraider/jumper/gibs/wepleft.vmdl` | collision : décomposition convexe (4 pièces); taille 89.6×182.1×61.0 |
| `models/iziraider/jumper/gibs/wepright.mdl` | `models/iziraider/jumper/gibs/wepright.vmdl` | collision : décomposition convexe (4 pièces); taille 89.6×182.1×57.1 |
| `models/iziraider/jumper/gibs/wingleft.mdl` | `models/iziraider/jumper/gibs/wingleft.vmdl` | collision : décomposition convexe (5 pièces); taille 238.3×219.9×74.0 |
| `models/iziraider/jumper/gibs/wingright.mdl` | `models/iziraider/jumper/gibs/wingright.vmdl` | collision : décomposition convexe (6 pièces); taille 238.3×220.0×74.0 |
| `models/iziraider/jumper/jumper.mdl` | `models/iziraider/jumper/jumper.vmdl` | anims: epodo, epodc, wepo, wepc, bodooro, bodoorc, bcdoorc, bcdooro, dcbulko, dcbulkc, dobulko, dobulkc; attachments: epodleft, epodright; collision : modèle animé : enveloppes du .phy CAP (21); taille 476.9×318.1×143.0 |
| `models/iziraider/kino/kino.mdl` | `models/iziraider/kino/kino.vmdl` | collision : décomposition convexe (4 pièces); taille 5.6×5.8×5.7 |
| `models/iziraider/kinodispenser/kinodispenser.mdl` | `models/iziraider/kinodispenser/kinodispenser.vmdl` | collision : décomposition convexe (9 pièces); taille 34.3×31.8×127.1 |
| `models/iziraider/kinoremote/v_kinoremote.mdl` | `models/iziraider/kinoremote/v_kinoremote.vmdl` | anims: idle, press; taille 20.8×19.3×5.2 |
| `models/iziraider/kinoremote/w_kinoremote.mdl` | `models/iziraider/kinoremote/w_kinoremote.vmdl` | anims: idle; collision : décomposition convexe (1 pièces); taille 12.6×13.3×7.4 |
| `models/iziraider/minigate/minigate.mdl` | `models/iziraider/minigate/minigate.vmdl` | anims: idle; 2 skins (groupes skin1..skin1); collision : modèle animé : enveloppes du .phy CAP (13); taille 15.4×105.7×105.5; normals disagree with winding (check faces in ModelDoc) |
| `models/iziraider/ori_sat/ori_sat.mdl` | `models/iziraider/ori_sat/ori_sat.vmdl` | anims: idle, Spin; attachments: Fire; collision : modèle animé : enveloppes du .phy CAP (5); taille 288.7×288.2×357.3 |
| `models/iziraider/ramp1/ramp1.mdl` | `models/iziraider/ramp1/ramp1.vmdl` | collision : décomposition convexe (2 pièces); taille 772.2×495.8×39.0 |
| `models/iziraider/ramp2/ramp2.mdl` | `models/iziraider/ramp2/ramp2.vmdl` | 4 skins (groupes skin1..skin3); collision : décomposition convexe (2 pièces); taille 823.3×481.6×48.7 |
| `models/iziraider/ramp3/ramp3.mdl` | `models/iziraider/ramp3/ramp3.vmdl` | collision : décomposition convexe (13 pièces); taille 484.0×451.8×360.4 |
| `models/iziraider/ramp4/ramp4.mdl` | `models/iziraider/ramp4/ramp4.vmdl` | collision : décomposition convexe (2 pièces); taille 883.5×762.6×112.6 |
| `models/iziraider/remote/v_remote.mdl` | `models/iziraider/remote/v_remote.vmdl` | anims: primary, secondary, reload; taille 22.4×15.9×29.6 |
| `models/iziraider/remote/w_remote.mdl` | `models/iziraider/remote/w_remote.vmdl` | anims: idle; collision : décomposition convexe (3 pièces); taille 5.5×4.2×6.1 |
| `models/iziraider/ring/ring.mdl` | `models/iziraider/ring/ring.vmdl` | collision : décomposition convexe (9 pièces); taille 16.3×273.9×273.3; normals disagree with winding (check faces in ModelDoc) |
| `models/iziraider/sga_ramp/sga_ramp.mdl` | `models/iziraider/sga_ramp/sga_ramp.vmdl` | collision : décomposition convexe (7 pièces); taille 698.7×521.3×139.9 |
| `models/iziraider/sguramp/sgu_ramp.mdl` | `models/iziraider/sguramp/sgu_ramp.vmdl` | 2 skins (groupes skin1..skin1); collision : décomposition convexe (6 pièces); taille 324.5×304.9×82.3 |
| `models/iziraider/shields/1x1x1.mdl` | `models/iziraider/shields/1x1x1.vmdl` | collision : décomposition convexe (1 pièces); taille 499.5×498.5×500.5; missing material glass |
| `models/iziraider/shields/1x2x1.mdl` | `models/iziraider/shields/1x2x1.vmdl` | collision : décomposition convexe (1 pièces); taille 999.3×498.5×500.5; missing material glass |
| `models/iziraider/shields/2x2x1.mdl` | `models/iziraider/shields/2x2x1.vmdl` | collision : décomposition convexe (1 pièces); taille 999.3×998.4×500.5; missing material glass |
| `models/iziraider/shields/2x2x2.mdl` | `models/iziraider/shields/2x2x2.vmdl` | collision : décomposition convexe (1 pièces); taille 999.3×998.4×1002.3; missing material glass |
| `models/iziraider/shields/2x3x2.mdl` | `models/iziraider/shields/2x3x2.vmdl` | collision : décomposition convexe (1 pièces); taille 1499.1×998.4×1002.3; missing material glass |
| `models/iziraider/shields/3x3x2.mdl` | `models/iziraider/shields/3x3x2.vmdl` | collision : décomposition convexe (1 pièces); taille 1499.1×1499.7×1002.3; missing material glass |
| `models/iziraider/shields/3x3x3.mdl` | `models/iziraider/shields/3x3x3.vmdl` | collision : décomposition convexe (1 pièces); taille 1499.1×1499.7×1506.6; missing material glass |
| `models/iziraider/shields/3x4x3.mdl` | `models/iziraider/shields/3x4x3.vmdl` | collision : décomposition convexe (1 pièces); taille 1999.7×1496.3×1507.3; missing material glass |
| `models/iziraider/shields/4x4x3.mdl` | `models/iziraider/shields/4x4x3.vmdl` | collision : décomposition convexe (1 pièces); taille 1999.7×1997.8×1506.0; missing material glass |
| `models/iziraider/shields/4x4x4.mdl` | `models/iziraider/shields/4x4x4.vmdl` | collision : décomposition convexe (1 pièces); taille 2000.0×1994.2×2007.6; missing material glass |
| `models/iziraider/shields/4x5x4.mdl` | `models/iziraider/shields/4x5x4.vmdl` | collision : décomposition convexe (1 pièces); taille 2494.6×1994.2×2007.6; missing material glass |
| `models/iziraider/shields/5x5x4.mdl` | `models/iziraider/shields/5x5x4.vmdl` | collision : décomposition convexe (1 pièces); taille 2494.6×2485.1×2007.6; missing material glass |
| `models/iziraider/shields/5x5x5.mdl` | `models/iziraider/shields/5x5x5.vmdl` | collision : décomposition convexe (1 pièces); taille 2494.6×2485.1×2506.6; missing material glass |
| `models/iziraider/shields/5x6x5.mdl` | `models/iziraider/shields/5x6x5.vmdl` | collision : décomposition convexe (1 pièces); taille 3001.9×2497.2×2504.5; missing material glass |
| `models/iziraider/shields/6x6x5.mdl` | `models/iziraider/shields/6x6x5.vmdl` | collision : décomposition convexe (1 pièces); taille 3002.6×2995.7×2508.0; missing material glass |
| `models/iziraider/shields/6x6x6.mdl` | `models/iziraider/shields/6x6x6.vmdl` | collision : décomposition convexe (1 pièces); taille 3006.0×2997.2×3017.4; missing material glass |
| `models/iziraider/shields/6x7x6.mdl` | `models/iziraider/shields/6x7x6.vmdl` | collision : décomposition convexe (1 pièces); taille 3489.8×2996.1×3018.9; missing material glass |
| `models/iziraider/shields/7x7x6.mdl` | `models/iziraider/shields/7x7x6.vmdl` | collision : décomposition convexe (1 pièces); taille 3490.7×3490.9×3014.3; missing material glass |
| `models/iziraider/shields/7x7x7.mdl` | `models/iziraider/shields/7x7x7.vmdl` | collision : décomposition convexe (1 pièces); taille 3509.0×3498.7×3522.3; missing material glass |
| `models/iziraider/shields/7x8x7.mdl` | `models/iziraider/shields/7x8x7.vmdl` | collision : décomposition convexe (1 pièces); taille 4004.5×3483.2×3509.7; missing material glass |
| `models/iziraider/shields/8x8x7.mdl` | `models/iziraider/shields/8x8x7.vmdl` | collision : décomposition convexe (1 pièces); taille 4005.5×3988.5×3506.3; missing material glass |
| `models/iziraider/shields/8x8x8.mdl` | `models/iziraider/shields/8x8x8.vmdl` | collision : décomposition convexe (1 pièces); taille 3992.6×3980.9×4007.8; missing material glass |
| `models/iziraider/shuttle/shuttle.mdl` | `models/iziraider/shuttle/shuttle.vmdl` | collision : décomposition convexe (9 pièces); taille 987.9×1054.3×336.7 |
| `models/iziraider/staffweapon/socket.mdl` | `models/iziraider/staffweapon/socket.vmdl` | collision : décomposition convexe (9 pièces); taille 47.0×25.1×64.4 |
| `models/iziraider/staffweapon/stand.mdl` | `models/iziraider/staffweapon/stand.vmdl` | collision : décomposition convexe (17 pièces); taille 83.8×98.1×51.6 |
| `models/iziraider/staffweapon/weapon.mdl` | `models/iziraider/staffweapon/weapon.vmdl` | anims: idle, close, open; attachments: Fire; collision : modèle animé : enveloppes du .phy CAP (4); taille 100.6×20.2×8.2 |
| `models/iziraider/supergate/circle.mdl` | `models/iziraider/supergate/circle.vmdl` | collision : décomposition convexe (1 pièces); taille 39.3×5000.4×5000.4 |
| `models/iziraider/supergate/eh.mdl` | `models/iziraider/supergate/eh.vmdl` | collision : décomposition convexe (1 pièces); taille 4.4×4472.6×4472.6 |
| `models/iziraider/supergate/electric.mdl` | `models/iziraider/supergate/electric.vmdl` | anims: idle; taille 30.2×176.4×211.5 |
| `models/iziraider/supergate/segment.mdl` | `models/iziraider/supergate/segment.vmdl` | anims: idle; attachments: L1, L2, L3, R1, R2, R3; collision : modèle animé : enveloppes du .phy CAP (1); taille 50.6×155.1×248.2 |
| `models/iziraider/zpmhub/zpmhub.mdl` | `models/iziraider/zpmhub/zpmhub.vmdl` | attachments: ZPM1, ZPM2, ZPM3; 2 skins (groupes skin1..skin1); collision : décomposition convexe (24 pièces); taille 48.5×43.1×49.4 |
| `models/james/teltac/gib_chair.mdl` | `models/james/teltac/gib_chair.vmdl` | collision : décomposition convexe (7 pièces); taille 615.7×45.1×221.5 |
| `models/james/teltac/gib_engine.mdl` | `models/james/teltac/gib_engine.vmdl` | collision : décomposition convexe (1 pièces); taille 262.9×63.0×317.4 |
| `models/james/teltac/gib_panel1.mdl` | `models/james/teltac/gib_panel1.vmdl` | anims: idle; collision : modèle animé : enveloppes du .phy CAP (1); taille 506.5×102.0×215.4 |
| `models/james/teltac/gib_panel2.mdl` | `models/james/teltac/gib_panel2.vmdl` | anims: idle; collision : modèle animé : enveloppes du .phy CAP (1); taille 588.4×35.9×205.5 |
| `models/james/teltac/gib_wing1.mdl` | `models/james/teltac/gib_wing1.vmdl` | collision : décomposition convexe (1 pièces); taille 466.8×367.3×129.5 |
| `models/james/teltac/gib_wing2.mdl` | `models/james/teltac/gib_wing2.vmdl` | collision : décomposition convexe (2 pièces); taille 304.4×299.1×315.1 |
| `models/james/teltac/inner_door.mdl` | `models/james/teltac/inner_door.vmdl` | anims: idle, open, close; collision : repli : une enveloppe du mesh de rendu; taille 68.0×72.9×112.1 |
| `models/james/teltac/teltac.mdl` | `models/james/teltac/teltac.vmdl` | anims: idle, hide, unhide; collision : modèle animé : enveloppes du .phy CAP (144); taille 1184.7×830.0×595.8 |
| `models/madjawa/malp/malp.mdl` | `models/madjawa/malp/malp.vmdl` | collision : décomposition convexe (24 pièces); taille 114.7×71.8×58.4 |
| `models/madjawa/malp/malpcam.mdl` | `models/madjawa/malp/malpcam.vmdl` | collision : décomposition convexe (2 pièces); taille 35.3×33.7×51.8 |
| `models/madjawa/malp/malpcamstand.mdl` | `models/madjawa/malp/malpcamstand.vmdl` | collision : décomposition convexe (10 pièces); taille 34.2×34.6×51.5 |
| `models/madjawa/malp/malpwheel.mdl` | `models/madjawa/malp/malpwheel.vmdl` | collision : décomposition convexe (13 pièces); taille 26.5×12.4×26.1 |
| `models/madman07/ag_3/ag_3.mdl` | `models/madman07/ag_3/ag_3.vmdl` | attachments: Fire; collision : décomposition convexe (24 pièces); taille 50.9×50.5×50.5 |
| `models/madman07/ancient_rings/cover.mdl` | `models/madman07/ancient_rings/cover.vmdl` | anims: idle, down, up; collision : modèle animé : enveloppes du .phy CAP (17); taille 173.4×173.4×6.5 |
| `models/madman07/ancient_rings/ring.mdl` | `models/madman07/ancient_rings/ring.vmdl` | collision : décomposition convexe (10 pièces); taille 200.2×200.2×15.2 |
| `models/madman07/anti_priest/anti_priest.mdl` | `models/madman07/anti_priest/anti_priest.vmdl` | anims: idle; 2 skins (groupes skin1..skin1); collision : modèle animé : enveloppes du .phy CAP (1); taille 45.5×45.5×15.8 |
| `models/madman07/asgard_turret/asgard_turret.mdl` | `models/madman07/asgard_turret/asgard_turret.vmdl` | collision : décomposition convexe (16 pièces); taille 159.9×160.5×65.3 |
| `models/madman07/ashen_defence/ashen_defence.mdl` | `models/madman07/ashen_defence/ashen_defence.vmdl` | collision : décomposition convexe (2 pièces); taille 46.0×46.0×21.0 |
| `models/madman07/ashen_defence/ashen_defence_gib.mdl` | `models/madman07/ashen_defence/ashen_defence_gib.vmdl` | collision : décomposition convexe (7 pièces); taille 46.5×46.5×15.0 |
| `models/madman07/com_device/device.mdl` | `models/madman07/com_device/device.vmdl` | collision : décomposition convexe (24 pièces); taille 18.5×18.5×6.5 |
| `models/madman07/com_device/stone.mdl` | `models/madman07/com_device/stone.vmdl` | collision : décomposition convexe (1 pièces); taille 5.2×4.3×2.1 |
| `models/madman07/daedalus/daedalus.mdl` | `models/madman07/daedalus/daedalus.vmdl` | anims: idle; attachments: ALB, ALF, ALT, ARB, ARF, ART, ELB, ELM1, ELM2, ELS1, ELS2, ERB, ERM1, ERM2, ERS1, ERS2, HL1, HL2, HR1, HR2, TLF, TLM, TLT, TLB, TRF, TRM, TRT, TRB, RR1, RR2, RR3, RR4, RR5, RR6, RR7, RR8, RL1, RL2, RL3, RL4, RL5, RL6, RL7, RL8; collision : modèle animé : enveloppes du .phy CAP (95); taille 5840.8×4190.6×1424.7 |
| `models/madman07/daedalus/turret.mdl` | `models/madman07/daedalus/turret.vmdl` | anims: idle_delta, idle, turret_yaw, turret_pitch; attachments: Fire1, Fire2; collision : repli : une enveloppe du mesh de rendu; taille 502.5×99.9×1997.8; delta (additive) sequences skipped: turret_yaw, turret_pitch |
| `models/madman07/destiny_emmiter/destiny_emmiter.mdl` | `models/madman07/destiny_emmiter/destiny_emmiter.vmdl` | anims: idle; 2 skins (groupes skin1..skin1); collision : modèle animé : enveloppes du .phy CAP (35); taille 263.1×380.1×181.5 |
| `models/madman07/destiny_emmiter/destiny_emmiter_anim.mdl` | `models/madman07/destiny_emmiter/destiny_emmiter_anim.vmdl` | anims: idle, Close, Open; 2 skins (groupes skin1..skin1); collision : repli : une enveloppe du mesh de rendu; taille 263.1×380.1×201.0 |
| `models/madman07/directional_nuke/directional_nuke.mdl` | `models/madman07/directional_nuke/directional_nuke.vmdl` | anims: idle; attachments: Screen, Front; collision : modèle animé : enveloppes du .phy CAP (7); taille 32.3×40.5×40.5 |
| `models/madman07/doors/atl_door1.mdl` | `models/madman07/doors/atl_door1.vmdl` | anims: idle, open, close; collision : modèle animé : enveloppes du .phy CAP (1); taille 8.1×100.2×137.8 |
| `models/madman07/doors/atl_door2.mdl` | `models/madman07/doors/atl_door2.vmdl` | anims: idle, open, close; collision : modèle animé : enveloppes du .phy CAP (1); taille 8.5×99.9×137.7 |
| `models/madman07/doors/atl_door2_part.mdl` | `models/madman07/doors/atl_door2_part.vmdl` | anims: idle, open, close; collision : modèle animé : enveloppes du .phy CAP (1); taille 50.2×8.5×137.8 |
| `models/madman07/doors/atl_door3.mdl` | `models/madman07/doors/atl_door3.vmdl` | anims: idle, open, close; collision : modèle animé : enveloppes du .phy CAP (1); taille 4.5×123.6×138.1 |
| `models/madman07/doors/atl_frame.mdl` | `models/madman07/doors/atl_frame.vmdl` | collision : décomposition convexe (5 pièces); taille 30.8×187.4×144.2 |
| `models/madman07/doors/dest_door.mdl` | `models/madman07/doors/dest_door.vmdl` | anims: idle, open, close; collision : modèle animé : enveloppes du .phy CAP (1); taille 7.1×81.3×105.0 |
| `models/madman07/doors/dest_frame.mdl` | `models/madman07/doors/dest_frame.vmdl` | collision : décomposition convexe (8 pièces); taille 26.8×157.9×118.5 |
| `models/madman07/drone_launcher/drone_launcher.mdl` | `models/madman07/drone_launcher/drone_launcher.vmdl` | anims: idle, Open, Close; collision : modèle animé : enveloppes du .phy CAP (1); taille 209.6×242.0×33.6 |
| `models/madman07/f302/body.mdl` | `models/madman07/f302/body.vmdl` | anims: idle; attachments: EngineC, EngineL, EngineR, Cocpit1, Cocpit2, TurretL, TurretR; collision : modèle animé : enveloppes du .phy CAP (18); taille 466.7×748.7×180.6 |
| `models/madman07/f302/cocpit.mdl` | `models/madman07/f302/cocpit.vmdl` | anims: idle, Open, Close; collision : décomposition convexe (9 pièces); taille 125.7×66.2×55.8 |
| `models/madman07/f302/gate_clamp.mdl` | `models/madman07/f302/gate_clamp.vmdl` | collision : décomposition convexe (4 pièces); taille 40.5×295.5×52.0 |
| `models/madman07/f302/missile.mdl` | `models/madman07/f302/missile.vmdl` | anims: idle; attachments: Engine; collision : modèle animé : enveloppes du .phy CAP (1); taille 135.9×19.2×16.8 |
| `models/madman07/f302/rocket_clamp.mdl` | `models/madman07/f302/rocket_clamp.vmdl` | anims: idle; attachments: Rocket1, Rocket2, Rocket3, Rocket4; collision : modèle animé : enveloppes du .phy CAP (1); taille 128.9×497.9×67.0 |
| `models/madman07/f302/seat1.mdl` | `models/madman07/f302/seat1.vmdl` | collision : décomposition convexe (9 pièces); taille 21.9×15.9×26.6 |
| `models/madman07/f302/seat2.mdl` | `models/madman07/f302/seat2.vmdl` | collision : décomposition convexe (9 pièces); taille 21.9×15.9×26.6 |
| `models/madman07/f302/wheels.mdl` | `models/madman07/f302/wheels.vmdl` | anims: idle, Open, Close; collision : repli : une enveloppe du mesh de rendu; taille 219.3×439.1×143.8 |
| `models/madman07/gdo/gdo_v.mdl` | `models/madman07/gdo/gdo_v.vmdl` | anims: idle, primaryattack; taille 22.5×17.0×19.0 |
| `models/madman07/gdo/gdo_w.mdl` | `models/madman07/gdo/gdo_w.vmdl` | anims: idle; collision : modèle animé : enveloppes du .phy CAP (1); taille 7.5×3.6×4.0 |
| `models/madman07/main_weapon/big_barrel.mdl` | `models/madman07/main_weapon/big_barrel.vmdl` | anims: idle, fire; attachments: Fire; collision : décomposition convexe (1 pièces); taille 772.0×56.7×53.8 |
| `models/madman07/main_weapon/big_barrel_light.mdl` | `models/madman07/main_weapon/big_barrel_light.vmdl` | anims: idle, fire; taille 769.9×52.1×46.3 |
| `models/madman07/main_weapon/main_small.mdl` | `models/madman07/main_weapon/main_small.vmdl` | collision : décomposition convexe (6 pièces); taille 78.3×125.3×188.6 |
| `models/madman07/main_weapon/main_stand.mdl` | `models/madman07/main_weapon/main_stand.vmdl` | collision : décomposition convexe (1 pièces); taille 274.5×319.5×17.5 |
| `models/madman07/main_weapon/main_turn.mdl` | `models/madman07/main_weapon/main_turn.vmdl` | collision : décomposition convexe (6 pièces); taille 361.2×287.5×170.4 |
| `models/madman07/main_weapon/small_barrel.mdl` | `models/madman07/main_weapon/small_barrel.vmdl` | anims: idle, fire; attachments: Fire; collision : décomposition convexe (1 pièces); taille 348.8×61.7×60.8 |
| `models/madman07/main_weapon/small_barrel_light.mdl` | `models/madman07/main_weapon/small_barrel_light.vmdl` | anims: idle, fire; taille 284.8×59.0×8.3 |
| `models/madman07/middle_cannon/middle_cann.mdl` | `models/madman07/middle_cannon/middle_cann.vmdl` | anims: idle, Fire; attachments: Fire; collision : décomposition convexe (1 pièces); taille 228.0×9.8×10.0 |
| `models/madman07/middle_cannon/middle_stand.mdl` | `models/madman07/middle_cannon/middle_stand.vmdl` | collision : décomposition convexe (4 pièces); taille 217.7×223.7×8.6 |
| `models/madman07/middle_cannon/middle_turn.mdl` | `models/madman07/middle_cannon/middle_turn.vmdl` | collision : décomposition convexe (2 pièces); taille 159.8×158.2×54.0 |
| `models/madman07/minidrone_platform/key_v.mdl` | `models/madman07/minidrone_platform/key_v.vmdl` | anims: idle; 2 skins (groupes skin1..skin1); taille 17.9×11.7×5.4 |
| `models/madman07/minidrone_platform/key_w.mdl` | `models/madman07/minidrone_platform/key_w.vmdl` | 2 skins (groupes skin1..skin1); collision : décomposition convexe (3 pièces); taille 4.0×2.1×0.6 |
| `models/madman07/minidrone_platform/platform.mdl` | `models/madman07/minidrone_platform/platform.vmdl` | attachments: Fire; 2 skins (groupes skin1..skin1); collision : décomposition convexe (5 pièces); taille 102.1×57.7×146.7 |
| `models/madman07/ori_main/ori_main.mdl` | `models/madman07/ori_main/ori_main.vmdl` | collision : décomposition convexe (12 pièces); taille 160.5×160.5×17.3 |
| `models/madman07/ori_ramp/ori_ramp.mdl` | `models/madman07/ori_ramp/ori_ramp.vmdl` | collision : décomposition convexe (5 pièces); taille 865.3×419.2×495.4 |
| `models/madman07/overped/overped.mdl` | `models/madman07/overped/overped.vmdl` | collision : décomposition convexe (2 pièces); taille 95.5×145.5×30.5 |
| `models/madman07/railgun/cann.mdl` | `models/madman07/railgun/cann.vmdl` | anims: idle; attachments: Fire; collision : modèle animé : enveloppes du .phy CAP (25); taille 186.1×89.7×69.8 |
| `models/madman07/railgun/stand.mdl` | `models/madman07/railgun/stand.vmdl` | collision : décomposition convexe (10 pièces); taille 213.6×213.6×30.1 |
| `models/madman07/railgun/turn.mdl` | `models/madman07/railgun/turn.vmdl` | anims: idle; attachments: Ball, head, pelvis, chest, lefthand, righthand, leftfoot, rightfoot, ScreenCenter; collision : modèle animé : enveloppes du .phy CAP (38); taille 119.7×132.8×110.6 |
| `models/madman07/ring_panel/ancient/panel.mdl` | `models/madman07/ring_panel/ancient/panel.vmdl` | 10 skins (groupes skin1..skin9); collision : décomposition convexe (1 pièces); taille 2.0×9.5×22.5 |
| `models/madman07/ring_panel/ancient_panel.mdl` | `models/madman07/ring_panel/ancient_panel.vmdl` | 10 skins (groupes skin1..skin9); collision : décomposition convexe (1 pièces); taille 2.0×9.5×22.5 |
| `models/madman07/ring_panel/goauld_panel.mdl` | `models/madman07/ring_panel/goauld_panel.vmdl` | anims: idle; 7 skins (groupes skin1..skin6); collision : modèle animé : enveloppes du .phy CAP (1); taille 3.7×17.5×26.5 |
| `models/madman07/shields/atlantis.mdl` | `models/madman07/shields/atlantis.vmdl` | taille 556.2×556.2×209.3 |
| `models/madman07/shields/box.mdl` | `models/madman07/shields/box.vmdl` | taille 402.0×402.0×402.0 |
| `models/madman07/shields/destiny_shield.mdl` | `models/madman07/shields/destiny_shield.vmdl` | collision : décomposition convexe (1 pièces); taille 1183.5×1206.9×426.8; missing material test |
| `models/madman07/shields/goauld_iris.mdl` | `models/madman07/shields/goauld_iris.vmdl` | collision : décomposition convexe (1 pièces); taille 56.8×297.7×297.7 |
| `models/madman07/shields/jumper_shield_close.mdl` | `models/madman07/shields/jumper_shield_close.vmdl` | collision : décomposition convexe (1 pièces); taille 603.0×285.5×197.3; missing material metal |
| `models/madman07/shields/jumper_shield_open.mdl` | `models/madman07/shields/jumper_shield_open.vmdl` | collision : décomposition convexe (1 pièces); taille 603.0×415.4×197.3; missing material metal |
| `models/madman07/shields/sphere.mdl` | `models/madman07/shields/sphere.vmdl` | taille 402.0×402.0×402.0 |
| `models/madman07/ship_rail/ship_cann.mdl` | `models/madman07/ship_rail/ship_cann.vmdl` | anims: idle, Fire; attachments: Fire; collision : décomposition convexe (1 pièces); taille 102.8×17.8×17.8 |
| `models/madman07/ship_rail/ship_stand.mdl` | `models/madman07/ship_rail/ship_stand.vmdl` | collision : décomposition convexe (24 pièces); taille 123.7×123.7×23.2 |
| `models/madman07/ship_rail/ship_turn.mdl` | `models/madman07/ship_rail/ship_turn.vmdl` | collision : décomposition convexe (13 pièces); taille 110.0×104.6×55.0 |
| `models/madman07/small_cannon/small_cann.mdl` | `models/madman07/small_cannon/small_cann.vmdl` | anims: idle, FireTop, FireBottom; attachments: FireTop, FireBottom; collision : modèle animé : enveloppes du .phy CAP (3); taille 109.5×11.0×25.9 |
| `models/madman07/small_cannon/small_stand.mdl` | `models/madman07/small_cannon/small_stand.vmdl` | collision : décomposition convexe (1 pièces); taille 103.4×103.4×8.0 |
| `models/madman07/small_cannon/small_turn.mdl` | `models/madman07/small_cannon/small_turn.vmdl` | collision : décomposition convexe (7 pièces); taille 98.5×100.2×50.5 |
| `models/madman07/spawn_ramp/spawn_ring.mdl` | `models/madman07/spawn_ramp/spawn_ring.vmdl` | collision : décomposition convexe (4 pièces); taille 225.1×219.6×96.3 |
| `models/madman07/stargate/base.mdl` | `models/madman07/stargate/base.vmdl` | 2 skins (groupes skin1..skin1); collision : décomposition convexe (8 pièces); taille 18.3×280.5×280.5 |
| `models/madman07/stargate/base_atlantis.mdl` | `models/madman07/stargate/base_atlantis.vmdl` | anims: idle; bodygroups: glyphs; collision : modèle animé : enveloppes du .phy CAP (37); taille 247.9×280.5×280.5 |
| `models/madman07/stargate/base_movie.mdl` | `models/madman07/stargate/base_movie.vmdl` | collision : décomposition convexe (8 pièces); taille 18.3×280.5×280.5 |
| `models/madman07/stargate/chevron.mdl` | `models/madman07/stargate/chevron.vmdl` | anims: idle, LockUnlock, LockUnlockLong, LockUnlockMovie, Lock, UnLock; 7 skins (groupes skin1..skin6); taille 17.3×144.7×155.3 |
| `models/madman07/stargate/chevron_movie.mdl` | `models/madman07/stargate/chevron_movie.vmdl` | anims: idle, LockUnlock, LockUnlockLong, Lock, UnLock; 3 skins (groupes skin1..skin2); taille 17.4×144.7×155.3 |
| `models/madman07/stargate/ring_sg1.mdl` | `models/madman07/stargate/ring_sg1.vmdl` | 2 skins (groupes skin1..skin1); taille 4.1×248.0×248.0 |
| `models/madman07/supergate_dhd/supergate_dhd.mdl` | `models/madman07/supergate_dhd/supergate_dhd.vmdl` | collision : décomposition convexe (12 pièces); taille 29.9×29.9×21.0 |
| `models/madman07/telchak/telchak.mdl` | `models/madman07/telchak/telchak.vmdl` | 2 skins (groupes skin1..skin1); collision : décomposition convexe (24 pièces); taille 21.5×21.5×21.5 |
| `models/madman07/tokra_shield/controller.mdl` | `models/madman07/tokra_shield/controller.vmdl` | 2 skins (groupes skin1..skin1); collision : décomposition convexe (1 pièces); taille 71.7×9.2×3.5 |
| `models/madman07/tokra_shield/generator.mdl` | `models/madman07/tokra_shield/generator.vmdl` | 2 skins (groupes skin1..skin1); collision : décomposition convexe (1 pièces); taille 5.1×8.0×130.9 |
| `models/madman07/tokra_shield/shield.mdl` | `models/madman07/tokra_shield/shield.vmdl` | taille 0.5×0.5×130.0 |
| `models/madman07/wall_decoration/decoration1.mdl` | `models/madman07/wall_decoration/decoration1.vmdl` | collision : décomposition convexe (4 pièces); taille 7.8×30.0×100.7 |
| `models/madman07/wall_decoration/decoration2.mdl` | `models/madman07/wall_decoration/decoration2.vmdl` | anims: idle; collision : modèle animé : enveloppes du .phy CAP (1); taille 16.5×25.5×100.5 |
| `models/madman07/wall_decoration/decoration3.mdl` | `models/madman07/wall_decoration/decoration3.vmdl` | anims: idle; collision : modèle animé : enveloppes du .phy CAP (1); taille 16.5×34.8×100.5 |
| `models/madman07/wall_decoration/light1.mdl` | `models/madman07/wall_decoration/light1.vmdl` | collision : décomposition convexe (20 pièces); taille 191.0×165.5×10.5 |
| `models/madman07/wraith_dart/wraith_dart.mdl` | `models/madman07/wraith_dart/wraith_dart.vmdl` | anims: idle; attachments: Engine, FireR, FireL, Cocpit, Suck, SuckB; collision : modèle animé : enveloppes du .phy CAP (5); taille 567.5×271.6×126.5 |
| `models/markjaw/2010_ramp.mdl` | `models/markjaw/2010_ramp.vmdl` | 4 skins (groupes skin1..skin3); collision : décomposition convexe (8 pièces); taille 333.2×587.4×146.1 |
| `models/markjaw/atlantis_console/console.mdl` | `models/markjaw/atlantis_console/console.vmdl` | 2 skins (groupes skin1..skin1); collision : décomposition convexe (8 pièces); taille 36.1×105.7×48.5 |
| `models/markjaw/atlantis_holo/holo.mdl` | `models/markjaw/atlantis_holo/holo.vmdl` | 2 skins (groupes skin1..skin1); collision : décomposition convexe (3 pièces); taille 200.5×200.5×67.2; missing material buttons_on |
| `models/markjaw/dhd/buttons/b1.mdl` | `models/markjaw/dhd/buttons/b1.vmdl` | 2 skins (groupes skin1..skin1); taille 50.3×32.7×58.3 |
| `models/markjaw/dhd/buttons/b10.mdl` | `models/markjaw/dhd/buttons/b10.vmdl` | 2 skins (groupes skin1..skin1); taille 50.3×32.9×58.3 |
| `models/markjaw/dhd/buttons/b11.mdl` | `models/markjaw/dhd/buttons/b11.vmdl` | 2 skins (groupes skin1..skin1); taille 54.0×32.7×54.5 |
| `models/markjaw/dhd/buttons/b12.mdl` | `models/markjaw/dhd/buttons/b12.vmdl` | 2 skins (groupes skin1..skin1); taille 55.1×27.9×55.6 |
| `models/markjaw/dhd/buttons/b13.mdl` | `models/markjaw/dhd/buttons/b13.vmdl` | 2 skins (groupes skin1..skin1); taille 56.0×22.9×56.4 |
| `models/markjaw/dhd/buttons/b14.mdl` | `models/markjaw/dhd/buttons/b14.vmdl` | 2 skins (groupes skin1..skin1); taille 56.6×17.7×57.1 |
| `models/markjaw/dhd/buttons/b15.mdl` | `models/markjaw/dhd/buttons/b15.vmdl` | 2 skins (groupes skin1..skin1); taille 57.1×12.6×57.6 |
| `models/markjaw/dhd/buttons/b16.mdl` | `models/markjaw/dhd/buttons/b16.vmdl` | 2 skins (groupes skin1..skin1); taille 57.1×12.7×57.6 |
| `models/markjaw/dhd/buttons/b17.mdl` | `models/markjaw/dhd/buttons/b17.vmdl` | 2 skins (groupes skin1..skin1); taille 56.6×17.9×57.1 |
| `models/markjaw/dhd/buttons/b18.mdl` | `models/markjaw/dhd/buttons/b18.vmdl` | 2 skins (groupes skin1..skin1); taille 56.0×23.0×56.4 |
| `models/markjaw/dhd/buttons/b19.mdl` | `models/markjaw/dhd/buttons/b19.vmdl` | 2 skins (groupes skin1..skin1); taille 55.1×28.0×55.6 |
| `models/markjaw/dhd/buttons/b2.mdl` | `models/markjaw/dhd/buttons/b2.vmdl` | 2 skins (groupes skin1..skin1); taille 51.4×27.9×59.3 |
| `models/markjaw/dhd/buttons/b20.mdl` | `models/markjaw/dhd/buttons/b20.vmdl` | 2 skins (groupes skin1..skin1); taille 54.0×32.9×54.5 |
| `models/markjaw/dhd/buttons/b21.mdl` | `models/markjaw/dhd/buttons/b21.vmdl` | 2 skins (groupes skin1..skin1); taille 57.8×32.7×50.8 |
| `models/markjaw/dhd/buttons/b22.mdl` | `models/markjaw/dhd/buttons/b22.vmdl` | 2 skins (groupes skin1..skin1); taille 58.9×27.9×51.8 |
| `models/markjaw/dhd/buttons/b23.mdl` | `models/markjaw/dhd/buttons/b23.vmdl` | 2 skins (groupes skin1..skin1); taille 59.7×22.9×52.7 |
| `models/markjaw/dhd/buttons/b24.mdl` | `models/markjaw/dhd/buttons/b24.vmdl` | 2 skins (groupes skin1..skin1); taille 60.4×17.7×53.3 |
| `models/markjaw/dhd/buttons/b25.mdl` | `models/markjaw/dhd/buttons/b25.vmdl` | 2 skins (groupes skin1..skin1); taille 60.9×12.6×53.8 |
| `models/markjaw/dhd/buttons/b26.mdl` | `models/markjaw/dhd/buttons/b26.vmdl` | 2 skins (groupes skin1..skin1); taille 60.9×12.7×53.8 |
| `models/markjaw/dhd/buttons/b27.mdl` | `models/markjaw/dhd/buttons/b27.vmdl` | 2 skins (groupes skin1..skin1); taille 60.4×17.9×53.3 |
| `models/markjaw/dhd/buttons/b28.mdl` | `models/markjaw/dhd/buttons/b28.vmdl` | 2 skins (groupes skin1..skin1); taille 59.7×23.0×52.7 |
| `models/markjaw/dhd/buttons/b29.mdl` | `models/markjaw/dhd/buttons/b29.vmdl` | 2 skins (groupes skin1..skin1); taille 58.9×28.0×51.8 |
| `models/markjaw/dhd/buttons/b3.mdl` | `models/markjaw/dhd/buttons/b3.vmdl` | 2 skins (groupes skin1..skin1); taille 52.2×22.9×60.2 |
| `models/markjaw/dhd/buttons/b30.mdl` | `models/markjaw/dhd/buttons/b30.vmdl` | 2 skins (groupes skin1..skin1); taille 57.8×32.9×50.8 |
| `models/markjaw/dhd/buttons/b31.mdl` | `models/markjaw/dhd/buttons/b31.vmdl` | 2 skins (groupes skin1..skin1); taille 61.6×32.7×47.0 |
| `models/markjaw/dhd/buttons/b32.mdl` | `models/markjaw/dhd/buttons/b32.vmdl` | 2 skins (groupes skin1..skin1); taille 62.6×27.9×48.1 |
| `models/markjaw/dhd/buttons/b33.mdl` | `models/markjaw/dhd/buttons/b33.vmdl` | 2 skins (groupes skin1..skin1); taille 63.5×22.9×48.9 |
| `models/markjaw/dhd/buttons/b34.mdl` | `models/markjaw/dhd/buttons/b34.vmdl` | 2 skins (groupes skin1..skin1); taille 64.1×17.7×49.6 |
| `models/markjaw/dhd/buttons/b35.mdl` | `models/markjaw/dhd/buttons/b35.vmdl` | 2 skins (groupes skin1..skin1); taille 64.1×17.9×49.6 |
| `models/markjaw/dhd/buttons/b36.mdl` | `models/markjaw/dhd/buttons/b36.vmdl` | 2 skins (groupes skin1..skin1); taille 63.5×23.0×48.9 |
| `models/markjaw/dhd/buttons/b37.mdl` | `models/markjaw/dhd/buttons/b37.vmdl` | 2 skins (groupes skin1..skin1); taille 62.6×28.0×48.1 |
| `models/markjaw/dhd/buttons/b38.mdl` | `models/markjaw/dhd/buttons/b38.vmdl` | 2 skins (groupes skin1..skin1); taille 61.6×32.9×47.0 |
| `models/markjaw/dhd/buttons/b39.mdl` | `models/markjaw/dhd/buttons/b39.vmdl` | 2 skins (groupes skin1..skin1); taille 53.8×3.9×61.2 |
| `models/markjaw/dhd/buttons/b4.mdl` | `models/markjaw/dhd/buttons/b4.vmdl` | 2 skins (groupes skin1..skin1); taille 52.9×17.7×60.8 |
| `models/markjaw/dhd/buttons/b5.mdl` | `models/markjaw/dhd/buttons/b5.vmdl` | 2 skins (groupes skin1..skin1); taille 53.3×12.6×61.3 |
| `models/markjaw/dhd/buttons/b6.mdl` | `models/markjaw/dhd/buttons/b6.vmdl` | 2 skins (groupes skin1..skin1); taille 53.3×12.7×61.3 |
| `models/markjaw/dhd/buttons/b7.mdl` | `models/markjaw/dhd/buttons/b7.vmdl` | 2 skins (groupes skin1..skin1); taille 52.9×17.9×60.8 |
| `models/markjaw/dhd/buttons/b8.mdl` | `models/markjaw/dhd/buttons/b8.vmdl` | 2 skins (groupes skin1..skin1); taille 52.2×23.0×60.2 |
| `models/markjaw/dhd/buttons/b9.mdl` | `models/markjaw/dhd/buttons/b9.vmdl` | 2 skins (groupes skin1..skin1); taille 51.4×28.0×59.3 |
| `models/markjaw/dhd/buttons/chev.mdl` | `models/markjaw/dhd/buttons/chev.vmdl` | 2 skins (groupes skin1..skin1); taille 59.3×5.8×61.6 |
| `models/markjaw/dhd/dhd.mdl` | `models/markjaw/dhd/dhd.vmdl` | 2 skins (groupes skin1..skin1); collision : décomposition convexe (5 pièces); taille 83.5×181.7×84.7 |
| `models/markjaw/dhd/dhd_base.mdl` | `models/markjaw/dhd/dhd_base.vmdl` | 2 skins (groupes skin1..skin1); collision : décomposition convexe (6 pièces); taille 83.5×181.7×84.7 |
| `models/markjaw/dhd_new/buttons/b1.mdl` | `models/markjaw/dhd_new/buttons/b1.vmdl` | 8 skins (groupes skin1..skin7); taille 24.3×19.1×52.1 |
| `models/markjaw/dhd_new/buttons/b10.mdl` | `models/markjaw/dhd_new/buttons/b10.vmdl` | 8 skins (groupes skin1..skin7); taille 13.5×16.1×50.7 |
| `models/markjaw/dhd_new/buttons/b11.mdl` | `models/markjaw/dhd_new/buttons/b11.vmdl` | 8 skins (groupes skin1..skin7); taille 9.9×14.7×50.0 |
| `models/markjaw/dhd_new/buttons/b12.mdl` | `models/markjaw/dhd_new/buttons/b12.vmdl` | 8 skins (groupes skin1..skin7); taille 7.6×11.4×49.5 |
| `models/markjaw/dhd_new/buttons/b13.mdl` | `models/markjaw/dhd_new/buttons/b13.vmdl` | 8 skins (groupes skin1..skin7); taille 7.3×6.7×49.1 |
| `models/markjaw/dhd_new/buttons/b14.mdl` | `models/markjaw/dhd_new/buttons/b14.vmdl` | 8 skins (groupes skin1..skin7); taille 6.3×5.7×48.9 |
| `models/markjaw/dhd_new/buttons/b15.mdl` | `models/markjaw/dhd_new/buttons/b15.vmdl` | 8 skins (groupes skin1..skin7); taille 7.3×10.2×49.1 |
| `models/markjaw/dhd_new/buttons/b16.mdl` | `models/markjaw/dhd_new/buttons/b16.vmdl` | 8 skins (groupes skin1..skin7); taille 7.6×14.9×49.5 |
| `models/markjaw/dhd_new/buttons/b17.mdl` | `models/markjaw/dhd_new/buttons/b17.vmdl` | 8 skins (groupes skin1..skin7); taille 9.9×18.1×50.0 |
| `models/markjaw/dhd_new/buttons/b18.mdl` | `models/markjaw/dhd_new/buttons/b18.vmdl` | 8 skins (groupes skin1..skin7); taille 13.5×19.6×50.7 |
| `models/markjaw/dhd_new/buttons/b19.mdl` | `models/markjaw/dhd_new/buttons/b19.vmdl` | 8 skins (groupes skin1..skin7); taille 19.0×19.7×51.4 |
| `models/markjaw/dhd_new/buttons/b2.mdl` | `models/markjaw/dhd_new/buttons/b2.vmdl` | 8 skins (groupes skin1..skin7); taille 28.6×16.7×52.6 |
| `models/markjaw/dhd_new/buttons/b20.mdl` | `models/markjaw/dhd_new/buttons/b20.vmdl` | 8 skins (groupes skin1..skin7); taille 20.4×12.7×53.5 |
| `models/markjaw/dhd_new/buttons/b21.mdl` | `models/markjaw/dhd_new/buttons/b21.vmdl` | 8 skins (groupes skin1..skin7); taille 23.1×11.2×53.8 |
| `models/markjaw/dhd_new/buttons/b22.mdl` | `models/markjaw/dhd_new/buttons/b22.vmdl` | 8 skins (groupes skin1..skin7); taille 24.9×8.6×54.0 |
| `models/markjaw/dhd_new/buttons/b23.mdl` | `models/markjaw/dhd_new/buttons/b23.vmdl` | 8 skins (groupes skin1..skin7); taille 25.5×5.3×54.1 |
| `models/markjaw/dhd_new/buttons/b24.mdl` | `models/markjaw/dhd_new/buttons/b24.vmdl` | 8 skins (groupes skin1..skin7); taille 25.5×3.5×54.1 |
| `models/markjaw/dhd_new/buttons/b25.mdl` | `models/markjaw/dhd_new/buttons/b25.vmdl` | 8 skins (groupes skin1..skin7); taille 24.9×5.1×54.0 |
| `models/markjaw/dhd_new/buttons/b26.mdl` | `models/markjaw/dhd_new/buttons/b26.vmdl` | 8 skins (groupes skin1..skin7); taille 23.1×7.7×53.8 |
| `models/markjaw/dhd_new/buttons/b27.mdl` | `models/markjaw/dhd_new/buttons/b27.vmdl` | 8 skins (groupes skin1..skin7); taille 20.4×9.2×53.5 |
| `models/markjaw/dhd_new/buttons/b28.mdl` | `models/markjaw/dhd_new/buttons/b28.vmdl` | 8 skins (groupes skin1..skin7); taille 17.0×9.5×53.2 |
| `models/markjaw/dhd_new/buttons/b29.mdl` | `models/markjaw/dhd_new/buttons/b29.vmdl` | 8 skins (groupes skin1..skin7); taille 13.7×9.5×52.8 |
| `models/markjaw/dhd_new/buttons/b3.mdl` | `models/markjaw/dhd_new/buttons/b3.vmdl` | 8 skins (groupes skin1..skin7); taille 31.4×12.7×53.0 |
| `models/markjaw/dhd_new/buttons/b30.mdl` | `models/markjaw/dhd_new/buttons/b30.vmdl` | 8 skins (groupes skin1..skin7); taille 11.8×8.6×52.5 |
| `models/markjaw/dhd_new/buttons/b31.mdl` | `models/markjaw/dhd_new/buttons/b31.vmdl` | 8 skins (groupes skin1..skin7); taille 10.2×6.5×52.2 |
| `models/markjaw/dhd_new/buttons/b32.mdl` | `models/markjaw/dhd_new/buttons/b32.vmdl` | 8 skins (groupes skin1..skin7); taille 9.0×4.3×52.0 |
| `models/markjaw/dhd_new/buttons/b33.mdl` | `models/markjaw/dhd_new/buttons/b33.vmdl` | 8 skins (groupes skin1..skin7); taille 8.4×3.6×51.9 |
| `models/markjaw/dhd_new/buttons/b34.mdl` | `models/markjaw/dhd_new/buttons/b34.vmdl` | 8 skins (groupes skin1..skin7); taille 9.0×7.0×52.0 |
| `models/markjaw/dhd_new/buttons/b35.mdl` | `models/markjaw/dhd_new/buttons/b35.vmdl` | 8 skins (groupes skin1..skin7); taille 10.2×10.0×52.2 |
| `models/markjaw/dhd_new/buttons/b36.mdl` | `models/markjaw/dhd_new/buttons/b36.vmdl` | 8 skins (groupes skin1..skin7); taille 11.8×12.1×52.5 |
| `models/markjaw/dhd_new/buttons/b37.mdl` | `models/markjaw/dhd_new/buttons/b37.vmdl` | 8 skins (groupes skin1..skin7); taille 13.7×13.0×52.8 |
| `models/markjaw/dhd_new/buttons/b38.mdl` | `models/markjaw/dhd_new/buttons/b38.vmdl` | 8 skins (groupes skin1..skin7); taille 17.0×13.0×53.2 |
| `models/markjaw/dhd_new/buttons/b4.mdl` | `models/markjaw/dhd_new/buttons/b4.vmdl` | 8 skins (groupes skin1..skin7); taille 32.4×7.5×53.2 |
| `models/markjaw/dhd_new/buttons/b5.mdl` | `models/markjaw/dhd_new/buttons/b5.vmdl` | 8 skins (groupes skin1..skin7); taille 32.4×5.6×53.2 |
| `models/markjaw/dhd_new/buttons/b6.mdl` | `models/markjaw/dhd_new/buttons/b6.vmdl` | 8 skins (groupes skin1..skin7); taille 31.4×9.2×53.0 |
| `models/markjaw/dhd_new/buttons/b7.mdl` | `models/markjaw/dhd_new/buttons/b7.vmdl` | 8 skins (groupes skin1..skin7); taille 28.6×13.2×52.6 |
| `models/markjaw/dhd_new/buttons/b8.mdl` | `models/markjaw/dhd_new/buttons/b8.vmdl` | 8 skins (groupes skin1..skin7); taille 24.3×15.6×52.1 |
| `models/markjaw/dhd_new/buttons/b9.mdl` | `models/markjaw/dhd_new/buttons/b9.vmdl` | 8 skins (groupes skin1..skin7); taille 19.0×16.2×51.4 |
| `models/markjaw/dhd_new/buttons/dialorb.mdl` | `models/markjaw/dhd_new/buttons/dialorb.vmdl` | 8 skins (groupes skin1..skin7); taille 18.9×9.7×55.7 |
| `models/markjaw/dhd_new/dhd.mdl` | `models/markjaw/dhd_new/dhd.vmdl` | 8 skins (groupes skin1..skin7); collision : décomposition convexe (24 pièces); taille 59.5×63.4×55.7 |
| `models/markjaw/dhd_new/dhd_base.mdl` | `models/markjaw/dhd_new/dhd_base.vmdl` | 4 skins (groupes skin1..skin3); collision : décomposition convexe (24 pièces); taille 59.5×63.4×54.5 |
| `models/markjaw/dhd_new/dhd_open.mdl` | `models/markjaw/dhd_new/dhd_open.vmdl` | 4 skins (groupes skin1..skin3); collision : décomposition convexe (24 pièces); taille 60.9×63.9×52.9 |
| `models/markjaw/drone_chair/chair.mdl` | `models/markjaw/drone_chair/chair.vmdl` | anims: idleC, idleO, open, close; 2 skins (groupes skin1..skin1); collision : repli : une enveloppe du mesh de rendu; taille 66.4×39.4×67.7 |
| `models/markjaw/drone_chair/chair_base.mdl` | `models/markjaw/drone_chair/chair_base.vmdl` | 6 skins (groupes skin1..skin5); collision : décomposition convexe (4 pièces); taille 235.4×205.3×16.6 |
| `models/markjaw/gate_buster.mdl` | `models/markjaw/gate_buster.vmdl` | collision : décomposition convexe (7 pièces); taille 84.5×33.3×32.5 |
| `models/markjaw/gate_buster_cart.mdl` | `models/markjaw/gate_buster_cart.vmdl` | collision : décomposition convexe (24 pièces); taille 102.5×41.7×37.4 |
| `models/markjaw/lsd/lsd_v.mdl` | `models/markjaw/lsd/lsd_v.vmdl` | anims: idle; attachments: Screen; taille 17.0×13.7×7.9 |
| `models/markjaw/lsd/lsd_w.mdl` | `models/markjaw/lsd/lsd_w.vmdl` | anims: idle; collision : modèle animé : enveloppes du .phy CAP (1); taille 7.3×5.6×1.4 |
| `models/markjaw/mcd/mcd.mdl` | `models/markjaw/mcd/mcd.vmdl` | 4 skins (groupes skin1..skin3); collision : décomposition convexe (24 pièces); taille 54.9×54.9×37.2 |
| `models/markjaw/merlin_device.mdl` | `models/markjaw/merlin_device.vmdl` | 2 skins (groupes skin1..skin1); collision : décomposition convexe (2 pièces); taille 14.4×31.5×4.3 |
| `models/markjaw/midway/midway.mdl` | `models/markjaw/midway/midway.vmdl` | collision : décomposition convexe (24 pièces); taille 1456.9×1010.8×874.5 |
| `models/markjaw/naquadah_generator.mdl` | `models/markjaw/naquadah_generator.vmdl` | 3 skins (groupes skin1..skin2); collision : décomposition convexe (4 pièces); taille 62.1×20.5×20.9 |
| `models/markjaw/sgc_starmap/sgc_starmap.mdl` | `models/markjaw/sgc_starmap/sgc_starmap.vmdl` | collision : décomposition convexe (6 pièces); taille 6.5×107.9×107.9; some sequences live in an external .ani or an $includemodel: skipped |
| `models/markjaw/sgu_ramp.mdl` | `models/markjaw/sgu_ramp.vmdl` | 2 skins (groupes skin1..skin1); collision : décomposition convexe (9 pièces); taille 378.5×309.6×151.3 |
| `models/markjaw/table/table.mdl` | `models/markjaw/table/table.vmdl` | collision : décomposition convexe (2 pièces); taille 93.0×245.6×37.1 |
| `models/micropro/asuragun/v_asugun/v_asugun.mdl` | `models/micropro/asuragun/v_asugun/v_asugun.vmdl` | anims: idle, fire, draw, holster, idletolow, lowtoidle, lowidle; attachments: muzzle; 2 skins (groupes skin1..skin1); taille 40.4×20.6×23.1; missing material , |
| `models/micropro/asuragun/w_asugun/w_asugun.mdl` | `models/micropro/asuragun/w_asugun/w_asugun.vmdl` | anims: idle, idle2; attachments: muzzle; collision : modèle animé : enveloppes du .phy CAP (1); taille 13.4×2.2×7.0 |
| `models/micropro/shield_gen.mdl` | `models/micropro/shield_gen.vmdl` | anims: idle; collision : modèle animé : enveloppes du .phy CAP (1); taille 10.5×19.5×4.5 |
| `models/micropro/zpmslot/zpm_slot.mdl` | `models/micropro/zpmslot/zpm_slot.vmdl` | anims: idleD, idleU, eject, accept; attachments: zpm; 4 skins (groupes skin1..skin3); collision : modèle animé : enveloppes du .phy CAP (1); taille 36.5×14.4×36.4 |
| `models/miriam/minidrone/minidrone.mdl` | `models/miriam/minidrone/minidrone.vmdl` | anims: idle; collision : décomposition convexe (7 pièces); taille 4.8×5.2×1.7 |
| `models/miriam/v_dexgun.mdl` | `models/miriam/v_dexgun.vmdl` | anims: idle01, fire, draw, reload, holster, idletolow, lowtoidle, lowidle; attachments: muzzle; taille 35.0×17.9×14.8 |
| `models/naquada-reactor.mdl` | `models/naquada-reactor.vmdl` | anims: idle, open, close; collision : modèle animé : enveloppes du .phy CAP (1); taille 10.5×35.9×14.5 |
| `models/pg_props/pg_charaktere/pg_wraith_player.mdl` | `models/pg_props/pg_charaktere/pg_wraith_player.vmdl` | anims: ragdoll; attachments: forward, anim_attachment_RH, anim_attachment_LH, anim_attachment_head; collision : repli : une enveloppe du mesh de rendu; taille 26.0×26.0×72.0; bounds differ from the MDL hull (check in ModelDoc) |
| `models/pg_props/pg_charaktere/pg_wraith_test.mdl` | `models/pg_props/pg_charaktere/pg_wraith_test.vmdl` | anims: ragdoll, pg_handssub_test, pg_auasaugen_g, pg_idle_hands01, run_all, pg_run_hands, walk_all, pg_walk_hands, pg_Crouch_walk_all, pg_Crouch_Idle_weapon, pg_Crouch_walk_hands, pg_Crouch_Idle_hands, pg_punchLeft_g, pg_punchRight_g, pg_handpos_granate, pg_granate_throw, pg_idle_granate, pg_Crouch_Idle_Granate, pg_Crouch_walk_granate, pg_walk_granate; attachments: eyes, mouth, chest, forward, anim_attachment_RH, anim_attachment_LH, anim_attachment_head, hand; collision : repli : une enveloppe du mesh de rendu; taille 16.0×37.6×75.9 |
| `models/pg_props/pg_stargate/pg_asuran_hub.mdl` | `models/pg_props/pg_stargate/pg_asuran_hub.vmdl` | anims: idle, up, up_idle, down; attachments: zpm; 2 skins (groupes skin1..skin1); collision : modèle animé : enveloppes du .phy CAP (14); taille 48.2×63.3×53.5 |
| `models/pg_props/pg_stargate/pg_atlantis_test.mdl` | `models/pg_props/pg_stargate/pg_atlantis_test.vmdl` | collision : décomposition convexe (11 pièces); taille 491.2×403.2×79.2 |
| `models/pg_props/pg_stargate/pg_latern.mdl` | `models/pg_props/pg_stargate/pg_latern.vmdl` | 2 skins (groupes skin1..skin1); collision : décomposition convexe (7 pièces); taille 15.1×6.2×22.8 |
| `models/pg_props/pg_stargate/pg_replicator.mdl` | `models/pg_props/pg_stargate/pg_replicator.vmdl` | anims: dieing, dead, rebuild, impulse, walk_slow, jump, fly, land, aim_all, idle, aim_attack, idleAttack, Walk, wAttack, Walk_attack, Run, Run_attack, ragdoll; collision : repli : une enveloppe du mesh de rendu; taille 39.5×33.4×22.6; delta (additive) sequences skipped: aim_all, aim_attack |
| `models/pg_props/pg_stargate/pg_shot.mdl` | `models/pg_props/pg_stargate/pg_shot.vmdl` | collision : décomposition convexe (1 pièces); taille 2.7×2.8×16.2 |
| `models/pg_props/pg_stargate/pg_shot_used.mdl` | `models/pg_props/pg_stargate/pg_shot_used.vmdl` | collision : décomposition convexe (5 pièces); taille 2.8×3.0×15.6 |
| `models/pg_props/pg_stargate/pg_zpm.mdl` | `models/pg_props/pg_stargate/pg_zpm.vmdl` | 2 skins (groupes skin1..skin1); collision : décomposition convexe (2 pièces); taille 12.8×12.8×25.7; normals disagree with winding (check faces in ModelDoc) |
| `models/pg_props/pg_weapons/pg_60cal_gun.mdl` | `models/pg_props/pg_weapons/pg_60cal_gun.vmdl` | anims: aim_all, idle, shot; attachments: Fire_shot; collision : repli : une enveloppe du mesh de rendu; taille 72.4×40.8×99.2; bounds differ from the MDL hull (check in ModelDoc); delta (additive) sequences skipped: aim_all |
| `models/pg_props/pg_weapons/pg_60cal_stand.mdl` | `models/pg_props/pg_weapons/pg_60cal_stand.vmdl` | collision : décomposition convexe (14 pièces); taille 45.2×43.1×51.4 |
| `models/pg_props/pg_weapons/pg_healthkit_v.mdl` | `models/pg_props/pg_weapons/pg_healthkit_v.vmdl` | anims: push, getshot, giveshot, healself, idle, draw; taille 93.7×103.0×39.0 |
| `models/pg_props/pg_weapons/pg_healthkit_w.mdl` | `models/pg_props/pg_weapons/pg_healthkit_w.vmdl` | attachments: 1; collision : décomposition convexe (1 pièces); taille 20.6×18.2×14.5 |
| `models/pg_props/pg_weapons/pg_replicator_v.mdl` | `models/pg_props/pg_weapons/pg_replicator_v.vmdl` | anims: idle01, walk01, run01, fire01, fire02, draw, flip; taille 21.8×16.2×17.3 |
| `models/pg_props/pg_weapons/pg_shot_v.mdl` | `models/pg_props/pg_weapons/pg_shot_v.vmdl` | anims: draw, idle, heal; taille 14.0×22.2×17.0 |
| `models/pg_props/pg_weapons/pg_sta_granate.mdl` | `models/pg_props/pg_weapons/pg_sta_granate.vmdl` | collision : décomposition convexe (1 pièces); taille 8.0×7.7×10.5 |
| `models/pg_props/pg_weapons/pg_test_weapon.mdl` | `models/pg_props/pg_weapons/pg_test_weapon.vmdl` | anims: idle01, fire01, draw, reload; attachments: muzzle; taille 40.7×28.9×28.4 |
| `models/pg_props/pg_weapons/pg_test_weapon_w.mdl` | `models/pg_props/pg_weapons/pg_test_weapon_w.vmdl` | anims: idle; attachments: 1; collision : repli : une enveloppe du mesh de rendu; taille 13.5×49.4×4.7 |
| `models/pg_props/pg_weapons/pg_wraith_hands.mdl` | `models/pg_props/pg_weapons/pg_wraith_hands.vmdl` | anims: idle01, attackLeft, attackRight, attackRight2, draw; taille 25.2×33.6×33.3 |
| `models/pg_props/pg_weapons/pg_wraith_hands_granate.mdl` | `models/pg_props/pg_weapons/pg_wraith_hands_granate.vmdl` | anims: attack01, idle, up, upidle, upthrow, attack02, draw; taille 114.4×58.4×103.0 |
| `models/pg_props/pg_weapons/pg_wraith_hands_granate_w.mdl` | `models/pg_props/pg_weapons/pg_wraith_hands_granate_w.vmdl` | attachments: 1; collision : décomposition convexe (1 pièces); taille 6.7×7.5×6.7 |
| `models/pg_props/pg_weapons/pg_wraithblaster.mdl` | `models/pg_props/pg_weapons/pg_wraithblaster.vmdl` | collision : décomposition convexe (1 pièces); taille 263.0×30.1×34.6 |
| `models/pg_props/pg_weapons/pg_wraithblaster_viewmodel.mdl` | `models/pg_props/pg_weapons/pg_wraithblaster_viewmodel.vmdl` | anims: idle01, fire01, draw, reload; attachments: muzzle; taille 40.7×28.9×28.4 |
| `models/pg_props/pg_zpm/pg_zpm.mdl` | `models/pg_props/pg_zpm/pg_zpm.vmdl` | 4 skins (groupes skin1..skin3); collision : décomposition convexe (2 pièces); taille 7.8×7.7×14.0; normals disagree with winding (check faces in ModelDoc) |
| `models/pg_props/pg_zpm/pg_zpm_hub.mdl` | `models/pg_props/pg_zpm/pg_zpm_hub.vmdl` | 2 skins (groupes skin1..skin1); collision : décomposition convexe (16 pièces); taille 57.2×60.3×47.8 |
| `models/pyro_overloader/overloader.mdl` | `models/pyro_overloader/overloader.vmdl` | anims: idle; attachments: emitter1, emitter2, emitter3, emitter4, emitter5, emitter6, emitter0; collision : modèle animé : enveloppes du .phy CAP (9); taille 171.2×132.2×113.0 |
| `models/roltzy/w_sodan.mdl` | `models/roltzy/w_sodan.vmdl` | collision : décomposition convexe (17 pièces); taille 11.8×6.4×6.5 |
| `models/sandeno/naquadah_bottle.mdl` | `models/sandeno/naquadah_bottle.vmdl` | anims: idle; collision : modèle animé : enveloppes du .phy CAP (1); taille 2.5×2.5×8.5; missing material gate |
| `models/sgorlin/stargate_horizon_orlin.mdl` | `models/sgorlin/stargate_horizon_orlin.vmdl` | anims: idle; taille 0.7×96.0×96.0 |
| `models/sgorlin/stargate_shielde_orlin.mdl` | `models/sgorlin/stargate_shielde_orlin.vmdl` | anims: idle; collision : décomposition convexe (1 pièces); taille 0.7×96.0×96.0 |
| `models/sgw/hatak/sgw_hatak.mdl` | `models/sgw/hatak/sgw_hatak.vmdl` | collision : décomposition convexe (24 pièces); taille 6114.2×6221.4×3198.2 |
| `models/the_sniper_9/universe/stargate/floorchevron.mdl` | `models/the_sniper_9/universe/stargate/floorchevron.vmdl` | 2 skins (groupes skin1..skin1); collision : décomposition convexe (2 pièces); taille 12.7×54.0×1.1; missing material <UniverseChevronOff>; missing material <UniverseChevronOn> |
| `models/the_sniper_9/universe/stargate/innersymbols1-18.mdl` | `models/the_sniper_9/universe/stargate/innersymbols1-18.vmdl` | bodygroups: symbol3, symbol6, symbol8, symbol15; taille 2.8×136.3×267.7 |
| `models/the_sniper_9/universe/stargate/innersymbols19-36.mdl` | `models/the_sniper_9/universe/stargate/innersymbols19-36.vmdl` | bodygroups: symbol20, symbol23, symbol27, symbol30, symbol34; taille 2.8×136.3×267.7 |
| `models/the_sniper_9/universe/stargate/symbolon.mdl` | `models/the_sniper_9/universe/stargate/symbolon.vmdl` | taille 2.8×20.3×134.1 |
| `models/the_sniper_9/universe/stargate/universechevrons.mdl` | `models/the_sniper_9/universe/stargate/universechevrons.vmdl` | 2 skins (groupes skin1..skin1); taille 17.8×276.1×275.3; missing material <UniverseChevronOff>; missing material <UniverseChevronOn> |
| `models/the_sniper_9/universe/stargate/universegate.mdl` | `models/the_sniper_9/universe/stargate/universegate.vmdl` | collision : décomposition convexe (9 pièces); taille 17.7×278.6×278.8 |
| `models/tiny/atl_transporter/atl_transporter.mdl` | `models/tiny/atl_transporter/atl_transporter.vmdl` | anims: idle, open, close; collision : modèle animé : enveloppes du .phy CAP (29); taille 80.1×127.8×143.5 |
| `models/tiny/playermodels/prior_pm.mdl` | `models/tiny/playermodels/prior_pm.vmdl` | anims: ragdoll; attachments: eyes, mouth, chest, forward, anim_attachment_RH, anim_attachment_LH, anim_attachment_head; collision : repli : une enveloppe du mesh de rendu; taille 16.2×52.7×76.0; missing material Mouth |
| `models/v_zat_tauri.mdl` | `models/v_zat_tauri.vmdl` | anims: idle, shoot, shoot1, shoot2, draw, holster; attachments: muzzle; taille 41.0×28.1×31.5 |
| `models/viktork/player/anubis.mdl` | `models/viktork/player/anubis.vmdl` | anims: player_stand, player_fall, fall_idle, ragdoll; attachments: grenade0, grenade1, grenade2, grenade3, pistol, primary, defusekit, lfoot, rfoot, muzzle_flash, eyes; 2 skins (groupes skin1..skin1); collision : modèle animé : enveloppes du .phy CAP (15); taille 124.7×49.8×97.0 |
| `models/viktork/player/scout_tau.mdl` | `models/viktork/player/scout_tau.vmdl` | anims: player_stand, player_fall, fall_idle, ragdoll; attachments: grenade0, grenade1, grenade2, grenade3, pistol, primary, defusekit, lfoot, rfoot, muzzle_flash, eyes; collision : repli : une enveloppe du mesh de rendu; taille 104.2×49.8×77.1 |
| `models/votekick/s_turret.mdl` | `models/votekick/s_turret.vmdl` | collision : décomposition convexe (3 pièces); taille 13.1×8.1×79.5 |
| `models/w_dexgun.mdl` | `models/w_dexgun.vmdl` | anims: idle; attachments: muzzle; collision : modèle animé : enveloppes du .phy CAP (1); taille 8.8×15.5×4.2; normals disagree with winding (check faces in ModelDoc) |
| `models/w_hdevice.mdl` | `models/w_hdevice.vmdl` | anims: idle; attachments: muzzle; collision : modèle animé : enveloppes du .phy CAP (1); taille 10.3×17.1×5.7; normals disagree with winding (check faces in ModelDoc) |
| `models/w_zat.mdl` | `models/w_zat.vmdl` | anims: idle; attachments: muzzle; collision : modèle animé : enveloppes du .phy CAP (1); taille 34.2×16.8×4.2 |
| `models/weapons/v_dexgun.mdl` | `models/weapons/v_dexgun.vmdl` | anims: idle01, fire, draw, reload, holster, idletolow, lowtoidle, lowidle; attachments: muzzle; taille 35.0×17.9×14.8 |
| `models/weapons/v_knife_d.mdl` | `models/weapons/v_knife_d.vmdl` | anims: idle, draw, stab, stab_miss, midslash1, midslash2; taille 47.5×16.1×11.0 |
| `models/weapons/v_models/v_hdevice.mdl` | `models/weapons/v_models/v_hdevice.vmdl` | anims: draw, idle, shoot1, take, shoot2, holster; attachments: muzzle; taille 31.4×11.9×25.3; normals disagree with winding (check faces in ModelDoc) |
| `models/weapons/w_knife_d.mdl` | `models/weapons/w_knife_d.vmdl` | anims: idle; collision : repli : une enveloppe du mesh de rendu; taille 11.4×11.7×17.4 |
| `models/zsdaniel/ancient-obelisk/obelisk.mdl` | `models/zsdaniel/ancient-obelisk/obelisk.vmdl` | collision : décomposition convexe (2 pièces); taille 45.5×45.5×206.0 |
| `models/zsdaniel/atlantis-dhd/dhd.mdl` | `models/zsdaniel/atlantis-dhd/dhd.vmdl` | 2 skins (groupes skin1..skin1); collision : décomposition convexe (1 pièces); taille 28.3×38.0×3.5 |
| `models/zsdaniel/atlantis_console/buttons/b1.mdl` | `models/zsdaniel/atlantis_console/buttons/b1.vmdl` | 2 skins (groupes skin1..skin1); taille 25.8×16.9×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b10.mdl` | `models/zsdaniel/atlantis_console/buttons/b10.vmdl` | 2 skins (groupes skin1..skin1); taille 20.2×6.3×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b11.mdl` | `models/zsdaniel/atlantis_console/buttons/b11.vmdl` | 2 skins (groupes skin1..skin1); taille 20.2×5.7×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b12.mdl` | `models/zsdaniel/atlantis_console/buttons/b12.vmdl` | 2 skins (groupes skin1..skin1); taille 20.2×6.4×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b13.mdl` | `models/zsdaniel/atlantis_console/buttons/b13.vmdl` | 2 skins (groupes skin1..skin1); taille 14.6×24.0×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b14.mdl` | `models/zsdaniel/atlantis_console/buttons/b14.vmdl` | 2 skins (groupes skin1..skin1); taille 14.6×20.5×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b15.mdl` | `models/zsdaniel/atlantis_console/buttons/b15.vmdl` | 2 skins (groupes skin1..skin1); taille 14.6×16.9×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b16.mdl` | `models/zsdaniel/atlantis_console/buttons/b16.vmdl` | 2 skins (groupes skin1..skin1); taille 14.6×13.4×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b17.mdl` | `models/zsdaniel/atlantis_console/buttons/b17.vmdl` | 2 skins (groupes skin1..skin1); taille 14.6×6.3×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b18.mdl` | `models/zsdaniel/atlantis_console/buttons/b18.vmdl` | 2 skins (groupes skin1..skin1); taille 14.6×5.7×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b19.mdl` | `models/zsdaniel/atlantis_console/buttons/b19.vmdl` | 2 skins (groupes skin1..skin1); taille 14.6×6.4×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b2.mdl` | `models/zsdaniel/atlantis_console/buttons/b2.vmdl` | 2 skins (groupes skin1..skin1); taille 25.8×13.4×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b20.mdl` | `models/zsdaniel/atlantis_console/buttons/b20.vmdl` | 2 skins (groupes skin1..skin1); taille 14.6×10.0×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b21.mdl` | `models/zsdaniel/atlantis_console/buttons/b21.vmdl` | 2 skins (groupes skin1..skin1); taille 8.9×24.0×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b22.mdl` | `models/zsdaniel/atlantis_console/buttons/b22.vmdl` | 2 skins (groupes skin1..skin1); taille 8.9×20.5×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b23.mdl` | `models/zsdaniel/atlantis_console/buttons/b23.vmdl` | 2 skins (groupes skin1..skin1); taille 8.9×16.9×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b24.mdl` | `models/zsdaniel/atlantis_console/buttons/b24.vmdl` | 2 skins (groupes skin1..skin1); taille 8.9×13.4×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b25.mdl` | `models/zsdaniel/atlantis_console/buttons/b25.vmdl` | 2 skins (groupes skin1..skin1); taille 8.9×9.9×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b26.mdl` | `models/zsdaniel/atlantis_console/buttons/b26.vmdl` | 2 skins (groupes skin1..skin1); taille 8.9×6.3×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b27.mdl` | `models/zsdaniel/atlantis_console/buttons/b27.vmdl` | 2 skins (groupes skin1..skin1); taille 8.9×5.7×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b28.mdl` | `models/zsdaniel/atlantis_console/buttons/b28.vmdl` | 2 skins (groupes skin1..skin1); taille 8.9×6.4×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b29.mdl` | `models/zsdaniel/atlantis_console/buttons/b29.vmdl` | 2 skins (groupes skin1..skin1); taille 8.9×10.0×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b3.mdl` | `models/zsdaniel/atlantis_console/buttons/b3.vmdl` | 2 skins (groupes skin1..skin1); taille 25.8×9.9×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b30.mdl` | `models/zsdaniel/atlantis_console/buttons/b30.vmdl` | 2 skins (groupes skin1..skin1); taille 4.9×20.5×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b31.mdl` | `models/zsdaniel/atlantis_console/buttons/b31.vmdl` | 2 skins (groupes skin1..skin1); taille 4.9×16.9×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b32.mdl` | `models/zsdaniel/atlantis_console/buttons/b32.vmdl` | 2 skins (groupes skin1..skin1); taille 4.9×13.4×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b33.mdl` | `models/zsdaniel/atlantis_console/buttons/b33.vmdl` | 2 skins (groupes skin1..skin1); taille 4.9×9.9×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b34.mdl` | `models/zsdaniel/atlantis_console/buttons/b34.vmdl` | 2 skins (groupes skin1..skin1); taille 4.9×6.3×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b35.mdl` | `models/zsdaniel/atlantis_console/buttons/b35.vmdl` | 2 skins (groupes skin1..skin1); taille 4.9×5.7×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b36.mdl` | `models/zsdaniel/atlantis_console/buttons/b36.vmdl` | 2 skins (groupes skin1..skin1); taille 4.9×6.4×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b37.mdl` | `models/zsdaniel/atlantis_console/buttons/b37.vmdl` | 2 skins (groupes skin1..skin1); taille 14.6×9.9×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b4.mdl` | `models/zsdaniel/atlantis_console/buttons/b4.vmdl` | 2 skins (groupes skin1..skin1); taille 25.8×6.3×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b5.mdl` | `models/zsdaniel/atlantis_console/buttons/b5.vmdl` | 2 skins (groupes skin1..skin1); taille 25.8×5.7×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b6.mdl` | `models/zsdaniel/atlantis_console/buttons/b6.vmdl` | 2 skins (groupes skin1..skin1); taille 20.2×20.5×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b7.mdl` | `models/zsdaniel/atlantis_console/buttons/b7.vmdl` | 2 skins (groupes skin1..skin1); taille 20.2×16.9×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b8.mdl` | `models/zsdaniel/atlantis_console/buttons/b8.vmdl` | 2 skins (groupes skin1..skin1); taille 20.2×13.4×0.4 |
| `models/zsdaniel/atlantis_console/buttons/b9.mdl` | `models/zsdaniel/atlantis_console/buttons/b9.vmdl` | 2 skins (groupes skin1..skin1); taille 20.2×9.9×0.4 |
| `models/zsdaniel/atlantis_console/console.mdl` | `models/zsdaniel/atlantis_console/console.vmdl` | 2 skins (groupes skin1..skin1); collision : décomposition convexe (8 pièces); taille 62.6×82.2×46.4 |
| `models/zsdaniel/atlantis_console/dhd.mdl` | `models/zsdaniel/atlantis_console/dhd.vmdl` | 2 skins (groupes skin1..skin1); bodygroups: buttons; collision : décomposition convexe (8 pièces); taille 62.6×82.2×46.6 |
| `models/zsdaniel/icarus_ramp/icarus_ramp.mdl` | `models/zsdaniel/icarus_ramp/icarus_ramp.vmdl` | 2 skins (groupes skin1..skin1); collision : décomposition convexe (24 pièces); taille 592.4×375.3×354.2 |
| `models/zsdaniel/minigate-ramp/ramp.mdl` | `models/zsdaniel/minigate-ramp/ramp.vmdl` | collision : décomposition convexe (20 pièces); taille 58.6×104.8×41.9 |
| `models/zsdaniel/ori-ringpanel/panel.mdl` | `models/zsdaniel/ori-ringpanel/panel.vmdl` | 8 skins (groupes skin1..skin7); collision : décomposition convexe (1 pièces); taille 3.1×34.0×18.6 |
| `models/zsdaniel/ramp/ramp.mdl` | `models/zsdaniel/ramp/ramp.vmdl` | collision : décomposition convexe (8 pièces); taille 246.9×350.5×65.4 |
| `models/zup/drone/drone.mdl` | `models/zup/drone/drone.vmdl` | 2 skins (groupes skin1..skin1); collision : décomposition convexe (17 pièces); taille 32.0×9.7×8.5 |
| `models/zup/ramps/brick_01.mdl` | `models/zup/ramps/brick_01.vmdl` | collision : décomposition convexe (4 pièces); taille 272.5×384.8×160.1 |
| `models/zup/ramps/brick_01_small.mdl` | `models/zup/ramps/brick_01_small.vmdl` | collision : décomposition convexe (4 pièces); taille 272.5×384.8×160.1 |
| `models/zup/ramps/sgc_ramp.mdl` | `models/zup/ramps/sgc_ramp.vmdl` | collision : décomposition convexe (24 pièces); taille 536.5×416.5×288.5 |
| `models/zup/ramps/sgc_ramp_small.mdl` | `models/zup/ramps/sgc_ramp_small.vmdl` | collision : décomposition convexe (24 pièces); taille 348.9×270.9×187.7 |
| `models/zup/shields/1024_shield.mdl` | `models/zup/shields/1024_shield.vmdl` | 2 skins (groupes skin1..skin1); collision : décomposition convexe (1 pièces); taille 1024.5×1024.5×1024.5; missing material zpm; missing material zpm_on |
| `models/zup/shields/200_shield.mdl` | `models/zup/shields/200_shield.vmdl` | collision : décomposition convexe (1 pièces); taille 200.5×200.5×200.5 |
| `models/zup/staff/v_staff.mdl` | `models/zup/staff/v_staff.vmdl` | anims: idle, draw, disengage, shoot1; attachments: muzzle; taille 47.2×16.3×25.5; missing material v_hand_sheet |
| `models/zup/staff/w_staff.mdl` | `models/zup/staff/w_staff.vmdl` | anims: idle1, draw, fire, holster; collision : modèle animé : enveloppes du .phy CAP (1); taille 94.8×12.9×40.4 |
| `models/zup/stargate/atlantis_shield_.mdl` | `models/zup/stargate/atlantis_shield_.vmdl` | collision : décomposition convexe (1 pièces); taille 1.5×213.4×213.4 |
| `models/zup/stargate/iris.mdl` | `models/zup/stargate/iris.vmdl` | anims: iris_01_idle, iris_open_idle, iris_open, iris_close, iris_closed_idle; collision : modèle animé : enveloppes du .phy CAP (1); taille 1.9×321.8×321.9 |
| `models/zup/stargate/sga_dial_part1.mdl` | `models/zup/stargate/sga_dial_part1.vmdl` | bodygroups: body; taille 3.8×134.7×247.4 |
| `models/zup/stargate/sga_dial_part2.mdl` | `models/zup/stargate/sga_dial_part2.vmdl` | bodygroups: body; taille 3.8×134.7×247.4 |
| `models/zup/stargate/sga_incoming_part1.mdl` | `models/zup/stargate/sga_incoming_part1.vmdl` | bodygroups: body; taille 3.8×134.7×247.4 |
| `models/zup/stargate/sga_incoming_part2.mdl` | `models/zup/stargate/sga_incoming_part2.vmdl` | bodygroups: body; taille 3.8×247.9×248.0 |
| `models/zup/stargate/sga_shield.mdl` | `models/zup/stargate/sga_shield.vmdl` | collision : décomposition convexe (1 pièces); taille 2.0×213.9×213.9 |
| `models/zup/stargate/stargate_horizon.mdl` | `models/zup/stargate/stargate_horizon.vmdl` | taille 1.5×213.4×213.4 |

## Avant / après : porte SG-1, DHD, iris

Règles : `tools/assets/pbr_config.json`. « Avant » = la première conversion (copie Source 1 : rugosité par défaut, métal 0, enveloppe unique).

| Modèle | Collision après |
|---|---|
| `models/madman07/stargate/base.mdl` | décomposition convexe (8 pièces) |
| `models/madman07/stargate/ring_sg1.mdl` | aucune (pas de .phy dans CAP, ou exclu) |
| `models/madman07/stargate/chevron.mdl` | aucune (pas de .phy dans CAP, ou exclu) |
| `models/zup/stargate/iris.mdl` | modèle animé : enveloppes du .phy CAP (1) |
| `models/markjaw/dhd_new/dhd_base.mdl` | décomposition convexe (24 pièces) |
| `models/markjaw/dhd_new/buttons/b1.mdl` | aucune (pas de .phy dans CAP, ou exclu) |
| `models/markjaw/dhd_new/buttons/dialorb.mdl` | aucune (pas de .phy dans CAP, ou exclu) |
| `models/zup/stargate/stargate_horizon.mdl` | aucune (pas de .phy dans CAP, ou exclu) |

| Matériau | Modèle | Avant | Après |
|---|---|---|---|
| `madman07/stargate/base_infinity` | base | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité carte : phong exp 33 → 0.49, masque = alpha de la normal map ; métal 0.85 (type « métal des portes et de l'iris ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `madman07/stargate/base_sg1` | base | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité carte : phong exp 22 → 0.54, masque = alpha de la normal map ; métal 0.85 (type « métal des portes et de l'iris ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `madman07/stargate/inner_infinity` | base | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité carte : phong exp 33 → 0.49, masque = alpha de la normal map ; métal 0.85 (type « métal des portes et de l'iris ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `madman07/stargate/inner_sg1` | base | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité carte : phong exp 22 → 0.54, masque = alpha de la normal map ; métal 0.85 (type « métal des portes et de l'iris ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `madman07/stargate/side_infinity` | base | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité 0.84 (phong exp 33 → 0.49, masque uniforme (alpha de la normal map)) ; métal 0.85 (type « métal des portes et de l'iris ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `madman07/stargate/side_sg1` | base | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité carte : phong exp 22 → 0.54, masque = alpha de la normal map ; métal 0.85 (type « métal des portes et de l'iris ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `madman07/stargate/glyphs_infinity` | ring_sg1 | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité 0.84 (phong exp 33 → 0.49, masque uniforme (alpha de la normal map)) ; métal 0.85 (type « métal des portes et de l'iris ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `madman07/stargate/glyphs_sg1` | ring_sg1 | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité carte : phong exp 22 → 0.54, masque = alpha de la normal map ; métal 0.85 (type « métal des portes et de l'iris ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `madman07/stargate/chev_infinity` | chevron | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité 0.84 (phong exp 33 → 0.49, masque uniforme (alpha de la normal map)) ; métal 0.85 (type « métal des portes et de l'iris ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `madman07/stargate/chev_sg1` | chevron | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité carte : phong exp 22 → 0.54, masque = alpha de la normal map ; métal 0.85 (type « métal des portes et de l'iris ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `madman07/stargate/chev_sga` | chevron | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité carte : phong exp 22 → 0.54, masque = alpha de la normal map ; métal 0.85 (type « métal des portes et de l'iris ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `madman07/stargate/light_back_infinity` | chevron | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité 0.84 (phong exp 33 → 0.49, masque uniforme (alpha de la normal map)) ; métal 0.85 (type « métal des portes et de l'iris ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `madman07/stargate/light_back_sg1` | chevron | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité 0.85 (phong exp 22 → 0.54, masque uniforme (alpha de la normal map)) ; métal 0.85 (type « métal des portes et de l'iris ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `madman07/stargate/light_back_sga` | chevron | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité 0.86 (phong exp 22 → 0.54, masque uniforme (alpha de la normal map)) ; métal 0.85 (type « métal des portes et de l'iris ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `madman07/stargate/light_off_infinity` | chevron | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité 0.84 (phong exp 33 → 0.49, masque uniforme (alpha de la normal map)) ; métal 0.85 (type « métal des portes et de l'iris ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `madman07/stargate/light_off_sg1` | chevron | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité 0.85 (phong exp 22 → 0.54, masque uniforme (alpha de la normal map)) ; métal 0.85 (type « métal des portes et de l'iris ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `madman07/stargate/light_off_sga` | chevron | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité 0.85 (phong exp 22 → 0.54, masque uniforme (alpha de la normal map)) ; métal 0.85 (type « métal des portes et de l'iris ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `madman07/stargate/light_on_infinity` | chevron | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité 0.84 (phong exp 33 → 0.49, masque uniforme (alpha de la normal map)) ; métal 0.85 (type « métal des portes et de l'iris ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `madman07/stargate/light_on_sg1` | chevron | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité 0.85 (phong exp 22 → 0.54, masque uniforme (alpha de la normal map)) ; métal 0.85 (type « métal des portes et de l'iris ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `madman07/stargate/light_on_sga` | chevron | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité 0.85 (phong exp 22 → 0.54, masque uniforme (alpha de la normal map)) ; métal 0.85 (type « métal des portes et de l'iris ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `zup/stargate/iris_material` | iris | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité carte : phong exp 33 → 0.49, masque = alpha de la normal map ; métal 0.85 (type « métal des portes et de l'iris ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `markjaw/dhd_new/bottom_sg1` | dhd_base | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité 1.00 (phong exp 30 → 0.50, masque uniforme (alpha de la normal map)) ; métal 0.00 (type « pierre du DHD ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `markjaw/dhd_new/bottom_sga` | dhd_base | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité 1.00 (phong exp 30 → 0.50, masque uniforme (alpha de la normal map)) ; métal 0.00 (type « pierre du DHD ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `markjaw/dhd_new/bottom_sgi` | dhd_base | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité carte : phong exp 30 → 0.50, masque = alpha de la normal map ; métal 0.00 (type « pierre du DHD ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `markjaw/dhd_new/bottom_sgu` | dhd_base | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité 1.00 (phong exp 30 → 0.50, masque uniforme (alpha de la normal map)) ; métal 0.00 (type « pierre du DHD ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `markjaw/dhd_new/mid_sg1` | dhd_base | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité 1.00 (phong exp 30 → 0.50, masque uniforme (alpha de la normal map)) ; métal 0.00 (type « pierre du DHD ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `markjaw/dhd_new/mid_sga` | dhd_base | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité 1.00 (phong exp 30 → 0.50, masque uniforme (alpha de la normal map)) ; métal 0.00 (type « pierre du DHD ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `markjaw/dhd_new/mid_sgi` | dhd_base | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité carte : phong exp 30 → 0.50, masque = alpha de la normal map ; métal 0.00 (type « pierre du DHD ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `markjaw/dhd_new/mid_sgu` | dhd_base | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité 1.00 (phong exp 30 → 0.50, masque uniforme (alpha de la normal map)) ; métal 0.00 (type « pierre du DHD ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `markjaw/dhd_new/top_sg1` | dhd_base | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité 1.00 (phong exp 30 → 0.50, masque uniforme (alpha de la normal map)) ; métal 0.00 (type « pierre du DHD ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `markjaw/dhd_new/top_sga` | dhd_base | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité 1.00 (phong exp 30 → 0.50, masque uniforme (alpha de la normal map)) ; métal 0.00 (type « pierre du DHD ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `markjaw/dhd_new/top_sgi` | dhd_base | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité carte : phong exp 30 → 0.50, masque = alpha de la normal map ; métal 0.00 (type « pierre du DHD ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `markjaw/dhd_new/top_sgu` | dhd_base | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité 1.00 (phong exp 30 → 0.50, masque uniforme (alpha de la normal map)) ; métal 0.00 (type « pierre du DHD ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `markjaw/dhd_new/buttons_sg1_off` | b1 | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité 1.00 (phong exp 30 → 0.50, masque uniforme (alpha de la normal map)) ; métal 0.00 (type « pierre du DHD ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `markjaw/dhd_new/buttons_sg1_on` | b1 | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité 1.00 (phong exp 30 → 0.50, masque uniforme (alpha de la normal map)) ; métal 0.00 (type « pierre du DHD ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `markjaw/dhd_new/buttons_sga_off` | b1 | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité carte : phong exp 30 → 0.50, masque = alpha de la normal map ; métal 0.00 (type « pierre du DHD ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `markjaw/dhd_new/buttons_sga_on` | b1 | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité carte : phong exp 30 → 0.50, masque = alpha de la normal map ; métal 0.00 (type « pierre du DHD ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `markjaw/dhd_new/buttons_sgi_off` | b1 | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité carte : phong exp 30 → 0.50, masque = alpha de la normal map ; métal 0.00 (type « pierre du DHD ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `markjaw/dhd_new/buttons_sgi_on` | b1 | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité carte : phong exp 30 → 0.50, masque = alpha de la normal map ; métal 0.00 (type « pierre du DHD ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `markjaw/dhd_new/buttons_sgu_off` | b1 | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité carte : phong exp 30 → 0.50, masque = alpha de la normal map ; métal 0.00 (type « pierre du DHD ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `markjaw/dhd_new/buttons_sgu_on` | b1 | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité carte : phong exp 30 → 0.50, masque = alpha de la normal map ; métal 0.00 (type « pierre du DHD ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `markjaw/dhd_new/dialorb_sg1_off` | dialorb | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité 0.15 (type « cristaux du DHD ») ; métal 0.00 (type « cristaux du DHD ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `markjaw/dhd_new/dialorb_sg1_on` | dialorb | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité 0.15 (type « cristaux du DHD ») ; métal 0.00 (type « cristaux du DHD ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `markjaw/dhd_new/dialorb_sga_off` | dialorb | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité 0.15 (type « cristaux du DHD ») ; métal 0.00 (type « cristaux du DHD ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `markjaw/dhd_new/dialorb_sga_on` | dialorb | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité 0.15 (type « cristaux du DHD ») ; métal 0.00 (type « cristaux du DHD ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `markjaw/dhd_new/dialorb_sgi_off` | dialorb | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité 0.15 (type « cristaux du DHD ») ; métal 0.00 (type « cristaux du DHD ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `markjaw/dhd_new/dialorb_sgi_on` | dialorb | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité 0.15 (type « cristaux du DHD ») ; métal 0.00 (type « cristaux du DHD ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `markjaw/dhd_new/dialorb_sgu_off` | dialorb | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité 0.15 (type « cristaux du DHD ») ; métal 0.00 (type « cristaux du DHD ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |
| `markjaw/dhd_new/dialorb_sgu_on` | dialorb | rugosité défaut ; métal 0 ; normale normal map CAP | rugosité 0.15 (type « cristaux du DHD ») ; métal 0.00 (type « cristaux du DHD ») ; normale normal map CAP ; AO aucune (pas de masque AO dans CAP) |

## Matériaux à reprendre à la main (26 sur 714 convertis)

| CAP | s&box | Pourquoi |
|---|---|---|
| `materials/boba_fett/props/lucian_bomb/core.vmt` | `materials/boba_fett/props/lucian_bomb/core.vmat` | proxies texturescroll,texturescroll: not converted |
| `materials/iziraider/artifacts/rt_camera.vmt` | `materials/iziraider/artifacts/rt_camera.vmat` | missing texture _rt_Camera |
| `materials/iziraider/destiny_dhd/rt_camera.vmt` | `materials/iziraider/destiny_dhd/rt_camera.vmat` | missing texture _rt_Camera |
| `materials/iziraider/ramp2/ramp2_in.vmt` | `materials/iziraider/ramp2/ramp2_in.vmat` | proxies animatedtexture: not converted |
| `materials/iziraider/ramp2/ramp2_out.vmt` | `materials/iziraider/ramp2/ramp2_out.vmat` | proxies animatedtexture: not converted |
| `materials/iziraider/supergate/electric.vmt` | `materials/iziraider/supergate/electric.vmat` | proxies texturescroll: not converted |
| `materials/madman07/anti_priest/light_on.vmt` | `materials/madman07/anti_priest/light_on.vmat` | proxies animatedtexture: not converted; animated VTF: frame 0 only; animated VTF: frame 0 only |
| `materials/madman07/wall_decoration/atlantis.vmt` | `materials/madman07/wall_decoration/atlantis.vmat` | missing texture Boba_Fett/textures/atlantis_floor |
| `materials/markjaw/2010/stairs_in.vmt` | `materials/markjaw/2010/stairs_in.vmat` | proxies animatedtexture: not converted; animated VTF (11 frames): frame 0 only; animated VTF (11 frames): frame 0 only |
| `materials/markjaw/2010/stairs_out.vmt` | `materials/markjaw/2010/stairs_out.vmat` | proxies animatedtexture: not converted; animated VTF (11 frames): frame 0 only; animated VTF (11 frames): frame 0 only |
| `materials/markjaw/lsd/screen.vmt` | `materials/markjaw/lsd/screen.vmat` | missing texture Markjaw/LSD/screen |
| `materials/micropro/zpmslot/zpm_slot_buttons.vmt` | `materials/micropro/zpmslot/zpm_slot_buttons.vmat` | proxies animatedtexture: not converted; animated VTF (10 frames): frame 0 only; animated VTF (10 frames): frame 0 only |
| `materials/models/pg_props/pg_stargate/pg_zpm_skin02.vmt` | `materials/models/pg_props/pg_stargate/pg_zpm_skin02.vmat` | shader Refract: approximated |
| `materials/sgorlin/effect_02.vmt` | `materials/sgorlin/effect_02.vmat` | proxies animatedtexture: not converted; animated VTF: frame 0 only |
| `materials/sgs/effect_02.vmt` | `materials/sgs/effect_02.vmat` | proxies animatedtexture: not converted; animated VTF (26 frames): frame 0 only |
| `materials/zsdaniel/ori-ringpanel/buttons.vmt` | `materials/zsdaniel/ori-ringpanel/buttons.vmat` | missing texture ZsDaniel/ori-ringpanel/buttons.vtf |
| `materials/zsdaniel/ori-ringpanel/buttons_1.vmt` | `materials/zsdaniel/ori-ringpanel/buttons_1.vmat` | missing texture ZsDaniel/ori-ringpanel/buttons_1.vtf |
| `materials/zsdaniel/ori-ringpanel/buttons_2.vmt` | `materials/zsdaniel/ori-ringpanel/buttons_2.vmat` | missing texture ZsDaniel/ori-ringpanel/buttons_2.vtf |
| `materials/zsdaniel/ori-ringpanel/buttons_3.vmt` | `materials/zsdaniel/ori-ringpanel/buttons_3.vmat` | missing texture ZsDaniel/ori-ringpanel/buttons_3.vtf |
| `materials/zsdaniel/ori-ringpanel/buttons_4.vmt` | `materials/zsdaniel/ori-ringpanel/buttons_4.vmat` | missing texture ZsDaniel/ori-ringpanel/buttons_4.vtf |
| `materials/zsdaniel/ori-ringpanel/buttons_5.vmt` | `materials/zsdaniel/ori-ringpanel/buttons_5.vmat` | missing texture ZsDaniel/ori-ringpanel/buttons_5.vtf |
| `materials/zsdaniel/ori-ringpanel/buttons_crystal.vmt` | `materials/zsdaniel/ori-ringpanel/buttons_crystal.vmat` | missing texture ZsDaniel/ori-ringpanel/buttons_crystal.vtf |
| `materials/zsdaniel/ori-ringpanel/buttons_on.vmt` | `materials/zsdaniel/ori-ringpanel/buttons_on.vmat` | missing texture ZsDaniel/ori-ringpanel/buttons_on.vtf |
| `materials/zsdaniel/ori-ringpanel/panel.vmt` | `materials/zsdaniel/ori-ringpanel/panel.vmat` | missing texture ZsDaniel/ori-ringpanel/panel.vtf; missing texture ZsDaniel/ori-ringpanel/panel_normal.vtf |
| `materials/zup/shields/teal_shield.vmt` | `materials/zup/shields/teal_shield.vmat` | shader Refract: approximated |
| `materials/zup/stargate/effect_02.vmt` | `materials/zup/stargate/effect_02.vmat` | proxies animatedtexture: not converted; animated VTF: frame 0 only |
