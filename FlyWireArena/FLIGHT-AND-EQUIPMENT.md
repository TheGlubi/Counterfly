# Flight and equipment

Double-click the **FlyWire Arena - Silt Crossing** desktop shortcut and press **Start match**. Six Teal flies and six Amber flies contest the central crossing. The same flight controller and equipment work on Market Square and in the Observation Chamber.

## Watch a fly

Click a fly or choose its number in the roster. **Follow fly** tracks it through takeoff, landing, knockout and respawn. **Overview** shows the map. Drag the scene to orbit, scroll over the scene to zoom, and right-drag the overview to pan. With the scene focused, **R** recenters the view, **[** and **]** change flies, and **Space** pauses or resumes. You can move the camera while paused.

The selected-fly strip shows its team, condition, grounded or flying status, active weapon, loaded rounds and reserve. **Fly controls** still adjusts that individual's dopamine-related learning input and modeled stress response. **Advanced** shows both magazines, local opponent, clearance, obstacle input, decoded intents and the most recently accepted equipment action with its simulation time. **Advanced → Experiment → Equipment and flight settings** opens the settings for the next match.

## Default game balance

| Setting | Rifle | RPG |
|---|---:|---:|
| Capacity and starting reserve | 8 loaded + 24 reserve | 1 loaded + 2 reserve |
| Minimum interval between shots | 0.90 s | 2.60 s |
| Reload duration | 3.00 s | 2.60 s |
| Condition cost per hit | 34 | Up to 60 |
| Effect | One direct tag | A visible bubble with a 3.6-unit effect radius |

Every fly starts and respawns empty. A collected rifle comes with 8 loaded and 24 reserve rounds. The central RPG comes with 1 loaded and 2 reserve. Each fly can carry one of each type. Duplicates stay on the ground. Switching takes 0.75 simulated seconds. A weapon with reserve rounds can reload. Its final round creates the game effect before the empty weapon retires. A knockout removes both weapons. An unarmed fly can use Bite in the air or on the ground, for 8 condition at a maximum separation of 2.4 units and a 0.70-second cooldown.

Three rifle hits knock out a fly at full condition. The **Map pickups** settings apply to the next match. Four mirrored rifle sites start occupied by default. Each has a single 20-second replacement timer starting on collection. The center has one RPG across the entire match. Its 45-second replacement timer starts on removal. A body blocking a due site leaves one pending replacement until there is space.

The RPG bubble pops at the spot the fly saw when it fired, or earlier if it touches a fly or scenery. Its expanding ring shows the size of the effect. Nearby opponents can receive one tag per bubble, with less damage at the edge. Walls and terrain block the effect.

The ground ring and item share the same terrain anchor. The game checks the distance from the fly's center to the pickup grip in three dimensions, with a 1.65-unit reach, a clear sight line and 0.035 units of floor tolerance. Respawns require another 0.02 units of clearance from a body. Competing claims resolve after damage in roster order. The first eligible fly wins the instance.

## How autonomous decisions work

A fly sees available gear within nine game units through a clear line of sight. Each 20 ms step refreshes that observation. Nearby gear adds bearing and proximity to the existing left/right sensory inputs. The acquisition readout uses those neural features, visual activity and the fly's learned approach gains to select pursuit and collection. During pursuit the body turns toward the observed item and can land to collect it. An opponent within biting range can take priority. The acquisition readout uses no private map countdown or persistent item memory. Collection pays zero learning reward.

Each fly keeps its own FlyWire-derived brain state, random stream, six learned decoder weights, ammo and timers. The game feeds weak additional observations into existing sensory populations. These describe nearby terrain, height above support, the loaded fraction, equipment readiness and the need to reload. The existing local opponent sensor uses three-dimensional distance and obstruction. Its range is seven game units.

Custom readouts combine neural activity for lift, fire, reload and weapon preference. The movement decoder provides horizontal steering and speed. A low-level controller supplies vertical acceleration and chooses a height goal from the fly's own inputs and random stream. Local obstacle cues encourage climbing. The fixed control-point objective biases landing near the objective. The weapon controller samples preferences, uses the locally perceived opponent and enforces availability, cooldowns and obstruction. The FlyWire data supplies anatomical connections. The game supplies equipment handling, flight control, objective assistance and the linking rules.

Flight has no stamina or maximum duration. Each map has an absolute height limit, initially 13 game units on Silt Crossing, 16 in Market Square and 9 in the Chamber. Bodies can hover, cross a wall above its top, land on supported surfaces and return to the ground. Silt Crossing samples its sloping earth from the same triangles used to draw it. The deck and cosmetic timbers sit close to the supporting surface. Solid banks, buildings, sandbags and posts use simplified collision shapes. Thin cloth and small decorative splinters are scenery. The capture cylinder has a 4.8-unit radius and a 1.35-unit height above the objective floor.

## Saves and timing

Version 7 world checkpoints preserve the central weapon registry, rifle sites, owners, instance and source IDs, ammunition, simulation deadlines, pending replacements, neural state and existing learning records. Loading an older world retires all former automatic loadouts together and initializes the map sites. Identity, compatible learning and existing in-flight effects are retained. The original file stays intact. A live map transfer moves sites to their new anchors and preserves their owners and remaining timers.

The pickups-v1 policy uses the previous six neural features and the same learned vector dimensions. Compatible prior policy files import their weights directly. A policy import affects learning state only. Full world restoration uses the checkpoint command.

The world advances in 20 ms steps. Each active brain integrates twenty 1 ms steps per world step. Pausing freezes flight, equipment, effects, scoring and intervention timers. Knockout cancels pending equipment actions. A token already in the world continues until its first impact or expiry. Damage uses current body overlaps, so the game has no deferred hits to deliver to a previous life. A delivery from an old life cannot grant learning credit to the shooter's new life.

## Earlier flight observations and assets

The two match records use seed 784, twelve autonomous flies, ordinary respawns and a 55-second observation limit. Only the spectator camera and UI were operated by the observation tool. The separate rules check sets up specific situations for reload cancellation, ammunition exhaustion, moving-body contact, splash obstruction, respawn, capture height and checkpoint replay. The match records contain rendered frame intervals and achieved simulation speed. Trench match · City match · [Scripted checks](validation/flight-rules.json)

| Final installed build | Silt Crossing | Market Square |
|---|---:|---:|
| Rifle shots, grounded / airborne | 59 / 128 | 71 / 124 |
| RPG shots, grounded / airborne | 11 / 14 | 9 / 16 |
| Reloads / completed switches | 30 / 22 | 31 / 22 |
| Takeoffs / landings | 98 / 84 | 86 / 71 |
| Knockouts / respawns before timeout | 9 / 7 | 12 / 11 |
| Most flies simultaneously on point | 9 | 9 |
| Rendered frames per second | 33.5 | 34.8 |
| Median / 95th-percentile frame interval | 28.0 / 44.3 ms | 27.6 / 44.0 ms |
| Simulated seconds per wall second at 1× requested | 0.56 | 0.48 |

Both maps used native 1324 × 653 with 4× edge smoothing at the end of measurement. Each run included a smaller window and the open controls drawer. The proposed magazine counts and timers were kept after observing repeated use, reloading and returns to the point. Neither 55-second match produced an empty-inventory contact. The scripted check fired the last round of each weapon and then verified contact through the normal world update. A separate moving spectator capture followed an autonomous fly for six frames. Successive live frames · Older checkpoint migration

Recessed terrain · Equipped fly · Airborne view · Match HUD · Smaller window

Terrain, equipment, wing poses and effects are generated by this application. The FlyWire graph retains its original attribution and license. [Model and credits](MODEL.md)
