# Individual training in FlyWire Arena

To train Bomb Defusal batches without the game window, use [Counterfly Sim](COUNTERFLY-SIM.md) (**Train Counterfly.cmd**, or `./counterfly.sh train` on Linux).

Choose **Silt Crossing** or **Market Square** and start a match. The header shows whether learning is on. Open **Training** to change it. The six-versus-six game uses the same flight, equipment, 1 ms neural integration and 20 ms world steps during training and ordinary play.

## Train, stop and save

1. In **Training**, choose a match count and simulated seconds per match. **Fast training** skips rendering and pacing delays. With it unchecked, the training clock requests ordinary 1× playback.
2. Press **Train multiple matches**. The app pauses the watched world, writes its full recovery checkpoint and preserves an immutable pre-training reference. The batch uses copies of the same twelve individuals, increments the seed each episode and alternates their physical spawn sides.
3. **Stop training** finishes the current world step and saves the in-progress match and trainer state. **Resume batch** continues that match. Each committed save has its own policy and full checkpoint. An atomically replaced batch manifest identifies the matching pair.
4. At completion or stop, compatible learned parameters return to the watched roster. The watched clock, ammunition, lives, interventions and reward budgets stay where they were. **Open saved batch** reads a previous batch's `batch.json`. A batch from different individuals keeps its results in its own folder.
5. **Evaluate saved batch** runs isolated, learning-disabled copies against the saved reference. The panel shows wins, losses, draws and mean objective score difference. **Advanced** shows the selected fly's reward components, remaining combat budgets, action counts, number of policy updates and size of its most recent update.

**Save training** writes a portable `.fwpolicy` file for the entire roster. **Load training** installs the learned behavior at a world-step boundary and clears partial training context. It preserves the current individuals and all match state. When the saved IDs differ, the app asks before transferring by fly number. Use **Advanced → Experiment → Save checkpoint** for an exact resumable world snapshot, including neural dynamics, random streams, trainer traces, score history and pending effects. Old world checkpoints start with a new task readout and retain their original learned weights.

The normal app saves the active roster's portable policy on match completion and orderly exit, and reloads it at startup. A portable save contains individual identities, task weights, readout random state, legacy weights, training counters, recorded settings, manual-control settings and compatibility metadata. Live policy imports preserve the current manual controls. A full checkpoint preserves an interrupted episode's accumulated gradient. Resetting the selected fly's learned state in **Advanced** is separate from clearing its manual signals.

## What learns

Each fly has private neuron state on the shared FlyWire connectivity. Its six filtered neural features represent left/right odor, left/right visual activity, touch and nociceptive input. The original learner uses recent feature activity as eligibility and changes six bounded decoder gains according to the positive teaching input minus the aversive input. The stress control changes visual input gain. A dopamine-related override changes the local teaching input. The local trainer keeps its original bounds of −1 to +1. The final control-point configuration applies 5% of the configured local learning rate. Other modes retain the original scale.

The new readout adds **twelve bounded coefficients per fly**, six for a ground decision and six for an airborne decision. Its inputs are the six neural features multiplied by three and clipped to 0–1. A sigmoid samples a choice from the fly's private random stream. The starting logits are 1.1 for advancing and −0.25 for beginning a descent. An active grounded fly already approaching the point can advance or briefly wait. An airborne fly over the objective can start landing or leave flight to its usual controller. Choices are at least 0.5 simulated seconds apart. Ineligible states and near-silent neural activity suppress the readout. Existing path following, sensory visibility and action controllers enforce game validity.

The task learner uses an episodic stochastic policy-gradient update. Each accepted choice contributes its log-probability gradient to that individual's eligibility trace. At each 20 ms step the trace decays by exp(−0.02/12). Each signed task reward contributes to the episode gradient. At a genuine match end, the readout applies 0.025 times that gradient, clipped to ±0.18 per coefficient per episode. Each coefficient stays within ±2. The optimizer uses plain gradient ascent with no momentum, normalization or replay buffer. The imported anatomical connections are fixed.

