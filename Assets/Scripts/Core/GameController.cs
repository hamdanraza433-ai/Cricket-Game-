using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TestCricket.Data;
using TestCricket.Gameplay;
using TestCricket.Presentation;
using TestCricket.UI;

namespace TestCricket.Core
{
    /// Phase 1 integrated match controller: Quick Test (20-over innings), batting & bowling practice.
    public class GameController : MonoBehaviour
    {
        enum Mode { Menu, Batting, Bowling }
        enum PendingKind { PracticeBat, PracticeBowl, Quick, Full, Custom }
        enum Phase { Idle, Runup, BallLive, BallDead, Between }
        Mode mode = Mode.Menu; Phase phase = Phase.Idle;
        TeamData[] teams; int batTeam = 0;
        // Phase 6: 6 teams, slot 0 = user team, slot 1 = opponent. Slot
        // teams are clones ordered XI-first so engine indices stay 0..10.
        int userTeamIdx = 0, oppTeamIdx = 1;
        readonly TeamData[] slotTeams = new TeamData[2];
        readonly System.Collections.Generic.List<int> xiSel = new System.Collections.Generic.List<int>();
        int[] oppXi = null;
        int activeMode; // 0 none 1 series 2 tournament 3 league 4 career
        ModeSaveData modeSave;
        WeatherState weather;
        GameObject rainGo, coversGo;
        int careerNameIdx, careerRoleIdx, careerStyleIdx, careerTeamIdx;
        bool modeResultRecorded;
        // v0.11.0 DRS / quality / nets
        readonly ReviewBank reviews = new ReviewBank();
        int drsChoice; // 0 waiting, 1 review, 2 accept
        public bool DrsAutoReview; // auto-test: take the review
        QualityManager qualityMgr;
        NetsSession nets; int netDrill = -1;
        TeamData SlotTeam(int slot) => slotTeams[Mathf.Clamp(slot, 0, 1)] ?? teams[Mathf.Clamp(slot, 0, teams.Length - 1)];
        int KeeperPos(int slot)
        {
            var t = SlotTeam(slot);
            for (int i = 0; i < 11 && i < t.players.Length; i++)
                if (t.players[i].role == "Wicketkeeper") return i;
            return 5;
        }
        int[] BowlingPool(int slot)
        {
            var t = SlotTeam(slot);
            var idx = new System.Collections.Generic.List<int>();
            for (int i = 0; i < 11 && i < t.players.Length; i++)
                if (t.players[i].bowling >= 55) idx.Add(i);
            idx.Sort((a, b) => t.players[b].bowling.CompareTo(t.players[a].bowling));
            if (idx.Count > 6) idx.RemoveRange(6, idx.Count - 6);
            if (idx.Count == 0) idx.Add(10);
            return idx.ToArray();
        }
        MatchEngine practiceEngine = new MatchEngine(20);
        // Phase 3: full Test match state; engine points at the live innings.
        TestMatch match; bool inTestMatch;
        PendingKind pendingKind = PendingKind.Quick;
        int customOvers = 20;
        int battingFirst;
        int fieldPreset = 1; bool breakShowing;
        MatchEngine engine => inTestMatch && match != null && match.Engine != null
            ? match.Engine : practiceEngine;
        UIManager ui; SoundSynth sound; Camera cam;
        PlayerRig striker, nonStriker, bowler, keeper, umpire1, umpire2;
        readonly List<PlayerRig> fielders = new List<PlayerRig>();
        readonly List<Vector3> fielderHome = new List<Vector3>();
        Transform playersRoot;
        Transform stadiumRoot; Light sun;
        // v2.0.0 cinematic post: dynamic DoF focus + motion blur refs.
        UnityEngine.Rendering.Universal.DepthOfField dofFx;
        UnityEngine.Rendering.Universal.MotionBlur blurFx;
        float dofFocus = 30f;
        int stadiumIndex; Mode pendingMode = Mode.Batting; int pendingOvers = 20;
        float deliverySeam;
        public StadiumDef CurrentStadium => StadiumDatabase.All[stadiumIndex];
        public string CurrentStadiumName => CurrentStadium.Name;
        GameObject ballGo; BallPhysics ball = new BallPhysics();
        // v1.3.0 equipment: ball mesh/seam under an unscaled root (the old
        // seam children inherited the sphere's 0.097 scale and sat buried
        // inside the ball), age-worn leather, seam-axis spin.
        MeshRenderer ballRenderer; Material ballSeamMat; bool ballWhite;
        Vector3 ballSpinAxis = Vector3.right; float ballSpinRate = 900f;
        DeliverySpec delivery; bool deliveryWide;
        int shotType = 1; float aimAngle = -18f; float swingAtTime = -99f; bool swung;
        int deliveryType = 0; float bowlAimX = 0.15f, bowlAimZ = 4.2f; float meterT;
        // Phase 2 state
        int difficulty = 1; // 0 Beginner 1 Normal 2 Hard
        bool deliveryNoBall;
        float lastShotAngle; int lastShotRuns; bool lastShotBoundary; bool recordShot;
        // manual running
        bool runControlsActive; bool runRequested; bool cancelRequested;
        int completedRuns; bool runInProgress; float runProgress; bool runReturning;
        Vector3 runStrikerFrom, runNonFrom, runStrikerTo, runNonTo;
        float TimingWindow => difficulty == 0 ? 0.30f : difficulty == 2 ? 0.16f : 0.22f;
        string DifficultyName => difficulty == 0 ? "Beginner" : difficulty == 2 ? "Hard" : "Normal";
        GameObject aimMarker;
        float phaseTimer; bool paused;
        readonly System.Random rng = new System.Random();
        float menuOrbit;
        Vector3 camHome = new Vector3(0f, 6.2f, -25f);
        // v0.6.0 broadcast camera director
        int cameraMode; // 0 Broadcast, 1 Behind Bowler, 2 Side On
        // v0.10.0 camera overhaul state
        float camZoom01 = 0.5f;              // settings height/zoom slider
        Vector3 camPosVel, camLookVel;       // critically-damped smoothing
        bool camBoundaryCut;                 // one TV cut per shot
        float camReplayT; int camReplayKind; // wicket replay angles
        public float CameraZoom01 => camZoom01;
        public void SetCameraZoom(float z01)
        {
            camZoom01 = Mathf.Clamp01(z01);
            PlayerPrefs.SetFloat("tc_camzoom", camZoom01); PlayerPrefs.Save();
            if (ui != null) ui.SetCameraZoomLabel(camZoom01);
            Debug.Log("TC_CAMERA zoom=" + camZoom01.ToString("0.00"));
        }
        float camEstablish;   // aerial establishing orbit timer
        float camCelebrate;   // slow orbit on wicket/boundary
        // Phase 5 close-up presentation director
        float camCloseup; Transform camCloseTarget;
        float camPitchReport; float camPitchDuration = 1.2f;
        bool presentationBusy;
        // v0.8.0 Stadium Tour (menu flythrough) + between-overs broadcast cutaways
        bool tourActive; int tourStop; float tourTimer;
        const float TourStopSeconds = 4f; const int TourStopCount = 7;
        Vector3 tourFromPos, tourFromLook, tourToPos, tourToLook;
        float tourFromFov = 44f, tourToFov = 44f;
        public bool TourActive => tourActive;
        public int TourStop => tourStop;
        float cutawayTimer; int cutawayKind; int cutawayCount; // 0 crowd, 1 pavilion, 2 aerial
        const float CutawaySeconds = 3.5f;
        readonly List<Vector3> replayPath = new List<Vector3>();
        int milestoneCelebration;
        Vector3 camLook = new Vector3(0, 1.2f, 5f);
        float camFov = 42f;
        public int CameraMode => cameraMode;
        public void SetCameraMode(int m)
        {
            cameraMode = Mathf.Clamp(m, 0, 2);
            PlayerPrefs.SetInt("tc_camera", cameraMode); PlayerPrefs.Save();
            if (ui != null) ui.SetCameraSelected(cameraMode);
            Debug.Log("TC_CAMERA mode=" + cameraMode);
        }
        string lastCommentary = "";
        // Phase 4 AI & tactics state
        readonly List<string> commentaryFeed = new List<string>();
        BowlingPlan currentPlan = BowlingPlan.None; int planBall; int planForStriker = -1;
        int fieldPresetIdx = 2; // Balanced in Tactics.FieldNames
        readonly int[,] spellBalls = new int[2, 11];
        readonly int[,] matchBallsBowled = new int[2, 11];
        int lastBowlerIdx = -1; int sessionStartScore; int sessionStartBalls;
        int customFielderIdx; bool userFieldCustom;
        int commentaryPick;
        // v2.2.0 batting depth: confidence widens the timing window.
        float batterConfidence = 0.35f; string lastTimingLabel = ""; string lastVariation = "";
        public string VariationSummary => lastVariation;
        public string TimingSummary => lastTimingLabel + " conf=" + batterConfidence.ToString("0.00");
        PlayerData StrikerData => SlotTeam(batTeam).players[engine.Striker];
        PlayerData BowlerData => SlotTeam(1 - batTeam).players[engine.CurrentBowler];
        float BowlerFatigueNow => Tactics.Fatigue(spellBalls[1 - batTeam, engine.CurrentBowler],
            matchBallsBowled[1 - batTeam, engine.CurrentBowler], BowlerData.stamina, BowlerData.IsSpinStyle);

        static readonly Vector3[] FieldPositions = {
            new Vector3(-1.7f,0,12.7f),   // 1st slip
            new Vector3(-8.5f,0,11.0f),   // gully
            new Vector3(-20f,0,6f),       // point
            new Vector3(-21f,0,-3f),      // cover
            new Vector3(-11f,0,-17f),     // mid-off
            new Vector3(11f,0,-17f),      // mid-on
            new Vector3(19f,0,4f),        // square leg
            new Vector3(17f,0,21f),       // fine leg
            new Vector3(-25f,0,25f),      // third man
        };

