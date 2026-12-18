# Plan de portage — CAP (Carter Addon Pack) → s&box

Source : `cap-master.zip` (dépôt RafaelDeJongh/cap). Code uniquement : les modèles, matériaux et sons sont dans le dépôt de ressources séparé, à récupérer.

## 0. Ce qu'on porte (inventaire)

| Dossier Lua | Fichiers | Lignes | Sort dans s&box |
|---|---|---|---|
| `entities/` | 268 | 78 400 | Réécrits en Components + Prefabs C# |
| `data/` (config, langues, spawners) | 163 | 26 600 | Configs → JSON / GameResource ; langues → fichiers de traduction |
| `stargate/` (lib cœur, menus, réglages) | 27 | 15 100 | Réécrit : services C# + UI Razor |
| `weapons/` (armes + 40 outils) | 69 | 14 500 | Armes → Components ; outils → système d'outils s&box |
| `effects/` | 69 | 6 500 | Systèmes de particules / shaders |
| `wire/`, `expadv/`, `starfall/` | 4 | 3 600 | **Abandonnés** (dépendances GMod sans équivalent) |
| `vgui/`, `autorun/` | 7 | 1 200 | Absorbés par l'UI et l'initialisation |

Soit environ 145 000 lignes de Lua. Rien ne se convertit automatiquement : le Lua sert de **spécification** et le code C# s'écrit à partir de lui.

### Cœur Stargate (environ 11 000 lignes, la priorité)
- `stargate_base/` : init, shared, cl_init, ainsi que `modules/lib.lua` (1 588 lignes), `events.lua` et `wire_lib.lua`. Contient la numérotation, les chevrons, la machine à états et la gestion des adresses.
- `event_horizon/` : init (1 697 lignes) et `modules/teleport.lua`, `collision.lua`, `bullets.lua`. Contient le vortex, la téléportation, le kawoosh et le passage des balles.
- `dhd_base/` : la logique du DHD et l'interface de numérotation.
- `stargate_sg1/` et `stargate_iris/` : la première variante concrète de porte et l'iris.
- `stargate/server/teleport.lua`, `stargate/shared/*` : les fonctions utilitaires partagées.

## 1. Correspondance GMod → s&box

