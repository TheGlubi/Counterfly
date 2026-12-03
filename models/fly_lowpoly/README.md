# Fruit fly, low-poly (NeuroMechFly)

45 binary STL body parts of an adult fruit fly (*Drosophila melanogaster*), each cut down to at most 2,000 faces (about 72,000 faces in total).

- `c_*` = centre parts (thorax, head, abdomen, mouthparts)
- `l_*` = left eye, antenna, wing, haltere
- `lf_`, `lm_`, `lh_` = left front, middle and hind leg segments

Only the left side is included: mirror those meshes for the right side.
`rigging.yaml` gives each part's position and rotation relative to its parent, so the parts can be put together. `visuals.yaml` holds the colours.
`simplification_metadata.csv` lists how much each mesh was simplified.

## Source and license

From NeuroMechFly v2 / FlyGym by the Neuroengineering Laboratory (NeLy), EPFL: https://github.com/NeLy-EPFL/flygym
(folder `src/flygym/assets/model/neuromechfly/meshes/simplified_max2000faces`, commit a63dc91).
Licensed under the Apache License 2.0, see `LICENSE` in this folder.
