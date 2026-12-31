using UnityEditor;
using UnityEngine;

namespace FreshCricket.Editor
{
    /// <summary>Headless screenshot: xvfb-run Unity -batchmode -executeMethod
    /// FreshCricket.Editor.ScreenshotTool.Capture -freshScreenshot &lt;path&gt;</summary>
    public static class ScreenshotTool
    {
        private static float _start;
        private static bool _captured;

        public static void Capture()
        {
            _start = Time.realtimeSinceStartup;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            float elapsed = Time.realtimeSinceStartup - _start;
            if (!_captured && elapsed > 4.5f)
            {
                _captured = true;
                string path = "/tmp/fresh-nets.png";
                var args = System.Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length - 1; i++)
                    if (args[i] == "-freshScreenshot") path = args[i + 1];
                ScreenCapture.CaptureScreenshot(path);
                Debug.Log("SCREENSHOT_SAVED " + path);
            }
            if (elapsed > 6f)
            {
                EditorApplication.update -= Tick;
                EditorApplication.Exit(0);
            }
        }
    }
}
