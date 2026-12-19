# Conventions du portage CAP → s&box

À lire avant de toucher au code. Le plan d'ensemble est dans `PLAN_PORTAGE.md`. Ce fichier décrit comment on écrit le code.

## Emplacements

| Quoi | Où |
|---|---|
| Addon s&box (ce qu'on publie) | `cap_sbox/` (`cap.sbproj`, de type `addon` pour le jeu Sandbox) |
| Code Lua d'origine (la spécification) | `reference/cap_lua/lua/` (versionné) |
| Modèles, matériaux et sons d'origine (2 Go, **non versionnés**) | `S:\Logiciel\CodingProject\AllCodingProject\CAP_S&BOX\reference\cap_resources\` (chemin absolu : les worktrees ne l'ont pas) |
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

Les outils (les stools de CAP) sont des classes qui dérivent de `ToolMode` ou de `EntityPlacementTool<T>`, dans un `.csx`. Voir `DecalTool.csx` et `...\Code\Weapons\ToolGun\Modes\`.

## Arborescence

```
cap_sbox/Assets/cap/
  stargate/   portes, DHD, horizon, iris            (fait : SG-1 + DHD + iris)
  rings/      anneaux de transport, transporteurs d'Atlantis
  power/      ZPM, naquadah, hubs, système d'énergie
  weapons/    armes (les SWEPs)
  devices/    boucliers, occultation, drones, bombes, consoles...
  vehicles/   jumper, F-302, glisseurs...
  tools/      outils du toolgun (les stools)
  models/ materials/ sounds/   assets convertis
