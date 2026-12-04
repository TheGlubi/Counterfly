# What the flies simulate

[Persistent individual learning, training controls and baseline comparisons](TRAINING.md)

## Recorded wiring

The twelve Control Point instances and ten Bomb Defusal instances use the same adult female FAFB brain, FlyWire materialization 783 from October 2023. Each instance starts with a resting membrane state and its own deterministic random stream. The scan supplies anatomy and annotations. Live neural state, subjective experience, physiological parameters and individual life histories cannot be inferred from these files. [FlyWire release](https://flywire.ai/) · [Dorkenwald et al.](https://doi.org/10.1038/s41586-024-07558-y) · [Schlegel et al.](https://doi.org/10.1038/s41586-024-07686-5)

| Imported quantity | Count |
|---|---:|
| Neuron roster | 139,255 |
| Directed regional connectivity rows | 16,847,997 |
| Unique ordered neuron pairs | 15,091,983 |
| Anatomical synapses summed from all rows | 54,492,922 |
| Neurons without any incident edge | 616 |
| Omitted roster neurons | 0 |
| Missing classification rows | 0 |
| Neurons with empty neuron-level transmitter prediction | 19,658 |

The inputs are the Codex **neurons**, **classification** and **connections_no_threshold** tables. The last is the unthresholded Buhmann synapse product. Source generations, byte lengths and SHA-256 hashes are pinned in the manifest. The importer joins exact decimal root IDs, retains all regional rows, and sums counts per ordered presynaptic/postsynaptic pair, including self-connections. Isolated neurons retain a membrane state. Counts shown by thresholded search tools answer a different question. Binary IDs are unsigned 64-bit integers, with text IDs in the mapping file and reference reports. Treat root-ID columns as text in spreadsheet software. [FlyWire FAQ](https://codex.flywire.ai/faq) · [Codex FAFB downloads](https://codex.flywire.ai/api/download?dataset=fafb)

The graph holds independent arrays for anatomical count and signed weight basis. Each regional count contributes negatively for GABA or GLUT and positively for ACH, DA, OCT or SER. A modeled current impulse equals that signed sum times 0.10 mV. These signs simplify receptor-dependent effects. Every regional row has a transmitter label. On 3,373,460 rows it differs from the neuron's label, including empty neuron predictions. Input-population selection uses the neuron table. Transmission uses the regional product. Learning modifies a six-element vector per fly and leaves both anatomical arrays immutable.

## Neural dynamics

The reference is Shiu et al.'s current-based leaky integrate-and-fire model. We verified the example notebook at commit **91bdd1e7dcf193f3e7ca5a8933497fcef63b7960** points to the v630 completeness and connectivity files. FlyWire Arena builds both ends of every edge from the pinned v783 root IDs. The reference comparison creates v783 integer indices from the same roster and uses the authors' unmodified model.py. [Reference implementation](https://github.com/philshiu/Drosophila_brain_model/tree/91bdd1e7dcf193f3e7ca5a8933497fcef63b7960) · [Computational-model paper](https://doi.org/10.1038/s41586-024-07763-9)

Let v denote membrane potential above a −52 mV resting level, and g the decaying synaptic drive, also in mV. Between impulses, dv/dt = (g − v)/20 ms and dg/dt = −g/5 ms. Starting from v and g, the exact update after d milliseconds is

~~~text
v' = v exp(−d/20) + (g/3) [exp(−d/20) − exp(−d/5)]
g' = g exp(−d/5)
~~~

Spike detection uses a 1 ms grid and strict threshold v > 7 mV. A spike resets both states to zero. The 1.8 ms reference transmission delay and 2.2 ms refractory interval each become 2 ms. An input arriving while refractory is discarded. One private two-slot ring per fly stores spikes awaiting delivery. Threshold-capable neurons are advanced each tick. Other states advance analytically on arrival or observation. If both v and g are below threshold, evolution between events cannot cross the threshold from below. Inactive tails beyond 4,096 ms are zeroed. The implementation uses float32 state, float64 decay tables, a ±20,000 mV current clamp and no dense adjacency matrix.

Sensory events directly trigger a spike with probability 0.14 × cue each millisecond, subject to the same refractory rule. Shiu's example uses Poisson voltage input and removes refractoriness from its driven neurons. The published synaptic gain is 0.275 mV. In this arena's broad sensory stimulation assay it yielded sustained activity and took 53.04 wall seconds for 3 simulated seconds across twelve flies. A common gain of 0.10 mV gave 9.01 wall seconds on the same full graph. Both measurements are retained. This gain is an engineering choice. It has no fitted correspondence to an individual fly.

## Sensory observations and readouts

Each world step takes a common snapshot of positions. The body senses a central patch cue in competition, the nearest active neighbor within 7 mm, contact within the configured reach and its own modeled nociception. Opponents' health, intent, weights and energy are unavailable to the decoder. Left/right channels use the sine of the cue bearing relative to the body's heading. Intensity falls linearly with distance. The patch cue reaches zero at 12 mm. Background visual and odor drive permits exploration.

| Channel | Encoded intensity, bounded by 0 and 1 | Input annotation |
|---|---|---|
| Odor L / R | 0.08 + patch intensity × (0.48 ± 0.42 sin bearing) | Left/right sensory, olfactory |
| Neighbor L / R | 0.04 + proximity × (0.50 ± 0.48 sin bearing) | Left/right sensory, visual |
| Contact | 1 inside contact reach, else 0 | Sensory, mechanosensory |
| Nociceptive proxy | Current nociceptive intensity | Separate subset of sensory, mechanosensory |

For each channel, the importer selects 64 evenly spaced indices from the eligible cholinergic annotated class in file order, restricted to cells with outgoing edges. Touch and nociceptive input use disjoint even/odd candidate lists. Each readout uses the 16 distinct available postsynaptic targets receiving the greatest positive aggregate signed input from its group. The selection excludes all input cells and previously assigned outputs. Exact root IDs, classification, side, role and input strength appear in **data/mappings.csv**. This procedure identifies anatomically connected reporter populations. Interpreting them as bearing, contact or aversion signals is an engineered mapping. In particular the nociceptive proxy has no validated pain-circuit identity.

Readouts sample the mean positive membrane offset divided by 7 mV, clipped to [0,1], with value 1 during the post-spike refractory interval. Each passes through a 30 ms exponential filter. Its activity can therefore contain both subthreshold and spiking contributions, including input from elsewhere in the full graph.

Every 20 ms the controller uses six filtered neural values s and learned weights w. Steering combines 1.8 × (odor L − R) and 2.8 × (neighbor L − R), clips the sum to [−1,1], and applies up to 6 rad/s plus a per-fly exploratory turn. Forward speed scales with min(1, 2.1 × sum(s)), configured walking speed, the 0.65 default movement multiplier, damage and fatigue. Withdrawal reverses the drive. Actions are sampled at 160 ms intervals, with a rest override when the readout sum is negligible. A contact-weighted approach probability is

~~~text
P = clip(0.48 + 2.2 × dot(w,s) + 1.4 × (s_touch − s_noci), 0, 1)
~~~

If nociceptive or touch readout crosses its decoder threshold, a private random draw exceeding P produces withdrawal. Otherwise an elevated touch signal can produce engagement with probability P. Low energy and high fatigue allow rest. The world checks actual contact before resolving any hit. The readout ablation tests exercise these same decoder functions.

## Nociception and learning

Damaging contact adds physical damage to [0,100]. A separate nociceptive impulse H = clip(damage / NociScale, 0, 1) enters N = clip(N × exp(−dt/NociTau) + H, 0, 1). Defaults are 18 damage points and a 0.6 s time constant. N drives mechanosensory input on the next world interval. Fatigue has its own [0,1] state and controls speed and rest. Persistent learned aversion resides in w. The model has acute sensory persistence and associative learning. Chronic injury-induced sensitization, degenerating sensory nerves, and the biological mechanisms studied in adult flies are outside its scope. [Adult fly nociceptive sensitization study](https://pmc.ncbi.nlm.nih.gov/articles/PMC6620091/)

At each 20 ms boundary, the outcome produces an appetitive impulse A = clip(HitReward × successful hits + FoodReward × food units + eligible city hold reward, 0, 1), and an aversive impulse H as above. Fly Controls can modulate the effective positive impulse for one individual and independently change its visual sensory gain through modeled stress/arousal. See [the channel equations and lifecycle](FLY-CONTROLS.md). The inspector's appetitive and aversive traces accumulate the effective impulses separately, decay exponentially with default constants 0.45 s and 0.65 s respectively, and clip to [0,1]. The plasticity rule uses the **current impulses**. Each readout has its own eligibility e and learned coefficient w.

~~~text
e ← exp(−0.02/0.8) × e + (1 − exp(−0.02/0.8)) × min(1, 4s)
w ← clip(w + LearningRate × (A − H) × e, −1, 1)
~~~

Disabling learning freezes w. Resetting a fly clears w and e. Copying learned state transfers w. A checkpoint preserves both. An aversive outcome decreases approach preference for subsequent overlapping readout activity. Generalization to other cues is possible with only six features. Controlled conditioning drove the approach probability to its lower bound under the tested schedule.

Distinct appetitive and aversive reinforcement channels are motivated by evidence for heterogeneous dopamine pathways. These arena signals are generic outcome modulators. They are computed by arena rules and have no biochemical concentration units. DA-labeled edges participate in ordinary recurrent transmission. The model does not assign all DA-labeled cells a reward meaning or inject either outcome directly into them. The app cannot establish subjective pain, pleasure or consciousness. [Dopaminergic reversal-learning study](https://doi.org/10.1038/s41467-021-21388-w)

## Body, arena and time

The chamber floor is a disk, with body position and heading in the horizontal plane. Bodies move in millimeters, reflect at the wall and resolve overlap with symmetric position corrections. Damage slows forward movement. Each fly spends energy when active, recovers it at rest, and accumulates fatigue while active or attacking. A competition fly also repairs physical damage at rest. Food is divided evenly each interval. Combat collects all eligible hit intents before applying damage to the targets, so simultaneous contact can affect both participants. Bounds and units for balance settings appear in Match setup.

The mesh renderer projects local 3D body geometry through an orbit camera, with separate eyes, antennae, six articulated leg drawings and paired translucent wings. Limb phases follow simulated time and body speed. The current game also models free flight, landing and equipped movement. The additional encoders, readouts and game controllers are described in the [flight and equipment guide](FLIGHT-AND-EQUIPMENT.md). The FAFB brain lacks the ventral nerve cord. The arena supplies sensory encoding, movement control, limbs and collision mechanics. The outcomes of simulated contests reflect these custom choices. [Eon team's explanation of embodiment limitations](https://eon.systems/updates/embodied-brain-emulation)

All brains finish their twenty neural ticks before the world advances. Private state includes membrane and synaptic variables, refractory timestamps, spike queues, random state, signals, eligibility and weights. Only the immutable graph is shared. The render thread reads snapshots independently. Per-fly parallel scheduling does not change the order of additions within a fly. Numerical precision, framework and processor differences can affect threshold crossings. Exact continuation was tested on the same backend and machine.

## Attribution and terms

The FlyWire Consortium and the authors of the FAFB reconstruction and annotations provide the empirical data. The source tables and derived graph/mappings are distributed under **Creative Commons Attribution–NonCommercial 4.0 International**. This application aggregates regions, computes effective signs and supplies new mappings. Retain the credits and terms when sharing the data. [FlyWire citation guidelines](https://flywire.ai/guidelines) · [CC BY-NC 4.0](https://creativecommons.org/licenses/by-nc/4.0/)

The unmodified validation reference model is copyright 2023 Philip Shiu and Nico Spiller and is supplied under MIT with its license in **validation/reference/LICENSE**. The Windows simulation and procedural artwork were implemented for this application.