        void Awake()
        {
            // Bootstrap order matters: camera + UI FIRST so the user always sees
            // the menu (never a blue screen), then world generation. Every stage
            // is guarded; failures surface in an on-screen error overlay.
            Debug.Log("TC_BOOT start v1.3.0");
            // v1.0.0 boot timing: Awake is synchronous before the first
            // presented frame, so a loading panel cannot render during it —
            // measure and log the stages instead (TC_BOOT_TIME below). The
            // loading panel is used for in-game stadium rebuilds, where a
            // coroutine can yield a frame first (PreviewStadiumWithLoading).
            float bootT0 = Time.realtimeSinceStartup;
            float bootEnv = 0f, bootUi = 0f, bootWorld = 0f, bootStadium = 0f, bootQuality = 0f;
            if (AutoTest.Requested) QualitySettings.SetQualityLevel(0, true); // Mobile quality, as on Android
            Screen.orientation = ScreenOrientation.LandscapeLeft;
            Application.targetFrameRate = 60;
            try { SetupEnvironment(); Debug.Log("TC_BOOT camera ready"); }
            catch (System.Exception e) { Debug.LogError("TC_BOOT environment failed: " + e); }
            bootEnv = Time.realtimeSinceStartup - bootT0;
            try
            {
                sound = gameObject.AddComponent<SoundSynth>();
                ui = gameObject.AddComponent<UIManager>();
                WireUi();
                Debug.Log("TC_BOOT ui ready, menu shown");
            }
            catch (System.Exception e) { Debug.LogError("TC_BOOT ui failed: " + e); }
            bootUi = Time.realtimeSinceStartup - bootT0 - bootEnv;
            stadiumIndex = Mathf.Clamp(PlayerPrefs.GetInt("tc_stadium", 0), 0, StadiumDatabase.All.Length - 1);
            difficulty = Mathf.Clamp(PlayerPrefs.GetInt("tc_difficulty", 1), 0, 2);
            customOvers = PlayerPrefs.GetInt("tc_custom_overs", 20);
            cameraMode = Mathf.Clamp(PlayerPrefs.GetInt("tc_camera", 0), 0, 2);
            camZoom01 = Mathf.Clamp01(PlayerPrefs.GetFloat("tc_camzoom", 0.5f));
            if (ui != null) { ui.SetDifficultySelected(difficulty); ui.SetCustomOversLabel(customOvers); ui.SetCameraSelected(cameraMode); ui.SetCameraZoomLabel(camZoom01); RefreshContinue();
                if (sound != null) ui.SetChannelLabels(sound.SfxVolume, sound.CrowdVolume, sound.MusicVolume); }
            if (sound != null) sound.SetMusicOn(true);
            float bootWorldT0 = Time.realtimeSinceStartup;
            try
            {
                teams = TeamDatabase.Load();
                LoadModeSave();
                RefreshSlotTeams();
                stadiumRoot = new GameObject("StadiumRoot").transform; stadiumRoot.SetParent(transform, false);
                ApplyEnvironment(CurrentStadium);
                float bootStadiumT0 = Time.realtimeSinceStartup;
                StadiumBuilder.Build(stadiumRoot, CurrentStadium);
                InstancedEnvironment.Build(stadiumRoot);
                VolumetricLighting.Build(stadiumRoot);
                bootStadium = Time.realtimeSinceStartup - bootStadiumT0;
                ball.ConfigurePitch(CurrentStadium.BounceMul, CurrentStadium.SpinMul,
                    CurrentStadium.SeamMul, CurrentStadium.SwingMul, CurrentStadium.OutfieldMul);
                playersRoot = new GameObject("Players").transform; playersRoot.SetParent(transform, false);
                CreateBall();
                SetupTeams(0);
                ResetPositions();
                Debug.Log("TC_BOOT world ready");
                float bootQualityT0 = Time.realtimeSinceStartup;
                try { qualityMgr = QualityManager.Ensure(gameObject); HookQualityEvents(); qualityMgr.ApplyFromPrefs();
                    if (ui != null) { ui.SetQualitySelected((int)qualityMgr.CurrentTier);
                        ui.SetPerfLabels(qualityMgr.ShowFps, qualityMgr.CurrentFpsCap); }
                    Debug.Log(QualityManager.ProfileCounts().ToString()); }
                catch (System.Exception qe) { Debug.LogWarning("Quality apply skipped: " + qe.Message); }
                bootQuality = Time.realtimeSinceStartup - bootQualityT0;
            }
            catch (System.Exception e)
            {
                Debug.LogError("TC_BOOT world failed: " + e);
                if (ui != null) ui.ShowError("World failed to load:\n" + e.GetType().Name + ": " + e.Message);
            }
            bootWorld = Time.realtimeSinceStartup - bootWorldT0;
            Debug.Log("TC_BOOT_TIME total=" + (Time.realtimeSinceStartup - bootT0).ToString("0.000") +
                      "s env=" + bootEnv.ToString("0.000") + "s ui=" + bootUi.ToString("0.000") +
                      "s world=" + bootWorld.ToString("0.000") + "s stadium=" + bootStadium.ToString("0.000") +
                      "s quality=" + bootQuality.ToString("0.000") + "s");
            Debug.Log("TC_BOOT complete autotest=" + AutoTest.Requested + " args=" + string.Join(",", System.Environment.GetCommandLineArgs()));
            if (AutoTest.Requested) new GameObject("AutoTestHost").AddComponent<AutoTestHost>().Begin(this);
        }
        // Auto-test hooks (headless visual verification only).
        public bool BallIsLive => phase == Phase.BallLive;
        public string ScoreSummary => engine.ScoreText + " (" + engine.OversText + " ov)";
        public void AutoTestSwing() { aimAngle = -24f; shotType = 1; if (ui != null) ui.SetShotSelected(1); TrySwing(); }
        public void AutoTestPressRun() { if (runControlsActive) runRequested = true; }
        public bool RunControlsVisible => runControlsActive;
        public string DecisionSelfCheck()
        {
            var lbwOut = DecisionEngine.Lbw(0.05f, 0.05f, 0.4f, 0.05f, 0.4f, true);
            var lbwLeg = DecisionEngine.Lbw(0.30f, 0.05f, 0.4f, 0.05f, 0.4f, false);
            var lbwOff = DecisionEngine.Lbw(-0.2f, -0.4f, 0.4f, 0.0f, 0.4f, true);
            bool ro = DecisionEngine.RunOut(0.8f, 1.4f, true);
            bool roSafe = DecisionEngine.RunOut(1.6f, 1.2f, false);
            bool st = DecisionEngine.Stumped(0.6f, false);
            bool stNb = DecisionEngine.Stumped(0.6f, true);
            return "lbwOut=" + lbwOut.Out + " lbwLeg=" + lbwLeg.Out + " lbwOffShot=" + lbwOff.Out
                + " runOut=" + ro + " runSafe=" + !roSafe + " stumped=" + st + " stumpedNoBall=" + stNb;
        }
        /// Screenshot helper: show an LBW appeal moment.
        public void DebugShowLbwMoment()
        {
            if (ui != null) { ui.ShowRunControls(false, ""); ui.MessageText.text = "OUT!  LBW"; Commentary("Huge appeal... the finger goes up! LBW."); }
            if (umpire1 != null) umpire1.UmpireOut();
            if (bowler != null) bowler.Appeal(0.3f);
            if (keeper != null) keeper.Appeal(0.3f);
        }
        // v1.0.0 loading panel for the stadium rebuild (the heaviest
        // synchronous build in the game: ~3.6k renderers). Only the UI tap
        // path goes through the coroutine — it yields one frame so the
        // panel actually renders before the build blocks the main thread.
        // PreviewStadium itself stays synchronous: AutoTest screenshots and
        // ContinueSavedMatch rely on the stadium existing immediately.
        bool stadiumPreviewBusy;
        float stadiumPreviewBusyUntil;
        static readonly string[] LoadingTips =
        {
            "You get 2 DRS reviews per innings — save them for the big moments.",
            "The pitch wears as the match goes on: spinners get more turn late.",
            "A new ball is available after 80 overs — check the pause menu.",
            "Running slowly? Settings > Graphics > Low keeps the game smooth.",
        };
        IEnumerator PreviewStadiumWithLoading(int index)
        {
            // Ignore rapid repeat taps while a rebuild is queued; the busy
            // flag self-expires in case StopAllCoroutines kills this wrapper.
            if (stadiumPreviewBusy && Time.realtimeSinceStartup < stadiumPreviewBusyUntil)
                yield break;
            stadiumPreviewBusy = true;
            stadiumPreviewBusyUntil = Time.realtimeSinceStartup + 10f;
            int idx = Mathf.Clamp(index, 0, StadiumDatabase.All.Length - 1);
            if (ui != null)
            {
                ui.ShowLoading("Building " + StadiumDatabase.All[idx].Name + "…\nTip: " +
                               LoadingTips[idx % LoadingTips.Length]);
                ui.SetLoadingProgress(0.15f);
            }
            yield return null; // one rendered frame with the panel up
            PreviewStadium(idx);
            if (ui != null) { ui.SetLoadingProgress(1f); ui.HideLoading(); }
            stadiumPreviewBusy = false;
        }
        /// Select + preview a stadium (menu cards, screenshots, auto-test).
        public void PreviewStadium(int index)
        {
            float loadT0 = Time.realtimeSinceStartup;
            debugEveningOverride = -1f; // staged evening never leaks across stadiums
            stadiumIndex = Mathf.Clamp(index, 0, StadiumDatabase.All.Length - 1);
            PlayerPrefs.SetInt("tc_stadium", stadiumIndex); PlayerPrefs.Save();
            if (stadiumRoot != null)
            {
                for (int i = stadiumRoot.childCount - 1; i >= 0; i--)
                {
                    var ch = stadiumRoot.GetChild(i).gameObject;
                    if (Application.isPlaying) Destroy(ch); else DestroyImmediate(ch);
                }
                StadiumBuilder.Build(stadiumRoot, CurrentStadium);
                InstancedEnvironment.Build(stadiumRoot);
                VolumetricLighting.Build(stadiumRoot);
            }
            ApplyEnvironment(CurrentStadium);
            ball.ConfigurePitch(CurrentStadium.BounceMul, CurrentStadium.SpinMul,
                CurrentStadium.SeamMul, CurrentStadium.SwingMul, CurrentStadium.OutfieldMul);
            if (teams != null && striker != null) RefreshPlayerIdentities();
            if (ui != null) ui.SetStadiumSelected(stadiumIndex);
            Debug.Log("TC_STADIUM selected=" + CurrentStadium.Name
                + " bounce=" + CurrentStadium.BounceMul + " spin=" + CurrentStadium.SpinMul
                + " seam=" + CurrentStadium.SeamMul + " swing=" + CurrentStadium.SwingMul);
            Debug.Log("TC_LOAD stadiumPreview=" + CurrentStadium.Name + " ms=" +
                      ((Time.realtimeSinceStartup - loadT0) * 1000f).ToString("0"));
        }
        void OpenStadiumSelect(PendingKind kind, string label)
        {
            pendingKind = kind;
            pendingMode = kind == PendingKind.PracticeBowl ? Mode.Bowling : Mode.Batting;
            pendingOvers = kind == PendingKind.PracticeBat || kind == PendingKind.PracticeBowl ? 10
                : kind == PendingKind.Custom ? customOvers : 20;
            tourActive = false; cutawayTimer = 0f;
            mode = Mode.Menu; phase = Phase.Idle;
            ui.ShowStadiumSelect(label + "  •  tap a stadium to preview it", stadiumIndex);
        }
        void RefreshContinue()
        {
            if (ui == null) return;
            var data = SaveManager.Load();
            if (data != null && !data.matchOver && data.innings.Length > 0)
            {
                var cur = data.innings[Mathf.Clamp(data.currentIndex, 0, data.innings.Length - 1)];
                string fmt = data.format == 1 ? "Full Test" : data.format == 2 ? "Custom Test" : "Quick Test";
                ui.SetContinueVisible(true, "▶  CONTINUE " + fmt.ToUpperInvariant()
                    + " — Inn " + (data.currentIndex + 1) + ", " + cur.score + "/" + cur.wickets
                    + ", Day " + data.day);
            }
            else ui.SetContinueVisible(false, "");
        }
        void AutoSave()
        {
            if (!inTestMatch || match == null || match.MatchOver) return;
            var d = match.ToSave(stadiumIndex, difficulty);
            d.userTeam = userTeamIdx; d.oppTeam = oppTeamIdx;
            d.xiUser = xiSel.ToArray(); d.xiOpp = oppXi;
            d.weatherKind = weather != null ? (int)weather.Kind : 0;
            d.activeMode = activeMode;
            SaveManager.Save(d);
        }
        void SetupEnvironment()
        {
            var sunGo = new GameObject("Sun");
            sun = sunGo.AddComponent<Light>(); sun.type = LightType.Directional;
            sun.intensity = 2.9f; sun.color = new Color(1f, 0.92f, 0.78f); // warm afternoon
sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.90f;
            sun.shadowBias = 0.06f; sun.shadowNormalBias = 0.55f; sun.shadowNearPlane = 8f;
            sunGo.transform.rotation = Quaternion.Euler(46f, -38f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.68f, 0.85f);
            RenderSettings.ambientEquatorColor = new Color(0.45f, 0.52f, 0.42f);
            RenderSettings.ambientGroundColor = new Color(0.25f, 0.32f, 0.20f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.72f, 0.82f, 0.92f);
            RenderSettings.fogStartDistance = 110f; RenderSettings.fogEndDistance = 320f;
            // v2.0.0 IBL: skybox environment reflections for PBR materials.
            RenderSettings.defaultReflectionMode =
                UnityEngine.Rendering.DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 0.75f;
            RenderSettings.ambientIntensity = 1.0f;
            var camGo = new GameObject("Main Camera"); camGo.tag = "MainCamera";
            cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 42f; QualitySettings.shadowDistance = 170f; QualitySettings.shadowCascades = 4; cam.nearClipPlane = 0.3f; cam.farClipPlane = 900f;
            cam.backgroundColor = new Color(0.42f, 0.66f, 0.92f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.transform.position = camHome;
            var urp = camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            urp.renderShadows = true;
            urp.renderPostProcessing = true;
            urp.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            // Broadcast grade: ACES tonemapping, gentle bloom/vignette, natural colour.
            try
            {
                var volGo = new GameObject("PostVolume");
                var vol = volGo.AddComponent<UnityEngine.Rendering.Volume>();
                vol.isGlobal = true; vol.priority = 1f;
                var profile = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
                var tone = profile.Add<UnityEngine.Rendering.Universal.Tonemapping>();
                tone.mode.overrideState = true;
                tone.mode.value = UnityEngine.Rendering.Universal.TonemappingMode.ACES;
                var bloom = profile.Add<UnityEngine.Rendering.Universal.Bloom>();
                bloom.threshold.overrideState = true; bloom.threshold.value = 1.05f;
                bloom.intensity.overrideState = true; bloom.intensity.value = 0.32f;
                bloom.scatter.overrideState = true; bloom.scatter.value = 0.55f;
                var vig = profile.Add<UnityEngine.Rendering.Universal.Vignette>();
                vig.intensity.overrideState = true; vig.intensity.value = 0.20f;
                vig.smoothness.overrideState = true; vig.smoothness.value = 0.55f;
                var col = profile.Add<UnityEngine.Rendering.Universal.ColorAdjustments>();
                col.saturation.overrideState = true; col.saturation.value = 2f;
                col.contrast.overrideState = true; col.contrast.value = 8f;
                col.postExposure.overrideState = true; col.postExposure.value = 0.08f;
                // v2.0.0: cinematic DoF (bokeh, focus tracked per-frame in
                // Update) + light motion blur. HUD canvas is an overlay,
                // so UI is never blurred.
                dofFx = profile.Add<UnityEngine.Rendering.Universal.DepthOfField>();
                dofFx.mode.overrideState = true;
                dofFx.mode.value = UnityEngine.Rendering.Universal.DepthOfFieldMode.Bokeh;
                dofFx.focusDistance.overrideState = true; dofFx.focusDistance.value = 30f;
                dofFx.aperture.overrideState = true; dofFx.aperture.value = 11f;
                dofFx.focalLength.overrideState = true; dofFx.focalLength.value = 32f;
                blurFx = profile.Add<UnityEngine.Rendering.Universal.MotionBlur>();
                blurFx.intensity.overrideState = true; blurFx.intensity.value = 0.35f;
                blurFx.clamp.overrideState = true; blurFx.clamp.value = 0.05f;
                vol.profile = profile;
            }
            catch (System.Exception e) { Debug.LogWarning("Post volume skipped: " + e.Message); }
        }
        static readonly float[] SessionPitchMul = { 0.72f, 1.0f, 0.42f };
        static readonly float[] SessionIntMul = { 0.92f, 1.0f, 0.72f };
        // v1.2.0 evening palette (static: ApplyEnvironment runs from
        // UpdateHud every ball, so no per-call allocations).
        static readonly Color MorningSun = new Color(1f, 0.94f, 0.84f);
        static readonly Color EveningSun = new Color(1f, 0.60f, 0.32f);
        static readonly Color EveningFog = new Color(0.94f, 0.60f, 0.42f);
        static readonly Color EveningHorizon = new Color(0.98f, 0.58f, 0.36f);
        static readonly Color EveningAmbientSky = new Color(0.34f, 0.40f, 0.62f);
        static readonly Color EveningAmbientEq = new Color(0.36f, 0.34f, 0.42f);
        // Aurora (index 6) dusks blue-violet, not orange; Monsoon
        // (index 5) fog goes humid green-grey.
        static readonly Color AuroraSun = new Color(0.72f, 0.82f, 1f);
        static readonly Color AuroraFog = new Color(0.16f, 0.22f, 0.40f);
        static readonly Color AuroraHorizon = new Color(0.10f, 0.16f, 0.34f);
        static readonly Color MonsoonFog = new Color(0.55f, 0.68f, 0.62f);
        // Screenshot staging only: >=0 forces the evening factor in
        // ApplyEnvironment; -1 = follow the match session. Cleared by
        // PreviewStadium so a staged evening never leaks into play.
        float debugEveningOverride = -1f;
        bool eveningHookWarned;
        void ApplyEnvironment(StadiumDef d)
        {
            // Session-aware light (v1.2.0 Stadium Update 5): a strong
            // morning -> afternoon -> evening transformation. `eve` is
            // the 0..1 evening factor handed to StadiumUpgrade5 (sky,
            // aurora, floodlight dressing); `s` is its eased form for
            // sun/fog/ambient so afternoon only warms slightly while
            // evening is a full sunset. Menu/practice count as
            // afternoon. Aurora is always floodlit dusk (eve >= 0.65,
            // glow >= 0.85) even in the menu; Monsoon stays humid.
            // d is always CurrentStadium at every call site, so the
            // stadiumIndex identity checks below match d.
            int session = inTestMatch && match != null ? Mathf.Clamp(match.Session, 0, 2) : 1;
            bool aurora = stadiumIndex == 6;
            bool monsoon = stadiumIndex == 5;
            float eve = debugEveningOverride >= 0f ? debugEveningOverride
                : session == 2 ? 1f : session == 0 ? 0.15f : 0.45f;
            if (aurora) eve = Mathf.Max(eve, 0.65f);
            float s = Mathf.Pow(eve, 1.6f); // 0.15->0.05, 0.45->0.28, 0.65->0.50, 1->1
            if (sun != null)
            {
                float intMul = Mathf.Min(SessionIntMul[session], 1f - 0.28f * s);
                sun.intensity = d.SunIntensity * intMul;
                Color baseSun = session == 0 ? Color.Lerp(d.SunCol, MorningSun, 0.4f) : d.SunCol;
                sun.color = Color.Lerp(baseSun, aurora ? AuroraSun : EveningSun, 0.55f * s);
                float pitchMul = Mathf.Lerp(SessionPitchMul[session], 0.42f, s);
                sun.transform.rotation = Quaternion.Euler(d.SunPitch * pitchMul,
                    d.SunYaw + (session - 1) * 30f, 0f);
            }
            RenderSettings.ambientSkyColor =
                Color.Lerp(d.AmbientSky, EveningAmbientSky, 0.75f * s) * (1f - 0.35f * s);
            RenderSettings.ambientEquatorColor =
                Color.Lerp(d.AmbientEq, EveningAmbientEq, 0.6f * s) * (1f - 0.3f * s);
            RenderSettings.ambientGroundColor = d.AmbientGround * (1f - 0.35f * s);
            Color fog = Color.Lerp(d.Fog, aurora ? AuroraFog : EveningFog, 0.5f * s);
            if (monsoon) fog = Color.Lerp(fog, MonsoonFog, 0.45f);
            RenderSettings.fogColor = fog;
            // Monsoon humidity pulls the fog in close all day; evening
            // haze shortens sight lines a little everywhere.
            RenderSettings.fogStartDistance = d.FogStart * (monsoon ? 0.85f : 1f) * (1f - 0.15f * s);
            RenderSettings.fogEndDistance = d.FogEnd * (monsoon ? 0.85f : 1f) * (1f - 0.1f * s);
            if (cam != null)
                cam.backgroundColor = Color.Lerp(d.SkyHorizon,
                    aurora ? AuroraHorizon : EveningHorizon, 0.85f * s);
            float glow = d.Backdrop == BackdropKind.Desert ? 0.55f
                : d.Backdrop == BackdropKind.HeritageTown ? 0.35f : 0.08f;
            glow = Mathf.Max(glow, s); // evening session s=1 -> full floodlights
            if (aurora) glow = Mathf.Max(glow, 0.85f);
            if (monsoon) glow = Mathf.Max(glow, 0.45f);
            StadiumBuilder.SetFloodlightGlow(glow);
            // v0.10.0 pitch wear + morning moisture sheen (Monsoon: the
            // surface never really dries).
            float wearNow = inTestMatch && match != null ? match.PitchWear : 0.08f;
            float moisture = session == 0 ? 0.75f : session == 1 ? 0.25f : 0.05f;
            if (d.Backdrop == BackdropKind.Desert) moisture *= 0.25f;
            if (monsoon) moisture = Mathf.Max(moisture, 0.85f);
            StadiumBuilder.SetPitchWear(wearNow, moisture);
            StadiumUpgrade3.SetFloodlightPools(glow);
            // v1.2.0 evening dressing (sunset sky/aurora/floodlights).
            // Guarded: ApplyEnvironment runs before the stadium is built
            // at boot and every ball after, so a dressing failure must
            // never break lighting or the match loop.
            try { StadiumUpgrade5.SetEvening(eve); }
            catch (System.Exception ex)
            {
                if (!eveningHookWarned)
                { eveningHookWarned = true; Debug.LogWarning("StadiumUpgrade5.SetEvening skipped: " + ex.Message); }
            }
        }
        /// Screenshot staging (BuildScript.ScreenshotsStadiumsV120):
        /// force the evening factor (1 = full sunset/floodlights) on the
        /// current stadium, or pass a negative value to clear the
        /// override and return to session-driven light.
        public void DebugSetEveningForScreenshot(float v01)
        {
            debugEveningOverride = v01 < 0f ? -1f : Mathf.Clamp01(v01);
            ApplyEnvironment(CurrentStadium);
            if (debugEveningOverride >= 0f)
            {
                try { StadiumUpgrade5.SetEvening(debugEveningOverride); } catch { }
                if (debugEveningOverride >= 0.99f)
                {
                    StadiumBuilder.SetFloodlightGlow(1f);
                    StadiumUpgrade3.SetFloodlightPools(1f);
                }
            }
            Debug.Log("TC_DEBUG eveningOverride=" + debugEveningOverride.ToString("0.00")
                + " stadium=" + CurrentStadiumName);
        }
        void CreateBall()
        {
            ballGo = new GameObject("Ball");
            ballGo.transform.SetParent(transform, false);
            ballGo.transform.position = new Vector3(0, -5, 0);
            float visualR = BallPhysics.Radius * 1.35f;
            var mesh = MatLib.Sph("BallMesh", Vector3.zero, visualR,
                EquipmentAssets.BallMaterial(false, 0), ballGo.transform);
            ballRenderer = mesh.GetComponent<MeshRenderer>();
            // Raised seam: two stitched rings either side of the equator
            // groove in the leather texture (equator plane = local XZ,
            // seam normal = local +Y, which SetupBallSpin aligns to the
            // spin axis at release).
            ballSeamMat = new Material(MatLib.Get("BallSeamBase",
                EquipmentAssets.SeamColour(false, 0), 0.45f)) { name = "BallSeam" };
            foreach (float dy in new[] { -0.012f, 0.012f })
            {
                float ringR = Mathf.Sqrt(visualR * visualR - dy * dy);
                var ring = MatLib.Torus("BallSeam", new Vector3(0f, dy, 0f),
                    ringR, 0.0035f, ballSeamMat, ballGo.transform);
                ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                MatLib.NoShadow(ring);
            }
            for (int i = 0; i < 24; i++)
            {
                float a = i / 24f * Mathf.PI * 2f;
                var stitch = MatLib.Box("SeamStitch",
                    new Vector3(Mathf.Cos(a) * visualR, 0f, Mathf.Sin(a) * visualR),
                    new Vector3(0.016f, 0.005f, 0.005f), ballSeamMat, ballGo.transform);
                stitch.transform.localRotation =
                    Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 35f);
                MatLib.NoShadow(stitch);
            }
            var trail = ballGo.AddComponent<TrailRenderer>();
            trail.time = 0.35f; trail.startWidth = 0.05f; trail.endWidth = 0.0f;
            trail.material = MatLib.Get("Trail", new Color(1f, 1f, 1f, 0.6f));
            trail.emitting = false;
            aimMarker = MatLib.Cyl("AimMarker", new Vector3(0, -5, 0), 0.28f, 0.02f,
                MatLib.Get("Aim", new Color(0.95f, 0.75f, 0.25f), 0.8f), transform);
            aimMarker.SetActive(false);
        }
        int CurrentBallAgeBalls => inTestMatch && match != null ? match.BallAgeBalls : 0;
        /// White ball for practice/nets (StartMatch), red for Tests
        /// (SetupInningsPresentation); age wear from BallAgeBalls.
        void SetBallColour(bool white)
        {
            ballWhite = white;
            if (ballRenderer == null) return;
            int age = CurrentBallAgeBalls;
            ballRenderer.sharedMaterial = EquipmentAssets.BallMaterial(white, age);
            if (ballSeamMat != null) ballSeamMat.color = EquipmentAssets.SeamColour(white, age);
        }
        void RefreshBallAge() { SetBallColour(ballWhite); }
        /// Orient the seam for this delivery and pick the spin axis/rate:
        /// pace/swing spins about the seam normal (seam stays upright,
        /// stitches rotate visibly); spin bowling tilts the axis toward
        /// vertical by the signed spin so the seam precesses like a
        /// turning ball. Called at release.
        void SetupBallSpin()
        {
            float spin = delivery != null ? delivery.Spin : 0f;
            float tilt = Mathf.Clamp(spin / 2.8f, -1f, 1f) * 0.85f;
            ballSpinAxis = new Vector3(Mathf.Cos(tilt) + deliverySeam * 0.35f,
                Mathf.Sin(tilt), deliverySeam * 0.5f).normalized;
            ballSpinRate = delivery != null && delivery.IsSpin ? 1650f : 950f;
            if (ballGo != null)
                ballGo.transform.rotation =
                    Quaternion.FromToRotation(Vector3.up, ballSpinAxis);
        }
        void SpinBall(float dt)
        {
            if (ballGo != null && dt > 0f)
                ballGo.transform.Rotate(ballSpinAxis, ballSpinRate * dt, Space.World);
        }
        void WireUi()
        {
            ui.OnPlay = () => { sound.Click(); OpenStadiumSelect(PendingKind.Quick, "QUICK TEST — 20 ov/innings, 4 innings"); };
            ui.OnFullTest = () => { sound.Click(); OpenStadiumSelect(PendingKind.Full, "FULL TEST — 5 days, 90 ov/day"); };
            ui.OnCustomTest = () => { sound.Click(); OpenStadiumSelect(PendingKind.Custom, "CUSTOM TEST — " + customOvers + " ov/innings"); };
            ui.OnContinueMatch = () => { sound.Click(); ContinueSavedMatch(); };
            ui.OnPracticeBat = () => { sound.Click(); OpenStadiumSelect(PendingKind.PracticeBat, "BATTING PRACTICE — 10 overs"); };
            ui.OnPracticeBowl = () => { sound.Click(); OpenStadiumSelect(PendingKind.PracticeBowl, "BOWLING PRACTICE — 10 overs"); };
            ui.OnStadiumsBrowse = () => { sound.Click(); OpenStadiumSelect(PendingKind.Quick, "QUICK TEST — 20 ov/innings, 4 innings"); };
            ui.OnStadiumPreview = i => { sound.Click(); StartCoroutine(PreviewStadiumWithLoading(i)); };
            ui.OnStadiumConfirm = () => { sound.Click(); ConfirmStadium(); };
            ui.OnStadiumTour = () => { sound.Click(); StartStadiumTour(); };
            ui.OnTourNext = () => { sound.Click(); TourNext(); };
            ui.OnTourExit = () => { sound.Click(); ExitStadiumTour(); };
            ui.OnTossCall = heads => { sound.Click(); TossCall(heads); };
            ui.OnTossChoice = bat => { sound.Click(); TossChoice(bat); };
            ui.OnTossContinue = () => { sound.Click(); ui.ShowXi(BuildXiText()); };
            ui.OnStartMatchFromXi = () => { sound.Click(); BeginTestMatch(); };
            ui.OnDeclare = () => { sound.Click(); DeclareInnings(userDeclared: true); };
            ui.OnTakeNewBall = () => { sound.Click(); TakeNewBall(user: true); };
            ui.OnShowScorecard = () => { sound.Click(); ui.ShowScorecard(BuildScorecardText(match != null ? match.CurrentIndex : 0)); };
            ui.OnScorecardInnings = i => { sound.Click(); ui.ShowScorecard(BuildScorecardText(i)); };
            ui.OnFieldPreset = i => { sound.Click(); ApplyFieldPreset(i); };
            ui.OnCustomOversCycle = () => { sound.Click();
                customOvers = customOvers >= 40 ? 10 : customOvers + 10;
                PlayerPrefs.SetInt("tc_custom_overs", customOvers); PlayerPrefs.Save();
                ui.SetCustomOversLabel(customOvers); };
            ui.OnPause = () => { paused = true; Time.timeScale = 0f;
                ui.SetPauseOptions(inTestMatch && mode == Mode.Batting && !engine.InningsOver,
                    inTestMatch && mode == Mode.Bowling && match != null && match.NewBallAvailable);
                ui.PausePanel.SetActive(true); };
            ui.OnResume = () => { paused = false; Time.timeScale = 1f; ui.PausePanel.SetActive(false); };
            ui.OnRestart = () => { paused = false; Time.timeScale = 1f;
                if (inTestMatch) { SaveManager.Delete(); StartToss(); }
                else StartMatch(mode == Mode.Menu ? Mode.Batting : mode, practiceEngine.MaxOvers); };
            ui.OnMenu = () => { if (sound != null) sound.SetMusicOn(true); paused = false; Time.timeScale = 1f; AutoSave();
                tourActive = false; cutawayTimer = 0f;
                mode = Mode.Menu; phase = Phase.Idle; StopAllCoroutines();
                ui.ShowMenu(); RefreshContinue(); ResetPositions(); };
            ui.OnShotSelect = i => { shotType = i; ui.SetShotSelected(i); sound.Click(); };
            ui.OnHit = TrySwing;
            ui.OnDeliverySelect = i => { deliveryType = i; ui.SetDeliverySelected(i); sound.Click(); };
            ui.OnBowl = () => { if (mode == Mode.Bowling && phase == Phase.Idle && !presentationBusy) StartCoroutine(BowlDelivery(userBowling: true)); };
            ui.OnQuality = q => { sound.Click(); ApplyQualityTier(q); };
            ui.OnFpsToggle = () => { sound.Click(); if (qualityMgr != null) {
                qualityMgr.Apply(qualityMgr.CurrentTier, qualityMgr.CurrentFpsCap, !qualityMgr.ShowFps);
                qualityMgr.SavePrefs(); ui.SetPerfLabels(qualityMgr.ShowFps, qualityMgr.CurrentFpsCap); } };
            ui.OnFpsCap = () => { sound.Click(); if (qualityMgr != null) {
                qualityMgr.Apply(qualityMgr.CurrentTier, qualityMgr.CurrentFpsCap == 30 ? 60 : 30, qualityMgr.ShowFps);
                qualityMgr.SavePrefs(); ui.SetPerfLabels(qualityMgr.ShowFps, qualityMgr.CurrentFpsCap); } };
            ui.OnDrsReview = () => { drsChoice = 1; sound.Click(); };
            ui.OnDrsAccept = () => { drsChoice = 2; sound.Click(); };
            ui.OnOpenNets = () => { sound.Click(); OpenNets(); };
            ui.OnNetDrill = i => { sound.Click(); StartNetDrill(i); };
            ui.OnVolume = v => sound.SetVolume(v);
            ui.OnRun = () => { if (runControlsActive) { runRequested = true; sound.Click(); } };
            ui.OnCancelRun = () => { if (runControlsActive) { cancelRequested = true; sound.Click(); } };
            ui.OnCameraMode = m => { SetCameraMode(m); sound.Click(); };
            ui.OnCameraZoom = z => { SetCameraZoom(z); };
            ui.OnDifficulty = d => { difficulty = Mathf.Clamp(d, 0, 2);
                PlayerPrefs.SetInt("tc_difficulty", difficulty); PlayerPrefs.Save(); sound.Click(); };
            ui.OnShowStats = () => { sound.Click(); ui.ShowStats(engine.WagonWheel, engine.PitchMap, engine.OverRunsHistory); };
            ui.OnShowFieldEditor = () => { sound.Click(); OpenFieldEditor(); };
            ui.OnFieldEditorPreset = i => { sound.Click(); ApplyNamedField(i, userSet: true); OpenFieldEditor(); };
            ui.OnMoveFielder = () => { sound.Click(); MoveFielderTap(); };
            ui.OnChangeBowler = () => { sound.Click(); ChangeBowlerUser(); };
            ui.OnOpenModes = () => { sound.Click(); OpenModes(); };
            ui.OnOpenTeamSelect = () => { sound.Click(); OpenTeamSelect(); };
            ui.OnOpenXiEditor = () => { sound.Click(); OpenXiEditor(); };
            ui.OnPickUserTeam = i => { sound.Click(); userTeamIdx = i; if (oppTeamIdx == i) oppTeamIdx = (i + 1) % teams.Length; xiSel.Clear(); RefreshSlotTeams(); OpenTeamSelect(); };
            ui.OnPickOppTeam = i => { sound.Click(); if (i != userTeamIdx) oppTeamIdx = i; RefreshSlotTeams(); OpenTeamSelect(); };
            ui.OnConfirmTeams = () => { sound.Click(); RefreshSlotTeams(); SetupTeams(batTeam); ResetPositions(); SaveModeSave(); OpenModes(); };
            ui.OnToggleXiPlayer = i => { sound.Click(); ToggleXiPlayer(i); };
            ui.OnAutoXi = () => { sound.Click(); AutoXi(); OpenXiEditor(); };
            ui.OnClearXi = () => { sound.Click(); xiSel.Clear(); OpenXiEditor(); };
            ui.OnConfirmXi = () => { sound.Click(); ConfirmXi(); };
            ui.OnStartSeries = () => { sound.Click(); StartSeriesMode(); };
            ui.OnStartTournament = () => { sound.Click(); StartTournamentMode(); };
            ui.OnStartLeague = () => { sound.Click(); StartLeagueMode(); };
            ui.OnOpenCareer = () => { sound.Click(); OpenCareer(); };
            ui.OnContinueMode = () => { sound.Click(); ContinueMode(); };
            ui.OnCareerName = () => { sound.Click(); careerNameIdx++; OpenCareer(); };
            ui.OnCareerRole = () => { sound.Click(); careerRoleIdx++; OpenCareer(); };
            ui.OnCareerStyle = () => { sound.Click(); careerStyleIdx++; OpenCareer(); };
            ui.OnCareerTeam = () => { sound.Click(); careerTeamIdx = (careerTeamIdx + 1) % teams.Length; OpenCareer(); };
            ui.OnCareerStart = () => { sound.Click(); StartCareerMatch(); };
            ui.OnIntroContinue = () => { sound.Click(); StartToss(); };
            ui.OnChannelVolume = ch => { CycleChannelVolume(ch); };
            ui.OnShowCommentary = () => { sound.Click();
                ui.ShowCommentaryFeed(commentaryFeed.Count == 0
                    ? "No balls bowled yet. Commentary will appear here ball by ball."
                    : string.Join("\n", commentaryFeed.GetRange(
                        Mathf.Max(0, commentaryFeed.Count - 26),
                        Mathf.Min(26, commentaryFeed.Count)).ToArray())); };
        }
        void ApplyQualityTier(int q)
        {
            if (qualityMgr == null) qualityMgr = QualityManager.Ensure(gameObject);
            HookQualityEvents();
            qualityMgr.Apply((QualityManager.QualityTier)Mathf.Clamp(q, 0, 3), qualityMgr.CurrentFpsCap, qualityMgr.ShowFps);
            qualityMgr.SavePrefs();
            ui.SetQualitySelected(q);
            Debug.Log(QualityManager.ProfileCounts().ToString());
        }
        // v1.0.0 auto-quality suggestion: QualityManager monitors gameplay
        // FPS and fires once per session if it stays under 24; we only show
        // a tip card — the tier never changes without the user choosing it.
        bool qualityHooked;
        void HookQualityEvents()
        {
            if (qualityMgr == null || qualityHooked) return;
            qualityMgr.OnAutoQualitySuggested += OnAutoQualitySuggested;
            qualityHooked = true;
        }
        void OnAutoQualitySuggested(QualityManager.QualityTier suggested, float fpsAvg)
        {
            Debug.Log("TC_PERF suggestion shown suggested=" + suggested +
                      " fpsAvg=" + fpsAvg.ToString("0.0"));
            if (ui == null || AutoTest.Requested) return; // keep screenshots clean
            ui.ShowPlayerCard("PERFORMANCE TIP",
                "Running at about " + Mathf.RoundToInt(fpsAvg) + " FPS. For smoother play, " +
                "try Settings > Graphics > " + suggested + ".",
                new Color(1f, 0.72f, 0.25f), 6f);
        }
        public string QualitySummary => qualityMgr == null ? "quality=none"
            : "quality=" + qualityMgr.CurrentTier + " cap=" + qualityMgr.CurrentFpsCap
              + " fpsShow=" + qualityMgr.ShowFps
              + " fpsAvg=" + qualityMgr.FpsAverage.ToString("0.0")
              + " autoSuggest=" + qualityMgr.AutoQualitySuggested
              + " " + QualityManager.ProfileCounts();
        // ---- v0.11.0 Practice Nets ----
        void OpenNets()
        {
            mode = Mode.Menu; phase = Phase.Idle; tourActive = false;
            string body = nets == null
                ? "Pick a drill. You bat against drill deliveries — score for middling it and hitting the target zones.\n\nTARGET ZONES: hit the gaps.  BOWLING MACHINE: grooved pace, speed rises.\nYORKER CHALLENGE: dig out the full ball.  SPIN TRAP: survive the turning ball."
                : nets.SummaryText() + "\n" + nets.InstructionText();
            ui.ShowNets(body, netDrill);
            Debug.Log("TC_NETS open drill=" + netDrill);
        }
        void StartNetDrill(int i)
        {
            netDrill = Mathf.Clamp(i, 0, 4);
            nets = NetsSession.Create((NetDrill)netDrill);
            StartMatch(Mode.Batting, 10);
            Commentary("Practice nets: " + nets.InstructionText());
            Debug.Log("TC_NETS start drill=" + nets.Drill + " speed=" + nets.MachineSpeedKph);
        }
        public string NetsSummary => nets == null ? "nets=none" : nets.SummaryText();
        bool SweaterGround => stadiumIndex == 2 || stadiumIndex == 4; // Highland / Heritage
        readonly List<int> fielderPlayerIndices = new List<int>();
        void SetupTeams(int battingTeam)
        {
            batTeam = battingTeam;
            for (int ci = playersRoot.childCount - 1; ci >= 0; ci--)
            {
                var ch = playersRoot.GetChild(ci).gameObject;
                if (Application.isPlaying) Destroy(ch); else DestroyImmediate(ch);
            }
            fielders.Clear(); fielderHome.Clear();
            var bat = SlotTeam(batTeam); var fld = SlotTeam(1 - batTeam);
            bool sweater = SweaterGround;
            striker = PlayerRig.Create("Striker", bat.players[engine.Striker], bat.AccentColor,
                PlayerKitRole.Batter, sweater, bat.shortName);
            striker.transform.SetParent(playersRoot, false);
            nonStriker = PlayerRig.Create("NonStriker", bat.players[engine.NonStriker], bat.AccentColor,
                PlayerKitRole.Batter, sweater, bat.shortName);
            nonStriker.transform.SetParent(playersRoot, false);
            bowler = PlayerRig.Create("Bowler", fld.players[engine.CurrentBowler], fld.AccentColor,
                PlayerKitRole.Fielder, sweater, fld.shortName);
            bowler.transform.SetParent(playersRoot, false);
            keeper = PlayerRig.Create("Keeper", fld.players[KeeperPos(1 - batTeam)], fld.AccentColor,
                PlayerKitRole.Keeper, sweater, fld.shortName);
            keeper.transform.SetParent(playersRoot, false);
            RefreshFielderIndices();
            for (int i = 0; i < FieldPositions.Length; i++)
            {
                int pi = i < fielderPlayerIndices.Count ? fielderPlayerIndices[i] : i;
                var f = PlayerRig.Create("Fielder" + i, fld.players[pi], fld.AccentColor,
                    PlayerKitRole.Fielder, sweater, fld.shortName);
                f.transform.SetParent(playersRoot, false);
                fielders.Add(f); fielderHome.Add(FieldPositions[i]);
            }
            var umpData1 = new PlayerData { name = "Umpire One", role = "Umpire", style = "Official",
                heightCm = 181, build = 1, skin = 2, hairStyle = 3, hairColour = 4, beard = true, shirtNumber = 1 };
            var umpData2 = new PlayerData { name = "Umpire Two", role = "Umpire", style = "Official",
                heightCm = 176, build = 0, skin = 4, hairStyle = 0, hairColour = 0, beard = false, shirtNumber = 2 };
            umpire1 = PlayerRig.Create("Umpire", umpData1, new Color(0.15f, 0.15f, 0.20f),
                PlayerKitRole.Umpire, false, "UMP");
            umpire1.transform.SetParent(playersRoot, false);
            umpire2 = PlayerRig.Create("SquareLegUmpire", umpData2, new Color(0.15f, 0.15f, 0.20f),
                PlayerKitRole.Umpire, false, "UMP");
            umpire2.transform.SetParent(playersRoot, false);
        }
        void RefreshFielderIndices()
        {
            fielderPlayerIndices.Clear();
            for (int i = 0; i < 11; i++)
                if (i != KeeperPos(1 - batTeam) && i != engine.CurrentBowler) fielderPlayerIndices.Add(i);
        }
        /// Identity follows the actual players: new batter, bowling change,
        /// innings change and cold-ground sweaters rebuild only changed rigs.
        void RefreshPlayerIdentities()
        {
            if (teams == null || striker == null) return;
            var bat = SlotTeam(batTeam); var fld = SlotTeam(1 - batTeam);
            bool sweater = SweaterGround;
            striker.ConfigureIdentity(bat.players[engine.Striker], bat.AccentColor,
                PlayerKitRole.Batter, sweater, bat.shortName);
            nonStriker.ConfigureIdentity(bat.players[engine.NonStriker], bat.AccentColor,
                PlayerKitRole.Batter, sweater, bat.shortName);
            bowler.ConfigureIdentity(fld.players[engine.CurrentBowler], fld.AccentColor,
                PlayerKitRole.Fielder, sweater, fld.shortName);
            keeper.ConfigureIdentity(fld.players[KeeperPos(1 - batTeam)], fld.AccentColor,
                PlayerKitRole.Keeper, sweater, fld.shortName);
            RefreshFielderIndices();
            for (int i = 0; i < fielders.Count && i < fielderPlayerIndices.Count; i++)
                fielders[i].ConfigureIdentity(fld.players[fielderPlayerIndices[i]], fld.AccentColor,
                    PlayerKitRole.Fielder, sweater, fld.shortName);
        }
        public string PresentationSummary => striker == null ? "no-players"
            : "striker=" + striker.IdentityName + " bowler=" + bowler.IdentityName
              + " keeper=" + keeper.IdentityName + " renderers=" + striker.RendererCount
              + " sweater=" + SweaterGround + " busy=" + presentationBusy;
        void ResetPositions()
        {
            RefreshPlayerIdentities();
            striker.transform.position = new Vector3(0.55f, 0, 8.85f); striker.transform.rotation = Quaternion.Euler(0, 180f + 18f, 0);
            nonStriker.transform.position = new Vector3(1.7f, 0, -8.4f); nonStriker.transform.rotation = Quaternion.Euler(0, 12f, 0);
            bowler.transform.position = new Vector3(0.6f, 0, -24f); bowler.transform.rotation = Quaternion.identity;
            keeper.transform.position = new Vector3(0f, 0, 12.4f); keeper.transform.rotation = Quaternion.Euler(0, 180f, 0);
            for (int i = 0; i < fielders.Count; i++)
            {
                fielders[i].transform.position = fielderHome[i];
                fielders[i].Face(new Vector3(0, 0, 8.85f));
            }
            umpire1.transform.position = new Vector3(0f, 0, -13.2f); umpire1.transform.rotation = Quaternion.identity;
            umpire2.transform.position = new Vector3(15f, 0, 10.06f); umpire2.Face(Vector3.zero);
            ball.Active = false; ballGo.transform.position = new Vector3(0, -5, 0);
            ballGo.GetComponent<TrailRenderer>().emitting = false;
            EquipmentAssets.ResetWickets(); // bails back on for next ball
        }
        void StartMatch(Mode m, int overs)
        {
            // Match start stays synchronous (many callers, incl. auto-test
            // flows, expect state ready immediately; SetupTeams' 13 rigs
            // are far lighter than a stadium rebuild). Time it instead of
            // showing a loading panel that could never render mid-call.
            // HideLoading is defensive: never enter a match under a panel
            // left up by an interrupted stadium preview.
            float loadT0 = Time.realtimeSinceStartup;
            if (ui != null) ui.HideLoading();
            stadiumPreviewBusy = false;
            if (sound != null) sound.SetMusicOn(false);
            tourActive = false; cutawayTimer = 0f;
            StopAllCoroutines();
            inTestMatch = false;
            mode = m; phase = Phase.Idle;
            SetupTeams(m == Mode.Batting ? 0 : 1);
            Debug.Log("TC_LOAD matchStart mode=" + m + " setupTeamsMs=" +
                      ((Time.realtimeSinceStartup - loadT0) * 1000f).ToString("0"));
            practiceEngine.Reset(overs);
            RefreshPlayerIdentities();
            SetBallColour(true); // white practice ball
            SetEngineNames();
            ResetPositions();
            ui.ShowHud(m == Mode.Batting);
            ui.SetShotSelected(shotType); ui.SetDeliverySelected(deliveryType);
            aimMarker.SetActive(m == Mode.Bowling);
            ui.ShowRunControls(false, "");
            currentPlan = BowlingPlan.None; planForStriker = -1;
            sessionStartScore = 0; sessionStartBalls = 0;
            if (m == Mode.Batting) AiChooseField();
            Commentary(CurrentStadium.Name + " (" + DifficultyName + "). " + CurrentStadium.PitchTrait + ". " +
                (m == Mode.Batting ? SlotTeam(0).name + " to bat." : "You have the ball for " + SlotTeam(0).name + "."));
            FeedOnly(Tactics.PitchRemark(0f, CurrentStadium.Name));
            UpdateHud();
            StartCoroutine(PresentationSequence(pitchReport: true));
            if (m == Mode.Batting) StartCoroutine(AutoBowlLoop());
        }

