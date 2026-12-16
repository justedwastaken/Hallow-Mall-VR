using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HollowMall.EditorTools
{
    /// <summary>
    /// Headless play-mode smoke test: loads a scene, runs play mode for a few seconds,
    /// exits non-zero if any script exception is logged (XR init noise on a machine
    /// without a headset is counted separately and ignored).
    /// Run: Unity.exe -batchmode -projectPath . -executeMethod HollowMall.EditorTools.PlayModeSmokeTest.Run -logFile -
    /// </summary>
    public static class PlayModeSmokeTest
    {
        const string ScenePath = "Assets/_Project/Scenes/Dev_Mall.unity";
        const double DurationSeconds = 8;

        static double _start;
        static int _errors;
        static int _xrNoise;
        static bool _done;

        public static void Run()
        {
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;

            Application.logMessageReceived += OnLog;
            EditorSceneManager.OpenScene(ScenePath);
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        static void OnLog(string condition, string stackTrace, LogType type)
        {
            if (_done) return;
            if (type != LogType.Error && type != LogType.Exception) return;
            if (condition.StartsWith("[Smoke]")) return;

            // No headset on this machine: XR initialization complaints are expected.
            if (condition.Contains("OpenXR") || condition.Contains("XR") && stackTrace.Contains("UnityEngine.XR"))
            {
                _xrNoise++;
                return;
            }

            _errors++;
            Debug.LogError($"[Smoke] ERROR {_errors}: {condition}\n{stackTrace}");
        }

        static void Tick()
        {
            if (_start == 0) _start = EditorApplication.timeSinceStartup;
            if (EditorApplication.timeSinceStartup - _start < DurationSeconds) return;

            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            _done = true;
            Debug.Log($"[Smoke] DONE errors={_errors} xrNoise={_xrNoise}");
            EditorApplication.Exit(_errors == 0 ? 0 : 1);
        }
    }
}
