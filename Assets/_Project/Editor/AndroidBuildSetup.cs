using System;
using UnityEditor;
using UnityEngine;

namespace HollowMall.EditorTools
{
    /// <summary>
    /// Points Unity at the manually installed Android toolchain and builds the Quest APK.
    /// Run: -executeMethod HollowMall.EditorTools.AndroidBuildSetup.BuildQuest
    /// </summary>
    public static class AndroidBuildSetup
    {
        const string AndroidTools = @"C:\Users\ELITE\AndroidTools";
        const string NdKVersion = "26.1.10909125";
        const string ApkPath = "Builds/Quest/HollowMall.apk";

        [MenuItem("Hollow Mall/Configure Android Tools")]
        public static void Configure()
        {
            EditorPrefs.SetString("JdkPath", AndroidTools + @"\jdk");
            EditorPrefs.SetString("SdkPath", AndroidTools + @"\sdk");
            EditorPrefs.SetString("NdkPath", AndroidTools + @"\sdk\ndk\" + NdKVersion);

            var android = UnityEditor.Build.NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(android, "com.hollowmall.game");
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel34;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.colorSpace = ColorSpace.Linear;

            Debug.Log("ANDROID TOOLS CONFIGURED");
        }

        [MenuItem("Hollow Mall/Build Quest APK")]
        public static void BuildQuest()
        {
            try
            {
                Configure();

                if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                    EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

                var options = new BuildPlayerOptions
                {
                    scenes = new[] { "Assets/_Project/Scenes/Dev_Mall.unity" },
                    locationPathName = ApkPath,
                    target = BuildTarget.Android,
                    options = BuildOptions.Development
                };

                var report = BuildPipeline.BuildPlayer(options);
                var summary = report.summary;
                Debug.Log($"BUILD RESULT: {summary.result} errors={summary.totalErrors} size={summary.totalSize}");

                if (summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                    throw new Exception("Build failed: " + summary.result);

                Debug.Log("QUEST BUILD OK: " + ApkPath);
            }
            catch (Exception e)
            {
                Debug.LogError("QUEST BUILD FAILED: " + e);
                throw;
            }
        }
    }
}
