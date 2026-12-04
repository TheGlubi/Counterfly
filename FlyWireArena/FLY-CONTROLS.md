# Adjust one fly

Select a fly in the scene or roster and open **Fly controls**. The first line names the individual and team. The selected signal shows its current effective value, and the roster marks every fly with an active or queued manual change.

## What the two channels change

| Channel | Natural value | Where the effective value goes |
|---|---|---|
| Dopamine-related modulation | The fly's positive teaching impulse for the current 20 ms interval. A successful contact, food in competition, or sole-team point holding in the city can contribute. | The fly's appetitive trace and learning rule receive the effective impulse. Its separate aversive input continues to reflect contact received. When learning is enabled, the difference between these inputs adjusts six bounded decoder weights according to recent activity. |
| Modeled stress/arousal | A custom state that follows a weighted sum of nearby visible opponent proximity (0.55), current nociceptive input (0.35), and fatigue (0.10), with a 1.2 s exponential time constant. In non-team modes, any other visible fly can qualify. | Immediately before neural integration, the left and right visual inputs are multiplied by one plus 0.35 times effective arousal. Both inputs are capped at 1. The ordinary neural readouts and action selection then run. |

Both channels use normalized model units from 0 to 1. The dopamine-related channel represents one modeled learning function. The scan supplies anatomical connectivity. Sensory encoding, learning impulses, decoder plasticity, and the stress/arousal equation are simulation assumptions. Body damage produces a nociceptive input and can change subsequent action selection. These observations describe the simulation's response to contact. They cannot establish a subjective feeling.

