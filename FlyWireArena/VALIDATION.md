# Validation on the delivery machine

[Persistent individual learning, training controls and baseline comparisons](TRAINING.md)

[Current flight, equipment, controls and match results](FLIGHT-AND-EQUIPMENT.md)

[Current graphics, match workflows and before/after screenshots](VISUAL-UPDATE.md)

## Twelve-fly simulation update

In two matched Silt Crossing runs on this PC, seed 784 played for 36 simulated seconds with the window open at 1324 × 653 scene resolution, 4× edge smoothing and 1× requested speed. The earlier solver took 59.11 wall seconds (0.61×). The updated solver took 36.00 wall seconds (1.00×). Rendering averaged 39.5 and 39.4 FPS respectively.

The earlier solver spent 8.27 of 8.30 seconds in the parallel neural updates during a separate uncapped five-second sample. The updated solver keeps the voltage, current and last-update time for each neuron together in memory and reduces repeated work on each arriving connection. The uncapped sample took 3.80 wall seconds after the change. Each active fly still integrates twenty 1 ms updates per world step.

All twelve serialized brain states, body states and control-point state matched across the visible runs. Both runs counted 64 contacts and two respawns. An older city checkpoint loaded identically in both builds and matched again after 25 more world steps. Playback speed depends on the match and PC load. Recorded timings and brain-state checksums

The [Silt Crossing report](TRENCHES.md) covers the trench release, including live screenshots, map switching, backward compatibility and graphics measurements.

For the expanded city, the current physical pacing, the twelve-fly window benchmark and the individual interventions, see [the new measurements and tests](FLY-CONTROLS.md). The original validation below describes the earlier releases.


The packaged Windows launcher opened a responding **FlyWire Arena** window. The executable also ran the actual spectator form in both modes with twelve independent instances. The artifacts below are software and numerical checks. Their scope is the implemented simulator.

## Twelve-fly measurements

The machine has an AMD Ryzen AI 7 PRO 350, 16 logical processors, 29.65 GiB of OS-visible physical RAM and Radeon 860M integrated graphics. Windows reports 2 GiB of adapter memory. Neural integration and 3D geometry rendering use the CPU. The graphics compositor is managed by Windows.

| Spectator run | Simulated time | Wall time | Achieved | Mean rendered FPS | Peak process working set |
|---|---:|---:|---:|---:|---:|
| Resource competition | 8.02 s | 21.36 s | 0.376× | 14.7 | 282.9 MiB |
| Arena combat | 8.00 s | 3.02 s | 2.649× | 21.9 | 292.1 MiB |

Both runs requested 4× to measure available throughput. The neural step was 1 ms, with 20 ms physics steps. Pausing can allow an in-flight world interval to finish. The export and measurement use the state after that boundary. FPS uses arena paints over the measured interval. Memory is the process lifetime high-water mark and includes the graph, private states, UI and retained managed allocations.

