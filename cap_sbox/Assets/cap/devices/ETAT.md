# État du portage

Les `.prefab` et `.sent` sont générés : `tools/gen_devices.py` (appareils ; ajouter une ligne à son tableau puis le
relancer), `tools/gen_weapon_prefabs.py` (armes) et `tools/gen_npcs.py` (PNJ). En tête de chaque `.csx`, une liste dit d'où vient le code (fichiers
Lua de CAP) et ce qui n'est pas porté.

## Porté

113 objets (catégorie « Stargate »), 8 vaisseaux, 28 armes, 4 PNJ et 15 outils. Toutes les entités et armes que CAP met dans
son menu, et celles que ses outils posent, ont leur équivalent. Les entités internes de CAP (bulles, projectiles, pièces d'un ensemble)
sont intégrées au composant de leur appareil.

Ajouts par rapport à CAP : réglages dans une fenêtre pour chaque appareil (Alt + Utiliser), dégâts et explosions sur les
machines, commandes affichées dans les vaisseaux, puissance réglable des bombes, entrées et sorties Signal en plus.

## Pas porté, volontairement

| Quoi | Pourquoi |
|---|---|
| Expression 2, Starfall, Expression Advanced | N'existent pas sur s&box. Les entrées et sorties Wire sont des Signals de Sandbox. |
| Entrées et sorties Wire de type texte, vecteur ou entité | Un Signal ne transporte qu'un nombre. |
| Réplicateurs, planètes, life support, atmosphère | Viennent d'autres addons (Spacebuild, Resource Distribution). |
| Coût en énergie des portes, armes et DHD | Seuls les boucliers et le transporteur Asgard consomment (`cap/power/README.md`). |
| « Gate Spawner » (portes placées par carte) | Pensé pour les cartes de Garry's Mod. |
| Limites d'objets par joueur, listes d'objets interdits | Réglages de serveur de Garry's Mod. |
| Polices Stargate | Pas de licence claire. Les symboles viennent du modèle de l'anneau. |
| Sons de Half-Life 2 | Appartiennent à Valve : remplacés par des sons de CAP. |
| Outils CAP qui ne font que poser un appareil (boucliers, dissimulateur, brouilleur, tablettes...) | L'appareil est dans le menu, ses réglages dans sa fenêtre ou dans l'outil « Device Settings ». |
| Listes de Garry's Mod : boutons, matériaux du Material Tool, sons du Sound Emitter, objets décoratifs | Aucune liste équivalente à remplir dans Sandbox. |
| Les 4 modèles de joueur | Dans Sandbox, le joueur garde son avatar. Les 4 PNJ, eux, ont bien le corps de CAP. |

## Pas encore vérifié

- **Le multijoueur par internet.** Essayé à deux sur la même machine : 200 prefabs apparus et utilisés, porte composée et
  passée, iris, anneaux, F-302, 9 armes sur un PNJ, menus, 11 outils sur 14 (iris, porte de Janus et porte-bouclier
  demandent de viser un objet : pas essayés), joueur coupé en plein vol. Le second jeu n'a pas les fichiers d'un addon non
  publié (tout y est « ERROR ») : ils lui ont été donnés à la main, par script. Pas essayé : le pack installé depuis le
  Workshop, une vraie connexion avec du délai, plus de deux joueurs, un changement d'hôte, et ce que le second joueur voit
  à l'écran.
- Le volume et la hauteur des sons, à l'oreille.

Connu, sans effet visible : une ligne `NullReferenceException ... QuadSceneObject.RenderSceneObject` au plus par session,
quand un tableau de bord s'affiche. Elle arrive aussi en dessinant l'image à la main avec `DebugOverlay.Texture`, même
8 trames après son chargement.