| GMod (Lua) | s&box (C#) |
|---|---|
| `ENT` / `scripted_ents` | `Component` sur un `GameObject`, enregistré comme Prefab |
| `ENT:Initialize/Think/OnRemove` | `OnStart` / `OnUpdate`/`OnFixedUpdate` / `OnDestroy` |
| `SetNWVar`, `NetworkVar` | propriétés `[Sync]` |
| `net.Start/Receive`, `umsg` | méthodes `[Rpc.Broadcast]` / `[Rpc.Owner]` / `[Rpc.Host]` |
| `hook.Add` | événements C#, ou `GameObjectSystem` pour la logique globale |
| `timer.Simple/Create` | `async Task` + `await Task.DelaySeconds`, ou `TimeSince` |
| `SWEP` | Component d'arme équipable (pas de base SWEP imposée) |
| `TOOL` (stools) | outil du mode Sandbox de s&box |
| `vgui` / `Derma` | panneaux Razor (`.razor` + `.scss`) |
| `CreateConVar` | `[ConVar]` |
| `util.TraceLine` | `Scene.Trace.Ray(...).Run()` |
| `ent:SetPos` sur un joueur | `WorldPosition` du GameObject joueur (attention au contrôleur) |
| fichiers de langue `.lua` | localisation s&box (fichiers JSON) |
| `.mdl` / `.vtf` / `.vmt` | FBX/OBJ importés via ModelDoc / `.vmat` |

## 2. Phases

### Phase 1 : prototype jouable (la priorité absolue)
**Objectif :** deux portes SG-1 et un DHD. Composer une adresse ouvre le vortex, et un joueur ou un objet traverse la porte.

1. Assets minimaux : Stargate SG-1, anneau, chevrons, DHD et vortex, convertis avec Crowbar, Blender puis l'import FBX de s&box. Récupérer aussi les sons de numérotation et de kawoosh.
2. `StargateComponent` : adresse, état (repos / numérotation / ouvert / fermeture), séquence des chevrons, porte cible. Logique traduite de `stargate_base/` et `stargate_sg1/`.
3. `StargateRegistry` (un `GameObjectSystem`) : recherche d'une porte par son adresse. C'est l'équivalent de la table globale des portes dans `lib.lua`.
4. `DhdComponent` : touches du DHD, puis appel du dial. Interface Razor simple (taper une adresse).
5. `EventHorizonComponent` : un trigger qui téléporte en conservant la vitesse et l'orientation relatives (formule tirée de `event_horizon/modules/teleport.lua`), plus un kawoosh qui tue ce qui se trouve dans la zone.
6. Réseau : état et chevrons en `[Sync]`, effets en `[Rpc.Broadcast]`. Test à deux joueurs.

**Critère de fin :** deux joueurs en multijoueur, A compose l'adresse et B traverse.

### Phase 2 : système de porte complet
- Iris / bouclier (et GDO plus tard).
- Variantes : Atlantis, Universe, Movie, Infinity, Tollan, Orlin, Supergate, Asuran. Ce sont des sous-classes ou des paramètres du composant de base (animations différentes).
- Les autres DHD : Atlantis, City, Universe, Concept, Infinity, Supergate, mobile.
- Règles de numérotation : 7, 8 et 9 chevrons, groupes et galaxies, blocage, durée max. Tout est décrit dans `lib.lua` et `events.lua`.
- Configuration (`data/stargate/config.lua`) convertie en GameResource JSON.
- Les spawners de portes par map (`data/gatespawner_*`) : à adapter aux maps s&box, ou à abandonner.

### Phase 3 : anneaux et systèmes associés
- Ring transporter (`ring_base`, `ring_ring`, panneaux Goa'uld / Ancien / Ori).
- Transporteurs d'Atlantis et rampes.
- Énergie : ZPM, naquadah et hubs. Le système d'énergie de CAP s'appuie sur Resource Distribution / Life Support : il faut un **système d'énergie maison** et simple.

### Phase 4 : armes
Zat, lance Goa'uld (staff), P90, Wraith stunner, lance Ori, appareil de main, GDO, télécommande MALP, etc. (environ 29 SWEPs). C'est du travail indépendant, à faire arme par arme.

### Phase 5 : défenses et gros dispositifs
Boucliers (`shield_core`, `tokra_shield`), occultation, drones et fauteuil de contrôle, bombes, canons, Dakara, satellites Ori, etc.

### Phase 6 : véhicules
Jumper, F-302, Al'kesh / Tel'tak, glisseurs, dart, Daedalus, etc. C'est le plus coûteux : contrôles de vol, physique, HUD. À faire en dernier.

### Phase 7 : outils, menus, finitions
- Les outils de spawn et de configuration (les 40 stools), dans le mode Sandbox.
- Les menus CAP (`stargatemenus.lua`, `cap_settings.lua`) en Razor.
- Les traductions (12 langues déjà présentes, dont `fr`).

### Hors périmètre
Wiremod, Expression 2, Expression Advanced et Starfall : ils n'existent pas dans s&box. On pourra plus tard exposer une API C# ou des entrées/sorties si s&box propose un système de logique.

## 3. Pipeline d'assets
1. Récupérer le dépôt de ressources CAP (models / materials / sound).
2. `.mdl` → Crowbar (décompilation SMD/QC) → Blender (nettoyage, export FBX) → import ModelDoc dans s&box. Refaire les collisions et les attachments (chevrons, points d'effet).
3. `.vtf` → VTFEdit ou `vtf2png` → PNG/TGA → matériaux `.vmat`.
4. Sons `.wav` / `.mp3` : réutilisables directement.
5. Commencer par les seuls assets de la phase 1. Convertir tout le pack d'emblée serait des heures perdues sur du contenu pas encore utilisé.

## 4. Licence et publication (à régler **avant** de publier)
- CAP est sous licence **CC BY-NC-SA 4.0** : citer les auteurs, aucun usage commercial, et la version dérivée sous la même licence.
- `LICENSE.md` demande en plus de **contacter l'équipe CAP pour obtenir une permission** avant de publier une version modifiée. Contacter les mainteneurs (GitHub, Discord CAP) dès la phase 1.
- Stargate est une propriété intellectuelle MGM / Amazon : vérifier les règles de la plateforme s&box sur les contenus de franchises.
- Développer en local et en privé ne pose aucun problème.

## 5. Structure de projet proposée
```
cap_sbox/
  Code/
    Stargate/      StargateComponent, EventHorizon, Registry, Address
    Dhd/
    Rings/
    Power/
    Weapons/
    UI/            panneaux Razor
  Assets/
    models/ materials/ sounds/ prefabs/
  Localization/
```

## 6. Ordre de grandeur
- Phase 1 : quelques semaines pour une personne qui découvre s&box. La conversion d'assets prend autant de temps que le code.
- Le pack complet représente des mois de travail. Il vaut mieux publier par étapes : Stargates d'abord, puis le reste par paquets.

## Prochaine étape
Phase 1, point 2 : écrire `StargateComponent` en traduisant `stargate_base/` et `stargate_sg1/`, avec des primitives en placeholder en attendant les vrais modèles.
