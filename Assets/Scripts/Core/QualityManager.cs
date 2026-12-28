using System;
using UnityEngine;
using TestCricket.Presentation;

namespace TestCricket.Core
{
    /// v0.11.0 Phase 7: graphics quality tiers + FPS counter + perf profiling.
    ///
    /// Replaces the ad-hoc quality handling that existed before:
    ///   - GameController.Awake hard-coded Application.targetFrameRate = 60 and
    ///     (AutoTest only) QualitySettings.SetQualityLevel(0).
    ///   - SetupEnvironment hard-coded shadowDistance 170 / cascades 4, a soft-
    ///     shadow sun, URP post-processing on, and a global PostVolume
    ///     (ACES tonemapping + bloom + vignette + colour adjustments).
    ///   - The settings UI offered LOW/MEDIUM/HIGH (indices 0..2) wired straight
    ///     to SetQualityLevel, but the project only defines TWO quality levels
    ///     (0 = Mobile, 1 = PC in ProjectSettings/QualitySettings.asset), so
    ///     "HIGH" (2) was out of range. Tiers here map onto the levels that
    ///     actually exist, clamped: Low/Medium -> 0, High/Ultra -> last level.
    ///   - Crowd density already existed as StadiumUpgrade3.SetCrowdDensity
    ///     (sector row-bands, front rows survive longest) but nothing drove it.
    ///
    /// Compile safety: TestCricket.Runtime.asmdef already references
    /// Unity.RenderPipelines.Core.Runtime + Unity.RenderPipelines.Universal.Runtime
    /// (GameController uses UnityEngine.Rendering.Volume directly), and
    /// StadiumUpgrade3 is in the same assembly, so post/crowd are toggled
    /// directly. The static callbacks below are still fired on every Apply so
    /// GameController/UI can react (or take over) without this class knowing
    /// about them; both operations are idempotent, so double-applying is safe.
    ///
    /// Nothing here runs by itself: GameController should AddComponent this
    /// (or QualityManager.Ensure(gameObject)) and call ApplyFromPrefs() once
    /// after SetupEnvironment, then Apply(...) from the settings UI.
    public class QualityManager : MonoBehaviour
    {
        public enum QualityTier { Low = 0, Medium = 1, High = 2, Ultra = 3 }

        /// Immutable description of one tier. ProfileFor() is the single source
        /// of truth; Apply() just pushes these values into the engine.
        public struct QualityProfile
        {
            public readonly QualityTier Tier;
            public readonly string Name;
            public readonly bool ShadowsOn;
            public readonly float ShadowDistance;
            public readonly int ShadowCascades;
            public readonly float CrowdDensity01;
            public readonly bool PostOn;
            public readonly float ResolutionScale;
            public readonly int RecommendedFpsCap;
            public readonly int[] TargetFpsCapOptions;
            public readonly string Note;

            public QualityProfile(QualityTier tier, string name, bool shadowsOn,
                float shadowDistance, int shadowCascades, float crowdDensity01,
                bool postOn, float resolutionScale, int recommendedFpsCap, string note)
            {
                Tier = tier; Name = name; ShadowsOn = shadowsOn;
                ShadowDistance = shadowDistance; ShadowCascades = shadowCascades;
                CrowdDensity01 = crowdDensity01; PostOn = postOn;
                ResolutionScale = resolutionScale;
                RecommendedFpsCap = recommendedFpsCap;
                TargetFpsCapOptions = FpsCapOptions;
                Note = note;
            }
        }

        public struct QualityPrefs
        {
            public QualityTier Tier;
            public int FpsCap;
            public bool ShowFps;
        }

        /// Scene census for perf logging / AutoTest. TrianglesApprox counts
        /// drawn triangles per renderer instance (shared meshes counted once
        /// per renderer that draws them), capped at MaxMeshesScanned renderers.
        public struct PerfCounts
        {
            public int Renderers;
            public int SkinnedRenderers;
            public int Lights;
            public int Canvases;
            public int GameObjects;
            public long TrianglesApprox;
            public bool TrianglesCapped;

            public override string ToString()
            {
                return "PERF renderers=" + Renderers + " skinned=" + SkinnedRenderers +
                       " lights=" + Lights + " canvases=" + Canvases +
                       " gameObjects=" + GameObjects + " tris=" + TrianglesApprox +
                       (TrianglesCapped ? " (capped)" : "");
            }
        }

