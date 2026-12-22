# Audit contre CAP (décembre 2026)

Relecture du code porté contre `reference/cap_lua`. Les constats viennent d'une lecture des deux sources : chacun
est vérifié avant d'être corrigé. `[ ]` à faire, `[x]` corrigé, `[-]` laissé tel quel (raison notée).

## Portes et anneaux

Bugs :

- [x] P1 `RingPanel.csx:91` : les touches ne sont pas créées quand le modèle existe, donc clavier mort. Sons 1 et 2
      inversés ; CAP ignore un chiffre répété et efface la saisie après 3 s ; l'adresse auto (100..999) n'est pas
      toujours tapable sur les panneaux à 5 touches.
- [x] P2 `EventHorizon.csx:33` : l'iris fermé de la porte de départ n'arrête pas les voyageurs.
- [x] P3 `DhdLayouts.csx:96,133` : « 0 » et « * » inversés sur le DHD Cité (`tools/gen_dhd_layouts.py:65`).
- [x] P4 `Stargate.csx:281` : une adresse de 6 symboles (ou 7 sans #) ne compose pas ; CAP ajoute « # ».
- [x] P5 `Stargate.csx:356` : `KawooshTime` sert aussi de durée d'ouverture. CAP : OpeningDelay + OpenTime (2,2 ;
      movie 2,5 ; supergate 5,3), mort pendant 1,5 (movie 2,0 ; supergate 4,4).
- [x] P6 `Stargate.csx:493` : un vaisseau piloté qui percute un iris survit, son pilote non.
- [x] P7 `Stargate.csx:286,373` : un appel entrant rapide peut être écrasé ou annulé depuis la porte réceptrice.
- [x] P8 Orlin : tient 60 s sans fermeture possible, compose toujours vite.
- [x] P9 `Dhd.csx:169` : retaper un symbole l'enlève, saisie effacée après 20 s.
- [x] P10 `IrisComputer.csx:72` : « entrant » seulement à l'ouverture ; CAP réagit dès le début d'un appel rapide.
- [x] P11 `StargateSounds.csx:97` : pas de son d'échec quand on annule.
- [x] P12 `Stargate.csx:78` : longueur du groupe selon le type (Universe 3, autres 2).

Manques :

- [x] P13 DIAL sans saisie ouvre le menu de composition.
- [x] P14 Entrer dans un vortex entrant, par l'arrière ou en formation tue.
- [x] P15 Pas de kawoosh visible (attendre OpeningDelay, vortex 500/55, secousse 2, 2.5, 3, 1000).
- [x] P16 Fermeture auto : garder ouvert tant que quelqu'un est devant l'horizon.
- [x] P17 Sons de passage `teleport.mp3`, `teleport_2..8.mp3`, hauteur 90-110, aux deux portes.
- [x] P18 Bruit de rotation de l'anneau (`gate_roll_long.wav`, `atlantis/roll.wav`, `long_gate_roll.wav`,
      `supergate.wav`, `stargate orlin.wav`).
- [x] P19 Rotation : alterner le sens à chaque chevron, s'arrêter sur le symbole.
- [x] P20 Sons du dernier chevron ; porte réceptrice sombre pendant un appel lent.
- [x] P21 Les touches du DHD allument les chevrons ; DIAL ouvre tout de suite.
- [x] P22 Sons des DHD Cité et Universe, touche IRIS de la Cité, console allumée quand un joueur est à moins de 300.
- [x] P23 Menu : nom, adresse, groupe, privé, bloqué ; Échap ferme ; porte brouillée.
- [x] P24 Anneaux : fenêtre d'adresse sur la base.
- [ ] P25 Fenêtres Asgard, cabine Atlantis, ordinateur d'iris.
- [ ] P26 Brouilleur contre la téléportation Asgard.
- [ ] P27 Iris : tue qui se trouve dedans, délai entre deux bascules, bouclier Goa'uld visible.
- [ ] P28 Anneaux et portes de cabine solides ; flash blanc du voyageur.
- [ ] P29 Sorties et entrées câblées manquantes (Active, Chevron Locked, Dial Mode...).
- [ ] P30 Supergate : appel lent en 36 s.

## Armes et énergie

Bugs :

- [ ] W1 `ThrownWeapons.csx` : `_alive` jamais remis à 0 : TAC fumigène qui part dans la main, mine armée tout de suite.
      TacSmoke ne part qu'au second clic ; TAC mortel immédiat.
- [ ] W2 Virus de porte : `CapGateVirus.IsInfected` jamais lu. Une porte infectée ne peut plus composer ; n'importe
      qui peut le reprendre.
- [ ] W3 Télécommande Jumper : ne camoufle jamais (le bouclier passe toujours avant). CAP : camouflage, bouclier avec
      Use ou si déjà levé.
