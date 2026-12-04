# Bomb Defusal

Double-click **Play Bomb Defusal** to open Dust II and follow a fly. From **FlyWireArena.exe**, choose **Menu → Bomb Defusal · 5v5 → Start match**. Settings on that menu apply to the next match.

## Watching

**Previous**, **Next**, or the fly-name button selects a participant. **F** switches between following and overview, **R** recenters the camera, and the wheel zooms. **Space** pauses the simulation, including the neural model and the round clock. The camera still works while paused. **Fly controls** adjusts the selected fly's modeled appetitive or stress/arousal input. **Training** runs matches and compares saved learners. **Advanced** contains state, policy and diagnostic controls.

The match HUD follows the watched fly, in the layout of a round-based tactical shooter:

- **Top:** team scores around the round clock (gold during buy time, red with a bomb when planted), five pips per team (dark with a cross = out, the bomb carrier has a red mark) and the round number.
- **Top left:** radar of Dust II drawn from the walkable floor, sites A and B, every fly and the bomb. Under it the fly's money, a +/− flash when it changes, and a cart when the fly stands in its buy zone during buy time.
- **Top right:** kill feed (who knocked out whom, with which weapon). Lines with the watched fly have a red frame.
- **Bottom left:** health and armor, the defuse kit, the fly's kills / knockouts and what it is doing. **Bottom right:** weapon, loaded / reserve rounds and the inventory (rifle, pistol, bite, bomb, kit).
- **Centre:** banners for match start, switching sides, GO, bomb planted and the round winner, plus a progress bar while the fly plants or defuses.

**B** opens the buy menu for the watched fly: **1** Pistols, **2** Rifles, **3** Equipment, then the number of the item (**0** goes back, **Esc** or **B** closes; rows can also be clicked). It uses the same rules as the flies' own shop: only during buy time, inside the team's buy zone, on the ground, with enough money. Greyed items say why they cannot be bought. A purchase shows as "(you)" in the fly's last choice and in the event history. Hold **Tab** or press **Scores** for the scoreboard. It also opens when the match ends. Each team's flies are sorted by score (2 points per knockout, plant and defuse) with money, kills, deaths, MVP stars, equipment and health. A round strip shows who won each round and how: ✕ elimination, clock = time ran out, bomb = it went off, kit = defused. Click a row to watch that fly. The round MVP is the defuser, the planter of a bomb that went off, or else the winning fly with the most knockouts that round.

## Default rules

| Setting | Normal match |
|---|---|
| Teams | Five flies per team, ten active learners. Stable team identities switch roles after 12 completed rounds. |
| Regulation | First to 13. At 12–12, play six-round overtime blocks. Switch roles after three rounds. Four wins in a block ends the match. A tied block repeats. |
| Clocks | 15 seconds to buy, 115 seconds live, 40 seconds after planting, 5 seconds to display the result. All times are simulated. |
| Interaction | Plant in either site for 3 seconds. Defuse beside the planted item for 10 seconds, or 5 with a kit. Both actions require continuous grounded, stationary contact. |
| Accuracy | A stationary grounded fly uses a 1.00 shot-acceptance multiplier. Walking, falling, takeoff, flight and hovering use 0.55. Projectile contact and visibility checks still apply. |
| Equipment | Free basic pistol when needed, upgraded pistol 500, rifle 2,700, armor 650, defender kit 400. Wearers can restore damaged armor by purchasing it. |
| Economy | Start at 800 per regulation half or 10,000 per overtime half, capped at 16,000. An elimination or unplanted timeout win pays 3,250. Objective expiry or a defuse pays 3,500. |
| Other payouts | Losses pay 1,400 through 3,400 in 500-credit steps. A win reduces the team's loss level by one. The planter and a credited enemy knockout each earn 300. |

A knockout sidelines the fly until the next round. Carried weapons and a kit drop with their remaining ammunition. Armor is lost. A dropped Bomb remains available to attackers. Survivors retain their equipment and receive fresh ammunition. Half changes reset balances and equipment. A fly with empty weapons can switch to its other loaded slot or bite at close range.

Before planting, a live-clock timeout or elimination of all attackers gives defenders the round. Simultaneous elimination before planting also favors defenders. After planting, the remaining defenders must complete a defuse, even if every attacker is out. Losing the last defender ends the round immediately. At an exact deadline, expiry wins. Same-tick knockouts precede interaction completion.

## Simulation and persistence

