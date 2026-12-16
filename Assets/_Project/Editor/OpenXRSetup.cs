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

            AssetDatabase.SaveAssets();
            Debug.Log("OPENXR FEATURES OK");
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