- [x] W4 Tirs CAP sans effet sur les générateurs et bouteilles : `TakeDamage` dans `CapCombat.Hurt` et `HurtShips`.
- [ ] W5 Mines et TAC : le propriétaire est retenu par objet, perdu à sa mort ; ramassage sans l'arme.
- [ ] W6 Zat et étourdissements ignorent le mode dieu et la protection d'apparition.
- [ ] W7 Zat et main Goa'uld : viser au départ du tir, pas au clic (0,4 s pour le tir chargé).
- [ ] W8 Tirs à énergie : tracer de l'œil au canon (tir à travers un mur collé, ou vers l'arrière).
- [ ] W9 Main Goa'uld : la poussée ne déplace pas les autres joueurs.
- [ ] W10 Main Goa'uld : son du rayon 10 fois par seconde, même à vide.
- [ ] W11 Hub ZPM : `_dist/_dir` pas synchronisés ; retirer le hub supprime ses ZPM.
- [ ] W12 Trou noir : collision solide, les joueurs butent dessus.
- [ ] W13 Main Wraith : se nourrit de caisses et de joueurs en mode dieu.
- [ ] W14 Grenades et TAC à 0 charge restent en main et bloquent la reprise.
- [ ] W15 Bâton : `Engaged` pas remis à l'équipement.
- [ ] W16 Vues à la première personne : jouer l'animation au vrai tir, pas au clic ; rechargement du P90.
- [ ] W17 Nox et appel d'anneaux : textes d'état qui restent.
- [ ] W18 Camouflage Sodan (dégâts dès le début, arme visible) ; bouclier personnel (reste après l'avoir lâché, se vide
      sur un coup annulé).

Manques :

- [ ] W19 Skins allumé/éteint des ZPM, hubs et générateurs ; ouverture du Mk1.
- [ ] W20 Zat : pas de marque au-dessus de 150 PV, ralentit au lieu de figer.
- [x] W21 Les tirs à énergie lancent l'explosion de Sandbox, qui projette les joueurs.
- [ ] W22 Joueur étourdi : ne doit ni tirer ni sauter ; PNJ étourdis ; TAC étourdissant attend une victime.
- [ ] W23 GDO : fenêtre de code au clic droit, relire l'iris toutes les 0,5 s.
- [ ] W24 Menus de composition : Kino, appel d'anneaux, main Goa'uld.
- [ ] W25 Sons manquants (bâton, Ronon, zat, dague, Wraith, détecteur, adrénaline, soin).
- [ ] W26 P90 : sons et durée de rechargement.
- [ ] W27 Tirs : marque au mur, sifflement au passage, éclair du canon.
- [ ] W28 Clé des mini-drones : 1 par 0,15 s, 75/50, suivent la visée.
- [ ] W29 Infos à l'écran : bouclier personnel, camouflage, surcharge du Mk2.
- [ ] W30 Dague et Atanik automatiques ; vitesse Atanik et Wraith ; fumée opaque.

## Vaisseaux et armes fixes

Bugs :

- [x] V1 `CapCombat.HurtShips` mesure depuis le centre du vaisseau : une aile touchée ne prend rien.
- [ ] V2 Dart : faisceau inutilisable pour un pilote qui n'est pas l'hôte.
- [ ] V3 Horizon : pas de collision ; les capots détachés restent si on retire la plateforme.
- [ ] V4 Jumper : la porte arrière refuse quand les nacelles sont sorties ; les nacelles restent sorties au départ du
      pilote.
- [ ] V5 `Turrets.csx:176` : clic droit lu sur l'hôte.
- [ ] V6 `SeatAim` : n'importe quel siège occupé à 1500 dirige les tourelles.
- [ ] V7 MALP et Kino : restent « contrôlés » après la mort ou le départ du conducteur.
- [ ] V8 Faisceau du Dart : avale des vaisseaux ; 10 cibles au lieu de 5.
- [ ] V9 F-302 : dégâts à diviser par 5 ; seuils 250 (missiles), 200 (canons), 125 (moteur).
- [ ] V10 Drones du Jumper : suivent la visée du pilote ; positions de tir de CAP.
- [ ] V11 Autodestruction du Jumper sans explosion ni éjection.
- [ ] V12 Surcharge de porte : compteur par porte, moitié si l'iris est fermé, instable 30 s.
- [ ] V13 Rayon asuran à travers les murs ; dégâts sur la racine de la carte.
- [x] V14 Vaisseau garé dans un bouclier : touché par les explosions du dehors.
- [ ] V15 Quitter un vaisseau en vol compte comme un crash.
- [ ] V16 Compte à rebours d'autodestruction jamais affiché.

Manques :

