# Counterfly for Windows

Counterfly is FlyWire Arena’s autonomous 5v5 Bomb Defusal mode. It uses the map and NeuroMechFly meshes already in this repository. The existing 6v6 Control Point mode is also available.

## Set up

1. Download or clone the entire repository.
2. On 64-bit Windows, install Python 3.10 or newer and enable .NET Framework 4.x if it is missing. Setup can use the Windows Python launcher or Python on PATH.
3. In this folder, open PowerShell and run `.\Setup-Counterfly.cmd`. Setup compiles the game, prepares the map and fly meshes from the parent repository and downloads the pinned FlyWire tables. The download is about 215 MB.
4. Double-click **Play Bomb Defusal** in this folder. To choose a different mode, open **FlyWireArena.exe**.

**Train Counterfly.cmd** trains the Bomb Defusal flies without the game window, at about five times real time on a recent 10-core processor. Every fly's brain uses FlySim, a native step that gives exactly the same results as the managed one. [Counterfly Sim](COUNTERFLY-SIM.md)

**Validate.cmd** checks the round rules, routes, checkpoint boundaries, and the original modes. [Bomb Defusal rules](COUNTERFLY.md) · [Stall repair and training results](COUNTERFLY-STALL.md) · [Neural model and data attribution](MODEL.md)

## Choose a map

**Silt Crossing** and **Market Square** start a six-against-six control-point match. **Chamber** offers the original competition and combat modes. **Menu** returns to the map cards. To transfer the current match between the trench and city maps, select the destination and choose **Settings → Move current match**. [Trench guide](TRENCHES.md) · [City guide](CITY.md)

## Watch a fly

Every fly starts and respawns **Unarmed — Bite**. Four rifle pickups sit along the approaches and one RPG starts at the center. Rifle sites replenish after 20 simulated seconds. The central RPG returns 45 seconds after its carrier loses it. Look under the scoreboard to see who has it. [Pickup rules, saves and settings](FLIGHT-AND-EQUIPMENT.md)

In combat and control-point matches, a fly bursts after **10 simulated seconds** without engaging. Firing at an opponent, landing a contact tag, advancing toward a visible opponent or the rally point, and holding the control point reset the clock. The chamber's rally point is its center. After two idle seconds the fly's modeled stress starts climbing. The selected fly shows a countdown after three seconds. The burst removes just that fly and uses the usual knockout and respawn rules.

Click a fly or choose its number in the roster. **Previous** and **Next** cycle through the roster. **Follow fly** puts the camera behind your selection, and **Overview** shows the map. Drag on the scene to orbit, right-drag the overview to pan, and scroll over the scene to zoom. **Fly controls** opens the selected individual's two modeled signals. A **Manual** marker identifies flies with changes. [Individual controls](FLY-CONTROLS.md)

**Pause** or **Space** freezes the experiment. **Advanced → Step 20 ms** advances one physics interval containing twenty neural steps. The speed selector sets a target. The Advanced drawer shows achieved simulated seconds per wall second and rendering FPS. Dense activity can slow the clock. In combat a fly marked **Out** leaves the match. In City Control Point it waits for a respawn.

The Advanced drawer shows remaining body condition, energy, fatigue, current action and modeled signals. The three colored curves are filtered neural readouts on a fixed 0–1 scale. The lower trace shows whole-brain spike counts in the sampled 20 ms intervals, scaled to the highest visible count. Each plot retains up to 96 observed frames for the selected fly. The horizontal axis is sample order. Wall-clock load can cause intervening world steps to be skipped on screen.

## Set up an experiment

Open **Menu → Settings**. Select a setting to see its units and allowed range. **Start match** applies the edited settings. Participant count accepts 1–32. Twelve is the measured target. A larger count increases work and memory.

- **Competition** has a central food patch with a 3 mm default radius. Occupants divide 22 energy units per simulated second. Feeding and successful contact can reinforce behavior. Each fly can approach, investigate, engage, withdraw or rest. The match continues until you pause or restart it.
- **Combat** defaults to 90 simulated seconds and ends earlier when at most one fly can continue. Choose **TimerOnly** to run to the timer. After both weapons run out, contact reach defaults to 2.4 mm. A successful action costs 5 energy units and deals 8 damage, with at least 0.70 simulated seconds between that fly's hits. Damage slows movement. At 100 damage the fly is out. Ranking uses standing, lower damage, then more hits. Equal scores share first place.
- **Menu → Start match** restores bodies, brain dynamics, random streams and positions from the current configuration and seed. It keeps each fly's learned decoder weights. In **Menu → Settings**, clear **Keep learned weights** to start fresh. Retention follows stable F numbers when the participant count changes.
- **Advanced → Experiment → Enable/Disable learning** controls weight updates. Existing learned weights still affect behavior. **Reset learned state** clears only that fly's weights and eligibility.

## Save, resume and inspect

| Experiment menu command | Contents |
|---|---|
| Save settings / Start from settings | JSON configuration, mode, participant count, balance and seed. Starting from settings retains weights for matching F numbers. |
| Save / Load selected learning | A small **.fwm** file with the selected fly's six persistent weights and graph/model identity. Loading clears its previous eligibility. |
| Save / Resume checkpoint | A compressed **.fwa** file containing all neural, body, learning and world state at one physics boundary. Loading opens paused. Use **Resume** to continue. |
| Participant statistics | A snapshot for all flies with condition, hits, food and distance. |
| Export run & statistics | A timestamped folder under **experiments** containing run metadata as JSON and events and participant statistics as CSV. Event history retains the latest 512 entries. In an export, fly number 0 means the arena or no other participant. |

**Advanced → Model details** gives per-brain counts and dataset scope. **MODEL.md** explains the observations, neural equations, controller, learning and attribution. **VALIDATION.md** lists measured results and how to reproduce them.

## Installation, recovery and source

Keep the application folder together in a writable directory. Launch it from Explorer or run the following in PowerShell from that directory.

~~~powershell
& ".\FlyWireArena.exe"
~~~

The standalone executable is **FlyWireArena.exe**. To rebuild it, run **Build.cmd**. It uses the 64-bit C# compiler included with the Windows .NET Framework. C# sources are under **src**. If Windows lacks the compiler or runtime, install or enable Microsoft .NET Framework 4.8 or later for the installed Windows version. Python and scientific libraries are optional for normal use.

The three original, generation-pinned gzip tables are under **data\source**. **Prepare data.cmd** verifies them and rebuilds the graph with Python 3.10+ and the standard library. It downloads missing tables from the public FlyWire storage URLs in **data\manifest.json**. For local imports, pass the folder containing the three original files.

~~~powershell
& ".\Prepare data.cmd" "D:\FlyWire\v783"
~~~

A hash mismatch stops preparation. To recover, move the mismatched file aside and rerun preparation with the pinned file or allow the missing-file download. An offline machine needs the included graph and manifest, or all three original source files for rebuilding. The original inputs, mappings and output counts are recorded in the manifest. Editing **settings.json** changes the defaults used on the next launch.