The existing FlyWire-derived network runs separately for each fly. [FlySim](COUNTERFLY-SIM.md) steps it natively with results identical to the managed step. A game-specific encoder maps public site direction, role, remaining time, personal inventory, balance, legal shop actions and locally visible opportunities into the existing six sensory channels. Neural readouts and each fly's seeded random stream drive purchases, site selection and contextual interaction requests. The game controller validates requests, follows routes, applies collisions and counts uninterrupted interaction time.

The default learning profile gives each participant +1 or −1 for the round and +3 or −3 for the match. The actor gets +0.2 for a completed plant or defuse. Confirmed contact contributes at most +0.12 per round. Buying and repeatedly starting an interaction pay no learning reward. Shop credits, learning signals and manually applied interventions are separate.

Full Bomb Defusal checkpoints use `FWA-COUNTER-2`. They include individual neural and random state, participant identities, the current economy, clock, inventory and objective. Policy-only imports use `counterfly-defusal-policy-2` and discard incomplete eligibility traces. Control Point continues to use its own profiles and save formats. Its twelve participants, timed pickups, central RPG and mid-match respawns are covered by the original regression checks.

## Map and characters

The game loads the existing local Dust II arena with the map author's spawn areas, buy regions, two site volumes, brush collision and textures. Navigation uses walkable surface samples. The adapter renders the map geometry and materials. Decorative external GoldSrc models, sounds and other original-engine effects are outside this adapter. [Repository map](https://github.com/TheGlubi/Counterfly/blob/621b4c867cef65703123b8b6081080267d6bc50a/de_dust2_c2/cstrike/maps/de_dust2_cs2.bsp)

The shared character uses the repository's NeuroMechFly anatomical meshes. The model importer assembles head, thorax, abdomen, eyes, mouthparts and antennae, mirrors the supplied left-side geometry, and fits the wings and articulated limbs to the arena rig. Two hind legs support the body. The front and middle appendages gesture, hold items or tuck. The game uses colored low-poly surfaces. [Repository fly models](https://github.com/TheGlubi/Counterfly/tree/4c684826df0d49618ee56a100bb7bfd7ae220d20/models/fly_lowpoly)

## Implementation and verification

The round controller and economy live in `src/CounterRound.cs`. Decisions and learning are in `src/CounterPlay.cs`, configuration and map validation in `src/CounterMap.cs`, and map loading in `src/DustMap.cs` and `src/MapMaterials.cs`. The character renderer uses `src/Biped.cs`, `src/FlyModel.cs` and `data/fly-model/fly.mesh`. The native Windows executable is built from `src` using `Build.cmd`.

`Validate.cmd` runs the directed Bomb Defusal tests together with the existing control, learning, terrain, equipment and checkpoint checks. `validation/defusal-rules.json` records repeated overtime blocks, full-state replay in three phases and controlled opportunities in which neural decisions completed both interactions. `validation/counter-evaluation.json` records matched shortened Chamber runs. `validation/counter-dust-match.json` records an autonomous shortened match on the supplied map. Its two-round limit and test clocks differ from regulation. Graphics timing and screenshots are in `validation/counter-dust-render.json` and `validation/counter-dust-*.png`.



## Captured views

In the shortened Dust II match at seed 784, Amber won 2–0. The ten autonomous flies made 19 purchases, fired 10 shots, planted once and completed zero defuses. All ten round-policy vectors changed. The matched Chamber comparison produced two worse team outcomes after training and two unchanged outcomes. This sample did not demonstrate improved play.

The 551-frame Dust II spectator capture recorded a median draw of 17.8 ms and a 95th-percentile draw of 26.3 ms. The intervals between displayed frames were 31.0 ms median and 42.4 ms at the 95th percentile. The separate graphics-free Chamber training and evaluation run advanced 127.96 simulated seconds in 90.02 wall seconds, about 1.42× real time. The Dust II headless run's elapsed counter included a long host interruption, so its wall time is unsuitable for a speed comparison.

These are images from the running Windows application.

The six shortened Chamber coverage matches used ordinary test-map spawns and autonomous decisions throughout. Across those matches there were seven plants and one defuse. The defuse occurred at seed 4501. These runs used 0.8-second plants and 1.2-second defuses. The separately captured interaction close-ups use controlled starting positions. [Autonomous match records](validation/counter-autonomous-coverage.json)

- Mode selection
- Standing at spawn on Dust II
- Walking on two feet
- Airborne and back on the ground after landing
- Equipment in use, planting and defusing in controlled Chamber scenarios
- The shared model in Control Point
