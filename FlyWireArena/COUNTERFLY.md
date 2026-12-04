# Bomb Defusal

Double-click **Play Bomb Defusal** to open Dust II and follow a fly. From **FlyWireArena.exe**, choose **Menu → Bomb Defusal · 5v5 → Start match**. Settings on that menu apply to the next match.

## Watching

**Previous**, **Next**, or the fly-name button selects a participant. **F** switches between following and overview, **R** recenters the camera, and the wheel zooms. **V** switches to first person: the camera sits in the fly's head and turns to the opponent it aims at. Dragging looks around and **R** recenters. The crosshair opens up while the fly walks or flies, because its shots are less accurate then. A white hit marker shows when the fly lands a hit, and the screen edges flash red when it is hit. A knocked-out fly falls back to the chase camera. **Space** pauses the simulation, including the neural model and the round clock. The camera still works while paused. **Fly controls** adjusts the selected fly's modeled appetitive or stress/arousal input. **Training** runs matches and compares saved learners. **Advanced** contains state, policy and diagnostic controls.

The match HUD follows the watched fly, in the layout of a round-based tactical shooter:

- **Top:** team scores around the round clock (gold during buy time, red with a bomb when planted), five pips per team (dark with a cross = out, the bomb carrier has a red mark) and the round number.
- **Top left:** radar of Dust II drawn from the walkable floor, sites A and B, every fly and the bomb. Under it the fly's money, a +/− flash when it changes, and a cart when the fly stands in its buy zone during buy time.
- **Top right:** kill feed (who knocked out whom, with which weapon). Lines with the watched fly have a red frame.
- **Bottom left:** health and armor, the defuse kit, the fly's kills / knockouts and what it is doing. **Bottom right:** weapon, loaded / reserve rounds and the inventory (rifle, pistol, bite, bomb, kit).
- **Centre:** banners for match start, switching sides, GO, bomb planted and the round winner, plus a progress bar while the fly plants or defuses.
- **Damage report:** at the end of each round, and for six seconds after the watched fly is knocked out, a table under the banner lists every opponent with the damage the fly dealt and took that round, in how many hits. **KO** marks who knocked out whom.

**B** opens the buy menu for the watched fly: **1** Pistols, **2** Rifles, **3** Equipment, then the number of the item (**0** goes back, **Esc** or **B** closes; rows can also be clicked). It uses the same rules as the flies' own shop: only during buy time, inside the team's buy zone, on the ground, with enough money. Greyed items say why they cannot be bought. A purchase shows as "(you)" in the fly's last choice and in the event history. Hold **Tab** or press **Scores** for the scoreboard. It also opens when the match ends. Each team's flies are sorted by score (2 points per knockout, plant and defuse) with money, kills, deaths, MVP stars, equipment and health. A round strip shows who won each round and how: ✕ elimination, clock = time ran out, bomb = it went off, kit = defused. Click a row to watch that fly. The round MVP is the defuser, the planter of a bomb that went off, or else the winning fly with the most knockouts that round.

## Doomscrolling

Every fly carries a big phone with **FlyTube Shorts**, a made-up short-video app. The flies have names and personalities instead of numbers. Each team has one fly of each personality:

| Teal | Amber | Personality | What it does |
|---|---|---|---|
| Locked-in Fly | Tryhard Fly | Locked in | Does the important stuff. Only scrolls in buy time once it has shopped, between rounds or when it is out. Never during a live round. Aims 10% better. |
| Doomscroll Fly | Dopamine Fly | Doomscroller | Scrolls fast (1.5–4 s per short) until its dopamine tank is full, then **locks in** for 25 s: phone away, 30% faster, 35% better aim, plants and defuses 25% faster. Afterwards it crashes and scrolls again. |
| Brainrot Fly | Sigma Fly | Brainrotted | Phone out nearly all the time, even in a fight or with the bomb. Swipes in under 2 s, walks at a third of its speed while scrolling and rarely looks up, even when shot. |
| One-more Fly | Five-min Fly | Just one more | Only pulls the phone out when nobody is around, but always finishes the short before looking up. |
| Lurker Fly | Comment Fly | Lurker | Stops walking to scroll and reads the comments, so it holds corners for a long time. |

While a fly scrolls it cannot shoot, plant, defuse or buy. It holds the phone up to its face with both front legs. Its name tag says *scrolling* or *LOCKED IN* (with a gold ring on the floor). The HUD shows the watched fly's phone on the right (**P** hides it) and its dopamine tank above the health box. A toast appears whenever any fly locks in, and the scoreboard counts the shorts each fly watched this match.

**The algorithm.** Each fly's feed picks the next short from eight categories (lock-in edits, bomb tips, brainrot, sugar water ASMR, fly fails, rage bait, satisfying, clutch clips) by its own learned weights. Like the real ones, it learns from watch time: finished shorts raise a category, skipped ones lower it, and likes count extra. What a fly watches changes it. Brainrot raises its **brainrot** level (shorter attention span, more urge to scroll, up to 25% worse aim). Bomb tips and lock-in edits lower brainrot. Bomb tips build **bomb knowledge** (plants and defuses up to 20% faster). Enough lock-in edits make any fly lock in, even a brainrotted one. A fly also starts to like what it is shown. Every new short is a dopamine hit that goes to the fly's modeled brain as its appetitive (reward) input, so the FlyWire network learns from scrolling too.

