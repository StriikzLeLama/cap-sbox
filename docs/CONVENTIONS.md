# Conventions du portage CAP → s&box

À lire avant de toucher au code. Le plan d'ensemble est dans `PLAN_PORTAGE.md`. Ce fichier décrit comment on écrit le code.

## Emplacements

| Quoi | Où |
|---|---|
| Addon s&box (ce qu'on publie) | `cap_sbox/` (`cap.sbproj`, de type `addon` pour le jeu Sandbox) |
| Code Lua d'origine (la spécification) | `reference/cap_lua/lua/` (versionné) |
| Modèles, matériaux et sons d'origine (2 Go, **non versionnés**) | `reference/cap_resources/`, depuis https://github.com/RafaelDeJongh/cap_resources |
| s&box installé | `G:\SteamLibrary\steamapps\common\sbox\` |
| Code source du jeu Sandbox (la référence d'API) | `G:\SteamLibrary\steamapps\common\sbox\addons\sandbox\Code\` + `docs\` |
| Exemples d'addon en `.csx` | `...\sbox\addons\sandbox\Assets\tools\` et `...\sbox\templates\sandbox.addon\` |
| Documentation de l'API du moteur | `...\sbox\bin\managed\Sandbox.Engine.xml` (et les autres `.xml`) |

## Règle n°1 : un addon ne livre pas de dossier `Code/`

Toute la logique vit dans des fichiers **`.csx` sous `cap_sbox/Assets/`**. C'est du C# ordinaire. Tous les `.csx` sont compilés ensemble, donc une classe d'un fichier est visible depuis tous les autres. Les `using` implicites sont : `System`, `Sandbox`, `System.Linq`, `System.Threading.Tasks`, `System.Collections.Generic` et `Sandbox.Diagnostics`.

Une entité qu'on fait apparaître se compose de trois fichiers :
- `Xxx.csx` : le `Component` ;
- `xxx.prefab` : un GameObject racine qui porte ce composant, `NetworkMode: 2`. Voir `cap/stargate/stargate_sg1.prefab`, généré par un petit script Python ;
- `xxx.sent` : l'entrée du menu de spawn (`Prefab`, `Title`, `Description`, `Category`).

Les outils (les stools de CAP) dérivent de `CapTool` (`cap/tools/CapTool.csx`), lui-même un `ToolMode`. Un script ne peut pas dériver de `EntityPlacementTool<T>` si `T` est une classe de script. Voir aussi `DecalTool.csx` et `...\Code\Weapons\ToolGun\Modes\`.

## Arborescence

```
cap_sbox/Assets/cap/
  stargate/   portes, DHD, horizon, iris
  rings/      anneaux de transport, transporteurs d'Atlantis
  power/      ZPM, naquadah, hubs, système d'énergie
  weapons/    armes (les SWEPs)
  devices/    boucliers, occultation, drones, bombes, consoles...
  vehicles/   jumper, F-302, glisseurs...
  tools/      outils du toolgun (les stools). Leurs réglages en [Property, Sync], sinon un invité les perd en changeant d'outil
```

Les assets convertis sont dans `cap_sbox/Assets/{models,materials,sounds,shaders}/`.

## Vérifier son code (obligatoire avant chaque commit)

```powershell
dotnet build tools/typecheck
```

Les deux vérifications rapides sont `dotnet build tools/typecheck` et `python -I tools/scriptlint.py`.
La première compile tous les `.csx` contre le s&box installé (son .NET 11, les DLL du moteur et du jeu Sandbox). Elle **doit réussir**. Elle ne remplace pas un essai dans l'éditeur, mais elle détecte toutes les erreurs de nom et de type.

### Le vrai juge : le compilateur de scripts de l'éditeur

`typecheck` utilise Roslyn. Or s&box compile les `.csx` avec **son propre compilateur de scripts**, qui n'accepte qu'un sous-ensemble du C#. Un code qui passe `typecheck` peut donc être refusé par l'éditeur. Avec l'éditeur ouvert, depuis la racine du dépôt :

```bash
n=$(tools/scriptcheck.sh mark)   # repère la fin du log de l'éditeur
# ... enregistrer les .csx, attendre ~10 s la recompilation ...
tools/scriptcheck.sh $n          # affiche les erreurs .csx apparues depuis ; rien = OK
tools/scriptcheck.sh bodies       # compile toutes les méthodes tout de suite (sinon au premier appel) et liste celles que s&box refuse
python -I tools/scriptlint.py    # cherche les refus de ce tableau qu'on peut repérer dans le texte ; doit afficher 0 issue
```

Ce que le compilateur de scripts **refuse** (vérifié dans l'éditeur ; les lignes sur les méthodes, `GetType`, les groupes de
méthodes et `new( … )` revérifiées sur le moteur 26.12.18) :

| Refusé | À la place |
|---|---|
| `interface` déclarée dans un script, `abstract class`, `struct` (même imbriquée) | classes normales ; tester les types avec `is` ; une petite classe à la place d'une struct |
| tuples `(a, b)` | deux méthodes, ou un paramètre `out` |
| méthodes génériques déclarées dans un script (`Near<T>`) | une méthode par type, ou `OfType<T>()` de LINQ |
| paramètres `in`, `params`, `this` (méthodes d'extension) | paramètres normaux |
| propriétés statiques (donc `[ConVar]`), champs `public static` modifiables | `const` ou `static readonly`, ou une `[Property]` sur un composant |
| `const` d'un type enum de l'hôte | `static readonly` |
| implémenter une interface de l'hôte dont une méthode a `in`/`ref` (`IDamageable.OnDamage(in DamageInfo)`, `IPlayerEvents.OnMove(ref bool)`), `ICameraModifier` | une méthode publique appelée directement ; pour les dégâts, `CapHull.Add( GameObject, d => … )` (un `Prop` sans modèle reçoit les balles, les explosions et le feu de Sandbox) |
| types `Application`, `CameraView`, `Painter`, et `HudPainter` dans une signature | `DebugOverlay.ScreenText(...)` dans le corps (`Scene.Camera.Hud` compile mais échoue à l'exécution) |
| constructeur `Color32(int, int, int)` | `new Color( r / 255f, g / 255f, b / 255f )` |
| `GameObject.HasAccess( connection )` (« unavailable on GameObject » à l'exécution) | `CapFind.OwnedBy( go, connection )`, qui lit l'`Ownable` de Sandbox |
| `CameraEffectSystem.Get( scene )` (« unavailable … for these arguments ») | `scene.GetSystem<CameraEffectSystem>()` |
| `Listen( Stage…, () => … )` dans un `GameObjectSystem` (« Cannot infer an unambiguous compatible delegate signature »). Un système dont le constructeur échoue empêche **toute** partie de se charger, avec ou sans CAP | un composant temporaire (`CapRestored.Watch`) |
| `GameObjectSystem<T>` comme classe de base (« TypeBuilder generic instantiation does not support resolving members » : le fichier n'est pas chargé) | `GameObjectSystem` sans `<T>` : il existe dans chaque scène et reçoit les événements (`CapPlacement`) |
| `PhysicsBodyType` (« unavailable in this script module », seulement à l'exécution) | regarder s'il y a un `Rigidbody` au-dessus de ce qui est touché |
| composant qui implémente `Component.IDamageable` ou `ICollisionListener`, ou classe de base qui gagne une méthode prenant une `Collision` (« structural dependencies of X » : l'édition n'est jamais chargée, même après play_start) | ne pas le faire : `CapHull.Add` pour les dégâts, mesurer les chocs par la vitesse |
| méthode **non publique** (private, protected, statique ou `[Rpc.*]`) d'une classe de base, appelée depuis cette base quand l'instance est une sous-classe script, avec un argument autre que nombre, `bool`, `string` (pour un `[Rpc.*]` : même avec un `string`), `Vector3`, `Color`, `Component`, `Action` ou `Transform` (« Call 'X' is unavailable on SousClasse for these arguments », y compris pour un `GameObject` ou une `List<T>`) | la déclarer `public`, et ses `override` aussi |
| « A call with ref or out arguments needs value arguments whose types are known here » (seulement à l'exécution) | pas de `?.`, `??` ni membre d'un élément de `foreach` non typé dans un appel qui a un `out`/`ref` : passer par une variable typée ; `tools/scriptcheck.sh bodies` les trouve |
| `Button` dans un script UI : « Type name 'Button' is ambiguous between Sandbox.UI.Button and Sandbox.Mapping.Button », erreur sans ligne `.csx(l,c)` : plus rien ne se recharge tant qu'elle reste | écrire `Sandbox.UI.Button` ; `tools/scriptcheck.sh` attrape aussi ces lignes `[Generic] : ` |
| méthode d'instance nommée comme un type utilisé dans la classe (`Button(...)` + `new Button`) : « Cannot infer an unambiguous compatible delegate signature for '.ctor' » | renommer la méthode |
| interface d'UI : pas de .razor dans un addon | `PanelComponent` + `ScreenPanel` construits en code : `CapWindow.Open( titre, objet )` (Info, Check, Slider, Choice, Text, AddCommand) |
| auto-propriété `{ get; protected set; }` | `{ get; set; }` ou `{ get; private set; }` |
| groupe de méthode statique passé en délégué, ex. `.Where( IsMovable )` (compile, plante à l'exécution) | lambda : `.Where( go => IsMovable( go ) )` |
| enum inexistant dans un attribut de classe, ex. `Pip( PipCategory.Vehicle )` : « Script class metadata requires literal arguments », signalé sur la ligne de la **dernière** classe du fichier | vérifier la valeur ; `Control`, `Device` existent |
| `GameObject.Clone( "chemin.prefab", transform )` (« Call 'Clone' is unavailable ») ; `ResourceLibrary` est aussi indisponible dans certains modules | une propriété `[Property] GameObject XxxPrefab` remplie dans le prefab (`{"_type": "gameobject", "prefab": "…"}`), puis `XxxPrefab.Clone( transform )` |
| `Model.Attachments.Get( nom )`, `.All` (« Call 'Get' is unavailable on ModelAttachments » à l'exécution) | lire la position une fois dans l'éditeur et la mettre dans une `[Property]` (voir `CapTurret.AmmoScreen`) |
| `SignalSource` | `[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true )] public SignalOutput X { get; set; } = new();` (voir `Bombs.csx`) |
| `[SignalInput( Title = "X" )]` (warning seulement, mais le composant ne compile pas : prefab en MissingComponent) | `[SignalInput( Id = nameof( M ) ), Title( "X" )]` |
| `GameObject.DestroyAsync( s )` | un `TimeSince` puis `Destroy()` dans `OnUpdate` |
| `enum` privé imbriqué dans une classe (« This syntax is not supported ») | le déclarer `public`, ou hors de la classe |
| champ `List<(A, B)>` (« structural dependencies of X » à chaque rechargement) | deux listes |
| `await GameTask.DelaySeconds( s )` (« Await requires a statically known Task ») | `await Task.DelaySeconds( s )` depuis une méthode de composant |
| `_ = autre.MethodeAsync()` dans une méthode `async` qui a encore un `await` ensuite (« The async script is no longer current », sans rien dans le journal : la méthode s'arrête là) | la lancer depuis une méthode ordinaire (voir `CapStargate.ShowIncoming`) |
| `x.GetType()` (« Call 'GetType' is unavailable ») | `is`, `OfType<T>()` |
| `GameObject.Clone( "chemin", … )` (refusé à l'exécution seulement) | un prefab dans une `[Property]`, ou `GameObject.GetPrefab( chemin )`, puis `.Clone( … )` |
| `new( … )` à type cible pour un `IPressable.Tooltip?` (« Construct '.ctor' is unavailable on Null » à l'exécution, quand un joueur regarde l'objet) | `new IPressable.Tooltip( … )` |
| propriété statique en lecture seule calculée (`=> _x ??= …`) lue depuis un autre fichier (« GetMember … is unavailable » à l'exécution) | une méthode statique (`CapFx.GlowSprite()`) |
| calcul sur le résultat de `x ??= …` quand `x` est un `Rotation?`, `Vector3?`… (« Binary '*' is unavailable on Nullable » à l'exécution) | un champ simple et un `bool` |

**Avec les autres addons du joueur.** Le moteur compile les scripts de tous les addons ensemble : ce qui passe seul peut tomber chez un joueur.

- Une classe placée entre deux autres classes de script ne doit pas avoir son propre `OnUpdate` / `OnFixedUpdate` si une classe en dessous ajoute une interface. Dès qu'un autre addon écrit `global::` dans une déclaration, le moteur 26.12.18 refuse alors tout, puis recompile en jetant un fichier à chaque essai ([ticket 12936](https://github.com/Facepunch/sbox-public/issues/12936)) : chargement figé à 61 %, puis objets vides. La classe du milieu expose une méthode ordinaire que ses filles appellent (`CapEnergySource.SourceTick`). `tools/scriptlint.py` le vérifie.
- Tout type déclaré au niveau du fichier (classe, enum, record…) commence par `Cap`. Deux addons qui déclarent le même nom (`Stargate`, `KeyPanel`…) font refuser les scripts de **tous** les addons, et les `namespace` ne sont pas acceptés. Renommer un composant fait perdre ce composant aux sauvegardes des joueurs : ne plus le faire sans raison. `tools/scriptlint.py` le vérifie aussi.

Pièges de l'API (compilent, mais ne font pas ce qu'on croit) :

- `OnPreRender` peut passer avant `OnStart` : un objet créé pendant le tick (arme choisie aux touches) est dessiné d'abord. Ne pas y lire un champ rempli dans `OnStart`. Un `SwitchWeapon` lancé par un script de test passe entre deux images et ne le montre pas : tester avec de vraies touches (`Input.OnButton`), et sur une image, pas seulement sur l'état.
- `Sequence.IsFinished`, `.Duration` et `.Time` plantent quand le modèle est éteint : vérifier `SceneObject.IsValid()` avant.
- `SpriteRenderer.Texture` seul ne dessine rien : donner `Sprite = Sprite.FromTexture( texture )`.
- Un champ `TimeSince` compte depuis le début de la partie, pas depuis la création : le mettre à `0` au spawn
  (sinon un projectile `if ( _alive > 5 ) Destroy()` disparaît dès sa première frame).
- Une échelle négative sur un modèle le retourne à l'envers (faces arrière) : pas de miroir par `Scale`.
- **Où va ce qu'on fait apparaître :** `CapPlacement.csx`, et nulle part ailleurs (rampes comprises). Sandbox pose l'objet là où finit le regard, même en l'air. Un objet y a son orientation dans `Turn` s'il ne fait pas face au joueur, sa hauteur dans `Sunk` si CAP l'enfonce, et sa taille dans `Size` si son script construit le modèle au démarrage : sans elle, une grosse tourelle apparaît sur le joueur et l'éjecte. Vider puis recharger tous les scripts dans une carte ouverte fait disparaître `CapPlacement` de la scène, et tout reprend la pose de Sandbox : relancer la partie avant de juger une pose. Un autre addon qui arrive en pleine partie ne l'enlève pas.
- **Ce qu'un objet se fabrique au démarrage** (`OnStart`) porte `NetworkMode.Never` **et** `Flags = GameObjectFlags.NotSaved` (pour un composant ajouté à un modèle du prefab : `Flags |= ComponentFlags.NotSaved`). Sinon le duplicateur et les sauvegardes l'enregistrent, et la copie l'a en double. Ce qui est créé une seule fois et doit rester (la porte du satellite asuran) se cherche d'abord dans les enfants. `CapRestored.csx` nettoie les parties enregistrées avec les premières versions.
- **Après une prise au physgun**, l'objet reste libre (`MotionEnabled` à `true`), même s'il est apparu figé. Un objet que son script tient en place ou fait tourner doit donc se figer lui-même une fois lâché (`CapWeaponSatellite.Float`). Tant qu'il est tenu, le physgun décide de sa rotation.
- **Objet posé sur un autre** (console du trognon, ZPM dans un hub, DHD ou virus sur une porte) : un seul corps physique, sinon les deux se repoussent dès que le physgun libère le parent. Dans l'ordre : `SetParent`, puis `Rigidbody.Destroy()` (ou `Enabled = false`). Dans l'autre ordre, ou si les collisions sont créées avant le `SetParent`, elles ne sont rattachées à aucun corps et projettent le parent.
- **Largeur d'un `LineRenderer` :** la courbe `Width` se lit par point, pas par distance. Avec 12 points au départ et un seul au bout, le départ occupe 12/13 de la courbe, quelle que soit la longueur du rayon (`CapBeamVisual`).
- **Origine d'une porte :** au pied chez nous, au centre chez CAP. Une position reprise d'un `SetPos` de CAP se corrige de `gate.LocalCenter`.
- **Setter qui refuse une valeur** (adresse de porte, nom de cabine) : au chargement et chez les autres joueurs, les propriétés arrivent dans l'ordre alphabétique (`Address` avant `Group`). Ne refuser qu'une fois l'objet démarré (`_started`) et chez l'hôte, et valider dans `OnStart`. Les doublons d'une copie se règlent dans `CapRestored`.
- L'icône du menu de spawn est un rendu du prefab, mis en cache : après avoir changé le modèle d'une entité,
  lancer `tools/rebuild_spawn_icons.cs` (voir son en-tête).

**Dessiner un écran** (`SgcCanvas.csx` le fait pour l'ordinateur du SGC) : `using ( var p = Painter.Begin( texture ) ) { … }` dans le corps d'une méthode, sur `Texture.CreateRenderTarget( nom, ImageFormat.RGBA8888, taille )`. `Painter` est refusé dans une signature et dans une lambda, comme `p.Scope()`, `Matrix` et `Texture.Update( Color32[] )` ; ne pas rendre une chaîne interpolée depuis l'intérieur du `using`. On défait une transformation par les appels inverses, un `Clip` en rouvrant un `Painter` (l'image reste tant qu'on n'appelle pas `Clear`). L'image se pose sur un `Sandbox.WorldPanel` avec un `PanelComponent` dont un enfant a `Style.SetBackgroundImage( texture )`. Une caméra désactivée filme avec `camera.RenderToTexture( texture )`.

**Écran posé sur un modèle** (`CapLifeSignsDetectorWeapon`) : donner à sa vitre un matériau en `shaders/cap_screen.shader`, puis `renderer.Attributes.Set( "Screen", texture )`. Contrairement au `WorldPanel`, il suit aussi un modèle de vue à la première personne.

**Image chargée par son nom** (`Texture.Load( "materials/….png" )`) : elle marche dans l'éditeur mais ne part pas sur le Workshop toute seule, il faut l'ajouter à `Resources` dans `cap_sbox/cap.sbproj`.

**Viser** : utiliser `AimRay` d'une arme de CAP (`CapWeapon`, `CapMeleeWeapon`), qui part du joueur même en troisième personne ; celui de Sandbox part de la caméra. Un modèle de vue sans attache `muzzle` a besoin d'un `vm_muzzle` dans `tools/gen_weapon_prefabs.py`.

**Modèle de vue de CAP** (`CapViewModel`) : le moteur écrase la profondeur de ce qu'il dessine en premier plan, ce qui aplatit l'arme ; `Unsquash()` le compense. Pour savoir où est la bouche, lire `Renderer.GetAttachment( "muzzle" )` : l'objet rendu par `GetAttachmentObject` subit cette échelle deux fois. Si l'attache du modèle ne suit pas l'arme pendant le tir (étourdisseur wraith), donner `muzzle_bone` dans `tools/gen_weapon_prefabs.py`. Le champ de vision de CAP se convertit dans `tools/gen_weapon_prefabs.py` (`sandbox_fov`), donc les placements du Lua se reprennent tels quels. Les bras coupés au coude sont rallongés par `lengthen_arms` dans `tools/assets/convert.py` (liste dans `pbr_config.json`, clé `arms`). Un modèle en miroir (`ViewModelFlip`) se retourne dans le `.vmdl` (clé `mirrored`), jamais par une échelle négative.

**Corps mou** (`CapStunnedBody`, `CapNpcStun`) : un joueur étourdi suit un pantin physique par `BoneMergeTarget`. Son `PlayerController` doit être éteint sur toutes les machines : allumé, il remet ses collisions à chaque tick et enfonce le pantin dans le sol. Un PNJ a déjà un `ModelPhysics` éteint sur son objet `body`. Après l'avoir éteint, appeler `ClearPhysicsBones()`.

**Prendre le clavier** (`SgcKeyboard.csx`) : une classe dérivée de `Sandbox.UI.Panel` avec `AcceptsFocus = true`, posée sous un `ScreenPanel`, puis `Focus()`. `OnButtonEvent` donne les touches (appui et relâchement), `OnKeyTyped` les caractères, justes sur tout clavier ; le joueur ne bouge plus. Échap n'arrive pas au panneau mais lui retire le focus : le fermer dès que `HasFocus` devient faux (`InputFocus` est refusé). Ne jamais utiliser F1 ni F2, l'éditeur les garde.

`IPressable.Press` peut rendre `false`, `Pressing` est quand même appelé tant que la touche reste enfoncée : noter dans `Press` ce que l'appui commence.

**Écrire dans le monde** (`MantleText.csx`) : un `WorldPanel` fait 20 pixels par unité mais dessine les tailles CSS en double (écrire la moitié). Il se voit aussi de dos, à l'envers : un panneau par face, et n'activer que celui qui regarde la caméra. Mettre `flex-shrink: 0` sur les lignes, sinon elles se chevauchent.

Ce qui **marche** : lambdas et LINQ, `out`, motifs `is T x`, classes imbriquées, champs `static readonly`, implémentation explicite d'interfaces de l'hôte aux méthodes ordinaires (`IPressable`, `ITriggerListener`, `IPlayerControllable`, `Local.IPlayerEvents.OnCameraPostSetup(CameraComponent)`).

La logique pure (sans moteur) se teste dans `tools/selftest` : ajouter des `Check(...)` à `Program.cs`, puis `dotnet run --project tools/selftest`.

## Règles d'écriture

- **Traduire le comportement du Lua, pas ses mécanismes.** Lire le fichier Lua d'origine et le citer en tête du `.csx` (chemin dans `reference/cap_lua`). Indiquer ce qui est porté et ce qui ne l'est pas.
- **Réseau :** l'hôte décide. État en `[Sync( SyncFlags.FromHost )]`. Une action demandée par un client passe par une méthode `[Rpc.Host]`, sur le modèle de `CapStargate.Dial` / `RequestDial`. Un objet n'est déplacé que par sa machine propriétaire (`if ( go.IsProxy ) return;`).
- **Visuels construits en code :** les enfants sont créés en local sur chaque machine avec `NetworkMode.Never`, et pilotés par l'état synchronisé (voir `StargateVisuals.csx`).
- **Wire, Expression 2 et Starfall :** les entrées et sorties wire de CAP deviennent des **Signals** natifs de Sandbox : `[SignalInput]` sur une méthode, et `SignalOutput` avec `[SignalOutput.Bool/Analog]` qu'on émet dans `OnFixedUpdate` côté hôte. Voir `Stargate.csx` et `...\sandbox\docs\pips.md`. Les bibliothèques E2/Starfall ne seront pas portées tant que ces addons n'existent pas sur s&box.
- **Sons :** toujours par `CapFx.Play`, `CapFx.Sound` ou `CapFx.BroadcastSound`, jamais par `Sound.PlayFile`. Les fichiers de CAP sont bien plus forts que les sons de Sandbox : ces méthodes baissent chacun selon `CapLoudness.csx`, que `python tools/gen_loudness.py` recalcule (à relancer après avoir ajouté un son).
- **Cadences du Lua :** un `ENT:Think` côté serveur qui ne rend pas `true` ne tourne que toutes les 0,2 s, même avec un `NextThink` plus court. Un délai de 0,067 s y vaut donc 0,2 s : compter en nombre de Think.
- **Se cacher des PNJ :** `CapPlayerEffects.Hide( joueur )`, à rappeler tant que ça dure (il expire en une demi-seconde).
- **Interactions :** `Component.IPressable` pour le « Use » de GMod. Les réglages modifiables en jeu utilisent `[Property, ClientEditable]`, qui les affiche dans le menu C (Pips).
- **Énergie :** `CapEnergy.TryDraw( this, quantité )` (`cap/power/README.md`). Sans source à portée, tout fonctionne gratuitement, sauf le cœur de bouclier en type Atlantis.
- **Assets manquants :** les formes provisoires utilisent `models/dev/box.vmdl` et `models/dev/sphere.vmdl`, avec un commentaire `// ponytail: placeholder ...`. Quand le modèle converti existe, on le pose sur le prefab.
- Code en anglais (noms et commentaires), documentation en français.

