# Project Shift

A 2D side-scrolling roguelike built with Godot 4 (.NET) and C#.

Explore a large, interconnected overworld of forests, caves and the Lava Deep, gather resources, and level up your skills. Then step through rifts that shift you into procedurally generated levels full of enemies, loot, and a mini-boss. Escape with your haul, or die and lose everything you carry and everything in the bank, except the few items in your keep slots. Only the hub is safe.

## Requirements

- Godot 4.7.2, .NET edition
- .NET 8 SDK

## Project Structure

| Folder | Purpose |
|---|---|
| `Shift.Core/` | Game logic (no Godot dependency) |
| `Shift.Tests/` | xUnit tests for Core |
| `Game/` | Godot project: scenes, scripts, and assets |

## Build and Test

From the repository root:

```powershell
dotnet build
dotnet test
```

## Run the Game

1. Open the Godot 4.7.2 .NET editor.
2. Choose **Import**, then select `Game/project.godot`.
3. Press **F5** to build and run.

## Controls

| Key | Action |
|---|---|
| A / D | Move left / right |
| W / S | Climb up / down vines and ladders |
| Space | Jump, and once more in the air (double jump); also lets go of a wall |
| Shift | Dash toward the keys you hold (A/D/W/S, diagonals too); 0.3 s cooldown, no damage taken for 0.25 s |
| H | Teleport home to the hub (1.5 s channel, 5 min cooldown, not in rifts); in the hub it is a free unstuck back to the spawn |
| Left mouse click | Attack (aims at the mouse); each swing also sends a short sword wave for half damage |
| Right mouse click | Ranged shot (aims at the mouse, no cooldown) |
| E | Interact (mine ore, open or close the bank, the shop or the workbench, enter or leave a rift, choose a power-up at a special rift shrine) |
| Q | Use your best healing item (Glowcap Tonic, then Healing Salve) |
| Tab | Show or hide the skills, inventory and keep slots (health and ability timers always show) |
| Esc | Close the bank, shop or workbench |

## The World

The hub sits in the middle. Walk out of its west side into **Whisperwood** and the **Canopy Heights** (forest), or its east side into the **Echo Caves** and the **Crystal Hollows** (caves). Below them lie the **Scorched Crossing** and the **Magma Heart** (Lava Deep). The areas loop into each other through tunnels, sinkholes, vents and a long chimney, and each biome has its own rift. Each time an area loads, every rift has a 10% chance to glow gold as a **special rift**: a shorter rift with no boss and a shrine at the end where you pick one permanent power-up (+10 max health, +3% move speed or +2 melee damage, up to 10 of each, never lost on death).

Each area is a text map in `Shift.Core/World/Maps/`, one character per 32 px cell (`#` ground, `=` platform, `H` climbable wall, `L` lava, letters for resources, enemies and rifts, digits for gates). The unit tests check that every gate links both ways and that everything in every area can be reached from every way in, so a map edit can't trap the player.

## Changelog

