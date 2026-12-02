---
title: Stealth
kind: system
mode: standard
summary: Stealth was the rule set of the removed candle cycle, where enemies noticed you by light and noise; no cycle of the game has it now, and what is left under its name is the torch, the ping and the exit arrow.
image: img/systems/stealth.webp
caption: What stealth was and what is left of it, on a card.
sources: docs/game/tower.md, docs/game/the-desert.md, unity/PryingEyes/Assets/_PryingEyes/Scripts/Stealth/Stealth.cs, unity/PryingEyes/Assets/_PryingEyes/Scripts/Stealth/Torch.cs, unity/PryingEyes/Assets/_PryingEyes/Scripts/Stealth/Guide.cs
---

# Stealth

![Card: stealth, what the removed candle cycle had and what is left of it](../img/systems/stealth.webp)

Stealth was the rule set of the first cycle of the tower, the candle cycle, in which you lit the candles of each floor without being noticed. That cycle was removed in December 2026, and with it went the alert, the detection tied to light and noise, the ghost bonus and the takedown from behind. No cycle of the game has stealth now: in the waves the enemies come for you from the moment they are born, and in the desert the walkers rest until you come within 30 metres or hit them, and then hunt.

## What it was

- **Patrols.** Monks, abbots and eyes patrolled, investigated noises and searched the last point where they had seen you. A sign of eyes above the head showed suspicion, search or hunt.
- **Light.** The lights dimmed as you went down. In the dark and crouched you were harder to notice, and the torch raised the distance from which you were seen.
- **Rounds.** Lighting a candle dropped shutters over the exits of its zone and started a round, calm if no priest knew about you and on alert if someone was already searching for you.
- **Ghost bonus and takedown.** A bonus for a candle lit unseen, and a silent knife kill from behind a monk or an abbot.

## What is left

- **The torch.** `T` turns it on and `Y` swaps the battery. Close up it dims itself, below 3.4 metres, so the altar and the wall writing do not turn into white blocks.
- **The ping and the arrow.** `V` shows the doors still to buy and the exit lift, and the arrow at the top says whether the lift is open.
- **The name.** The code of these keeps the old folder, `Scripts/Stealth`. The two perks that only mattered for stealth, [Velo](../perks/velo.md) and [Passi di cenere](../perks/passi-di-cenere.md), are still defined, but the libraries of the wave cycle leave them out.

## Standard and desert

- **Standard.** None. The wave cycle has no stealth, and the cycle that had it is gone.
- **Desert.** None. The desert runs with stealth switched off, and the first playtest of the desert asked for no stealth mechanics.

## Related

- [The wave cycle](../cycles/wave-cycle.md): the only cycle, where the enemies come for you.
- [The knife](knife.md): the stab, which is all that is left of the knife's two strikes.
- [The monk](../enemies/monk.md) and [The abbot](../enemies/abbot.md): the enemies that used to patrol.
