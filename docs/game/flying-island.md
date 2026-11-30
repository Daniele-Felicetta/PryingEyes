# The flying island

Request of 29 November 2026, for [the desert](the-desert.md): the cathedral is a giant flying island. It moves forward only if men pull it with ropes from the ground; every man
costs materials and points, and nobody is there at the start. The island hangs far higher than the towers, and the way back up from the sand is a rope that is always attached and always
reaches the ground.

This page says how it plays, what is decided, the code and how to check it. Everything the request did not say (how many men, what they cost, how fast the island goes, what the island looks like,
what happens to the garage and to the dungeons) was left to the developer: the list of decisions is below, so that each one can be changed.

## How it plays

1. **The start.** You wake on the churchyard of the cathedral, at 07:00, as always, but the cathedral stands on a rock that hangs **208 m over the sand**: the tallest tower is 76 m, the tallest butte 95 m,
   and the point of the rock is 134 m over the flat sand at the start and always more than 20 m over everything along the whole way. Nobody pulls it: **the island does not move** until the first man is hired.
   There are no stairs: the plinth and the twelve steps of the cathedral on the sand are not built (they come back with `-noisola`, and in co-op over the network, see below).
2. **The bell** (a timber gallows on the forecourt, F) **hires a man.** The first one costs 400 points and 6 wood and 4 iron; each one after that costs more. The bell says the price and the speed
   that the next man gives. A hired man walks out ahead of the island, on the sand, and pulls it with **his own rope**, tied to a cleat on the south edge of the rock (twelve cleats, six on each side of the climbing rope).
   Far away he is a plain figure; within 130 m of a player he is a real survivor's body (`SurvivorBody`) that walks at the island's speed. He cannot be hurt and he does not block anybody: it is a sight, not a fight.
3. **The lever** (stone stand with a timber handle, F) **stops the men and lets them go again.** The island slows gently (a man hired is not a jolt) and stays where it is.
4. **The rope.** At the end of a stone **jetty** that leaves the south edge of the plateau, a davit holds a pulley, and from it hangs a rope that **always reaches the ground**: it is let out or taken in as
   the sand under it rises and falls, and over a lake it stops at the water. Press F beside it, on the jetty, to go down; press F beside its end, on the sand, to climb up. W/S (the stick) climb and descend, the run key
   goes faster, **Space lets go** with a small hop (a long fall is a long fall: it kills as everywhere). At the top, with the feet level with the jetty, you step off by yourself; at the bottom, with the feet on the ground, you let go.
   The rope sways a little and trails behind the island when it goes, and the hands stay on it.
5. **The way home.** From the sand, the golden arrow at the top centre points at the foot of the rope (`DesertHome`), and so do the minimap and the Select map; on the island you are home, and the arrow is off.
   The island is a sanctuary: nothing hunts on it and nothing that flies stays over it, and while you are more than 45 m over the ground the desert stops sending wanderers to look for you.

### The men, what they cost and how fast the island goes

Points are taken from the player's score; materials from the cathedral's store (`Fabbrica.Banca`). From the sixth man a rare resource is asked as well, in turn blood, embers and hearts.

| Men | Points | Wood | Iron | Rare | Speed (m/s) | One km takes |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | 400 | 6 | 4 | - | 0.5 | 33 min |
| 2 | 600 | 8 | 6 | - | 1.0 | 17 min |
| 3 | 800 | 10 | 8 | - | 1.5 | 11 min |
| 4 | 1,000 | 12 | 10 | - | 2.0 | 8 min |
| 5 | 1,200 | 14 | 12 | - | 2.3 | 7 min |
| 6 | 1,400 | 16 | 14 | 1 blood | 2.6 | 6 min |
| 7 | 1,600 | 18 | 16 | 1 embers | 2.9 | 6 min |
| 8 | 1,800 | 20 | 18 | 1 hearts | 3.2 | 5 min |
| 9 | 2,000 | 22 | 20 | 2 blood | 3.5 | 5 min |
| 10 | 2,200 | 24 | 22 | 2 embers | 3.8 | 4 min |
| 11 | 2,400 | 26 | 24 | 2 hearts | 4.1 | 4 min |
| 12 | 2,600 | 28 | 26 | 3 blood | 4.4 | 4 min |

All twelve men cost 18,000 points, 204 wood, 180 iron and 12 rare resources. Twelve men go at 4.4 m/s, slower than a sprint (5.9 m/s), so that a walker always catches up with the end of the rope.
The speed follows the number of men with an acceleration of 0.18 m/s2 (and a braking of 0.27): it takes 24 s to go from a stop to the top speed. The island goes due south, the way the churchyard faces, in a straight line, and
stops after 17 km (the world has a radius of 18 km).

