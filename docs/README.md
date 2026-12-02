# Documentation

The map of every page. The [project README](../README.md) says what the game is and how to run it; this index says where the details live.
Pages are grouped by who needs them: what the game is (`game/`), how it is built, verified and shipped (`engineering/`), and how it got here
(`history/`). The co-op design has its own folder (`multiplayer/`).

## Start here

| If you want to... | Read |
| --- | --- |
| browse the game and the project as a wiki: a card for every entity, a concept map, a static site | [The wiki](../wiki/README.md); its static site opens from `wiki/site/index.html` with no server |
| understand the game | [The cathedral and the catacombs](game/cathedral-and-catacombs.md), [The Tower](game/tower.md) (the levels), then [Weapons](game/weapons.md); [The desert](game/the-desert.md) for the second way to play (with [the flying island](game/flying-island.md), its cathedral) and [Track racing](game/track-mode.md) for the third; [Characters, levels and saves](game/saves-and-characters.md) for who plays and what is kept |
| build it, ship a change, understand CI | [Building, shipping and CI](engineering/building-and-shipping.md) |
| know what is verified and how to run each check | [Testing and verification](engineering/testing.md) |
| reuse the production suite for another project | [Production suite](engineering/suite-architecture.md) |
| add something to a save without breaking old saves | [Save system](engineering/save-system.md) |
| continue the work that makes the game modular, reusable and easy for AI agents | [Modular architecture: roadmap](engineering/modular-roadmap.md), which links the audit, the target, the tools and the tasks |
| see what changed and why | [Quality audit](history/quality-audit.md), [Survival redesign](history/zombies-redesign.md), [Earlier versions](history/legacy-versions.md) |

## The game (`game/`)