**Scroll Lab.** *Menu → Scroll Lab → Open the lab* opens a separate room where all ten flies scroll nonstop and you train each fly's algorithm. Click a fly or use **[ ]**, then: **L** like, **N** not interested, **S** swipe, **1–8** search a category, **G** touch grass (12 s without the phone, lowers brainrot), **X** binge 50 shorts at once, **Backspace** reset the feed. The panel shows what the feed will serve next, how much the fly likes each category, its brainrot and bomb knowledge, and what that means in Bomb Defusal ("locks in after about 22 s of scrolling", aim and plant speed). Training carries into the next match. The algorithms, likes and habits are saved per fly in `experiments/doomscroll.json`. Doomscrolling can be switched off with the *Doomscrolling* match setting. The regression checks run with it off.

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

On Dust II a fly that reaches its site keeps moving. It walks between nearby points and stops briefly to hold an angle, or to shoot, because standing flies aim better. After 12 to 21 seconds at the site without seeing an enemy, an attacker moves to the bomb carrier's site. Defenders hold their sites until the plant, so both stay covered. Some flies stay put because their task needs it: the bomb carrier, an attacker going for a dropped bomb, and defenders at a planted bomb. In a 200-second sample of live rounds, the flies stood still 51% of the time before this change and 28% after it. A quarter of the remaining standing time is short stops to aim or hold an angle.

After a plant, a defender more than 9 units from the bomb flies there. It climbs straight up to the lowest height from which it can fly level over the roofs to the bomb, flies there at 1.5 times walking speed and drops down beside it. Each defender aims for its own spot on a small ring around the bomb, so they do not land on each other. If no straight flight is possible (for example under a roof or an arch), the defender walks and tries again every 1.5 seconds. If something blocks the flight, it walks instead. Closer defenders run to the bomb at full walking speed. Within 6 units of the bomb, a defender who sees an attacker stops and fights, while the time left is more than enough for the defuse. 700 simulated seconds on Dust II (`CounterflySim watch 700`):

| | Flies | Plants | Defuses |
|---|---|---:|---:|
| Before these changes | older flies | 6 | 1 |
| Walking only, final rules | newest flies (in the repository) | 6 | 0 |
| Retake flight | newest flies (in the repository) | 7 | 5 |

Walking only, defenders spent 70% of the time after a plant on the way to the bomb and 30% stuck on routes. None reached the bomb in time. With the retake flight, the time after a plant splits into climbing (23%), flying (28%), descending at the bomb (22%), walking (12%) and defusing (11%). Defenders started 11 defuses; 3 ended because the defender was knocked out. Defenders won 6 of the 8 rounds, so the retake may now be too strong. Flying is steered by these rules, not by the fly's brain.

The default learning profile gives each participant +1 or −1 for the round and +3 or −3 for the match. The actor gets +0.2 for a completed plant or defuse. Confirmed contact contributes at most +0.12 per round. Buying and repeatedly starting an interaction pay no learning reward. Shop credits, learning signals and manually applied interventions are separate.

Full Bomb Defusal checkpoints use `FWA-COUNTER-2`. They include individual neural and random state, participant identities, the current economy, clock, inventory and objective. Policy-only imports use `counterfly-defusal-policy-2` and discard incomplete eligibility traces. Control Point continues to use its own profiles and save formats. Its twelve participants, timed pickups, central RPG and mid-match respawns are covered by the original regression checks.

## Map and characters

The game loads the existing local Dust II arena with the map author's spawn areas, buy regions, two site volumes, brush collision and textures. Navigation uses walkable surface samples. The adapter renders the map geometry and materials. Walls that the original game draws fully transparent (invisible walls) and additive light effects keep their collision but are not drawn. Before, they showed as large black boxes. Following cameras hide other flies right at the lens: within 1.8 units in first person, and in the near half of the camera arm in the chase view. In first person the opponent being aimed at always stays visible. Decorative external GoldSrc models, sounds and other original-engine effects are outside this adapter. [Repository map](https://github.com/TheGlubi/Counterfly/blob/621b4c867cef65703123b8b6081080267d6bc50a/de_dust2_c2/cstrike/maps/de_dust2_cs2.bsp)

### First-person weapon

In first person the watched fly's own weapon shows at the lower right, using the same weapon models the flies carry (credits in [data/weapons/NOTICE.txt](data/weapons/NOTICE.txt)). It turns with the view, sways while the fly walks and kicks back when it fires.

The shared character uses the repository's NeuroMechFly anatomical meshes. The model importer assembles head, thorax, abdomen, eyes, mouthparts and antennae, mirrors the supplied left-side geometry, and fits the wings and articulated limbs to the arena rig. Two hind legs support the body. The front and middle appendages gesture, hold items or tuck. The game uses colored low-poly surfaces. [Repository fly models](https://github.com/TheGlubi/Counterfly/tree/4c684826df0d49618ee56a100bb7bfd7ae220d20/models/fly_lowpoly)

## Implementation and verification

The round controller and economy live in `src/CounterRound.cs`. Doomscrolling and the Scroll Lab are in `src/Doomscroll.cs` (personalities, feed, algorithm, effects), `src/DoomArt.cs` (phone and room meshes) and `src/DoomHud.cs` (phone screen, dopamine, lab panel). Decisions and learning are in `src/CounterPlay.cs`, configuration and map validation in `src/CounterMap.cs`, and map loading in `src/DustMap.cs` and `src/MapMaterials.cs`. The character renderer uses `src/Biped.cs`, `src/FlyModel.cs` and `data/fly-model/fly.mesh`. The native Windows executable is built from `src` using `Build.cmd`.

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
