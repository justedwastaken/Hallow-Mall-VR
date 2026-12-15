# Testing Hollow Mall

## Scenes
| Scene | What's in it |
|---|---|
| `Assets/_Project/Scenes/Dev_Mall.unity` | Mall blockout + XR rig + monkey avatar + round systems + fuses/exit/debug buttons |
| `Assets/_Project/Scenes/Dev_Graybox.unity` | Minimal climbing room + XR rig + gore test dummy |

Build order: both scenes are in Build Settings (last built scene wins the list - re-add if needed).

## Play in the Editor (no headset)
Open a scene, press Play. Without XR devices the head/hands stay still, but the round logic runs:
- Green button / `RoundManager.StartRound()` starts a round (random monster via shuffle bag).
- Debug buttons are physical: walk a hand into them (headset) - or call their methods from the Inspector context menu in the editor.
- `DebugPanelController` methods can be invoked from the component's context menu (3-dot) while playing.

## In the headset
1. Enable Developer Mode and connect (Link cable / Air Link) - see Docs/Setup.md.
2. Open `Dev_Mall`, press Play, hop in.
3. Stand near the spawn (0, 0, -4), the button board is in front of you.

## Button board (left → right)
| Color | Action |
|---|---|
| Green | Start round |
| White | Clear all blood & bodies |
| Red | Force me to be the Monster |
| Blue | Force me back to Monkey |
| Yellow | Spawn a gore test ragdoll |

## Round rules (current)
- Normal mode: collect 5 fuses (glowing yellow cubes in the atrium) → exit door opens (slide up) → walk through to win. Timer expiry also wins for monkeys.
- Be the Monster: monster wins by eliminating every monkey. (Mode switch currently via `RoundManager.SetMode` in code/debug.)
- The monster is picked randomly with a shuffle bag: everyone is monster once before repeats.

## Known gaps
- Multiplayer networking is local-only (Photon Fusion comes later).
- The monster has no avatar yet (rigged FBX done - needs the Unity prefab).
- Android build module missing from Unity - needed before you can build the APK (already flagged to you).
