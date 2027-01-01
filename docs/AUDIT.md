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
- [x] P25 Fenêtres Asgard, cabine Atlantis, ordinateur d'iris.
- [x] P26 Brouilleur contre la téléportation Asgard.
- [x] P27 Iris : tue qui se trouve dedans, délai entre deux bascules, bouclier Goa'uld visible.
- [x] P28 Anneaux et portes de cabine solides ; flash blanc du voyageur.
- [x] P29 Sorties et entrées câblées manquantes (Active, Chevron Locked, Dial Mode...).
- [x] P30 Supergate : appel lent en 36 s.

## Armes et énergie

Bugs :

- [x] W1 `ThrownWeapons.csx` : `_alive` jamais remis à 0 : TAC fumigène qui part dans la main, mine armée tout de suite.
      TacSmoke ne part qu'au second clic ; TAC mortel immédiat.
- [x] W2 Virus de porte : `CapGateVirus.IsInfected` jamais lu. Une porte infectée ne peut plus composer ; n'importe
      qui peut le reprendre.
- [x] W3 Télécommande Jumper : ne camoufle jamais (le bouclier passe toujours avant). CAP : camouflage, bouclier avec
      Use ou si déjà levé.
- [x] W4 Tirs CAP sans effet sur les générateurs et bouteilles : `TakeDamage` dans `CapCombat.Hurt` et `HurtShips`.
- [x] W5 Mines et TAC : le propriétaire est retenu par objet, perdu à sa mort ; ramassage sans l'arme.
- [x] W6 Zat et étourdissements ignorent le mode dieu et la protection d'apparition.
- [x] W7 Zat et main Goa'uld : viser au départ du tir, pas au clic (0,4 s pour le tir chargé).
- [x] W8 Tirs à énergie : tracer de l'œil au canon (tir à travers un mur collé, ou vers l'arrière).
- [x] W9 Main Goa'uld : la poussée ne déplace pas les autres joueurs.
- [x] W10 Main Goa'uld : son du rayon 10 fois par seconde, même à vide.
- [x] W11 Hub ZPM : `_dist/_dir` pas synchronisés ; retirer le hub supprime ses ZPM.
- [x] W12 Trou noir : collision solide, les joueurs butent dessus.
- [x] W13 Main Wraith : se nourrit de caisses et de joueurs en mode dieu.
- [x] W14 Grenades et TAC à 0 charge restent en main et bloquent la reprise.
- [x] W15 Bâton : `Engaged` pas remis à l'équipement.
- [x] W16 Vues à la première personne : jouer l'animation au vrai tir, pas au clic ; rechargement du P90.
- [x] W17 Nox et appel d'anneaux : textes d'état qui restent.
- [x] W18 Camouflage Sodan (dégâts dès le début, arme visible) ; bouclier personnel (reste après l'avoir lâché, se vide
      sur un coup annulé).

Manques :

- [x] W19 Skins allumé/éteint des ZPM, hubs et générateurs ; ouverture du Mk1.
- [x] W20 Zat : pas de marque au-dessus de 150 PV, ralentit au lieu de figer.
- [x] W21 Les tirs à énergie lancent l'explosion de Sandbox, qui projette les joueurs.
- [x] W22 Joueur étourdi : ne doit ni tirer ni sauter ; PNJ étourdis ; TAC étourdissant attend une victime.
- [x] W23 GDO : fenêtre de code au clic droit, relire l'iris toutes les 0,5 s.
- [x] W24 Menus de composition : Kino, appel d'anneaux, main Goa'uld.
- [x] W25 Sons manquants (bâton, Ronon, zat, dague, Wraith, détecteur, adrénaline, soin).
- [x] W26 P90 : sons et durée de rechargement.
- [x] W27 Tirs : marque au mur, sifflement au passage, éclair du canon.
- [x] W28 Clé des mini-drones : 1 par 0,15 s, 75/50, suivent la visée.
- [x] W29 Infos à l'écran : bouclier personnel, camouflage, surcharge du Mk2.
- [x] W30 Dague et Atanik automatiques ; vitesse Atanik et Wraith ; fumée opaque.

## Vaisseaux et armes fixes

Bugs :

- [x] V1 `CapCombat.HurtShips` mesure depuis le centre du vaisseau : une aile touchée ne prend rien.
- [x] V2 Dart : faisceau inutilisable pour un pilote qui n'est pas l'hôte.
- [x] V3 Horizon : pas de collision ; les capots détachés restent si on retire la plateforme.
- [x] V4 Jumper : la porte arrière refuse quand les nacelles sont sorties ; les nacelles restent sorties au départ du
      pilote.
