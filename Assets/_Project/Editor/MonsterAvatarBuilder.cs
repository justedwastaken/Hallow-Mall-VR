using System;
using HollowMall.Monster;
using HollowMall.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HollowMall.EditorTools
{
    /// <summary>
    /// Attaches the rigged monster to the XR rig in Dev_Mall and wires
    /// RoleController.monsterBodyRoots + MonsterAbilities.
    /// Run: -executeMethod HollowMall.EditorTools.MonsterAvatarBuilder.Assemble
    /// </summary>
    public static class MonsterAvatarBuilder
    {
        const string ScenePath = "Assets/_Project/Scenes/Dev_Mall.unity";
        const string MonsterModelPath = "Assets/_Project/Art/Characters/Monster/Rigged/monster_rigged.fbx";

        // Kept slightly behind the camera so the head mesh never covers the view.
        static readonly Vector3 BodyCenterOffset = new(0f, 1.0f, -0.35f);
        const float BodyScale = 1f;

        [MenuItem("Hollow Mall/Assemble Monster Avatar (Mall)")]
        public static void Assemble()
        {
            try
            {
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var rig = GameObject.Find("XR Rig");
                if (rig == null)
                {
                    Debug.LogError("[MonsterAvatar] No XR Rig in scene");
                    return;
                }

                var old = rig.transform.Find("MonsterBody");
                if (old != null) Object.DestroyImmediate(old.gameObject);

                var model = AssetDatabase.LoadAssetAtPath<GameObject>(MonsterModelPath);
                if (model == null)
                {
                    AssetDatabase.ImportAsset(MonsterModelPath, ImportAssetOptions.ForceUpdate);
                    model = AssetDatabase.LoadAssetAtPath<GameObject>(MonsterModelPath);
                }
                if (model == null)
                {
                    Debug.LogError("[MonsterAvatar] Model not importable: " + MonsterModelPath);
                    return;
                }

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, rig.transform);
                instance.name = "MonsterBody";
                instance.transform.localScale = Vector3.one * BodyScale;

                var renderers = instance.GetComponentsInChildren<Renderer>();
                if (renderers.Length > 0)
                {
                    Bounds bounds = renderers[0].bounds;
                    foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                    Vector3 centerLocal = rig.transform.InverseTransformPoint(bounds.center);
                    instance.transform.localPosition += BodyCenterOffset - centerLocal;
                }

                foreach (var collider in instance.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
                foreach (var body in instance.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(body);

                WireRoleController(rig);
                WireAbilities(rig);

                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                Debug.Log("MONSTER AVATAR OK");
            }
            catch (Exception e)
            {
                Debug.LogError("MONSTER AVATAR FAILED: " + e);
                throw;
            }
        }

        static void WireRoleController(GameObject rig)
        {
            var role = rig.GetComponent<RoleController>();
            if (role == null)
            {
                Debug.LogWarning("[MonsterAvatar] RoleController missing on rig");
                return;
            }

            var so = new SerializedObject(role);
            var prop = so.FindProperty("monsterBodyRoots");
            prop.arraySize = 1;
            prop.GetArrayElementAtIndex(0).objectReferenceValue = rig.transform.Find("MonsterBody")?.gameObject;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void WireAbilities(GameObject rig)
        {
            var abilities = rig.GetComponent<MonsterAbilities>();
            if (abilities == null) abilities = rig.AddComponent<MonsterAbilities>();

            var so = new SerializedObject(abilities);
            SetRef(so, "body", rig.GetComponent<Rigidbody>());
            SetRef(so, "lungeDirection", rig.transform.Find("Head"));
            SetRef(so, "roarOrigin", rig.transform.Find("Head"));
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetRef(SerializedObject so, string field, Object value)
        {
            var prop = so.FindProperty(field);
            if (prop != null) prop.objectReferenceValue = value;
            else Debug.LogWarning("[MonsterAvatar] Field not found: " + field);
        }
    }
}