- [ ] V17 Tourelles à éclairs : dégâts et rayons de CAP (30+40·taille, 20+30·taille), quatre canons sur destmain.
- [ ] V18 Défense Ashen : petit canon automatique (10 dégâts, 0,5 s), pas un rayon.
- [ ] V19 Satellites Ori et AG-3 : en l'air, tournés vers la cible ; sons propres à chaque rayon.
- [ ] V20 Explosion : le pilote meurt, le Jumper tue à 500.
- [ ] V21 Pannes selon les dégâts (Jumper, navette, Tel'tak, Dart).
- [ ] V22 F-302 : boost, aérofrein, leurres, sons, balles.
- [ ] V23 Dart et planeur : composer depuis le cockpit.
- [ ] V24 Vue du cockpit, distance de caméra.
- [ ] V25 Sons du Jumper, porte arrière qui se ferme seule.
- [ ] V26 Traînées des moteurs.
- [ ] V27 Daedalus : tourner avec A/D ; rayon Asgard (10000).
- [ ] V28 Dakara : onde visible à chaque porte, pas sur supergate/Orlin/Universe, délai selon la puissance.
- [ ] V29 Kino : vitesse, zoom, vie ; télécommande donnée par le distributeur.
- [ ] V30 Navette : surchauffe ; Tel'tak : porte, mode atterrissage.

## Appareils

Bugs :

- [x] D1 Bouclier en confinement : ramène un prisonnier parti par une porte ; ne bloquer que ce qui sort.
- [ ] D2 Moissonneur : la victime reste figée où le rayon s'est arrêté (`HoldAt` à suivre rayon éteint).
- [ ] D3 Moissonneur : prend le pilote assis d'un vaisseau.
- [ ] D4 Pierres de communication : se relient toutes seules après une mort.
- [ ] D5 Obélisques Sodan : s'apparient avec ceux d'un autre joueur et écrasent leur code.
- [x] D6 Bouclier : la poussée peut mettre un joueur dans le sol ou un mur ; CAP donne une vitesse de 600.
- [x] D7 `DeviceParts.Damage` : générateurs et vaisseaux protégés par un bouclier touchés quand même.
- [ ] D8 Anti-Prior et neutraliseur Tollan : l'immunité va au premier qui appuie.
- [ ] D9 MCD : pas de nettoyage quand on l'enlève en pleine construction.
- [ ] D10 Tel'chak : soigne 5 fois trop vite.
- [ ] D11 Obélisque ancien : ne referme pas les portes.
- [ ] D12 Porte : « Lockdown » dans le menu ne ferme pas une porte ouverte.
- [ ] D13 Bouclier Tok'ra : relie les émetteurs des autres ; toutes les paires d'un coup ; mur faux en pente.
- [ ] D14 TAC : tue à travers les murs, muet, n'explose pas à la fin.
- [ ] D15 Moissonneur : reprend ce qu'il lâche, un objet par appui, exclure DHD et anneaux.
- [ ] D16 Console Destiny : A et B n'envoient rien ; sorties 1 à 8 séparées.
- [x] D17 Bouclier : un joueur qui le touche ne doit pas le vider, mais doit voir l'effet.
- [ ] D18 Hangar : vaisseau sans propriétaire ni annulation ; portes réversibles en route.
- [ ] D19 Bombe naquadah : le son de charge continue après l'annulation.
- [ ] D20 Camouflage : deux champs se battent ; lumières et textes restent visibles.
- [ ] D21 Minuteur Destiny : retarde ; « End » ne repasse jamais à faux ; valeurs par défaut (0:00, tout éteint).
- [ ] D22 Contrôleur de gravité : deux sur un vaisseau, en éteindre un rend la gravité.

Manques :

- [x] D23 Cœur de bouclier : panneau d'options, émetteur animé, bulle, type Atlantis.
- [ ] D24 Bombe naquadah : puissance 10-100, codes de détonation et d'annulation, durée, chariot, onde de choc.
- [ ] D25 Charge directionnelle : fenêtre de minuterie, tic, son et secousse.
- [ ] D26 Bombe Wraith : sphère qui grandit et étourdit, sans dégâts, réutilisable.
- [ ] D27 Minuteur Destiny : fenêtre.
- [ ] D28 Drones : sons, traînée, lueur, lien avec la chaise ; mini-drones (75/50, 1000 u/s).
- [ ] D29 MCD : fenêtre de création.
- [ ] D30 Tablette de communication : fenêtre de canal.
- [ ] D31 Générateur de bouclier : préréglages de couleur, effet au passage, anti-noclip.
- [ ] D32 Console Destiny : menu de composition, réglage des libellés.
- [ ] D33 Identifiant de bouclier : fenêtre de fréquence.
- [ ] D34 Boutons de porte, portes, consoles et rampes : sons et skins.
- [ ] D35 Tel'chak (son, lumière), Anti-Prior (mode d'immunité), contrôleur de gravité (touches, poids, hauteur),
      moniteur SGC (programmes, codes).

## Outils de CAP

Aucun outil dans le port. À faire en premier : bombe naquadah (puissance, délai, codes), iris sur la porte visée, ZPM
(capacité), porte-bouclier et porte de Janus, rampes. Ensuite : jalon d'Universe (`floorchevron`), roulement (`bearing`),
plateformes d'anneaux, canon de planeur (`staff_weapon`).