Fly research distinguishes different dopaminergic roles in learning and documents species-specific responses to stress. The visual-gain formula and its coefficients are our design choices. [Dopaminergic mechanisms in aversive-memory updating](https://www.nature.com/articles/s41467-021-21388-w) · [Dopamine and octopamine metabolism under stress](https://pubmed.ncbi.nlm.nih.gov/27754851/) · [Predator stress in fruit flies](https://pmc.ncbi.nlm.nih.gov/articles/PMC10320345/)

## Make or remove an adjustment

1. Choose **Dopamine-related learning** or **Modeled stress / arousal**.
2. Choose **Temporary** for a signed change from −1 to +1. Set its duration in simulated seconds (0.02–600). The change fades linearly to zero. Choose **Until reset** to hold an absolute value from 0 to 1.
3. Press **Apply**. The setting goes to the selected individual at the next 20 ms world step. While paused, use **Advanced → Step 20 ms** or **Resume**. The status shows whether the setting is queued, active or back under natural control.
4. Open **More details** for the natural input, draft effective value, units and individual identifier. The effective signal stays within 0–1. Selecting a different fly loads that individual's setting. Editing a draft or closing the panel leaves the simulation alone.
5. **Remove this change** restores the selected signal. **Clear manual changes** restores both signals for this fly and preserves its learning. To erase its learned weights, use **Advanced → Experiment → Reset learned state**.

During a respawn wait the body receives no new sensory or learning inputs. **More details** identifies the waiting body as inactive. The natural arousal state relaxes, pulse timers continue, and persistent overrides follow the returning individual. After respawn the natural transient body readings start fresh.

## Matches and records

**Menu → Start match** resets the bodies and keeps the roster, its interventions and learned weights. In **Menu → Settings**, **Reset interventions** clears controls and **Keep learned weights** governs memory independently. Leaving both intervention and roster options unchecked preserves active and pending edits and the remaining pulse length when the match clock returns to zero. **Use new individuals** assigns fresh identities and starts them with natural controls and new learning.

**Advanced → Experiment → Save checkpoint** and **Resume checkpoint** preserve the match, individual identities, learning, interventions, pending edits, remaining simulated time and match initialization policy. Older checkpoints load with natural controls. **Export run & statistics** writes the configuration, all possible team spawn slots, and current individual inputs to **run.json**. **interventions.json** records committed changes and expirations with the individual, old and new setting, simulation step and timestamp within that match. Its mode numbers are 0 for Natural, 1 for Temporary and 2 for Persistent.

## Pacing and city size

| Setting | Previous | Expanded city |
|---|---:|---:|
| Requested playback | 1× | 1× |
| Neural / world step | 1 ms / 20 ms | 1 ms / 20 ms |
| Body movement multiplier | 1 | 0.65 |
| Full-drive walking speed | 9 mm/s | 5.85 mm/s |
| Damage per successful contact | 12 | 8 |
| Minimum time between contacts by one fly | 0.55 s | 0.70 s |
| Ground dimensions | 42 × 28 mm | 84 × 56 mm |
| Enclosed ground footprint | 1,176 mm² | 4,704 mm² |
| Unbuilt ground, subtracting building footprints | 863.24 mm² | 3,478.24 mm² |
| Building blocks | 14 | 52 |
| Normal initial team spawn x | ±16 mm | ±25 mm |

All physical walking speeds, including withdrawal, use the multiplier. Turning and camera controls retain their original clocks. The world rounds contact intervals up to full 20 ms steps. **Menu → Settings → Restore prior pace → Start match** restores all three previous pacing values. The two teams of six still contest one point. Default respawn is 5 s, scoring is 1 point/s of sole occupancy, and the finish is 120 points or the 600 s time limit. The chase arm supports requested distances of 4–27 mm and defaults to 9 mm. It shortens at nearby buildings.

## Controlled checks

With the same movement input, speed measured 9.00 and 5.85 mm/s. Holding contact spacing and attack intent fixed, the production contact, fatigue, energy and damage rules took 4.48 and 8.40 simulated seconds from the first tag to knockout, a 1.875× increase. Autonomous encounters include retreats, misses, additional opponents and fatigue.

In two matched 30-step simulations, one fly received an appetitive override of 0.075 and arousal of 1. Its natural appetitive input was zero. Visual input rose from 0.0400 to 0.0540, the spike count changed from 28,761 to 28,910, and its largest learned coefficient reached 0.1984. The corresponding other fly's neural readouts, spike count and learned coefficients matched across runs. The graph remained shared and read-only. The checks also exercised clamping, rejection of nonfinite input, pulse replacement and expiry, retention of experience, pause, checkpoint continuation, respawn and roster replacement.

Collision checks connected every valid cell center on a 0.5 mm raster to the point, exercised twenty outer-district routes with the body solver, and tested escape along building walls. Both teams used the north and south approaches. The raster tests describe reachability at that resolution. Local neural decisions still determine whether a fly follows a route.

**Validate.cmd** runs the neural, city and intervention checks. Their results are in state-checks.json, [city-rules.json](validation/city-rules.json) and [checks.json](validation/checks.json).


## Autonomous matches

Three twelve-fly matches per build used seeds 783, 784 and 785. Each ran for 90 simulated seconds with ordinary team, learning, scoring and respawn rules. The starting build was measured from its original code. Travel is each individual's first arrival at the point. Encounter duration is the time from a body's first damaging contact that life to its knockout, including breaks in contact and hits from multiple opponents. Lives still active at timeout have no completed duration.

| Across the three matches | Earlier city | Expanded city |
|---|---:|---:|
| Individuals reaching the point | 36 / 36 | 36 / 36 |
| Median time from spawn to first entry | 1.56 s | 3.87 s |
| Median time from first damage to knockout | 7.70 s | 12.96 s |
| Completed encounters | 41 | 24 |
| Successful contacts | 399 | 385 |
| Respawns before timeout | 36 | 22 |
| Entries into withdrawal | 1,881 | 2,354 |
| Entries into rest | 804 | 866 |
| Resting steps in which energy increased | 12,504 | 12,568 |

The median completed encounter lasted 1.68 times as long. Expanded-city encounters ranged from 4.20 to 70.74 s. These measurements cover three seeds and combine the effects of placement, physical pacing, and the new natural arousal channel. Earlier match records · Expanded-city match records

## Earlier city release performance

Current graphics measurements are in the [visual update](VISUAL-UPDATE.md).

The 36-second seed-784 match requested 1× playback. It took 62.93 wall seconds, achieved 0.572 simulated seconds per wall second, averaged 10.52 rendered FPS and peaked at 553 MiB of process working memory. The full graph had 139,255 neurons and 15,091,983 directed pairs per fly, with twelve independent instances. Active brains integrated 20 one-millisecond steps per world interval. Waiting brains resumed after respawn. This is one desktop measurement. A previously open Arena window remained on the machine.

The on-screen run recorded 82 successful contacts, six knockouts and three respawns before timeout. Nine flies occupied the point at once. Both teams contested it and Team B won 23.18 to 0.04. The spectator followed the same individual through knockout and return. The controls-window test applied an override through the displayed button, switched individuals, stepped the experiment and compared the visible effective value to the learning input. Performance record · Run metadata · Fly Controls window
