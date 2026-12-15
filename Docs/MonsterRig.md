# Monster Rig Spec

Source: `Monster.zip` -> `monster_high.glb` (master sculpt), `monster_VR.glb` (game LOD).
Current state: static sculpt with vertex colors. Parts: `body`, `fingers_toes`, `claws`, `teeth`, `eyes`.
No skeleton, no weights, no UVs, no animation.

## Target
A Quest-friendly rigged character usable as the Monster in Be the Monster / Normal Mode.

### Armature (~35 bones)
- Root, Hips, Spine_01-03, Chest, Neck, Head
- Jaw (drives lower teeth + chin)
- Eye_L / Eye_R (emissive spheres already exist as the `eyes` mesh)
- Per arm: Shoulder, UpperArm, Forearm, Hand
- Per finger: one curl bone per finger (4 fingers + thumb per hand)
- Per leg: Thigh, Shin, Foot, Toe

### Skinning
- Auto weights, then manual cleanup at shoulders, elbows, jaw and hips.
- Teeth split: upper teeth follow Head, lower teeth follow Jaw.
- Eyes weighted 100% to Eye_L / Eye_R.

### Materials (URP)
- Body: URP Lit, vertex color input (mottled dark skin), smoothness low.
- Eyes: unlit emissive white (the GLB already exports KHR emissive strength 8).
- Teeth / claws: slightly glossy.

### LODs (Quest budget)
- LOD0 ~40k tris (VR GLB body)
- LOD1 ~15k
- LOD2 ~5k

### Animation plan
- Procedural: breathing, head look-at, jaw chomp, claw curl on grab, arm IK for grabbing.
- Recommended: Gorilla-Tag-style quadruped arm-swing locomotion (the sculpt is hunched with floor-reaching arms).
- Grab IK: two-bone IK per arm with hand targets; `RipController` reads pull separation speed.

### Export
FBX, Y-up, 1 unit = 1 m, applied transforms, no cameras/lights.
```
Assets/_Project/Art/Characters/Monster/Rigged/monster_rigged.fbx
```
