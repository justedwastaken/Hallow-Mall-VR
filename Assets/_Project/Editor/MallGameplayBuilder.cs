using System;
using HollowMall.Core;
using HollowMall.Networking;
using HollowMall.Objectives;
using HollowMall.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HollowMall.EditorTools
{
    /// <summary>
    /// Adds the playable loop to Dev_Mall: 5 fuse pickups in the atrium, the locked
    /// exit door, and the physical debug button board near the spawn.
    /// Run: -executeMethod HollowMall.EditorTools.MallGameplayBuilder.Assemble
    /// </summary>
    public static class MallGameplayBuilder
    {
        const string ScenePath = "Assets/_Project/Scenes/Dev_Mall.unity";
        const string MaterialsFolder = "Assets/_Project/Art/Materials/Graybox";

        [MenuItem("Hollow Mall/Add Gameplay To Mall")]
        public static void Assemble()
        {
            try
            {
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

                var round = Object.FindAnyObjectByType<RoundManager>();
                var panel = Object.FindAnyObjectByType<DebugPanelController>();
                var rig = GameObject.Find("XR Rig");
                if (round == null || rig == null)
                {
                    Debug.LogError("[Mall] Missing RoundManager or XR Rig in scene");
                    return;
                }

                EnsureHandColliders(rig.transform);

                foreach (var oldName in new[] { "Gameplay_Objectives", "Gameplay_ExitDoor", "Gameplay_DebugPanel" })
                {
                    var old = GameObject.Find(oldName);
                    if (old != null) Object.DestroyImmediate(old);
                }

                var fuseMat = MakeMaterial("Fuse_Glow", new Color(1f, 0.85f, 0.2f), emission: true);
                var panelMat = MakeMaterial("DebugPanel_Body", new Color(0.22f, 0.2f, 0.18f));
                var doorMat = MakeMaterial("ExitDoor_Panel", new Color(0.3f, 0.28f, 0.25f));

                BuildFuses(round, fuseMat);
                BuildExitDoor(round, rig.transform, doorMat);
                BuildDebugButtons(round, panel, panelMat);

                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                Debug.Log("MALL GAMEPLAY OK");
            }
            catch (Exception e)
            {
                Debug.LogError("MALL GAMEPLAY FAILED: " + e);
                throw;
            }
        }

        // ------------------------------------------------------------------
        // Content
        // ------------------------------------------------------------------

        static void BuildFuses(RoundManager round, Material material)
        {
            var root = new GameObject("Gameplay_Objectives");
            // Atrium is open space (half extents 15 x 12 m), so these are safe spots.
            Vector3[] spots =
            {
                new(-9f, 1f, -6f), new(9f, 1f, -6f), new(-9f, 1f, 6f),
                new(9f, 1f, 6f), new(0f, 1f, 9f)
            };

            for (int i = 0; i < spots.Length; i++)
            {
                var fuse = GameObject.CreatePrimitive(PrimitiveType.Cube);
                fuse.name = "Fuse_" + i;
                fuse.transform.SetParent(root.transform);
                fuse.transform.position = spots[i];
                fuse.transform.localScale = Vector3.one * 0.25f;
                fuse.GetComponent<MeshRenderer>().sharedMaterial = material;

                var box = fuse.GetComponent<BoxCollider>();
                box.isTrigger = true;

                var pickup = fuse.AddComponent<FusePickup>();
                SetPrivate(pickup, "round", round);
                SetPrivate(pickup, "blinkRenderer", fuse.GetComponent<MeshRenderer>());
            }
        }

        static void BuildExitDoor(RoundManager round, Transform localPlayerRoot, Material material)
        {
            var root = new GameObject("Gameplay_ExitDoor");
            root.transform.position = new Vector3(0f, 0f, 11f);

            Box(root.transform, "Frame_L", new Vector3(-1.8f, 1.5f, 0f), new Vector3(0.4f, 3f, 0.4f), material);
            Box(root.transform, "Frame_R", new Vector3(1.8f, 1.5f, 0f), new Vector3(0.4f, 3f, 0.4f), material);
            Box(root.transform, "Frame_Top", new Vector3(0f, 3.2f, 0f), new Vector3(4f, 0.4f, 0.4f), material);

            var panelGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            panelGo.name = "DoorPanel";
            panelGo.transform.SetParent(root.transform, false);
            panelGo.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            panelGo.transform.localScale = new Vector3(3.2f, 2.9f, 0.15f);
            panelGo.GetComponent<MeshRenderer>().sharedMaterial = material;

            var triggerGo = new GameObject("EscapeTrigger");
            triggerGo.transform.SetParent(root.transform, false);
            triggerGo.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            var trigger = triggerGo.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(3f, 2.5f, 1.2f);

            var door = triggerGo.AddComponent<ExitDoor>();
            SetPrivate(door, "round", round);
            SetPrivate(door, "doorPanel", panelGo.transform);
            SetPrivate(door, "openLocalOffset", new Vector3(0f, 3.2f, 0f));
            SetPrivate(door, "slideSpeed", 2f);
            SetPrivate(door, "localPlayerRoot", localPlayerRoot);
        }

        static void BuildDebugButtons(RoundManager round, DebugPanelController panel, Material boardMaterial)
        {
            var root = new GameObject("Gameplay_DebugPanel");
            root.transform.position = new Vector3(0f, 0f, -1.8f);

            Box(root.transform, "Board", new Vector3(0f, 1.2f, 0f), new Vector3(3.6f, 1.6f, 0.12f), boardMaterial);

            var actions = new[]
            {
                DebugButtonAction.StartRound,
                DebugButtonAction.ClearBloodAndBodies,
                DebugButtonAction.ForceMonster,
                DebugButtonAction.ForceMonkey,
                DebugButtonAction.SpawnGoreRagdoll,
                DebugButtonAction.ToggleMode
            };
            var colors = new[]
            {
                new Color(0.2f, 0.9f, 0.3f),   // start
                new Color(0.9f, 0.9f, 0.9f),   // clear blood/bodies
                new Color(0.9f, 0.15f, 0.1f),  // force monster
                new Color(0.2f, 0.4f, 0.95f),  // force monkey
                new Color(0.95f, 0.8f, 0.15f), // spawn ragdoll
                new Color(0.65f, 0.2f, 0.9f)   // toggle mode
            };

            for (int i = 0; i < actions.Length; i++)
            {
                var buttonMaterial = MakeMaterial("DebugButton_" + actions[i], colors[i]);

                var button = GameObject.CreatePrimitive(PrimitiveType.Cube);
                button.name = "Button_" + actions[i];
                button.transform.SetParent(root.transform, false);
                button.transform.localPosition = new Vector3(-1.4f + i * 0.56f, 1.3f, -0.12f);
                button.transform.localScale = new Vector3(0.4f, 0.4f, 0.16f);
                button.GetComponent<MeshRenderer>().sharedMaterial = buttonMaterial;
                button.GetComponent<BoxCollider>().isTrigger = true;

                var debugButton = button.AddComponent<DebugButton>();
                SetPrivate(debugButton, "action", actions[i]);
                SetPrivate(debugButton, "round", round);
                SetPrivate(debugButton, "panel", panel);
                SetPrivate(debugButton, "buttonVisual", button.transform);
            }
        }

        [MenuItem("Hollow Mall/Polish Mall Scene")]
        public static void Polish()
        {
            try
            {
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var rig = GameObject.Find("XR Rig");
                if (rig == null)
                {
                    Debug.LogError("[Mall] No XR Rig in scene");
                    return;
                }

                var round = Object.FindAnyObjectByType<RoundManager>();
                var session = Object.FindAnyObjectByType<NetworkSession>();

                foreach (var oldName in new[] { "Gameplay_Lighting", "Gameplay_Spawns" })
                {
                    var old = GameObject.Find(oldName);
                    if (old != null) Object.DestroyImmediate(old);
                }

                BuildFlashlight(rig.transform);
                BuildAtriumLights();
                BuildSpawns(round, session, rig.transform);
                ApplyHorrorSettings();

                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                Debug.Log("MALL POLISH OK");
            }
            catch (Exception e)
            {
                Debug.LogError("MALL POLISH FAILED: " + e);
                throw;
            }
        }

        static void BuildFlashlight(Transform rig)
        {
            var head = rig.Find("Head");
            if (head == null || head.Find("Flashlight") != null) return;

            var go = new GameObject("Flashlight");
            go.transform.SetParent(head, false);
            go.transform.localPosition = new Vector3(0.1f, -0.1f, 0.1f);

            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.range = 18f;
            light.spotAngle = 55f;
            light.intensity = 2.2f;
            light.color = new Color(1f, 0.96f, 0.85f);
            light.shadows = LightShadows.Soft;
        }

        static void BuildAtriumLights()
        {
            var root = new GameObject("Gameplay_Lighting");
            // Atrium is open space: half extents 15 x 12 m, ceiling ~9 m.
            for (int ix = -2; ix <= 2; ix++)
                for (int iz = -1; iz <= 1; iz++)
                {
                    var go = new GameObject($"CeilingLight_{ix}_{iz}");
                    go.transform.SetParent(root.transform);
                    go.transform.position = new Vector3(ix * 6f, 8.2f, iz * 7f);

                    var light = go.AddComponent<Light>();
                    light.type = LightType.Point;
                    light.range = 12f;
                    light.intensity = 1.1f;
                    light.color = new Color(1f, 0.88f, 0.55f); // sickly yellow
                    light.shadows = LightShadows.None;

                    var flicker = go.AddComponent<HollowMall.Environment.FlickerLight>();
                    SetPrivate(flicker, "target", light);
                    SetPrivate(flicker, "baseIntensity", 1.1f);
                    SetPrivate(flicker, "flickerChance", 0.35f);
                }
        }

        static void BuildSpawns(RoundManager round, NetworkSession session, Transform rig)
        {
            var root = new GameObject("Gameplay_Spawns");

            var monsterSpawn = new GameObject("Spawn_Monster");
            monsterSpawn.transform.SetParent(root.transform);
            monsterSpawn.transform.position = new Vector3(0f, 0f, -10f);

            Vector3[] spots = { new(-10f, 0f, 8f), new(10f, 0f, 8f), new(-10f, 0f, -6f), new(10f, 0f, -6f) };
            var monkeySpawns = new Transform[spots.Length];
            for (int i = 0; i < spots.Length; i++)
            {
                var go = new GameObject("Spawn_Monkey_" + i);
                go.transform.SetParent(root.transform);
                go.transform.position = spots[i];
                monkeySpawns[i] = go.transform;
            }

            var spawner = root.AddComponent<HollowMall.Spawning.PlayerSpawnManager>();
            SetPrivate(spawner, "round", round);
            SetPrivate(spawner, "monsterSpawn", monsterSpawn.transform);
            SetPrivateObjectArray(spawner, "monkeySpawns", monkeySpawns);
            SetPrivate(spawner, "localPlayerRoot", rig);
        }

        static void ApplyHorrorSettings()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.055f, 0.05f, 0.045f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.018f;
            RenderSettings.fogColor = new Color(0.05f, 0.045f, 0.04f);
        }

        static void EnsureHandColliders(Transform rig)
        {
            foreach (var handName in new[] { "LeftHand", "RightHand" })
            {
                var hand = rig.Find(handName);
                if (hand == null || hand.GetComponent<SphereCollider>() != null) continue;
                var collider = hand.gameObject.AddComponent<SphereCollider>();
                collider.isTrigger = true;
                collider.radius = 0.06f;
            }
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------

        static GameObject Box(Transform parent, string name, Vector3 localPosition, Vector3 localScale, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        static Material MakeMaterial(string name, Color color, bool emission = false)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var material = new Material(shader) { name = name };
            material.SetColor("_BaseColor", color);
            material.SetColor("_Color", color);
            material.SetFloat("_Smoothness", 0.3f);

            if (emission)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * 2f);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }

            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void SetPrivateObjectArray(Object target, string fieldName, Object[] values)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(fieldName);
            if (prop == null)
            {
                Debug.LogWarning($"[Mall] Array field '{fieldName}' not found on {target.GetType().Name}");
                return;
            }
            prop.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetPrivate(Object target, string fieldName, object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(fieldName);
            if (prop == null)
            {
                Debug.LogWarning($"[Mall] Field '{fieldName}' not found on {target.GetType().Name}");
                return;
            }

            switch (value)
            {
                case null: prop.objectReferenceValue = null; break;
                case Object obj: prop.objectReferenceValue = obj; break;
                case Enum e: prop.intValue = Convert.ToInt32(e); break;
                case bool b: prop.boolValue = b; break;
                case int i: prop.intValue = i; break;
                case float f: prop.floatValue = f; break;
                case Vector3 v: prop.vector3Value = v; break;
                case string s: prop.stringValue = s; break;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