```

Chaque session ne touche **que son propre dossier**. Si une modification d'un dossier partagé est nécessaire (par exemple `stargate/`), elle se fait dans un commit séparé et le rapport de la session la signale.

## Vérifier son code (obligatoire avant chaque commit)

```powershell
dotnet build tools/typecheck
```

Cette commande compile tous les `.csx` contre le s&box installé (son .NET 11, les DLL du moteur et du jeu Sandbox). Elle **doit réussir**. Elle ne remplace pas un essai dans l'éditeur, mais elle détecte toutes les erreurs de nom et de type.

### Le vrai juge : le compilateur de scripts de l'éditeur

`typecheck` utilise Roslyn. Or s&box compile les `.csx` avec **son propre compilateur de scripts**, qui n'accepte qu'un sous-ensemble du C#. Un code qui passe `typecheck` peut donc être refusé par l'éditeur. Avec l'éditeur ouvert, depuis la racine du dépôt :

```bash
n=$(tools/scriptcheck.sh mark)   # repère la fin du log de l'éditeur
# ... enregistrer les .csx, attendre ~10 s la recompilation ...
tools/scriptcheck.sh $n          # affiche les erreurs .csx apparues depuis ; rien = OK
python tools/scriptlint.py       # entiers affectés à des [Sync] float/double (--fix pour corriger)
```

Ce que le compilateur de scripts **refuse** (vérifié dans l'éditeur) :

| Refusé | À la place |
|---|---|
| `interface` déclarée dans un script, `abstract class`, `struct` (même imbriquée) | classes normales ; tester les types avec `is` ; une petite classe à la place d'une struct |
| tuples `(a, b)` | deux méthodes, ou un paramètre `out` |
| méthodes génériques déclarées dans un script (`Near<T>`) | une méthode par type, ou `OfType<T>()` de LINQ |
| paramètres `in`, `params`, `this` (méthodes d'extension) | paramètres normaux |
| propriétés statiques (donc `[ConVar]`), champs `public static` modifiables | `const` ou `static readonly`, ou une `[Property]` sur un composant |
| `const` d'un type enum de l'hôte | `static readonly` |
| implémenter une interface de l'hôte dont une méthode a `in`/`ref` (`IDamageable.OnDamage(in DamageInfo)`, `IPlayerEvents.OnMove(ref bool)`), `ICameraModifier` | une méthode publique appelée directement (ex. `EnergySource.TakeDamage`) |
| types `Application`, `CameraView`, `Painter`, et `HudPainter` dans une signature | `DebugOverlay.ScreenText(...)` dans le corps (`Scene.Camera.Hud` compile mais échoue à l'exécution) |
| constructeur `Color32(int, int, int)` | `new Color( r / 255f, g / 255f, b / 255f )` |
| entier littéral affecté à une propriété `[Sync]` float/double (plante à l'exécution) | `0f`, `1.0` (`scriptlint.py --fix`) |
| `GameObject.HasAccess( connection )` (« unavailable on GameObject » à l'exécution) | `CapFind.OwnedBy( go, connection )`, qui lit l'`Ownable` de Sandbox |
| `CameraEffectSystem.Get( scene )` (« unavailable … for these arguments ») | `scene.GetSystem<CameraEffectSystem>()` |
| composant qui implémente `Component.IDamageable` ou `ICollisionListener`, ou classe de base qui gagne une méthode prenant une `Collision` (« structural dependencies of X » : l'édition n'est jamais chargée, même après play_start) | ne pas le faire : appeler la méthode du script depuis les chemins de dégâts de CAP (`CapCombat.HurtShip`), mesurer les chocs par la vitesse |
| méthode `[Rpc.*]` privée dans une classe de base qui a des sous-classes (« Call 'X' is unavailable on Sous-Classe », même sur l'hôte) | la déclarer `public` |
| `Button` dans un script UI : « Type name 'Button' is ambiguous between Sandbox.UI.Button and Sandbox.Mapping.Button », erreur sans ligne `.csx(l,c)` : plus rien ne se recharge tant qu'elle reste | écrire `Sandbox.UI.Button` ; `tools/scriptcheck.sh` attrape aussi ces lignes `[Generic] : ` |
| méthode d'instance nommée comme un type utilisé dans la classe (`Button(...)` + `new Button`) : « Cannot infer an unambiguous compatible delegate signature for '.ctor' » | renommer la méthode |
| lambda à corps expression qui renvoie une valeur passée là où un `Action` est attendu (`p => p.AddChild( x )`) | corps bloc : `p => { p.AddChild( x ); }` |
| nouveau type ajouté en cours de session puis dont on change les signatures : l'éditeur garde l'ancienne forme (le type vit dans un assembly « Addition ») | figer l'API du nouveau type avant de l'ajouter, ou le renommer ; redémarrer l'éditeur remet tout à plat |
| interface d'UI : pas de .razor dans un addon | `PanelComponent` + `ScreenPanel` construits en code : `CapWindow.Open( titre, objet )` (Info, Check, Slider, Choice, Text, AddCommand) |
| auto-propriété `{ get; protected set; }` | `{ get; set; }` ou `{ get; private set; }` |
| groupe de méthode statique passé en délégué, ex. `.Where( IsMovable )` (compile, plante à l'exécution) | lambda : `.Where( go => IsMovable( go ) )` |
| méthode non publique (private ou protected) appelée avec un argument dont le type réel est une sous-classe script, ex. `RingSequence( partner )` sur `RingTransporterGoauld` (« unavailable on … for these arguments » à l'exécution) | la rendre `public` |
| méthode `private` d'une classe de base appelée depuis cette base quand l'instance est une sous-classe script (ex. `SendInput` de `RemoteVehicle` sur un `Malp`, même erreur « unavailable … for these arguments ») | la rendre `public` |
| enum inexistant dans un attribut de classe, ex. `Pip( PipCategory.Vehicle )` : « Script class metadata requires literal arguments », signalé sur la ligne de la **dernière** classe du fichier | vérifier la valeur ; `Control`, `Device` existent |
| `GameObject.Clone( "chemin.prefab", transform )` (« Call 'Clone' is unavailable ») ; `ResourceLibrary` est aussi indisponible dans certains modules | une propriété `[Property] GameObject XxxPrefab` remplie dans le prefab (`{"_type": "gameobject", "prefab": "…"}`), puis `XxxPrefab.Clone( transform )` |
| littéral entier passé à un paramètre `float` d'un RPC (`CapFx.BroadcastGlow( pos, c, 4, 0.4f )`) ou d'une méthode générique ou surchargée, ex. `MathX.Lerp( 57, 34, t )`, `MathF.Max( 0, x )` (« Cannot read System.Int32 as System.Single » à l'exécution) | écrire `57f`, `0f` |
| `SignalSource` | `[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true )] public SignalOutput X { get; set; } = new();` (voir `Bombs.csx`) |
| `[SignalInput( Title = "X" )]` (warning seulement, mais le composant ne compile pas : prefab en MissingComponent) | `[SignalInput( Id = nameof( M ) ), Title( "X" )]` |
| `GameObject.DestroyAsync( s )` | un `TimeSince` puis `Destroy()` dans `OnUpdate` |
| `new( … )` à type cible pour un `IPressable.Tooltip?` (« Construct '.ctor' is unavailable on Null » à l'exécution, quand un joueur regarde l'objet) | `new IPressable.Tooltip( … )` |
| propriété statique en lecture seule calculée (`=> _x ??= …`) lue depuis un autre fichier (« GetMember … is unavailable » à l'exécution) | une méthode statique (`CapFx.GlowSprite()`) |

Pièges de l'API (compilent, mais ne font pas ce qu'on croit) :

- `SpriteRenderer.Texture` seul ne dessine rien : donner `Sprite = Sprite.FromTexture( texture )`.
- Un champ `TimeSince` compte depuis le début de la partie, pas depuis la création : le mettre à `0` au spawn
  (sinon un projectile `if ( _alive > 5 ) Destroy()` disparaît dès sa première frame).
- Une échelle négative sur un modèle le retourne à l'envers (faces arrière) : pas de miroir par `Scale`.
- L'icône du menu de spawn est un rendu du prefab, mis en cache : après avoir changé le modèle d'une entité,
  lancer `tools/rebuild_spawn_icons.cs` (voir son en-tête).

Ce qui **marche** : lambdas et LINQ, `out`, motifs `is T x`, classes imbriquées, champs `static readonly`, implémentation explicite d'interfaces de l'hôte aux méthodes ordinaires (`IPressable`, `ITriggerListener`, `IPlayerControllable`, `Local.IPlayerEvents.OnCameraPostSetup(CameraComponent)`).

La logique pure (sans moteur) se teste dans `tools/selftest` : ajouter des `Check(...)` à `Program.cs`, puis `dotnet run --project tools/selftest`.

## Règles d'écriture

- **Traduire le comportement du Lua, pas ses mécanismes.** Lire le fichier Lua d'origine et le citer en tête du `.csx` (chemin dans `reference/cap_lua`). Indiquer ce qui est porté et ce qui ne l'est pas.
- **Réseau :** l'hôte décide. État en `[Sync( SyncFlags.FromHost )]`. Une action demandée par un client passe par une méthode `[Rpc.Host]`, sur le modèle de `Stargate.Dial` / `RequestDial`. Un objet n'est déplacé que par sa machine propriétaire (`if ( go.IsProxy ) return;`).
- **Visuels construits en code :** les enfants sont créés en local sur chaque machine avec `NetworkMode.Never`, et pilotés par l'état synchronisé (voir `StargateVisuals.csx`).
- **Wire, Expression 2 et Starfall :** les entrées et sorties wire de CAP deviennent des **Signals** natifs de Sandbox : `[SignalInput]` sur une méthode, et `SignalOutput` avec `[SignalOutput.Bool/Analog]` qu'on émet dans `OnFixedUpdate` côté hôte. Voir `Stargate.csx` et `...\sandbox\docs\pips.md`. Les bibliothèques E2/Starfall ne seront pas portées tant que ces addons n'existent pas sur s&box.
- **Interactions :** `Component.IPressable` pour le « Use » de GMod. Les réglages modifiables en jeu utilisent `[Property, ClientEditable]`, qui les affiche dans le menu C (Pips).
- **Énergie :** pas de dépendance à l'énergie tant que `cap/power/` n'existe pas. Les appareils fonctionnent sans énergie.
- **Assets manquants :** les formes provisoires utilisent `models/dev/box.vmdl` et `models/dev/sphere.vmdl`, avec un commentaire `// ponytail: placeholder ...`. Quand le modèle converti existe, on le pose sur le prefab.
- Code en anglais (noms et commentaires), documentation en français.

## Licence

CAP est sous licence CC BY-NC-SA 4.0 (`reference/cap_lua/LICENSE.md`), et le code des portes est d'origine GPL (aVoN). On garde l'attribution (en tête de fichier : le chemin du Lua porté) et la même licence. Aucun usage commercial.

## Git

Une branche par session (worktree). Faire des commits petits, chacun avec `dotnet build tools/typecheck` au vert. Ne jamais pousser ni fusionner : c'est la session principale qui fusionne.