| Page | What it covers |
| --- | --- |
| [cathedral-and-catacombs.md](game/cathedral-and-catacombs.md) | The two zones: the cathedral to rebuild (works, market, blessings) and the catacombs below (branches, bosses, resources, satchel, extraction, death and remains, oboli). |
| [the-desert.md](game/the-desert.md) | The second way to play, chosen in the menu: an open, procedural desert with a day and night sky, buildings and towers made of the rooms of the floors, catacombs, bosses on the last floor, the cathedral as the base (armoury at twice the price, perk books and consecration as works), co-op, minimap and the way home, the motorbike, what is found where, how the world, the sand, the navmesh and the places are made, the decisions left to the developer, the checks. |
| [flying-island.md](game/flying-island.md) | The cathedral of the desert as a flying island, 170 m over the sand: it moves only when hired men pull it with ropes from the ground (each man costs points and materials; none at the start), the bell and its board, the lever, the rope that always reaches the ground and is ridden like the grappling hook, the hangar and the runway for the bikes and the plane, the lift that takes a vehicle down and up and the slide that is the way down for a bike or a person, the numbers, the decisions that were left to the developer, the code and what is verified. |
| [track-mode.md](game/track-mode.md) | The third way to play, chosen in the menu: a motorcycle race on a circuit drawn from a seed, with a physics model that leans, slides, wheelies and falls, a garage of nine bikes with a showroom, twelve named circuits with ghosts and records, computer riders on a racing line, a green, yellow and red driving line on the road with a braking sign on the dashboard, rider aids, nine licence tests, a championship of three cups, an optional career with money (bikes to buy and tune, prizes for races, medals and cups), a television replay, a map with a dot per rider and co-op for up to four people (the host's race, poses at twenty a second, the host's word on the results), how it is checked (the rules lab, the in-game tests, two processes) and what is not verified. |
| [saves-and-characters.md](game/saves-and-characters.md) | The characters a player makes and chooses (name, look, levels, counters, one cathedral each), how they are chosen in split screen and online, the expedition that can be suspended and resumed, old saves that are upgraded, the test profile, the checks. |
| [tower.md](game/tower.md) | The Tower: procedural floors and themes, the wave cycle (default) and the candle cycle (legacy), points, perks, shops, shrines, power-ups, themed enemies, controls, code map. The floors are now the levels of the catacombs. |
| [weapons.md](game/weapons.md) | The 28 weapons in 5 grades, per-weapon numbers, gunplay, sights, and the Blender to Unity pipeline. |
| [guardaroba.md](game/guardaroba.md) | The fourth theme (wardrobes, vampires, scissors, lava): its 17 new props, materials, how to make and photograph them again, how they reach the game (the kit saved in `Torre.unity`), where the rooms place them, traps and what is verified. |
| [textures.md](game/textures.md) | The wall, column and floor textures redone on 17 November 2026: the two checkerboard marble floors that alternate room by room, the stone column mesh, the luminance kept, how to make them again and check them. |
| [props-phase5.md](game/props-phase5.md) | Sixteen hotel and church props rebuilt in detail (chair, table, wardrobe, desk, shelf, pew, sarcophagus, hooded statue, range cooker, floor lamp, altar, font, choir stall and more): what each is, the modelling tools, the three levels of detail and how Unity groups them, how to make them again and what is verified. |
| [asset-audit.md](game/asset-audit.md) | Follow-up to the November asset audit, including the missing room-kit models, prop and material changes, before and after geometry counts, and decisions about replacements and variants. |
| [medusa.md](game/medusa.md) | The flying jellyfish: the Blender model (66,000 triangles, 240 bones), its textures, the code that animates it, the effects of its attack, how to make it again and what is checked. |
| [horde-variants.md](game/horde-variants.md) | The plague bearer, flagellant, statue and cardinal; blood. |
| [gunmen.md](game/gunmen.md) | The people who shoot: sand raiders and soldiers in powered suits in the desert (guards and patrols) and in the waves, the snipers of the towers (warning, range, how to dodge them), their weapons, models, co-op and checks. |
| [equipment-and-trials.md](game/equipment-and-trials.md) | Holy water and the music box, the trial of each wave, the glass eyes, the reliquary mine. |
| [door-traps.md](game/door-traps.md) | Fire and lightning levers on bought doorways. |
| [barrels-and-rising.md](game/barrels-and-rising.md) | Holy oil barrels, and enemies rising from the floor. |
| [chandeliers.md](game/chandeliers.md) | Chandeliers that fall when shot, and breakable lamps. |
| [power.md](game/power.md) | Floor power: emergency lights, the switchboard and its lever. |
| [map.md](game/map.md) | The map: a hand-inked dossier (minimap and big sheet), what each mark means, how a floor is revealed, the painter and its lab, the checks. |
| [cathedrals-and-annexes.md](game/cathedrals-and-annexes.md) | Cathedral halls and annexes of the survival layout. |
| [arms-and-magic.md](game/arms-and-magic.md) | The biomechanical arms and articulated left hand, the spells and weapon seals of the second hand, the secret book room and its two 19-node grimoires. |
| [characters.md](game/characters.md) | The four survivors (Custode, Dottoressa, Reporter, Cacciatrice): who is who, how the code animates them (legs, gait, weapon in hand, fingers), how Blender makes them and how to make one more, where they show (co-op partners, split screen, your own body). |
| [third-person.md](game/third-person.md) | The third-person view (setting *Prospettiva*): the camera behind the shoulder, why shots still land on the crosshair, how it is rendered, its check and what is not verified. |
| [feel-and-reflections.md](game/feel-and-reflections.md) | Room reflections, scoreboard, inspection, ragdolls, vaulting, hit reactions, light shafts, empty magazines, medals, adaptive music, surface impacts. |
| [hud.md](game/hud.md) | The HUD: what is always on screen (the health medallion, the ammunition and weapon, the points, where you are) and what comes only when it matters, what was taken away on 30 November 2026, the safe frame of wide screens, the corner shades that follow the sun in the desert, how the pictures are painted in code and `HudReview`, the editor check that photographs it. |
| [display-and-menu.md](game/display-and-menu.md) | The hotel-register main menu, the five settings tabs (display, image, audio, controls, game), the guide, the tips and the pause screen. |
| [menu-music.md](game/menu-music.md) | The main-menu theme (a generated waltz for music box and organ) and the menu tones: how they are made, when they play, their loudness, what was measured and what was not listened to. |
| [controller.md](game/controller.md) | The XInput controller: how the game finds it, the mapping, menu navigation with it, the on-screen hints, the checks and what is not verified. |
| [multiplayer/README.md](multiplayer/README.md) | Online co-op for up to four players: how it plays, the protocol, the tests, the limits (Italian). |
| [multiplayer/split-screen.md](multiplayer/split-screen.md) | Split screen on one PC for two to four players, in one game, in one window or over several monitors: layout, controllers, what is shared, how it works, the checks and what is not verified. |

## Engineering (`engineering/`)

