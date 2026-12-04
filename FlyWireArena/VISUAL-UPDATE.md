# FlyWire Arena visual update

Open **FlyWireArena.exe** in File Explorer or double-click **FlyWire Arena - Silt Crossing** on the Windows desktop. Select a map card and press **Start match**. Click a fly or its name, choose **Follow fly**, then open **Fly controls**. **Overview** returns to the map. **Advanced** contains the brain readouts, game log, display information and experiment tools.

## What caused the rough image

In the old trench view, an 850 × 419 software-rendered image filled a 1324 × 653 scene. Enlarging that image magnified steps along the timber, wings, shadows and fly silhouettes. Close-ups also showed broad, flat lighting bands on the heads and eyes. The WinForms application lacked system DPI awareness. Interface text and the low-resolution scene went through different scaling paths.

The updated renderer matches the scene to the viewport pixel for pixel, including after opening a drawer or resizing. On this machine Direct3D used four coverage samples per pixel to smooth edges. Heads, eyes and bodies use finer geometry and smoothly changing surface lighting. Wings have slimmer veins, and contact shadows and team rings have lighter ink edges. Ground, walls and shadows are geometry and solid colors. Texture filtering and shadow-map resolution played no part in the original artifacts. Windows draws the interface separately at its own resolution.

**Menu → Settings → Scene quality** offers native resolution with smooth edges or with single sampling. Press **Start match** to apply the choice. **Advanced** displays the renderer, active dimensions and actual sampling level. The software fallback also uses the full viewport.

## What changed in motion

The old renderer filled triangles on the CPU during the window's paint event. That occupied most of a frame. The new renderer draws cached meshes on the GPU. Body and camera presentation blend between two completed simulation poses. Knockouts and respawns keep their authoritative positions. The selected fly gets first choice of label space when flies bunch together.

The simulation runs on its own worker. The neural solver still integrates each active fly at 1 ms, with 20 ms per world step. The display keeps painting between worker updates. The inspector refreshes when visible and the ordinary controls refresh at most ten times per second. Opening a menu, selecting a fly or editing a draft does not apply a manual signal.

## Measured in a running trench match

Both runs used Silt Crossing, seed 784, six flies per team, 36 simulated seconds, a 1324 × 750 client and a 1324 × 653 match viewport. The requested playback speed was 1×. The observer followed a knockout and respawn and captured crowded overview frames. Paint intervals include delays before Windows starts the next frame. They measure graphics delivery separately from simulation progress.

| On this Windows PC | Earlier build | Updated build |
|---|---:|---:|
| Scene resolution | 850 × 419 | 1324 × 653, 4× edge smoothing |
| Mean rendered frames per second | 6.6 | 37.8 |
| Median frame interval | 121 ms | 26 ms |
| 95th-percentile frame interval | 201 ms | 38 ms |
| Median time spent drawing | 114 ms | 14 ms |
| 95th-percentile time spent drawing | 182 ms | 24 ms |
| Simulated seconds per wall second | 0.443 | 0.415 |
| Wall time for 36 simulated seconds | 81.2 s | 86.7 s |
| Process-wide generation-zero collections | 22 | 18 |

The median time to resolve and copy a finished GPU image into the window was 7.5 ms, included in drawing time. The last 256 solver, world and snapshot steps took a median 61.6 ms each against a 20 ms real-time budget. That worker remains the main limit on simulation speed. Both builds finished this match with 64 contacts, three knockouts, two respawns and the same score. Ten flies occupied the point together. The collection counts cover the entire process, so they do not identify individual frame stalls. The measurements reflect this PC and its load during each run.

Earlier timing · Updated timing · Market Square timing and match outcomes

Market Square completed with 82 contacts, six knockouts and three respawns. During that run the display switched to software rendering, averaging 18.1 FPS over the run. This exposed a missing retry after a graphics interruption. The delivered build retries automatically. A separate city-window check interrupted the renderer and observed native 4× GPU rendering, native single-sample software rendering, and native 4× GPU rendering again at the same 1318 × 707 viewport. Graphics recovery record

## Checks and images

The running-window checks exercised the map cards and Start match, Pause and Resume, body and roster selection, Follow fly and Overview, and opening and closing Advanced. They applied and removed a temporary learning signal, held an absolute value on one fly, switched to another fly and checked its independent state, then cleared the first fly. They also checked keyboard focus in the editor, camera continuity through respawn and drawer access in 920 × 620 and 1920 × 1080 windows.

| View | Earlier build | Updated build |
|---|---|---|
| Trench overview | Overview | Overview |
| Third person | Fly close-up | Fly close-up |
| Selected fly controls | Controls | Controls |
| Match in motion | Successive live frames | Successive live frames |

Map menu · Crowded trench point · Waiting for respawn · Small window · Wide window · City control point
