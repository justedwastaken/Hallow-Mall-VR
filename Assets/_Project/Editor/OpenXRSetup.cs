using UnityEditor;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;

namespace HollowMall.EditorTools
{
    /// <summary>
    /// Enables the OpenXR features Quest needs (Meta Quest Support + controller profiles).
    /// Without these the APK has no VR intent category and the headset launches it flat.
    /// Run: -executeMethod HollowMall.EditorTools.OpenXRSetup.EnableQuestFeatures
    /// </summary>
    public static class OpenXRSetup
    {
        const string MetaQuestSupport = "com.unity.openxr.feature.metaquest";
        const string OculusTouch = "com.unity.openxr.feature.input.oculustouch";
        const string QuestTouchPlus = "com.unity.openxr.feature.input.metaquestplus";

        [MenuItem("Hollow Mall/Enable Quest OpenXR Features")]
        public static void EnableQuestFeatures()
        {
            Enable(BuildTargetGroup.Android, MetaQuestSupport, OculusTouch, QuestTouchPlus);
            // Standalone (editor via Link) only needs the controller profile.
            Enable(BuildTargetGroup.Standalone, OculusTouch, QuestTouchPlus);
            WireXRManager();

            AssetDatabase.SaveAssets();
            Debug.Log("OPENXR FEATURES OK");
        }

        /// <summary>
        /// The XRGeneralSettings assets were created from script with an empty m_Manager,
        /// so the build falls back to an empty loader-less manager and XR never ships in
        /// the player (no OpenXR session on device). Wire in the managers that actually
        /// hold the OpenXR loader and mark the assets dirty so the change persists.
        /// </summary>
        static void WireXRManager()
        {
            Wire("Assets/XR/Android XR General Settings.asset", "Assets/XR/Android XR Manager Settings.asset");
            Wire("Assets/XR/Standalone XR General Settings.asset", "Assets/XR/Standalone XR Manager Settings.asset");
        }

        static void Wire(string generalPath, string managerPath)
        {
            var general = AssetDatabase.LoadAssetAtPath<UnityEngine.XR.Management.XRGeneralSettings>(generalPath);
            var manager = AssetDatabase.LoadAssetAtPath<UnityEngine.XR.Management.XRManagerSettings>(managerPath);
            if (general == null || manager == null)
            {
                Debug.LogWarning($"[OpenXR] Wire failed: general={general} manager={manager}");
                return;
            }

            var so = new SerializedObject(general);
            var prop = so.FindProperty("m_Manager");
            if (prop == null)
            {
                Debug.LogWarning("[OpenXR] m_Manager property not found");
                return;
            }
            prop.objectReferenceValue = manager;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(general);
            Debug.Log($"[OpenXR] Wired {manager.name} into {general.name}");
        }

        static void Enable(BuildTargetGroup group, params string[] featureIds)
        {
            // Populates OpenXRSettings.features from the feature definitions.
            FeatureHelpers.RefreshFeatures(group);

            foreach (var id in featureIds)
            {
                var feature = FeatureHelpers.GetFeatureWithIdForBuildTarget(group, id);
                if (feature == null)
                {
                    Debug.LogWarning($"[OpenXR] Feature not found for {group}: {id}");
                    continue;
                }
                feature.enabled = true;
                Debug.Log($"[OpenXR] Enabled {id} for {group}");
            }
        }
    }
}