The primary adapter's **DXGI QueryVideoMemoryInfo** returned a sampled local peak of **0 bytes** and a nonlocal peak of **0 bytes** for this process. There were 36 successful samples over the full GUI check. The software renderer uses system RAM. Other processes' desktop-composition allocations are outside these process counters. [Microsoft DXGI accounting](https://learn.microsoft.com/en-us/windows/win32/api/dxgi1_4/nf-dxgi1_4-idxgiadapter3-queryvideomemoryinfo)

Competition retained all twelve participants and resolved 58 contact hits. The combat check used the same population, retained learned weights across the world reset, and set an eight-second timer. It resolved 53 hits, ended with nine standing, and ranked F07 first. The ordinary combat default is 90 seconds. The mode, sensory load, activity, retired participants and machine load affect speed. These short runs characterize the observed settings. They do not establish a long-run average or a guaranteed frame rate.

**Evidence files** include gui-performance.json, hardware.json, launcher-check.json and both screenshots in the validation directory. The **competition** and **combat** subfolders contain exact settings, event histories and individual statistics. The separate early-benchmark.json and benchmark-reference-gain.json retain the three-second headless comparison between the selected synaptic gain and the published example gain.

## Focused checks

| Check | Result and scope |
|---|---|
| Data integrity | The audit verified all three pinned input hashes, the graph and mapping hashes, and every exact root ID against the raw neuron roster. An independent pass summed all 16,847,997 regional rows. It re-aggregated complete outgoing rows for 96 seeded presynaptic cells, verifying direction, anatomical counts and signed sums for 10,505 directed pairs. Native checks verified sorted unique targets, valid indices and totals across every row. |
| Controlled stimulation | Real excitatory and inhibitory sources drove one common target. Two forced spikes produced a +0.22042 mV peak and −0.13972 mV minimum above rest. A repeated pulse during the refractory interval was blocked. A pulse at 5 ms reached its target after the configured delay, with its first positive voltage sample at 8 ms. |
| Reference comparison | The unmodified authors' Brian2 create_model function was instantiated with **all 139,255 neurons and 15,091,983 v783 pairs**, the same signed weights and matched pulses. At the authors' 0.1 ms grid, 1.8 ms delay and 2.2 ms refractory interval, both implementations produced two spikes. The target's 91 one-millisecond voltage samples gave RMSE 0.001563 mV and maximum error 0.006914 mV. Limits specified in the comparison script are 0.025 and 0.08 mV respectively, plus equal total spikes. This quiet, controlled assay tests timing, sign and integration. It does not establish firing-rate agreement under arbitrary dense stimulation. |
| Causality | Identical sensory noise with all recurrent transmission disconnected yielded zero downstream readout. Intact stimulation changed voltages in 21,181 cells beyond the directly driven neurons and their immediate targets. Clamping just the left odor readout changed the commanded turn from +0.05938 to −0.02112 rad. Clamping all six readouts changed forward speed from 9 to 0 mm/s. |
| Independence | Stimulating and training fly one left the serialized private state of fly two byte-identical. The graph reference was shared. |
| Learning | Eight matched seeds received a 720 ms cue/outcome training schedule, followed by 100 ms of cue alone. Neural readouts were identical within each pair, while the learned weights changed. Across 200 sampled decoder probes per seed, trained flies withdrew in 1,600 of 1,600 probes and frozen controls in 287. These are repeated decoder draws within eight paired trials. The frozen weights stayed at zero and trained weights stayed in [−1,1]. |
| Checkpoint continuation | After a save/load round trip and 15 further world intervals, body data and hashes of all private neural states matched an uninterrupted run on the same machine. |
| Integrated operation | The spectator test exercised pause and individual 20 ms steps, reset the experiment, ran competition, switched to combat with retained weights, displayed the outcome and exported both experiments. Screen captures came from the application form. The packaged launcher was then run separately. |

## Reproduce the checks

From the application directory, **Validate.cmd** runs the native integrity, neural, learning, ablation, independence and checkpoint checks. Results appear in **validation/checks.json** and **validation/native-trace.json**. A failed native check returns a nonzero exit code and writes **validation/last-error.txt**.

~~~powershell
py -3 validation\audit_data.py
Start-Process .\FlyWireArena.exe -ArgumentList '--bench' -Wait
Start-Process .\FlyWireArena.exe -ArgumentList '--gui-check' -Wait
~~~

The GUI test opens a real window and rewrites the named validation captures and benchmark reports. Normal experiments save into their own timestamped directories.

For the optional full-graph Brian2 comparison, install the pinned validation dependencies into an isolated environment. This was tested with 64-bit Python 3.12.14 on Windows. The script stages temporary v783 CSV and Parquet tables in the reference model's expected schema. Allow additional memory and temporary disk space for that conversion. Run the native checks first to generate native-trace.json.

~~~powershell
py -3.12 -m venv .reference-env
& .\.reference-env\Scripts\python.exe -m pip install -r validation\reference-requirements.txt
& .\.reference-env\Scripts\python.exe validation\compare_reference.py
~~~

The detailed reference trace, exact source/target root IDs and comparison tolerances are in **validation/reference-comparison.json**. The original author code and its MIT license are under **validation/reference**.
