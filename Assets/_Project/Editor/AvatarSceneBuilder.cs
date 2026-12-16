using System;
using HollowMall.Core;
using HollowMall.Gore;
using HollowMall.Interaction;
using HollowMall.Networking;
using HollowMall.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HollowMall.EditorTools
{
    /// <summary>
    /// Assembles the monkey avatar parts onto the XR rig in Dev_Graybox and wires
    /// RoleController + RipController. Part offsets/scales are intentionally constants
    /// at the top - easy to tune once seen in the Editor.
    /// Run: -executeMethod HollowMall.EditorTools.AvatarSceneBuilder.Assemble
    /// </summary>
    public static class AvatarSceneBuilder
    {
        const string ScenePath = "Assets/_Project/Scenes/Dev_Graybox.unity";
        const string MallScenePath = "Assets/_Project/Scenes/Dev_Mall.unity";
        const string MonkeyModelPath = "Assets/_Project/Art/Characters/Monkey/Source/monkey_parts.glb";

        // Tuning constants (local offsets of each part's center, and scale).
        static readonly Vector3 HeadOffset = new(0f, -0.02f, 0.05f);
        static readonly Vector3 TorsoOffset = new(0f, 0.85f, -0.05f);
        static readonly Vector3 HandOffset = new(0f, 0f, 0.05f);
        static readonly Vector3 ForearmOffset = new(0f, 0f, -0.25f);
        static readonly Vector3 TailOffset = new(0f, 0.7f, -0.12f);
        const float HeadScale = 1.8f;
        const float TorsoScale = 1.4f;
        const float HandScale = 1.5f;
        const float ForearmScale = 1.2f;

        [MenuItem("Hollow Mall/Assemble Monkey Avatar")]
        public static void Assemble() => AssembleIn(ScenePath);

        [MenuItem("Hollow Mall/Assemble Monkey Avatar (Mall)")]
        public static void AssembleMall() => AssembleIn(MallScenePath);

        /// <summary>
        /// Attaches only the hand/forearm visuals to the XR rig hands in the mall scene.
        /// The full assemble also swaps body roots, which would clobber the monster wiring.
        /// Run: -executeMethod HollowMall.EditorTools.AvatarSceneBuilder.AssembleHandsMall
        /// </summary>
        [MenuItem("Hollow Mall/Assemble Monkey Hands Only (Mall)")]
        public static void AssembleHandsMall() => AssembleHandsIn(MallScenePath);

        static void AssembleHandsIn(string scenePath)
        {
            try
            {
                var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

                var rig = GameObject.Find("XR Rig");
                if (rig == null)
                {
                    Debug.LogError("[Avatar] No XR Rig found in " + scenePath);
                    return;
                }

                var leftHand = rig.transform.Find("LeftHand");
                var rightHand = rig.transform.Find("RightHand");
                if (leftHand == null || rightHand == null)
                {
                    Debug.LogError("[Avatar] XR Rig is missing LeftHand/RightHand");
                    return;
                }

                foreach (var existing in rig.GetComponentsInChildren<Transform>(true))
                    if (existing.name is "Avatar_LeftHand" or "Avatar_RightHand" or "Avatar_LeftForearm" or "Avatar_RightForearm")
                        Object.DestroyImmediate(existing.gameObject);

                var model = LoadModel(MonkeyModelPath);
                if (model == null)
                {
                    Debug.LogError("[Avatar] Monkey model not importable: " + MonkeyModelPath);
                    return;
                }

                // Plain instantiate, not InstantiatePrefab: parts cannot be reparented
                // onto the rig while they live inside a prefab instance.
                var source = Object.Instantiate(model);
                source.name = "Avatar_Monkey_Source";

                int attached = 0;
                if (Attach(source, "LeftHand", leftHand, "Avatar_LeftHand", HandOffset, HandScale)) attached++;
                if (Attach(source, "RightHand", rightHand, "Avatar_RightHand", HandOffset, HandScale)) attached++;
                if (Attach(source, "LeftForearm", leftHand, "Avatar_LeftForearm", ForearmOffset, ForearmScale)) attached++;
                if (Attach(source, "RightForearm", rightHand, "Avatar_RightForearm", ForearmOffset, ForearmScale)) attached++;

                Object.DestroyImmediate(source);

                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();

                if (attached == 0)
                    Debug.LogError("HANDS FAILED: no hand parts attached");
                else
                    Debug.Log($"HANDS OK ({attached}/4 attached)");
            }
            catch (Exception e)
            {
                Debug.LogError("HANDS FAILED: " + e);
                throw;
            }
        }

        static void AssembleIn(string scenePath)
        {
            try
            {
                var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

                var rig = GameObject.Find("XR Rig");
                if (rig == null)
                {
                    Debug.LogError("[Avatar] No XR Rig found in " + scenePath);
                    return;
                }

                var head = rig.transform.Find("Head");
                var leftHand = rig.transform.Find("LeftHand");
                var rightHand = rig.transform.Find("RightHand");
                if (head == null || leftHand == null || rightHand == null)
                {
                    Debug.LogError("[Avatar] XR Rig is missing Head/LeftHand/RightHand");
                    return;
                }

                foreach (var existing in rig.GetComponentsInChildren<Transform>(true))
                    if (existing.name.StartsWith("Avatar_"))
                        Object.DestroyImmediate(existing.gameObject);

                var model = LoadModel(MonkeyModelPath);
                if (model == null)
                {
                    Debug.LogError("[Avatar] Monkey model not importable: " + MonkeyModelPath);
                    return;
                }

                // Plain instantiate, not InstantiatePrefab: parts cannot be reparented
                // onto the rig while they live inside a prefab instance.
                var source = Object.Instantiate(model);
                source.name = "Avatar_Monkey_Source";

                Attach(source, "Head", head, "Avatar_Head", HeadOffset, HeadScale);
                Attach(source, "Torso", rig.transform, "Avatar_Torso", TorsoOffset, TorsoScale);
                Attach(source, "LeftHand", leftHand, "Avatar_LeftHand", HandOffset, HandScale);
                Attach(source, "RightHand", rightHand, "Avatar_RightHand", HandOffset, HandScale);
                Attach(source, "LeftForearm", leftHand, "Avatar_LeftForearm", ForearmOffset, ForearmScale);
                Attach(source, "RightForearm", rightHand, "Avatar_RightForearm", ForearmOffset, ForearmScale);
                Attach(source, "Tail", rig.transform, "Avatar_Tail", TailOffset, 1f);

                Object.DestroyImmediate(source);

                WireRoleController(rig);

                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                Debug.Log("AVATAR OK");
            }
            catch (Exception e)
            {
                Debug.LogError("AVATAR FAILED: " + e);
                throw;
            }
        }

        static GameObject LoadModel(string path)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (model != null) return model;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        static bool Attach(GameObject sourceRoot, string partName, Transform target, string newName, Vector3 desiredCenterLocal, float scale)
        {
            var part = FindDeep(sourceRoot.transform, partName);
            if (part == null)
            {
                Debug.LogWarning("[Avatar] Part not found: " + partName);
                return false;
            }

            part.localScale = Vector3.one * scale;
            Vector3 worldCenter = GetBoundsCenter(part.gameObject);

            part.SetParent(target, worldPositionStays: true);
            part.name = newName;

            // Put the part's geometric center on the desired local offset.
            Vector3 centerLocal = target.InverseTransformPoint(worldCenter);
            part.localPosition += desiredCenterLocal - centerLocal;

            foreach (var collider in part.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
            foreach (var body in part.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(body);
            return true;
        }

        static Vector3 GetBoundsCenter(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return go.transform.position;
            Bounds bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            return bounds.center;
        }

        static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                var result = FindDeep(child, name);
                if (result != null) return result;
            }
            return null;
        }

        static void WireRoleController(GameObject rig)
        {
            var round = Object.FindAnyObjectByType<RoundManager>();
            var session = Object.FindAnyObjectByType<NetworkSession>();
            var leftGrabber = rig.transform.Find("LeftHand")?.GetComponent<HandGrabber>();
            var rightGrabber = rig.transform.Find("RightHand")?.GetComponent<HandGrabber>();

            var rip = rig.GetComponent<RipController>();
            if (rip == null) rip = rig.AddComponent<RipController>();
            SetPrivate(rip, "leftHand", leftGrabber);
            SetPrivate(rip, "rightHand", rightGrabber);
            SetPrivate(rip, "ripSpeed", 2.5f);
            SetPrivate(rip, "damageRate", 1.2f);

            var role = rig.GetComponent<RoleController>();
            if (role == null) role = rig.AddComponent<RoleController>();
            SetPrivate(role, "round", round);
            SetPrivate(role, "session", session);
            SetPrivate(role, "ripController", rip);
            SetPrivateObjectArray(role, "hands", new Object[] { leftGrabber, rightGrabber });
            SetPrivateObjectArray(role, "monkeyBodyRoots", AvatarRoots(rig));
            SetPrivateObjectArray(role, "monsterBodyRoots", Array.Empty<Object>());
        }

        static Object[] AvatarRoots(GameObject rig)
        {
            var list = new System.Collections.Generic.List<Object>();
            foreach (Transform child in rig.transform)
                if (child.name.StartsWith("Avatar_") && child.name != "Avatar_Monkey_Source")
                    list.Add(child.gameObject);
            return list.ToArray();
        }

        static void SetPrivate(Object target, string fieldName, object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(fieldName);
            if (prop == null)
            {
                Debug.LogWarning($"[Avatar] Field '{fieldName}' not found on {target.GetType().Name}");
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
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetPrivateObjectArray(Object target, string fieldName, Object[] values)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(fieldName);
            if (prop == null)
            {
                Debug.LogWarning($"[Avatar] Array field '{fieldName}' not found on {target.GetType().Name}");
                return;
            }
            prop.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