        public static readonly int[] FpsCapOptions = { 30, 60 };

        // PlayerPrefs keys (tc_ prefix, matching tc_stadium / tc_difficulty / ...).
        public const string PrefTier = "tc_quality_tier";
        public const string PrefFpsCap = "tc_quality_fpscap";
        public const string PrefShowFps = "tc_quality_showfps";

        /// Fired on every Apply with the tier's post-processing on/off, after
        /// the Volumes have already been toggled directly.
        public static Action<bool> OnPostToggle;
        /// Fired on every Apply with the tier's crowd density 0..1, after
        /// StadiumUpgrade3.SetCrowdDensity has already been called.
        public static Action<float> OnCrowdDensity;
        /// Fired on every Apply with the full profile that was applied.
        public static Action<QualityProfile> OnApplied;

        // Pre-Apply state matches the first-run default (Medium, see LoadPrefs).
        public QualityTier CurrentTier { get; private set; } = QualityTier.Medium;
        public int CurrentFpsCap { get; private set; } = 60;
        public bool ShowFps { get; private set; }
        public QualityProfile CurrentProfile => ProfileFor(CurrentTier);

        // Native (unscaled) resolution, captured once so repeated Apply calls
        // scale from native instead of compounding on the previous scale.
        static int baseWidth, baseHeight;

        // ---- profiles ----

        public static QualityProfile ProfileFor(QualityTier tier)
        {
            switch (tier)
            {
                case QualityTier.Low:
                    return new QualityProfile(tier, "Low", shadowsOn: false,
                        shadowDistance: 60f, shadowCascades: 1, crowdDensity01: 0.35f,
                        postOn: false, resolutionScale: 0.70f, recommendedFpsCap: 30,
                        note: "Weak phones: no shadows/post, sparse crowd, 70% resolution.");
                case QualityTier.Medium:
                    return new QualityProfile(tier, "Medium", shadowsOn: true,
                        shadowDistance: 110f, shadowCascades: 2, crowdDensity01: 0.65f,
                        postOn: true, resolutionScale: 0.85f, recommendedFpsCap: 60,
                        note: "First-run default: soft shadows to 110m, post on, 85% resolution.");
                case QualityTier.Ultra:
                    return new QualityProfile(tier, "Ultra", shadowsOn: true,
                        shadowDistance: 220f, shadowCascades: 4, crowdDensity01: 1.0f,
                        postOn: true, resolutionScale: 1.0f, recommendedFpsCap: 60,
                        note: "Flagships/PC: shadows reach the far stands (220m); " +
                              "same crowd/resolution as High, only shadow range grows.");
                default: // High — matches the v0.10 hard-coded look (170m/4 cascades).
                    return new QualityProfile(QualityTier.High, "High", shadowsOn: true,
                        shadowDistance: 170f, shadowCascades: 4, crowdDensity01: 1.0f,
                        postOn: true, resolutionScale: 1.0f, recommendedFpsCap: 60,
                        note: "Full crowd, post on, native resolution, 170m shadows.");
            }
        }

        /// Only 30/60 are offered; anything else snaps to the nearest option
        /// (<= 30 -> 30, otherwise 60). Never returns an uncapped -1: an
        /// uncapped phone just burns battery between deliveries.
        public static int SanitizeFpsCap(int fpsCap) => fpsCap <= 30 ? 30 : 60;

        // ---- apply ----

        public static QualityManager Ensure(GameObject host)
        {
            if (host == null) return null;
            var qm = host.GetComponent<QualityManager>();
            return qm != null ? qm : host.AddComponent<QualityManager>();
        }

        public void Apply(QualityTier tier) => Apply(tier, CurrentFpsCap, ShowFps);

        public void ApplyFromPrefs()
        {
            var p = LoadPrefs();
            Apply(p.Tier, p.FpsCap, p.ShowFps);
        }

