# Carter Addon Pack for s&box

A port of **CAP** (the [Stargate Carter Addon Pack](https://github.com/RafaelDeJongh/cap) for Garry's Mod) to
[s&box](https://sbox.game), as an addon for its Sandbox game mode.

![The SG-1 gate in game](docs/sg1_gate_ingame.png)

**Original addon: https://github.com/RafaelDeJongh/cap**

This is an unofficial port, not made or endorsed by the CAP team, published
[with AlexALX's agreement](https://github.com/RafaelDeJongh/cap/issues/143). Stargate is a trademark of MGM.

## Credits

All credit for the original addon, its models, textures and sounds goes to the CAP team: AlexALX, Locutus_1, Orrila,
Rafaël De Jongh, Assassin21, Iziraider, Llapp, Madman07 and RononDex; to aVoN, whose code it all began with; and to
everyone else in CAP's own list, [CREDITS.md](reference/cap_lua/CREDITS.md). miriam, in that list, now goes by
[Polypheides](https://github.com/RafaelDeJongh/cap/issues/139).

## What is in it

- **Stargates**: SG-1, Movie, Infinity, Atlantis, Universe, Tollan, Orlin and the Supergate, with their DHDs, irises,
  slow and fast dialling, address book, travel for people, NPCs, props, ships and shots.
- **Rings, transporters**: Ancient, Goa'uld and Ori rings, Atlantis transporter, Asgard transporter.
- **Ships**: Puddle Jumper, F-302, Death Glider, Gate Glider, Wraith Dart, Tel'tak, Destiny shuttle, Daedalus.
- **Weapons**: 28 hand weapons and gadgets (zat, staff, P90, hand device, GDO, Sodan cloak...).
- **NPCs**: Wraith, Prior, Goa'uld and a friendly SG soldier, with CAP's bodies and weapons. Sandbox's NPCs can carry them too.
- **Devices**: shields, cloaks, drones and control chair, turrets, satellites, Dakara, bombs, ZPMs, naquadah
  generators, SGC computers, Kino and MALP, obelisks, ramps, doors.
- **Tools** for the tool gun (one of them, Stargate Keys, changes the keys of every ship), and wire-like inputs and outputs through Sandbox's own Signals (in place of Wiremod).

What was left out is listed in [ETAT.md](cap_sbox/Assets/cap/devices/ETAT.md) (in French) and at the top of each
script.

## Try it

1. Install s&box from Steam, with its editor, and the Sandbox game.
2. Clone the `sbox` branch (about 1.5 GB of sources):
   `git clone -b sbox --single-branch https://github.com/StriikzLeLama/cap-sbox`
3. Open `cap_sbox/cap.sbproj` in the s&box editor. The first opening compiles every model and texture: it takes a while.
4. Press Play. The entities are in the spawn menu, category "Stargate".

It has been tested in the editor, alone and with a second player on the same machine (gates, rings, a ship, weapons, tools,
menus). **It has not been played over the internet yet.**

## Found a bug?

This is a beta. Open an issue: **https://github.com/StriikzLeLama/cap-sbox/issues**, or leave a comment on the Workshop page.
Please don't send this port's bugs to the CAP team: their repository is for the Garry's Mod addon.

What helps: the name of the object or weapon, what you did, what happened and what you expected, whether you were alone,
hosting or had joined someone, and a screenshot or the red lines of the console if there are any.

## In the repository

The port is on the `sbox` branch. `master` is CAP's original repository, as it was forked.

| Folder | Contents |
|---|---|
| `cap_sbox/` | The addon: scripts (`Assets/cap/`), converted models, materials, sounds, shaders |
| `reference/cap_lua/` | CAP's original Lua code, which the scripts are written from |
| `tools/` | Asset converter, prefab generators, checks |
| `docs/` | How the code is written (`CONVENTIONS.md`), how to publish (`PUBLIER.md`), audit, asset list, in French |

The converter reads CAP's original resources from `reference/cap_resources/`, which isn't in the repository
(2 GB; from [cap_resources](https://github.com/RafaelDeJongh/cap_resources)). Only needed to convert assets again.

Before a commit: `dotnet build tools/typecheck`, `python -I tools/scriptlint.py`, `dotnet run --project tools/selftest`.
Set `SboxDir` (typecheck), `SBOX_LOG` and `SBOX_CLI` (`tools/scriptcheck.sh`) if s&box is installed elsewhere.

## Licence

[CC BY-NC-SA 4.0](LICENSE.md), like CAP: **no commercial use**, credit required, same licence for what is built on it.