| Page | What it covers |
| --- | --- |
| [building-and-shipping.md](engineering/building-and-shipping.md) | Build methods, the `Builds/` layout, `tools/ship.ps1`, the gate and the CI workflow, branches, other platforms, releases. |
| [testing.md](engineering/testing.md) | Every verification: the hermetic checks, the Unity acceptance checks, the in-game headless tests, navigation, co-op, the performance probe. |
| [suite-architecture.md](engineering/suite-architecture.md) | The reusable production suite: layers, the boundary guard, how a second project plugs in. |
| [save-system.md](engineering/save-system.md) | The save library and the rules for saves: the files on disk, what happens when one is read (nine states), how to change what a save contains without breaking old ones (the recipe and the version history), how it is checked. |
| [production-studio.md](engineering/production-studio.md) | The content pipeline: one source for weapon data, furnished rooms, the weapon-state module, the persistent queue, the evidence gallery. |
| [city-prototype.md](engineering/city-prototype.md) | The station district: the first project built on the suite beyond the hotel, its labs and verified results (Italian). |
| [startup-time.md](engineering/startup-time.md) | How long the player takes to show its menu, what held it up (sounds computed on the main thread), the background threads and the startup gate that fix it, how to read the `avvio:` lines of a `Player.log`. |
| [track-models.md](engineering/track-models.md) | The rider and the bikes of the track mode drawn in Blender: the generators, the export, how Unity imports them (axes, the postprocessor), the parts and roles that become nodes and materials, the bodywork tables, the skinned limbs and their pose, the checks and the traps found. |
| [trailer.md](engineering/trailer.md) | How the trailer is recorded from the game itself and edited, and how to make it again. |
| [modular-roadmap.md](engineering/modular-roadmap.md) | The plan that makes the game modular, reusable and easy for AI agents to work on: the order of the work and why, the state of each task, what can run at the same time, how each phase ends, the decisions left to the maintainer. The page to open first. |
| [architecture-audit.md](engineering/architecture-audit.md) | The code as it is at 0.9.4, measured: sizes, assemblies, who depends on whom, the files every change touches, the tests inside the player, the 271 flags, the engine-free code, the checks nothing runs, the hazards for agents working in parallel (findings F1 to F14), and how to take every number again with `tools/code_census.py`. |
| [modularization.md](engineering/modularization.md) | The target: five boundaries (reusable packages, game rules, gameplay, in-player tests, editor tools), what each may depend on and what fails when it is crossed, one decision for every central list, the rules for new code, and what is deliberately not done. |
| [package-extraction.md](engineering/package-extraction.md) | Which code can become a reusable Unity package and when: the ladder from gameplay to package, the packages the game does not use yet, the inventory of candidates with the event that triggers each, the recipes. |
| [agent-tooling.md](engineering/agent-tooling.md) | The command line and the data formats for AI agents: one entry point, the list of suites, the manifest of the in-player tests, results as data, the compile check, the state of a checkout, worktrees, hazards declared and enforced. A design, with what exists marked. |
| [modular-tasks.md](engineering/modular-tasks.md) | The 23 tasks of the plan, each with its reason, steps, acceptance criteria and verification, written to be carried out by an agent alone, and the rules for carrying one out. |
| [plan-method.md](engineering/plan-method.md) | How the plan is run when tasks go side by side: the roles (maintainer, lead, task session), the cycle, what a brief holds and how a report is checked, the order of merges, when to stop and ask, and what the first wave showed. |

The reusable C# packages have their own READMEs:
[layout](../unity/PryingEyes/Packages/com.pryingeyes.layout/README.md),
[weapons](../unity/PryingEyes/Packages/com.pryingeyes.weapons/README.md),
[survival](../unity/PryingEyes/Packages/com.pryingeyes.survival/README.md),
[economy](../unity/PryingEyes/Packages/com.pryingeyes.economy/README.md),
[saves](../unity/PryingEyes/Packages/com.pryingeyes.saves/README.md),
[racing](../unity/PryingEyes/Packages/com.pryingeyes.racing/README.md).

## History (`history/`)

| Page | What it covers |
| --- | --- |
| [legacy-versions.md](history/legacy-versions.md) | The earlier versions: the Three.js prototype, the Unreal Engine 5 prototypes and the first Unity hall, and how to read the code that has left the tree. |
| [quality-audit.md](history/quality-audit.md) | The log of the quality passes of 12 to 15 November 2026: what was changed, measured and left open (Italian, long). |
| [zombies-redesign.md](history/zombies-redesign.md) | The record, pass by pass, of the redesign that made the wave cycle the default (Italian). |

The first README of the project was a single Italian page that held much of the above. It was split into these pages and checked against
the code; the last version of that page is in git history (`git show b77eca5:README.md`).

## Conventions

- Pages are written in English. Identifiers, flags, paths and in-game names stay verbatim. Four older pages are still in Italian and are
  marked above.
- A claim that was not checked against the code or by running something says "(not verified)".
- Each page starts with what it is, then how to run it, then how it was verified.
- No machine-specific paths: write paths relative to the repository root.
- When a change alters what a page says, update the page in the same commit.
- A new page is added to this index. `python tools/check_suite.py` fails on a broken link, a page missing from this index and a
  machine-specific path, and `tools/ship.ps1` and the CI gate run it. The wiki has its own checks, which the same command runs: see [the wiki](../wiki/README.md).