        // ================= Phase 3: full Test match flow =================
        void ConfirmStadium()
        {
            if (pendingKind == PendingKind.PracticeBat) StartMatch(Mode.Batting, 10);
            else if (pendingKind == PendingKind.PracticeBowl) StartMatch(Mode.Bowling, 10);
            else ShowBroadcastIntro();
        }
        MatchFormat PendingFormat => pendingKind == PendingKind.Full ? MatchFormat.Full
            : pendingKind == PendingKind.Custom ? MatchFormat.Custom : MatchFormat.Quick;
        int PendingOversPerInnings => pendingKind == PendingKind.Full ? 0
            : pendingKind == PendingKind.Custom ? customOvers : 20;
        void StartToss()
        {
            StopAllCoroutines();
            mode = Mode.Menu; phase = Phase.Idle;
            string fmt = pendingKind == PendingKind.Full ? "FULL TEST — 5 days, 90 overs/day, sessions, follow-on at 200"
                : pendingKind == PendingKind.Custom ? "CUSTOM TEST — " + customOvers + " overs per innings, 4 innings"
                : "QUICK TEST — 20 overs per innings, 4 innings, follow-on at 80";
            if (weather == null) weather = WeatherState.ForMatch(stadiumIndex, rng.Next(1, 100000));
            ui.ShowTossCall(SlotTeam(0).name + " v " + SlotTeam(1).name + " at " + CurrentStadium.Name
                + "\n" + fmt + "\n" + CurrentStadium.PitchTrait
                + "\nWeather: " + weather.Label + " — " + weather.ForecastText
                + "\n\nYou are the " + SlotTeam(0).name + " captain. Call the coin:");
        }
        void TossCall(bool heads)
        {
            bool coinHeads = rng.NextDouble() < 0.5;
            bool userWon = heads == coinHeads;
            string coin = coinHeads ? "HEADS" : "TAILS";
            if (userWon)
            {
                ui.ShowTossChoice("" + coin + "! You won the toss at " + CurrentStadium.Name
                    + ".\n" + CurrentStadium.PitchTrait + ".\n\nBat first or bowl first?");
            }
            else
            {
                // AI captain reads the pitch: bat on dry/balanced, bowl on green/overcast.
                bool aiBats = CurrentStadium.SpinMul > 1.2f || stadiumIndex == 0
                    || rng.NextDouble() < 0.45;
                battingFirst = aiBats ? 1 : 0;
                ui.ShowTossResult("" + coin + ". " + SlotTeam(1).name + " won the toss and chose to "
                    + (aiBats ? "BAT" : "BOWL") + " first.\n\n"
                    + (aiBats ? "You will bowl first — take early wickets!"
                              : "You will bat first — set a big total!"));
            }
            Debug.Log("TC_TOSS coin=" + coin + " userWon=" + userWon + " battingFirst=" + battingFirst);
        }
        void TossChoice(bool batFirst)
        {
            battingFirst = batFirst ? 0 : 1;
            ui.ShowTossResult("You won the toss and chose to " + (batFirst ? "BAT" : "BOWL")
                + " first at " + CurrentStadium.Name + ".");
        }
        string BuildXiText()
        {
            var lines = new List<string>();
            lines.Add(SlotTeam(battingFirst).name + " to bat first  •  " + CurrentStadium.Name
                + "  •  " + DifficultyName);
            lines.Add("");
            lines.Add(Pad(SlotTeam(0).name.ToUpperInvariant(), 54) + SlotTeam(1).name.ToUpperInvariant());
            for (int i = 0; i < 11; i++)
            {
                lines.Add(Pad(PlayerLine(SlotTeam(0).players[i], i), 54) + PlayerLine(SlotTeam(1).players[i], i));
            }
            return string.Join("\n", lines.ToArray());
        }
        static string Pad(string s, int n) => s.Length >= n ? s + " " : s + new string(' ', n - s.Length);
        static string PlayerLine(PlayerData pl, int i)
        {
            return (i + 1) + ". " + pl.name + " — " + pl.role
                + "  (Bat " + pl.batting + " / Bowl " + pl.bowling + ")";
        }
        void BeginTestMatch()
        {
            CamEstablishingShot();
            StopAllCoroutines();
            inTestMatch = true; modeResultRecorded = false;
            if (sound != null) sound.SetMusicOn(false);
            match = new TestMatch();
            match.Start(PendingFormat, PendingOversPerInnings, battingFirst);
            reviews.ResetInnings();
            SaveManager.Delete();
            SetupInningsPresentation();
            Commentary(match.FormatName + " at " + CurrentStadium.Name + ". "
                + SlotTeam(battingFirst).name + " to bat first. Day 1, morning session.");
            AutoSave();
            Debug.Log("TC_MATCH start format=" + match.Format + " battingFirst=" + battingFirst);
        }
        void ContinueSavedMatch()
        {
            var data = SaveManager.Load();
            if (data == null) { RefreshContinue(); return; }
            StopAllCoroutines();
            inTestMatch = true; modeResultRecorded = false;
            if (sound != null) sound.SetMusicOn(false);
            userTeamIdx = Mathf.Clamp(data.userTeam, 0, teams.Length - 1);
            oppTeamIdx = Mathf.Clamp(data.oppTeam, 0, teams.Length - 1);
            if (oppTeamIdx == userTeamIdx) oppTeamIdx = (userTeamIdx + 1) % teams.Length;
            // Repo-audit hardening: saved XI indices were trusted raw;
            // XiStatusText indexes players[i] directly, so an out-of-range
            // or duplicate index in a hand-edited save could crash.
            xiSel.Clear(); SanitizeXi(data.xiUser, xiSel);
            var oppList = new List<int>(); SanitizeXi(data.xiOpp, oppList);
            oppXi = oppList.Count == 11 ? oppList.ToArray() : null;
            activeMode = Mathf.Clamp(data.activeMode, 0, 8);
            weather = WeatherState.Of((WeatherKind)Mathf.Clamp(data.weatherKind, 0, 5));
            RefreshSlotTeams();
            match = TestMatch.FromSave(data);
            difficulty = Mathf.Clamp(data.difficulty, 0, 2);
            ui.SetDifficultySelected(difficulty);
            PreviewStadium(Mathf.Clamp(data.stadiumIndex, 0, StadiumDatabase.All.Length - 1));
            if (match.Engine != null && match.Engine.InningsOver && !match.MatchOver)
            {
                SetupInningsPresentation();
                HandleInningsOver();
                return;
            }
            SetupInningsPresentation(presentation: false);
            Commentary("Match resumed — " + match.DaySessionText + ", innings "
                + match.InningsNumber + ". " + match.ContextText(ShortNames()) + ".");
            Debug.Log("TC_MATCH resumed inn=" + match.InningsNumber + " score=" + engine.ScoreText);
        }
        // Cached buffer: UpdateHud calls this twice per ball and consumers
        // (TestMatch.ContextText) only read it immediately.
        readonly string[] shortNamesCache = new string[2];
        string[] ShortNames()
        {
            shortNamesCache[0] = SlotTeam(0).shortName;
            shortNamesCache[1] = SlotTeam(1).shortName;
            return shortNamesCache;
        }
        string[] TeamNames() => new[] { SlotTeam(0).name, SlotTeam(1).name };
        void SetEngineNames()
        {
            var bn = new string[11]; var wn = new string[11];
            for (int i = 0; i < 11; i++)
            {
                bn[i] = SlotTeam(batTeam).players[i].name;
                wn[i] = SlotTeam(1 - batTeam).players[i].name;
            }
            engine.BatterNames = bn; engine.BowlerNames = wn;
        }
        void ApplyPitchConditions()
        {
            var d = CurrentStadium;
            float wear = inTestMatch && match != null ? match.PitchWear : 0f;
            float wSwing = weather != null ? weather.SwingMul : 1f;
            float wSpin = weather != null ? weather.SpinMul : 1f;
            float wOut = weather != null ? weather.OutfieldMul : 1f;
            ball.SetBallState(CurrentBallAgeBalls / 480f, wear);
            ball.ConfigurePitch(
                d.BounceMul * (1f - wear * 0.12f),
                d.SpinMul * (1f + wear * 0.65f) * wSpin,
                d.SeamMul * (1f - wear * 0.30f),
                d.SwingMul * wSwing, d.OutfieldMul * wOut);
        }
        void SetupInningsPresentation(bool presentation = true)
        {
            batTeam = match.BattingTeam;
            reviews.ResetInnings();
            mode = batTeam == 0 ? Mode.Batting : Mode.Bowling;
            phase = Phase.Idle; breakShowing = false; paused = false; Time.timeScale = 1f;
            SetupTeams(batTeam);
            SetBallColour(false); // red Test ball
            SetEngineNames();
            ApplyPitchConditions();
            // AI defends a small target with a defensive field; user default balanced.
            fieldPreset = 1; currentPlan = BowlingPlan.None; planForStriker = -1;
            sessionStartScore = 0; sessionStartBalls = 0;
            if (mode == Mode.Batting) AiChooseField();
            else ApplyNamedField(PlayerPrefs.GetInt("tc_field_pace", (int)FieldPreset.Balanced), userSet: false);
            if (ui != null) ui.SetFieldSelected(fieldPresetIdx);
            ResetPositions();
            ui.ShowHud(mode == Mode.Batting);
            ui.SetShotSelected(shotType); ui.SetDeliverySelected(deliveryType);
            aimMarker.SetActive(mode == Mode.Bowling);
            ui.ShowRunControls(false, "");
            UpdateHud();
            if (presentation) StartCoroutine(PresentationSequence(
                pitchReport: match != null && match.CurrentIndex == 0));
            if (mode == Mode.Batting) StartCoroutine(AutoBowlLoop());
        }
        string PlayerCardBody(PlayerData pl, int team)
        {
            return SlotTeam(team).name + "  •  " + pl.role + "  •  " + pl.style
                + "\nBat " + pl.batting + "  Bowl " + pl.bowling + "  Field " + pl.fielding
                + "  Form " + pl.form + "  •  " + pl.heightCm + " cm  •  #" + pl.shirtNumber;
        }
        void ShowBatterCard()
        {
            ui.ShowPlayerCard(StrikerData.name.ToUpperInvariant(),
                PlayerCardBody(StrikerData, batTeam), SlotTeam(batTeam).AccentColor, 2.4f);
        }
        void ShowBowlerCard()
        {
            ui.ShowPlayerCard(BowlerData.name.ToUpperInvariant(),
                PlayerCardBody(BowlerData, 1 - batTeam)
                + "\nFatigue " + Mathf.RoundToInt(BowlerFatigueNow * 100) + "%",
                SlotTeam(1 - batTeam).AccentColor, 2.4f);
        }
        void CamCloseUp(PlayerRig rig, float seconds)
        {
            camCloseTarget = rig != null ? rig.transform : null;
            camCloseup = seconds;
        }
        /// Broadcast intro: pitch-report walk, opener close-up, bowler close-up.
        IEnumerator PresentationSequence(bool pitchReport)
        {
            presentationBusy = true;
            phase = Phase.Between;
            if (pitchReport)
            {
                camPitchDuration = 1.25f; camPitchReport = camPitchDuration;
                ui.ShowPlayerCard("PITCH REPORT — " + CurrentStadium.Name.ToUpperInvariant(),
                    CurrentStadium.PitchTrait + "\n" + CurrentStadium.Descriptor + (weather != null ? "\nWeather: " + weather.Label + " — " + weather.ForecastText : ""),
                    SlotTeam(batTeam).AccentColor, 1.5f);
                yield return new WaitForSeconds(camPitchDuration);
            }
            ResetPositions();
            CamCloseUp(striker, 1.15f); ShowBatterCard();
            striker.BattingStance(Time.time);
            yield return new WaitForSeconds(1.15f);
            CamCloseUp(bowler, 1.05f); ShowBowlerCard();
            bowler.Idle(Time.time);
            yield return new WaitForSeconds(1.05f);
            camCloseup = 0f;
            presentationBusy = false;
            if (!breakShowing && mode != Mode.Menu) phase = Phase.Idle;
            if (mode == Mode.Bowling) aimMarker.SetActive(true);
            Debug.Log("TC_PRESENTATION intro done " + PresentationSummary);
        }
        void ApplyFieldPreset(int idx)
        {
            // Legacy 0/1/2 = Attack/Balanced/Boundary in named-field indices.
            ApplyNamedField(idx == 0 ? (int)FieldPreset.Attack
                : idx == 2 ? (int)FieldPreset.Boundary : (int)FieldPreset.Balanced, userSet: false);
        }
        void ApplyNamedField(int idx, bool userSet)
        {
            fieldPresetIdx = Mathf.Clamp(idx, 0, Tactics.FieldNames.Length - 1);
            fieldPreset = fieldPresetIdx == (int)FieldPreset.Attack ? 0
                : fieldPresetIdx == (int)FieldPreset.Boundary ? 2 : 1;
            if (userSet) userFieldCustom = true;
            var pos = Tactics.ReactToWagon((FieldPreset)fieldPresetIdx, engine.WagonWheel);
            for (int i = 0; i < fielders.Count && i < pos.Length; i++)
            {
                fielderHome[i] = pos[i];
                if (phase == Phase.Idle || mode == Mode.Menu)
                {
                    fielders[i].transform.position = pos[i];
                    fielders[i].Face(new Vector3(0, 0, 8.85f));
                }
            }
            if (ui != null) ui.SetFieldSelected(fieldPresetIdx);
            PlayerPrefs.SetInt("tc_field_" + (BowlerData.IsSpinStyle ? "spin" : "pace"), fieldPresetIdx);
            PlayerPrefs.Save();
        }
        void OpenFieldEditor()
        {
            var pos = new Vector3[fielderHome.Count];
            for (int i = 0; i < fielderHome.Count; i++) pos[i] = fielderHome[i];
            string title = Tactics.FieldNames[fieldPresetIdx] + "  •  bowler: " + BowlerData.name
                + " (" + BowlerData.style + ", fatigue " + Mathf.RoundToInt(BowlerFatigueNow * 100) + "%)"
                + (currentPlan != BowlingPlan.None ? "  •  Plan: " + Tactics.PlanName(currentPlan) : "");
            ui.ShowFieldEditor(fieldPresetIdx, pos, title);
        }
        // Tap-to-move: cycles a fielder through preset slots (deep/square/close).
        void MoveFielderTap()
        {
            if (fielderHome.Count == 0) return;
            customFielderIdx = (customFielderIdx + 1) % fielderHome.Count;
            Vector3[] slots = {
                new Vector3(-30f,0,-20f), new Vector3(30f,0,-20f), new Vector3(-28f,0,18f),
                new Vector3(28f,0,18f), new Vector3(-14f,0,-6f), new Vector3(14f,0,-6f),
                new Vector3(5f,0,7f), new Vector3(-20f,0,26f), new Vector3(20f,0,26f) };
            fielderHome[customFielderIdx] = slots[customFielderIdx % slots.Length];
            userFieldCustom = true;
            if (phase == Phase.Idle)
            {
                fielders[customFielderIdx].transform.position = fielderHome[customFielderIdx];
                fielders[customFielderIdx].Face(new Vector3(0, 0, 8.85f));
            }
            Commentary("Fielder moved — custom field set.");
            OpenFieldEditor();
        }
        void ChangeBowlerUser()
        {
            if (mode != Mode.Bowling || phase != Phase.Idle) { OpenFieldEditor(); return; }
            int[] pool = BowlingPool(1 - batTeam);
            int cur = System.Array.IndexOf(pool, engine.CurrentBowler);
            for (int k = 1; k <= pool.Length; k++)
            {
                int cand = pool[(cur + k + pool.Length) % pool.Length];
                if (cand == lastBowlerIdx) continue;
                engine.CurrentBowler = cand;
                spellBalls[1 - batTeam, cand] = 0;
                Commentary("Bowling change: " + BowlerData.name + " (" + BowlerData.style
                    + ", fatigue " + Mathf.RoundToInt(BowlerFatigueNow * 100) + "%) into the attack.");
                // Restore saved field for this bowler type unless user customised.
                if (!userFieldCustom)
                    ApplyNamedField(PlayerPrefs.GetInt("tc_field_" + (BowlerData.IsSpinStyle ? "spin" : "pace"),
                        (int)FieldPreset.Balanced), userSet: false);
                break;
            }
            UpdateHud(); OpenFieldEditor();
        }
        /// AI captain picks field by situation (new batter, set batter,
        /// chase, spin, tail). Difficulty scales how smart it is.
        void AiChooseField()
        {
            if (difficulty == 0 && rng.NextDouble() < 0.5) return;
            var bat = engine.Batters[engine.Striker];
            FieldPreset f;
            if (currentPlan != BowlingPlan.None) f = Tactics.FieldForPlan(currentPlan);
            else if (bat.Balls < 6 || engine.Striker >= 8) f = FieldPreset.Attack;
            else if (BowlerData.IsSpinStyle) f = FieldPreset.SpinTrap;
            else if (inTestMatch && match != null && match.CurrentIndex == 3 && engine.Target > 0
                     && engine.Target - engine.Score < 120) f = FieldPreset.Boundary;
            else if (bat.Runs >= 50) f = FieldPreset.Ring;
            else if (engine.LegalBalls < 36 && !BowlerData.IsSpinStyle) f = FieldPreset.SlipCordon;
            else f = FieldPreset.Balanced;
            ApplyNamedField((int)f, userSet: false);
        }
        float AverageBowlerFatigue(int team)
        {
            float sum = 0f; int n = 0;
            foreach (int i in BowlingPool(team))
            {
                sum += Tactics.Fatigue(spellBalls[team, i], matchBallsBowled[team, i],
                    SlotTeam(team).players[i].stamina, SlotTeam(team).players[i].IsSpinStyle);
                n++;
            }
            return n > 0 ? sum / n : 0f;
        }
        void DeclareInnings(bool userDeclared)
        {
            if (!inTestMatch || match == null || engine.InningsOver || match.MatchOver) return;
            if (userDeclared && mode != Mode.Batting) return;
            paused = false; Time.timeScale = 1f;
            if (ui != null) ui.PausePanel.SetActive(false);
            StopAllCoroutines();
            engine.Declare();
            Commentary(SlotTeam(batTeam).name + " declare at " + engine.ScoreText + "!");
            HandleInningsOver();
        }
        void TakeNewBall(bool user)
        {
            if (!inTestMatch || match == null || !match.NewBallAvailable) return;
            match.TakeNewBall();
            // Captain gives the new ball to the best fresh pace bowler.
            int pick = CaptainPickBowler(newBall: true);
            if (pick >= 0 && pick != lastBowlerIdx) engine.CurrentBowler = pick;
            paused = false; Time.timeScale = 1f;
            if (ui != null) ui.PausePanel.SetActive(false);
            RefreshBallAge(); // brand-new shiny ball
            Commentary("New ball taken! Fresh seam, extra swing for the pace bowlers.");
            ui.MessageText.text = "NEW BALL";
            AutoSave(); UpdateHud();
        }
        string InningsSummaryText(int idx)
        {
            if (match == null || idx < 0 || idx >= match.Innings.Count) return "";
            var rec = match.Innings[idx]; var e = rec.Engine;
            var bat = SlotTeam(rec.BattingTeam);
            var lines = new List<string>();
            lines.Add(bat.name + "  " + e.ScoreText + (e.Declared ? " declared" : "")
                + "  (" + e.OversText + " overs)  •  " + e.ExtrasText);
            for (int i = 0; i < 11; i++)
            {
                var b = e.Batters[i];
                if (b.Batted) lines.Add(bat.players[i].name + "  " + b.Runs + (b.Out ? "" : "*")
                    + " (" + b.Balls + "b)");
            }
            lines.Add("Match: " + SlotTeam(0).shortName + " " + match.TeamTotal(0)
                + "  •  " + SlotTeam(1).shortName + " " + match.TeamTotal(1)
                + "  •  " + match.DaySessionText);
            return string.Join("\n", lines.ToArray());
        }
        void HandleInningsOver()
        {
            phase = Phase.Between; breakShowing = true;
            aimMarker.SetActive(false);
            ui.ShowRunControls(false, "");
            var action = match.AfterInnings();
            string summary = InningsSummaryText(match.CurrentIndex);
            if (action == NextAction.MatchOver)
            {
                SaveManager.Delete();
                string pom = match.PlayerOfTheMatch(
                    new[] { PlayerNames(0), PlayerNames(1) }, out int pt, out int pi);
                string body = match.ResultWithNames(TeamNames()) + "\n\n" + summary
                    + "\n\n⭐ Player of the Match: " + pom + " (" + SlotTeam(pt).name + ")"
                    + "\nRecords: team totals " + match.TeamTotal(0) + " vs " + match.TeamTotal(1)
                    + "  •  Impact points decide Player of the Match/Series (runs + wickets×22 + catches×8)"
                    + (match.OversLostToWeather > 0 ? "\n🌧 Overs lost to weather: " + match.OversLostToWeather : "");
                string modeNote = RecordModeResult(pom);
                if (modeNote.Length > 0) body += "\n\n" + modeNote;
                sound.Applause();
                if (activeMode > 0 && ModeHasNextFixture())
                    ui.ShowBreak("MATCH RESULT", body,
                        "SCORECARD", () => ui.ShowScorecard(BuildScorecardText(match.CurrentIndex)),
                        "NEXT FIXTURE  ▶", () => { ui.HideMatchPanels(); ContinueMode(); },
                        "MODES", () => { ui.HideMatchPanels(); OpenModes(); });
                else
                    ui.ShowBreak("MATCH RESULT", body,
                        "SCORECARD", () => ui.ShowScorecard(BuildScorecardText(match.CurrentIndex)),
                        "PLAY AGAIN", () => { ui.HideMatchPanels(); StartToss(); },
                        "MAIN MENU", () => { ui.HideMatchPanels(); GoMenu(); });
                Commentary(match.ResultWithNames(TeamNames()));
                Debug.Log("TC_MATCH over result=" + match.ResultWithNames(TeamNames()));
                return;
            }
            if (action == NextAction.FollowOnChoice)
            {
                int lead = match.TeamTotal(match.BattingFirst) - match.TeamTotal(1 - match.BattingFirst);
                string body = summary + "\n\n" + SlotTeam(match.BattingFirst).name + " lead by " + lead
                    + " (follow-on mark " + match.FollowOnLead + ").";
                if (match.BattingFirst == 0)
                {
                    ui.ShowBreak("FOLLOW-ON?", body,
                        "ENFORCE FOLLOW-ON", () => NextInnings(true),
                        "BAT AGAIN", () => NextInnings(false));
                }
                else
                {
                    bool enforce = match.AiEnforceFollowOn(AverageBowlerFatigue(1), match.PitchWear);
                    ui.ShowBreak("FOLLOW-ON", body + "\n\n" + SlotTeam(1).name
                        + (enforce ? " enforce the follow-on! You bat again."
                                   : " do not enforce it. They bat again."),
                        "CONTINUE  ▶", () => NextInnings(enforce));
                }
                AutoSave();
                return;
            }
            ui.ShowBreak("INNINGS BREAK", summary + "\n\n" + match.ContextText(ShortNames()) + ".",
                "SCORECARD", () => ui.ShowScorecard(BuildScorecardText(match.CurrentIndex)),
                "NEXT INNINGS  ▶", () => NextInnings(false));
            AutoSave();
        }
        string[] PlayerNames(int team)
        {
            var n = new string[11];
            for (int i = 0; i < 11; i++) n[i] = SlotTeam(team).players[i].name;
            return n;
        }
        void NextInnings(bool enforceFollowOn)
        {
            ui.HideMatchPanels();
            match.StartNextInnings(enforceFollowOn);
            SetupInningsPresentation();
            Commentary("Innings " + match.InningsNumber + ": " + SlotTeam(batTeam).name + " to bat. "
                + match.ContextText(ShortNames()) + ". " + match.DaySessionText + ".");
            AutoSave();
            Debug.Log("TC_MATCH innings " + match.InningsNumber + " batting=" + SlotTeam(batTeam).name);
        }
        void GoMenu()
        {
            if (sound != null) sound.SetMusicOn(true);
            paused = false; Time.timeScale = 1f; AutoSave();
            mode = Mode.Menu; phase = Phase.Idle; StopAllCoroutines();
            ui.ShowMenu(); RefreshContinue(); ResetPositions();
        }
        void ShowSessionBreak(BreakKind kind)
        {
            breakShowing = true; phase = Phase.Between;
            string title = kind == BreakKind.Lunch ? "LUNCH" : kind == BreakKind.Tea ? "TEA" : "STUMPS";
            string body = match.DaySessionText + " at " + CurrentStadium.Name + ".\n\n"
                + SlotTeam(batTeam).name + " " + engine.ScoreText + " (" + engine.OversText + " ov)\n"
                + match.ContextText(ShortNames()) + ".\n"
                + "Pitch wear: " + Mathf.RoundToInt(match.PitchWear * 100) + "% — "
                + (match.PitchWear > 0.55f ? "turning and variable bounce now."
                   : match.PitchWear > 0.25f ? "starting to wear, spin coming into it."
                   : "still a good batting surface.");
            if (weather != null)
            {
                weather = WeatherState.Of(weather.SessionKind(match.Session, rng));
                ApplyPitchConditions();
                body += "\nWeather now: " + weather.Label + " — " + weather.ForecastText;
            }
            sessionStartScore = engine.Score; sessionStartBalls = engine.LegalBalls;
            FeedOnly(title + " on day " + match.Day + ". " + Tactics.PitchRemark(match.PitchWear, CurrentStadium.Name));
            ui.ShowBreak(title, body,
                "SCORECARD", () => ui.ShowScorecard(BuildScorecardText(match.CurrentIndex)),
                "RESUME PLAY  ▶", () =>
                {
                    ui.HideMatchPanels();
                    breakShowing = false; phase = Phase.Idle;
                    ApplyPitchConditions(); UpdateHud();
                    if (mode == Mode.Bowling) aimMarker.SetActive(true);
                });
            AutoSave();
        }
        string BuildScorecardText(int idx)
        {
            if (!inTestMatch || match == null || idx < 0 || idx >= match.Innings.Count)
                return "No innings played yet.";
            var rec = match.Innings[idx]; var e = rec.Engine;
            var bat = SlotTeam(rec.BattingTeam); var fld = SlotTeam(1 - rec.BattingTeam);
            var lines = new List<string>();
            lines.Add("INNINGS " + (idx + 1) + " — " + bat.name + "  " + e.ScoreText
                + (e.Declared ? " declared" : "") + "  (" + e.OversText + " overs)");
            lines.Add("");
            for (int i = 0; i < 11; i++)
            {
                var b = e.Batters[i];
                if (!b.Batted) { lines.Add(Pad(bat.players[i].name, 27) + "did not bat"); continue; }
                string how = b.Out ? b.DismissalText : "not out";
                lines.Add(Pad(bat.players[i].name, 27) + Pad(how, 36)
                    + b.Runs + (b.Out ? "" : "*") + "  (" + b.Balls + "b, " + b.Fours + "x4, " + b.Sixes + "x6)");
            }
            lines.Add(Pad("", 63) + e.ExtrasText);
            lines.Add(Pad("TOTAL", 63) + e.ScoreText + "  (" + e.OversText + " ov, RR "
                + e.RunRate.ToString("0.00") + ")");
            if (e.FallOfWickets.Count > 0)
            {
                lines.Add("");
                lines.Add("Fall of wickets: " + string.Join("  •  ", e.FallOfWickets.ToArray()));
            }
            if (e.Partnerships.Count > 0)
            {
                lines.Add("Partnerships: " + string.Join("  •  ", e.Partnerships.ToArray()));
            }
            lines.Add("");
            lines.Add("BOWLING — " + fld.name);
            for (int i = 0; i < 11; i++)
            {
                var w = e.Bowlers[i];
                if (w.LegalBalls == 0 && w.RunsConceded == 0) continue;
                lines.Add(Pad(fld.players[i].name, 27)
                    + (w.LegalBalls / 6) + "." + (w.LegalBalls % 6) + " ov   "
                    + w.Maidens + " mdn   " + w.RunsConceded + " runs   " + w.Wickets + " wkts");
            }
            lines.Add("");
            lines.Add("Match: " + SlotTeam(0).name + " " + match.TeamTotal(0) + "  •  "
                + SlotTeam(1).name + " " + match.TeamTotal(1) + "  •  " + match.DaySessionText
                + (match.MatchOver ? "  •  " + match.ResultWithNames(TeamNames()) : ""));
            return string.Join("\n", lines.ToArray());
        }
        // Auto-test / screenshot hooks (Phase 3).
        public bool InTestMatch => inTestMatch;
        public string MatchStateSummary => match == null ? "no-match"
            : "inn=" + match.InningsNumber + " bat=" + SlotTeam(batTeam).shortName
              + " score=" + engine.ScoreText + " day=" + match.Day + " sess=" + match.Session
              + " over=" + match.MatchOver;
        public void DebugEndInnings()
        {
            if (inTestMatch && match != null && !engine.InningsOver && !match.MatchOver)
            {
                StopAllCoroutines();
                engine.Declare();
                HandleInningsOver();
            }
        }
        public bool DebugSaveResumeCheck()
        {
            if (!inTestMatch || match == null) return false;
            AutoSave();
            var data = SaveManager.Load();
            if (data == null) return false;
            int scoreBefore = engine.Score, innBefore = match.CurrentIndex;
            ContinueSavedMatch();
            bool ok = engine.Score == scoreBefore && match.CurrentIndex == innBefore;
            Debug.Log("TC_AUTOTEST saveResume ok=" + ok + " score=" + engine.Score);
            return ok;
        }
        public void DebugShowToss()
        {
            pendingKind = PendingKind.Quick;
            StartToss();
        }
        public void DebugShowXi()
        {
            pendingKind = PendingKind.Quick;
            battingFirst = 0;
            ui.ShowXi(BuildXiText());
        }
        public void DebugSetupScorecardScreenshot()
        {
            inTestMatch = true; modeResultRecorded = false;
            if (sound != null) sound.SetMusicOn(false);
            match = new TestMatch();
            match.Start(MatchFormat.Quick, 20, 0);
            batTeam = 0; SetEngineNames();
            var rng2 = new System.Random(11);
            for (int i = 0; i < 42; i++)
            {
                int r = rng2.NextDouble() < 0.08 ? 4 : rng2.Next(0, 3);
                bool w = i == 13 || i == 29;
                engine.ApplyBall(new BallOutcome
                {
                    Runs = w ? 0 : r, Wicket = w,
                    HowOut = i == 13 ? Dismissal.Caught : Dismissal.Bowled,
                    FielderIndex = i == 13 ? 5 : -1,
                    BoundaryFour = r == 4, Symbol = w ? "W" : r.ToString()
                });
            }
            ui.HideMatchPanels();
            ui.ShowScorecard(BuildScorecardText(0));
        }
        public void DebugRefreshHud() { UpdateHud(); }
        public string TacticsSummary => "plan=" + currentPlan + " field=" + Tactics.FieldNames[fieldPresetIdx]
            + " fatigue=" + Mathf.RoundToInt(BowlerFatigueNow * 100) + "% feed=" + commentaryFeed.Count;
        public void DebugOpenFieldEditor() { OpenFieldEditor(); }
        public void DebugSeedCommentary()
        {
            if (commentaryFeed.Count < 6)
            {
                FeedOnly("Day 1, morning session at " + CurrentStadium.Name + ".");
                FeedOnly(Tactics.PitchRemark(0.1f, CurrentStadium.Name));
                FeedOnly("Plan: " + Tactics.PlanName(BowlingPlan.ShortBarrage) + " to " + StrikerData.name
                    + ", men back square.");
                for (int i = 0; i < 14; i++)
                    FeedOnly("0." + (i % 6 + 1) + " " + Tactics.BallCommentary(BowlerData.name,
                        StrikerData.name, i % 3 == 0 ? "Bouncer" : "Fast",
                        i % 5 == 0 ? 4 : i % 2, i % 5 == 0, false, i == 11, i % 5 == 0 ? "4" : (i % 2).ToString(), i)
                        + "  [" + (12 + i) + "/" + (i > 11 ? 1 : 0) + "]");
                FeedOnly(Tactics.MilestoneLine(StrikerData.name, 50));
            }
            ui.ShowCommentaryFeed(string.Join("\n", commentaryFeed.ToArray()));
        }
        public void DebugSetupTacticsScreenshot()
        {
            // Representative mid-match state for HUD/field/commentary shots.
            inTestMatch = true; modeResultRecorded = false;
            if (sound != null) sound.SetMusicOn(false);
            match = new TestMatch();
            match.Start(MatchFormat.Quick, 20, 0);
            batTeam = 0; mode = Mode.Batting; SetEngineNames();
            var rng2 = new System.Random(23);
            for (int i = 0; i < 66; i++)
            {
                int r = rng2.NextDouble() < 0.10 ? 4 : rng2.Next(0, 3);
                bool w = i == 20 || i == 47;
                engine.ApplyBall(new BallOutcome { Runs = w ? 0 : r, Wicket = w,
                    HowOut = w ? Dismissal.Caught : Dismissal.None, FielderIndex = w ? 5 : -1,
                    BoundaryFour = r == 4, Symbol = w ? "W" : r.ToString() });
                if (r > 0) engine.WagonWheel.Add(new ShotRecord {
                    AngleDeg = -60 + rng2.Next(0, 130), Runs = r, Boundary = r == 4 });
            }
            currentPlan = BowlingPlan.ShortBarrage; planForStriker = engine.Striker;
            spellBalls[1, engine.CurrentBowler] = 30;
            matchBallsBowled[1, engine.CurrentBowler] = 66;
            SetupTeams(0); ResetPositions();
            ApplyNamedField((int)FieldPreset.LegTrap, userSet: false);
            ui.HideMatchPanels(); ui.ShowHud(true);
            Commentary("Plan: short into the body to " + StrikerData.name + ", leg-side trap set.");
            UpdateHud();
        }
        void Commentary(string s)
        {
            lastCommentary = s;
            if (ui != null && ui.CommentaryText != null) ui.CommentaryText.text = s;
            if (!string.IsNullOrEmpty(s))
            {
                commentaryFeed.Add(s);
                if (commentaryFeed.Count > 160) commentaryFeed.RemoveAt(0);
            }
        }
        void FeedOnly(string s)
        {
            if (string.IsNullOrEmpty(s)) return;
            commentaryFeed.Add(s);
            if (commentaryFeed.Count > 160) commentaryFeed.RemoveAt(0);
        }
        void UpdateHud()
        {
            var bat = SlotTeam(batTeam);
            ui.ScoreText.text = bat.shortName + "  " + engine.ScoreText + "   (" + engine.OversText + " ov)";
            ui.SetBroadcastAccent(bat.AccentColor);
            var s = engine.Batters[engine.Striker]; var ns = engine.Batters[engine.NonStriker];
            var bw = engine.Bowlers[engine.CurrentBowler];
            ui.DetailText.text = bat.players[engine.Striker].name + " " + s.Runs + "* (" + s.Balls + ")   " +
                bat.players[engine.NonStriker].name + " " + ns.Runs + " (" + ns.Balls + ")   RR " + engine.RunRate.ToString("0.00");
            ui.OverText.text = string.Join("  ", engine.ThisOver.ToArray());
            if (ui.ContextText != null)
            {
                if (inTestMatch && match != null)
                {
                    string ctx = match.ContextText(ShortNames()) + "  •  " + match.DaySessionText
                        + "  •  Inn " + match.InningsNumber;
                    if (match.NewBallAvailable) ctx += "  •  NEW BALL AVAILABLE (pause)";
                    else if (match.BallAgeBalls > 0) ctx += "  •  Ball " + (match.BallAgeBalls / 6) + " ov old";
                    if (match.PitchWear > 0.3f) ctx += "  •  Pitch wearing";
                    ui.ContextText.text = ctx;
                }
                else ui.ContextText.text = "";
                if (inTestMatch) ui.ContextText.text += (ui.ContextText.text.Length > 0 ? "  •  " : "")
                    + "DRS reviews " + SlotTeam(0).shortName + " " + reviews.Text(0)
                    + " / " + SlotTeam(1).shortName + " " + reviews.Text(1);
            }
            if (ui.SituationText != null)
            {
                int oversLeft = inTestMatch && match != null
                    ? Mathf.Max(0, match.TotalOversCap - match.TotalBalls / 6) : 20;
                Tactics.WinPredictor(
                    inTestMatch && match != null ? match.CurrentIndex : 0,
                    inTestMatch && match != null ? match.BattingLead : engine.Score,
                    engine.Wickets, oversLeft, engine.Target, engine.Score,
                    inTestMatch && match != null ? match.PitchWear : 0f,
                    out int batWin, out int bowlWin, out int drawPct);
                float sessionRr = engine.LegalBalls > sessionStartBalls
                    ? (engine.Score - sessionStartScore) * 6f / (engine.LegalBalls - sessionStartBalls)
                    : engine.RunRate;
                ui.SituationText.text = "WIN " + SlotTeam(batTeam).shortName + " " + batWin + "% • "
                    + SlotTeam(1 - batTeam).shortName + " " + bowlWin + "% • Draw " + drawPct + "%"
                    + "   P'ship " + engine.PartnershipRuns + " (" + engine.PartnershipBalls + "b)"
                    + "   Sess RR " + sessionRr.ToString("0.0")
                    + "   " + BowlerData.name + " spell " + (spellBalls[1 - batTeam, engine.CurrentBowler] / 6)
                    + "." + (spellBalls[1 - batTeam, engine.CurrentBowler] % 6)
                    + " ov, fatigue " + Mathf.RoundToInt(BowlerFatigueNow * 100) + "%"
                    + (currentPlan != BowlingPlan.None && mode == Mode.Batting
                        ? "   Plan: " + Tactics.PlanName(currentPlan) : "");
            }
            StadiumBuilder.SetScreenText(
                SlotTeam(batTeam).shortName + "  " + engine.ScoreText + "  (" + engine.OversText + " OV)",
                inTestMatch && match != null
                    ? match.ContextText(ShortNames()).ToUpperInvariant() + "  -  " + match.DaySessionText.ToUpperInvariant()
                    : CurrentStadium.PitchTrait.ToUpperInvariant());
            if (inTestMatch) ApplyEnvironment(CurrentStadium); // session light follows the match
        }

