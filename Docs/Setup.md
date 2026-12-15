# Development Setup

## A. This PC (none of these are installed yet)
1. **Unity Hub** - https://unity.com/download
2. **Unity 6 LTS** via Hub, with modules:
   - Android Build Support (includes SDK, NDK, OpenJDK)
   - Windows Build Support (IL2CPP)
3. **Blender** - https://blender.org (rigging the monster, building the monkey and mall kit)
4. Git is already installed.

Hardware is ready: RTX 4060 Ti, Ryzen 7 5800X, 48 GB RAM.

## B. Quest 3 / 3S
1. Create a free developer account: https://developer.meta.com
2. In the Meta Horizon phone app -> your headset -> Developer Mode -> ON
3. Connect with a USB-C Link cable (or Wi-Fi 6 for Air Link)
4. Optional: Meta Quest Developer Hub for sideloading APKs

## C. Unity packages (installed per project via Package Manager)
- Universal Render Pipeline (URP)
- XR Plugin Management
- OpenXR Plugin
- XR Interaction Toolkit
- Input System
- Meta XR SDK (from Meta's package / Asset Store)
- Photon Fusion (later, when going online)

## D. Opening the project
1. Unity Hub -> Add -> "Add project from disk" -> select this `HollowMall` folder.
2. Pick Unity 6 LTS when prompted (ProjectVersion.txt may need accepting).
3. Unity generates Library/ and the rest of ProjectSettings on first open.
4. Install the packages above, then open Assets/_Project.

## E. Accounts
- Meta developer account (required even for sideloading)
- Photon account with a free Fusion AppID (only when we add online play)

## F. Testing
- Best: 2 headsets on the same Wi-Fi for local multiplayer
- Minimum: 1 headset + Unity Editor with Link