## Decisions that were left to the developer

Said here so they can be changed. Each number is a constant of `Rules/Desert/DesertIsland.cs`.

- **208 m high, 74 m of rock under the plateau.** The request said "much higher than the towers". The tallest tower is 76 m; the rock must clear it, and the tallest dune (33 m) and the roof banners, along the whole straight path, for the seeds that the lab checks.
- **The island goes in a straight line, south.** A path that bends would have meant a steering wheel; the request said only "forward". The men's lines bend round the places on the sand (`DesertIsland.Shift`), the island does not.
- **The speed per man (0.5 m/s each for the first four, then 0.3)** is a guess at what feels slow with one man and quick with all of them. **The price (400 points + 200 per man; wood 6 + 2 and iron 4 + 2 per man; a rare resource from the sixth man)** too.
  The tower and catacomb loot gives wood and iron, and the points come from killing: the first four men are within reach of a first hour, the last six are a long game.
- **Men are scenery.** They cannot be shot at, hurt or blocked; they only walk. Making the men a target (so that enemies cut the rope) is the obvious next step and would be a game of its own.
- **The cathedral is built at the origin, as always, and then carried up** (`DesertIslandBody.Dock`). All the cathedral's code works in plan coordinates (the plan's x and z are the world's), and rewriting it for a moving frame would have
  touched hundreds of lines. So the island's frame is the plan's, the world is the island's position plus the plan, and anything that has to place something in plan coordinates later (the Library that renews itself) brings the cathedral back to the origin for the length of one call and puts it up again.