- [x] V5 `Turrets.csx:176` : clic droit lu sur l'hôte.
- [x] V6 `SeatAim` : n'importe quel siège occupé à 1500 dirige les tourelles.
- [x] V7 MALP et Kino : restent « contrôlés » après la mort ou le départ du conducteur.
- [x] V8 Faisceau du Dart : avale des vaisseaux ; 10 cibles au lieu de 5.
- [x] V9 F-302 : dégâts à diviser par 5 ; seuils 250 (missiles), 200 (canons), 125 (moteur).
- [x] V10 Drones du Jumper : suivent la visée du pilote ; positions de tir de CAP.
- [x] V11 Autodestruction du Jumper sans explosion ni éjection.
- [x] V12 Surcharge de porte : compteur par porte, moitié si l'iris est fermé, instable 30 s.
- [x] V13 Rayon asuran à travers les murs ; dégâts sur la racine de la carte.
- [x] V14 Vaisseau garé dans un bouclier : touché par les explosions du dehors.
- [x] V15 Quitter un vaisseau en vol compte comme un crash.
- [x] V16 Compte à rebours d'autodestruction jamais affiché.

Manques :

- [x] V17 Tourelles à éclairs : dégâts et rayons de CAP (30+40·taille, 20+30·taille), quatre canons sur destmain.
- [x] V18 Défense Ashen : petit canon automatique (10 dégâts, 0,5 s), pas un rayon.
- [x] V19 Satellites Ori et AG-3 : en l'air, tournés vers la cible ; sons propres à chaque rayon.
- [x] V20 Explosion : le pilote meurt, le Jumper tue à 500.
- [x] V21 Pannes selon les dégâts (Jumper, navette, Tel'tak, Dart).
- [x] V22 F-302 : boost, aérofrein, leurres, sons, balles.
- [x] V23 Dart et planeur : composer depuis le cockpit.
- [x] V24 Vue du cockpit, distance de caméra.
- [x] V25 Sons du Jumper, porte arrière qui se ferme seule.
- [x] V26 Traînées des moteurs.
- [x] V27 Daedalus : tourner avec A/D ; rayon Asgard (10000).
- [x] V28 Dakara : onde visible à chaque porte, pas sur supergate/Orlin/Universe, délai selon la puissance.
- [x] V29 Kino : vitesse, zoom, vie ; télécommande donnée par le distributeur.
- [x] V30 Navette : surchauffe ; Tel'tak : porte, mode atterrissage.

## Appareils

Bugs :

- [x] D1 Bouclier en confinement : ramène un prisonnier parti par une porte ; ne bloquer que ce qui sort.
- [x] D2 Moissonneur : la victime reste figée où le rayon s'est arrêté (`HoldAt` à suivre rayon éteint).
- [x] D3 Moissonneur : prend le pilote assis d'un vaisseau.
- [x] D4 Pierres de communication : se relient toutes seules après une mort. (Corrigé ; à essayer à deux joueurs.)
- [x] D5 Obélisques Sodan : s'apparient avec ceux d'un autre joueur et écrasent leur code.
- [x] D6 Bouclier : la poussée peut mettre un joueur dans le sol ou un mur ; CAP donne une vitesse de 600.
- [x] D7 `DeviceParts.Damage` : générateurs et vaisseaux protégés par un bouclier touchés quand même.
- [x] D8 Anti-Prior et neutraliseur Tollan : l'immunité va au premier qui appuie.
- [x] D9 MCD : pas de nettoyage quand on l'enlève en pleine construction.
- [x] D10 Tel'chak : soigne 5 fois trop vite.
- [x] D11 Obélisque ancien : ne referme pas les portes.
- [x] D12 Porte : « Lockdown » dans le menu ne ferme pas une porte ouverte.
- [x] D13 Bouclier Tok'ra : relie les émetteurs des autres ; toutes les paires d'un coup ; mur faux en pente.
- [x] D14 TAC : tue à travers les murs, muet, n'explose pas à la fin.
- [x] D15 Moissonneur : reprend ce qu'il lâche, un objet par appui, exclure DHD et anneaux.
- [x] D16 Console Destiny : A et B n'envoient rien ; sorties 1 à 8 séparées.
- [x] D17 Bouclier : un joueur qui le touche ne doit pas le vider, mais doit voir l'effet.
- [x] D18 Hangar : vaisseau sans propriétaire ni annulation ; portes réversibles en route.
- [x] D19 Bombe naquadah : le son de charge continue après l'annulation.
- [x] D20 Camouflage : deux champs se battent ; lumières et textes restent visibles.
- [x] D21 Minuteur Destiny : retarde ; « End » ne repasse jamais à faux ; valeurs par défaut (0:00, tout éteint).
- [x] D22 Contrôleur de gravité : deux sur un vaisseau, en éteindre un rend la gravité.

Manques :

- [x] D23 Cœur de bouclier : panneau d'options, émetteur animé, bulle, type Atlantis.
- [x] D24 Bombe naquadah : puissance 10-100, codes de détonation et d'annulation, durée, chariot, onde de choc.
- [x] D25 Charge directionnelle : fenêtre de minuterie, tic, son et secousse.
- [x] D26 Bombe Wraith : sphère qui grandit et étourdit, sans dégâts, réutilisable.
- [x] D27 Minuteur Destiny : fenêtre.
- [x] D28 Drones : sons, traînée, lueur, lien avec la chaise ; mini-drones (75/50, 1000 u/s).
- [x] D29 MCD : fenêtre de création.
- [x] D30 Tablette de communication : fenêtre de canal.
- [x] D31 Générateur de bouclier : préréglages de couleur, effet au passage, anti-noclip.
- [x] D32 Console Destiny : menu de composition, réglage des libellés.
- [x] D33 Identifiant de bouclier : fenêtre de fréquence.
- [x] D34 Boutons de porte, portes, consoles et rampes : sons et skins.
- [x] D35 Tel'chak (son, lumière), Anti-Prior (mode d'immunité), contrôleur de gravité (touches, poids, hauteur),
      moniteur SGC (programmes, codes).