Task credit spans respawns within a single match. A projectile carries the originating fly, life, shot, decision number, trace and trainer generation. Its eventual contributor share uses that originating trace. Loading a different policy, resetting learning or toggling learning starts a new trainer generation, so old events can still appear in the ledger without updating a replacement policy. Turning learning off discards the unfinished task gradient and freezes both trainable readouts. Aborting an episode discards uncommitted task gradients and pays no terminal reward. Pausing freezes both gameplay and learning.

## Signed rewards

| Authoritative event | Per-fly task reward |
|---|---|
| Enemy knockout | One +1 budget split proportionally among contributors to that life, using accepted enemy damage and excluding overkill |
| Own knockout | −1 |
| Holding an uncontested zone | +1 per simulated second for each active fly inside, in addition to its team's score reward |
| Objective score increase | For every roster member, including waiting flies, 2 × (own score increase − opposing score increase) ÷ configured score target |
| Match win / loss / draw | +10 / −10 / 0 per team member |

Positive knockout credit has a +3 cap per individual per match. Knockout penalties have a separate −3 cap. Unused credit after an individual cap is discarded. The simulation's accepted hit order determines how much damage remains before the knockout threshold. Friendly and self damage earn no contributor share. Firing, surviving, crossing the capture boundary and operating the UI earn no task reward. Manual overrides can influence behavior and subsequent outcomes. They cannot create game events or directly credit the reward ledger.

The batch writes a record per completed episode with the match ID, configuration, individual roster, intervention history, task totals and raw/applied events. Consecutive scoring ticks for one team are compressed into inclusive frame ranges. A match ID with a frame, life or shot number identifies the corresponding world event. All values are numerical signals in a custom learning model.

## What the first comparison found

The final run trained all twelve individuals for three 24-second Silt Crossing episodes using seeds 784–786. That was **72 simulated seconds in 66.56 wall seconds** of headless stepping. All twelve readouts changed in all three episodes. The comparison then ran eight separate 24-second matches, four per condition. Each of the two six-fly cohorts faced the same frozen reference opponents from both spawn sides, using seeds 9107 and 9108. Both conditions used matching initial policy random streams, game settings and natural intervention settings. The reference never trained during evaluation.

| Four games per condition | Pre-training | Trained |
|---|---:|---:|
| Wins / losses / draws | 1 / 3 / 0 | 0 / 4 / 0 |
| Mean candidate score minus opponent score | +0.055 | −12.47 |
| Time in the point, summed over candidate flies | 192.54 fly-seconds | 44.90 fly-seconds |
| Knockouts suffered by candidate flies | 8 | 1 |
| Applied enemy knockout credit | +9 | +10 |
| Applied own knockout penalties | −8 | −1 |
| Applied objective reward | +0.022 | −4.988 |
| Applied terminal reward | −120 | −240 |

**The trained roster performed worse on the measured objective.** An earlier three-episode run at the original local learning rate drove some local weights close to −1. Its trained roster spent just 7.94 fly-seconds in the point and averaged −19.03 in score difference. Reducing the local rate improved participation on the same comparison cases. It did not restore baseline performance. Task updates stayed within bounds, and the final trained cohorts still chose both advancing and waiting. Avoiding knockouts gave them better local combat totals while losing control of the objective. These short, reused comparison cases on one map cannot establish broader generalization.

The watched verification used twelve flies at requested 1× playback. It achieved **0.94 simulated seconds per wall second** while rendering **36.2 FPS**, with a 25.3 ms median frame interval and 34.5 ms 95th percentile. It observed 28 takeoffs, 79 shots and 76 objective choices. A separate UI exercise stopped and resumed a two-match batch, round-tripped its policy, checked the watched frame and ammunition, and opened the panel in a smaller window.

[Learning checks](validation/learning-checks.json) · Watched performance · Batch UI check · Training panel · Comparison panel

Four additional isolated games tested only the new objective readout while holding the six older local-feedback gains at their reference values. This roster won two and lost two, averaged −0.795 in score difference and occupied the point for 184.28 fly-seconds. Most of the participation loss occurred when both learned pathways were used together. The mixed result for the objective readout alone also falls short of evidence for a reliable benefit.

Trained roster · Pre-training roster · Final batch · Matched evaluations · Readout-only comparison · First comparison
