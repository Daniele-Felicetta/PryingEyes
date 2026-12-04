---
title: Broken lamps
kind: hazard
mode: standard
summary: Electric lamps of the standard floors break with one shot; their light leaves the pool, their flicker stops, their bulbs go dark, and in a fight the room really gets darker.
image: img/hazards/broken-lamps.webp
caption: A lamp of the standard floors after a shot, with its light gone.
sources: docs/game/chandeliers.md, docs/game/props-phase5.md, unity/PryingEyes/Assets/_PryingEyes/Scripts/Proc/BreakableLamps.cs, unity/PryingEyes/Assets/_PryingEyes/Scripts/Proc/LampGlow.cs
---

# Broken lamps

![A lamp of the standard floors after a shot, its light gone and its glass shattered](../img/hazards/broken-lamps.webp)

Every electric lamp that is a visible fixture of a standard floor can be broken with one shot. During a fight the lamps go out one after
another, and the room really gets darker.

## What it is

- **Kinds.** Six names are on the list: `Abatjour` (table lamp), `Lampadina` (hanging bulb), `Applique` (electric wall lamp), `arr_lampada`
  (floor lamp, see [the floor lamp](../props/arr-lampada.md)), `Neon` (neon tube) and `AstaScialitica` (surgical lamp).
- **Not breakable.** The candle wall lamps are not electric and do not break.
- **Target.** A small sphere collider on each lamp is the bullet target.

## How it works

- After the floor is built, the code finds the pool lights flagged as electric whose parent has one of those names.
- Breaking a lamp takes its light out of the pool, stops its flicker (`LampFlicker`, `NeonFlicker`), turns off everything that glows on it
  (bulb, shade or tube), plays a procedural pop with glass shards (`SoundGen.BulbPop`) and throws sparks.
- In co-op a guest sends `LampHit`, the host breaks the lamp and sends `LampBroken` to everyone, and late joiners receive the broken ones
  without effects (protocol `pe-coop-25`).

## The glow

Bulbs, shades and tubes show what their light is doing: bright with the power on, faint and amber on emergency power, dark in the dip of a
flicker, off once the lamp is broken (`LampGlow.cs`). This was repaired on 3 December 2026: their materials had lost the shader keyword
that makes them shine (on 8 November 2026), and the swap to unlit materials after a shot missed those of the floor lamp, which are named
differently.

## Verification

`PryingEyes.exe -batchmode -autotest -nofire -noenemies -lamptest [-lampshots] -seed 1000 -floor 1` runs eighteen checks on the lamps: their
materials shine, they exist, none is a candle and each has something that glows, they glow faintly without power and fully with it, a lit
one is hit by a real bullet, its light leaves the pool, the target disappears and nothing on it glows, a second shot does nothing, and with
every lamp broken none glows. The church floor of seed 1000 has five (four wall lamps and a hanging bulb); the hotel floors have more.

## Standard and desert

The lamps break on the standard floors, once they are built. No desert script calls the breaking code, so the desert pages do not document
shot lamps. The desert's lamps come from the same room kits and glow in the same way.

## Related

- [Falling chandeliers](chandeliers.md): the other electric light that a shot can bring down.
- [The floor lamp](../props/arr-lampada.md): the prop that a shot can break, with its shade and bulb.
- [Floor power](../systems/floor-power.md): without power the lamps glow faintly.
- [Holy-oil barrels](holy-oil-barrels.md): the other shootable hazard of the same rooms.
