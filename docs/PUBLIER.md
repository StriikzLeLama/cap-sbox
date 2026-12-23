# Publier le pack sur le Steam Workshop

D'après le code de l'éditeur 26.12.18 et la documentation de s&box
([Addon Project](https://sbox.game/dev/doc/getting-started/project-types/addon-project),
[Publishing](https://sbox.game/dev/doc/getting-started/publishing)). Rien n'a encore été envoyé. Un addon part entièrement
sur le Steam Workshop : pas besoin de créer une organisation sur sbox.game. L'éditeur accepte de publier `local.cap` tel
quel (`ProjectPublisher.CanPublish`).

## Avant

1. **Écrire à l'équipe de CAP.** Sa licence (CC BY-NC-SA 4.0) permet de republier, mais l'équipe demande qu'on la
   contacte avant de publier une version modifiée (`reference/cap_lua/LICENSE.md`). Le plus simple : une « issue » sur
   https://github.com/RafaelDeJongh/cap/issues/new. Un message prêt est plus bas. L'équipe d'origine n'est plus au complet,
   mais AlexALX s'occupe encore du dépôt (dernier commit en juillet 2026, dernière réponse le 22 octobre 2026). Sans
   réponse, la licence permet quand même de publier, avec les crédits, sans argent et sous la même licence.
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
6. Onglet *Files* : environ 3415 fichiers et 645 Mo. C'est ce qui part.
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

## Description à coller sur la page Steam

La licence oblige à créditer les auteurs, à donner la licence et à dire ce qui a changé : garder la seconde moitié.

```
Stargate Carter Addon Pack (CAP), ported to s&box's Sandbox.

Stargates (SG-1, Movie, Infinity, Atlantis, Universe, Tollan, Orlin, Supergate) with their DHDs and irises, ring and
Asgard transporters, 8 ships to fly, 28 hand weapons and gadgets, NPCs, shields, turrets, bombs, ZPMs and more. All of it
is in the spawn menu, under "Stargate".

[b]Credits and licence[/b]
Unofficial port, not made or endorsed by the CAP team. All credit for the original addon, its models, textures and sounds
goes to them: https://github.com/RafaelDeJongh/cap and https://github.com/RafaelDeJongh/cap_resources
Changes: the Lua code was rewritten in C#, and the models, textures and sounds were converted for s&box.
Licence: CC BY-NC-SA 4.0, https://creativecommons.org/licenses/by-nc-sa/4.0/ (no commercial use, credit, same licence).
Parts of the code come from files under the GNU GPL v3 or later.
Stargate belongs to Metro-Goldwyn-Mayer Studios Inc. This is a fan project.
```

Avec l'adresse du dépôt GitHub quand il sera en ligne.

## Message pour l'équipe de CAP

```
Title: Port of CAP to s&box - asking before publishing

@AlexALX Hello! I have ported the Carter Addon Pack to s&box, as an addon for its Sandbox game. The Lua code is rewritten in C#,
and your models, textures and sounds are converted to its formats.

Your licence asks people to contact you before publishing a modified version, so I am asking: is it fine with you if I
put it on the Steam Workshop and on GitHub? It would be free, under the same CC BY-NC-SA 4.0 licence, with full credit
and links to your repositories. If you would like anything worded differently, or left out, tell me.

I may also keep improving it later, with new features and content of my own on top of CAP. I would always say clearly what
is yours and what I added.

Thank you for all the work you put into CAP.
```
