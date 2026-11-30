# Research: Weighted Loot Tables

Notes behind the design of `Shift.Core/LootTable.cs` (issue #16).

## Why weights, not percentages

A drop chance could be stored as a percentage on each entry, but then every edit has to keep
the total at exactly 100%. Integer **weights** avoid that: each entry's chance is
`weight / total weight`, so adding or removing an entry just rescales the others. Integers also
avoid floating-point rounding when picking.

Using a total of 1000 for the mini-boss table makes each weight read as tenths of a percent
(weight 15 = 1.5%).

## How a weighted pick works

The simplest method is to walk the running total:

1. Pick a random whole number `r` from `0` to `total - 1`.
2. Go through the entries in order. If `r < weight`, pick this entry; otherwise subtract its
   weight from `r` and go to the next entry.

Each entry covers a slice of the range exactly as wide as its weight, so its chance is
`weight / total`. This takes time proportional to the number of entries, which is fine for
tables of a handful of items.

Other methods considered:

| Method | Pick cost | Notes |
|---|---|---|
| Linear walk (chosen) | O(n) | Simplest; good for small tables |
| Prefix sums + binary search | O(log n) | Worth it for tables with hundreds of entries |
| Alias method (Walker/Vose) | O(1) | Fastest, but more setup code; overkill here |

## Seeding and testing

Every roll takes a `System.Random`. Passing one built from a fixed seed makes rolls repeatable,
which lets the unit tests check drop rates exactly the same way every run.

How many rolls to test with: for a chance `p` over `N` rolls, the standard deviation of the
measured rate is `sqrt(p(1 - p) / N)`. With `N = 10,000`, the worst case (`p = 0.5`) is 0.5%, so
a ±1% tolerance is about two standard deviations, and much wider for rare entries (1.5% gives
about 0.12%). That matches the acceptance criterion of ±1% over 10,000 rolls.

## Rarity and quantity

- The rare entry (Void Blade) has weight 15 of 1000, a 1.5% chance, under the 2% limit.
- Quantity is rolled separately, after the entry is picked, as a whole number between the
  entry's min and max (both included), so changing quantities never changes drop rates.

## Reuse

`LootTable` has nothing boss-specific in it. A normal enemy can get its own table (for example
mostly coins) and roll it the same way when it dies.
