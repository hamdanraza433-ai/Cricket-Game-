using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FreshCricket.Editor
{
    /// <summary>
    /// Generates everything binary (scene, icon) at build time so the GitHub repo
    /// stays text-only and builds from a clean checkout. v0.3.0 24-stroke batting: debug-signed APK,
    /// ARM64 + IL2CPP, landscape locked.
    /// </summary>
    public static class BuildScript
    {
        private const string ScenePath = "Assets/Scenes/Nets.unity";
        private const string IconPath = "Assets/Generated/icon.png";

        public static void PrepareProject()
        {
            Directory.CreateDirectory("Assets/Scenes");
            Directory.CreateDirectory("Assets/Generated");
            if (!File.Exists(ScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            PlayerSettings.companyName = "Fresh Cricket Studio";
            PlayerSettings.productName = "Fresh Test Cricket";
            PlayerSettings.bundleVersion = "0.3.0";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.freshtestcricket.game");
            PlayerSettings.Android.bundleVersionCode = 4;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel25;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.useCustomKeystore = false; // debug signing (Stage 6 = signed release)
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Medium);

            // Runtime code creates materials via Shader.Find; force-include those
            // shaders or they are stripped from the player (found by Linux smoke test).
            var graphics = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(
                "ProjectSettings/GraphicsSettings.asset");
            var so = new SerializedObject(graphics);
            var included = so.FindProperty("m_AlwaysIncludedShaders");
            foreach (string shaderName in new[] { "Standard", "Sprites/Default" })
            {
                var shader = Shader.Find(shaderName);
                bool present = false;
                for (int i = 0; i < included.arraySize; i++)
                    if (included.GetArrayElementAtIndex(i).objectReferenceValue == shader)
                        present = true;
                if (!present)
                {
                    included.InsertArrayElementAtIndex(included.arraySize);
                    included.GetArrayElementAtIndex(included.arraySize - 1)
                            .objectReferenceValue = shader;
                }
            }
            so.ApplyModifiedProperties();

            var icon = MakeIcon();
            File.WriteAllBytes(IconPath, icon.EncodeToPNG());
            AssetDatabase.ImportAsset(IconPath);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            PlayerSettings.SetIcons(NamedBuildTarget.Android, new[] { tex }, IconKind.Application);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Original generated icon: red ball + seam on deep green. No copied artwork.</summary>
        private static Texture2D MakeIcon()
        {
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var bg = new Color(0.05f, 0.30f, 0.14f);
            var ball = new Color(0.72f, 0.06f, 0.08f);
            var seam = Color.white;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x - n / 2f, dy = y - n / 2f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    Color c = bg;
                    if (d < 88f)
                    {
                        c = ball;
                        float seamDist = Mathf.Abs(Mathf.Sin(Mathf.Atan2(dy, dx) * 1f) * d - 34f);
                        if (seamDist < 4f && d > 30f) c = seam;
                        float seamDist2 = Mathf.Abs(Mathf.Sin(Mathf.Atan2(dy, dx) * 1f) * d + 34f);
                        if (seamDist2 < 4f && d > 30f) c = seam;
                    }
                    tex.SetPixel(x, y, c);
                }
            tex.Apply();
            return tex;
        }

        /// <summary>Linux player used only for headless runtime smoke-test + screenshot.</summary>
        public static void BuildLinux()
        {
            PrepareProject();
            Directory.CreateDirectory("Builds/linux");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "Builds/linux/FreshTestCricket",
                target = BuildTarget.StandaloneLinux64,
                options = BuildOptions.None,
            });
            Debug.Log("FRESH_LINUX_RESULT " + report.summary.result);
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                EditorApplication.Exit(2);
        }

        public static void BuildAndroid()
        {
            PrepareProject();
            Directory.CreateDirectory("Builds");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "Builds/FreshTestCricket-v0.3.0.apk",
                target = BuildTarget.Android,
                options = BuildOptions.None,
            });
            Debug.Log("FRESH_BUILD_RESULT " + report.summary.result +
                      " size=" + report.summary.totalSize +
                      " errors=" + report.summary.totalErrors);
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                EditorApplication.Exit(2);
        }
    }
}
