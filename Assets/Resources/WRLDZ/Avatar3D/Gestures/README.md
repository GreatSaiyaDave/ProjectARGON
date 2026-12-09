# Anime-traced duelist gestures

Each `<id>.json` here is one gesture an AI duelist makes in the anime, traced frame by frame from the owner's episode
library and played by `ArOpponentDuelist` over the idle (right arm by IK, head and chest leans) instead of a motion clip.
Code: `Assets/Scripts/WRLDZ/Presentation/ArInteraction/DuelistGestureTrack.cs` (format, playback) and
`ArOpponentDuelist.Tracks.cs` (which duelist plays which track on which beat: `TrackMap`).

## Format

- `id`: the file name without `.json`.
- `source`: the episode, the seconds, and every frame the keys were read from (native frame numbers `nNNN` and their
  times), with what the anime shows on each and what the game had to adapt. A track with no frame-by-frame source is
  not added here.
- `keys`: `t` seconds from the start; `hand` and `elbow` metres from the right upper-arm joint (x right, y up, z toward the
  opponent, at the body's scale); `fingers` and `back` directions of the hand frame; `fist`, `pinch`, `point` 0-1;
  `open` 0-1 (every finger and the thumb toward the bind pose: straight, the open palm; fist 0 alone is the relaxed curl) and
  `thumb` 0-1 (the thumb alone toward the bind pose: out from the hand, a point with the thumb out); `spread` 0-1 (the
  fingers fanned in the palm plane, away from the middle finger: an open palm's spread fingers, with open);
  `head` degrees [yaw right +, pitch chin DOWN +, roll]; `lean` degrees [pitch forward +, roll, yaw right +]; `ease` into
  the key (0 linear, 1 in, 2 out, 3 in-out = default, 4 snap: held, then cut, 5 out with overshoot); optional `arc`,
  `antic`, `settle` (the path into the key). A missing field repeats the previous key's value.
- The first and the last key are the duelist's own rest pose: the arm cross-fades out of it over the first segment and
  back over the last ("game-side" in the sources), so their hand values never show.
- `pass` (true, the key's own, never repeated): a beat or reach waiting behind the gesture does not end it on this key
  (`ArOpponentDuelist.Tracks.cs` HoldsKey / NextKeyTime); the poses that only lead to the one the gesture is about.
- A held beat (the victory) stays on its last authored key (the second-to-last) as a moving hold until the beat ends.
- Optional `head_lead`, `chest_lag`, `hold_drift`. `shoulder_lift` stays 0: the keys are on today's rig.
- "LEFT mirrored" in a source: the anime gesture is made with the LEFT hand. The game's left forearm carries the disk and
  the card fan, so the track plays the gesture on the right arm, mirrored.

## Tracks (anime-1123, 2026-11-23 .. 11-29)

Every track was keyed from its frames, checked against them (keyfit: every key within 2 cm or 5 degrees of its frame)
and reviewed by a second agent on the same frames. After landing, all 18 were checked again in game against the anime frames
(2026-11-29): the review's pose fixes and a re-timing went in. No track's wrist moves more than about 11 cm in one 30 fps
frame. An anime snap of one drawing becomes a few eased frames, and the time comes from the hold before it where there is one.
Each track's `source` says what changed.

| id | duelist, beat | episode, start |
|---|---|---|
| yami_attack_point | Yami Yugi, attack | S1E24 609.25 |
| yami_mind_crush | Yami Yugi, victory | S1E1 1184.50 |
| kaiba_brace | Kaiba, hit_big (LEFT mirrored) | S1E1 1143.6 |
| kaiba_laugh_fists | Kaiba, victory | S1E23 670.9 |
| mokuba_palm_thrust | Mokuba, attack (LEFT mirrored) | S1E8 494.1 |
| mokuba_fists_up | Mokuba, good | S1E8 550.8 |
| joey_fist_raise | Joey, good | S1E1 1163.1 |
| joey_attack_windup | Joey, attack | S1E21 442.0 |
| joey_fist_by_head | Joey, turn | S1E32 587.8 |
| pegasus_backhand | Pegasus, attack | S1E39 354.3 |
| pegasus_fists_up | Pegasus, victory and good | S1E27 990.6 |
| pegasus_palm_thrust | Pegasus, turn | S1E38 644.4 |
| keith_brace | Keith, hit and hit_big | S1E32 583.4 |
| keith_point | Keith, attack | S1E32 452.8 |
| mako_chin | Mako, turn (LEFT mirrored) | S1E7 1138.0 |
| mako_unfold_point | Mako, attack | S1E7 405.7 |
| mai_fist_raise | Mai, good (LEFT mirrored) | S1E12 264.6 |
| weevil_gloat | Weevil, good | S1E5 292.3 |

Not tracks: gestures with a card in the hand (Kaiba's Blue-Eyes by the cheek, Yami's Exodia, Pegasus's card raise, the
draws) are card-hand moves (`NpcCardHand`), not arm tracks.
