# Publier le pack sur le Steam Workshop

D'après le code de l'éditeur 26.12.18 et la documentation de s&box
([Addon Project](https://sbox.game/dev/doc/getting-started/project-types/addon-project),
[Publishing](https://sbox.game/dev/doc/getting-started/publishing)). Objet Workshop : 3861721152. Un addon part entièrement
sur le Steam Workshop : pas besoin de créer une organisation sur sbox.game. L'éditeur accepte de publier `local.cap` tel
quel (`ProjectPublisher.CanPublish`).

## Avant

1. **L'accord de l'équipe de CAP : obtenu.** AlexALX a dit oui le 24 décembre 2026, à deux conditions : des crédits
   corrects et un lien vers leur dépôt (https://github.com/RafaelDeJongh/cap/issues/143). Les deux sont dans le `README.md`,
   dans `LICENSE.md` et dans la description Steam plus bas : ne pas les enlever.
2. Lancer les contrôles du `README.md`. Dans l'éditeur : pas d'erreur rouge dans la console.
3. **Une nouvelle image chargée par son nom dans un script ?** L'ajouter à `Resources` dans `cap_sbox/cap.sbproj` (ou
   dans la fenêtre de publication, onglet *Files*). L'éditeur n'envoie que les fichiers compilés : sans cette liste, elle
   marche dans l'éditeur et manque chez les joueurs. Les 86 images actuelles y sont déjà (tableaux de bord, écrans du SGC,
   MALP, Kino, symboles, lueurs, fumée, détecteur de vie).
4. L'image est prête : `docs/workshop_preview.jpg` (1024 × 1024, 267 Ko, prise dans le jeu). Pour en changer : un `.png` ou
   `.jpg` carré, sans l'interface du jeu.

## Envoyer

1. Ouvrir `cap_sbox/cap.sbproj` dans l'éditeur.
2. Menu du projet, dans la barre de titre → **Publish..** → la fenêtre « Workshop Publisher » s'ouvre.
3. *Workshop item* : **Create new item** la première fois, l'objet existant ensuite.
4. *Preview image* (`docs/workshop_preview.jpg`), *Title* (64 caractères au plus), *Addon types* (ceux que propose Sandbox).
5. *Visibility* : **Private** pour le premier envoi.
6. Onglet *Files* : environ 3980 fichiers et 654 Mo. C'est ce qui part.
7. **Create item**. À la fin, le bouton ouvre la page Steam : c'est **là** qu'on écrit la description (l'éditeur ne la
   demande pas pour un addon) et qu'on ajoute les captures d'écran.

« Only publish referenced assets » ne change rien pour cet addon (même liste, même taille). Pas de règle d'exclusion non
plus : beaucoup de modèles sont chargés par un nom que le script fabrique, et ont l'air inutilisés sans l'être.

## Essayer avant de rendre public

1. S'abonner à son propre objet, lancer **le jeu** s&box (pas l'éditeur), page *Addons* de Sandbox, activer le pack.
2. Héberger une partie : les addons se chargent au lancement, pas en cours de partie.
3. Passer en **Friends only** et refaire l'essai avec quelqu'un d'autre. Avant la publication, un ami qui rejoint une
   partie de l'éditeur voit des modèles « ERROR » : il n'a pas les fichiers. C'est normal.
4. Puis **Public**.

Après le premier envoi, l'éditeur note le numéro de l'objet Workshop dans `cap_sbox/cap.sbproj` : **faire un commit de ce
fichier**, sinon un autre clone du dépôt créerait un second objet.

Pour une mise à jour : même fenêtre, même objet, *Change log*, **Upload update**.

Avant, si des objets ont changé d'aspect : lancer `tools/rebuild_spawn_icons.cs` dans l'éditeur ouvert (la commande est en tête
du fichier). Le paquet emporte les images du menu telles qu'elles sont sur le disque, même périmées.

## Description à coller sur la page Steam

La licence oblige à créditer les auteurs, à donner la licence et à dire ce qui a changé : garder la seconde moitié.

```
Stargate Carter Addon Pack (CAP), ported from Garry's Mod to s&box's Sandbox.
[b]Original addon:[/b] https://github.com/RafaelDeJongh/cap

Stargates (SG-1, Movie, Infinity, Atlantis, Universe, Tollan, Orlin, Supergate) with their DHDs and irises, ring and
Asgard transporters, 8 ships to fly, 28 hand weapons and gadgets, NPCs, shields, turrets, bombs, ZPMs and more. All of it
is in the spawn menu, under "Stargate".

[b]This is a beta. Found a bug?[/b] Tell us here: https://github.com/StriikzLeLama/cap-sbox/issues (or in the comments below).
Say which object, what you did and what happened, and whether you were hosting or had joined someone. Please don't send
this port's bugs to the original CAP team.

[h2]Credits[/h2]
All credit for the original addon, its models, textures and sounds goes to the CAP team: AlexALX, Locutus_1, Orrila, Rafaël
De Jongh, Assassin21, Iziraider, Llapp, Madman07 and RononDex; to aVoN, whose code it all began with; and to everyone else
in their list: https://github.com/RafaelDeJongh/cap/blob/master/CREDITS.md

Unofficial port, not made or endorsed by the CAP team, published with AlexALX's agreement:
https://github.com/RafaelDeJongh/cap/issues/143

[h2]Licence[/h2]
CC BY-NC-SA 4.0, https://creativecommons.org/licenses/by-nc-sa/4.0/ (no commercial use, credit, same licence).
Changes: the Lua code was rewritten in C#, and the models, textures and sounds were converted for s&box.
Parts of the code come from files under the GNU GPL v3 or later.
Source code of the port: https://github.com/StriikzLeLama/cap-sbox/tree/sbox
Original files: https://github.com/RafaelDeJongh/cap and https://github.com/RafaelDeJongh/cap_resources
Stargate belongs to Metro-Goldwyn-Mayer Studios Inc. This is a fan project.
```

La ligne « Source code of the port » ne marche qu'une fois la branche `sbox` envoyée sur GitHub, et celle des bugs qu'une
fois les *Issues* activées sur le dépôt (GitHub les désactive sur un fork : *Settings* → *General* → *Features* → *Issues*).
