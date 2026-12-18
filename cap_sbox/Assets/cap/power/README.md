# Énergie (`cap/power/`)

Dans CAP, l'énergie passe par Resource Distribution / Life Support (`StarGate.WireRD`) : les sources versent de l'« energy » dans un réseau, et les appareils y puisent. s&box n'a ni l'un ni l'autre. Ce dossier les remplace par un système minimal.

## Le modèle

- **Une source** dérive de `EnergySource` (`EnergySource.csx`). Elle garde son énergie dans `Stored` / `Capacity` (en `double`, synchronisés depuis l'hôte). Elle expose les Signals `Active`, `Percent` et `Energy`, et peut se brancher par fil sur un appareil (le composant entier est une sortie Signal).
- **Un appareil** puise avec `Energy.TryDraw( this, quantité )`. C'est du tout ou rien, et seulement sur l'hôte. Il puise :
  1. dans la source **câblée** sur lui, s'il implémente `IEnergyConsumer` et qu'un fil est branché ;
  2. sinon, dans toutes les sources **à moins de 1000 unités** (`Energy.DefaultRange`), la plus proche en premier.
- **Sans aucune source à portée, `TryDraw` renvoie `true`** (une source éteinte ou vide compte comme présente : elle bloque l'appareil au lieu de le rendre gratuit) : l'appareil marche gratuitement, comme CAP sans RD (et comme le veut `docs/CONVENTIONS.md`). Si des sources sont là mais ne suffisent pas, rien n'est pris et `TryDraw` renvoie `false`.
- Une unité d'énergie commune à tout le monde. Ordres de grandeur (valeurs de CAP) : ZPM 88 000 000, générateur Mk1 240 000, Mk2 12 500 000, bouteille 30 000, trou noir infini.

## Brancher un appareil (pour les autres sessions)

```csharp
public class MyShield : Component, IEnergyConsumer
{
	// Optionnel : permet de câbler une source dans le menu C (Pips). Sans fil, les sources proches servent.
	[Property, SignalInput, Title( "Power" )] public EnergySource Power { get; set; }

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost || !Active ) return;
		// Coût continu : par seconde × Time.Delta. Coût ponctuel : la quantité directement.
		if ( !Energy.TryDraw( this, 500 * Time.Delta ) ) Active = false; // plus d'énergie
	}
}
```

- `Energy.AvailableFor( this )` donne l'énergie disponible (par exemple pour griser un bouton).
- `Energy.SourcesFor( this )` donne la liste des sources utilisées.
- Exemple réel : `cap/rings/AsgardTransporter.csx` (coût `distance / 5 × nombre d'objets`, comme dans CAP).
- La porte des étoiles (`cap/stargate/`) ne consomme **pas** encore d'énergie (choix volontaire, à faire plus tard dans un commit séparé).

## Les entités

| Fichier | CAP | Notes |
|---|---|---|
| `Zpm.csx` | `zpm_mk3`, `tampered_zpm` | Le ZPM trafiqué explose 60 s après avoir commencé à fournir, ou sous 10 %. |
| `ZpmHub.csx` | `zpmhub`, `sgc_zpm_hub`, `asuran_zpm_hub` | 3 emplacements : approcher un ZPM d'un emplacement libre l'y fixe. Use = glisser dedans/dehors. Entrée `Eject`. |
| `Naquadah.csx` | `naquadah_generator`, `naq_gen_mk2`, `naquadah_bottle` | Générateurs : Use ou Signal pour allumer. Le Mk2 surchauffe s'il fournit en continu (~55 s), puis explose 5 s plus tard. Bouteille et générateurs explosent quand on les détruit. |
| `BlackHolePower.csx` | `black_hole_power` | Source infinie qui attire et avale les objets physiques. |
| `EnergyRules.csx` | — | Règles sans moteur (capacités, répartition, surchauffe), testées dans `tools/selftest`. |

## Pas porté

- Le débit des générateurs (CAP remplit un tampon réseau à `Generate × multiplicateur` par seconde) : ici un générateur est une réserve qui ne fournit que s'il est allumé.
- Les sons, animations, étincelles, textes en surimpression, et les vrais modèles (formes provisoires `models/dev/`).
- Les explosions « nucléaires » de CAP (`gate_nuke`, `sat_blast_wave`) : remplacées par une grosse `Explosion.Spawn` du jeu Sandbox.