## Outils de CAP

- [x] O1 Bombe naquadah : modèle, puissance 10-100, délai, codes, chariot ; donne ses réglages à celle qu'on vise.
- [x] O2 Iris sur la porte visée : modèle, trois touches, clic droit pour ouvrir ou fermer.
- [x] O3 ZPM : MK 3 ou piégé, charge 1-100 % ; se range dans un hub.
- [x] O4 Porte-bouclier et porte de Janus : n'importe quel objet devient une porte (touche, bascule, inversée, fils).
- [x] O5 Rampes : les 36 de CAP, avec leurs emplacements (porte, seconde porte de Midway, DHD, anneaux, panneau).
- [x] O6 Bouton de porte (5 modèles), bombe Wraith, réglages d'un appareil.
- [x] O7 Chevrons de sol et roulement d'Universe, canon de planeur ; tous les modèles de portes, braseros, lampes, consoles et claviers.
- [x] O8 Ordinateur du SGC : moniteur (4 modèles, 11 programmes) au clic gauche, serveur au clic droit, clavier à part.
      Composition, carnet, codes des voyageurs, autodestruction à deux personnes. CAP mettait la touche d'autodestruction
      sur F1, que l'éditeur garde : elle est sur Suppr.

## Vérification du 26-27 décembre 2026 : tirs, couleurs, objets collés

Partie de deux remarques d'un joueur sur l'AG-3 : son tir ne ressemblait pas à celui de CAP, et son modèle se figeait
après le physgun. Tout le pack a été relu contre le Lua pour ces deux familles d'erreurs.

Corrigé :

- [x] V1 AG-3 : jusqu'à six satellites joignent leurs lasers orange, un seul tir part du point, onde de choc à l'arrivée.
- [x] V2 Objets posés sur d'autres (AG-3, satellite Ori, noyau de Destiny, hubs ZPM, DHD mobile, virus) : le corps
      physique restait actif ou bougeait celui du dessous. `SetParent` d'abord, puis on retire le corps.
