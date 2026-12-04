# Silt Crossing

[Current flight, equipment, controls and match results](FLIGHT-AND-EQUIPMENT.md)

Double-click **FlyWire Arena - Silt Crossing** on the Windows desktop. The bundled launcher is **Launch Silt Crossing.cmd**. From PowerShell in the application folder, run **.\\FlyWireArena.exe --trenches**. Choose **Start match** to play, or select another map card.

## Playing and spectating

| Control | Action |
|---|---|
| Top roster or click a visible fly | Select that individual |
| **Follow fly / Overview**, or **F** | Toggle the camera |
| Left-drag, wheel | Orbit and zoom |
| Right-drag in overview | Pan |
| **R**, **[**, **]** | Recenter, previous fly, next fly |
| **Pause / Resume**, or **Space** | Stop or restart simulation time |
| **Fly Controls** | Open or collapse the selected fly's intervention drawer. The **Manual** label marks an active or pending intervention. |
| **Advanced** | Neural readouts, body signals, match log, actual FPS and simulation rate, speed request, single stepping, model details, checkpoints and exports |
| **Menu** | Pause and choose a map by its scene preview. **Back to match** restores the previous play/pause state. |

Keyboard spectator shortcuts work when the arena has focus. Click the scene after editing a field to use them. Camera orbit and zoom work while paused. The HUD names the Teal and Amber teams. **Start match** restarts bodies and transient neural dynamics according to the existing new-match policy. **Menu → Settings → Move current match** between Market Square and Silt Crossing keeps the same brain objects, identities, learned weights, active and pending controls, scores, and clock. It places bodies at their team slots and clears stale local targets and point occupancy.

## Earlier ground-only release

The 72 × 46 mm map has a central duckboard lane, two outside walks, cross routes and opposing bases. The floor rises from −3.20 mm at the bases to −0.55 mm in the capture area. The ground mesh, feet, movement and sight-line tests use the same piecewise planar ramps. The capture cylinder extends 1.35 mm above its plateau with a 4.8 mm radius. The dugout walls, sandbag courses and timber edges follow the solid bank footprints. The shallow crater relief and damaged trees sit on banks or beyond the perimeter.

Movement remains at 0.65× physical speed, with 8 damage per successful contact and a 0.70 s cooldown. The normal match requests 1× playback, has six flies per side, and uses the original 5 s respawn, 120-point target and 600 s limit. Sight lines from the flies' current eye height account for earth banks and the intervening ramp surface. Each fly still supplies its local senses to its own neural state on the shared FlyWire anatomy.

Cartoon outlines, oversized eyes, wings, team badges and shadows are rendered around the original bodies. Heading follows the simulated turn. Moving legs follow walking activity. A successful tag produces a short lean, received contact a flinch, knockout a brief collapse, and respawn a rise. These effects follow simulation time. The chase camera uses a separate wall-clearance test. It eases behind its target on ramps and can rise or shorten its distance in confined trenches.

All trench geometry, fly meshes, poses, materials and HUD graphics were authored procedurally for this app. Windows supplies Georgia and Segoe UI. The biological dataset credits and license remain in [the model guide](MODEL.md) and [the manifest](data/manifest.json).

## Validation

All twelve initial slots passed spacing and grounding checks. The body solver took each slot to the objective and back. All 1,617 legal centers on a 1 mm sampling grid connected to the point. Checks exercised floor and overhead capture limits, blocked vision, camera clearance on ramps, respawn, live map transfers, and a trench checkpoint resumed through the next world step. A city checkpoint written by the previous executable produced identical serialized states for all twelve brains after eight further world steps in both versions. The new format writes version 4 and retains readers for versions 1–3.

The GUI check applied an intervention through the drawer, changed targets, exercised pause and camera shortcuts with an editor focused, and resized the open drawer to a 920 × 620 window. A thinner viewpoint may make the chase camera pull close to a fly beside a wall. A finite match and a sampled grid cannot cover every crowd arrangement.

[Terrain and lifecycle checks](validation/trench-rules.json) · Older checkpoint check · Overview · Third person · Fly Controls

## Earlier trench release timing

See the [visual update](VISUAL-UPDATE.md) for the current running build.

Each run used seed 784, a 36-second simulated match, twelve individuals, and a 1× request. The previous city's recorded run is the baseline. The redesigned city ran the same scenario, including spectator switches. The new match window measured 1,324 × 821 client pixels. A separate setup check exercised an outer window of 1,920 × 1,080, selected both map previews, transferred a live match and opened and closed the experiment menu repeatedly.

| Map and presentation | Mean graphics FPS | Simulated seconds per wall second | Peak process RAM |
|---|---:|---:|---:|
| Previous Market Square | 10.52 | 0.572× | 553 MiB |
| Redesigned Market Square | 10.12 | 0.691× | 502 MiB |
| Silt Crossing | 9.52 | 0.638× | 511 MiB |

The updated city's measured frame rate differed by -3.8% from its earlier run. Simulation throughput varies with neural activity and desktop load. On Silt Crossing, 10 flies occupied the point together, both teams contested it, and the ordinary match recorded 64 contact hits, 3 knockouts and 2 respawns before timeout. The camera followed the same individual through its return. Each active fly used the existing 139,255-neuron, 15,091,983-connection graph with 1 ms integration and a 20 ms body step.

Trench measurement · City comparison · Earlier city baseline · Setup check