        public void Apply(QualityTier tier, int fpsCap, bool showFps)
        {
            var profile = ProfileFor(tier);
            CurrentTier = profile.Tier;
            CurrentFpsCap = SanitizeFpsCap(fpsCap);
            ShowFps = showFps;

            // Unity quality level: project defines only 0=Mobile, 1=PC, so
            // Low/Medium use Mobile and High/Ultra use the top level, clamped
            // to whatever levels exist if more are added later.
            int levelCount = QualitySettings.names != null ? QualitySettings.names.Length : 1;
            int level = profile.Tier <= QualityTier.Medium ? 0 : levelCount - 1;
            level = Mathf.Clamp(level, 0, Mathf.Max(0, levelCount - 1));
            if (levelCount > 0 && QualitySettings.GetQualityLevel() != level)
                QualitySettings.SetQualityLevel(level, true);

            // Shadows: global distance/cascades + the sun itself. Only the
            // on/off mode is touched on lights — strength/bias stay as
            // GameController/ApplyEnvironment set them per session.
            QualitySettings.shadows = profile.ShadowsOn ? ShadowQuality.All : ShadowQuality.Disable;
            QualitySettings.shadowDistance = profile.ShadowDistance;
            QualitySettings.shadowCascades = profile.ShadowCascades;
            foreach (var light in FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (light == null || light.type != LightType.Directional) continue;
                light.shadows = profile.ShadowsOn ? LightShadows.Soft : LightShadows.None;
            }

            Application.targetFrameRate = CurrentFpsCap;

            // Tier/resolution changes hitch for a frame or two; restart the
            // auto-quality monitor so the change itself can't trigger a
            // suggestion. The once-per-session latch is NOT reset.
            perfWindowTime = 0f; perfWindowFrames = 0; perfBadWindows = 0;
            perfGraceUntil = Time.realtimeSinceStartup + PerfGraceSeconds;

            ApplyResolutionScale(profile.ResolutionScale);
            ApplyPost(profile.PostOn);

            StadiumUpgrade3.SetCrowdDensity(profile.CrowdDensity01);
            // v2.0.0: push tier into instancing/volumetric/DoF config.
            GraphicsConfig.ApplyTier((int)profile.Tier);
            OnCrowdDensity?.Invoke(profile.CrowdDensity01);
            OnPostToggle?.Invoke(profile.PostOn);
            OnApplied?.Invoke(profile);

            Debug.Log("QUALITY tier=" + profile.Name + " level=" + level +
                      " shadows=" + (profile.ShadowsOn ? "soft/" + profile.ShadowDistance + "m/" + profile.ShadowCascades + "c" : "off") +
                      " crowd=" + profile.CrowdDensity01.ToString("0.00") +
                      " post=" + (profile.PostOn ? "on" : "off") +
                      " resScale=" + profile.ResolutionScale.ToString("0.00") +
                      " fpsCap=" + CurrentFpsCap + " showFps=" + ShowFps);
        }

