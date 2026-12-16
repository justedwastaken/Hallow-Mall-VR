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
        const string NdKVersion = "27.2.12479018";
        const string ApkPath = "Builds/Quest/HollowMall.apk";

        [MenuItem("Hollow Mall/Configure Android Tools")]
        public static void Configure()
        {
            string jdk = AndroidTools + @"\jdk";
            string sdk = AndroidTools + @"\sdk";
            string ndk = AndroidTools + @"\sdk\ndk\" + NdKVersion;

            EditorPrefs.SetString("JdkPath", jdk);
            EditorPrefs.SetString("SdkPath", sdk);
            EditorPrefs.SetString("NdkPath", ndk);

            // Legacy key names older Unity versions read.
            EditorPrefs.SetString("AndroidSdkRoot", sdk);
            EditorPrefs.SetString("AndroidNdkRoot", ndk);
            EditorPrefs.SetString("AndroidJavaHome", jdk);

            // Unity 6 stores external tool paths on AndroidExternalToolsSettings - set via reflection.
            SetExternalTool("UnityEditor.Android.AndroidExternalToolsSettings", "sdkRootPath", sdk);
            SetExternalTool("UnityEditor.Android.AndroidExternalToolsSettings", "ndkRootPath", ndk);
            SetExternalTool("UnityEditor.Android.AndroidExternalToolsSettings", "jdkRootPath", jdk);

            var android = UnityEditor.Build.NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(android, "com.hollowmall.game");
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel34;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.colorSpace = ColorSpace.Linear;

            // GLES3 only: the conservative choice for Quest startup stability (URP supports it).
#pragma warning disable CS0618 // BuildTarget overload is the only one available here
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
#pragma warning restore CS0618

            // Swappy frame pacing must be off in VR: the XR runtime paces frames.
            PlayerSettings.Android.optimizedFramePacing = false;

            Debug.Log("ANDROID TOOLS CONFIGURED");
        }

        [MenuItem("Hollow Mall/Build Quest APK")]
        public static void BuildQuest() => BuildInternal("Assets/_Project/Scenes/Dev_Mall.unity", ApkPath);

        /// <summary>Diagnostic build with the minimal gray-box scene.</summary>
        [MenuItem("Hollow Mall/Build Quest APK (Graybox)")]
        public static void BuildQuestGraybox() => BuildInternal("Assets/_Project/Scenes/Dev_Graybox.unity", "Builds/Quest/HollowMallGraybox.apk");

        static void BuildInternal(string scene, string outputPath)
        {
            try
            {
                Configure();

                if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                    EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

                var options = new BuildPlayerOptions
                {
                    scenes = new[] { scene },
                    locationPathName = outputPath,
                    target = BuildTarget.Android,
                    options = BuildOptions.Development
                };

                var report = BuildPipeline.BuildPlayer(options);
                var summary = report.summary;
                Debug.Log($"BUILD RESULT: {summary.result} errors={summary.totalErrors} size={summary.totalSize}");

                if (summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                    throw new Exception("Build failed: " + summary.result);

                Debug.Log("QUEST BUILD OK: " + outputPath);
            }
            catch (Exception e)
            {
                Debug.LogError("QUEST BUILD FAILED: " + e);
                throw;
            }
        }

        static void SetExternalTool(string typeName, string propertyName, string value)
        {
            var type = Type.GetType(typeName + ", UnityEditor.Android.Extensions");
            if (type == null)
            {
                Debug.LogWarning("[AndroidSetup] Type not found: " + typeName);
                return;
            }

            var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            var prop = type.GetProperty(propertyName, flags);
            if (prop == null)
            {
                var names = Array.ConvertAll(type.GetProperties(flags), p => p.Name);
                Debug.LogWarning($"[AndroidSetup] {typeName}.{propertyName} not found. Available: {string.Join(", ", names)}");
                return;
            }

            if (!prop.CanWrite)
            {
                Debug.LogWarning($"[AndroidSetup] {typeName}.{propertyName} is read-only");
                return;
            }

            prop.SetValue(null, value);
            Debug.Log($"[AndroidSetup] Set {typeName}.{propertyName} = {value}");
        }
    }
}
