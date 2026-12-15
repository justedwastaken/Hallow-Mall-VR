using System;
using System.IO;
using UnityEditor;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

namespace HollowMall.EditorTools
{
    /// <summary>
    /// One-shot project setup, run headless:
    /// Unity.exe -batchmode -quit -projectPath . -executeMethod HollowMall.EditorTools.ProjectBootstrap.All -logFile -
    /// Creates the URP pipeline asset, XR settings with the OpenXR loader + Quest features,
    /// and sets the core player settings. Safe to re-run.
    /// </summary>
    public static class ProjectBootstrap
    {
        const string SettingsFolder = "Assets/_Project/Settings";
        const string XRFolder = "Assets/XR";
        const string PackageId = "com.hollowmall.game";

        public static void All()
        {
            try
            {
                EnsureFolders();
                SetupURP();
                SetupXR();
                SetupPlayerSettings();
                AssetDatabase.SaveAssets();
                Debug.Log("BOOTSTRAP OK");
            }
            catch (Exception e)
            {
                Debug.LogError("BOOTSTRAP FAILED: " + e);
                throw;
            }
        }

        static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder(SettingsFolder))
            {
                Directory.CreateDirectory(SettingsFolder);
                AssetDatabase.Refresh();
            }
            if (!AssetDatabase.IsValidFolder(XRFolder))
            {
                Directory.CreateDirectory(XRFolder);
                AssetDatabase.Refresh();
            }
        }

        static void SetupURP()
        {
            string rendererPath = SettingsFolder + "/HollowMall_Renderer.asset";
            string pipelinePath = SettingsFolder + "/HollowMall_URP.asset";

            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, rendererPath);
            }

            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
            if (pipeline == null)
            {
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, pipelinePath);
            }

            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            Debug.Log("[Bootstrap] URP assigned: " + pipelinePath);
        }

        static void SetupXR()
        {
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget buildTargetSettings) || buildTargetSettings == null)
            {
                buildTargetSettings = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(buildTargetSettings, XRFolder + "/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, buildTargetSettings, true);
            }

            SetupXRForBuildTarget(buildTargetSettings, BuildTargetGroup.Android);
            SetupXRForBuildTarget(buildTargetSettings, BuildTargetGroup.Standalone);
        }

        static void SetupXRForBuildTarget(XRGeneralSettingsPerBuildTarget buildTargetSettings, BuildTargetGroup group)
        {
            XRGeneralSettings settings = buildTargetSettings.SettingsForBuildTarget(group);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<XRGeneralSettings>();
                settings.name = group + " XR General Settings";
                AssetDatabase.CreateAsset(settings, $"{XRFolder}/{group} XR General Settings.asset");

                var manager = ScriptableObject.CreateInstance<XRManagerSettings>();
                manager.name = group + " XR Manager Settings";
                AssetDatabase.CreateAsset(manager, $"{XRFolder}/{group} XR Manager Settings.asset");

                settings.Manager = manager;
                buildTargetSettings.SetSettingsForBuildTarget(group, settings);
            }
            else if (settings.Manager == null)
            {
                var manager = ScriptableObject.CreateInstance<XRManagerSettings>();
                manager.name = group + " XR Manager Settings";
                AssetDatabase.CreateAsset(manager, $"{XRFolder}/{group} XR Manager Settings.asset");
                settings.Manager = manager;
            }

            bool assigned = XRPackageMetadataStore.AssignLoader(settings.Manager, "UnityEngine.XR.OpenXR.OpenXRLoader", group);
            Debug.Log($"[Bootstrap] OpenXR loader for {group}: {assigned}");

            var openXRSettings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            if (openXRSettings == null) return;

            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(openXRSettings)))
            {
                switch (asset)
                {
                    case OculusTouchControllerProfile touch:
                        touch.enabled = true;
                        break;
                    case MetaQuestFeature quest:
                        quest.enabled = group == BuildTargetGroup.Android;
                        break;
                }
            }
            EditorUtility.SetDirty(openXRSettings);
        }

        static void SetupPlayerSettings()
        {
            PlayerSettings.companyName = "Hollow Mall";
            PlayerSettings.productName = "Hollow Mall";
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, PackageId);

            // Quest needs ARM64 + IL2CPP.
            try
            {
                PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Bootstrap] Android player settings skipped (module not installed?): " + e.Message);
            }

            // Active input handling = Both (Input System + legacy), required by XR Interaction Toolkit.
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets != null && assets.Length > 0)
            {
                var so = new SerializedObject(assets[0]);
                var prop = so.FindProperty("activeInputHandler");
                if (prop != null && prop.intValue != 2)
                {
                    prop.intValue = 2;
                    so.ApplyModifiedProperties();
                    Debug.Log("[Bootstrap] Active input handling set to Both.");
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[Bootstrap] Player settings applied.");
        }
    }
}