        static void ApplyPost(bool on)
        {
            foreach (var vol in FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (vol != null) vol.enabled = on;
            // Also stop the camera paying for the post pass entirely on Low.
            foreach (var cam in FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (cam == null) continue;
                var urp = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                if (urp != null) urp.renderPostProcessing = on;
            }
        }

        static void ApplyResolutionScale(float scale)
        {
            scale = Mathf.Clamp(scale, 0.5f, 1.0f);
#if UNITY_EDITOR
            // SetResolution would resize the editor Game view; the scale is
            // still recorded in the profile/log for inspection.
            Debug.Log("QUALITY resolution scale " + scale.ToString("0.00") + " skipped in editor");
            return;
#else
            if (Screen.width <= 0 || Screen.height <= 0) return; // headless
            if (baseWidth <= 0 || baseHeight <= 0)
            {
                // currentResolution is the display's native mode on Android,
                // unaffected by earlier SetResolution calls.
                var native = Screen.currentResolution;
                baseWidth = native.width > 0 ? native.width : Screen.width;
                baseHeight = native.height > 0 ? native.height : Screen.height;
            }
            int w = Mathf.Max(320, Mathf.RoundToInt(baseWidth * scale));
            int h = Mathf.Max(180, Mathf.RoundToInt(baseHeight * scale));
            if (w != Screen.width || h != Screen.height)
                Screen.SetResolution(w, h, FullScreenMode.FullScreenWindow);
#endif
        }

        // ---- persistence ----

        /// True once the user has picked a tier in Settings (key written by
        /// SavePrefs). First run has no key and gets the default below.
        public static bool HasSavedPrefs => PlayerPrefs.HasKey(PrefTier);

        /// First-run default (v1.0.0): Medium / 60 fps / FPS hidden.
        /// Justification: the menu scene census is ~3,591 renderers /
        /// ~1.61M triangles before a ball is bowled; High adds 170m/4-cascade
        /// shadows, full crowd and native resolution on top, which is a lot
        /// for a mid-range phone. Medium keeps the same look (post on, soft
        /// shadows) at 110m/2 cascades, 65% crowd and 85% resolution
        /// (~28% fewer pixels), still targeting the 60 fps cap. Users can
        /// raise it in Settings > Graphics.
        /// Existing users are untouched: GetInt's default only applies when
        /// the key is absent, and ApplyFromPrefs never writes prefs, so a
        /// saved tier always wins and the default re-applies each launch
        /// only until the user makes an explicit choice.
        public static QualityPrefs LoadPrefs()
        {
            int tier = Mathf.Clamp(PlayerPrefs.GetInt(PrefTier, (int)QualityTier.Medium),
                                   (int)QualityTier.Low, (int)QualityTier.Ultra);
            return new QualityPrefs
            {
                Tier = (QualityTier)tier,
                FpsCap = SanitizeFpsCap(PlayerPrefs.GetInt(PrefFpsCap, 60)),
                ShowFps = PlayerPrefs.GetInt(PrefShowFps, 0) != 0,
            };
        }

        public static void SavePrefs(QualityTier tier, int fpsCap, bool showFps)
        {
            PlayerPrefs.SetInt(PrefTier, (int)tier);
            PlayerPrefs.SetInt(PrefFpsCap, SanitizeFpsCap(fpsCap));
            PlayerPrefs.SetInt(PrefShowFps, showFps ? 1 : 0);
            PlayerPrefs.Save();
        }

        public void SavePrefs() => SavePrefs(CurrentTier, CurrentFpsCap, ShowFps);

        // ---- FPS counter + auto-quality suggestion (v1.0.0) ----

        float smoothedDelta = 1f / 60f;
        GUIStyle fpsStyle;

        public float Fps => smoothedDelta > 0f ? 1f / smoothedDelta : 0f;
        public float FrameMs => smoothedDelta * 1000f;
        public string FpsText => Mathf.RoundToInt(Fps) + " FPS (" + FrameMs.ToString("0.0") + " ms)";

        /// GameController sets this true only during actual gameplay
        /// (not menu/tour/pause); the monitor ignores all other frames so
        /// menu orbit or a paused game can never trigger a suggestion.
        public bool MonitorGameplay { get; set; }

        /// Average FPS over the last completed ~4s gameplay window.
        /// 0 until the first window completes. (AutoTest hook.)
        public float FpsAverage { get; private set; }

        /// True once the low-FPS suggestion has fired this session.
        /// One-time per session; never reset, even if the tier changes.
        /// (AutoTest hook.)
        public bool AutoQualitySuggested { get; private set; }

        /// Fired once per session when gameplay FPS stays under the
        /// threshold: (suggestedTier, windowFpsAverage). This class never
        /// changes the tier itself — the user decides in Settings.
        public event Action<QualityTier, float> OnAutoQualitySuggested;

        const float PerfWindowSeconds = 4f;
        const float PerfSuggestBelowFps = 24f;
        const int PerfBadWindowsNeeded = 2; // sustained: ~8s under threshold
        const float PerfGraceSeconds = 2f;  // ignore hitches after Apply
        float perfWindowTime;
        int perfWindowFrames;
        int perfBadWindows;
        float perfGraceUntil;

        void Update()
        {
            // Cap dt: after backgrounding, unscaledDeltaTime can be seconds
            // long and would poison both the EMA and the perf window.
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.5f);
            if (dt <= 0f) return;
            // EMA (~0.5s window at 60fps): readable, still reacts to hitches.
            smoothedDelta = Mathf.Lerp(smoothedDelta, dt, 0.05f);
            UpdatePerfMonitor(dt);
        }