- **A work built in the cathedral rebuilds it** (as always), and **while it is rebuilt the island waits** and the player keeps their place on it. The rock does not go: the deck is never missing under the player's feet.
  In split screen the rebuild is for every seat: each one is put back where it was (the bounds of the cathedral are in the island's frame, `FloorInstance.frame`, so a seat on the sand below is not inside them and is not touched), and a work built by any seat stands for all
  (`Fabbrica.InPiedi`, in [cathedral-and-catacombs.md](cathedral-and-catacombs.md)).
- **The garage and the bikes stay on the sand**, at the foot of the island's starting place: they cannot go up a rope. After the island has moved, the bikes are where they were; a player reborn on the island finds them there, as the bikes of a dead player went back to their bays already. A bike that follows the island is the obvious next step.
- **A dungeon puts the island away** with its men (`Suspend`) as it puts the sand away, and it is back, where it was, when you come out. A death anywhere brings you back to the churchyard of the island, wherever the island is now.
- **Co-op over the network keeps the old cathedral on the sand** (and so does `-noisola`): the island moves, and its position, its men and the players on it would have to be sent over the wire and kept in step; that is a task of its own. Split screen on one PC has the island.
- **The legacy.** Every phase of `DesertTest` written before the island expects the cathedral on the sand and runs with `-noisola` (`tools/player_tests.json` says so); the island has its own phase, `isola`.

## What it looks like

- **The rock** is built from the seed of the world (`DesertIslandGen`): a flat deck with the outline of a rounded rectangle (115 x 138 m), a sheer lip of 5 m under its edge and an underside that narrows to a tip 74 m under the deck, with long tongues
  of rock that hang lower than the bowl round them. It is the same mesh that is seen and walked on. Its colour is baked in the vertices: sandstone under the lip, terracotta in the middle, a dark grey-brown towards the tip, thick layers with thin ones
  inside them, darker hollows, olive moss under the edge of the deck; the shader adds patches a few metres across on top of that.
- **The deck** is slabs of stone round the cathedral and turf and bare earth towards the edge; the top of the jetty is paved in the same way. The twelve cleats are iron bollards with a bar across the top, each with a small roller on the post at the edge.
- **From the ground the island is a dark mass in the sky**: the sun cannot reach what looks down, and the standard fog of the desert (a layer of dust on the ground) would turn it into a pale cut-out. So the island keeps 40% of the low fog and is lit from
  below by the sand (`_FogMul` 0.4, `_Bounce` 0.55): it comes out as warm brown rock with relief, still hazy from far away.
- **The ropes** have a shader of their own (`IslandRope.shader`): a rope is a line, and a lit line is black when one looks towards the sun.
- The photographs of the phase (`-desertonly isola -desertshots`, in `hotel_build/deserto/isola_*.png`) are the way to look at it: the jetty and the rope, the island from far by day and at sunset, from under it, the rope seen from its foot by day and at night,
  the jetty and the cathedral, the gallows and the lever, the bell, the men on the sand, the twelve ropes.

## The code

`unity/PryingEyes/Assets/_PryingEyes/`:

| File | What it does |
| --- | --- |
| `Rules/Desert/DesertIsland.cs`, `DesertIslandGen.cs` | The pure rules, checked by `tools/desertlab` (18 checks): the numbers above, the path, the cost, the places of the ropes and of the men, the climbing rope (length, sway, speed), what the island carries and where it is a sanctuary; the shape of the rock (the deck, the lip and the long tapering body) as plain arrays. |
| `Scripts/Deserto/DesertIslandBody.cs` | The root that moves (a kinematic body with the colliders of the rock, the jetty and, once docked, the whole cathedral), the carrying of every player on it, docking the cathedral, hiring. |
| `Scripts/Deserto/DesertIslandBody.Rock.cs`, `IslandMesh.cs` | The rock (a mesh that is seen and walked on), the jetty, the davit and the twelve cleats; a small mesh builder for what is fixed on it. |
| `Resources/Shaders/DesertProp.shader` | The shader of the things of the desert, with five properties that only the island turns on (their defaults leave every other prop as it was, and the island phase checks it): `_DetailScale` stretches the grain (patches, layers, the distance at which the fine grain fades) so that a cliff of a hundred metres has patches of a few metres; `_Paving` turns the vertex alpha from the wind into the amount of paving, drawn as slabs of 1.8 x 1.2 m in courses that break joint, lighter or darker one from the next, with joints that fade out when they are thinner than a pixel; `_FogFloor` and `_FogMul` say how much of the low fog the island keeps 200 m up; `_Bounce` lights the faces that look down with the light of the sand. |
| `Scripts/Deserto/DesertIslandBody.Rope.cs`, `Resources/Shaders/IslandRope.shader` | The climbing rope: its length that follows the ground, its sway, the points where it is taken and left. The ropes (this one and the men's) are lines, and a lit line comes out black when one looks towards the sun: their shader gives them a colour of their own, darker at night, and the desert's low fog. |
| `Scripts/Deserto/DesertIslandBody.Men.cs` | The men on the sand and their ropes: the plain figure from far, the survivor's body from near. |
| `Scripts/Deserto/DesertIslandBody.Posts.cs` | The bell, the lever and the grip of the rope (`IslandPost`, an `IInteract`). |
| `Scripts/PlayerController.Rope.cs` | The climb as a scripted state of the body, like a mantle: the controller is switched off, the body goes where the hands go, and `CarryBy` moves a player with the island. |

Changes elsewhere: `FloorDirector.Catacombe.cs` (`GoToHub` builds the cathedral at the origin and docks it; the spawn is on the island), `FloorDirector.Desert.cs` (the island is created with the desert, the objective line, the fall guard keeps no place on the island),
`FloorDirector.Dungeon.cs` (`Suspend` / `Resume`), `FloorBuilder.cs` (`FloorInstance.frame`: `RoomAt` and `CeilingAt` know the offset), `WallBuy.cs` (the armoury panels are captured to go up with the cathedral), `HubInteract.cs` (the points of use follow the island),
`DesertCathedral.cs` (`BuildIsland`: no plinth and no stairs; the braziers and banners are on the island; the library renews under `WithHubAtOrigin`), `DesertDirector.cs` (sanctuary, navmesh blockers, the wanderers pause), `DesertHome.cs`, `HUD.DesertMap.cs` and `HUD.DesertHub.Map.cs`
(home is the island or the foot of the rope), `LightShafts.cs` (the dust motes live in the island's space), `SeatAvatar.cs` (the climbing pose of a companion), `PlayerController.cs`, `.Mantle.cs` and `.Parkour.cs`.

## How to check

```powershell
dotnet run --project tools/desertlab -c Release                      # the pure rules of the island (18 checks), no Unity
& $exe -batchmode -nographics -autotest -desertotest -seed 1000 -desertonly isola   # the island in the real game: the start, the rope both ways, the men and their prices, the speeds, the lever, a work built while it goes, the Library
& $exe -batchmode -nographics -autotest -desertotest -seed 1000 -noisola            # the older phases, with the cathedral on the sand
```

`tools/player_tests.json` lists both (`desertisola` and `desertotest`).

## Verified on the day

Checked on 29 and 30 November 2026, on the developer's PC (Unity 6000.6.7f1, seed 1000, the build of the working tree in `Builds/Audit`, no window), before the pull request:

| What | How | Result |
| --- | --- | --- |
| The pure rules of the island and of the whole desert | `python tools/studio.py test desert` (the lab `tools/desertlab`) | 192 checks green (166 on its own branch, 192 once merged with the other pull requests of 30 November), 18 of them the island's: the rock clears the tallest tower, butte and banner by at least 28 m along the whole way, the rope always reaches the ground, the rock is a closed solid. |
| The island in the real game | `-desertonly isola`, as the manifest runs it (`-nographics`) | 72 of 72. With a graphics device (a window-less run without `-nographics`) 73 of 73: the one more is the check that the other things of the desert do not feel the island's shader properties, which a run with no graphics device cannot read. |
| Every older phase of the desert, with the cathedral on the sand | `-desertotest -noisola` | 151 of 151 |
| The dungeons with the island: go in, win, come out, die and come back to the churchyard of the island | `-desertonly dungeon` | 52 of 52, eight runs out of eight (four with the island, four with `-noisola`) |
| Split screen, two seats, on the island | `-splitdesertotest -splitscreen 2` | 54 of 54: both seats are born on the churchyard at 208 m, a man is hired, and the island takes both seats with it (1.5 m, the same as the island) |
| Split screen, two seats, the cathedral on the sand | the same with `-noisola` | 51 of 51 |
| The look | the photographs of `-desertonly isola -desertshots` | looked at one by one (as screenshots): the island from far by day and at sunset and from under it, the rope seen from its foot by day and at night, the jetty, the cathedral, the bell and the lever, the men on the sand |
| The gate of the repository | `python tools/check_suite.py`, `python -m unittest discover -s tools -p "test_*.py"` | green |

The two split-screen rows are the counts of that day. Later on 30 November the step of the works of the cathedral (19 checks, in [../multiplayer/split-screen.md](../multiplayer/split-screen.md#the-desert-in-split-screen-091): what a seat builds in the cathedral stands for every seat,
and a rebuild leaves each seat where it was, also on the island) was added to the same test, which is now 73 of 73 for two seats on the island, 70 of 70 for two seats with `-noisola` and 77 of 77 for four seats on the island.

Three things were found by those runs and are fixed in this change:

- The dungeon phase on its own (`-desertonly dungeon`) failed five runs in twelve (four of eight with the island, one of four without it): the bot of `-autotest` turns the player towards the nearest monster unless the look is held, and a monk that hunted the player at the gate took the look
  away from the gate, so that F did not choose it. `UseWithF` holds the look while it looks for a place (the longer phases never saw it, because an earlier phase held it), and says, when it fails, what stands in the way from each place.
- The check that the other things of the desert do not feel the island's shader properties read zeros in a run without a graphics device (the island phase of the manifest is one): it is skipped there and runs with graphics.
- `-splitdesertotest` expected the cathedral on the sand: its checks on the objective line are those of the island now (the way home is *la corda dell'isola a 2400 m*), one on the seats being born on the island and one on the island taking both seats with it are new, and the check of the second line of
  the objective was already red on `preview` since the dungeons of 28 November (it looked for words that had left the line).

### Not verified

- **Nobody has played it by hand.** Every run above drives the game by script (the same code as a player's, not a player's hands): how the climb feels, how heavy the island is to set going, how long the first hour of hiring takes and whether 18,000 points for the twelve men is a goal or a wall are guesses.
- **The numbers are guesses** (the height, the price, the speeds, the 17 km); they are checked to be coherent (the rock clears the towers, a walker catches up with the rope), not to be fun.
- **Sound.** The bell, the refusal and the lever use sounds that already exist; the climbing rope, the men's steps and the island moving make no sound of their own.
- **A real game controller** on the rope (up, down, let go): the keys and the pad share the same code, but no pad was held.
- **Three seats** on the island (four were run on 30 November, by the step of the works: all four on foot, born on the churchyard, and the island taking them with it), and the island moving with a seat riding a bike or on a rope; the test has the seats on foot.
- **Co-op over the network** has no island (it keeps the cathedral on the sand), and so does `-noisola`: see the decisions above.
- **The paper map and the wiki** may still draw the cathedral where it used to stand on the sand; the minimap, the Select map and the golden arrow follow the island and the foot of the rope.
- The photographs were looked at as stills: the sway of the rope and the dust motes over the deck were not watched in motion.