## Shaders

- Un shader d'addon est une « surface » : `Assets/shaders/x.shader`, `import sbox.surface.v1;` et une `struct` qui implémente `ISurface` (exemple : `cap_horizon.shader`, API dans `core/shaders/sbox/surface.slang` du moteur). L'éditeur le compile dès qu'il est enregistré ; le journal dit `shaders/x.shader: Compiled`. Avec le jeu lancé il peut dire « Access to the path is denied » : arrêter le jeu et l'enregistrer de nouveau.
- La transparence demande `[Feature, Blend( BlendMode.Alpha )] bool UseTranslucent;` dans la structure **et** `F_USE_TRANSLUCENT 1` dans le `.vmat` ; `[Translucent]` seul reste opaque.
- Un script lui parle par `[Attribute( "Nom" )]` dans le shader et `renderer.Attributes.Set( "Nom", valeur )`.
- Une lueur ajoutée au fond (`F_ADDITIVE_BLEND`) se met en `F_UNLIT 1` : éclairée, sa partie noire reflète quand même la lumière et éclaircit ce qui est derrière.
- Formats de texture acceptés : BC7, DXT1, DXT5, ATI1N, ATI2N, RGBA8888.
- Le `.shader_c` est versionné (les autres fichiers compilés ne le sont pas).
- Les textures animées de CAP (`AnimatedTexture`) deviennent une planche d'images : `tools/assets/flipbook.py`, lue par `cap_horizon.shader` ou, pour une surface éclairée, `cap_flipbook.shader`.

## Licence

CAP est sous licence CC BY-NC-SA 4.0 (`reference/cap_lua/LICENSE.md`), et le code des portes est d'origine GPL (aVoN). On garde l'attribution (en tête de fichier : le chemin du Lua porté) et la même licence. Aucun usage commercial.

## Git

Faire des commits petits, chacun avec `dotnet build tools/typecheck` au vert. Les assets vont dans des commits séparés du code.
