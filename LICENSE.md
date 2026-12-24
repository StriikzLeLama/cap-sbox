# Licence

This port is an adaptation of the Stargate Carter Addon Pack (CAP) and is distributed under CAP's own licence, the
[Creative Commons Attribution-NonCommercial-ShareAlike 4.0 International License](https://creativecommons.org/licenses/by-nc-sa/4.0/).

- **Attribution.** Original work: the CAP team, https://github.com/RafaelDeJongh/cap and
  https://github.com/RafaelDeJongh/cap_resources. The authors are listed in
  [reference/cap_lua/CREDITS.md](reference/cap_lua/CREDITS.md); their licence notice is in
  [reference/cap_lua/LICENSE.md](reference/cap_lua/LICENSE.md).
- **Changes.** The Lua code has been rewritten in C# for s&box (each script names the Lua files it comes from). The
  models, textures and sounds have been converted to s&box's formats, with roughness, metalness, some normal maps and
  the collisions generated from them. The four NPC bodies have been refitted to s&box's human skeleton, and the few
  materials CAP takes from other games are replaced by CAP's own.
- **NonCommercial.** Neither the original material nor this port may be used for commercial purposes.
- **ShareAlike.** Anything built on this must be distributed under the same licence.

Parts of CAP's Lua code (gates, DHDs, energy pulses and others, by aVoN and later authors) carry a notice of the GNU
General Public License, version 3 or later, in their own files. Those notices are kept in `reference/cap_lua/`, and
the scripts ported from these files are also derived from that code: https://www.gnu.org/licenses/gpl-3.0.html

The CAP team asks anyone who wants to publish a modified version to contact them first. AlexALX, who looks after their
repository, agreed to this port on 24 December 2026, provided that it gives proper credits and links to the original
repository: https://github.com/RafaelDeJongh/cap/issues/143. Anyone who builds on this port should ask them as well.

Stargate and its names, logos and designs belong to Metro-Goldwyn-Mayer Studios Inc. This is a fan project.
