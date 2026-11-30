# Art Asset Pack Research

Project Shift draws everything with plain coloured boxes. This page compares free, properly licensed 2D side-scroller art packs and records which one was chosen and why.

## What the game needs

| Need | Detail |
|---|---|
| License | CC0 (public domain) or similar, safe to commit to a public repo |
| Player | Side view, ideally with idle, run and jump frames. No gun, since combat is melee |
| Enemies | At least one patrolling enemy, plus something that can be scaled up for the mini-boss |
| Tiles | Ground, walls and floating platforms for the hub and the rift rooms |
| Props | Nice to have: ore or crystals, plants, trees, a chest (bank), a stall (shop), a portal or door (rift) |
| Style | Pixel art, so it can be drawn crisp with nearest filtering |

### Size fit

Only the visuals change. Collision shapes stay as they are, so gameplay and tests are unaffected. The sprites therefore have to fit the current sizes:

| Object | Current size (px) | 16 px art at 2x | 18 px art at 2x | 8 px art at 4x |
|---|---|---|---|---|
| Player | 32 x 48 | 16 x 24 sprite fits exactly | 36 px wide, slightly wider than the body | 8 x 12 sprite fits exactly |
| Enemy | 32 x 32 | 16 x 16 fits exactly | 36 x 36, matches the 36 px contact area | 8 x 8 fits exactly |
| Mini-boss | 64 x 64 | 32 x 32, or a 16 px enemy at 4x | 18 px enemy at about 3.5x | 8 px enemy at 8x |
| Rift height step | 64 | 4 tiles | 3.6 tiles, so the edge tiles get cut | 8 tiles |

## Options compared

All licenses below were checked on the pack's own download page (November 2026).

| | Kenney – Pixel Platformer | ansimuz – Super Grotto Escape | VEXED – Deep Night | ansimuz – Warped City |
|---|---|---|---|---|
| License | CC0 1.0 | CC0 1.0 ("no credit required") | CC0 1.0 | CC0 1.0 |
| Tile size | 18 x 18 | 16 x 16 | 8 x 8 | 16 x 16 |
| Theme | Bright outdoor platformer: grass, blocks, trees, water, coins | Crystal caves and blue ruins, with parallax backgrounds | Dark night-time platformer | Cyberpunk city |
| Player | Several simple characters | One animated character (run, jump, **shoot**) | One animated player | One character, 10 animations (the addon's extra ones are gun-based) |
| Enemies | A few small creatures | 9 animated (Slime, Skeleton, Ghost, Lizard, Mini Demon, Crystal Snail, FlyEye, Crab, Bat) | Animated (count not listed) | 2 animated (more in a paid addon) |
| Props | Items, HUD elements; screenshots show trees, signs, coins | Items and props; screenshots show plants, doors, crystals | 400+ tiles (the author mentions trees and shrubs) | Vehicles, city props |
| Format | Tilesheets **and** separate PNGs, 200+ sprites | PNG spritesheets (about 12 fps) | Not stated | Not stated |
| Download | 254 kB, name your price ($0 OK) | 2.7 MB art (+ an 11 MB Godot 4 demo), name your price | 16 kB, name your price | 2.6 MB, name your price |
| Fit with our sizes | Good (2x, a few px off) | Exact (2x) | Exact (4x), but very low detail | Exact (2x) |
| Fit with the game | Good for the hub; plain for rifts | Great for rifts; the hub would be ruins; player holds a gun | Readable at 4x but tiny sprites | Wrong theme, gun player |

### Also looked at, not shortlisted

- **Kenney – Platformer Pack Redux** (CC0): not pixel art, and much bigger sprites (128 x 256 player, 128 x 128 tiles), so everything would be scaled down.
- **Vaca Roxa – Generic Platformer Pack** (CC0): its page is marked "in development" (v0.1) and lists almost no contents.
- **Senari Rey – Pixel Art Platformer Tileset**: CC BY 4.0, not CC0, and tiles only.
- **ansimuz – Stomper Platform Assets** (CC0, 16 px): the OpenGameArt page couldn't be checked, so it was left out.

## Shortlist

1. **Kenney – Pixel Platformer.** This is the safest choice: Kenney is the best-known CC0 source, it's one consistent style, the characters carry no weapons, and the separate PNGs are easy to use. It covers the outdoor hub well (grass, trees, blocks, coins). Its downsides are that the tiles are 18 px and the characters have only a few animation frames.
2. **ansimuz – Super Grotto Escape.** It fits our sizes exactly, has the most enemies (one can be scaled up for the mini-boss), and its caves and crystals suit the rifts and ore. Its downside is that the player sprite is built around a gun, which doesn't match melee combat.

Deep Night and Warped City were dropped: Deep Night is too low-detail at our size, and Warped City has the wrong theme and a gun-based player.

## Decision

**Chosen: ansimuz – Super Grotto Escape** (CC0 1.0, https://ansimuz.itch.io/super-grotto-escape-pack).

Why:

- **Exact size fit.** Its 16 px art at 2x matches the 32 x 48 player, the 32 x 32 enemies and the 64 px rift height steps, so tiles line up and nothing is a few pixels off.
- **The most enemies.** It has 9 animated enemies, so rifts can have variety later, and one of the bigger ones can be scaled up for the mini-boss.
- **Theme fits the rifts.** Its crystal caves and ancient ruins suit the procedurally generated rifts, and the crystals can stand in for ore.
- **CC0 with no credit required.** It's still credited in `CREDITS.md`, as the author asks it to be appreciated.
- **Made with Godot in mind.** The author ships a Godot 4 demo project, which helps when slicing its sprite sheets.

Trade-offs and how they're handled:

- **The player sprite carries a gun.** Only the idle, run and jump frames are used, the game keeps its own sword swing, and the shoot frames are left out.
- **There's no outdoor art.** The hub uses the ruins tiles, so it reads as a camp built in old ruins next to the rift.
- **There's no matching chest, shop stall or tree.** Any object without art in the pack keeps a simple placeholder shape, or uses the closest prop from the pack.

