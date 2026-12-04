# Counterfly Sim: train without the game window

Counterfly Sim does for the flies what RocketSim does for Rocket League bots: it runs the same matches without drawing anything, as fast as the processor allows. It has two parts:

- **FlySim** (`native/flysim.c`, `src/FlySim.cs`) is a native brain step for every fly. The game uses it too. Each fly still runs the full FlyWire connectome (139,255 neurons, 15,091,983 connections) at 1 ms steps, with the same equations and the same order of operations as the managed step. The result is the same to the last bit.
- **CounterflySim.exe** (`src/SimTrainer.cs`) is a console program that runs the Training panel's Bomb Defusal batch: the 24-episode curriculum, the frozen short-match gate, then full matches. It prints each episode and match as it finishes.

## Run it

Windows: double-click **Train Counterfly.cmd**, or run it from a terminal with a command. Linux: `./counterfly.sh train` uses Wine or Mono, like the game.

| Command | What it does |
|---|---|
| `train [N]` | New batch: curriculum, gate, then N full matches if the gate passes (default 3) |
| `teach [minutes]` | Quick lesson (default 20 minutes). The 24 curriculum episodes run first as demonstrations: a teacher completes every legal purchase, plant and defuse, and the flies learn from what they were shown. No gate follows. Then the flies play Dust II practice matches to 3 round wins, with no overtime. A new match starts only while time is left |
| `watch [seconds]` | The game's flies, frozen, on Dust II: how much of the live rounds they spend standing, and why |
| `full [N]` | New batch of N full matches (default 2) from the game's current flies, without the curriculum and its gate |
| `resume` | Continue the last batch. **Ctrl+C** stops after the current world step and saves |
| `status` | Results of the last batch |
| `evaluate` | The last batch against its starting flies, in 8 frozen matches |
| `install` | Put the last batch's flies into the game and keep a backup of the old ones |
| `bench [seconds]` | The same seeded match with FlySim and with the managed step |

Add `--cores N` to any command to use only N logical processors and leave the rest free. Batches go into `experiments/` like the panel's batches. **Training → Open saved batch** shows them in the game.

Like the panel, the trainer never replaces the game's flies by itself. After a batch, `install` copies its flies into `experiments/active-defusal-v2-10.fwpolicy`, which the game loads at start. If the batch finished full matches, it installs those flies. Otherwise it installs the curriculum's provisional flies and says so. Close the game before installing, because the game saves its own flies when it exits.

## Speed

A 10-fly Dust II match measured with `bench 20` on a Ryzen AI 9 465 (10 cores, 20 threads, AVX-512):

| Runtime | Managed step | FlySim |
|---|---:|---:|
| .NET Framework 4.8 (Wine) | 2.12× real time | 4.90× real time |
| Mono 6 | 1.56× real time | 4.99× real time |

The complete 24-episode curriculum (320 simulated seconds) took 62 wall seconds. The short-match gate ran at 4–5× real time. With `--cores 4` the same machine reaches about 3× real time.

Almost all of the time goes to the brains. At every 1 ms step a fly's spiking neurons deliver about 26,600 synaptic inputs to random places in a 1.7 MB neuron table, so the step is limited by memory access, not arithmetic. FlySim gains its speed in three ways, none of which changes a result:

- **Neurons renumbered.** At startup a short scripted run counts the inputs each neuron receives, and the busiest neurons go to the front of the table. Every operation still happens in its original order.
- **16 inputs at a time (AVX-512).** One spike's targets are all different neurons, so 16 of them can be read, decayed, updated and written back in one go. Each lane does the same double-precision maths as the scalar code, without fused multiply-add.
- **No list bookkeeping.** The watch list and the two delay rings are plain arrays.

On processors without AVX-512, FlySim uses its scalar path. Without the library, the game and the trainer use the managed step.

## Same result, proven at startup

The first brain built in a process runs a self-check. It steps a managed brain and FlySim brains (AVX-512 and scalar) side by side from the same seed. The run covers decays longer than the 4,096-tick table, injected currents, pulses, missing sensory input and a disconnected stretch. Then it moves checkpoints both ways between the two kinds of brain. Every saved byte must match, or every brain uses the managed step and **Model details** says why. Set `FLYSIM=off` to force the managed step, or `FLYSIM=scalar` to skip AVX-512.

Checks run with FlySim and with the original code produced byte-identical files:

- Mono: `checks.json`, `native-trace.json` and `state-checks.json`.
- Wine/.NET: `--counter-check` (`counter-rules`, `defusal-rules`, `counter-route-checks`) and `--learning-check`.

`--learning-check` fails at "full replay parity" under Mono with the original code as well, and passes under .NET. Different runtimes can still differ from each other: Mono and .NET give different matches for the same seed with or without FlySim.

## Build

`native/build.sh` builds `libflysim.so` (Mono on Linux, with clang or gcc) and `flysim.dll` (64-bit Windows, with clang and an LLVM linker such as `lld-link` or rustup's `rust-lld`). The DLL needs no C runtime and is committed, so Windows needs no compiler. `counterfly.sh` rebuilds `libflysim.so` when `native/flysim.c` changes. `Build.cmd` and `counterfly.sh build` compile `CounterflySim.exe` from the same `src` as the game.
