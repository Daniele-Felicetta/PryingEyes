---
title: The knife
kind: system
mode: both
summary: The knife, called Misericordia, is the G key: a close-range stab that deals 120 damage and pays 130 points for a kill; the silent takedown from behind went with the removed candle cycle.
image: img/systems/knife.webp
caption: The knife, on a card.
sources: docs/game/tower.md, docs/game/the-desert.md, unity/PryingEyes/Assets/_PryingEyes/Scripts/Knife.cs, unity/PryingEyes/Assets/_PryingEyes/Scripts/Proc/Drops.cs, unity/PryingEyes/Assets/_PryingEyes/Rules/Score/Punti.cs
---

# The knife

![Card: the knife, a close-range hit with the G key](../img/systems/knife.webp)

The knife is `G` (KNIFE on the touch controls). The game calls it MISERICORDIA: it is always in your pocket and does not replace your weapon.

## What it does

- **Stab.** A slash or a stab at close range deals 120 damage, with a reach of 1.75 m. In the candle cycle it was loud (heard about 9 m away); in the wave cycle every enemy already hunts you, so there is nobody left to hear it.
- **Takedown.** In the candle cycle, behind a monk or an abbot who was walking and had not seen you, the prompt *PRESA ALLE SPALLE* appeared. The takedown was silent, killed outright, even an abbot, and was not a sighting. It went with the cycle, on 27 November 2026.
- **Points.** Any knife kill pays 130 points, against 60 for a plain kill (`Punti.cs`).
- **Power-ups.** A knife kill doubles the chance of a power-up drop, on a base chance of 4.5% per kill (`Drops.cs`).
- **Perk.** [Sete di sangue](../perks/sete-di-sangue.md) heals 25 health per knife kill (and 40 per takedown in the candle cycle).
- **Medal.** Three knife kills within five seconds give the Lama santa [medal](medals.md) (+60).

## Standard and desert

- **Standard.** The stab works in the wave cycle, the only one left. The takedown was a candle-cycle feature; the knife is now only a close-range hit.
- **Desert.** The knife works on foot, as a stab only: the desert has no stealth, so it has no takedown. On the bike the knife, the equipment, the mine and the magic are off until you get off.

## Related

- [Stealth](stealth.md): the removed rules that made the takedown possible.
- [Medals](medals.md): Lama santa counts knife kills.
- [The moto](../vehicles/moto.md): the bike, where the knife is off.
- [Points and oboli](points-and-oboli.md): the points table.