        void UpdatePerfMonitor(float dt)
        {
            if (!MonitorGameplay)
            {
                // Discard the partial window; keep the bad-window streak and
                // FpsAverage so a pause/menu dip doesn't erase real evidence.
                perfWindowTime = 0f; perfWindowFrames = 0;
                return;
            }
            if (Time.realtimeSinceStartup < perfGraceUntil) return;
            perfWindowTime += dt;
            perfWindowFrames++;
            if (perfWindowTime < PerfWindowSeconds) return;

            float avg = perfWindowFrames / perfWindowTime;
            FpsAverage = avg;
            perfWindowTime = 0f; perfWindowFrames = 0;

            bool bad = avg < PerfSuggestBelowFps && CurrentTier > QualityTier.Low;
            perfBadWindows = bad ? perfBadWindows + 1 : 0;
            Debug.Log("TC_PERF fpsAvg=" + avg.ToString("0.0") + " tier=" + CurrentTier +
                      " cap=" + CurrentFpsCap + " badWindows=" + perfBadWindows +
                      "/" + PerfBadWindowsNeeded);

            if (!bad || perfBadWindows < PerfBadWindowsNeeded || AutoQualitySuggested)
                return;
            AutoQualitySuggested = true; // latch before firing: once per session
            // Medium -> Low; High/Ultra -> Medium (one meaningful step down
            // to a tier that keeps shadows/post where possible).
            QualityTier suggested = CurrentTier == QualityTier.Medium
                ? QualityTier.Low : QualityTier.Medium;
            Debug.Log("TC_PERF SUGGEST tier=" + CurrentTier + "->" + suggested +
                      " fpsAvg=" + avg.ToString("0.0"));
            try { OnAutoQualitySuggested?.Invoke(suggested, avg); }
            catch (Exception e) { Debug.LogWarning("TC_PERF suggestion handler failed: " + e.Message); }
        }

        void OnGUI()
        {
            if (!ShowFps) return;
            if (fpsStyle == null)
            {
                fpsStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.UpperRight,
                    fontStyle = FontStyle.Bold,
                };
                fpsStyle.normal.textColor = Color.white;
            }
            fpsStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height / 28f), 14, 40);
            float w = 340f, h = fpsStyle.fontSize + 14f;
            var rect = new Rect(Screen.width - w - 12f, 8f, w, h);
            // Dark plate first so it stays readable over sky/crowd.
            var prev = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.45f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = prev;
            GUI.Label(new Rect(rect.x - 8f, rect.y + 4f, w, h), FpsText, fpsStyle);
        }

        // ---- perf census ----

        const int MaxMeshesScanned = 6000;

        public static PerfCounts ProfileCounts()
        {
            var counts = new PerfCounts();
            var renderers = FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            counts.Renderers = renderers.Length;
            int scanned = 0;
            foreach (var r in renderers)
            {
                if (r == null) continue;
                Mesh mesh = null;
                if (r is SkinnedMeshRenderer skinned)
                {
                    counts.SkinnedRenderers++;
                    mesh = skinned.sharedMesh;
                }
                else
                {
                    var filter = r.GetComponent<MeshFilter>();
                    if (filter != null) mesh = filter.sharedMesh;
                }
                if (mesh == null) continue;
                if (scanned >= MaxMeshesScanned) { counts.TrianglesCapped = true; break; }
                scanned++;
                // GetIndexCount avoids mesh.triangles' big array allocation.
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                    counts.TrianglesApprox += (long)mesh.GetIndexCount(sub) / 3;
            }
            counts.Lights = FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            counts.Canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            counts.GameObjects = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            return counts;
        }

        /// Convenience: census + one log line, returns the counts.
        public static PerfCounts LogProfileCounts()
        {
            var counts = ProfileCounts();
            Debug.Log(counts.ToString());
            return counts;
        }

        // ---- distance LOD ----

        /// Toggle renderers under root by camera distance; returns how many
        /// are hidden after the call. Skinned renderers (players) are skipped
        /// by default so a fielder can never vanish. Hysteresis (show again
        /// inside 92% of hideBeyond) stops boundary flicker. Call it on roots
        /// this system owns (surroundings/props) — it re-enables renderers it
        /// finds in range, so don't point it at things disabled for other
        /// reasons. Cheap enough per second, not per frame, on big roots.
        public static int ApplyDistanceLod(Transform root, Camera cam, float hideBeyond,
                                           bool skipSkinned = true)
        {
            if (root == null || cam == null || hideBeyond <= 0f) return 0;
            Vector3 camPos = cam.transform.position;
            float showWithin = hideBeyond * 0.92f;
            int hidden = 0;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (skipSkinned && r is SkinnedMeshRenderer) continue;
                float dist = Vector3.Distance(camPos, r.bounds.center);
                if (r.enabled && dist > hideBeyond) r.enabled = false;
                else if (!r.enabled && dist < showWithin) r.enabled = true;
                if (!r.enabled) hidden++;
            }
            return hidden;
        }
    }
}
