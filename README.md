# HOLLOW MALL

VR horror multiplayer for Meta Quest 3 / 3S with Gorilla Tag-style arm locomotion.
You are a monkey. Something else is in the mall.

## Status
- Unity 6000.7.0f1 project live, URP + OpenXR configured (see `Docs/Setup.md`)
- Scenes: `Dev_Graybox` (locomotion test + gore dummy) and `Dev_Mall` (mall blockout)
- Assets: monster sculpt, original monkey avatar, procedural mall blockout, placeholder gore SFX
- Next: assemble player avatars on the XR rig, wire rounds/objectives into the mall scene

## Project layout
```
Assets/_Project/
  Art/Characters/Monster/Source/   monster sculpt (GLB) + generator script
  Scripts/
    Core/          round config, roles, monster shuffle bag, round manager
    Modes/         Normal Mode + Be the Monster Mode
    Interaction/   hand grabbing + the grab-rule matrix
    Gore/          severable joints, ripping, blood decals, gore audio
    Player/        injury states, heartbeat feedback
    Networking/    session layer (local now, Photon Fusion later)
    UI/            start-room debug panel
    ThirdParty/GorillaLocomotion/   MIT locomotion by Another Axiom
Docs/
  GDD.md           full game design
  Setup.md         what to install / configure
```

## Opening the project
1. Install Unity 6 LTS with Android Build Support (see `Docs/Setup.md`).
2. Unity Hub -> Add project from disk -> select this `HollowMall` folder.
3. Install the Unity packages listed in `Docs/Setup.md`.
4. Add `Player.cs` / `Surface.cs` from `ThirdParty/GorillaLocomotion` to your XR rig scene.

## Core code
- `RoundManager` - host-authoritative round flow, countdown, timer, win/lose.
- `MonsterSelector` - shuffle bag: everyone is the monster once before anyone repeats.
- `GrabPolicy` - the rule matrix: monster can grab monkeys, monkeys can't grab monkeys or the monster.
- `SeverableJoint` + `RipController` - pull-speed damage, severing, stump/limb spawning.
- `BloodDecalManager` + `BloodSource` - persistent blood trails: streaks when moving, dots when still.
- `InjuryController` - head = dead, one arm = wounded (blur + heartbeat), leg/both arms = crippled.

## Third-party
- `Assets/_Project/Scripts/ThirdParty/GorillaLocomotion` - MIT, (c) Another Axiom. See its LICENSE file.
- Monster base model - generated from `build_monster.py` (SDF sculpt, vertex colors).

## Legal notes
- The GILLA player model is **not** used in this project: its license forbids use in games/apps/avatars.
  The monkey will be an original model.
- "KB Toys" is not used in the map; storefronts use parody names.