        // ui.SetMeter does a GetComponent + label assignment per call and
        // Update calls it every frame while bowling/batting; skip calls
        // where neither the label nor the value (within 0.004) changed.
        float lastMeterV = -1f; string lastMeterLabel;
        void SetMeterCached(float v, string label)
        {
            if (label == lastMeterLabel && Mathf.Abs(v - lastMeterV) < 0.004f) return;
            lastMeterV = v; lastMeterLabel = label;
            ui.SetMeter(v, label);
        }
        int frameCount;
        // v2.0.0: DoF focus locks onto the live ball, else the striker;
        // keeper glove IK reaches toward the ball as it arrives.
        void UpdateCinematicFocus()
        {
            var cfg = GraphicsConfig.Current;
            if (dofFx != null)
            {
                dofFx.active = cfg.DepthOfField;
                Vector3 focusPoint = (ball != null && ball.Active)
                    ? ball.Pos : striker.transform.position + Vector3.up;
                float want = Vector3.Distance(cam.transform.position, focusPoint);
                dofFocus = Mathf.Lerp(dofFocus, want, 1f - Mathf.Exp(-6f * Time.deltaTime));
                dofFx.focusDistance.value = Mathf.Clamp(dofFocus, 2f, 220f);
            }
            if (blurFx != null) blurFx.active = cfg.MotionBlur;
            if (keeper != null)
            {
                if (ball != null && ball.Active && phase == Phase.BallLive
                    && Vector3.Distance(ball.Pos, keeper.transform.position) < 7f)
                    keeper.SetReachTarget(ball.Pos, 0.75f, ball.Pos.x < keeper.transform.position.x);
                else keeper.ClearReachTarget();
            }
        }
        void Update()
        {
            frameCount++;
            if (AutoTest.Requested && (frameCount <= 3 || frameCount % 300 == 0))
                Debug.Log("TC_FRAME " + frameCount + " t=" + Time.time.ToString("0.0") + " dt=" + Time.deltaTime.ToString("0.000"));
            // Auto-quality monitor only counts real gameplay frames.
            if (qualityMgr != null) qualityMgr.MonitorGameplay = mode != Mode.Menu && !paused;
            if (cam == null || ui == null || striker == null) return;
            float t = Time.time;
            UpdateCinematicFocus();
            if (mode == Mode.Menu)
            {
                if (tourActive)
                {
                    UpdateTourCamera();
                    striker.BattingStance(t); nonStriker.Idle(t); bowler.Idle(t); keeper.KeeperCrouch(t);
                    umpire1.Idle(t); umpire2.Idle(t);
                    foreach (var f in fielders) { f.FieldReady(t); f.LookTowards(striker.transform.position); }
                    return;
                }
                menuOrbit += Time.deltaTime * 2.4f;
                float a = menuOrbit * Mathf.Deg2Rad;
                float radius = CurrentStadium.BoundaryX * 0.62f + Mathf.Sin(t * 0.09f) * 4f;
                float height = 11.5f + Mathf.Sin(t * 0.06f) * 3.5f;
                Vector3 target = new Vector3(Mathf.Sin(a) * radius, height, Mathf.Cos(a) * radius * 1.08f);
                cam.transform.position = Vector3.Lerp(cam.transform.position, target,
                    1f - Mathf.Exp(-1.6f * Time.deltaTime));
                camLook = Vector3.Lerp(camLook, new Vector3(0, 3.0f, 0), 1f - Mathf.Exp(-2f * Time.deltaTime));
                cam.transform.LookAt(camLook);
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 44f, 1f - Mathf.Exp(-2f * Time.deltaTime));
                striker.BattingStance(t); nonStriker.Idle(t); bowler.Idle(t); keeper.KeeperCrouch(t);
                umpire1.Idle(t); umpire2.Idle(t);
                foreach (var f in fielders) { f.FieldReady(t); f.LookTowards(striker.transform.position); }
                return;
            }
            if (paused) return;
            HandleInput();
            // idle poses when not in action
            if (phase == Phase.Idle || phase == Phase.Between)
            {
                striker.BattingStance(t); nonStriker.Idle(t); keeper.KeeperCrouch(t);
                keeper.LookTowards(bowler.transform.position);
                umpire1.Idle(t); umpire2.Idle(t);
                if (mode == Mode.Batting) bowler.Idle(t);
                foreach (var f in fielders) { f.FieldReady(t); f.LookTowards(striker.transform.position); }
            }
            if (mode == Mode.Bowling && phase == Phase.Idle)
            {
                meterT += Time.deltaTime * 1.4f;
                float meter = Mathf.Abs(Mathf.Sin(meterT * Mathf.PI));
                SetMeterCached(meter, meter < 0.35f ? "NO-BALL RISK! Tap BOWL near full meter" : "Accuracy meter — tap BOWL near full");
                aimMarker.transform.position = new Vector3(bowlAimX, 0.12f, bowlAimZ);
            }
            if (mode == Mode.Batting && phase == Phase.BallLive)
            {
                float p = Mathf.Clamp01((ball.Pos.z + 9f) / 18f);
                SetMeterCached(p, "Drag = direction • shot rows below • HIT on arrival");
            }
            if ((phase == Phase.BallLive || phase == Phase.BallDead) && ballGo != null
                && ballGo.transform.position.y > -2f)
            {
                Vector3 bp = ballGo.transform.position;
                if (replayPath.Count == 0 || Vector3.Distance(replayPath[replayPath.Count - 1], bp) > 0.18f)
                    replayPath.Add(bp);
                // Batch-trim instead of RemoveAt(0) every frame (O(n) shift
                // per frame once full); replay lerps over the whole list, so
                // dropping the oldest 60 at once is invisible.
                if (replayPath.Count > 480) replayPath.RemoveRange(0, 60);
            }
            UpdateDust(Time.deltaTime);
            UpdateCamera();
        }
        // v0.10.0: dust puff on bounce in dry conditions (cheap pooled
        // translucent spheres, only on dry/worn pitches).
        readonly System.Collections.Generic.List<GameObject> dustPool
            = new System.Collections.Generic.List<GameObject>();
        readonly System.Collections.Generic.List<float> dustAge
            = new System.Collections.Generic.List<float>();
        void DustPuff(Vector3 at)
        {
            float wearNow = inTestMatch && match != null ? match.PitchWear : 0f;
            if (CurrentStadium.SpinMul < 1.25f && wearNow < 0.45f) return;
            if (Mathf.Abs(at.x) > 1.8f || Mathf.Abs(at.z) > 11f) return; // pitch only
            GameObject puff = null;
            for (int i = 0; i < dustPool.Count; i++)
                if (!dustPool[i].activeSelf) { puff = dustPool[i]; dustAge[i] = 0f; break; }
            if (puff == null)
            {
                if (dustPool.Count >= 8) return;
                var m = new Material(MatLib.Get("DustPuff", new Color(0.78f, 0.68f, 0.50f, 0.35f)));
                m.SetFloat("_Surface", 1f);
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.renderQueue = 3000;
                puff = MatLib.Sph("DustPuff", at, 0.16f, m, transform);
                MatLib.NoShadow(puff);
                dustPool.Add(puff); dustAge.Add(0f);
            }
            puff.transform.position = at + Vector3.up * 0.10f;
            puff.transform.localScale = Vector3.one * 0.30f;
            puff.SetActive(true);
        }
        void UpdateDust(float dt)
        {
            for (int i = 0; i < dustPool.Count; i++)
            {
                if (!dustPool[i].activeSelf) continue;
                dustAge[i] += dt;
                float a = dustAge[i];
                if (a > 0.65f) { dustPool[i].SetActive(false); continue; }
                float sc = 0.30f + a * 1.5f;
                dustPool[i].transform.localScale = new Vector3(sc, sc * 0.55f, sc);
                dustPool[i].transform.position += Vector3.up * dt * 0.35f;
            }
        }
        void UpdateCamera()
        {
            float dt = Time.deltaTime;
            if (camEstablish > 0f) camEstablish -= dt;
            if (camCelebrate > 0f) camCelebrate -= dt;
            if (camCloseup > 0f) camCloseup -= dt;
            if (camPitchReport > 0f) camPitchReport -= dt;
            if (cutawayTimer > 0f) cutawayTimer -= dt;
            if (camReplayT > 0f) camReplayT -= dt;
            if (phase == Phase.Idle || phase == Phase.Between || phase == Phase.Runup)
                camBoundaryCut = false;
            Vector3 targetPos; Vector3 look; float targetFov = 42f;
            bool ballMoving = phase == Phase.BallLive || phase == Phase.BallDead;
            if (camPitchReport > 0f)
            {
                // Pitch-report walk: glide along the strip, looking at the surface.
                float pp = 1f - Mathf.Clamp01(camPitchReport / camPitchDuration);
                float z = Mathf.Lerp(-13f, 13f, pp);
                targetPos = new Vector3(3.4f, 1.55f, z);
                look = new Vector3(0, 0.25f, z + 4.5f);
                targetFov = 46f;
            }
            else if (cutawayTimer > 0f && (phase == Phase.Idle || phase == Phase.Between))
            {
                // Between-overs broadcast cutaway: crowd / pavilion / aerial,
                // slow drift; never overrides a live ball (phase guard above).
                float bx = CurrentStadium.BoundaryX, bz = CurrentStadium.BoundaryZ;
                float drift = (CutawaySeconds - cutawayTimer - CutawaySeconds * 0.5f);
                if (cutawayKind == 0)
                {
                    // Crowd stand close-up, diagonal stand.
                    targetPos = new Vector3(-bx * 0.40f + drift * 2.2f, 6.5f, bz * 0.40f - drift * 2.2f);
                    look = new Vector3(-(bx + 12f) * 0.72f, 6.0f, (bz + 12f) * 0.72f);
                    targetFov = 38f;
                }
                else if (cutawayKind == 1)
                {
                    // Pavilion cam (pavilion sits at x = BoundaryX + 13).
                    targetPos = new Vector3(bx + 13f - 38f, 8.0f, -24f + drift * 3.0f);
                    look = new Vector3(bx + 13f - 4f, 6.0f, 0f);
                    targetFov = 40f;
                }
                else if (cutawayKind == 2)
                {
                    // Aerial top-down.
                    targetPos = new Vector3(drift * 4.0f, 105f, -16f);
                    look = new Vector3(0f, 0f, 4f);
                    targetFov = 50f;
                }
                else if (cutawayKind == 3 && striker != null)
                {
                    // v3.0.0 batting close-up; striker takes guard.
                    striker.TakingGuard(Time.time);
                    var bp = CameraDirector.BattingCloseUp(striker.transform.position, drift);
                    targetPos = bp.Pos; look = bp.Look; targetFov = bp.Fov;
                }
                else
                {
                    // v3.0.0 cinematic intro dolly into broadcast framing.
                    float t01 = 1f - cutawayTimer / CutawaySeconds;
                    var ip = CameraDirector.CinematicIntro(t01, camZoom01);
                    targetPos = ip.Pos; look = ip.Look; targetFov = ip.Fov;
                }
            }
            else if (camCloseup > 0f && camCloseTarget != null)
            {
                Vector3 rp = camCloseTarget.position;
                Vector3 fwd = camCloseTarget.forward; fwd.y = 0;
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                fwd.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, fwd);
                targetPos = rp + fwd * 3.1f + right * 1.45f + Vector3.up * 1.62f;
                look = rp + Vector3.up * 1.22f;
                targetFov = 34f;
            }
            else if (camEstablish > 0f)
            {
                // Aerial establishing orbit at match start / innings break.
                float a = Time.time * 0.14f;
                float r = CurrentStadium.BoundaryX * 1.25f;
                targetPos = new Vector3(Mathf.Sin(a) * r, 34f, Mathf.Cos(a) * r * 1.1f);
                look = new Vector3(0, 1.5f, 0); targetFov = 46f;
            }
            else if (camReplayT > 0f && ballGo != null)
            {
                // Wicket replay angle (side-on / stump / overhead, rotating).
                var rp = CameraDirector.Replay(camReplayKind, ballGo.transform.position);
                targetPos = rp.Pos; look = rp.Look; targetFov = rp.Fov;
            }
            else if (camCelebrate > 0f)
            {
                var cp = CameraDirector.Celebration(Time.time);
                targetPos = cp.Pos; look = cp.Look; targetFov = cp.Fov;
            }
            else if (cameraMode == 2)
            {
                var sp = CameraDirector.SideOn(ballMoving, ball.Pos,
                    CurrentStadium.BoundaryX, camZoom01);
                targetPos = sp.Pos; look = sp.Look; targetFov = sp.Fov;
            }
            else if (cameraMode == 1)
            {
                float dist1 = ballMoving ? new Vector2(ball.Pos.x, ball.Pos.z).magnitude : 0f;
                CamPose bp2 = (ballMoving && dist1 > 16f && (swung || phase == Phase.BallDead))
                    ? CameraDirector.BehindBowlerWide(ball.Pos, CurrentStadium.BoundaryX,
                        CurrentStadium.BoundaryZ, camZoom01)
                    : CameraDirector.BehindBowler(ballMoving, ball.Pos, camZoom01);
                targetPos = bp2.Pos; look = bp2.Look; targetFov = bp2.Fov;
            }
            else
            {
                // Broadcast director: idle telephoto framing, run-up
                // push-in, delivery pan, shot pull-wide, one boundary cut.
                float dist = ballMoving ? new Vector2(ball.Pos.x, ball.Pos.z).magnitude : 0f;
                bool struck = ballMoving && dist > 15f && (swung || phase == Phase.BallDead);
                CamPose pose;
                if (phase == Phase.Runup && bowler != null)
                    pose = CameraDirector.BroadcastRunup(bowler.transform.position.z, camZoom01);
                else if (struck && dist > CameraDirector.BoundaryCutDist)
                {
                    pose = CameraDirector.BoundaryChase(ball.Pos,
                        CurrentStadium.BoundaryX, CurrentStadium.BoundaryZ);
                    if (!camBoundaryCut)
                    {
                        // Hard TV cut (no swoop across the ground).
                        camBoundaryCut = true;
                        cam.transform.position = pose.Pos;
                        camLook = pose.Look;
                        camPosVel = Vector3.zero; camLookVel = Vector3.zero;
                        Debug.Log("TC_CAMERA boundary-cut dist=" + dist.ToString("0"));
                    }
                }
                else if (struck)
                    pose = CameraDirector.BroadcastWide(ball.Pos, CurrentStadium.BoundaryX,
                        CurrentStadium.BoundaryZ, camZoom01);
                else if (ballMoving)
                    pose = CameraDirector.BroadcastDelivery(ball.Pos, camZoom01);
                else
                    pose = CameraDirector.BroadcastIdle(camZoom01);
                targetPos = pose.Pos; look = pose.Look; targetFov = pose.Fov;
            }
            // Critically-damped smoothing: no jitter, no overshoot.
            // Delivery = near-fixed (slow pos, faster look pan);
            // wide chase = faster follow so the ball is never lost.
            bool liveBall = phase == Phase.BallLive || phase == Phase.BallDead;
            float posSmooth = camPitchReport > 0f ? 0.16f
                : cutawayTimer > 0f && (phase == Phase.Idle || phase == Phase.Between) ? 0.55f
                : camCloseup > 0f ? 0.28f
                : camEstablish > 0f || camCelebrate > 0f ? 0.65f
                : camBoundaryCut ? 0.22f
                : liveBall ? 0.38f : 0.45f;
            float lookSmooth = liveBall ? 0.14f : 0.30f;
            cam.transform.position = Vector3.SmoothDamp(cam.transform.position, targetPos,
                ref camPosVel, posSmooth, 55f, dt);
            camLook = Vector3.SmoothDamp(camLook, look, ref camLookVel, lookSmooth, 80f, dt);
            Vector3 dir = camLook - cam.transform.position;
            if (dir.sqrMagnitude > 0.01f)
                cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation,
                    Quaternion.LookRotation(dir.normalized), 1f - Mathf.Exp(-7f * dt));
            camFov = Mathf.Lerp(camFov, targetFov, 1f - Mathf.Exp(-3f * dt));
            cam.fieldOfView = camFov;
        }
        /// Broadcast director hooks.
        public void CamEstablishingShot() { camEstablish = 4.5f; }
        public void CamCelebrationShot()
        {
            camCelebrate = 3.2f;
            StadiumBuilder.CrowdWave();
            StadiumUpgrade3.CrowdCelebrate();
            InstancedEnvironment.Cheer();
        }

        // ================= v0.8.0 Stadium Tour =================
        /// Menu flythrough of the currently selected stadium: 7 stops,
        /// ~4s smooth travel each, auto-advance, NEXT skips, EXIT to menu orbit.
        /// Runs in Mode.Menu; no match is started and players stay idle.
        public void StartStadiumTour()
        {
            if (mode != Mode.Menu || cam == null || ui == null) return;
            paused = false; Time.timeScale = 1f;
            cutawayTimer = 0f;
            tourActive = true;
            Debug.Log("TC_TOUR start stadium=" + CurrentStadium.Name + " stops=" + TourStopCount);
            GoToTourStop(0);
        }
        public void TourNext()
        {
            if (!tourActive) return;
            if (tourStop + 1 >= TourStopCount) EndStadiumTour(completed: true);
            else GoToTourStop(tourStop + 1);
        }
        public void ExitStadiumTour()
        {
            if (!tourActive) return;
            EndStadiumTour(completed: false);
        }
        void EndStadiumTour(bool completed)
        {
            tourActive = false;
            if (ui != null) { ui.HideTour(); ui.ShowMenu(); }
            RefreshContinue();
            Debug.Log("TC_TOUR_DONE reason=" + (completed ? "complete" : "exit")
                + " stadium=" + CurrentStadium.Name);
        }
        void GoToTourStop(int stop)
        {
            tourStop = Mathf.Clamp(stop, 0, TourStopCount - 1);
            tourTimer = 0f;
            // Travel from wherever the camera actually is (menu orbit or
            // mid-flight), so NEXT mid-stop never snaps.
            tourFromPos = cam.transform.position;
            tourFromLook = camLook;
            tourFromFov = cam.fieldOfView;
            TourStopPose(tourStop, out tourToPos, out tourToLook, out tourToFov, out string caption);
            if (ui != null) ui.ShowTour(caption);
            Debug.Log("TC_TOUR stop=" + tourStop + " display=" + (tourStop + 1) + "/" + TourStopCount
                + " stadium=" + CurrentStadium.Name);
        }
        void UpdateTourCamera()
        {
            tourTimer += Time.deltaTime;
            float p = Mathf.Clamp01(tourTimer / TourStopSeconds);
            float e = p * p * (3f - 2f * p); // smoothstep flythrough
            Vector3 pos = Vector3.Lerp(tourFromPos, tourToPos, e);
            pos.y += Mathf.Sin(e * Mathf.PI) * 1.5f; // gentle arc between stops
            cam.transform.position = pos;
            camLook = Vector3.Lerp(tourFromLook, tourToLook, e);
            Vector3 dir = camLook - cam.transform.position;
            if (dir.sqrMagnitude > 0.01f)
                cam.transform.rotation = Quaternion.LookRotation(dir.normalized);
            camFov = Mathf.Lerp(tourFromFov, tourToFov, e);
            cam.fieldOfView = camFov;
            if (tourTimer >= TourStopSeconds)
            {
                if (tourStop + 1 >= TourStopCount) EndStadiumTour(completed: true);
                else GoToTourStop(tourStop + 1);
            }
        }
        /// Camera pose + caption per stop, derived from the selected
        /// stadium's real dimensions (pavilion x=BoundaryX+13, big screen
        /// x=-(BoundaryX+12) z=26, floodlights at the four corners).
        void TourStopPose(int stop, out Vector3 pos, out Vector3 look, out float fov, out string caption)
        {
            var d = CurrentStadium;
            float bx = d.BoundaryX, bz = d.BoundaryZ;
            string head = "STOP " + (stop + 1) + "/" + TourStopCount + "  •  " + d.Name + " — ";
            switch (stop)
            {
                case 0: // aerial top-down
                    pos = new Vector3(0f, 118f, -20f); look = new Vector3(0f, 0f, 4f); fov = 50f;
                    caption = head + "Aerial view: the full oval, straight "
                        + Mathf.RoundToInt(d.StraightBoundary) + "m, square "
                        + Mathf.RoundToInt(d.SquareBoundary) + "m, capacity " + d.Capacity + ".";
                    break;
                case 1: // broadcast view
                    var bp3 = CameraDirector.BroadcastIdle(0.5f);
                    pos = bp3.Pos; look = bp3.Look; fov = bp3.Fov;
                    caption = head + "The broadcast view, high behind the bowler's arm.";
                    break;
                case 2: // pitch close
                    pos = new Vector3(4.2f, 1.7f, -6f); look = new Vector3(0f, 0.4f, 6f); fov = 46f;
                    caption = head + "Down at the pitch. " + d.PitchTrait + ".";
                    break;
                case 3: // crowd / stand close
                    pos = new Vector3(-bx * 0.40f, 6.5f, bz * 0.40f);
                    look = new Vector3(-(bx + 12f) * 0.72f, 6.0f, (bz + 12f) * 0.72f); fov = 38f;
                    caption = head + "The stands: " + d.Tiers + " tiers holding " + d.Capacity + ".";
                    break;
                case 4: // pavilion
                    pos = new Vector3(bx + 13f - 36f, 7.5f, -21f);
                    look = new Vector3(bx + 13f - 4f, 6.0f, 0f); fov = 40f;
                    caption = head + "The pavilion and dressing-room balcony. " + d.Descriptor + ".";
                    break;
                case 5: // big screen / media
                    pos = new Vector3(-(bx + 12f) + 38f, 8.5f, 10f);
                    look = new Vector3(-(bx + 12f), 7.8f, 26f); fov = 40f;
                    caption = head + "The big screen, with the media centre opposite the pavilion.";
                    break;
                default: // surroundings / floodlights
                    pos = new Vector3(bx + 58f, 44f, -(bz + 42f));
                    look = new Vector3(0f, 4f, 0f); fov = 48f;
                    caption = head + "Floodlights and surroundings. " + d.Descriptor + ".";
                    break;
            }
        }

        // ================= v0.8.0 broadcast cutaways =================
        /// 3.5s between-overs cutaway, alternating crowd stand close /
        /// pavilion cam / aerial top-down. Camera override lives in
        /// UpdateCamera and only applies while phase is Idle/Between.
        public void TriggerBroadcastCutaway()
        {
            cutawayKind = cutawayCount % 5;
            cutawayCount++;
            cutawayTimer = CutawaySeconds;
            if (ui != null) ui.ShowReplayWipe("END OF OVER " + engine.OversCompleted,
                SlotTeam(batTeam).AccentColor);
            Debug.Log("TC_CUTAWAY kind=" + (cutawayKind == 0 ? "crowd" : cutawayKind == 1 ? "pavilion" : "aerial")
                + " over=" + engine.OversCompleted + " stadium=" + CurrentStadium.Name);
        }
        void HandleInput()
        {
            // Keyboard (testing) + touch drag for aim
            if (Input.GetKeyDown(KeyCode.Space)) { if (mode == Mode.Batting) TrySwing(); else if (phase == Phase.Idle) StartCoroutine(BowlDelivery(true)); }
            if (Input.GetKey(KeyCode.LeftArrow)) aimAngle = Mathf.Clamp(aimAngle - 90f * Time.deltaTime, -70f, 70f);
            if (Input.GetKey(KeyCode.RightArrow)) aimAngle = Mathf.Clamp(aimAngle + 90f * Time.deltaTime, -70f, 70f);
            for (int i = 0; i < 8; i++) if (Input.GetKeyDown(KeyCode.Alpha1 + i)) { shotType = i; deliveryType = i; ui.SetShotSelected(i); ui.SetDeliverySelected(i); }
            if (Input.GetKeyDown(KeyCode.R) && runControlsActive) runRequested = true;
            if (Input.GetKeyDown(KeyCode.C) && runControlsActive) cancelRequested = true;
            if (Input.touchCount > 0)
            {
                var tc = Input.GetTouch(0);
                if (tc.phase == TouchPhase.Moved)
                {
                    if (mode == Mode.Batting) aimAngle = Mathf.Clamp(aimAngle + tc.deltaPosition.x * 0.25f, -70f, 70f);
                    else { bowlAimX = Mathf.Clamp(bowlAimX + tc.deltaPosition.x * 0.01f, -1.1f, 1.1f);
                           bowlAimZ = Mathf.Clamp(bowlAimZ + tc.deltaPosition.y * 0.03f, -1f, 9.4f); }
                }
            }
            else if (Input.GetMouseButton(0) && phase == Phase.Idle && mode == Mode.Bowling)
            {
                bowlAimX = Mathf.Clamp((Input.mousePosition.x / Screen.width - 0.5f) * 2.2f, -1.1f, 1.1f);
                bowlAimZ = Mathf.Clamp((Input.mousePosition.y / Screen.height) * 12f - 1f, -1f, 9.4f);
            }
        }
        void TrySwing()
        {
            if (mode != Mode.Batting || phase != Phase.BallLive || swung) return;
            swung = true; swingAtTime = Time.time;
            StartCoroutine(SwingAnim(striker, shotType, Mathf.Sign(aimAngle == 0 ? -1 : aimAngle)));
        }
        IEnumerator SwingAnim(PlayerRig rig, int shot, float dirSign)
        {
            float t = 0f;
            // v3.0.0 visual-only animation variants (outcomes unchanged):
            // defend a short ball off the back foot; hook a bouncer
            // instead of pulling it.
            int animShot = shot;
            if (delivery != null)
            {
                if (shot == 0 && delivery.BouncePoint.z < 4.2f) animShot = 8;
                else if (shot == 3 && delivery.Type == TestCricket.Gameplay.DeliveryType.Bouncer) animShot = 9;
            }
            Vector3 basePos = rig.transform.position;
            Vector3 foot = PlayerRig.FootworkOffset(animShot);
            // Advancing down the pitch to spin on sweep/loft: stumping risk.
            if (delivery.IsSpin && (shot == 4 || shot == 7)) foot += new Vector3(0, 0, -0.85f);
            while (t < 0.55f)
            {
                t += Time.deltaTime;
                float p = Mathf.Clamp01(t / 0.55f);
                rig.BattingSwing(p, animShot, dirSign);
                float stride = Mathf.Sin(Mathf.Clamp01(p * 1.6f) * Mathf.PI * 0.5f);
                rig.transform.position = basePos + foot * stride;
                yield return null;
            }
        }
        float StrikerCreaseDistance()
        {
            // Popping crease z = 8.84; striker home z = 8.85. Distance the
            // striker has advanced beyond the crease toward the bowler.
            return Mathf.Max(0f, 8.84f - striker.transform.position.z);
        }
        IEnumerator AutoBowlLoop()
        {
            yield return new WaitForSeconds(1.6f);
            while (mode == Mode.Batting && !engine.InningsOver
                   && !(inTestMatch && match != null && match.MatchOver))
            {
                if (phase == Phase.Idle && !breakShowing && !paused && !presentationBusy
                    && cutawayTimer <= 0f)
                    yield return BowlDelivery(userBowling: false);
                yield return null;
            }
        }
        // AI captain declaration check, called between balls when AI bats.
        void CheckAiDeclaration()
        {
            if (inTestMatch && match != null && mode == Mode.Bowling
                && !engine.InningsOver && match.AiShouldDeclare())
            {
                Commentary(SlotTeam(batTeam).name + " declare at " + engine.ScoreText
                    + "! Captain calls them in.");
                DeclareInnings(userDeclared: false);
            }
        }
        int CaptainPickBowler(bool newBall)
        {
            int team = 1 - batTeam;
            int[] pool = BowlingPool(1 - batTeam);
            var ratings = new int[11]; var fat = new float[11];
            var spin = new bool[11]; var pace = new bool[11];
            for (int i = 0; i < 11; i++)
            {
                var pl = SlotTeam(team).players[i];
                ratings[i] = pl.bowling; spin[i] = pl.IsSpinStyle; pace[i] = pl.IsPaceStyle;
                fat[i] = Tactics.Fatigue(spellBalls[team, i], matchBallsBowled[team, i], pl.stamina, pl.IsSpinStyle);
            }
            return Tactics.PickBowler(pool, ratings, fat, spin, pace, lastBowlerIdx,
                newBall, StrikerData.weakness, difficulty);
        }
        /// (Re)build the AI bowling plan for the current striker.
        void RefreshPlan(bool announce)
        {
            var bat = engine.Batters[engine.Striker];
            var plan = Tactics.ChoosePlan(StrikerData.weakness, BowlerData.IsSpinStyle,
                BowlerData.style.ToLowerInvariant().Contains("swing"),
                bat.Balls, bat.Runs, CurrentStadium.SpinMul, CurrentStadium.SwingMul,
                difficulty, rng.NextDouble());
            bool changed = plan != currentPlan || planForStriker != engine.Striker;
            currentPlan = plan; planForStriker = engine.Striker; planBall = 0;
            if (announce && changed && plan != BowlingPlan.None)
                Commentary("Plan: " + Tactics.PlanName(plan) + " to " + StrikerData.name
                    + " (weakness: " + StrikerData.weakness + "). Field: "
                    + Tactics.FieldNames[(int)Tactics.FieldForPlan(plan)] + ".");
            AiChooseField();
        }
        static readonly DeliveryType[] UserDeliveries = {
            DeliveryType.Fast, DeliveryType.Swing, DeliveryType.OffSpin, DeliveryType.LegSpin,
            DeliveryType.Yorker, DeliveryType.Bouncer, DeliveryType.Slower, DeliveryType.ArmBall };
        DeliverySpec PlanDelivery(bool userBowling)
        {
            DeliveryType type; float line, lengthZ, speedMul = 1f;
            deliveryNoBall = false;
            if (userBowling)
            {
                type = UserDeliveries[Mathf.Clamp(deliveryType, 0, 7)];
                // VARIATION button: arm ball for off-spin style, googly otherwise
                if (deliveryType == 7)
                {
                    string st = SlotTeam(1 - batTeam).players[engine.CurrentBowler].style.ToLowerInvariant();
                    type = st.Contains("leg") ? DeliveryType.Googly : DeliveryType.ArmBall;
                }
                float meter = Mathf.Abs(Mathf.Sin(meterT * Mathf.PI));
                float err = (1f - meter) * 0.55f
                    * Tactics.FatigueAccuracyMul(BowlerFatigueNow)
                    * (1.15f - BowlerData.bowling / 200f);
                line = bowlAimX + (float)(rng.NextDouble() - 0.5) * err;
                lengthZ = bowlAimZ + (float)(rng.NextDouble() - 0.5) * err * 3f;
                speedMul = (0.92f + meter * 0.12f)
                    * Tactics.FatigueSpeedMul(BowlerFatigueNow, BowlerData.IsSpinStyle)
                    * (0.94f + BowlerData.bowling / 500f);
                // Front-foot no-ball: overstep risk rises sharply when the
                // accuracy meter is mistimed (Test cricket: penalty + extra
                // ball, NO free hit).
                double nbChance = meter < 0.35f ? 0.45 : meter < 0.6f ? 0.15 : 0.02;
                deliveryNoBall = rng.NextDouble() < nbChance;
                // Delivery character biases length toward its stock zone.
                if (type == DeliveryType.Yorker) lengthZ = Mathf.Lerp(lengthZ, 9.25f, 0.75f);
                if (type == DeliveryType.Bouncer) lengthZ = Mathf.Lerp(lengthZ, 0.4f, 0.75f);
            }
            else
            {
                int bowlerIdx = engine.CurrentBowler;
                string style = SlotTeam(1 - batTeam).players[bowlerIdx].style.ToLowerInvariant();
                bool spin = style.Contains("spin") || style.Contains("orthodox");
                // Phase 4: plan-driven sequences, not random balls.
                if (planForStriker != engine.Striker || engine.BallsThisOver == 0)
                    RefreshPlan(announce: engine.BallsThisOver == 0);
                float planLine = 0f, planLen = 4.2f; bool usePlan = currentPlan != BowlingPlan.None;
                if (usePlan)
                {
                    Tactics.PlanDelivery(currentPlan, planBall, style.Contains("leg"),
                        out type, out planLine, out planLen);
                    planBall++;
                    // Plan must suit bowler type; spin plan needs spin bowler etc.
                    if (spin && !(type == DeliveryType.OffSpin || type == DeliveryType.LegSpin
                        || type == DeliveryType.ArmBall || type == DeliveryType.Googly))
                        type = style.Contains("leg") ? DeliveryType.LegSpin : DeliveryType.OffSpin;
                    if (!spin && (type == DeliveryType.OffSpin || type == DeliveryType.LegSpin
                        || type == DeliveryType.ArmBall || type == DeliveryType.Googly))
                        type = DeliveryType.Fast;
                }
                else
                {
                    double situ = rng.NextDouble();
                    if (spin)
                    {
                        bool leg = style.Contains("leg");
                        if (situ < 0.16) type = leg ? DeliveryType.Googly : DeliveryType.ArmBall;
                        else type = leg ? DeliveryType.LegSpin : DeliveryType.OffSpin;
                    }
                    else if (style.Contains("swing"))
                        type = situ < 0.55 ? DeliveryType.Swing : situ < 0.68 ? DeliveryType.Yorker
                             : situ < 0.78 ? DeliveryType.Slower : DeliveryType.Fast;
                    else
                        type = situ < 0.55 ? DeliveryType.Fast : situ < 0.68 ? DeliveryType.Bouncer
                             : situ < 0.80 ? DeliveryType.Yorker : situ < 0.90 ? DeliveryType.Slower : DeliveryType.Swing;
                    if (!spin && (engine.Batters[engine.Striker].Balls < 3 || engine.Striker >= 8)
                        && rng.NextDouble() < 0.35)
                        type = rng.NextDouble() < 0.5 ? DeliveryType.Yorker : DeliveryType.Bouncer;
                }
                double r = rng.NextDouble();
                lengthZ = usePlan ? planLen + (float)(rng.NextDouble() - 0.5) * 0.7f
                        : r < 0.55 ? 3.2f + (float)rng.NextDouble() * 2.2f
                        : r < 0.75 ? 6.8f + (float)rng.NextDouble() * 1.8f
                        : r < 0.88 ? 0.2f + (float)rng.NextDouble() * 1.8f
                        : 8.9f + (float)rng.NextDouble() * 0.7f;
                if (type == DeliveryType.Yorker) lengthZ = 8.95f + (float)rng.NextDouble() * 0.55f;
                if (type == DeliveryType.Bouncer && !usePlan) lengthZ = -0.2f + (float)rng.NextDouble() * 1.1f;
                float accuracy = (difficulty == 0 ? 0.55f : difficulty == 2 ? 0.34f : 0.42f)
                    * Tactics.FatigueAccuracyMul(BowlerFatigueNow)
                    * (1.15f - BowlerData.bowling / 200f);
                line = usePlan
                    ? planLine + (float)(rng.NextDouble() + rng.NextDouble() - 1.0) * accuracy * 0.7f
                    : (float)(rng.NextDouble() + rng.NextDouble() - 1.0) * accuracy;
                // Left/right match-up: left-arm angle pushes line across RH bat.
                if (style.Contains("left-arm") && !StrikerData.leftHand) line -= 0.08f;
                double wideChance = difficulty == 0 ? 0.07 : difficulty == 2 ? 0.025 : 0.04;
                if (rng.NextDouble() < wideChance) line = (rng.NextDouble() < 0.5 ? -1f : 1f) * (1.0f + (float)rng.NextDouble() * 0.3f);
                double nbChance = (difficulty == 0 ? 0.015 : difficulty == 2 ? 0.04 : 0.025)
                    + BowlerFatigueNow * 0.03;
                deliveryNoBall = rng.NextDouble() < nbChance;
                speedMul = ((difficulty == 0 ? 0.90f : difficulty == 2 ? 1.0f : 0.95f)
                    + (float)rng.NextDouble() * 0.08f)
                    * Tactics.FatigueSpeedMul(BowlerFatigueNow, spin)
                    * (0.94f + BowlerData.bowling / 500f);
            }
            if (nets != null && !userBowling && !inTestMatch)
            {
                // Practice nets drill deliveries override the AI plan.
                switch (nets.Drill)
                {
                    case NetDrill.YorkerChallenge:
                        type = DeliveryType.Yorker; lengthZ = 8.95f + (float)rng.NextDouble() * 0.55f;
                        line = (float)(rng.NextDouble() - 0.5) * 0.5f; break;
                    case NetDrill.SpinTrap:
                        type = rng.NextDouble() < 0.3 ? DeliveryType.Googly : DeliveryType.LegSpin;
                        lengthZ = 4.6f + (float)rng.NextDouble() * 2.2f;
                        line = (float)(rng.NextDouble() - 0.5) * 0.6f; break;
                    case NetDrill.TimingDrill:
                        type = DeliveryType.Fast; lengthZ = 4.2f + (float)rng.NextDouble() * 2.2f;
                        line = (float)(rng.NextDouble() - 0.5) * 0.5f;
                        speedMul = nets.MachineSpeedKph / 138f; break;
                    case NetDrill.BowlingMachine:
                        type = DeliveryType.Fast; lengthZ = 4.8f + (float)rng.NextDouble() * 0.8f;
                        line = (float)(rng.NextDouble() - 0.5) * 0.35f;
                        speedMul = nets.MachineSpeedKph / 135f; break;
                    default: // TargetZones: hittable lengths, pick your gap
                        type = DeliveryType.Fast; lengthZ = 3.6f + (float)rng.NextDouble() * 2.4f;
                        line = (float)(rng.NextDouble() - 0.5) * 0.7f; break;
                }
                deliveryNoBall = false;
            }
            var spec = DeliverySpec.Default(type);
            spec.SpeedKph *= speedMul;
            if (inTestMatch && match != null)
            {
                // AI takes the new ball as soon as it is available.
                if (userBowling == false && GameplayDepth.ShouldTakeNewBall(match.NewBallAvailable,
                        match.BallSwingFactor, BowlerData.IsSpinStyle && match.PitchWear > 0.45f))
                {
                    match.TakeNewBall();
                    Commentary("New ball taken by " + SlotTeam(1 - batTeam).name + "!");
                }
                spec.Swing *= match.BallSwingFactor;
            }
            // v2.2.0 bowling depth: named variation (seam/cutter/swing
            // in-out/slower grip/flight-dip) shaped by pitch, conditions
            // and bowler fatigue. User-chosen delivery type is preserved.
            float overcast01 = weather != null && weather.Kind == WeatherKind.Overcast ? 1f
                : weather != null && weather.Kind == WeatherKind.BadLight ? 0.5f : 0.15f;
            float dew01 = weather != null && weather.Kind == WeatherKind.Dew ? 1f : 0f;
            float wear01 = inTestMatch && match != null ? match.PitchWear : 0.1f;
            var variation = GameplayDepth.VariationFor(type, rng.NextDouble(), BowlerFatigueNow,
                CurrentStadium.SeamMul,
                CurrentStadium.SpinMul * GameplayDepth.SpinConditions(wear01, dew01),
                GameplayDepth.SwingConditions(overcast01, dew01, inTestMatch && match != null ? 1f - match.BallSwingFactor : 0.2f));
            lastVariation = variation.Name;
            spec.SpeedKph *= variation.SpeedMul;
            spec.Swing *= variation.SwingMul;
            spec.Spin *= variation.SpinMul;
            deliverySeam = variation.Seam;
            spec.BouncePoint = new Vector3(line, BallPhysics.Radius, lengthZ);
            deliveryWide = Mathf.Abs(line) > 0.92f;
            engine.PitchMap.Add(new PitchRecord { X = line, Z = lengthZ, Type = spec.Name });
            return spec;
        }
        IEnumerator BowlDelivery(bool userBowling)
        {
            if (engine.InningsOver || presentationBusy) yield break;
            phase = Phase.Runup; swung = false; swingAtTime = -99f;
            delivery = PlanDelivery(userBowling);
            RefreshBallAge(); EquipmentAssets.ResetWickets();
            aimMarker.SetActive(false);
            // bowler run-up
            bowler.transform.position = new Vector3(0.6f, 0, -24f);
            float runT = 0f; float runDur = delivery.IsSpin ? 1.25f : 1.7f;
            while (runT < runDur)
            {
                runT += Time.deltaTime;
                float p = runT / runDur;
                bowler.transform.position = Vector3.Lerp(new Vector3(0.6f, 0, -24f), new Vector3(0.5f, 0, -10.9f), p * p * (3 - 2 * p) * 0.35f + p * 0.65f);
                bowler.transform.rotation = Quaternion.identity;
                bowler.BowlingRunup(Time.deltaTime, delivery.IsSpin, 0.55f + p * 0.65f);
                striker.BattingStance(Time.time); keeper.KeeperCrouch(Time.time);
                keeper.LookTowards(bowler.transform.position);
                foreach (var f in fielders) { f.FieldReady(Time.time); f.LookTowards(striker.transform.position); }
                yield return null;
            }
            // delivery action + release
            float actT = 0f; bool released = false;
            Vector3 release = new Vector3(0.45f, 2.15f, -9.3f);
            float speedMs = delivery.SpeedKph / 3.6f;
            Vector3 vel = BallPhysics.SolveToBounce(release, delivery.BouncePoint, speedMs);
            while (actT < 0.85f)
            {
                actT += Time.deltaTime;
                bowler.BowlingAction(actT / 0.85f, delivery.IsSpin);
                if (!released && actT > 0.42f)
                {
                    released = true;
                    replayPath.Clear();
                    ball.Launch(release, vel, delivery.Swing, delivery.Spin, deliverySeam);
                    SetupBallSpin();
                    ballGo.transform.position = release;
                    ballGo.GetComponent<TrailRenderer>().emitting = true;
                    phase = Phase.BallLive;
                    if (deliveryNoBall)
                    {
                        ui.MessageText.text = "NO BALL!";
                        umpire1.UmpireNoBall();
                        Commentary("No ball! Front foot over the line. Penalty run, extra ball — no free hit in Test cricket.");
                    }
                    StartCoroutine(SimulateDelivery(userBowling));
                }
                yield return null;
            }
        }

        IEnumerator SimulateDelivery(bool userBowling)
        {
            float batZ = 8.55f; bool resolved = false; bool aiSwung = false;
            float aiSwingDelay = 0f;
            if (userBowling)
            {
                // AI batter: timing error grows with delivery quality/pace
                float skill = (StrikerData.batting * 0.75f + StrikerData.form * 0.25f) / 100f;
                float aiErr = (difficulty == 0 ? 0.20f : difficulty == 2 ? 0.11f : 0.16f)
                    * Tactics.MatchupErrorMul(BowlerData.style, StrikerData.leftHand);
                // Weakness bites when the plan targets it.
                if (currentPlan != BowlingPlan.None && difficulty >= 1) aiErr *= 1.18f;
                aiSwingDelay = (float)(rng.NextDouble() + rng.NextDouble() - 1.0) * Mathf.Max(0.03f, aiErr - skill * 0.07f);
            }
            float t = 0f;
            while (!resolved && t < 4f)
            {
                float dt = Mathf.Min(Time.deltaTime, 0.033f); t += dt;
                int steps = 4; float sdt = dt / steps;
                for (int i = 0; i < steps; i++)
                {
                    bool bounced = ball.Step(sdt);
                    if (bounced) { sound.Bounce(); DustPuff(ball.Pos); }
                }
                ballGo.transform.position = ball.Pos;
                SpinBall(dt);
                keeper.Face(ball.Pos);
                // AI swing trigger
                if (userBowling && !aiSwung && ball.Pos.z > batZ - ball.Vel.z * (0.10f + aiSwingDelay))
                {
                    aiSwung = true;
                    // Leave discipline: disciplined batters shoulder arms outside off.
                    float aggression = AiAggression();
                    if (Tactics.ShouldLeave(delivery.BouncePoint.x, delivery.BouncePoint.z,
                        aggression, engine.Striker, rng.NextDouble()))
                    {
                        shotType = 0;
                        if (delivery.BouncePoint.z < 1.3f) striker.DuckSway(0.55f);
                        else striker.Leave(0.55f);
                        yield return null;
                        continue;
                    }
                    swung = true; swingAtTime = Time.time + aiSwingDelay;
                    shotType = ChooseAiShot();
                    aimAngle = AiAimAngle();
                    StartCoroutine(SwingAnim(striker, shotType, Mathf.Sign(aimAngle == 0 ? -1 : aimAngle)));
                }
                if (ball.Pos.z >= batZ)
                {
                    resolved = true;
                    yield return ResolveAtBat(userBowling);
                }
                yield return null;
            }
            if (!resolved) yield return FinishBall(new BallOutcome { Runs = 0, Symbol = "0" }, "Dead ball.");
        }
        float RequiredRate()
        {
            if (!inTestMatch || match == null || match.CurrentIndex != 3 || engine.Target <= 0) return 0f;
            int need = engine.Target - engine.Score;
            int ballsLeft = match.TotalOversCap * 6 - match.TotalBalls;
            if (match.OversPerInnings > 0)
                ballsLeft = Mathf.Min(ballsLeft, match.OversPerInnings * 6 - engine.LegalBalls);
            return ballsLeft > 0 ? need * 6f / ballsLeft : 99f;
        }
        float AiAggression()
        {
            int oversLeft = inTestMatch && match != null
                ? match.TotalOversCap - match.TotalBalls / 6 : 20;
            bool lastSession = inTestMatch && match != null && match.Session == 2;
            float a = Tactics.BattingAggression(
                inTestMatch && match != null ? match.CurrentIndex : 0,
                engine.Wickets, engine.Striker, engine.Batters[engine.Striker].Balls,
                RequiredRate(), inTestMatch && match != null ? match.BattingLead : 0,
                oversLeft, inTestMatch && match != null ? match.PitchWear : 0f, lastSession);
            if (difficulty == 0) a *= 0.8f; else if (difficulty == 2) a = Mathf.Clamp01(a * 1.12f);
            // v2.2.0: situation intent (chase/set/tail/stumps/wear) blended in.
            float intent = GameplayDepth.AiIntent(engine.Wickets, RequiredRate(),
                lastSession ? 24 : 180, engine.Batters[engine.Striker].Balls >= 40,
                engine.Striker >= 8, inTestMatch && match != null ? match.PitchWear : 0f);
            return Mathf.Clamp01(a * 0.65f + intent * 0.35f);
        }
        int ChooseAiShot()
        {
            float len = delivery.BouncePoint.z; float line = delivery.BouncePoint.x;
            double r = rng.NextDouble();
            float agg = AiAggression();
            if (agg > 0.72f && r < 0.38) return delivery.IsSpin && len > 4.5f ? 4 : 7; // slog / sweep
            if (agg < 0.30f && r < 0.55) return 0; // stonewall
            if (RequiredRate() > 7f && r < 0.35) return 7; // chase is on: go aerial
            if (delivery.IsSpin && len > 5.5f && line > 0.1f) return r < 0.45 ? 4 : 6;      // sweep / on-drive spin
            if (len > 7.5f) return r < 0.6 ? 1 : r < 0.85 ? 6 : 7;                          // drive / on-drive / loft full
            if (len > 6.5f) return r < 0.7 ? 1 : 7;
            if (len < 1.2f) return r < 0.65 ? 3 : 2;                                        // pull/hook bouncer
            if (len < 2.6f) return line < -0.15f ? (r < 0.55 ? 2 : 5) : 3;                  // cut / late cut / pull
            return r < 0.5 ? 0 : r < 0.8 ? 1 : 6;
        }
        float AiAimAngle()
        {
            float[] gaps = { -42f, -24f, -8f, 14f, 34f, 52f };
            return gaps[rng.Next(gaps.Length)] + (float)(rng.NextDouble() - 0.5) * 14f;
        }
        float ShotSuitability(int shot, float len, float line)
        {
            switch (shot)
            {
                case 0: return 0.95f;                                            // defend
                case 1: return len > 6f ? 1f : len > 3.5f ? 0.75f : 0.42f;       // drive needs full
                case 2: return len < 3f && line < 0.1f ? 1f : len < 5f ? 0.6f : 0.38f; // cut short+wide
                case 3: return len < 2.4f ? 1f : len < 4f ? 0.62f : 0.35f;       // pull/hook short
                case 4: return delivery.IsSpin && len > 4f ? 1f : len > 5.5f ? 0.7f : 0.45f; // sweep spin/full
                case 5: return len < 3.5f && line < -0.05f ? 0.95f : 0.5f;       // late cut
                case 6: return len > 5.5f && line > -0.2f ? 1f : len > 3.5f ? 0.72f : 0.45f; // on-drive
                case 7: return len > 5f ? 0.92f : len > 3f ? 0.7f : 0.5f;        // loft
                default: return 0.8f;
            }
        }
        IEnumerator DrsLbwFlow(bool givenOut, float pitchingX, float impactX, float impactY,
            float stumpX, float stumpY, bool shotOffered, System.Action<bool> setOut)
        {
            int reviewTeam = givenOut ? batTeam : 1 - batTeam;
            if (!reviews.CanReview(reviewTeam)) yield break;
            float close = DrsEngine.LbwCloseness(stumpX, stumpY);
            bool take = false;
            if (reviewTeam == 0)
            {
                drsChoice = 0;
                ui.ShowDrsOffer("LBW " + (givenOut ? "GIVEN OUT" : "NOT OUT") + " — REVIEW?",
                    SlotTeam(batTeam).players[engine.Striker].name + " trapped in front.\n"
                    + "Reviews left: " + reviews.Text(0) + "  •  Ball-tracking will show pitching / impact / wickets.\n"
                    + "Umpire's call keeps the on-field decision and your review.");
                float wait = 0f;
                while (drsChoice == 0 && wait < 9f)
                {
                    wait += Time.deltaTime;
                    ui.SetDrsCountdown("Decide in " + Mathf.CeilToInt(9f - wait) + "s");
                    if (DrsAutoReview && wait > 0.6f) drsChoice = 1;
                    yield return null;
                }
                take = drsChoice == 1;
                ui.HideDrs();
            }
            else
            {
                bool late = engine.Wickets >= 7 || (match != null && match.InningsNumber >= 4);
                take = DrsEngine.AiShouldReview(close, reviews.Remaining(reviewTeam), engine.Wickets, late);
                if (take) { ui.MessageText.text = SlotTeam(reviewTeam).shortName + " REVIEW (T)"; yield return new WaitForSeconds(0.9f); }
            }
            if (!take) { Debug.Log("TC_DRS no-review team=" + reviewTeam + " givenOut=" + givenOut); yield break; }
            var r = DrsEngine.ReviewLbw(pitchingX, impactX, impactY, stumpX, stumpY, shotOffered, givenOut);
            reviews.Use(reviewTeam, r.ReviewRetained);
            string verdict = r.Verdict == DrsVerdict.UmpiresCall ? "UMPIRE'S CALL — " + (givenOut ? "OUT" : "NOT OUT")
                : r.FinalOut ? "OUT — hitting the stumps" : "NOT OUT — missing / outside the line";
            ui.ShowDrsReplay("DRS • BALL TRACKING", r.Summary
                + "\nReviews now: " + SlotTeam(0).shortName + " " + reviews.Text(0)
                + " / " + SlotTeam(1).shortName + " " + reviews.Text(1)
                + (r.ReviewRetained ? "  (review retained)" : "  (review lost)"),
                verdict, r.FinalOut ? new Color(0.95f, 0.35f, 0.30f) : new Color(0.35f, 0.90f, 0.45f),
                new[] { r.PitchingText, r.ImpactText, r.WicketsText },
                new[] { DrsRowColour(r.PitchingText), DrsRowColour(r.ImpactText), DrsRowColour(r.WicketsText) },
                null);
            StadiumBuilder.SetScreenText("DRS REVIEW", verdict);
            Commentary("DRS: " + r.Summary + " " + verdict + ".");
            Debug.Log("TC_DRS lbw verdict=" + r.Verdict + " finalOut=" + r.FinalOut
                + " retained=" + r.ReviewRetained + " team=" + reviewTeam
                + " left0=" + reviews.Remaining(0) + " left1=" + reviews.Remaining(1));
            yield return new WaitForSeconds(3.4f);
            ui.HideDrs();
            setOut(r.FinalOut);
        }
        static Color DrsRowColour(string t)
        {
            string u = (t ?? "").ToUpperInvariant();
            if (u.Contains("OUTSIDE") || u.Contains("MISSING") || u.Contains("OVER")) return new Color(0.35f, 0.90f, 0.45f);
            if (u.Contains("UMPIRE")) return new Color(0.98f, 0.75f, 0.25f);
            return new Color(0.95f, 0.35f, 0.30f);
        }
        IEnumerator DrsEdgeFlow(System.Action<bool> setOut)
        {
            int reviewTeam = batTeam; // caught behind given: batting side reviews
            if (!inTestMatch || !reviews.CanReview(reviewTeam)) { setOut(true); yield break; }
            double roll = rng.NextDouble();
            float spike = roll < 0.72 ? 0.78f + (float)rng.NextDouble() * 0.2f
                : roll < 0.87 ? 0.08f + (float)rng.NextDouble() * 0.12f
                : 0.34f + (float)rng.NextDouble() * 0.16f;
            bool take = false;
            if (reviewTeam == 0)
            {
                drsChoice = 0;
                ui.ShowDrsOffer("CAUGHT BEHIND — REVIEW?",
                    SlotTeam(batTeam).players[engine.Striker].name + " given out caught behind.\n"
                    + "Reviews left: " + reviews.Text(0) + "  •  Ultra-edge will check for a spike as the ball passes the bat.");
                float wait = 0f;
                while (drsChoice == 0 && wait < 9f)
                {
                    wait += Time.deltaTime;
                    ui.SetDrsCountdown("Decide in " + Mathf.CeilToInt(9f - wait) + "s");
                    if (DrsAutoReview && wait > 0.6f) drsChoice = 1;
                    yield return null;
                }
                take = drsChoice == 1;
                ui.HideDrs();
            }
            else
            {
                take = DrsEngine.AiShouldReview(0.65f, reviews.Remaining(reviewTeam), engine.Wickets,
                    match != null && match.InningsNumber >= 4);
                if (take) { ui.MessageText.text = SlotTeam(reviewTeam).shortName + " REVIEW (T)"; yield return new WaitForSeconds(0.9f); }
            }
            if (!take) { setOut(true); yield break; }
            var r = DrsEngine.ReviewEdge(spike, true);
            reviews.Use(reviewTeam, r.ReviewRetained);
            string verdict = r.Verdict == DrsVerdict.UmpiresCall ? "UMPIRE'S CALL — OUT"
                : r.FinalOut ? "OUT — clear edge" : "NOT OUT — no edge";
            ui.ShowDrsReplay("DRS • ULTRA-EDGE", r.Summary
                + "\nReviews now: " + SlotTeam(0).shortName + " " + reviews.Text(0)
                + " / " + SlotTeam(1).shortName + " " + reviews.Text(1)
                + (r.ReviewRetained ? "  (review retained)" : "  (review lost)"),
                verdict, r.FinalOut ? new Color(0.95f, 0.35f, 0.30f) : new Color(0.35f, 0.90f, 0.45f),
                null, null, SnickoWave(spike));
            StadiumBuilder.SetScreenText("DRS REVIEW", verdict);
            Commentary("DRS ultra-edge: " + r.Summary + " " + verdict + ".");
            Debug.Log("TC_DRS edge spike=" + spike.ToString("0.00") + " verdict=" + r.Verdict
                + " finalOut=" + r.FinalOut + " retained=" + r.ReviewRetained);
            yield return new WaitForSeconds(3.4f);
            ui.HideDrs();
            setOut(r.FinalOut);
        }
        static float[] SnickoWave(float spike)
        {
            var w = new float[28];
            for (int i = 0; i < w.Length; i++)
            {
                float d = Mathf.Abs(i - 14f);
                w[i] = Mathf.Clamp01(0.06f + spike * Mathf.Exp(-d * d / 3.5f)
                    + 0.04f * Mathf.Sin(i * 2.7f));
            }
            return w;
        }
        public string DrsSummary => "reviews0=" + reviews.Remaining(0) + " reviews1=" + reviews.Remaining(1);
        /// Screenshot staging: DRS ball-tracking replay on screen.
        public void DebugSetupDrsScreenshot()
        {
            var r = DrsEngine.ReviewLbw(0.02f, 0.05f, 0.42f, 0.13f, 0.55f, true, true);
            ui.ShowDrsReplay("DRS • BALL TRACKING", r.Summary
                + "\nReviews: " + SlotTeam(0).shortName + " " + reviews.Text(0)
                + " / " + SlotTeam(1).shortName + " " + reviews.Text(1) + "  (review retained)",
                "UMPIRE'S CALL — OUT", new Color(0.98f, 0.75f, 0.25f),
                new[] { r.PitchingText, r.ImpactText, r.WicketsText },
                new[] { DrsRowColour(r.PitchingText), DrsRowColour(r.ImpactText), DrsRowColour(r.WicketsText) },
                null);
            Debug.Log("TC_DRS screenshot verdict=" + r.Verdict);
        }
        IEnumerator AppealSequence(bool givenOut, string headline, string msg,
            Dismissal how, ExtraType extra,
            float pitchingX = float.NaN, float impactX = 0f, float impactY = 0.4f,
            float stumpX = 0f, float stumpY = 0.4f, bool shotOffered = false)
        {
            phase = Phase.BallDead;
            ui.MessageText.text = "HOWZAT?!"; sound.Appeal(); sound.Pad(); sound.CrowdReact(0.4f);
            float t = 0f;
            while (t < 1.1f)
            {
                t += Time.deltaTime;
                bowler.Appeal(Time.time); keeper.Appeal(Time.time);
                if (fielders.Count > 1) { fielders[0].Appeal(Time.time); fielders[1].Appeal(Time.time); }
                yield return null;
            }
            // v0.11.0 DRS: marginal LBWs can be given the other way by the
            // on-field umpire; either side may review (2 per innings).
            if (how == Dismissal.LBW && extra == ExtraType.None && inTestMatch)
            {
                float close = DrsEngine.LbwCloseness(stumpX, stumpY);
                if (close > 0.55f && rng.NextDouble() < 0.35) givenOut = !givenOut;
                yield return DrsLbwFlow(givenOut, pitchingX, impactX, impactY, stumpX, stumpY, shotOffered,
                    r => { givenOut = r; });
                if (givenOut) msg = "OUT! LBW — the decision stands after review.";
                else if (msg.StartsWith("OUT")) msg = "Not out — DRS overturns it / umpire's call saves him.";
            }
            if (givenOut)
            {
                umpire1.UmpireOut();
                yield return new WaitForSeconds(0.7f);
                yield return WicketSequence(how, msg, 0, false, extra);
            }
            else
            {
                umpire1.UmpireNotOut(Time.time);
                ui.MessageText.text = "NOT OUT";
                yield return new WaitForSeconds(0.8f);
                ui.MessageText.text = "";
                yield return KeeperTake(new BallOutcome { Extra = extra, Runs = 0,
                    Symbol = extra == ExtraType.NoBall ? "nb" : extra == ExtraType.Wide ? "wd" : "0" }, msg);
            }
        }
        IEnumerator ResolveAtBat(bool userBowling)
        {
            float dtStumps = ball.Vel.z > 1f ? (10.06f - ball.Pos.z) / ball.Vel.z : 0.1f;
            float xAtStumps = ball.Pos.x + ball.Vel.x * dtStumps;
            float yAtStumps = ball.Pos.y + ball.Vel.y * dtStumps - 4.9f * dtStumps * dtStumps;
            bool hitsStumps = Mathf.Abs(xAtStumps) < 0.20f && yAtStumps > 0f && yAtStumps < 0.74f;
            bool wide = (Mathf.Abs(xAtStumps) > 0.95f && shotType == 0) || (deliveryWide && !swung);
            ExtraType extra = deliveryNoBall ? ExtraType.NoBall : wide ? ExtraType.Wide : ExtraType.None;
            string nbPrefix = deliveryNoBall ? "No ball, so no dismissal. " : "";

            // Pad impact? Ball in line with the stumps at bat plane, below pad top.
            bool padImpact = Mathf.Abs(ball.Pos.x) < 0.42f && ball.Pos.y < 0.85f && !wide;
            var lbw = DecisionEngine.Lbw(
                ball.HasBounced ? delivery.BouncePoint.x : float.NaN,
                ball.Pos.x, ball.Pos.y, xAtStumps, yAtStumps, swung);

            if (!swung)
            {
                if (delivery.BouncePoint.z < 1.3f && ball.Pos.y > 1.15f) striker.DuckSway(0.6f);
                else if (wide) striker.Leave(0.6f);
                if (hitsStumps && DecisionEngine.DismissalPossible(Dismissal.Bowled, extra))
                {
                    ball.Pos = new Vector3(xAtStumps, Mathf.Max(0.1f, yAtStumps), 10.06f); ballGo.transform.position = ball.Pos;
                    sound.Stumps(); StadiumBuilder.FlashWicket(1f);
                    yield return WicketSequence(Dismissal.Bowled, "BOWLED HIM! The stumps are shattered.");
                }
                else if (padImpact && Mathf.Abs(xAtStumps) < 0.45f)
                {
                    // LBW appeal: pad in front, no shot offered.
                    ball.Launch(ball.Pos, new Vector3(ball.Vel.x * 0.2f, 0.6f, 2.5f), 0, 0);
                    bool outGiven = lbw.Out && DecisionEngine.DismissalPossible(Dismissal.LBW, extra);
                    yield return AppealSequence(outGiven, "LBW",
                        outGiven ? "OUT! LBW — no shot offered and it was hitting the stumps."
                                 : nbPrefix + "Not out — " + lbw.Reason.ToLowerInvariant() + ".",
                        Dismissal.LBW, extra,
                        ball.HasBounced ? delivery.BouncePoint.x : float.NaN,
                        ball.Pos.x, ball.Pos.y, xAtStumps, yAtStumps, false);
                }
                else if (wide && !deliveryNoBall)
                {
                    yield return KeeperTake(new BallOutcome { Extra = ExtraType.Wide, Runs = 0, Symbol = "wd" },
                        "Wide ball, called by the umpire.", checkStumping: true);
                }
                else
                {
                    yield return KeeperTake(new BallOutcome { Extra = extra, Runs = 0,
                        Symbol = deliveryNoBall ? "nb" : "0" },
                        nbPrefix + (Mathf.Abs(xAtStumps) < 0.45f ? "Beaten! Through to the keeper." : GameplayDepth.LeaveSafety(xAtStumps, yAtStumps) > 0.8f ? "Left alone — good judgement, no run." : "Left alone, and that was close to off stump!"),
                        checkStumping: true);
                }
                yield break;
            }
            float signedErr = swingAtTime - (Time.time - 0.10f);
            float effWindow = GameplayDepth.EffectiveWindow(TimingWindow, batterConfidence,
                StrikerData.stamina, engine.Batters[engine.Striker].Balls);
            var timing = GameplayDepth.GradeTiming(signedErr, effWindow);
            lastTimingLabel = timing.Label;
            float q = timing.Quality;
            q *= 0.92f + StrikerData.form / 625f; // form matters a little
            q /= Tactics.MatchupErrorMul(BowlerData.style, StrikerData.leftHand);
            if (mode == Mode.Batting && currentPlan != BowlingPlan.None && difficulty == 2) q *= 0.94f;
            float len = delivery.BouncePoint.z;
            q *= ShotSuitability(shotType, len, delivery.BouncePoint.x);
            q *= GameplayDepth.FootworkFactor(shotType, len, delivery.IsSpin);
            q *= GameplayDepth.ContactGeometry(shotType, delivery.BouncePoint.x, ball.Pos.y);
            double roll = rng.NextDouble();

            if (q < 0.22f && shotType != 0 && roll < 0.55)
            {
                if (hitsStumps && roll < 0.25 && DecisionEngine.DismissalPossible(Dismissal.Bowled, extra))
                {
                    sound.Stumps(); StadiumBuilder.FlashWicket(1f);
                    yield return WicketSequence(Dismissal.Bowled, "Chopped on! Bowled.");
                }
                else if (padImpact && roll >= 0.25)
                {
                    // Beaten, pad first: LBW appeal with shot offered.
                    bool outGiven = lbw.Out && DecisionEngine.DismissalPossible(Dismissal.LBW, extra);
                    yield return AppealSequence(outGiven, "LBW",
                        outGiven ? "OUT! LBW — trapped in front, hitting the stumps."
                                 : nbPrefix + "Not out — " + lbw.Reason.ToLowerInvariant() + ".",
                        Dismissal.LBW, extra,
                        ball.HasBounced ? delivery.BouncePoint.x : float.NaN,
                        ball.Pos.x, ball.Pos.y, xAtStumps, yAtStumps, true);
                }
                else
                {
                    sound.Edge(); sound.Gasp();
                    ball.Launch(ball.Pos, new Vector3((aimAngle < 0 ? -1f : 1f) * 3.5f, 2.2f, 9f), 0, 0);
                    yield return EdgeSequence(extra);
                }
                yield break;
            }
            if (q < 0.15f)
            {
                if (hitsStumps && DecisionEngine.DismissalPossible(Dismissal.Bowled, extra))
                { sound.Stumps(); StadiumBuilder.FlashWicket(1f); yield return WicketSequence(Dismissal.Bowled, "Too late on it — bowled!"); }
                else if (padImpact)
                {
                    bool outGiven = lbw.Out && DecisionEngine.DismissalPossible(Dismissal.LBW, extra);
                    yield return AppealSequence(outGiven, "LBW",
                        outGiven ? "OUT! LBW — plumb in front."
                                 : nbPrefix + "Not out — " + lbw.Reason.ToLowerInvariant() + ".",
                        Dismissal.LBW, extra,
                        ball.HasBounced ? delivery.BouncePoint.x : float.NaN,
                        ball.Pos.x, ball.Pos.y, xAtStumps, yAtStumps, true);
                }
                else yield return KeeperTake(new BallOutcome { Extra = extra, Runs = 0,
                        Symbol = deliveryNoBall ? "nb" : wide ? "wd" : "0" },
                    nbPrefix + "Swing and a miss!", checkStumping: true);
                yield break;
            }
            // Contact!
            sound.Bat(0.4f + q * 0.6f);
            float angle = aimAngle;
            // Shot identity shapes direction when the player has not dragged far.
            float shotBase = shotType == 2 ? -58f : shotType == 5 ? -72f : shotType == 3 ? 58f
                : shotType == 4 ? 64f : shotType == 6 ? 26f : shotType == 1 ? -16f : 0f;
            angle = Mathf.Lerp(shotBase, aimAngle, 0.55f);
            if (shotType == 0) angle = aimAngle * 0.4f;
            float speed = shotType == 0 ? 5f + 5f * q : 13f + 19f * q;
            float elev = shotType == 7 ? 30f + 10f * q
                : shotType == 3 ? 10f + 16f * q * (float)rng.NextDouble()      // pull/hook can fly
                : shotType == 4 ? 6f + 12f * q * (float)rng.NextDouble()       // sweep
                : shotType == 0 ? 2f : 3f + 8f * q * (float)rng.NextDouble();
            float aRad = angle * Mathf.Deg2Rad, eRad = elev * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Sin(aRad) * Mathf.Cos(eRad), Mathf.Sin(eRad), -Mathf.Cos(aRad) * Mathf.Cos(eRad));
            ball.Launch(ball.Pos, dir * speed, 0f, 0f);
            lastShotAngle = angle; recordShot = true;
            if (mode == Mode.Batting)
            {
                ui.MessageText.text = timing.Label;
                FeedOnly("Timing: " + timing.Label + " (" + (signedErr * 1000f).ToString("0") + "ms)"
                    + (shotType == 7 ? "  Loft risk " + Mathf.RoundToInt(GameplayDepth.LoftCatchRisk(q, elev, fieldPresetIdx == (int)FieldPreset.Boundary) * 100) + "%" : ""));
            }
            yield return FieldingSequence(q, elev, extra);
        }
        IEnumerator EdgeSequence(ExtraType extra = ExtraType.None)
        {
            phase = Phase.BallDead;
            // Edge carry: pace carries to keeper/slip, spin edges drop shorter.
            float carry = delivery.IsSpin ? 0.55f : 0.85f;
            bool toSlip = rng.NextDouble() < 0.38;
            int keeperRating = SlotTeam(1 - batTeam).players[KeeperPos(1 - batTeam)].fielding;
            bool caught = DecisionEngine.DismissalPossible(Dismissal.Caught, extra)
                && rng.NextDouble() < GameplayDepth.EdgeChance(0.35f, delivery.SpeedKph, delivery.IsSpin, keeperRating)
                    * (0.75f + carry * 0.35f);
            Vector3 target = toSlip ? new Vector3(-1.7f, 0.9f, 12.7f) : new Vector3(-0.7f, 1.0f, 12.4f);
            float t = 0f;
            while (t < 0.8f)
            {
                t += Time.deltaTime;
                ball.Step(Time.deltaTime); ballGo.transform.position = ball.Pos; SpinBall(Time.deltaTime);
                if (Mathf.Abs(target.x) > 1.15f) keeper.KeeperDive(Mathf.Sign(target.x), t / 0.8f);
                else keeper.KeeperTake(Mathf.Sign(target.x));
                keeper.MoveTowards(new Vector3(target.x * 0.7f, 0, 12.2f), Time.deltaTime, 3.5f);
                if (fielders.Count > 0)
                {
                    if (toSlip) { fielders[0].SlipCatch(t / 0.8f); fielders[0].MoveTowards(new Vector3(target.x, 0, target.z), Time.deltaTime, 2.5f); }
                    else fielders[0].FieldReady(Time.time);
                }
                yield return null;
            }
            if (caught)
            {
                bool stillOut = true;
                yield return DrsEdgeFlow(r => stillOut = r);
                if (!stillOut)
                {
                    umpire1.UmpireNotOut(Time.time);
                    ui.MessageText.text = "NOT OUT";
                    yield return new WaitForSeconds(0.8f);
                    ui.MessageText.text = "";
                    yield return FinishBall(new BallOutcome { Extra = extra, Runs = 0,
                        Symbol = extra == ExtraType.NoBall ? "nb" : "0" },
                        "DRS overturns it — no edge. The batter survives!");
                    yield break;
                }
                sound.Cheer();
                yield return WicketSequence(Dismissal.Caught,
                    toSlip ? "Edged... and first slip dives to take it!" : "Edged and taken! The keeper pouches it.",
                    0, false, extra, toSlip ? 7 : 5);
            }
            else if (extra == ExtraType.NoBall)
            {
                yield return FinishBall(new BallOutcome { Extra = ExtraType.NoBall, Runs = 1, Symbol = "nb+1" },
                    "Edged away, but it was a no-ball — no dismissal, runs count.");
            }
            else
            {
                // Dropped / past the cordon: races to third man, manual runs live.
                ball.Launch(ball.Pos, new Vector3(-9f, 0.5f, 13f), 0, 0);
                lastShotAngle = -125f; recordShot = true;
                yield return FieldingSequence(0.45f, 4f, extra);
            }
        }
        IEnumerator KeeperTake(BallOutcome outcome, string msg, bool checkStumping = false)
        {
            phase = Phase.BallDead; sound.KeeperTake();
            float t = 0f;
            while (t < 0.7f && ball.Pos.z < 12.6f)
            {
                t += Time.deltaTime;
                ball.Step(Time.deltaTime); ballGo.transform.position = ball.Pos; SpinBall(Time.deltaTime);
                if (Mathf.Abs(ball.Pos.x) > 1.05f) keeper.KeeperDive(Mathf.Sign(ball.Pos.x), t / 0.7f);
                else keeper.KeeperTake(Mathf.Sign(ball.Pos.x));
                keeper.MoveTowards(new Vector3(Mathf.Clamp(ball.Pos.x, -1.4f, 1.4f), 0, 12.3f), Time.deltaTime, 4f);
                yield return null;
            }
            // Stumping: striker advanced (sweep/loft vs spin) or dragged out
            // of the crease and the keeper whips the bails off. Legal off a
            // wide, never off a no-ball.
            if (checkStumping && delivery.IsSpin)
            {
                float beyond = StrikerCreaseDistance();
                // AI batter occasionally overbalances vs spin.
                if (mode == Mode.Bowling && beyond < 0.1f && rng.NextDouble() < 0.10f) beyond = 0.55f;
                if (DecisionEngine.Stumped(beyond, deliveryNoBall)
                    && DecisionEngine.DismissalPossible(Dismissal.Stumped, outcome.Extra))
                {
                    ui.MessageText.text = "STUMPED!";
                    keeper.MoveTowards(new Vector3(0, 0, 10.4f), 0.35f, 6f);
                    keeper.ThrowAction(0.7f);
                    sound.Stumps(); StadiumBuilder.FlashWicket(1f); sound.Roar();
                    yield return new WaitForSeconds(0.8f);
                    yield return WicketSequence(Dismissal.Stumped,
                        "STUMPED! Beaten in the flight and the keeper whips the bails off.",
                        0, false, outcome.Extra == ExtraType.Wide ? ExtraType.Wide : ExtraType.None, 5);
                    yield break;
                }
                if (beyond > 0.3f && deliveryNoBall)
                    msg += " Keeper breaks the stumps, but it is a no-ball — not out.";
            }
            yield return FinishBall(outcome, msg);
        }
        // ---- Manual running (Phase 2) ----
        // Batting: RUN starts a run, CANCEL sends batters back before halfway.
        // No auto-run. Bowling practice: AI decides. A throw to the stumps
        // while a run is in progress can produce a run-out (direct hit or
        // keeper/bowler collection, per DecisionEngine.RunOut).
        void BeginRunAttempt()
        {
            runInProgress = true; runReturning = false; runProgress = 0f;
            bool strikerToFar = completedRuns % 2 == 0;
            runStrikerFrom = striker.transform.position; runNonFrom = nonStriker.transform.position;
            runStrikerTo = strikerToFar ? new Vector3(1.7f, 0, -8.4f) : new Vector3(0.55f, 0, 8.85f);
            runNonTo = strikerToFar ? new Vector3(0.55f, 0, 8.85f) : new Vector3(1.7f, 0, -8.4f);
        }
        /// Advance the run; returns true when the run completes.
        bool UpdateRunning(float dt)
        {
            if (!runInProgress) return false;
            float speed = 1f / 1.55f; // full pitch length run
            runProgress += (runReturning ? -speed : speed) * dt;
            if (runReturning && runProgress <= 0f)
            {
                runProgress = 0f; runInProgress = false; runReturning = false;
                striker.transform.position = runStrikerFrom; nonStriker.transform.position = runNonFrom;
                return false;
            }
            float pr = Mathf.Clamp01(runProgress);
            striker.MoveTowards(Vector3.Lerp(runStrikerFrom, runStrikerTo, pr), dt, 9f);
            nonStriker.MoveTowards(Vector3.Lerp(runNonFrom, runNonTo, pr), dt, 9f);
            float lean = pr > 0.86f ? (pr - 0.86f) / 0.14f : pr < 0.14f ? -(0.14f - pr) / 0.14f : 0f;
            striker.RunBetweenWickets(dt, lean);
            nonStriker.RunBetweenWickets(dt, -lean);
            if (runProgress >= 1f)
            {
                runInProgress = false; completedRuns++;
                return true;
            }
            return false;
        }
        IEnumerator FieldingSequence(float quality, float elevation, ExtraType extra = ExtraType.None)
        {
            phase = Phase.BallDead;
            bool wasAirborne = elevation > 12f;
            completedRuns = 0; runInProgress = false; runReturning = false;
            runRequested = false; cancelRequested = false;
            bool userBatting = mode == Mode.Batting;
            runControlsActive = userBatting;
            if (userBatting) ui.ShowRunControls(true, "Ball in play — tap RUN to run!");
            float t = 0f; bool boundary = false, caught = false, stopped = false;
            bool divingStopDone = false;
            PlayerRig chaser = NearestFielder(ball.Pos);
            while (t < 8f && !boundary && !caught && !stopped)
            {
                float dt = Mathf.Min(Time.deltaTime, 0.033f); t += dt;
                for (int i = 0; i < 4; i++) if (ball.Step(dt / 4f)) sound.Bounce();
                ballGo.transform.position = ball.Pos; SpinBall(dt);
                float ellipse = (ball.Pos.x * ball.Pos.x) / (StadiumBuilder.BoundaryX * StadiumBuilder.BoundaryX)
                              + (ball.Pos.z * ball.Pos.z) / (StadiumBuilder.BoundaryZ * StadiumBuilder.BoundaryZ);
                if (ellipse >= 1f) { boundary = true; break; }
                // Boundary save: fielder near the rope dives to cut it off.
                if (ellipse > 0.82f && !divingStopDone && ball.Pos.y < 1.2f)
                {
                    PlayerRig near = NearestFielder(ball.Pos);
                    if (Vector3.Distance(near.transform.position, ball.Pos) < 4.5f
                        && rng.NextDouble() < GameplayDepth.CatchChance(FielderRatingOf(near), 0.75f, true) * (difficulty == 0 ? 0.7f : 1f))
                    {
                        divingStopDone = true;
                        near.DiveCatch(0.7f, Mathf.Sign(ball.Pos.x - near.transform.position.x));
                        ball.Vel = new Vector3(-ball.Vel.x * 0.25f, 1.2f, -ball.Vel.z * 0.25f);
                        Commentary("Diving stop on the rope! Saved the boundary.");
                    }
                }
                chaser = NearestFielder(ball.Pos);
                Vector3 intercept = ball.Pos + ball.Vel * 0.35f; intercept.y = 0;
                float dChase = Vector3.Distance(chaser.transform.position, new Vector3(ball.Pos.x, 0, ball.Pos.z));
                if (ball.Pos.y > 1.6f && wasAirborne && dChase < 1.6f && ball.Vel.y < 0f)
                {
                    chaser.DiveCatch(0.6f, Mathf.Sign(ball.Pos.x - chaser.transform.position.x));
                    caught = DecisionEngine.DismissalPossible(Dismissal.Caught, extra)
                        && rng.NextDouble() < GameplayDepth.CatchChance(FielderRatingOf(chaser), 0.55f, true);
                    if (caught) break;
                }
                if (dChase > 0.85f) chaser.MoveTowards(intercept, dt, 7.2f);
                else if (ball.Pos.y < 1.1f)
                {
                    if (wasAirborne && !ball.HasBounced && ball.Pos.y > 0.5f
                        && DecisionEngine.DismissalPossible(Dismissal.Caught, extra)
                        && rng.NextDouble() < GameplayDepth.CatchChance(FielderRatingOf(chaser), 0.3f, false)) { caught = true; break; }
                    stopped = true; chaser.FieldPickup(0.65f);
                }
                foreach (var f in fielders) if (f != chaser) f.Face(ball.Pos);
                // Running decisions while the ball travels.
                HandleRunInput(userBatting, dChase, t);
                UpdateRunning(dt);
                if (!ball.Active) stopped = true;
                yield return null;
            }
            if (caught)
            {
                runControlsActive = false; ui.ShowRunControls(false, "");
                sound.Cheer();
                yield return WicketSequence(Dismissal.Caught, "In the air... and caught! Brilliant fielding.",
                    0, false, extra, FielderIndexOf(chaser));
                yield break;
            }
            if (boundary)
            {
                runControlsActive = false; ui.ShowRunControls(false, "");
                bool six = !ball.HasBounced;
                if (six) { sound.Roar(); sound.Chant(); } else sound.Cheer();
                sound.CrowdReact(0.6f);
                ui.MessageText.text = six ? "SIX!" : "FOUR!"; CamCelebrationShot();
                lastShotRuns = six ? 6 : 4; lastShotBoundary = true;
                yield return FinishBall(new BallOutcome { Runs = six ? 6 : 4, Extra = extra,
                    BoundaryFour = !six, BoundarySix = six,
                    Symbol = (extra == ExtraType.NoBall ? "nb+" : "") + (six ? "6" : "4") },
                    six ? "Launched over the rope! Maximum!" : "Timed beautifully, races to the boundary!");
                yield break;
            }
            // Throw return: fielder throws to the end the striker is running
            // toward (or keeper's end if no run). Run-outs live here.
            Vector3 throwFrom = chaser != null ? chaser.transform.position : ball.Pos;
            bool strikerToFar = completedRuns % 2 == 0;
            Vector3 targetEnd = new Vector3(0f, 0.55f, strikerToFar ? -10.06f : 10.06f);
            if (!runInProgress && completedRuns == 0) targetEnd = new Vector3(0f, 0.55f, 10.06f);
            float throwDist = Vector3.Distance(throwFrom, targetEnd);
            float throwTime = Mathf.Max(0.45f, throwDist / 23f);
            bool directHit = rng.NextDouble() < Mathf.Clamp(
                GameplayDepth.DirectHitChance(chaser != null ? FielderRatingOf(chaser) : 70, throwDist)
                + (difficulty == 2 ? 0.10f : difficulty == 0 ? -0.12f : 0f), 0.05f, 0.65f);
            if (chaser != null) { chaser.Face(targetEnd); chaser.ThrowAction(0.15f); sound.ThrowWhoosh(); }
            Vector3 ballFrom = ball.Pos;
            float tt = 0f; bool runOut = false;
            while (tt < throwTime)
            {
                float dt = Mathf.Min(Time.deltaTime, 0.033f); tt += dt;
                float pr = Mathf.Clamp01(tt / throwTime);
                ball.Pos = Vector3.Lerp(ballFrom, targetEnd, pr)
                    + Vector3.up * Mathf.Sin(pr * Mathf.PI) * throwDist * 0.06f;
                ballGo.transform.position = ball.Pos; SpinBall(dt);
                if (chaser != null) chaser.ThrowAction(0.15f + pr * 0.85f);
                HandleRunInput(userBatting, 99f, t + tt);
                UpdateRunning(dt);
                if (runInProgress && runProgress > 0.80f)
                {
                    // Desperate dive for the crease as the throw comes in.
                    bool strikerHeadingHome = completedRuns % 2 == 1;
                    var diver = strikerHeadingHome ? striker : nonStriker;
                    diver.DiveCrease((runProgress - 0.80f) / 0.20f);
                }
                yield return null;
            }
            // Throw has arrived. If a run is still in progress, judge it.
            if (runInProgress && !runReturning)
            {
                float batterTimeLeft = (1f - runProgress) * 1.55f;
                runOut = DecisionEngine.RunOut(0f, batterTimeLeft, directHit);
                if (!runOut && runProgress > 0.55f)
                {
                    // Beat the throw / collection: run completes.
                    while (runInProgress) { UpdateRunning(Mathf.Min(Time.deltaTime, 0.033f)); yield return null; }
                }
            }
            else if (runInProgress && runReturning && runProgress > 0.18f)
            {
                float batterTimeLeft = runProgress * 1.55f;
                runOut = DecisionEngine.RunOut(0f, batterTimeLeft, directHit);
            }
            runControlsActive = false; ui.ShowRunControls(false, "");
            if (runOut)
            {
                sound.Stumps(); StadiumBuilder.FlashWicket(Mathf.Sign(targetEnd.z)); sound.Cheer();
                ui.MessageText.text = "RUN OUT!";
                bool outNon = completedRuns % 2 == 1;
                yield return new WaitForSeconds(0.9f);
                yield return WicketSequence(Dismissal.RunOut,
                    directHit ? "Direct hit! RUN OUT — brilliant fielding."
                              : "RUN OUT! The throw beats the batter home.",
                    completedRuns, outNon, extra, FielderIndexOf(chaser));
                yield break;
            }
            // If a run was started late but is clearly safe, let it finish.
            while (runInProgress && !runReturning)
            { UpdateRunning(Mathf.Min(Time.deltaTime, 0.033f)); yield return null; }
            int runs = completedRuns;
            lastShotRuns = runs; lastShotBoundary = false;
            string msg = runs == 0 ? (userBatting ? "No run taken." : "No run, well fielded.")
                : runs == 1 ? "Worked away for a single."
                : runs == 2 ? "Placed into the gap, they come back for two."
                : "Superb running, " + runs + " runs!";
            if (extra == ExtraType.NoBall) msg = "No ball, and " + runs + " run(s) off the bat.";
            yield return FinishBall(new BallOutcome { Runs = runs, Extra = extra,
                Symbol = (extra == ExtraType.NoBall ? "nb+" : "") + runs }, msg);
        }
        void HandleRunInput(bool userBatting, float fielderDist, float elapsed)
        {
            if (userBatting)
            {
                if (runRequested && !runInProgress) { runRequested = false; BeginRunAttempt(); }
                else if (runRequested && runInProgress && runReturning) { runRequested = false; runReturning = false; }
                if (cancelRequested)
                {
                    cancelRequested = false;
                    if (runInProgress && !runReturning && runProgress < 0.55f) runReturning = true;
                }
                if (runControlsActive)
                    ui.ShowRunControls(true, runInProgress
                        ? (runReturning ? "Returning..." : "Running! Tap RUN again for another, CANCEL to go back")
                        : completedRuns > 0 ? completedRuns + " taken — RUN for another?"
                        : "Ball in play — tap RUN to run!");
            }
            else
            {
                // AI running: take the run when the ball is far from a fielder.
                float runThreshold = RequiredRate() > 6f ? 5.5f : 9f;
                // Farm the strike: set batter + tail partner, last ball of over.
                if (engine.BallsThisOver == 5 && engine.Striker < 7 && engine.NonStriker >= 8)
                    runThreshold = 4f;
                if (AiAggression() > 0.7f) runThreshold -= 2f;
                if (!runInProgress && fielderDist > runThreshold && completedRuns < 3
                    && rng.NextDouble() < 0.03 + (difficulty == 2 ? 0.02 : 0)
                        + (RequiredRate() > 6f ? 0.04 : 0))
                    BeginRunAttempt();
            }
        }
        int FielderRatingOf(PlayerRig rig)
        {
            int i = fielders.IndexOf(rig);
            int idx = i >= 0 && i < fielderPlayerIndices.Count ? fielderPlayerIndices[i] : 4;
            return SlotTeam(1 - batTeam).players[idx].fielding;
        }
        PlayerRig NearestFielder(Vector3 pos)
        {
            PlayerRig best = fielders[0]; float bd = 1e9f;
            foreach (var f in fielders) { float d = Vector3.Distance(f.transform.position, pos); if (d < bd) { bd = d; best = f; } }
            return best;
        }
        IEnumerator WicketSequence(Dismissal how, string msg)
        {
            yield return WicketSequence(how, msg, 0, false, ExtraType.None);
        }
        int FielderIndexOf(PlayerRig rig)
        {
            int i = fielders.IndexOf(rig);
            return i >= 0 && i < fielderPlayerIndices.Count ? fielderPlayerIndices[i] : -1;
        }
        IEnumerator WicketSequence(Dismissal how, string msg, int completedRunsBefore,
            bool outIsNonStriker, ExtraType extra, int fielderIndex = -1)
        {
            CamCelebrationShot();
            camReplayKind = CameraDirector.ReplayKindForDismissal((int)how); camReplayT = 1.45f;
            if (how != Dismissal.RunOut && how != Dismissal.Stumped && how != Dismissal.LBW)
                ui.MessageText.text = "WICKET!";
            else if (how == Dismissal.LBW) ui.MessageText.text = "OUT! LBW";
            sound.Cheer();
            ui.ShowPlayerCard("WICKET REPLAY",
                SlotTeam(batTeam).players[outIsNonStriker ? engine.NonStriker : engine.Striker].name
                + "  •  " + how + "  •  " + SlotTeam(1 - batTeam).players[engine.CurrentBowler].name + " strikes",
                SlotTeam(1 - batTeam).AccentColor, 1.7f, "REPLAY");
            ui.ShowReplayWipe("REPLAY", SlotTeam(1 - batTeam).AccentColor);
            var outRig = outIsNonStriker ? nonStriker : striker;
            Vector3 pavilion = new Vector3(34f, 0, 30f);
            float t = 0f;
            while (t < 1.45f)
            {
                t += Time.deltaTime;
                float rp = Mathf.Clamp01(t / 1.45f);
                // Genuine ball-path replay while the fielding side celebrates.
                if (replayPath.Count > 2)
                {
                    float fi = rp * (replayPath.Count - 1);
                    int i0 = Mathf.Clamp(Mathf.FloorToInt(fi), 0, replayPath.Count - 2);
                    ballGo.transform.position = Vector3.Lerp(replayPath[i0], replayPath[i0 + 1], fi - i0);
                }
                bowler.BowlerCelebrate(Time.time);
                keeper.Celebrate(Time.time);
                for (int i = 0; i < fielders.Count; i++)
                {
                    var f = fielders[i];
                    // Converge into a huddle ring around the bowler.
                    float a = i / (float)fielders.Count * Mathf.PI * 2f;
                    Vector3 ring = bowler.transform.position
                        + new Vector3(Mathf.Cos(a) * 2.6f, 0, Mathf.Sin(a) * 2.6f);
                    if (Vector3.Distance(f.transform.position, ring) > 1.2f)
                        f.MoveTowards(ring, Time.deltaTime, 5.5f);
                    else { f.Face(bowler.transform.position); f.Celebrate(Time.time + i * 0.13f); }
                }
                // Dismissed batter walks off toward the pavilion.
                if (outRig != null)
                {
                    outRig.MoveTowards(pavilion, Time.deltaTime, 3.2f);
                    outRig.WalkCycle(Time.deltaTime, carryBat: true);
                }
                yield return null;
            }
            lastShotRuns = completedRunsBefore; lastShotBoundary = false;
            yield return FinishBall(new BallOutcome { Runs = completedRunsBefore, Extra = extra,
                Wicket = true, HowOut = how, OutIsNonStriker = outIsNonStriker,
                FielderIndex = fielderIndex,
                Symbol = how == Dismissal.RunOut && completedRunsBefore > 0
                    ? completedRunsBefore + "+W" : "W" }, msg);
        }
        IEnumerator FinishBall(BallOutcome outcome, string msg)
        {
            runControlsActive = false; if (ui != null) ui.ShowRunControls(false, "");
            if (recordShot)
            {
                engine.WagonWheel.Add(new ShotRecord { AngleDeg = lastShotAngle,
                    Runs = lastShotRuns, Boundary = lastShotBoundary });
                recordShot = false;
            }
            bool legalBall = outcome.Extra != ExtraType.Wide && outcome.Extra != ExtraType.NoBall;
            int strikerBefore = engine.Striker;
            int runsBefore = engine.Batters[strikerBefore].Runs;
            int pshipBefore = engine.PartnershipRuns;
            int bowlerBefore = engine.CurrentBowler;
            string overLabel = engine.OversCompleted + "." + (engine.BallsThisOver + 1);
            engine.ApplyBall(outcome);
            batterConfidence = GameplayDepth.UpdateConfidence(batterConfidence, outcome.Runs,
                outcome.Runs == 0 && !outcome.Wicket && outcome.Extra == ExtraType.None,
                outcome.BoundaryFour || outcome.BoundarySix);
            if (outcome.Wicket) batterConfidence = 0.35f; // new batter starts fresh
            if (nets != null && !inTestMatch && mode == Mode.Batting)
            {
                bool middled = outcome.BoundaryFour || outcome.BoundarySix || outcome.Runs >= 2;
                bool target = outcome.BoundaryFour || outcome.BoundarySix;
                int pts = nets.RecordBall(target, middled);
                if (pts > 0) Commentary("Nets +" + pts + " — " + nets.SummaryText());
                else FeedOnly("Nets: " + nets.SummaryText());
            }
            // Ball-by-ball commentary feed (original text) + milestones.
            string feedLine = overLabel + " " + Tactics.BallCommentary(
                SlotTeam(1 - batTeam).players[bowlerBefore].name,
                SlotTeam(batTeam).players[strikerBefore].name, delivery.Name,
                outcome.Runs, outcome.BoundaryFour, outcome.BoundarySix,
                outcome.Wicket, outcome.Symbol, commentaryPick++);
            FeedOnly(feedLine + "  [" + engine.ScoreText + "]");
            if (outcome.BoundaryFour || outcome.BoundarySix)
                FeedOnly(GameplayDepth.CommentaryLine("boundary", commentaryPick));
            else if (outcome.Wicket)
                FeedOnly(GameplayDepth.CommentaryLine("wicket", commentaryPick));
            else if (outcome.Runs == 0 && outcome.Extra == ExtraType.None && commentaryPick % 3 == 0)
                FeedOnly(GameplayDepth.CommentaryLine("dot", commentaryPick));
            Commentary(msg);
            int runsAfter = engine.Batters[strikerBefore].Runs;
            milestoneCelebration = 0;
            foreach (int ms in new[] { 50, 100, 150, 200 })
                if (runsBefore < ms && runsAfter >= ms)
                {
                    milestoneCelebration = ms;
                    string ml = Tactics.MilestoneLine(SlotTeam(batTeam).players[strikerBefore].name, ms);
                    FeedOnly(ml); Commentary(ml);
                    ui.ShowPlayerCard(ms >= 100 ? "CENTURY!" : "FIFTY!",
                        SlotTeam(batTeam).players[strikerBefore].name + "  " + runsAfter + "* ("
                        + engine.Batters[strikerBefore].Balls + " balls)  •  "
                        + engine.Batters[strikerBefore].Fours + " fours, "
                        + engine.Batters[strikerBefore].Sixes + " sixes",
                        SlotTeam(batTeam).AccentColor, 2.6f, "★ MILESTONE");
                    CamCloseUp(striker, 1.6f);
                    sound.Applause();
                }
            if (pshipBefore < 50 && engine.PartnershipRuns >= 50)
                FeedOnly("Fifty partnership between " + SlotTeam(batTeam).players[engine.Striker].name
                    + " and " + SlotTeam(batTeam).players[engine.NonStriker].name + ".");
            if (pshipBefore < 100 && engine.PartnershipRuns >= 100)
                FeedOnly("Century partnership! These two are taking the game away.");
            // Fatigue / spell tracking.
            if (legalBall)
            {
                spellBalls[1 - batTeam, bowlerBefore]++;
                matchBallsBowled[1 - batTeam, bowlerBefore]++;
            }
            // Over complete: captaincy — bowling change by fatigue/plan,
            // field reset, plan refresh for the new over.
            if (legalBall && engine.LegalBalls % 6 == 0 && !engine.InningsOver)
            {
                lastBowlerIdx = bowlerBefore;
                spellBalls[1 - batTeam, bowlerBefore] =
                    spellBalls[1 - batTeam, bowlerBefore]; // spell continues if recalled later
                int pick = CaptainPickBowler(newBall: inTestMatch && match != null && match.NewBallAvailable);
                if (pick >= 0)
                {
                    bool changed = pick != engine.CurrentBowler;
                    if (changed) spellBalls[1 - batTeam, pick] = 0;
                    engine.CurrentBowler = pick;
                    if (changed)
                    {
                        RefreshPlayerIdentities();
                        ShowBowlerCard();
                        CamCloseUp(bowler, 1.15f);
                    }
                }
                if (mode == Mode.Batting) RefreshPlan(announce: true);
                else if (!userFieldCustom)
                    ApplyNamedField(PlayerPrefs.GetInt("tc_field_" + (BowlerData.IsSpinStyle ? "spin" : "pace"),
                        (int)FieldPreset.Balanced), userSet: false);
                FeedOnly("End of over " + engine.OversCompleted + ": " + SlotTeam(batTeam).shortName
                    + " " + engine.ScoreText + ". " + BowlerData.name + " to bowl next.");
                TriggerBroadcastCutaway();
            }
            BreakKind breakKind = BreakKind.None;
            if (inTestMatch && match != null && legalBall)
                breakKind = match.RegisterLegalBall();
            RefreshBallAge(); // ball visibly ages ball by ball
            UpdateHud();
            phase = Phase.Between;
            float waitT = 0f;
            while (waitT < 1.5f)
            {
                waitT += Time.deltaTime;
                if (outcome.BoundarySix) umpire1.UmpireSix();
                else if (outcome.BoundaryFour) umpire1.UmpireFour(Time.time);
                else if (outcome.Extra == ExtraType.Wide) umpire1.UmpireWide();
                else if (outcome.Extra == ExtraType.Bye) umpire1.UmpireBye();
                else if (outcome.Extra == ExtraType.LegBye) umpire1.UmpireLegBye();
                if (milestoneCelebration > 0)
                {
                    striker.BatterMilestone(waitT, milestoneCelebration >= 100);
                    nonStriker.Celebrate(Time.time);
                    foreach (var f in fielders) f.Idle(Time.time);
                }
                yield return null;
            }
            milestoneCelebration = 0;
            ui.MessageText.text = "";
            if (inTestMatch && match != null)
            {
                if (engine.InningsOver) { HandleInningsOver(); yield break; }
                if (match.TimeExpired)
                {
                    match.ForceTimeExpiry();
                    HandleInningsOver();
                    yield break;
                }
                AutoSave();
                if (legalBall && engine.LegalBalls % 6 == 0 && weather != null
                    && weather.RainChancePerOver > 0f && rng.NextDouble() < weather.RainChancePerOver)
                {
                    yield return RainInterruption();
                    if (match.TimeExpired)
                    {
                        match.ForceTimeExpiry();
                        HandleInningsOver();
                        yield break;
                    }
                    if (breakShowing) yield break;
                }
                if (breakKind != BreakKind.None)
                {
                    ShowSessionBreak(breakKind);
                    // reset visuals for resumption
                    bool sat = striker.transform.position.z > 0;
                    if (!sat) { var tmp2 = striker; striker = nonStriker; nonStriker = tmp2; }
                    ResetPositions();
                    yield break;
                }
                CheckAiDeclaration();
                if (breakShowing) yield break;
            }
            else if (engine.InningsOver) { ShowSummary(); yield break; }
            // swap visual striker/non-striker if engine says ends changed
            bool strikerAtTop = striker.transform.position.z > 0;
            // engine striker should be at z>0 end; if visual striker ended at far end after odd runs, swap rig refs
            if (!strikerAtTop) { var tmp = striker; striker = nonStriker; nonStriker = tmp; }
            ResetPositions();
            if (outcome.Wicket && !engine.InningsOver)
            {
                // New batter walks in from the pavilion side.
                bool strikerIsNew = engine.Batters[engine.Striker].Balls == 0
                    && engine.Batters[engine.Striker].Runs == 0;
                var rig = strikerIsNew ? striker : nonStriker;
                Vector3 home = rig.transform.position;
                rig.transform.position = new Vector3(34f, 0, 30f);
                int newIdx = strikerIsNew ? engine.Striker : engine.NonStriker;
                Commentary(SlotTeam(batTeam).players[newIdx].name + " walks to the crease.");
                RefreshPlayerIdentities();
                ui.ShowPlayerCard(SlotTeam(batTeam).players[newIdx].name.ToUpperInvariant(),
                    PlayerCardBody(SlotTeam(batTeam).players[newIdx], batTeam)
                    + "\nNew batter — weakness: " + SlotTeam(batTeam).players[newIdx].weakness,
                    SlotTeam(batTeam).AccentColor, 2.6f, "NEW BATTER");
                CamCloseUp(rig, 1.45f);
                float wt = 0f;
                while (wt < 1.4f)
                {
                    wt += Time.deltaTime;
                    rig.MoveTowards(home, Time.deltaTime, 26f);
                    rig.WalkCycle(Time.deltaTime, carryBat: true);
                    yield return null;
                }
                rig.transform.position = home;
            }
            phase = Phase.Idle;
            if (mode == Mode.Bowling) aimMarker.SetActive(true);
        }
        // Phase 5 screenshot / auto-test hooks.
        public void DebugShowCelebrationMoment()
        {
            ResetPositions();
            bowler.BowlerCelebrate(0.4f); keeper.Celebrate(0.4f);
            foreach (var f in fielders) f.Celebrate(0.4f);
            striker.WalkCycle(0.016f, carryBat: true);
            ui.ShowPlayerCard("WICKET REPLAY", BowlerData.name + " strikes — fielding side celebrates",
                SlotTeam(1 - batTeam).AccentColor, 3f);
            CamCelebrationShot();
            Debug.Log("TC_PRESENTATION celebration " + PresentationSummary);
        }
        public void DebugSetupPhase5Screenshot(string kind)
        {
            PreviewStadium(kind == "keeper" ? 4 : 0); // Heritage sweaters for keeper shot
            mode = Mode.Batting; phase = Phase.Idle;
            SetupTeams(0); ResetPositions();
            foreach (var rig in new[] { striker, nonStriker, bowler, keeper, umpire1, umpire2 })
                rig.SetDetailVisible(true);
            foreach (var f in fielders) { f.SetDetailVisible(true); f.FieldReady(0.4f); }
            if (kind == "batter")
            {
                striker.BattingSwing(0.62f, 1, -1f);
                nonStriker.Idle(0.4f); bowler.BowlingAction(0.52f, false); keeper.KeeperCrouch(0.4f);
                ShowBatterCard();
            }
            else if (kind == "bowler")
            {
                bowler.transform.position = new Vector3(0.5f, 0, -10.9f);
                bowler.transform.rotation = Quaternion.identity;
                bowler.BowlingAction(0.55f, false);
                striker.BattingStance(0.4f); keeper.KeeperCrouch(0.4f);
                ShowBowlerCard();
            }
            else if (kind == "keeper")
            {
                keeper.KeeperDive(1f, 0.55f);
                if (fielders.Count > 0) fielders[0].SlipCatch(0.7f);
                striker.Leave(0.55f); bowler.BowlingAction(0.72f, true);
                ui.ShowPlayerCard(SlotTeam(1).players[KeeperPos(1)].name.ToUpperInvariant(),
                    PlayerCardBody(SlotTeam(1).players[KeeperPos(1)], 1), SlotTeam(1).AccentColor, 3f);
            }
            else if (kind == "fielder")
            {
                if (fielders.Count > 2)
                {
                    fielders[2].transform.position = new Vector3(-14f, 0, 5f);
                    fielders[2].transform.rotation = Quaternion.Euler(0, 115f, 0);
                    fielders[2].DiveCatch(0.55f, 1f);
                }
                striker.BattingSwing(0.62f, 2, -1f); keeper.KeeperCrouch(0.4f);
                ui.ShowPlayerCard("POINT", "Full-length dive — saved four",
                    SlotTeam(1).AccentColor, 3f, "FIELDING");
            }
            else if (kind == "celebration")
            {
                striker.BatterMilestone(1f, true);
                nonStriker.Celebrate(0.4f); bowler.Appeal(0.4f); keeper.Celebrate(0.4f);
                umpire1.UmpireSix();
                ui.ShowPlayerCard("CENTURY!", StrikerData.name + " raises the bat to the pavilion",
                    SlotTeam(batTeam).AccentColor, 3f);
            }
            else
            {
                striker.BattingStance(0.4f); bowler.BowlingRunup(0.016f, false, 1f);
                keeper.KeeperCrouch(0.4f); umpire1.Idle(0.4f);
                ui.HidePlayerCard();
            }
            if (ui != null) ui.ShowHud(true);
            if (kind != "broadcast") { /* card stays over HUD */ }
            Debug.Log("TC_PRESENTATION screenshot kind=" + kind + " " + PresentationSummary);
        }
        void ShowSummary()
        {
            phase = Phase.Idle; aimMarker.SetActive(false);
            var bat = SlotTeam(batTeam);
            var lines = new List<string>();
            lines.Add(bat.name + "  " + engine.ScoreText + "  (" + engine.OversText + " overs)");
            lines.Add(engine.ResultText);
            lines.Add("");
            for (int i = 0; i < 11; i++)
            {
                var b = engine.Batters[i];
                if (b.Batted) lines.Add(bat.players[i].name + "  " + b.Runs + (b.Out ? "" : "*") + " (" + b.Balls + "b, " + b.Fours + "x4 " + b.Sixes + "x6)");
            }
            ui.SummaryText.text = string.Join("\n", lines.ToArray());
            ui.SummaryPanel.SetActive(true);
        }
        // ---------- Phase 6: teams, modes, career, weather, presentation ----------
        static readonly string[] CareerNames = { "Arham Vale", "Devan Cross", "Idris Fenn", "Kaito Ren", "Leon Marsh", "Nico Strand" };
        static readonly string[] CareerRoles = { "Opener", "Batter", "All-rounder", "Wicketkeeper", "Bowler" };
        static readonly string[] CareerStyles = { "Right-hand bat", "Left-hand bat", "Right-arm fast", "Right-arm leg-spin", "Left-arm orthodox" };
        void LoadModeSave()
        {
            modeSave = ModeSaveManager.Load();
            if (modeSave == null) modeSave = new ModeSaveData();
            userTeamIdx = Mathf.Clamp(modeSave.userTeam, 0, teams.Length - 1);
            oppTeamIdx = Mathf.Clamp(modeSave.oppTeam, 0, teams.Length - 1);
            if (oppTeamIdx == userTeamIdx) oppTeamIdx = (userTeamIdx + 1) % teams.Length;
            xiSel.Clear(); SanitizeXi(modeSave.xiUser, xiSel);
            activeMode = Mathf.Clamp(modeSave.activeMode, 0, 8);
            careerTeamIdx = userTeamIdx;
        }
        void SaveModeSave()
        {
            if (modeSave == null) modeSave = new ModeSaveData();
            modeSave.userTeam = userTeamIdx; modeSave.oppTeam = oppTeamIdx;
            modeSave.xiUser = xiSel.ToArray(); modeSave.activeMode = activeMode;
            modeSave.modeStadium = stadiumIndex;
            ModeSaveManager.Save(modeSave);
        }
        TeamData CloneWithXi(TeamData src, List<int> xi, PlayerData careerInject, int careerPos)
        {
            var order = new List<int>();
            if (xi != null && xi.Count == 11) order.AddRange(xi);
            else for (int i = 0; i < 11; i++) order.Add(i);
            var players = new List<PlayerData>();
            foreach (int i in order) players.Add(src.players[Mathf.Clamp(i, 0, src.players.Length - 1)]);
            if (careerInject != null && careerPos >= 0 && careerPos < 11)
                players[careerPos] = careerInject;
            for (int i = 0; i < src.players.Length; i++)
                if (!order.Contains(i)) players.Add(src.players[i]);
            return new TeamData { name = src.name, shortName = src.shortName,
                accent = src.accent, players = players.ToArray() };
        }
        PlayerData CareerPlayerData()
        {
            var c = modeSave != null ? modeSave.career : null;
            if (c == null) return null;
            return new PlayerData { name = c.Name, role = c.Role == "Opener" ? "Opener" : c.Role,
                batting = c.Batting, bowling = c.Bowling, fielding = 78,
                style = c.Style, weakness = "Yorker", stamina = 82, form = 75,
                leftHand = c.Style != null && c.Style.StartsWith("Left"),
                heightCm = 182, build = 1, skin = 1, hairStyle = 1, hairColour = 0,
                beard = false, shirtNumber = 99 };
        }
        // Keep only in-range, de-duplicated squad indices (max 11) from a
        // saved XI. Squads hold 15 players; indices outside 0..14 or
        // repeats are dropped instead of crashing XI rendering.
        static void SanitizeXi(int[] saved, List<int> into)
        {
            if (saved == null) return;
            foreach (int i in saved)
                if (i >= 0 && i < 15 && !into.Contains(i) && into.Count < 11)
                    into.Add(i);
        }
        void RefreshSlotTeams()
        {
            if (teams == null || teams.Length < 2) return;
            bool careerActive = activeMode == 4 && modeSave != null && modeSave.career != null;
            slotTeams[0] = CloneWithXi(teams[userTeamIdx], xiSel,
                careerActive ? CareerPlayerData() : null,
                careerActive ? modeSave.career.XiPosition() : -1);
            slotTeams[1] = CloneWithXi(teams[oppTeamIdx],
                oppXi != null ? new List<int>(oppXi) : null, null, -1);
        }
        string XiStatusText()
        {
            var xi = new List<PlayerData>();
            foreach (int i in xiSel) xi.Add(teams[userTeamIdx].players[i]);
            if (xiSel.Count == 0) return "XI: default first XI";
            string err = XiValidator.Validate(xi);
            return err.Length == 0 ? "XI: custom, valid (" + xiSel.Count + "/11)"
                                   : "XI: " + err;
        }
        string ModeStatusText()
        {
            var lines = new List<string>();
            userTeamIdx = Mathf.Clamp(userTeamIdx, 0, teams.Length - 1);
            oppTeamIdx = Mathf.Clamp(oppTeamIdx, 0, teams.Length - 1);
            lines.Add("Your team: " + teams[userTeamIdx].name + "   •   Opponent: " + teams[oppTeamIdx].name);
            lines.Add(XiStatusText());
            if (modeSave != null && modeSave.series != null && modeSave.series.Played > 0)
                lines.Add("Series: " + modeSave.series.Text(teams[userTeamIdx].shortName, teams[oppTeamIdx].shortName));
            if (modeSave != null && modeSave.tournament != null && modeSave.tournament.Stage < 2)
            {
                int tOpp = modeSave.tournament.Stage == 0
                    ? modeSave.tournament.SemiOpponent : modeSave.tournament.FinalOpponent;
                if (tOpp >= 0 && tOpp < teams.Length)
                    lines.Add("Tournament: " + (modeSave.tournament.Stage == 0
                        ? "semi-final vs " : "FINAL vs ") + teams[tOpp].name);
            }
            if (modeSave != null && modeSave.league != null)
                lines.Add("WTC League:\n" + modeSave.league.TableText(TeamFullNames(), TeamShorts()));
            if (modeSave != null && modeSave.career != null)
                lines.Add("Career: " + modeSave.career.SummaryText());
            if (modeSave != null && modeSave.lastResult != null && modeSave.lastResult.Length > 0)
                lines.Add(modeSave.lastResult);
            return string.Join("\n", lines.ToArray());
        }
        string[] TeamShorts()
        {
            var s = new string[teams.Length];
            for (int i = 0; i < teams.Length; i++) s[i] = teams[i].shortName;
            return s;
        }
        string[] TeamFullNames()
        {
            var s = new string[teams.Length];
            for (int i = 0; i < teams.Length; i++) s[i] = teams[i].name;
            return s;
        }
        void OpenModes()
        {
            ui.ShowModes(ModeStatusText(),
                ModeHasNextFixture() ? "CONTINUE MODE  ▶" : "");
            Debug.Log("TC_MODES open active=" + activeMode + " user=" + teams[userTeamIdx].shortName);
        }
        void OpenTeamSelect()
        {
            var lines = new string[teams.Length]; var cols = new Color[teams.Length];
            for (int i = 0; i < teams.Length; i++)
            {
                var xi = new List<PlayerData>();
                for (int j = 0; j < 11; j++) xi.Add(teams[i].players[j]);
                lines[i] = teams[i].shortName + " " + teams[i].name + "  ★" + Mathf.RoundToInt(ModeSim.TeamRating(xi.ToArray()));
                cols[i] = teams[i].AccentColor;
            }
            ui.ShowTeamSelect(lines, cols, userTeamIdx, oppTeamIdx,
                "You: " + teams[userTeamIdx].name + "  vs  " + teams[oppTeamIdx].name
                + "\nRatings = XI average. Kits, strengths and weaknesses differ per team.");
        }
        void OpenXiEditor()
        {
            var t = teams[userTeamIdx];
            var lines = new string[t.players.Length];
            var order = new int[t.players.Length];
            for (int i = 0; i < t.players.Length; i++)
            {
                var p = t.players[i];
                lines[i] = p.name + " • " + p.role + " • bat " + p.batting + " bowl " + p.bowling + " • " + p.style;
                order[i] = xiSel.IndexOf(i);
            }
            ui.ShowXiEditor(lines, order,
                t.name + " squad — tap in batting order. " + XiStatusText());
        }
        void ToggleXiPlayer(int i)
        {
            if (xiSel.Contains(i)) xiSel.Remove(i);
            else if (xiSel.Count < 11) xiSel.Add(i);
            OpenXiEditor();
        }
        void AutoXi()
        {
            xiSel.Clear();
            for (int i = 0; i < 11; i++) xiSel.Add(i);
        }
        void ConfirmXi()
        {
            if (xiSel.Count == 0) { RefreshSlotTeams(); SaveModeSave(); OpenModes(); return; }
            var xi = new List<PlayerData>();
            foreach (int i in xiSel) xi.Add(teams[userTeamIdx].players[i]);
            string err = XiValidator.Validate(xi);
            if (err.Length > 0)
            {
                ui.ShowXiEditor(XiLines(), XiOrder(), "⚠ " + err);
                return;
            }
            RefreshSlotTeams(); SetupTeams(batTeam); ResetPositions();
            SaveModeSave(); OpenModes();
        }
        string[] XiLines()
        {
            var t = teams[userTeamIdx]; var lines = new string[t.players.Length];
            for (int i = 0; i < t.players.Length; i++)
            {
                var p = t.players[i];
                lines[i] = p.name + " • " + p.role + " • bat " + p.batting + " bowl " + p.bowling + " • " + p.style;
            }
            return lines;
        }
        int[] XiOrder()
        {
            var order = new int[teams[userTeamIdx].players.Length];
            for (int i = 0; i < order.Length; i++) order[i] = xiSel.IndexOf(i);
            return order;
        }
        void PlayModeFixture(int opp, int stadium, string fixtureLabel)
        {
            oppTeamIdx = opp; stadiumIndex = Mathf.Clamp(stadium, 0, StadiumDatabase.All.Length - 1);
            RefreshSlotTeams(); SetupTeams(batTeam); ResetPositions();
            pendingKind = PendingKind.Quick;
            weather = WeatherState.ForMatch(stadiumIndex, rng.Next(1, 100000));
            SaveModeSave();
            ShowBroadcastIntro(fixtureLabel);
        }
        void StartSeriesMode()
        {
            activeMode = 1;
            modeSave.series = new SeriesState();
            modeSave.lastResult = "";
            PlayModeFixture(oppTeamIdx, modeSave.series.Played % StadiumDatabase.All.Length,
                "3-TEST SERIES • Test 1 of 3");
        }
        void StartTournamentMode()
        {
            activeMode = 2;
            modeSave.tournament = TournamentState.Create(userTeamIdx, teams.Length, rng);
            modeSave.lastResult = "";
            PlayModeFixture(modeSave.tournament.SemiOpponent, rng.Next(0, StadiumDatabase.All.Length),
                "TOURNAMENT SEMI-FINAL");
        }
        void StartLeagueMode()
        {
            activeMode = 3;
            modeSave.league = LeagueState.Create(teams.Length);
            modeSave.lastResult = "";
            int fi = modeSave.league.NextFixtureFor(userTeamIdx);
            var f = modeSave.league.Fixtures[fi];
            int opp = f.Home == userTeamIdx ? f.Away : f.Home;
            PlayModeFixture(opp, f.Stadium, "WTC LEAGUE • " + teams[f.Home].shortName + " v " + teams[f.Away].shortName);
        }
        void OpenCareer()
        {
            string name = CareerNames[careerNameIdx % CareerNames.Length];
            string role = CareerRoles[careerRoleIdx % CareerRoles.Length];
            string style = CareerStyles[careerStyleIdx % CareerStyles.Length];
            string body = modeSave != null && modeSave.career != null
                ? modeSave.career.SummaryText() + "\n\nTap START to play the next career Test as " + modeSave.career.Name + "."
                : "Create your player, then play Tests as him — you bat and bowl with his ratings, earn XP and level up.";
            ui.ShowCareer(body, new[]
            {
                "NAME: " + (modeSave != null && modeSave.career != null ? modeSave.career.Name : name),
                "ROLE: " + (modeSave != null && modeSave.career != null ? modeSave.career.Role : role),
                "STYLE: " + (modeSave != null && modeSave.career != null ? modeSave.career.Style : style),
                "TEAM: " + teams[careerTeamIdx].name
            });
        }
        void StartCareerMatch()
        {
            if (modeSave.career == null)
            {
                modeSave.career = new CareerProfile
                {
                    Name = CareerNames[careerNameIdx % CareerNames.Length],
                    Role = CareerRoles[careerRoleIdx % CareerRoles.Length],
                    Style = CareerStyles[careerStyleIdx % CareerStyles.Length],
                    TeamIdx = careerTeamIdx,
                    Batting = CareerRoles[careerRoleIdx % CareerRoles.Length] == "Bowler" ? 42 : 68,
                    Bowling = CareerRoles[careerRoleIdx % CareerRoles.Length] == "Bowler" ? 72
                        : CareerRoles[careerRoleIdx % CareerRoles.Length] == "All-rounder" ? 64 : 38
                };
                userTeamIdx = careerTeamIdx; xiSel.Clear();
            }
            else userTeamIdx = modeSave.career.TeamIdx;
            activeMode = 4;
            int opp = (userTeamIdx + 1 + rng.Next(0, teams.Length - 1)) % teams.Length;
            PlayModeFixture(opp, modeSave.career.Matches % StadiumDatabase.All.Length,
                "CAREER TEST • " + modeSave.career.Name + " (" + teams[userTeamIdx].shortName + ")");
        }
        bool ModeHasNextFixture()
        {
            if (modeSave == null) return false;
            switch (activeMode)
            {
                case 1: return modeSave.series != null && !modeSave.series.Complete;
                case 2: return modeSave.tournament != null && modeSave.tournament.Stage < 2;
                case 3: return modeSave.league != null && (modeSave.league.NextFixtureFor(userTeamIdx) >= 0
                    || (modeSave.league.FinalReady && LeagueUserInFinal()));
                case 4: return modeSave.career != null;
                default: return false;
            }
        }
        bool LeagueUserInFinal()
        {
            var lg = modeSave != null ? modeSave.league : null;
            return lg != null && (lg.FinalHome == userTeamIdx || lg.FinalAway == userTeamIdx);
        }
        void ContinueMode()
        {
            if (modeSave == null) { OpenModes(); return; }
            switch (activeMode)
            {
                case 1:
                    if (modeSave.series != null && !modeSave.series.Complete)
                        PlayModeFixture(oppTeamIdx, modeSave.series.Played % StadiumDatabase.All.Length,
                            "3-TEST SERIES • Test " + (modeSave.series.Played + 1) + " of 3");
                    else OpenModes();
                    break;
                case 2:
                    if (modeSave.tournament != null && modeSave.tournament.Stage == 0)
                        PlayModeFixture(modeSave.tournament.SemiOpponent, rng.Next(0, StadiumDatabase.All.Length), "TOURNAMENT SEMI-FINAL");
                    else if (modeSave.tournament != null && modeSave.tournament.Stage == 1)
                        PlayModeFixture(modeSave.tournament.FinalOpponent, rng.Next(0, StadiumDatabase.All.Length), "TOURNAMENT FINAL 🏆");
                    else OpenModes();
                    break;
                case 3:
                    if (modeSave.league != null)
                    {
                        if (modeSave.league.FinalReady && LeagueUserInFinal())
                        {
                            int fopp = modeSave.league.FinalHome == userTeamIdx
                                ? modeSave.league.FinalAway : modeSave.league.FinalHome;
                            PlayModeFixture(fopp, 0, "WTC LEAGUE FINAL 🏆 "
                                + teams[modeSave.league.FinalHome].shortName + " v "
                                + teams[modeSave.league.FinalAway].shortName);
                            break;
                        }
                        int fi = modeSave.league.NextFixtureFor(userTeamIdx);
                        if (fi >= 0)
                        {
                            var f = modeSave.league.Fixtures[fi];
                            int opp = f.Home == userTeamIdx ? f.Away : f.Home;
                            PlayModeFixture(opp, f.Stadium, "WTC LEAGUE • " + teams[f.Home].shortName + " v " + teams[f.Away].shortName);
                            break;
                        }
                    }
                    OpenModes();
                    break;
                case 4:
                    if (modeSave.career != null) StartCareerMatch(); else OpenCareer();
                    break;
                default: OpenModes(); break;
            }
        }
        int SimTeam(int a, int b)
        {
            var xa = new List<PlayerData>(); var xb = new List<PlayerData>();
            for (int i = 0; i < 11; i++) { xa.Add(teams[a].players[i]); xb.Add(teams[b].players[i]); }
            int w = ModeSim.SimMatch(ModeSim.TeamRating(xa.ToArray()), ModeSim.TeamRating(xb.ToArray()), rng, out string margin);
            return w < 0 ? -1 : w == 0 ? a : b;
        }
        string RecordModeResult(string pom)
        {
            if (activeMode == 0 || modeSave == null || modeResultRecorded) return "";
            modeResultRecorded = true;
            int winnerSlot = match.Winner; // 0 user, 1 opp, -1 draw (verify API)
            string note = "";
            if (activeMode == 1 && modeSave.series != null)
            {
                modeSave.series.Record(winnerSlot);
                note = "Series: " + modeSave.series.Text(SlotTeam(0).shortName, SlotTeam(1).shortName);
                if (modeSave.series.Complete)
                    note += "\n🏆 " + (modeSave.series.UserWins > modeSave.series.OppWins ? SlotTeam(0).name
                        : modeSave.series.OppWins > modeSave.series.UserWins ? SlotTeam(1).name : "Series drawn")
                        + (modeSave.series.UserWins == modeSave.series.OppWins ? "" : " win the series!")
                        + "\nPlayer of the Series: " + pom;
            }
            else if (activeMode == 2 && modeSave.tournament != null)
            {
                var t = modeSave.tournament;
                if (t.Stage == 0)
                {
                    if (winnerSlot == 0)
                    {
                        t.FinalOpponent = t.OtherSemiWinner; t.Stage = 1;
                        note = "🏆 You are into the FINAL vs " + teams[t.FinalOpponent].name + "!";
                    }
                    else
                    {
                        int champ = SimTeam(t.OtherSemiWinner, t.SemiOpponent);
                        t.Champion = champ < 0 ? t.OtherSemiWinner : champ; t.Stage = 2;
                        note = "Knocked out in the semi-final. Champions: " + teams[t.Champion].name + ".";
                    }
                }
                else if (t.Stage == 1)
                {
                    t.Champion = winnerSlot == 0 ? userTeamIdx : t.FinalOpponent; t.Stage = 2;
                    note = winnerSlot == 0 ? "🏆🏆 CHAMPIONS! " + SlotTeam(0).name + " lift the trophy!"
                        : "Runners-up. Champions: " + teams[t.Champion].name + ".";
                }
                t.LastResult = note;
            }
            else if (activeMode == 3 && modeSave.league != null)
            {
                var lg = modeSave.league;
                if (lg.FinalReady && LeagueUserInFinal() && lg.NextFixtureFor(userTeamIdx) < 0)
                {
                    int fw = winnerSlot < 0 ? -1 : winnerSlot == 0 ? userTeamIdx : oppTeamIdx;
                    lg.RecordFinal(fw, match.ResultWithNames(TeamNames()));
                    note = fw == userTeamIdx
                        ? "🏆🏆 WTC LEAGUE CHAMPIONS! " + SlotTeam(0).name + " lift the trophy!\nPlayer of the Final: " + pom
                        : "WTC League Final: " + lg.FinalResult + "\n🏆 Champions: " + teams[lg.Champion()].name + ".";
                    modeSave.lastResult = note; SaveModeSave();
                    Debug.Log("TC_MODES league final champion=" + lg.Champion());
                    return note;
                }
                int fi = lg.NextFixtureFor(userTeamIdx);
                if (fi >= 0)
                {
                    int winnerTeam = winnerSlot < 0 ? -1 : winnerSlot == 0 ? userTeamIdx : oppTeamIdx;
                    lg.RecordResult(fi, winnerTeam, match.ResultWithNames(TeamNames()));
                }
                // Simulate one round of other fixtures alongside.
                for (int i = 0; i < lg.Fixtures.Length; i++)
                {
                    var fx = lg.Fixtures[i];
                    if (!fx.Played && fx.Home != userTeamIdx && fx.Away != userTeamIdx)
                    {
                        int w = SimTeam(fx.Home, fx.Away);
                        lg.RecordResult(i, w, w < 0 ? "Drawn" : teams[w].shortName + " won");
                        break;
                    }
                }
                note = "WTC League:\n" + lg.TableText(TeamFullNames(), TeamShorts());
                if (lg.NextFixtureFor(userTeamIdx) < 0)
                {
                    for (int i = 0; i < lg.Fixtures.Length; i++)
                        if (!lg.Fixtures[i].Played)
                        {
                            var fx = lg.Fixtures[i];
                            int w = SimTeam(fx.Home, fx.Away);
                            lg.RecordResult(i, w, w < 0 ? "Drawn" : teams[w].shortName + " won");
                        }
                    lg.SetupFinal();
                    if (LeagueUserInFinal())
                        note += "\n🏆 You are into the WTC LEAGUE FINAL vs "
                            + teams[lg.FinalHome == userTeamIdx ? lg.FinalAway : lg.FinalHome].name
                            + "! Play it as your next fixture.";
                    else
                    {
                        int fw = SimTeam(lg.FinalHome, lg.FinalAway);
                        lg.RecordFinal(fw, fw < 0 ? "Final drawn" : teams[fw].shortName + " won the final");
                        note += "\nWTC League Final: " + teams[lg.FinalHome].name + " v " + teams[lg.FinalAway].name
                            + " — " + lg.FinalResult
                            + "\n🏆 League champions: " + teams[lg.Champion()].name + ".";
                    }
                }
            }
            else if (activeMode == 4 && modeSave.career != null)
            {
                var c = modeSave.career;
                int pos = c.XiPosition();
                int runs = 0, wkts = 0, hs = 0;
                for (int inn = 0; inn < match.Innings.Count; inn++)
                {
                    var rec = match.Innings[inn];
                    if (rec == null) continue;
                    if (rec.BattingTeam == 0 && rec.Engine != null && rec.Engine.Batters[pos].Batted)
                    {
                        runs += rec.Engine.Batters[pos].Runs;
                        hs = Mathf.Max(hs, rec.Engine.Batters[pos].Runs);
                    }
                    if (rec.BattingTeam == 1 && rec.Engine != null)
                        wkts += rec.Engine.Bowlers[pos].Wickets;
                }
                int xp = c.GainXp(runs, wkts, winnerSlot == 0); // also updates season stats
                note = "Career: " + c.Name + " scored " + runs + ", took " + wkts
                    + " wicket(s), +" + xp + " XP.\n" + c.SummaryText();
                if (c.SeasonMatches >= 5)
                {
                    c.EndSeason();
                    note += "\nSeason complete — new contract: " + c.ContractText()
                        + "\n" + c.SummaryText();
                }
            }
            modeSave.lastResult = note;
            SaveModeSave();
            Debug.Log("TC_MODES recorded active=" + activeMode + " winnerSlot=" + winnerSlot);
            return note;
        }
        void ShowBroadcastIntro(string fixtureLabel = "")
        {
            if (weather == null) weather = WeatherState.ForMatch(stadiumIndex, rng.Next(1, 100000));
            string fmt = pendingKind == PendingKind.Full ? "FULL TEST — 5 days, 90 overs/day, sessions, follow-on at 200"
                : pendingKind == PendingKind.Custom ? "CUSTOM TEST — " + customOvers + " overs per innings, 4 innings"
                : "QUICK TEST — 20 overs per innings, 4 innings, follow-on at 80";
            string title = fixtureLabel.Length > 0 ? fixtureLabel : "TEST CRICKET";
            string body = SlotTeam(0).name + "  v  " + SlotTeam(1).name
                + "\n" + CurrentStadium.Name + " • capacity " + CurrentStadium.Capacity
                + "\n" + fmt
                + "\n\nPITCH REPORT: " + CurrentStadium.PitchTrait
                + "\n" + CurrentStadium.Descriptor
                + "\n\nWEATHER: " + weather.Label + " — " + weather.ForecastText
                + "\n\n" + SlotTeam(0).shortName + " ★" + Mathf.RoundToInt(ModeSim.TeamRating(SlotTeam(0).players))
                + "   •   " + SlotTeam(1).shortName + " ★" + Mathf.RoundToInt(ModeSim.TeamRating(SlotTeam(1).players));
            ui.ShowIntro(title, body);
            StadiumBuilder.SetScreenText(title, SlotTeam(0).shortName + " v " + SlotTeam(1).shortName);
            Debug.Log("TC_INTRO " + title + " weather=" + weather.Kind);
        }
        IEnumerator RainInterruption()
        {
            breakShowing = true; phase = Phase.Between;
            SetRainVisual(true);
            int lost = weather.OversLostToRain(rng);
            bool expired = match.LoseOversToWeather(lost);
            string body = "Rain stops play at " + CurrentStadium.Name + ". Covers on.\n\n"
                + SlotTeam(batTeam).name + " " + engine.ScoreText + " (" + engine.OversText + " ov)\n"
                + match.ContextText(ShortNames()) + ".\n\n"
                + "Overs lost: " + lost + "  •  Total lost to weather: " + match.OversLostToWeather
                + "\n" + match.DaySessionText + (expired ? "\n\nNo time remains — the match is drawn." : "");
            FeedOnly("Rain interruption: " + lost + " overs lost.");
            Commentary("Rain stops play. Covers coming on.");
            ui.ShowBreak("🌧 RAIN DELAY", body,
                "SCORECARD", () => ui.ShowScorecard(BuildScorecardText(match.CurrentIndex)),
                expired ? "RESULT  ▶" : "RESUME PLAY  ▶", () =>
                {
                    SetRainVisual(false);
                    ui.HideMatchPanels();
                    if (expired) { match.ForceTimeExpiry(); HandleInningsOver(); }
                    else { breakShowing = false; phase = Phase.Idle; ResetPositions(); UpdateHud(); }
                });
            AutoSave();
            while (breakShowing && !expired) yield return null;
            SetRainVisual(false);
        }
        void SetRainVisual(bool on)
        {
            if (rainGo == null)
            {
                rainGo = new GameObject("Rain");
                var ps = rainGo.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.maxParticles = 900; main.startLifetime = 0.7f;
                main.startSpeed = 14f; main.startSize = 0.035f;
                main.startColor = new Color(0.75f, 0.85f, 1f, 0.55f);
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var emission = ps.emission; emission.rateOverTime = 700f;
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(90f, 1f, 90f);
                var vel = ps.velocityOverLifetime; vel.enabled = true;
                vel.y = new ParticleSystem.MinMaxCurve(-14f);
                vel.x = new ParticleSystem.MinMaxCurve(2.5f);
                rainGo.transform.position = new Vector3(0f, 22f, 0f);
                var rend = rainGo.GetComponent<ParticleSystemRenderer>();
                rend.material = MatLib.Get("RainStreak", new Color(0.75f, 0.85f, 1f, 0.55f));
                coversGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                coversGo.name = "PitchCovers";
                coversGo.transform.position = new Vector3(0f, 0.35f, 0f);
                coversGo.transform.localScale = new Vector3(4.2f, 0.7f, 23f);
                coversGo.GetComponent<Renderer>().material = MatLib.Get("PitchCovers", new Color(0.16f, 0.35f, 0.62f));
                var col = coversGo.GetComponent<Collider>();
                if (col != null) Destroy(col);
            }
            rainGo.SetActive(on);
            if (coversGo != null) coversGo.SetActive(on);
            if (on) StadiumBuilder.SetScreenText("RAIN DELAY", "Covers on • play suspended");
        }
        void CycleChannelVolume(int ch)
        {
            float[] steps = { 0f, 0.4f, 0.7f, 1f };
            float cur = ch == 0 ? sound.SfxVolume : ch == 1 ? sound.CrowdVolume : sound.MusicVolume;
            float next = steps[0];
            foreach (float st in steps) if (st > cur + 0.01f) { next = st; break; }
            if (ch == 0) sound.SetChannelVolumes(next, sound.CrowdVolume, sound.MusicVolume);
            else if (ch == 1) sound.SetChannelVolumes(sound.SfxVolume, next, sound.MusicVolume);
            else sound.SetChannelVolumes(sound.SfxVolume, sound.CrowdVolume, next);
            sound.Click();
            ui.SetChannelLabels(sound.SfxVolume, sound.CrowdVolume, sound.MusicVolume);
        }
        public string Phase6Summary =>
            "teams=" + (teams != null ? teams.Length : 0)
            + " user=" + teams[userTeamIdx].shortName + " opp=" + teams[oppTeamIdx].shortName
            + " activeMode=" + activeMode
            + " weather=" + (weather != null ? weather.Kind.ToString() : "none");
        /// v0.10.0 camera/pitch screenshot staging: snaps camera to the
        /// exact director pose for each match moment.
        public void DebugSetupCameraScreenshot(string kind, int stadiumIdx = 0)
        {
            PreviewStadium(stadiumIdx);
            mode = Mode.Batting; phase = Phase.Idle;
            SetupTeams(0); ResetPositions();
            if (ui != null) ui.ShowHud(true);
            foreach (var rig in new[] { striker, nonStriker, bowler, keeper, umpire1, umpire2 })
                rig.SetDetailVisible(true);
            foreach (var f in fielders) { f.SetDetailVisible(true); f.FieldReady(0.4f); }
            striker.BattingStance(0.4f); keeper.KeeperCrouch(0.4f);
            CamPose pose;
            switch (kind)
            {
                case "runup":
                    bowler.transform.position = new Vector3(0.55f, 0, -16.5f);
                    bowler.BowlingRunup(0.016f, false, 1f);
                    pose = CameraDirector.BroadcastRunup(-16.5f, 0.5f);
                    break;
                case "delivery":
                    bowler.transform.position = new Vector3(0.5f, 0, -10.9f);
                    bowler.BowlingAction(0.62f, false);
                    ballGo.transform.position = new Vector3(0.18f, 1.15f, -2f);
                    pose = CameraDirector.BroadcastDelivery(ballGo.transform.position, 0.5f);
                    break;
                case "shot":
                    bowler.transform.position = new Vector3(0.5f, 0, -10.9f);
                    bowler.BowlingAction(0.8f, true);
                    striker.BattingSwing(0.62f, 1, -1f);
                    ballGo.transform.position = new Vector3(-9f, 2.2f, 2f);
                    pose = CameraDirector.BroadcastWide(ballGo.transform.position,
                        CurrentStadium.BoundaryX, CurrentStadium.BoundaryZ, 0.5f);
                    break;
                case "boundary":
                    bowler.BowlingAction(0.8f, true);
                    striker.BattingSwing(0.8f, 1, -1f);
                    ballGo.transform.position = new Vector3(-34f, 0.4f, 30f);
                    if (fielders.Count > 8)
                    {
                        fielders[8].transform.position = new Vector3(-29f, 0, 26f);
                        fielders[8].MoveTowards(new Vector3(-34f, 0, 30f), 0.016f, 7f);
                    }
                    pose = CameraDirector.BoundaryChase(ballGo.transform.position,
                        CurrentStadium.BoundaryX, CurrentStadium.BoundaryZ);
                    break;
                case "wicket":
                    bowler.transform.position = new Vector3(0.5f, 0, -10.9f);
                    bowler.BowlerCelebrate(0.6f); keeper.Celebrate(0.6f);
                    ballGo.transform.position = new Vector3(0.1f, 0.5f, 9.6f);
                    pose = CameraDirector.Celebration(2.2f);
                    break;
                case "batting":
                    bowler.transform.position = new Vector3(0.5f, 0, -10.9f);
                    bowler.BowlingAction(0.62f, false);
                    ballGo.transform.position = new Vector3(0.15f, 1.3f, -6f);
                    pose = CameraDirector.BehindBowler(true, ballGo.transform.position, 0.5f);
                    break;
                case "pitch":
                    bowler.transform.position = new Vector3(0.5f, 0, -10.9f);
                    bowler.BowlingAction(0.55f, false);
                    ballGo.transform.position = new Vector3(0.1f, 0.3f, 5.5f);
                    StadiumBuilder.SetPitchWear(0.65f, 0.1f);
                    pose = new CamPose(new Vector3(3.6f, 1.9f, -3.5f),
                        new Vector3(-0.2f, 0.1f, 8.5f), 42f);
                    break;
                default: // broadcast idle
                    bowler.transform.position = new Vector3(0.6f, 0, -24f);
                    bowler.Idle(0.4f);
                    pose = CameraDirector.BroadcastIdle(0.5f);
                    break;
            }
            cam.transform.position = pose.Pos;
            camLook = pose.Look;
            cam.transform.LookAt(pose.Look);
            camFov = pose.Fov; cam.fieldOfView = pose.Fov;
            Debug.Log("TC_CAMERA_SHOT kind=" + kind + " stadium=" + CurrentStadium.Name
                + " pos=" + pose.Pos + " fov=" + pose.Fov.ToString("0.0"));
        }
        public void DebugShowPhase6(string kind)
        {
            if (kind == "teams") OpenTeamSelect();
            else if (kind == "league")
            {
                if (modeSave.league == null)
                {
                    modeSave.league = LeagueState.Create(teams.Length);
                    int f0 = modeSave.league.NextFixtureFor(userTeamIdx);
                    if (f0 >= 0) modeSave.league.RecordResult(f0, userTeamIdx, teams[userTeamIdx].shortName + " won by 6 wickets");
                }
                activeMode = 3; OpenModes();
            }
            else if (kind == "career")
            {
                if (modeSave.career == null)
                    modeSave.career = new CareerProfile { Name = "Arham Vale", Role = "All-rounder",
                        Style = "Right-arm fast", TeamIdx = userTeamIdx, Xp = 420, Level = 2, Batting = 66, Bowling = 41, Matches = 3,
                        Runs = 186, Wickets = 11, HighScore = 74 };
                OpenCareer();
            }
            else if (kind == "intro") ShowBroadcastIntro("WTC LEAGUE • " + SlotTeam(0).shortName + " v " + SlotTeam(1).shortName);
            Debug.Log("TC_PHASE6 screenshot kind=" + kind + " " + Phase6Summary);
        }

    }
}
