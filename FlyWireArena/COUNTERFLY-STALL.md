# Counterfly stall repair

Open **Play Bomb Defusal** to start Dust II. The game follows a fly as the match opens. **Previous** and **Next** switch flies, **F** switches between Follow and Overview, and **Space** pauses. **Advanced** shows the selected fly’s route state, time blocked, simulation tick and worker status.

## What stopped

I reproduced the report in instrumented Windows builds using saved Defusal weights and the standard 15-second buy freeze. In both runs the simulated clock reached 15.02 seconds, the game entered Live, and all ten flies started moving. Learning enabled and disabled produced the same early behavior. The worker continued advancing the game and producing neural spikes during the stall.

With learning on, nine flies showed meaningful horizontal movement near 20 simulated seconds, five near 30 seconds, one near 45 seconds, and none near 55 seconds. At the 55-second sample, eight still had movement commands and seven were almost motionless in Landing. These are overlapping observations. The trace’s movement threshold is 0.20 arena units between samples. The original run reached 59.12 simulated seconds in 60.88 wall-clock seconds.

The old route selector chose waypoints using a clear line from the fly’s center to an approximate ground sample. The body sweep and step rules could reject the same move. A fly with no visible waypoint also steered directly toward the goal through intervening geometry. Entering a site’s horizontal bounds could stop travel and force landing without checking the landing floor or body clearance. Those conditions left flies repeatedly pushing at corners or holding a descent that could not complete.

## Controller changes

- The route table keeps the existing map geometry and uses the game’s body sweep to check ground links. It also records clearance-checked crossings that require flight. The flight controller still waits for a neural takeoff and uses the existing flight integration and world ceiling. All ten start positions connect to both sites.
- The executor holds a waypoint while it makes progress. A waypoint that fails to improve by at least 0.19 units within 2.4 simulated seconds is discarded. Replanning searches reachable connectors and penalizes crowding. Waiting for a crossing is bounded to 4 simulated seconds. Failed connectors retry with backoff and produce a diagnostic event on the fourth failure.
- The site arrival check includes landing-floor height and clearance. A descent blocked by geometry can return to airborne travel and look for a valid route. Crowd separation moves the other fly when an interaction owns a stationary position.
- Legal shop and objective actions have separate neural readouts. The legality mask filters unavailable actions before the choice. A valid plant or defuse continues until it completes or its existing rules invalidate it. The controller does not silently restart the timer.
- The Advanced panel reads the simulation without waiting for the worker. Unexpected worker silence or an error records the latest 90 one-second samples in `validation/latest-counter-diagnostics.json`. It ignores an intentional pause. A worker exception keeps the interface available for starting a new match or loading a saved checkpoint.

## Training

Open **Training → Train Bomb Defusal** from a Defusal match. **Stop training** stops between simulation steps. The curriculum saves completed episodes atomically and resumes from the last completed episode. Full-match batch training saves matching world and policy files when interrupted. **Open saved batch** takes the batch’s `batch.json`. **Save training** and **Load training** export and import a chosen policy without changing a fly’s in-match inventory or position.

The measured run started from a separate post-fix policy. A new training batch saves its own starting policy before changing weights. Older Defusal policies keep their six existing weights and initialize the two added readouts to zero. Each readout uses the fly’s own six normalized neural features and an intercept. The legal shop and interaction heads have separate eligibility traces with a 105-second decay. Round and match rewards still come from the game’s outcome ledger. Training demonstrations supply legal acceptance actions only in isolated exercises. Their neural features are saved by fly identity. Deployed choices come from the readouts.

The curriculum starts with movement and purchases in the existing Chamber test scene. The default gate requires at least two of four episodes to show at least seven flies traveling 1.5 units or more. It requires at least two episodes with five or more purchases and no rejected shop transactions. Plant and defuse practice then require at least eight completions each in ten controlled opportunities. The short-match gate uses two held-out seeds, swapped roles and a frozen reference. The candidate must improve the round-score difference in at least three of four comparisons, worsen none, and keep movement and route checks passing to advance to full matches. Short exercises change the map and round length. The head-to-head runs freeze learning and hold interventions and combat rules fixed between paired conditions.

The ordinary full-match stage uses the baseline match configuration, including buying, money, ammunition and movement accuracy. A saved candidate never replaces the active policy automatically. Keep the last reliable policy and load a candidate explicitly from the Training panel if you want to inspect it.

The defuse replay at seed 3574 showed a different problem from the navigation stall. The fly took the legal defuse action but was knocked out at 2.64 simulated seconds, before the ten-second interaction could finish. Training the action-acceptance weight cannot prevent that interruption. [Defuse replay](validation/defuse-replay-3574.json)

Match pairs share a seed cluster across opening roles, and rounds within each match share learners and economy. These comparisons are too small for a precise generalization estimate. The report includes both clusters and all raw paired scores. [Demonstration learning](https://proceedings.mlr.press/v15/ross11a.html) · [Evaluation with few reproducible runs](https://arxiv.org/abs/2108.13264)

## Verification files

| Normal-timing Dust II | Seed 783, learning on | Seed 784, learning off with roles swapped |
|---|---:|---:|
| Simulated time | 285.48 s | 286.28 s |
| Wall time under concurrent test load | 449.73 s | 448.17 s |
| Completed rounds | 3 | 3 |
| Published world steps | 14,274 | 14,314 |
| Plants | 2 | 3 |
| Defuses | 0 | 0 |
| Connector retry-budget events | 2 | 2 |

The learning-on run paused, saved and restored immediately before the first Live transition. The normal-timing runs use the gameplay values in settings.json and the unchanged map geometry and textures. The learning-on probe stopped while round four was live. The learning-off probe stopped during the third result screen. Each completed its observation window with continuing animation and no worker exception. The navigation retry events were concentrated in one fly per run. The first completed rounds in the learning-on run ended at 57.24 and 155.48 simulated seconds, and Buy reopened at 62.22 and 160.44 seconds.

The separate graphics capture measured 16.39 ms median and 41.30 ms at the 95th percentile for drawing, and 30.18 ms median frame interval. It captured 734 frames while simulation advanced 12 seconds in 26.67 wall seconds under concurrent load. The route, Defusal boundary, and existing Control Point checks all passed.

The first curriculum ran 24 episodes and recorded 210 assisted examples and 210 supervised updates, plus the existing round-outcome updates. It simulated 453.40 seconds over 845.7 seconds of headless wall time under concurrent load on a Ryzen AI 7 PRO 350 with 16 logical processors. The small supervised updater accounted for under 1 ms across the run. Movement and shop each passed 4 of 4 exercises. Planting passed 10 of 10 controlled opportunities and defusing passed 3 of 10. The objective gate requires 8 of 10. The saved candidate remains provisional. Normal-timing Dust II verification used the post-fix baseline.

Frozen evaluation ran eight shortened games in four pairs. Each condition won four attacker rounds and three defender rounds, planted four times, and had zero defuses, rejected legal shop transactions or exhausted route retries. The candidate improved one paired score, worsened one and tied two. Its mean change was zero rounds, with cluster means ranging from −1 to +1 by seed. That leaves performance on full regulation matches unverified, and the candidate was not promoted. Evaluation advanced 218.76 simulated seconds in 153.64 wall seconds, at 1.42× real time. [Paired results](validation/paired-evaluation.json) · Provisional candidate

- [Spawn and site route checks](validation/counter-route-checks.json)
- [Round and checkpoint checks](validation/defusal-rules.json)
- [Drawing measurements](validation/counter-dust-render.json)
- [Paired outcomes](validation/paired-evaluation.json) and [comparison summary](validation/comparison-summary.json)
