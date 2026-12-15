# HOLLOW MALL - Game Design Document

Working title: **HOLLOW MALL**. VR horror multiplayer, Meta Quest 3 / 3S.
You are a monkey. Something else is in the mall.

---

## 1. Pillars
1. **Gorilla Tag movement** - arm-driven locomotion, climbing, momentum. No thumbsticks.
2. **Dread, not jump scares** - sightlines, sound, flickering fluorescents.
3. **Physical horror** - the monster is brutal, the gore is a system, not a particle.

## 2. Tech
| Item | Choice |
|---|---|
| Engine | Unity 6 LTS + URP |
| XR | OpenXR + Meta XR SDK (Touch Plus controllers) |
| Devices | Quest 3 and Quest 3S from one APK |
| Locomotion | GorillaLocomotion (MIT, Another Axiom) adapted |
| Networking | Local host first, then Photon Fusion free tier |
| Players | 8 max |

## 3. Modes

### Normal Mode (escape)
- 1 random monster, up to 7 monkeys, ~10 minute round.
- Monkeys collect 5 fuses to open the exit, or survive the timer.
- The monster **cannot rip** here - it downs and drags. Downed monkeys crawl and can be revived.
- Win: monkeys escape/survive. Monster wins if every monkey is downed.

### Be the Monster
- 1 random monster with the full kit: grab, yank, rip, throw.
- Monkeys fight back with mall props, hide, barricade.
- Ripped limbs cripple; a ripped head kills.
- Win: monkeys survive the timer. Monster wins when all monkeys are dead.

### Random monster (both modes)
- Host keeps a **shuffle bag**: everyone is the monster once before anyone repeats.
- Seeded RNG, seed broadcast so every client can verify the pick.
- 3-2-1 reveal, monster teleports to a monster spawn, monkeys scatter.

## 4. Injury states
| State | Cause | Effect |
|---|---|---|
| Healthy | - | normal |
| Wounded | 1 arm or jaw gone | can still move with the other arm, slower; screen edges blur/desaturate (cheap, not motion blur); heartbeat audio; muffled world audio |
| Crippled | leg gone, or both arms | crawl only, heavier breathing, thicker blood trail |
| Dead | head gone | round over for that player; ghost spectator |

Death only happens when the head is destroyed/split.

## 5. Rip map
| Rip | Result |
|---|---|
| Hand at wrist | hand prop |
| Forearm at elbow | arm prop |
| Arm at shoulder | shoulder stump - wounded |
| Leg at knee / hip | leg prop - crippled |
| Jaw | jaw prop, tongue dangling |
| Head at neck | head + spine segment - **dead** |
| Torso horizontal (waist) | upper body separates from legs - crippled |
| **Torso vertical (top to bottom)** | body splits into two halves head-to-groin - **dead** (showpiece kill) |
| Bottom-to-top variant | same split, reversed pull - **dead** |

- Rips are driven by **pull speed between the monster's two hands**, not a button.
- Every joint: stump mesh on the victim (exposed tissue, bone stub, nerve strands that stretch then snap), physics prop for the severed part.
- Torso splits are a second gore pass - MVP is arms, legs, head.

## 6. Grab rules
| Grabber | Target | Allowed |
|---|---|---|
| Monster hand | Monkey body/limb | Yes |
| Monster hand | Props / world | Yes |
| Monkey hand | Props / world | Yes |
| Monkey hand | Another monkey | No |
| Monkey hand | Monster | No |

Enforced by `GrabPolicy.cs`; host validates grab events online.

## 7. Blood
- Bleeding is velocity-driven: **still = dots and a growing pool**, **moving = streaks** along the motion vector.
- Streak decals persist for the whole round - the monster follows blood trails; hiding while bleeding gives you away.
- Pooled projected decals with a hard cap; old dots recycle before trails.
- Giant pools for torso splits and head rips.

## 8. Map - Hollow Mall
Two-story dead mall, warm sickly fluorescents, overgrowth.
- Central atrium: broken escalators (climbable rails), railing walkways, dead kiosk, planters
- KB-toys parody store ("KB Toyz"): toppled shelves = climbing frames
- Food court, cinema, arcade, anchor department store, security office
- Back hallways, loading dock, parking garage entrance
- Vents: monkey-sized crawlspaces
- Climbability everywhere: railings, signs, shelves, escalator rails, ceiling fixtures
- Lighting: baked, flickering fixtures, one flashlight per monkey, red emergency lighting in Be the Monster

## 9. Characters
- **Monkey**: original cute white-faced chimp (the GILLA model is license-blocked for game use - not used).
- **Monster**: from `Monster.zip` sculpt - hunched, floor-reaching arms, glowing eyes, claws, teeth. Needs a rig (jaw, arms, eyes). Recommended: GT-style quadruped arm-swing locomotion.

## 10. Audio
- Gore: layered rip (fascia, bone crack, nerve pop, squelch), pitch-varied, positional.
- Horror: HVAC hum, warped mall muzak, dripping, distant glass, monster breathing.
- Feedback: heartbeat scales with injury/blood loss.

## 11. Performance budget (Quest 3 / 3S)
72 Hz both headsets · < 150 draw calls · < 250k tris · < 60 materials · ASTC textures · baked lighting (only flashlight + monster eyes realtime) · pooled ragdoll chunks (~10 active) · < 1.5 GB APK.

## 12. UI
Wrist menu · lobby scoreboard with monster reveal · proximity voice · join code · debug panel in the start room (host): clear blood/bodies, force monster, force monkey, spawn gore ragdoll.

## 13. Milestones
| Phase | Deliverable |
|---|---|
| M0 | Unity project + XR rig + GorillaLocomotion gray-box |
| M1 | Monkey avatar + networking + lobby |
| M2 | Mall blockout (4-player traversal test) |
| M3 | Normal Mode loop |
| M4 | Be the Monster (rip system, gore) |
| M5 | Art pass: mall, lighting, monster/monkey, audio |
| M6 | Playtests, performance, comfort |
| M7 | App Lab / store submission |

## 14. Open questions
- Monster locomotion: GT-style arm-swing quadruped (recommended) vs smooth movement - pending confirm.
- Revive rules in Normal Mode.
- Gore toggle default (Full by design).
- Content rating / age gate for realistic gore (SideQuest or App Lab first is the likely path).
