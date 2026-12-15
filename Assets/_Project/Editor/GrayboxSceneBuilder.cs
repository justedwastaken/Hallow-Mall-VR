using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GorillaLocomotion;
using HollowMall.Core;
using HollowMall.Gore;
using HollowMall.Input;
using HollowMall.Interaction;
using HollowMall.Modes;
using HollowMall.Networking;
using HollowMall.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HollowMall.EditorTools
{
    /// <summary>
    /// Builds the M0 gray-box scene programmatically:
    /// XR rig with GorillaLocomotion + simple drivers, climbable test geometry,
    /// round systems, debug panel, blood decal prefab and gore audio wiring.
    /// Run: Unity.exe -batchmode -quit -projectPath . -executeMethod HollowMall.EditorTools.GrayboxSceneBuilder.Build -logFile -
    /// </summary>
    public static class GrayboxSceneBuilder
    {
        const string ScenesFolder = "Assets/_Project/Scenes";
        const string MaterialsFolder = "Assets/_Project/Art/Materials/Graybox";
        const string PrefabsFolder = "Assets/_Project/Prefabs/VFX";
        const string SettingsFolder = "Assets/_Project/Settings";
        const string ScenePath = ScenesFolder + "/Dev_Graybox.unity";
        const string MallScenePath = ScenesFolder + "/Dev_Mall.unity";
        const string MallModelPath = "Assets/_Project/Art/Environment/Mall/Source/mall_blockout.glb";

        [MenuItem("Hollow Mall/Build Graybox Scene")]
        public static void Build()
        {
            try
            {
                EnsureFolders();
                int playerLayer = EnsureLayer("Player");
                var materials = CreateMaterials();

                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

                BuildLighting();
                BuildEnvironment(materials);
                BuildXRRig(playerLayer);
                BuildSystems();

                PlayerSettings.colorSpace = ColorSpace.Linear;

                EditorSceneManager.SaveScene(scene, ScenePath);
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
                AssetDatabase.SaveAssets();
                Debug.Log("GRAYBOX OK: " + ScenePath);
            }
            catch (Exception e)
            {
                Debug.LogError("GRAYBOX FAILED: " + e);
                throw;
            }
        }

        [MenuItem("Hollow Mall/Build Mall Scene")]
        public static void BuildMall()
        {
            try
            {
                EnsureFolders();
                int playerLayer = EnsureLayer("Player");
                CreateMaterials();

                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

                BuildLighting();
                BuildMallEnvironment();
                BuildXRRig(playerLayer);
                BuildSystems();

                PlayerSettings.colorSpace = ColorSpace.Linear;

                EditorSceneManager.SaveScene(scene, MallScenePath);
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MallScenePath, true) };
                AssetDatabase.SaveAssets();
                Debug.Log("MALLSCENE OK: " + MallScenePath);
            }
            catch (Exception e)
            {
                Debug.LogError("MALLSCENE FAILED: " + e);
                throw;
            }
        }

        static void BuildMallEnvironment()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(MallModelPath);
            if (model == null)
            {
                // Stale meta from before glTFast was installed: force the ScriptedImporter to claim it.
                AssetDatabase.ImportAsset(MallModelPath, ImportAssetOptions.ForceUpdate);
                model = AssetDatabase.LoadAssetAtPath<GameObject>(MallModelPath);
            }
            if (model == null)
            {
                Debug.LogError($"[Graybox] Mall model not importable: {MallModelPath} (is glTFast installed?)");
                return;
            }

            var mall = (GameObject)PrefabUtility.InstantiatePrefab(model);
            mall.name = "Mall_Blockout";
            GameObjectUtility.SetStaticEditorFlags(mall, StaticEditorFlags.BatchingStatic);

            // The GLB has no colliders: add a MeshCollider + Surface to every mesh.
            int colliders = 0;
            foreach (var filter in mall.GetComponentsInChildren<MeshFilter>())
            {
                var go = filter.gameObject;
                if (go.GetComponent<Collider>() == null)
                {
                    var meshCollider = go.AddComponent<MeshCollider>();
                    meshCollider.sharedMesh = filter.sharedMesh;
                    colliders++;
                }
                if (go.GetComponent<Surface>() == null)
                {
                    var surface = go.AddComponent<Surface>();
                    surface.slipPercentage = 0.03f;
                }
            }

            var renderers = mall.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                Bounds bounds = renderers[0].bounds;
                foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                Debug.Log($"[Graybox] Mall bounds center={bounds.center} size={bounds.size} renderers={renderers.Length} colliders+={colliders}");
            }
        }

        // ------------------------------------------------------------------
        // Setup helpers
        // ------------------------------------------------------------------

        static void EnsureFolders()
        {
            foreach (var folder in new[] { ScenesFolder, MaterialsFolder, PrefabsFolder, SettingsFolder })
            {
                if (AssetDatabase.IsValidFolder(folder)) continue;
                Directory.CreateDirectory(folder);
                AssetDatabase.Refresh();
            }
        }

        static int EnsureLayer(string name)
        {
            var tagManager = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0];
            var so = new SerializedObject(tagManager);
            var layers = so.FindProperty("layers");

            for (int i = 8; i < layers.arraySize; i++)
                if (layers.GetArrayElementAtIndex(i).stringValue == name) return i;

            for (int i = 8; i < layers.arraySize; i++)
            {
                var element = layers.GetArrayElementAtIndex(i);
                if (!string.IsNullOrEmpty(element.stringValue)) continue;
                element.stringValue = name;
                so.ApplyModifiedPropertiesWithoutUndo();
                return i;
            }
            return 0;
        }

        static Dictionary<string, Material> CreateMaterials()
        {
            return new Dictionary<string, Material>
            {
                ["floor"] = MakeMaterial("Mall_Floor", new Color(0.35f, 0.32f, 0.26f), 0.35f),
                ["wall"] = MakeMaterial("Mall_Wall", new Color(0.55f, 0.48f, 0.32f), 0.15f),
                ["prop"] = MakeMaterial("Prop_Green", new Color(0.2f, 0.3f, 0.2f), 0.2f),
                ["railing"] = MakeMaterial("Railing_Metal", new Color(0.3f, 0.3f, 0.32f), 0.6f),
                ["blood"] = MakeBloodMaterial()
            };
        }

        static Material MakeMaterial(string name, Color color, float smoothness)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var mat = new Material(shader) { name = name };
            mat.SetColor("_BaseColor", color);
            mat.SetColor("_Color", color);
            mat.SetFloat("_Smoothness", smoothness);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static Material MakeBloodMaterial()
        {
            string path = $"{MaterialsFolder}/Blood_Decal.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            var mat = new Material(shader) { name = "Blood_Decal" };
            mat.SetColor("_BaseColor", new Color(0.3f, 0.015f, 0.015f, 0.9f));
            mat.SetFloat("_Surface", 1f); // transparent
            mat.SetFloat("_Blend", 0f);   // alpha
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        /// <summary>Assigns a [SerializeField] private field through SerializedObject.</summary>
        static void SetPrivate(Object target, string fieldName, object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(fieldName);
            if (prop == null)
            {
                Debug.LogWarning($"[Graybox] Field '{fieldName}' not found on {target.GetType().Name}");
                return;
            }

            switch (value)
            {
                case null: prop.objectReferenceValue = null; break;
                case Object obj: prop.objectReferenceValue = obj; break;
                case LayerMask mask: prop.intValue = mask.value; break;
                case Enum e: prop.intValue = Convert.ToInt32(e); break;
                case bool b: prop.boolValue = b; break;
                case int i: prop.intValue = i; break;
                case float f: prop.floatValue = f; break;
                case string s: prop.stringValue = s; break;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------
        // Scene content
        // ------------------------------------------------------------------

        static void BuildLighting()
        {
            var go = new GameObject("Directional Light");
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1f;
            light.shadows = LightShadows.Soft;
            go.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.22f, 0.2f, 0.18f);
        }

        static void BuildEnvironment(Dictionary<string, Material> materials)
        {
            var env = new GameObject("Environment").transform;

            var floor = Box("Floor", env, new Vector3(0f, -0.05f, 0f), new Vector3(40f, 0.1f, 40f), materials["floor"]);
            AddSurface(floor, 0.06f);

            Box("Wall_N", env, new Vector3(0f, 4f, 20f), new Vector3(40f, 8f, 0.5f), materials["wall"]);
            Box("Wall_S", env, new Vector3(0f, 4f, -20f), new Vector3(40f, 8f, 0.5f), materials["wall"]);
            Box("Wall_E", env, new Vector3(20f, 4f, 0f), new Vector3(0.5f, 8f, 40f), materials["wall"]);
            Box("Wall_W", env, new Vector3(-20f, 4f, 0f), new Vector3(0.5f, 8f, 40f), materials["wall"]);

            // Climbable ramp.
            var ramp = Box("Ramp", env, new Vector3(8f, 1.2f, 6f), new Vector3(4f, 0.3f, 8f), materials["prop"]);
            ramp.transform.localRotation = Quaternion.Euler(-25f, 0f, 0f);
            AddSurface(ramp, 0.1f);

            // Climb tower with staggered ledges.
            var tower = new GameObject("ClimbTower").transform;
            tower.SetParent(env, false);
            tower.localPosition = new Vector3(-8f, 0f, -6f);
            for (int i = 0; i < 5; i++)
            {
                var ledge = Box($"Ledge_{i}", tower,
                    new Vector3((i % 2 == 0 ? -0.8f : 0.8f), 1f + i * 1.1f, (i % 2 == 0 ? 0.8f : -0.8f)),
                    new Vector3(1.8f, 0.25f, 1.8f), materials["prop"]);
                AddSurface(ledge, 0.02f);
            }

            // Pillars.
            for (int i = 0; i < 4; i++)
            {
                float x = i < 2 ? -6f : 6f;
                float z = i % 2 == 0 ? -6f : 6f;
                var pillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pillar.name = "Pillar_" + i;
                pillar.transform.SetParent(env, false);
                pillar.transform.localPosition = new Vector3(x, 3f, z);
                pillar.transform.localScale = new Vector3(0.8f, 3f, 0.8f);
                pillar.GetComponent<MeshRenderer>().sharedMaterial = materials["railing"];
                AddSurface(pillar, 0.03f);
            }

            // Raised platform with railing.
            Box("Platform", env, new Vector3(0f, 1.5f, 8f), new Vector3(8f, 0.3f, 5f), materials["prop"]);
            Box("Rail_Front", env, new Vector3(0f, 2.1f, 10.4f), new Vector3(8f, 1f, 0.1f), materials["railing"]);
            for (int i = 0; i < 6; i++)
                Box($"Rail_Post_{i}", env, new Vector3(-3.5f + i * 1.4f, 1.9f, 10.4f), new Vector3(0.08f, 0.8f, 0.08f), materials["railing"]);

            // Stacked crates.
            Box("Crate_1", env, new Vector3(4f, 0.5f, -8f), new Vector3(1f, 1f, 1f), materials["prop"]);
            Box("Crate_2", env, new Vector3(4f, 1.5f, -8f), new Vector3(1f, 1f, 1f), materials["prop"]);
            Box("Crate_3", env, new Vector3(4.9f, 0.5f, -8.4f), new Vector3(1f, 1f, 1f), materials["prop"]);
        }

        static GameObject Box(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        static void AddSurface(GameObject go, float slip)
        {
            var surface = go.AddComponent<Surface>();
            surface.slipPercentage = slip;
        }

        static void BuildXRRig(int playerLayer)
        {
            var rig = new GameObject("XR Rig");
            rig.layer = playerLayer;

            var rb = rig.AddComponent<Rigidbody>();
            rb.mass = 1f;
            rb.useGravity = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.constraints = RigidbodyConstraints.FreezeRotation;

            var body = rig.AddComponent<CapsuleCollider>();
            body.center = new Vector3(0f, 0.9f, 0f);
            body.height = 1.5f;
            body.radius = 0.28f;

            var head = new GameObject("Head");
            head.transform.SetParent(rig.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            head.layer = playerLayer;
            var camera = head.AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.nearClipPlane = 0.05f;
            head.AddComponent<AudioListener>();
            var headSphere = head.AddComponent<SphereCollider>();
            headSphere.radius = 0.15f;
            headSphere.isTrigger = true;

            var leftHand = MakeHand("LeftHand", rig, playerLayer);
            var rightHand = MakeHand("RightHand", rig, playerLayer);

            var leftFollower = new GameObject("LeftHandFollower");
            leftFollower.transform.SetParent(rig.transform, false);
            var rightFollower = new GameObject("RightHandFollower");
            rightFollower.transform.SetParent(rig.transform, false);

            var driver = rig.AddComponent<SimpleXRDriver>();
            SetPrivate(driver, "head", head.transform);
            SetPrivate(driver, "leftHand", leftHand.transform);
            SetPrivate(driver, "rightHand", rightHand.transform);

            // GorillaLocomotion - the actual Gorilla Tag movement code (MIT).
            var gt = rig.AddComponent<GorillaLocomotion.Player>();
            gt.headCollider = headSphere;
            gt.bodyCollider = body;
            gt.leftHandFollower = leftFollower.transform;
            gt.rightHandFollower = rightFollower.transform;
            gt.leftHandTransform = leftHand.transform;
            gt.rightHandTransform = rightHand.transform;
            gt.velocityHistorySize = 6;
            gt.maxArmLength = 1f;
            gt.unStickDistance = 1f;
            gt.velocityLimit = 1.4f;
            gt.maxJumpSpeed = 8f;
            gt.jumpMultiplier = 2.5f;
            gt.minimumRaycastDistance = 0.05f;
            gt.defaultSlideFactor = 0.03f;
            gt.defaultPrecision = 0.995f;
            gt.locomotionEnabledLayers = ~(1 << playerLayer);
            gt.leftHandOffset = Vector3.zero;
            gt.rightHandOffset = Vector3.zero;
        }

        static GameObject MakeHand(string name, GameObject rig, int playerLayer)
        {
            var hand = new GameObject(name);
            hand.transform.SetParent(rig.transform, false);
            hand.layer = playerLayer;

            // Trigger collider so world triggers (fuses, buttons, exit door) can feel the hand.
            var handTrigger = hand.AddComponent<SphereCollider>();
            handTrigger.isTrigger = true;
            handTrigger.radius = 0.06f;

            var grabber = hand.AddComponent<HandGrabber>();
            var velocity = hand.AddComponent<HandVelocityEstimator>();

            SetPrivate(grabber, "ownerKind", GrabberKind.MonkeyHand);
            SetPrivate(grabber, "attachPoint", hand.transform);
            SetPrivate(grabber, "velocityEstimator", velocity);
            SetPrivate(grabber, "grabMask", ~(1 << playerLayer));

            return hand;
        }

        static void BuildSystems()
        {
            var systems = new GameObject("Systems");

            var session = systems.AddComponent<NetworkSession>();
            var round = systems.AddComponent<RoundManager>();
            var normal = systems.AddComponent<NormalMode>();
            var monster = systems.AddComponent<BeTheMonsterMode>();

            var config = AssetDatabase.LoadAssetAtPath<RoundConfig>($"{SettingsFolder}/RoundConfig.asset");
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<RoundConfig>();
                AssetDatabase.CreateAsset(config, $"{SettingsFolder}/RoundConfig.asset");
            }

            SetPrivate(round, "config", config);
            SetPrivate(round, "session", session);

            var roundSo = new SerializedObject(round);
            var modes = roundSo.FindProperty("modes");
            modes.arraySize = 2;
            modes.GetArrayElementAtIndex(0).objectReferenceValue = normal;
            modes.GetArrayElementAtIndex(1).objectReferenceValue = monster;
            roundSo.ApplyModifiedPropertiesWithoutUndo();

            // Blood decals: build a quad prefab.
            var bloodManager = systems.AddComponent<BloodDecalManager>();
            var decalPrefab = CreateBloodDecalPrefab();
            SetPrivate(bloodManager, "decalPrefab", decalPrefab.GetComponent<BloodDecal>());

            // Gore audio wired to the placeholder SFX.
            var goreAudio = systems.AddComponent<GoreAudioDirector>();
            WireGoreAudio(goreAudio);

            var debug = systems.AddComponent<DebugPanelController>();
            SetPrivate(debug, "round", round);
            SetPrivate(debug, "session", session);
            SetPrivate(debug, "blood", bloodManager);

            var spawn = new GameObject("SpawnPoint");
            spawn.transform.position = new Vector3(0f, 0f, -4f);

            var dummy = CreateGoreTestDummy();
            SetPrivate(debug, "goreRagdollPrefab", dummy);
            SetPrivate(debug, "ragdollSpawnPoint", spawn.transform);
        }

        static GameObject CreateBloodDecalPrefab()
        {
            const string path = PrefabsFolder + "/BloodDecal.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;

            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "BloodDecal";
            Object.DestroyImmediate(go.GetComponent<Collider>());

            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/Blood_Decal.mat");

            var decal = go.AddComponent<BloodDecal>();
            SetPrivate(decal, "quadRenderer", renderer);

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        static void WireGoreAudio(GoreAudioDirector director)
        {
            var so = new SerializedObject(director);
            var entries = so.FindProperty("entries");

            var mapping = new (GoreEvent evt, string[] prefixes)[]
            {
                (GoreEvent.ArmRip, new[] { "gore_arm_rip" }),
                (GoreEvent.LegRip, new[] { "gore_arm_rip_03", "bone_snap" }),
                (GoreEvent.HeadRip, new[] { "gore_head_rip", "torso_split" }),
                (GoreEvent.TorsoSplit, new[] { "torso_split" }),
                (GoreEvent.JawRip, new[] { "jaw_rip", "blood_drip" }),
                (GoreEvent.BoneSnap, new[] { "bone_snap" })
            };

            entries.arraySize = mapping.Length;
            for (int i = 0; i < mapping.Length; i++)
            {
                var element = entries.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("evt").intValue = (int)mapping[i].evt;

                var clips = LoadClips("Assets/_Project/Audio/SFX/Placeholders/Gore", mapping[i].prefixes);
                var clipsProp = element.FindPropertyRelative("clips");
                clipsProp.arraySize = clips.Count;
                for (int c = 0; c < clips.Count; c++)
                    clipsProp.GetArrayElementAtIndex(c).objectReferenceValue = clips[c];

                element.FindPropertyRelative("volume").floatValue = 1f;
                element.FindPropertyRelative("pitchRange").vector2Value = new Vector2(0.85f, 1.15f);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static List<AudioClip> LoadClips(string folder, string[] prefixes)
        {
            var clips = new List<AudioClip>();
            if (!Directory.Exists(folder)) return clips;

            foreach (var file in Directory.GetFiles(folder, "*.wav").OrderBy(f => f))
            {
                string name = Path.GetFileNameWithoutExtension(file);
                if (!prefixes.Any(p => name.StartsWith(p))) continue;

                string assetPath = file.Replace("\\", "/");
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
                if (clip != null) clips.Add(clip);
            }
            return clips;
        }

        // ------------------------------------------------------------------
        // Gore test dummy (debug panel: "Spawn Gore Ragdoll")
        // ------------------------------------------------------------------

        static GameObject CreateGoreTestDummy()
        {
            const string path = PrefabsFolder + "/GoreTestDummy.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;

            var flesh = MakeMaterial("Dummy_Flesh", new Color(0.55f, 0.25f, 0.2f), 0.45f);

            var root = new GameObject("GoreTestDummy");
            root.AddComponent<GoreProp>();

            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 60f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            var body = root.AddComponent<CapsuleCollider>();
            body.center = new Vector3(0f, 0.9f, 0f);
            body.height = 1.2f;
            body.radius = 0.25f;

            var injury = root.AddComponent<HollowMall.Player.InjuryController>();

            var heartbeat = root.AddComponent<HollowMall.Player.HeartbeatController>();
            var source = root.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            SetPrivate(heartbeat, "source", source);
            WireHeartbeatClips(heartbeat);
            SetPrivate(injury, "heartbeat", heartbeat);

            var blood = root.AddComponent<BloodSource>();
            SetPrivate(blood, "body", rb);

            var torso = MakePart("Torso", root.transform, PrimitiveType.Capsule,
                new Vector3(0f, 0.9f, 0f), new Vector3(0.45f, 0.45f, 0.45f),
                flesh, GrabbableKind.MonkeyBody, null);
            SetPrivate(blood, "dripPoint", torso.transform);

            MakePart("Head", root.transform, PrimitiveType.Sphere,
                new Vector3(0f, 1.45f, 0f), Vector3.one * 0.3f,
                flesh, GrabbableKind.MonkeyLimb, injury, LimbId.Head, blood);

            MakePart("Arm_L", root.transform, PrimitiveType.Capsule,
                new Vector3(-0.35f, 1.05f, 0f), new Vector3(0.15f, 0.45f, 0.15f),
                flesh, GrabbableKind.MonkeyLimb, injury, LimbId.LeftArm, blood, Quaternion.Euler(0f, 0f, 60f));
            MakePart("Arm_R", root.transform, PrimitiveType.Capsule,
                new Vector3(0.35f, 1.05f, 0f), new Vector3(0.15f, 0.45f, 0.15f),
                flesh, GrabbableKind.MonkeyLimb, injury, LimbId.RightArm, blood, Quaternion.Euler(0f, 0f, -60f));

            MakePart("Leg_L", root.transform, PrimitiveType.Capsule,
                new Vector3(-0.18f, 0.4f, 0f), new Vector3(0.18f, 0.4f, 0.18f),
                flesh, GrabbableKind.MonkeyLimb, injury, LimbId.LeftLeg, blood);
            MakePart("Leg_R", root.transform, PrimitiveType.Capsule,
                new Vector3(0.18f, 0.4f, 0f), new Vector3(0.18f, 0.4f, 0.18f),
                flesh, GrabbableKind.MonkeyLimb, injury, LimbId.RightLeg, blood);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static GameObject MakePart(string name, Transform parent, PrimitiveType type, Vector3 localPos, Vector3 localScale,
            Material material, GrabbableKind kind, HollowMall.Player.InjuryController victim,
            LimbId limb = LimbId.Head, BloodSource stumpBlood = null, Quaternion? rotation = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            if (rotation.HasValue) go.transform.localRotation = rotation.Value;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;

            // Swap the primitive collider for a trigger used by hand detection.
            Object.DestroyImmediate(go.GetComponent<Collider>());
            var trigger = go.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 0.5f;

            var grabbable = go.AddComponent<Grabbable>();
            SetPrivate(grabbable, "kind", kind);

            if (victim != null)
            {
                var joint = go.AddComponent<SeverableJoint>();
                SetPrivate(joint, "limb", limb);
                SetPrivate(joint, "victim", victim);
                SetPrivate(joint, "limbVisual", go);
                SetPrivate(joint, "stumpAnchor", go.transform);
                SetPrivate(joint, "severThreshold", 1.5f);
                if (stumpBlood != null) SetPrivate(joint, "stumpBlood", stumpBlood);
                SetPrivate(grabbable, "joint", joint);
            }

            return go;
        }

        static void WireHeartbeatClips(HollowMall.Player.HeartbeatController heartbeat)
        {
            var so = new SerializedObject(heartbeat);
            var beats = so.FindProperty("beats");
            var clips = LoadClips("Assets/_Project/Audio/SFX/Placeholders/Heartbeat", new[] { "heartbeat" });
            beats.arraySize = clips.Count;
            for (int i = 0; i < clips.Count; i++)
                beats.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
