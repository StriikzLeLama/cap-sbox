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
| 3 | minidrone_platform (+ mini_drone) | `DroneLauncher` | drones/minidrone_platform |
| 3 | control_chair | `ControlChair` + `BaseChair` | drones/control_chair |
| 4 | naquadah_bomb, gate_nuke | `DeviceBomb` (Nuke) | bombs/naquadah_bomb, bombs/gate_nuke |
| 4 | directional_nuke | `DeviceBomb` (Explosive) | bombs/directional_nuke |
| 4 | wraith_bomb | `DeviceBomb` (Stun) | bombs/wraith_bomb |
| 4 | tac_bomb | `DeviceBomb` (Tac) | bombs/tac_bomb |
| 4 | ori_beam_cannon, ori_satellite (+ energy_beam2) | `CapBeamWeapon` (+ `CapShield`) | weapons/… |
| 4 | asuran_gate_weapon, gate_overloader | `GateBeamWeapon` | weapons/… |
| 4 | dakara_building (+ dakara_wave) | `DakaraWeapon` | weapons/dakara_building |
| 4 | staff_stationary (+ _part), stationary_railgun, 302turret, 302missile, sg_turret_destmain/destmed/destsmall/shiprail/tollan/daedalus (+ sg_turret_base, sg_turret_part) | `CapTurret` (+ `CapBolt`) | weapons/… |
| 5 | asgard_beam, ag_3, ashen_defence | `CapBeamWeapon` | weapons/… |
| 5 | ramp, ramp_2, future_ramp, goauld_ramp, icarus_ramp, sgc_ramp, sgu_ramp | `CapRamp` | misc/… |
| 5 | atlantis_light, brazier | `CapLight` | misc/… |
| 5 | cap_doors_frame (+ cap_doors), dakara_door, cap_doors_contr | `CapDoor`, `CapConsole` | misc/… |
| 5 | cap_console, control_panel, ancient_control_panel | `CapConsole` | misc/… |
| 5 | ancient_obelisk, sodan_obelisk | `CapObelisk` | misc/… |
| 5 | telchak | `Telchak` | misc/telchak |