- [x] V3 Armes à la main : tirs, impacts et boucliers (zat, main goa'uld, bâton, TAC, etc.).
- [x] V4 Vaisseaux, tourelles, armes de porte : couleurs, faisceaux, traînées, explosions.
- [x] V5 Mur tok'ra qui repousse, bulle atlante qui monte du sol, générateurs sans dégâts, ZPM et ZPM piégé, anneaux
      mortels de la bombe naquadah, lumières des rampes.
- [x] V6 Panneau ancien (mauvaises touches allumées), plateformes d'anneaux qui s'ouvrent, téléporteur Asgard, cabine
      atlante, sons et ondes des iris, dissolution dans le vortex, porte Universe appelée, dôme du DHD.

Volontairement différent de CAP : pas d'adresse affichée au-dessus des portes, lampes allumées à la pose, voyants
rouge et vert du hangar.

Reste à faire, portes et anneaux :

- [ ] V7 Porte du film : numérotation lente et vortex arrière.
- [ ] V8 Orlin : fumée et étincelles. Universe : vapeur.
- [ ] V9 DHD : lettres sur les touches.
- [ ] V10 Les objets s'enfoncent dans l'horizon avant de disparaître ; un trou de ver instable tue.
- [ ] V11 Durée d'extinction des lumières ; appel d'une porte occupée ; anneaux de fumée d'une porte instable.
- [ ] V12 `goauld_dhd_prop` donne l'arme ; coup de champ de vision au passage.

Reste à faire, appareils :

- [ ] V13 Noyau de Destiny : écrans, fumée, touche du bouclier ; détails de la console.
- [ ] V14 MCD : un ZPM sur deux est piégé ; durée.
- [ ] V15 Camouflage : le propriétaire se voit à moitié transparent ; règle « à l'intérieur » ; taille par défaut.
- [ ] V16 Usure des boucliers (diviseurs), tailles par défaut du générateur (150) et du cœur (600).
- [ ] V17 Tel'chak : lueur et éblouissement ; arcs électriques sur les boucliers et les victimes de la bombe Wraith.
- [ ] V18 Portes atlantes : les battants dépassent du mur.

Reste à faire, armes et vaisseaux :

- [ ] V19 GDO : écran sur l'appareil ; menu du DHD mobile. (Modèles à la première personne de l'adrénaline et du medkit : faits.)
- [x] V20a Cadences : planeurs 0,8 s par salve, F-302 0,2 s (rafales de trois par aile), Daedalus 0,1 s, canon de planeur 0,4 s, tourelles 302 0,2 s et Daedalus 0,1 s. Mesurées en jeu pour les six vaisseaux.
- [ ] V20b Vitesse de la chaise de contrôle.
- [ ] V21 Daedalus : moteurs au ralenti et poussière ; Jumper : nacelles. (Navette : surchauffe au bout de cinq salves, fait.)
- [ ] V22 Canon principal de Destiny : le tube s'éteint en fondu ; charge et vague de Dakara.
- [ ] V23 Moissonneur : silhouette étirée ; réglages des drones ; détails du bâton et du railgun fixes.
- [ ] V24 TAC : la limite exacte de 30 tirs n'a pas été contrôlée.

## Remarques de joueur du 28 décembre 2026

Sept points d'un joueur, tous vérifiés contre CAP et en jeu (l'étourdissement aussi avec un second joueur) :

- [x] Armes à la première personne aplaties : profondeur, champ de vision et placements de CAP rétablis, bras complets.
- [x] Étourdissement : joueurs et PNJ tombent, restent vulnérables et se relèvent là où ils sont. Le zat fige sans faire
      tomber, comme dans CAP ; qui est assis reste à sa place.
- [x] Tourelle 302 et canons du F-302 : de vraies rafales de mitrailleuse, plus de traits lumineux.
- [x] Tel'tak : portes intérieures dans le bon sens.
- [x] Orlin : la porte a son support, avec ses marches.
- [x] Medkit d'Atlantis et adrénaline : modèles à la première personne ; le clic droit du medkit lance une seringue.
- [x] ZPM piégé : charge et durée avant l'explosion réglables (ajout, CAP ne le permettait pas).

Reste visible : au rechargement du P90, le bout de la manche passe à gauche un dixième de seconde, en écran 21:9 seulement.

Deux signalements GitHub du même jour, vérifiés contre CAP et en jeu (le camouflage aussi avec un second joueur) :

