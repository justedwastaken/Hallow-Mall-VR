using System;
using HollowMall.Gore;
using HollowMall.Interaction;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HollowMall.EditorTools
{
    /// <summary>
    /// Creates the severed-limb and stump prefabs and patches the GoreTestDummy
    /// so ripping actually throws a physical limb and leaves a bleeding stump.
    /// Run: -executeMethod HollowMall.EditorTools.GoreAssetsBuilder.Build
    /// </summary>
    public static class GoreAssetsBuilder
    {
        const string PrefabsFolder = "Assets/_Project/Prefabs/Gore";
        const string DummyPath = "Assets/_Project/Prefabs/VFX/GoreTestDummy.prefab";
        const string MaterialsFolder = "Assets/_Project/Art/Materials/Graybox";

        [MenuItem("Hollow Mall/Build Gore Assets")]
        public static void Build()
        {
            try
            {
                if (!AssetDatabase.IsValidFolder(PrefabsFolder))
                {
                    System.IO.Directory.CreateDirectory(PrefabsFolder);
                    AssetDatabase.Refresh();
                }

                var flesh = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/Dummy_Flesh.mat");

                var limb = CreateSeveredLimb(flesh);
                var stump = CreateStump(flesh);
                PatchDummy(limb, stump);

                AssetDatabase.SaveAssets();
                Debug.Log("GORE ASSETS OK");
            }
            catch (Exception e)
            {
                Debug.LogError("GORE ASSETS FAILED: " + e);
                throw;
            }
        }

        static GameObject CreateSeveredLimb(Material flesh)
        {
            const string path = PrefabsFolder + "/SeveredLimb.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;

            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = "SeveredLimb";
            go.transform.localScale = new Vector3(0.12f, 0.2f, 0.12f);
            if (flesh != null) go.GetComponent<MeshRenderer>().sharedMaterial = flesh;

            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 3f;
            go.AddComponent<GoreProp>();

            var blood = go.AddComponent<BloodSource>();
            SetPrivate(blood, "body", rb);
            SetPrivate(blood, "dripPoint", go.transform);
            SetPrivate(blood, "dripsPerSecond", 8f);

            var grabbable = go.AddComponent<Grabbable>();
            SetPrivate(grabbable, "kind", GrabbableKind.Ragdoll);

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        static GameObject CreateStump(Material flesh)
        {
            const string path = PrefabsFolder + "/Stump.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;

            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Stump";
            go.transform.localScale = new Vector3(0.1f, 0.1f, 0.1f);
            if (flesh != null) go.GetComponent<MeshRenderer>().sharedMaterial = flesh;
            Object.DestroyImmediate(go.GetComponent<Collider>());

            var blood = go.AddComponent<BloodSource>();
            SetPrivate(blood, "dripPoint", go.transform);
            SetPrivate(blood, "dripsPerSecond", 10f);

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        static void PatchDummy(GameObject limbPrefab, GameObject stumpPrefab)
        {
            var root = PrefabUtility.LoadPrefabContents(DummyPath);
            if (root == null)
            {
                Debug.LogWarning("[Gore] GoreTestDummy prefab not found: " + DummyPath);
                return;
            }

            int patched = 0;
            foreach (var joint in root.GetComponentsInChildren<SeverableJoint>(true))
            {
                SetPrivate(joint, "severedLimbPrefab", limbPrefab);
                SetPrivate(joint, "stumpPrefab", stumpPrefab);
                patched++;
            }

            PrefabUtility.SaveAsPrefabAsset(root, DummyPath);
            PrefabUtility.UnloadPrefabContents(root);
            Debug.Log($"[Gore] Patched {patched} joints on the test dummy");
        }

        static void SetPrivate(Object target, string fieldName, object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(fieldName);
            if (prop == null)
            {
                Debug.LogWarning($"[Gore] Field '{fieldName}' not found on {target.GetType().Name}");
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
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
