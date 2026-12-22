# Overnight report (22-23 Dec 2026)

## For the next run: rules and state
- Branch `overnight`, worktree `Build/Overnight` (cut from wild-update fb256a0). Work only here. Never switch the shared folder's branch.
- Oliver is asleep: do not ask, choose sensibly, write the choice below. No subagents. Commit by name. NEVER push.
- Test and build Unity on a copy: `Build/OvernightRun/Play`. Unity 6000.7.0f1 in `C:\Program Files\Unity\Hub\Editor\`.
- Publish = back up worlds, move `Desktop\AutonomiaGame` to `AutonomiaGame-previous-<date>`, install, smoke test. Never a build that fails checks.
- One milestone at a time, in order 0-5 (his full brief is in this session's first message). Stop starting new parts at about 95% weekly usage.
- Item/block ids only at the end. Raise Net.Version when the protocol or ids change.

- Milestone 4 design is in `Build/OvernightRun/M4-DESIGN.md`. Milestone 3 code is in this branch.

## Oliver's answers ("Use your defaults")
1. Use the weekly limit up to about 95%, keep the rest for finishing, publishing and this report.
2. Basic drill -> "Drill", Industrial drill -> "Advanced drill", Voltite drill keeps its name.
3. "Advanced Solar Panel" -> "Industrial solar panel"; "Industrial Solar Panel" -> "Advanced industrial solar panel"; "Advanced automatic farming block" -> "Tier 3 automatic farming block".
4. Chainsaw: made with a nickel battery cell; charges and drains like the drill, nearly useless when empty.
5. Old worlds: new dungeons only in unexplored areas.
6. Rocket: late tier 2 materials, no tier 3; free one in dev mode.
7. Moon: mine and build, saved, a few moon blocks, no new ores, always dark.
8. Dying on the moon: wake at the normal spawn on Earth, normal item rules, rocket stays.
9. One player per rocket; players travel separately.
Leave the `main` git branch alone.

## Progress
- [x] 0 publish what exists (live 22 Dec 14:50)
- [x] 1 look (live 22 Dec 15:05)
- [x] 2 sound (live 22 Dec 15:05)
- [x] 3 tiers, crafting, chainsaw, dungeons (live 22 Dec 15:32)
- [ ] 4 rocket, moon, aliens
- [ ] 5 bug hunt

## Choices made for Oliver
- The grass field was switched off before because it did not look good. It is rebuilt (new tufts) and back on.
- "Fancy graphics" in Options > Video turns the sun shadows, clouds, water and bloom off together.
- Tier 2 recipes: iron, refined iron and bronze parts became bauxite, nickel and gold parts, also in recipes you had decided (grid monitor, industrial solar panel). Left alone: macerator (3 flint) and Relic of War.
- Motor = 4 gears, 4 refined iron ingots, 1 dense copper coil. Chainsaw = 5 bauxite plates, motor, industrial battery cell; 120 Wh, 1 Wh per log or hit, 10 hearts damage.
- More mines and hideouts, plus new wooden walkways in the big tier 2 caves. Old worlds keep the old rules in chunks already seen.
- Rocket: made at the 4x4 table from 6 bauxite casings, 2 carbon support casings, 2 fluid tanks, 2 motors, 2 bauxite plates, an advanced industrial circuit, an industrial battery cell. Platform: 9 blocks from 4 bauxite plates, 4 refined iron plates and a bauxite casing.
- Rocket keys: right click gets in, Space launches after a count of 3, Left Shift gets out. The camera hangs behind the rocket. Nothing can hurt you in the air.
- It flies home to the platform you left; if that is gone, to the nearest free platform, else to open ground near the start of the world.
- The rocket is moved to its landing place the moment you take off, so quitting in mid flight never loses it: you wake up beside it.
- The moon is a far corner of the same world map (from about x 8800, z 8800), closed off for walking and flying. If you built something out there it is still saved, but in moon land.
- Moon gravity is about a fifth of the normal: jumps of about 7 blocks, and falls up to 14 blocks do not hurt. No weather there. Home teleport does not work between moon and Earth.
- Aliens come 1 to 3 at a time, at most 5, only on the moon.

## Old and new names
| Old name | New name | Tier |
|---|---|---|
| Basic crate | Crate | 1 |
| Basic Battery | Battery box | 1 |
| Basic Battery Cell | Battery cell | 1 |
| Basic drill | Drill | 1 |
| Industrial drill | Advanced drill | 1.5 |
| Battery Cell | Industrial battery cell | 2 |
| Industrial Battery Box | Industrial battery box | 2 |
| Advanced Solar Panel | Industrial solar panel | 2 |
| Industrial Solar Panel | Advanced industrial solar panel | 2.5 |
| Tier 2 Quarry | Quarry (there is no earlier one) | 2 |
| Advanced circuit | Advanced electronic circuit | 1.5 |
| Advanced automatic farming block | Tier 3 automatic farming block | 3 |

Everything else already followed the rule, or has no earlier version and keeps its plain name (Voltite drill too).

## Log
- 14:50 published milestone 0 (tag m0). Previous game: AutonomiaGame-previous-2026-12-22_1450. Worlds: worlds-backup-2026-12-22_1450-m0.
- 15:05 published look and sound (tag m1-m2). Previous game: AutonomiaGame-previous-2026-12-22_1505. Worlds: worlds-backup-2026-12-22_1505-m1-m2.
- All 22 editor checks, all in-game checks and two-player checks (also with lag) passed on both.
- Test tools: Build/OvernightRun (sync.sh, build.sh, checks.sh, games.sh, publish.ps1).
- 15:32 published milestone 3 (tag m3). Previous game: AutonomiaGame-previous-2026-12-22_1532. Worlds: worlds-backup-2026-12-22_1532-m3.
- Milestone 4 (rocket, moon, aliens) committed as 2b7ba4a. The bug hunt then found one real bug, now fixed: quitting while sitting in a standing rocket saved you inside it (also for friends).
- New checks: `-moontest flight|odd|aliens|fuzz` (fuzz = random actions), `-moonshots FOLDER`, `-mptest moonhost|moonclient` (one player on the moon, one on Earth).
- Three leftover test worlds of mine moved out of the world list to Build/OvernightRun/leftover-test-worlds.
