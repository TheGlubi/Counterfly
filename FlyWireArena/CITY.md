# City Control Point

[Current flight, equipment, controls and match results](FLIGHT-AND-EQUIPMENT.md)

Choose **Market Square → Start match** in the map menu. Use **Follow fly** for a third-person view. To return to the original arena, choose **Menu → Chamber**. Competition and combat settings are under **Settings**.

## Match settings

Under **Menu → Settings → City control**, select a setting for its units and allowed range. The same keys are editable in **settings.json**. Use **Start match** to apply changes. **Keep learned weights** is checked by default.

| Setting | Default | Effect |
|---|---:|---|
| RespawnSeconds | 5 s | Delay from knockout to the first eligible respawn boundary |
| PointsPerSecond | 1 | Team points per simulated second of sole occupancy |
| TargetScore | 120 | First team reaching this score wins |
| CitySeconds | 600 s | At timeout the higher score wins, or equal scores draw |
| FriendlyFire | Off | Enables local same-team targeting and contact damage when switched on |
| HoldReward | 1/s | Personal objective reward and appetitive input for each fly holding an uncontested point |

**Teal** is team A, flies 1–6. **Amber** is team B, flies 7–12. Each fly has a separate brain state, random stream and learned weights on the existing full FAFB v783 graph.

The top HUD shows scores, active and waiting counts, time left and point status. A single team inside earns points. Both teams inside means contested, even at five against one. An empty point is neutral. Scoring stops on the first terminal world step. The result identifies the winner or draw and the ending condition.

## Spectate

| Control | Action |
|---|---|
| F or **Follow fly / Overview** | Switch between chase and overview |
| R | Recenter behind the selected fly and restore normal chase distance |
| Left-drag | Orbit around the watched fly or the overview center |
| Scroll wheel | Zoom |
| Right-drag in overview | Pan |
| **[** / **]** or the top roster | Previous / next roster entry |
| Roster dropdown or a visible fly | Select the watched fly |
| **Advanced → Home view** | Return to the free overview and reset its framing |
| Space / **Advanced → Step 20 ms** | Pause or resume / advance one world interval |

The bottom overlay identifies the watched fly and shows body condition or its respawn countdown. In chase view it also gives the distance and bearing to the point. A knockout keeps the same roster target. You can orbit the knockout location, switch individuals, or wait for the camera to follow its return. The camera uses wall time and works while paused. Neural decisions, scoring and respawns use simulation time.

## Geometry and behavior

Market Square is 84 × 56 mm with 52 building blocks. Its original dimensions were 42 × 28 mm with 14 blocks. Team spawns lie on opposite sides between the old market and the outer districts. The north and south boulevards link the outer depots, long side streets and multiple approaches to the square. Windows, roof details and crosswalks are surface decorations. Building footprints provide the collision, visibility and waypoint geometry. Flies walk on the ground with the existing body controller. The two rings at the point mark the bottom and top of the scoring cylinder. An active body center qualifies at horizontal radius ≤4.8 mm and height 0–1.35 mm, inclusive.

The engineered objective beacon drives the existing left/right odor channels. Nearby eligible flies drive the existing visual and touch channels. Team recognition filters those local observations before encoding. The nearest eligible fly must be within 7 mm and visible across the street geometry. Contact is checked again when the arena resolves a tag.

Activity at the neural readouts selects investigation, taking the point, engagement, withdrawal or rest. When the readouts select **Take point**, a visibility graph supplies a reachable waypoint and the low-level controller steers toward it. Each individual has a position around the point to distribute arrivals. The beacon supplies direction relative to the fly. It does not contain a list of opponents or their private condition. The individual still needs neural drive to move and can abandon the approach. A local holder on the scoring side receives the configured appetitive impulse multiplied by the 20 ms step. The existing bounded eligibility-trace rule updates that individual's weights. Contested presence gives zero holding reward. Team strategy and these inputs are custom arena design.

The depth-buffered street renderer clips near-camera triangles. The chase camera eases its position and heading, checks sight lines against building volumes, shortens its arm or raises its angle near a wall, then eases outward when clear. The overview, chase camera and roster selection consume snapshots independently of the neural worker.

## Knockouts and checkpoints

Knockout uses the existing configured damage limit. A waiting fly is excluded from targeting, physical interaction and scoring. At the due simulation step the arena searches its team's spawn slots, retaining body clearance from structures and other active flies. A blocked spawn reports **Spawn blocked** and retries on later world steps. Match completion freezes pending timers.

Respawn reuses the individual's existing body slot and brain object. It restores starting energy and clears damage, fatigue, transient sensory signals, membrane/current state, refractory markers, pending spikes, filtered readouts, eligibility and motion/target state. Identity, team, cumulative statistics, random stream, cumulative spike count and learned decoder weights persist. The neural clock resumes from its own last active tick. A knockout has no associated input while that individual is waiting.

**Advanced → Experiment → Save checkpoint** includes the map, mode, stable teams, scores as integer occupancy ticks, world step, point state, respawn deadlines, watched fly and chase/overview selection. Loading opens paused. Older v1 saves open on the chamber map with F01 selected in overview. Restarting a world clears the match and keeps learned weights. Use **Use new individuals** in Menu → Settings for a fresh population. **Keep learned weights** and **Reset interventions** are separate choices for continuing individuals.

**Validate.cmd** runs the original neural checks plus focused city checks. The city results are in **validation/city-rules.json**. **validation/expanded-performance.json** contains the timed expanded-city run from the 3D app. **validation/expanded-run** contains the corresponding run metadata, events and roster statistics. To repeat the visible checks from PowerShell, run the following from the application folder.

~~~powershell
Start-Process .\FlyWireArena.exe -ArgumentList '--chamber-regression' -Wait
Start-Process .\FlyWireArena.exe -ArgumentList '--city-gui-check' -Wait
~~~



## Earlier 42 × 28 mm city benchmark

See the [individual controls and expanded-city measurements](FLY-CONTROLS.md) for the current build.

The city test used the normal graph, default respawn and scoring settings, seed 783, a 24-second time limit and a 4x speed request. Team B won on time, 15.82 to 0.16. The spectator sampled ten flies in the point simultaneously. The match recorded 52 contact hits, five knockouts and four respawns before the final clock boundary. The watched fly was observed waiting and then active again under the same roster ID.

| Live window on this machine | Simulated seconds | Wall seconds | Simulation / wall clock | Mean rendering FPS |
|---|---:|---:|---:|---:|
| Market Square control point | 24.00 | 36.39 | 0.66x | 11.7 |
| Chamber competition | 8.04 | 12.17 | 0.66x | 21.4 |
| Chamber combat | 8.00 | 2.54 | 3.15x | 22.1 |

The city process peaked at 409 MiB working set. These are short runs with different sensor activity and camera views. They measure the delivered CPU renderer and twelve full neural instances. The street view drew fewer frames per second than the original chamber. Movement remains ground-based, and objective seeking, team recognition and scoring are engineered game mechanics.
