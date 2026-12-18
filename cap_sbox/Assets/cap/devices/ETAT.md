# cap/devices : état du portage

Les `.prefab` et `.sent` sont générés par `tools/gen_devices.py`. Ce script contient le tableau des entités : on ajoute une ligne, puis on le relance. Toutes les entités sont dans la catégorie « Stargate » du menu de spawn. Elles utilisent des formes provisoires : un appareil ne crée pas sa forme provisoire si son prefab porte un `ModelRenderer`.

## Code commun

- `DeviceParts.csx` : pièces provisoires, explosions (`Explosion.Spawn` de Sandbox), `Obliterate` (tue tout dans une sphère sauf ce qu'un bouclier protège), visée depuis un siège voisin, `BeamVisual`.
- API utilisable par les autres dossiers :
  - `CapShield.IsProtected(scene, point, from)` et `CapShield.Blocking(...)` : le bouclier qui arrête un tir ou une explosion ;
  - `CapShield.IsInShield(scene, point)` ;
  - `JammingDevice.IsJammed(scene, point)` : les anneaux, les transporteurs et le téléporteur asgard doivent refuser de fonctionner dans une zone brouillée.

## Porté (avec un `.sent`)

| Groupe | Lua CAP | Composant | Prefab |
|---|---|---|---|
| 1 | shield_generator (+ shield) | `CapShield` | shields/shield_generator |
| 1 | shield_core (+ shield_core_buble) | `CapShield` (ellipsoïde) | shields/shield_core |
| 1 | shield_core_button | `ShieldButton` | shields/shield_core_button |
| 1 | ship_shield_generator (+ ship_shield) | `CapShield` | shields/ship_shield_generator |
| 1 | shield_identifier | `ShieldIdentifier` | shields/shield_identifier |
| 1 | tokra_emmiter (+ tokra_shield) | `TokraEmitter` | shields/tokra_emmiter |
| 1 | tokra_key | `TokraKey` | shields/tokra_key |
| 2 | cloaking_generator (+ cloaking) | `CapCloak` | cloaking/cloaking_generator |
| 2 | jamming_device | `JammingDevice` | cloaking/jamming_device |
| 3 | launcher_drones, drone_launcher (+ drone) | `DroneLauncher` | drones/launcher_drones |
| 3 | minidrone_platform (+ mini_drone, minidrone_key_ent) | `DroneLauncher` | drones/minidrone_platform |
| 3 | control_chair (+ chair_drone) | `ControlChair` + `BaseChair` | drones/control_chair |
| 4 | naquadah_bomb, gate_nuke (+ gate_nuke_rings) | `CapBomb` (Nuke) | bombs/naquadah_bomb, bombs/gate_nuke |
| 4 | directional_nuke | `CapBomb` (Explosive) | bombs/directional_nuke |
| 4 | wraith_bomb | `CapBomb` (Stun) | bombs/wraith_bomb |
| 4 | tac_bomb | `CapBomb` (Tac) | bombs/tac_bomb |
| 4 | ori_beam_cannon, ori_satellite (+ energy_beam2) | `CapBeamWeapon` (+ `CapShield`) | weapons/… |
| 4 | asuran_gate_weapon, gate_overloader | `GateBeamWeapon` | weapons/… |
| 4 | dakara_building (+ dakara_wave, dakara_button, dakara_door) | `DakaraWeapon` | weapons/dakara_building |
| 4 | staff_stationary (+ _part), stationary_railgun, 302turret, 302missile, sg_turret_destmain/destmed/destsmall/shiprail/tollan/daedalus (+ sg_turret_base, sg_turret_part) | `CapTurret` (+ `CapBolt`) | weapons/… |
| 5 | asgard_beam, ag_3, ashen_defence | `CapBeamWeapon` | weapons/… |
| 5 | ramp, ramp_2, future_ramp, goauld_ramp, icarus_ramp, sgc_ramp, sgu_ramp | `CapRamp` | misc/… |
| 5 | atlantis_light, brazier | `CapLight` | misc/… |
| 5 | cap_doors_frame (+ cap_doors), dakara_door, cap_doors_contr | `CapDoor`, `CapConsole` | misc/… |
| 5 | cap_console, control_panel, ancient_control_panel | `CapConsole` | misc/… |
| 5 | ancient_obelisk, sodan_obelisk | `CapObelisk` | misc/… |
| 5 | telchak | `Telchak` | misc/telchak |

Entre parenthèses : les entités internes de CAP (bulle, projectile, pièce d'un ensemble). Elles sont intégrées au composant et n'ont pas de `.sent`. En tête de chaque `.csx`, une liste indique ce qui est porté et ce qui ne l'est pas.

## Reste à faire (groupe 5)

apple_core, arthur_mantle, anti_prior, bearing, floorchevron, call_forwarding_device, comstones_stone, comstones_tablet, destiny_console, destiny_timer, gravitycontroller, iris_computer, kino_ball, kino_dispenser, kull_disruptor, lantean_holo, lucian_door_opener, malp, molecular_construction_device, sgc_monitor, sgc_server, tollan_disabler, virus, ship_hangar (+ ship_hangar_button, ship_hangar_door).

Hors de mon périmètre, à confirmer par la session principale :
- atlantis_transporter (+ doors) et transporter (Asgard) : session des anneaux et des transporteurs ;
- goauld_dhd_prop, mobile_dhd : session des portes et des DHD ;
- jumper_button, teltak_button, dart_harvester, wraith_harvester, staff_weapon_glider, shuttle_turret : session des véhicules ;
- energy_pulse*, energy_laser, energy_beam, horizon_missile, wraiths_grenade, sg_adrenaline_thrown : projectiles des armes, session des armes ;
- horizon, kawoosh_hurt, event_horizon : session des portes.

## À tester dans l'éditeur (rien n'a encore été lancé)

1. **Boucliers.** Vérifier que :
   - un joueur, un prop ou une roquette RPG ne peut pas entrer ;
   - ce qui était à l'intérieur au moment de l'activation peut sortir ;
   - le propriétaire passe ;
   - l'identifiant fonctionne sur la même fréquence ;
   - le mode confinement fonctionne ;
   - les balles et les explosions venant de l'extérieur sont annulées. Il faut vérifier que `IDamageable.IEvents.OnDamaging` est bien appelé pour les props, pas seulement pour les joueurs et les PNJ ;
   - la bulle est translucide. Il est possible que la teinte alpha sur `models/dev/sphere` ne rende pas transparent.
2. **Mur tok'ra.** Les deux émetteurs se lient et le mur bloque.
3. **Occultation.** `SceneObject.RenderingEnabled` cache bien les objets pour les observateurs extérieurs et les réaffiche quand l'occultation s'arrête.
4. **Drones.** Ils apparaissent pour tous les clients (`NetworkSpawn`), suivent la cible, explosent et s'arrêtent sur un bouclier. Le fauteuil de contrôle doit être utilisable : le `BaseChair` du prefab a des enfants sit, eye et exit.
5. **Tourelles et armes à rayon.** Visée par le siège le plus proche (le tir via `FireInput` ne marche que si le siège est relié à l'arme par contrainte, comme dans le ControlSystem de Sandbox). « Utiliser » tire là où on regarde.
6. **Arme asurane et surchargeur.** Il faut les tester avec la porte SG-1 et le DHD : arme tournée vers la porte, porte ouverte en sortie.
7. **Dakara.** Performances : `FindInPhysics` sur un rayon de 15 000 unités à chaque tick, pour chaque porte.
8. **Prefabs.** Vérifier que les énumérations (`Kind`, `Mode`) et les couleurs écrites en texte se chargent, ainsi que le `CapShield` ajouté au prefab de l'Ori satellite.
9. **Signaux.** Vérifier les entrées typées `bool` et `float` sur les méthodes `[SignalInput]`.