- [x] Supergate : l'horizon était réduit de 10 % (2028 au lieu de 2236), comme la zone de passage, et les collisions de
      l'anneau débordaient dessus. Il touche maintenant les blocs (2 % de plus que dans CAP, qui laissait un liseré de ciel).
      Même défaut sur la porte Tollan (bord noir autour de l'horizon). On ne passe plus par les coins, hors de l'anneau.
- [x] Tel'tak camouflé : anneaux, panneau, équipage et chargement restaient visibles. Un vaisseau camouflé passe par le même
      code que le générateur de camouflage : fondu de 2 s, plus rien de visible du dehors. Qui est à bord voit le vaisseau en
      transparence (dans CAP, personne ne le voyait plus). Le Jumper en profite aussi.

Un message de dinopavlik666 et une demande du même jour (28 décembre 2026), testés en jeu, à deux joueurs pour les touches :

- [x] Bâton : fermé (clic droit), il se rouvrait aussitôt à l'écran. Il reste fermé tant qu'on ne le rouvre pas.
- [x] Aide des touches : texte plus grand, qui suit la taille de l'écran, 30 s au lieu de 10 (8 pour le MALP et le Kino). H la
      garde à l'écran ou la range ; le choix est enregistré.
- [x] Outil « Stargate Keys » (CAP : une page par vaisseau, `ship_settings.lua`) : toutes les touches des vaisseaux, enregistrées
      par joueur. Seules celles qui ont changé sont données au vaisseau à bord duquel on monte ; il reprend les siennes à la
      descente. Pas dedans : MALP et Kino (touches de Sandbox), tourelles (menu C de chacune).
- [x] Outils CAP : un invité perdait ses réglages en changeant d'outil, comme avec les outils de Sandbox. Ils sont en `[Sync]`,
      sauf les codes de la bombe naquadah, que les autres joueurs auraient reçus.

Suite du même joueur, le même jour (testé sur la version empaquetée, 28 armes choisies au vrai clic) :

- [x] Armes et mains invisibles à la première personne quand on les reprend aux touches : la correction des armes aplaties
      donnait une taille de 0 au modèle, dessiné avant son `OnStart`. Prises par le menu ou par script, elles allaient bien.
- [x] Erreur de `CapViewModel` dans la console : le modèle d'un joueur assommé était éteint et rallumé à chaque image. Il
      est maintenant seulement caché.
- [x] Ouvre-porte lucien : la main, sortie de l'écran depuis la même correction, tient de nouveau l'objet.

Quatre points de dinopavlik666 (29 décembre 2026), tous réels, corrigés et testés en jeu (le moissonneur aussi avec un second
joueur) :

- [x] Une porte au chevron arraché composait encore. Comme dans CAP (`lib.lua` FindGate), les chevrons 1 à 7 des deux portes
      doivent être là, le 8 pour huit symboles, le 9 pour neuf. L'onglet « Looks » les répare, le menu dit pourquoi ça échoue.
- [x] Moissonneur et Dart : le joueur aspiré restait debout dessus, visible chez lui, avec ses armes. Il est maintenant dedans :
      sans corps, sans arme, la vue tourne autour de l'engin (CAP : `OBS_MODE_CHASE`). Dans le sien, E fait sortir. Un joueur
      étourdi peut être pris. Touches « aspirer » (tenue) et « recracher » dans le menu C, celles de l'outil de CAP.
- [x] Porte de Destiny verrouillée : l'ouvre-porte lucien l'ouvre, et elle reste ouverte. Le verrouillage ferme une fois, quand
      il commence. L'appareil se fixe maintenant sur les deux verrous, comme dans CAP (`CapLucianOpener`) : E ouvre et ferme,
      E tenu le reprend, l'enlever referme la porte. Sons de CAP à la place de ceux de Half-Life 2, absents de Sandbox.
- [x] Cœur de bouclier de type Atlantis : il s'allumait sans énergie à portée. CAP sans Resource Distribution ignorait
      l'option en silence ; ici il refuse, et dit pourquoi.

Deux points de Doktoren (1er janvier 2027), tous deux réels, corrigés et testés en jeu :

- [x] Porte Universe : elle tournait dès le début. Comme dans CAP (`stargate_universe/modules/dialling.lua`), elle s'allume,
      attend 1,4 s (0,9 s en rapide, porte appelée comprise), puis tourne. Repris aussi : 0,25 s et 0,7 s autour de chaque
      symbole, toujours le même premier sens, un tour de plus si le symbole est trop près, un tour entier en rapide.
      Recomposée pendant que l'anneau revient encore, elle attend son arrêt avant d'allumer le symbole.
- [x] Porte Atlantis : le fond d'un glyphe allumé était plus clair. Sa surface noire reflétait la lumière ; comme dans CAP
      (`UnlitGeneric`), elle n'en reçoit plus (`F_UNLIT`). Les bulles de bouclier gardent leur reflet, exprès.
- [x] Une porte enlevée pendant que son vortex se formait laissait une erreur dans la console.