- Initialized the repository with a README.
- Added `global.json` to pin the .NET 8 SDK.
- Added `.gitignore` for .NET and Godot build files.
- Created `Shift.Core` (game logic) and `Shift.Tests` (xUnit) in `Shift.sln`.
- Added `HealthMath.Clamp` with unit tests.
- Created the Godot project in `Game/`, referencing Core.
- Added player movement (run, jump, gravity) with `MovementStats`, a follow camera, and a test level.
- Added the hub overworld (`Hub.tscn`) as the start scene, with `AreaLoader` and an `AreaManager` autoload for adding areas; removed the old test level.
- Added a Core `Health` class with clamped damage and healing, `Damaged` and `Died` events, and unit tests.
- Added a mouse-aimed melee attack (left click) with a placeholder sword, cooldown, and one hit per target per swing; Core `MeleeStats`, `MeleeAttack`, and `MeleeArc` with unit tests; a `HealthComponent` node and a training dummy in the hub.
- Added a basic patrolling enemy that turns at walls and ledges, hurts the player on contact, flashes when hit, and leaves a placeholder coin drop on death; player health with a 1 s invulnerability window; Core `EnemyStats`, `Patrol`, and `Invulnerability` with unit tests; named World/Player/Enemy collision layers.
- Added a Core skill and XP system: `XpCurve` (exponential, steeper from level 15), `Skill` with multi-level-up `AddXp`, a `LeveledUp` event, a level cap of 15 that can be unlocked to 20, and a tiered `GetBonus`; `SkillSet` to hold skills by name; unit tests.
- Added the Combat skill: hitting an enemy gives 2 XP and defeating it gives its kill XP (default 20, set per enemy with `KillXp`); the training dummy gives none; melee damage scales with Combat level; Core `CombatSkill` with unit tests.
- Added a Core limited inventory: `Item` (id, name, max stack size) and `Inventory` with fixed slots (default 20), stacking, add that returns what didn't fit, all-or-nothing remove, `IsFull`/`CanAdd`, `AddSlots` for bag upgrades, and a `Changed` event; unit tests.
- Added the Mining skill and ore nodes: press E near a copper ore rock to mine it over time (3 s at level 1, faster as Mining levels up), gaining Copper Ore and 5 Mining XP; the rock depletes and respawns after 10 s; a reusable `ResourceNode.tscn` scene with an `OreNode.tscn` variant, two placed in the hub; Core `ResourceNode` and `MiningSkill` with unit tests.
- Added the Agility skill: moving gives 1 Agility XP per 300 px actually traveled (partial distance carries over) and each jump gives 1 XP; run speed rises 3% per Agility level, capped at 1.5x (450 px/s) so levels 16-20 stay controllable; Core `AgilitySkill` with unit tests.
- Added the hub bank: press E at the chest on the left of the hub to open a placeholder bank screen and deposit or withdraw items one at a time or all at once; the bank has no slot or stack limit, withdrawing into a full inventory leaves the rest in the bank, and the bank lives in a new `GameState` autoload so death and rifts never touch it; the player stands still while the bank is open; Core `Bank` with unit tests.
- Added the rift entrance and transition: press E at the purple rift on the right of the hub to fade into a placeholder rift level with enemies, and press E at its exit to fade back to the hub beside the rift; skills and inventory moved into the `GameState` autoload so they carry over, with Core `RiftTravel` tracking the trip and return point (23 new tests).
- Added a Core rift room generator: `RoomDefinition` room chunks (id, entry/exit heights, tags `start`/`middle`/`exit`/`boss`), a seeded `RiftGenerator` that builds start > 3-6 middle rooms > exit > boss > exit and only joins rooms whose heights match, stepping back from dead ends, and `RiftLayoutValidator` to check a layout can be finished; 41 new tests including 1,000-seed checks.
- Added rift room chunks and spawns: 8 placeholder room scenes in `Game/Rooms` (start, 5 middle, exit, boss) with a `RiftRoom` script and enemy/resource spawn markers; entering a rift now picks a seed, builds the level from `RiftGenerator`, lines rooms up end to end with Core `RoomPlacer`, fills spawn points with enemies and copper ore using Core `SpawnFiller`, and places rift exits before and after the boss room (33 new tests).
- Added a Core weighted loot table: `LootEntry` (item, quantity range, weight), `LootTable` with a seeded `Roll` that picks entries by weight and can be reused for enemy drops, and a mini-boss table in `LootTables` with a very rare Void Blade at 1.5%; research notes in `docs/research/weighted-loot-tables.md` (28 new tests, including 10,000-roll drop-rate checks).
- Added the rift mini-boss with dual exits: Core `MiniBossStats`, `BossAttackPattern` (telegraphed charge and jump slam that alternate) and `BossEncounter` (locked post-boss exit, one-time reward of a `LootTables.MiniBoss` roll plus 150 Combat XP); a Godot `MiniBoss` that spawns in the boss arena at a spot checked clear by Core `SpawnClearance`, one-way arena platforms so it never gets stuck under them, loot that drops as an `ItemPickup` (Core `LootPickup`) you walk into to collect, and a pre-boss exit that is always open while the post-boss exit stays locked until the boss is defeated.
- Added the death penalty and keep slots: dying in a rift sends you back to the hub with full health, empties your inventory and the bank, and takes 30% (rounded down) of each skill's progress toward its next level without ever dropping a level; Core `KeepSlots` (3 slots that hold any item and survive death), `DeathPenalty`, `Bank.Clear`, `Inventory.TakeSlot`/`Clear` and `Skill.RemoveXp`; the bank screen gains a keep-slot column with Keep and Take buttons; the hub stays safe (44 new tests).
- Added the gear shop with weapon upgrades: press E at the shop stall near the hub spawn to buy the next sword tier (Rusty Sword > Copper Sword +5 > Rift Sword +12 > Shift Blade +20 melee damage) with items you carry; resources are taken only when a purchase succeeds, the final tier can't be upgraded, and bought tiers are kept on death; Core `Shop`, `UpgradeTrack`, `UpgradeTier`, `ItemCost` and `WeaponTiers` (new upgrade kinds such as armor or bags are just new tracks) and `MeleeStats.WithBonusDamage`; the game currently starts with 500 test coins (`GameState.TestStartingCoins`) (25 new tests).
- Added auto-save in the hub: progress (skills, inventory, bank, keep slots and weapon tier) is saved to `user://save.json` (on Windows `%APPDATA%\Godot\app_userdata\Project Shift\save.json`) when you arrive in the hub, after bank, keep-slot and shop actions, after a death, and when the window is closed in the hub, and is loaded on startup; a missing save starts a new game and a corrupted one starts a new game without crashing and is kept as `save.json.corrupted`; nothing is saved inside a rift; Core `SaveData`, `SaveSerializer` (JSON) and `ItemCatalog`, Godot `SaveSystem` (writes a temporary file first so a crash can't break the old save); the 500 test coins are now only given to a new game (44 new tests).
- Added the Foraging skill with plant and tree nodes: press E at a green plant to pick it (2 s at level 1, 1 Herb, 3 Foraging XP, respawns in 8 s) or at a tree to chop it (4 s, 2 Wood, 6 XP, respawns in 15 s); gathering gets faster as Foraging levels up, two plants and two trees were placed in the hub, and Herb and Wood are saved like every other item.
- Added a HUD: a health bar and a level and XP bar for each skill at the top left, the keep slots at the top right and the inventory slots along the bottom; it shows in the hub and in rifts, updates the moment you take damage, heal, gain XP or move items (it listens to game events instead of checking every frame), follows your new health after a death, and hides while the bank or shop is open.
- Added armor, tool and bag upgrades to the hub shop: armor (Padded Vest, Copper Mail, Rift Plate) raises max health by 25, 50 or 100; tools (Sturdy, Copper, Rift) make Mining and Foraging 20%, 40% or 75% faster on top of the skill level bonus; bags (Satchel, Backpack, Rift Pack) take the inventory from 20 to 25, 30 or 40 slots. Tier 1 of each costs only coins and hub resources. Like the weapon, these upgrades are saved and kept on death. The shop window now shows the four tracks in two columns along with your max health, gather speed and slot count.
- Replaced the placeholder boxes with pixel art from the free CC0 pack Super Grotto Escape by ansimuz (see `CREDITS.md`; the pack comparison is in `docs/art-research.md`). Changes: an animated player (idle, run, jump, hurt); a slime enemy, a Mini Demon mini-boss and a skeleton training dummy; tiled blue ruins for the ground, walls and platforms in the hub and rifts; a copper ore rock, plants, palm trees, a crate bank, a terminal shop, a ruins shrine rift and a force-field exit. Sprites are drawn at 2x with nearest filtering so they stay crisp, and every hitbox is unchanged, so gameplay is the same.
- Added the expanded open world (Epic #28): a Shift dash that teleports toward the held A/D/W/S keys (160 px, 0.8 s cooldown, one air dash, stops at walls); climbable vines and ladders (W/S, jump to let go, a hop at the top); an H hub teleport (1.5 s channel cancelled by damage, 5 min saved cooldown, not in rifts); six large, interconnected areas in three biomes (Whisperwood and the Canopy Heights, the Echo Caves and the Crystal Hollows, the Scorched Crossing and the Magma Heart) built from text maps by one `OverworldArea` scene, with 9 two-way links, lava, biome enemies (thorn and cave slimes, fire slimes, shade and lava imps), new resources (iron ore, obsidian, glowcaps, ember blooms) and a forest, cave and lava rift; dying anywhere outside the hub now takes the rift death penalty, and the hub's two slimes were removed so the hub is safe; the save remembers the area you were in and the teleport cooldown (save version 2, version 1 still loads); area name banner, ability cooldowns and messages on the HUD; Core `Dash`, `Climbing`, `HubTeleport`, `AreaMap`, `AreaNavigator` (reachability check) and `WorldAtlas`, and unit tests that walk every area.
- Removed the 500 test coins: a new game (no save file) now starts with an empty inventory, so coins are earned by playing, and loading a save is unchanged; the starting coins now live in Core `NewGame` (0) with unit tests; also fixed `AreaMapTests.Parse_HandlesWindowsLineEndings`, which failed when Git checked the test file out with Windows line endings (2 new tests).
- Added special rifts with power-ups (#25): each time an area loads, each rift has a 10% chance to turn into a gold special rift (never once every power-up is maxed); a special rift is 2-3 calmer gold room chunks with no boss (`Game/Rooms/Special`, `World/SpecialRift.tscn`) and ends at a power-up shrine where E opens a picker for +10 max health, +3% move speed or +2 melee damage (up to 10 of each); the exit stays locked until you choose; power-ups are permanent, kept on death and saved (save version 3, older saves still load). Core `PowerUps` and `SpecialRifts`, a no-boss option for `RiftGenerator`/`RiftLayout`/`RiftLayoutValidator`, and unit tests.
- Added ranged combat (#27): right click fires a projectile at the mouse (6 damage, 700 px/s, 0.8 s lifetime, 0.5 s cooldown) that is removed when it hits an enemy, a wall or runs out of time, passes up through one-way platforms, and gives the same Combat XP as a sword hit (hit XP plus kill XP; the training dummy gives none); Combat level scales it like melee; a new Ranged shop track (Slingshot, then Hunting Bow +3, Copper Bow +7 and Rift Bow +12) that is saved and kept on death; the HUD shows the shot cooldown; Core `RangedStats`, `RangedAttack`, `Projectile` and `RangedTiers` with 55 unit tests.
- Added skill milestones and crafting (#26, #29): a Workbench in the hub (E) crafts from carried items; the Healing Salve (3 Herb + 1 Wood, heals 25) is known from the start, and reaching level 5 in a skill unlocks one recipe once, with a HUD message: Foraging 5 Glowcap Tonic (heals 60), Mining 5 Iron Pickaxe (mining 25% faster), Combat 5 Whetstone (+2 melee and ranged damage) and Agility 5 Rift Boots (dash cooldown 25% shorter); Q uses the best healing item; crafted gear and milestones are permanent, kept on death and saved (save version 4, older saves still load); Core `Milestones`, `CraftedGear`, `Consumables`, `Recipes` and `Workbench` with 42 unit tests.
- Added game feel touch-ups (#64): movement is 7% faster across the board (player run 321, climbing 182/128, enemy patrol 64 and each enemy variant, boss charge 449), with Agility XP per pixel scaled so running still gives about 1 XP a second; the sword reaches 80 px (was 48) and every swing sends a short sword wave (Core `SwordWave`: half damage rounded up, 120 px, one hit, never hits a target the blade already hit); the dash cooldown is 0.3 s (was 0.8) and dashing makes the player ignore hits for 0.25 s; a double jump (Core `AirJumps`); ranged shots have no cooldown; regular enemies notice the player within 250 px, chase at 1.6x speed, glow red during a 0.4 s wind-up and lunge for 15 damage, then rest (Core `EnemyAggro`), stopping at walls and ledge edges; the HUD shows only health and ability timers, and Tab toggles the skills, inventory and keep slots (Core `HudToggle`); also fixed the player getting stuck inside the east hub ledge when returning from a rift or the Echo Caves (both arrival spots moved, and new `SafeSpot` slides any placement out of solid ground), and H now works in the hub as a free unstuck back to the spawn; unit tests for all Core changes
- Added branching 2D rift layouts (#66): rifts are now built on a grid of 1200 x 768 px cells by a new Core `BranchingRiftGenerator` (a room graph on a grid): a main path from the start that runs right and turns up or down (never back left), 3-6 middle rooms, the exit before the boss, a 2-cell boss arena and the final exit, plus 1-3 side branches that end in dead-end rooms with extra resources; rooms declare their doors (left, right, up, down) and the game seals every unused side, rows are joined by purple vine shafts you climb with W or drop down, and `GridRiftLayoutValidator` checks every layout (no overlaps, matching doors and floor heights, every room reachable); all room scenes were rebuilt for the grid, four rooms were added (`junction_cross`, `junction_cross_high`, `junction_ledges`, `dead_end_cache`), the gap room now has a pit that returns you to the start, special rifts stay one straight row, the old straight-line generator was removed, and the rift's map is printed to the log; unit tests for the generator, the validator and the game's real room pools
- Added a rift room library (#67): 15 new rift rooms, for 27 in all: two vertical shafts (`shaft_vertical`, `shaft_ledges`), four corners and two T-junctions so the path can turn without a full junction, a `drop_chute`, two hazard rooms (`hazard_spikes` with a new `SpikeStrip` that deals 15 damage and bounces you up, and `hazard_lava` with a lava pit), two treasure rooms (`treasure_vault`, `treasure_alcove`) that only ever appear at the end of a side branch and hold a treasure chest (press E to open it once; Core `TreasureChest` rolls the new `LootTables.Treasure` 2-3 times and drops coins, ore, rift shards, a Healing Salve or a shift crystal as pickups, the same every time for the same rift), and two ambush rooms (`ambush_hall`, `ambush_high`) where walking in brings in the rift's enemies once with an "Ambush!" message (Core `AmbushTrigger`); new room tags `treasure`, `vertical`, `hazard` and `ambush`; lava pools can now be sized in room scenes; unit tests for the chest, the treasure table, the ambush, spikes and treasure placement