Entre parenthèses : les entités internes de CAP (bulle, projectile, pièce d'un ensemble). Leur comportement est intégré au composant et elles n'ont pas de `.sent`. En tête de chaque `.csx`, une liste indique ce qui est porté et ce qui ne l'est pas.

Précisions :
- `drone_launcher` (l'ancien lanceur) n'a pas de `.sent` à lui : il est fusionné avec `launcher_drones`.
- Dans CAP, `gate_nuke` et `302missile` sont des entités internes (l'explosion de la bombe au naquadah, le missile du F-302). Ici, ce sont des entrées de spawn ajoutées : une grosse bombe et un lance-missiles.
- Les objets portables ont un `Rigidbody` sur leur prefab : générateurs de bouclier, identifiant, clé tok'ra, occultation, brouilleur, bombes, Tel'chak. Les autres appareils sont fixes, comme le DHD.
- Valeurs reprises du Lua : bouclier, drones, bombes au naquadah et wraith, tac (200 de dégâts), canon Ori et satellite (recharge de 60 s), AG-3 (60 s), Dakara (8 s de charge, 1000 u/s, rayon de 15 000 + 1000 par niveau, zone sûre de 2000 unités), canon de bâton (0,4 s), railguns (10 de dégâts), tourelle du 302 (60), missile du 302 (150/200).
- **Valeurs estimées**, à régler en jeu : les autres cadences, dégâts, rayons et vitesses des tourelles (CAP tire des entités `energy_pulse` dont les chiffres dépendent de la taille du tir), la charge de l'arme asgarde et du système aschen, la durée de surcharge (45 s). La bombe directionnelle (250/250) reprend bien les valeurs du Lua.

## Non porté

Pièces internes non portées : `chair_drone` (le drone pilotable du fauteuil ; le tir secondaire fait exploser les drones à la place), `minidrone_key_ent` (la clé de la plateforme ; « Utiliser » sur la plateforme la remplace), `dakara_button` (les boutons du bâtiment ; « Utiliser » sur le bâtiment les remplace), `gate_nuke_rings` (l'effet visuel de l'explosion), `sat_blast_wave` (l'onde de choc du satellite, utilisée par les armes des vaisseaux).

## Reste à faire (groupe 5)

apple_core, arthur_mantle, anti_prior, bearing, floorchevron, call_forwarding_device, comstones_stone, comstones_tablet, destiny_console, destiny_timer, gravitycontroller, kino_ball, kino_dispenser, kull_disruptor, lantean_holo, lucian_door_opener, malp, molecular_construction_device, sgc_monitor, sgc_server, tollan_disabler, virus, ship_hangar (+ ship_hangar_button, ship_hangar_door).

Hors de mon périmètre, à confirmer par la session principale :
- atlantis_transporter (+ doors) et transporter (Asgard) : session des anneaux et des transporteurs ;
- goauld_dhd_prop, mobile_dhd : session des portes et des DHD ;
- jumper_button, teltak_button, dart_harvester, wraith_harvester, staff_weapon_glider, shuttle_turret : session des véhicules ;
- energy_pulse*, energy_laser, energy_beam, horizon_missile, wraiths_grenade, sg_adrenaline_thrown : projectiles des armes, session des armes ;
- horizon, kawoosh_hurt, event_horizon : session des portes.
- iris_computer : déjà porté par la session des portes (`IrisComputer`). virus : la session des armes a `CapGateVirus`, à vérifier.

Interfaces de la branche des armes (`CapWeaponHooks.csx`), à brancher après la fusion. Elles n'existent pas encore dans cette branche :
- `ICapDoor.Toggle()` sur `CapDoor`, qui appelle `RequestToggle()` ;
- `ICapMinidronePlatform.FireDrones(Player, Vector3)` sur `DroneLauncher`, qui appelle `FireSalvoAt(target)` ;
- `ICapKino` : le Kino n'est pas porté.

Dans la session des véhicules, `PuddleJumper.FireDrone()` peut appeler `DroneProjectile.Launch(source, pos, dir, 1f)` avec une `IDroneSource`.

## À tester dans l'éditeur (rien n'a encore été lancé)

0. **En premier :** « Utiliser » doit atteindre le composant racine (`IPressable`) à travers les colliders des enfants créés à l'exécution. Tous les appareils en dépendent. Vérifier aussi qu'un `Rigidbody` posé sur le prefab prend bien les colliders ajoutés dans `OnStart`, et qu'on peut saisir l'objet au physgun.
1. **Boucliers.** Vérifier que :
   - un joueur, un prop ou une roquette RPG ne peut pas entrer ;
   - ce qui était à l'intérieur au moment de l'activation peut sortir ;
   - le propriétaire passe ;
   - l'identifiant fonctionne sur la même fréquence ;
   - un objet qui apparaît bien à l'intérieur après l'activation (spawn, réapparition, arrivée par la porte, roquette tirée de l'intérieur) y reste sans être expulsé ;
   - le mode confinement fonctionne ;
   - les balles et les explosions venant de l'extérieur sont annulées (vérifié en jeu pour les machines CAP, les vaisseaux et les props : Sandbox n'appelle `OnDamaging` que pour les joueurs et les PNJ, le bouclier rend donc la vie aux props) ;
   - la bulle est translucide. Il est possible que la teinte alpha sur `models/dev/sphere` ne rende pas transparent.
2. **Mur tok'ra.** Les deux émetteurs se lient et le mur bloque.
3. **Occultation.** `SceneObject.RenderingEnabled` cache bien les objets pour les observateurs extérieurs et les réaffiche quand l'occultation s'arrête.
4. **Drones.** Ils apparaissent pour tous les clients (`NetworkSpawn`), suivent la cible, explosent et s'arrêtent sur un bouclier. Le fauteuil de contrôle doit être utilisable : le `BaseChair` du prefab a des enfants sit, eye et exit.
5. **Tourelles et armes à rayon.** Visée par le siège le plus proche (le tir via `FireInput` ne marche que si le siège est relié à l'arme par contrainte, comme dans le ControlSystem de Sandbox). « Utiliser » tire là où on regarde.
6. **Arme asurane et surchargeur.** Il faut les tester avec la porte SG-1 et le DHD : arme tournée vers la porte, porte ouverte en sortie.
7. **Dakara.** Performances : `FindInPhysics` sur un rayon de 15 000 unités à chaque tick, pour chaque porte.
8. **Prefabs.** Vérifier que les énumérations (`Kind`, `Mode`) et les couleurs écrites en texte se chargent, ainsi que le `CapShield` ajouté au prefab de l'Ori satellite.
9. **Limite connue :** `CapShield.Blocking` ne compare que les deux extrémités d'un tir. Un tir instantané ou un rayon qui traverse la bulle pour toucher une cible au-delà n'est pas arrêté.
10. **Signaux.** Vérifier les entrées typées `bool` et `float` sur les méthodes `[SignalInput]`.
