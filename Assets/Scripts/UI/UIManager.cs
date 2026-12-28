using System;
using UnityEngine;
using UnityEngine.UI;
using TestCricket.Data;
using TestCricket.Core;

namespace TestCricket.UI
{
    /// Premium broadcast-style UI built in code: splash, menu, HUD, pause, settings, summary.
    public class UIManager : MonoBehaviour
    {
        public static readonly Color Ink = new Color(0.04f, 0.07f, 0.12f, 0.92f);
        public static readonly Color Accent = new Color(0.05f, 0.78f, 0.55f);
        public static readonly Color Gold = new Color(0.95f, 0.75f, 0.25f);
        public GameObject MenuPanel, HudPanel, PausePanel, SummaryPanel, SettingsPanel, ShotPanel, BowlPanel, StadiumPanel, StatsPanel, RunPanel;
        public GameObject TossPanel, XiPanel, BreakPanel, ScorecardPanel;
        public GameObject FieldPanel, CommentaryPanel, PlayerCardPanel, TourPanel;
        public GameObject ModesPanel, TeamPanel, XiEditorPanel, CareerPanel, IntroPanel;
        public GameObject DrsPanel, NetsPanel;
        public GameObject SplashPanel, LoadingPanel;
        public Text TourCaptionText;
        public Text PlayerCardTitle, PlayerCardBody; Image playerCardStripe; float playerCardTimer;
        // v2.1.0 broadcast: score-bug accent, name-plate kicker/slide, replay wipe.
        Image scoreBugStripe, scoreBugRule; Text playerCardKicker;
        float playerCardAge; GameObject wipePanel; Text wipeLabel; float wipeTimer = -1f;
        Image[] wipeBars;
        public static float WipeX01(float t01)
        { t01 = Mathf.Clamp01(t01); return t01 * t01 * (3f - 2f * t01); }
        public Text SituationText, FieldTitleText, CommentaryFeedText;
        public Text ContextText, TossText, XiText, BreakTitle, BreakText, ScorecardText;
        Button[] breakBtns; Text[] breakBtnLabels; Button continueBtn; Text continueLabel;
        Button declareBtn, newBallBtn; Button[] fieldBtns; Text customLabel, customOversBtnLabel;
        public Text ScoreText, DetailText, OverText, MessageText, CommentaryText, SummaryText, MeterLabel;
        public Image MeterFill, TimingFill;
        public Action OnPlay, OnPracticeBat, OnPracticeBowl, OnResume, OnRestart, OnMenu, OnPause;
        public Action<int> OnShotSelect; public Action OnHit; public Action<int> OnDeliverySelect; public Action OnBowl;
        public Action<int> OnQuality; public Action<float> OnVolume; public Action<int> OnCameraMode;
        public Action<float> OnCameraZoom; Slider camZoomSlider; Text camZoomLabel;
        public Action OnRun, OnCancelRun; public Action<int> OnDifficulty; public Action OnShowStats;
        public Action<int> OnStadiumPreview; public Action OnStadiumConfirm, OnStadiumsBrowse;
        public Action OnFullTest, OnCustomTest, OnContinueMatch, OnCustomOversCycle;
        public Action<bool> OnTossCall; public Action<bool> OnTossChoice; public Action OnTossContinue;
        public Action OnStartMatchFromXi;
        public Action OnDeclare, OnTakeNewBall, OnShowScorecard;
        public Action<int> OnFieldPreset; public Action<int> OnScorecardInnings;
        public Action OnShowFieldEditor, OnShowCommentary, OnChangeBowler, OnMoveFielder;
        public Action OnStadiumTour, OnTourNext, OnTourExit;
        public Action<int> OnFieldEditorPreset;
        // Phase 6 modes / teams / career / audio channels
        public Action OnOpenModes, OnOpenTeamSelect, OnOpenXiEditor, OnStartSeries, OnStartTournament;
        public Action OnStartLeague, OnOpenCareer, OnContinueMode, OnIntroContinue;
        public Action<int> OnPickUserTeam, OnPickOppTeam, OnToggleXiPlayer, OnChannelVolume;
        public Action OnConfirmTeams, OnAutoXi, OnClearXi, OnConfirmXi;
        public Action OnCareerName, OnCareerRole, OnCareerStyle, OnCareerTeam, OnCareerStart;
        // Phase 7: DRS, nets, performance settings
        public Action OnDrsReview, OnDrsAccept, OnOpenNets, OnFpsToggle, OnFpsCap;
        public Action<int> OnNetDrill;
        Button[] qualityBtns; Text fpsToggleLabel, fpsCapLabel;
        Button[] stadiumBtns; Color[] stadiumBtnCols; Text stadiumPendingText; int stadiumSelected;
        Button[] shotBtns, bowlBtns, diffBtns, camBtns; Text[] channelBtnLabels;
        Text fieldNameText; Button[] fieldEditorBtns;
        Button runBtn, cancelBtn; Text runPromptText;
        Font font;
        Material uiMaterial;
        Transform rootCanvasTransform;
        public Text HintText;
        // v1.0.0 splash / loading state
        float splashElapsed, splashDuration = 1.6f;
        Graphic[] splashGraphics; Color[] splashBaseCols;
        Text loadingStatusText, loadingTipText, loadingPctText; Image loadingFill;
        float loadingProgress, loadingTipTimer; int loadingTipIdx;
        bool drsHidHud, drsHidMenu, fieldHidPause;
        static readonly string[] LoadingTips =
        {
            "TIP: Leave the ball outside off stump early — the new ball swings most in the first overs.",
            "TIP: Bowl a fuller length when the pitch is green; seam movement beats raw pace.",
            "TIP: A yorker is hardest to score off at the death — aim at the base of the stumps.",
            "TIP: Rotate the strike against spin. A single a ball keeps the scoreboard moving.",
            "TIP: Set a slip cordon for the new ball, then spread the field as it softens.",
            "TIP: Watch the bowler's wrist — a scrambled seam usually means a slower ball.",
            "TIP: In a chase, wickets in hand matter more than boundaries in the first session."
        };

        void Awake()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Font.CreateDynamicFontFromOSFont(new[] { "Roboto", "Arial", "sans-serif" }, 32);
            // Explicit UI material from Resources so the UI/Default shader can
            // never be stripped from the player build (same trap as URP Lit).
            uiMaterial = Resources.Load<Material>("Materials/UIDefaultBase");
            Input.simulateMouseWithTouches = true;
            var canvasGo = new GameObject("Canvas");
            var canvas = canvasGo.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            rootCanvasTransform = canvasGo.transform;
            var es = new GameObject("EventSystem");
            es.AddComponent<UnityEngine.EventSystems.EventSystem>();
            // Input System module: native touch handling on Android.
            var module = es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            module.AssignDefaultActions();
            BuildMenu(canvasGo.transform); BuildStadiumSelect(canvasGo.transform); BuildHud(canvasGo.transform); BuildPause(canvasGo.transform);
            BuildSummary(canvasGo.transform); BuildSettings(canvasGo.transform); BuildStats(canvasGo.transform);
            BuildToss(canvasGo.transform); BuildXi(canvasGo.transform); BuildBreak(canvasGo.transform); BuildScorecard(canvasGo.transform);
            BuildFieldEditor(canvasGo.transform); BuildCommentary(canvasGo.transform); BuildPlayerCard(canvasGo.transform); BuildBroadcastWipe(canvasGo.transform);
            BuildTour(canvasGo.transform); BuildModes(canvasGo.transform); BuildTeamSelect(canvasGo.transform);
            BuildXiEditor(canvasGo.transform); BuildCareer(canvasGo.transform); BuildIntro(canvasGo.transform);
            BuildDrs(canvasGo.transform); BuildNets(canvasGo.transform);
            BuildSplash(canvasGo.transform); BuildLoading(canvasGo.transform);
            ApplyModalSorting();
            ShowMenu();
            ShowSplash();
        }
        Image Panel(Transform parent, string name, Color col)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false);
            var img = g.AddComponent<Image>(); img.color = col;
            if (uiMaterial != null) img.material = uiMaterial;
            var rt = g.GetComponent<RectTransform>(); rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero; return img;
        }
        Text Label(Transform parent, string text, int size, Color col, Vector2 anchor, Vector2 pos, TextAnchor align = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Bold)
        {
            var g = new GameObject("Label"); g.transform.SetParent(parent, false);
            var t = g.AddComponent<Text>(); t.font = font; t.text = text; t.fontSize = size; t.color = col;
            t.alignment = align; t.fontStyle = style; t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.raycastTarget = false; // labels never block button touches
            var rt = g.GetComponent<RectTransform>(); rt.anchorMin = rt.anchorMax = anchor; rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(1400, size * 1.6f); return t;
        }
        Button Btn(Transform parent, string text, Vector2 anchor, Vector2 pos, Vector2 size, Color col, Action onClick, int fontSize = 40)
        {
            var g = new GameObject("Btn_" + text); g.transform.SetParent(parent, false);
            var img = g.AddComponent<Image>(); img.color = col; img.raycastTarget = true;
            if (uiMaterial != null) img.material = uiMaterial;
            var b = g.AddComponent<Button>(); b.targetGraphic = img; b.interactable = true;
            var rt = g.GetComponent<RectTransform>(); rt.anchorMin = rt.anchorMax = anchor; rt.anchoredPosition = pos; rt.sizeDelta = size;
            Label(g.transform, text, fontSize, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero);
            if (onClick != null) b.onClick.AddListener(() => onClick());
            return b;
        }
        // ---- v1.0.0 modal sorting (fixes panel bleed-through) ----
        // Root canvas sortingOrder is 100. Every full-screen modal gets its
        // own nested Canvas with overrideSorting + a dedicated GraphicRaycaster,
        // so it always renders (and raycasts) above the root canvas no matter
        // what sibling order / SetAsLastSibling calls happen underneath.
        // No CanvasScaler is added to nested canvases: a child canvas inherits
        // the root canvas scaleFactor (driven by the root CanvasScaler), and a
        // scaler on a non-root canvas is ignored. Anchors/sizes are unchanged.
        void MakeModal(GameObject panel, int sortingOrder)
        {
            if (panel == null) return;
            var cv = panel.GetComponent<Canvas>();
            if (cv == null) cv = panel.AddComponent<Canvas>();
            cv.overrideSorting = true;
            cv.sortingOrder = sortingOrder;
            if (panel.GetComponent<GraphicRaycaster>() == null)
                panel.AddComponent<GraphicRaycaster>();
        }
        void ApplyModalSorting()
        {
            // Descending priority; DRS is the topmost gameplay modal.
            // Splash sits just above the root canvas (boot only, tap to skip);
            // loading covers everything except the error overlay (900).
            MakeModal(SplashPanel, 330);
            MakeModal(IntroPanel, 340);
            MakeModal(TossPanel, 350);
            MakeModal(FieldPanel, 360);
            MakeModal(XiPanel, 370);
            MakeModal(BreakPanel, 380);
            MakeModal(SummaryPanel, 390);
            MakeModal(PausePanel, 400);
            MakeModal(CareerPanel, 410);
            MakeModal(XiEditorPanel, 420);
            MakeModal(TeamPanel, 430);
            MakeModal(ModesPanel, 440);
            MakeModal(CommentaryPanel, 450);
            MakeModal(ScorecardPanel, 460);
            MakeModal(StatsPanel, 470);
            MakeModal(NetsPanel, 480);
            MakeModal(SettingsPanel, 490);
            MakeModal(DrsPanel, 500);
            MakeModal(LoadingPanel, 510);
            // Non-modal by design (root canvas, stadium visible behind):
            // MenuPanel, HudPanel, StadiumPanel, TourPanel, PlayerCardPanel.
        }
        // Plain coloured rect (vector-style logo building block; no sprites,
        // so nothing can be stripped from the player build).
        Image Rect(Transform parent, Vector2 pos, Vector2 size, Color col, float rotZ = 0f)
        {
            var g = new GameObject("Rect"); g.transform.SetParent(parent, false);
            var img = g.AddComponent<Image>(); img.color = col; img.raycastTarget = false;
            if (uiMaterial != null) img.material = uiMaterial;
            var rt = g.GetComponent<RectTransform>(); rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            if (rotZ != 0f) rt.localRotation = Quaternion.Euler(0, 0, rotZ);
            return img;
        }
        /// Original TEST CRICKET mark, built procedurally: layered gold/green/
        /// ink diamond shield, three stumps + bails, red ball with seam arc.
        /// Designed in a 240x240 box; `size` is the container size in ref px
        /// (visual diamond diagonal is ~212/240 of it).
        GameObject BuildLogo(Transform parent, Vector2 anchor, Vector2 pos, float size)
        {
            var g = new GameObject("Logo"); g.transform.SetParent(parent, false);
            var rt = g.AddComponent<RectTransform>(); rt.anchorMin = rt.anchorMax = anchor;
            rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(size, size);
            float s = size / 240f;
            var ink = new Color(0.04f, 0.07f, 0.12f, 1f);
            var green = new Color(0.02f, 0.34f, 0.21f, 1f);
            Rect(g.transform, new Vector2(0, 6) * s, new Vector2(150, 150) * s, Gold, 45f);
            Rect(g.transform, new Vector2(0, 6) * s, new Vector2(136, 136) * s, ink, 45f);
            Rect(g.transform, new Vector2(0, 6) * s, new Vector2(122, 122) * s, green, 45f);
            Rect(g.transform, new Vector2(0, 6) * s, new Vector2(108, 108) * s, ink, 45f);
            // stumps + bails
            var stumpCol = new Color(0.98f, 0.85f, 0.55f, 1f);
            foreach (float x in new[] { -30f, 0f, 30f })
                Rect(g.transform, new Vector2(x, -8) * s, new Vector2(13, 86) * s, stumpCol);
            Rect(g.transform, new Vector2(-15, 40) * s, new Vector2(21, 7) * s, Gold, -8f);
            Rect(g.transform, new Vector2(15, 40) * s, new Vector2(21, 7) * s, Gold, 8f);
            // ball (red diamond) with white seam arc, upper right
            Rect(g.transform, new Vector2(54, 54) * s, new Vector2(47, 47) * s,
                new Color(0.78f, 0.16f, 0.14f, 1f), 45f);
            foreach (var o in new[] { new Vector2(5, -16), new Vector2(9, -8),
                     new Vector2(10, 0), new Vector2(9, 8), new Vector2(5, 16) })
                Rect(g.transform, (new Vector2(54, 54) + o) * s, new Vector2(5.5f, 5.5f) * s,
                    Color.white, 45f);
            // base bars + side studs
            Rect(g.transform, new Vector2(0, -62) * s, new Vector2(84, 10) * s, Gold);
            Rect(g.transform, new Vector2(0, -77) * s, new Vector2(56, 8) * s, Accent);
            Rect(g.transform, new Vector2(-64, -34) * s, new Vector2(14, 14) * s, Gold, 45f);
            Rect(g.transform, new Vector2(64, -34) * s, new Vector2(14, 14) * s, Gold, 45f);
            return g;
        }
        void BuildMenu(Transform c)
        {
            MenuPanel = Panel(c, "Menu", new Color(0.03f, 0.06f, 0.10f, 0.45f)).gameObject;
            // v1.0.0 layout (ref 1920x1080). Rows are pitched for the worst
            // case under matchWidthOrHeight=0.5: at 21:9 the effective canvas
            // height shrinks to ~942 ref px, so fixed-height rows keep >=2px
            // gaps there, >=4px at 20:9 (~966), >=14px at 16:9. All buttons
            // are >=74 ref px tall. Side pairs span 1350 of 1920 ref width.
            BuildLogo(MenuPanel.transform, new Vector2(0.5f, 0.918f), Vector2.zero, 118f);
            Label(MenuPanel.transform, "TEST  CRICKET", 84, Color.white, new Vector2(0.5f, 0.802f), Vector2.zero);
            Label(MenuPanel.transform, "AUTHENTIC  TEST  MATCH  CRICKET", 29, Gold, new Vector2(0.5f, 0.728f), Vector2.zero);
            continueBtn = Btn(MenuPanel.transform, "▶  CONTINUE MATCH", new Vector2(0.5f, 0.652f), Vector2.zero, new Vector2(760, 74), new Color(0.85f, 0.55f, 0.08f, 0.98f), () => OnContinueMatch?.Invoke(), 42);
            continueBtn.gameObject.name = "Btn_CONTINUE MATCH";
            Btn(MenuPanel.transform, "▶  QUICK TEST MATCH", new Vector2(0.5f, 0.566f), Vector2.zero, new Vector2(760, 84), Accent, () => OnPlay?.Invoke(), 46);
            Btn(MenuPanel.transform, "FULL TEST — 5 DAYS", new Vector2(0.5f, 0.480f), new Vector2(-345, 0), new Vector2(660, 74), new Color(0.10f, 0.30f, 0.42f, 0.97f), () => OnFullTest?.Invoke(), 38);
            var customBtn = Btn(MenuPanel.transform, "CUSTOM TEST", new Vector2(0.5f, 0.480f), new Vector2(345, 0), new Vector2(660, 74), new Color(0.28f, 0.18f, 0.42f, 0.97f), () => OnCustomTest?.Invoke(), 38);
            customLabel = customBtn.GetComponentInChildren<Text>();
            SetCustomOversLabel(PlayerPrefs.GetInt("tc_custom_overs", 20));
            Btn(MenuPanel.transform, "BATTING PRACTICE", new Vector2(0.5f, 0.397f), new Vector2(-345, 0), new Vector2(660, 74), new Color(0.10f, 0.22f, 0.36f, 0.97f), () => OnPracticeBat?.Invoke(), 36);
            Btn(MenuPanel.transform, "BOWLING PRACTICE", new Vector2(0.5f, 0.397f), new Vector2(345, 0), new Vector2(660, 74), new Color(0.10f, 0.22f, 0.36f, 0.97f), () => OnPracticeBowl?.Invoke(), 36);
            Btn(MenuPanel.transform, "🏟  STADIUMS", new Vector2(0.5f, 0.314f), new Vector2(-345, 0), new Vector2(660, 74), new Color(0.35f, 0.22f, 0.08f, 0.97f), () => OnStadiumsBrowse?.Invoke(), 36);
            Btn(MenuPanel.transform, "SETTINGS", new Vector2(0.5f, 0.314f), new Vector2(345, 0), new Vector2(660, 74), new Color(0.16f, 0.18f, 0.22f, 0.97f), () => { SettingsPanel.SetActive(true); }, 36);
            Btn(MenuPanel.transform, "MODES & TEAMS", new Vector2(0.5f, 0.231f), new Vector2(-345, 0), new Vector2(660, 74), new Color(0.42f, 0.20f, 0.48f, 0.97f), () => OnOpenModes?.Invoke(), 38);
            Btn(MenuPanel.transform, "STADIUM TOUR", new Vector2(0.5f, 0.231f), new Vector2(345, 0), new Vector2(660, 74), new Color(0.06f, 0.42f, 0.48f, 0.97f), () => OnStadiumTour?.Invoke(), 38);
            Label(MenuPanel.transform, "Quick = 20 ov/innings, 4 innings  •  Full = 5 days, 90 ov/day, sessions, follow-on 200", 27, Color.white, new Vector2(0.5f, 0.148f), Vector2.zero);
            Label(MenuPanel.transform, "v2.1.0  •  Player + animation  •  Broadcast  •  7 stadiums  •  DRS", 27, new Color(1, 1, 1, 0.85f), new Vector2(0.5f, 0.068f), Vector2.zero, TextAnchor.MiddleCenter, FontStyle.Normal);
            continueBtn.gameObject.SetActive(false);
        }
        public void SetContinueVisible(bool show, string label)
        {
            if (continueBtn == null) return;
            continueBtn.gameObject.SetActive(show);
            var t = continueBtn.GetComponentInChildren<Text>();
            if (t != null && !string.IsNullOrEmpty(label)) t.text = label;
        }
        public void SetCustomOversLabel(int overs)
        {
            if (customLabel != null) customLabel.text = "CUSTOM TEST — " + overs + " OV/INN";
            if (customOversBtnLabel != null) customOversBtnLabel.text = "CUSTOM OVERS: " + overs + " (tap to change)";
        }
        Text WrapLabel(Transform parent, string text, int size, Color col, Vector2 pos, Vector2 sizeDelta,
            FontStyle style = FontStyle.Normal)
        {
            var g = new GameObject("WrapLabel"); g.transform.SetParent(parent, false);
            var t = g.AddComponent<Text>(); t.font = font; t.text = text; t.fontSize = size; t.color = col;
            t.alignment = TextAnchor.MiddleCenter; t.fontStyle = style;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var rt = g.GetComponent<RectTransform>(); rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = sizeDelta; return t;
        }
        static string Dots(float mul)
        {
            int n = Mathf.Clamp(Mathf.RoundToInt((mul - 0.6f) / 0.25f), 1, 5);
            return new string('●', n) + new string('○', 5 - n);
        }
        void BuildStadiumSelect(Transform c)
        {
            // v1.2.0: 7 stadiums in two rows (4 + 3) of 430x304 cards.
            // Ref canvas 1920x1080, matchWidthOrHeight=0.5, so at 21:9 the
            // effective height is ~942 ref px: title/pending anchors are
            // pushed up and card rows are centre-anchored with fixed
            // offsets, which keeps >=11px clearances there and more at
            // 20:9/16:9. Card pitch 452 leaves a 22px gutter (3px when the
            // selected card scales to 1.045); outer card edges sit at
            // +/-893 of +/-960. Row centres +174/-146 give a 16px row
            // gutter (3px scaled). BACK/PLAY HERE sit clear below row 2.
            StadiumPanel = Panel(c, "StadiumSelect", new Color(0.02f, 0.05f, 0.09f, 0.62f)).gameObject;
            Label(StadiumPanel.transform, "CHOOSE  YOUR  STADIUM", 68, Color.white, new Vector2(0.5f, 0.95f), Vector2.zero);
            stadiumPendingText = Label(StadiumPanel.transform, "", 32, Gold, new Vector2(0.5f, 0.875f), Vector2.zero);
            var defs = StadiumDatabase.All;
            stadiumBtns = new Button[defs.Length]; stadiumBtnCols = new Color[defs.Length];
            const int Cols = 4;
            const float CardW = 430f, CardH = 304f, PitchX = 452f;
            for (int i = 0; i < defs.Length; i++)
            {
                int idx = i; var d = defs[i];
                var baseCol = new Color(d.Fascia.r, d.Fascia.g, d.Fascia.b, 0.96f);
                stadiumBtnCols[i] = baseCol;
                int row = i / Cols;
                int inRow = Mathf.Min(Cols, defs.Length - row * Cols);
                float x = (i % Cols - (inRow - 1) * 0.5f) * PitchX;
                float y = row == 0 ? 174f : -146f;
                var btn = Btn(StadiumPanel.transform, "", new Vector2(0.5f, 0.5f), new Vector2(x, y),
                    new Vector2(CardW, CardH), baseCol, () => OnStadiumPreview?.Invoke(idx), 30);
                btn.gameObject.name = "StadiumCard_" + d.Id;
                WrapLabel(btn.transform, d.Name.ToUpperInvariant(), 34, Color.white,
                    new Vector2(0, 114), new Vector2(396, 76), FontStyle.Bold);
                WrapLabel(btn.transform, d.Descriptor, 22, new Color(1, 1, 1, 0.88f),
                    new Vector2(0, 40), new Vector2(392, 78));
                WrapLabel(btn.transform, d.PitchTrait, 24, Gold,
                    new Vector2(0, -28), new Vector2(392, 58), FontStyle.Bold);
                WrapLabel(btn.transform,
                    "Straight " + Mathf.RoundToInt(d.StraightBoundary) + "m - Square " + Mathf.RoundToInt(d.SquareBoundary) +
                    "m - Cap " + d.Capacity + "\n" +
                    "Bounce " + Dots(d.BounceMul) + "  Swing " + Dots(d.SwingMul) +
                    "\nSeam   " + Dots(d.SeamMul) + "  Spin  " + Dots(d.SpinMul),
                    21, new Color(1, 1, 1, 0.92f), new Vector2(0, -106), new Vector2(404, 80));
                stadiumBtns[i] = btn;
            }
            Btn(StadiumPanel.transform, "◀  BACK", new Vector2(0.5f, 0.105f), new Vector2(-560, 0),
                new Vector2(340, 92), new Color(0.16f, 0.18f, 0.22f, 0.97f), () => ShowMenu(), 38);
            Btn(StadiumPanel.transform, "▶  PLAY HERE", new Vector2(0.5f, 0.105f), new Vector2(240, 0),
                new Vector2(620, 96), Accent, () => OnStadiumConfirm?.Invoke(), 50);
            StadiumPanel.SetActive(false);
        }
        public void ShowStadiumSelect(string pendingText, int selected)
        {
            HidePhase6Panels(); HideMatchPanels(); HideSplash();
            MenuPanel.SetActive(false); HudPanel.SetActive(false);
            PausePanel.SetActive(false); SummaryPanel.SetActive(false);
            if (TourPanel != null) TourPanel.SetActive(false);
            StadiumPanel.SetActive(true);
            if (stadiumPendingText != null) stadiumPendingText.text = pendingText;
            SetStadiumSelected(selected);
        }
        public void SetStadiumSelected(int idx)
        {
            stadiumSelected = idx;
            if (stadiumBtns == null) return;
            for (int i = 0; i < stadiumBtns.Length; i++)
            {
                var img = stadiumBtns[i].GetComponent<Image>();
                img.color = i == idx ? Accent : stadiumBtnCols[i];
                stadiumBtns[i].transform.localScale = i == idx ? Vector3.one * 1.045f : Vector3.one;
            }
        }
        void BuildHud(Transform c)
        {
            HudPanel = new GameObject("HUD"); HudPanel.transform.SetParent(c, false);
            var rt = HudPanel.AddComponent<RectTransform>(); rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            // score bug bottom-left
            var bug = Panel(HudPanel.transform, "ScoreBug", Ink);
            var brt = bug.GetComponent<RectTransform>(); brt.anchorMin = brt.anchorMax = new Vector2(0f, 0f);
            brt.anchoredPosition = new Vector2(356, 92); brt.sizeDelta = new Vector2(684, 154);
            var stripe = Panel(bug.transform, "Stripe", Accent);
            var srt = stripe.GetComponent<RectTransform>(); srt.anchorMin = srt.anchorMax = new Vector2(0f, 0.5f);
            srt.anchoredPosition = new Vector2(6, 0); srt.sizeDelta = new Vector2(12, 150);
            scoreBugStripe = stripe; stripe.raycastTarget = false;
            var rule = Panel(bug.transform, "TopRule", Gold);
            var rrt3 = rule.GetComponent<RectTransform>(); rrt3.anchorMin = rrt3.anchorMax = new Vector2(0.5f, 1f);
            rrt3.anchoredPosition = new Vector2(0, -3); rrt3.sizeDelta = new Vector2(684, 6);
            scoreBugRule = rule; rule.raycastTarget = false;
            var live = Label(bug.transform, "● LIVE", 24, new Color(1f, 0.35f, 0.30f),
                new Vector2(1f, 0.5f), new Vector2(-58, -32), TextAnchor.MiddleRight);
            live.GetComponent<RectTransform>().sizeDelta = new Vector2(140, 36);
            ScoreText = Label(bug.transform, "EMR 0/0", 54, Color.white, new Vector2(0.5f, 0.68f), new Vector2(16, 0), TextAnchor.MiddleLeft);
            ScoreText.GetComponent<RectTransform>().sizeDelta = new Vector2(560, 84);
            DetailText = Label(bug.transform, "", 31, new Color(1, 1, 1, 0.85f), new Vector2(0.5f, 0.33f), new Vector2(16, 0), TextAnchor.MiddleLeft, FontStyle.Normal);
            DetailText.GetComponent<RectTransform>().sizeDelta = new Vector2(560, 48);
            OverText = Label(HudPanel.transform, "", 40, Gold, new Vector2(0f, 0f), new Vector2(330, 202), TextAnchor.MiddleLeft);
            OverText.GetComponent<RectTransform>().sizeDelta = new Vector2(620, 56);
            ContextText = Label(HudPanel.transform, "", 32, Gold, new Vector2(0f, 0f), new Vector2(566, 254), TextAnchor.MiddleLeft);
            ContextText.GetComponent<RectTransform>().sizeDelta = new Vector2(1100, 48);
            SituationText = Label(HudPanel.transform, "", 29, new Color(0.75f, 0.95f, 0.85f), new Vector2(0f, 0f), new Vector2(641, 298), TextAnchor.MiddleLeft, FontStyle.Normal);
            SituationText.GetComponent<RectTransform>().sizeDelta = new Vector2(1250, 44);
            foreach (var t in new[] { OverText, ContextText, SituationText })
            {
                var sh = t.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color(0, 0, 0, 0.85f);
                sh.effectDistance = new Vector2(2.5f, -2.5f);
            }
            CommentaryText = Label(HudPanel.transform, "", 34, Color.white, new Vector2(0.5f, 0.94f), Vector2.zero, TextAnchor.MiddleCenter, FontStyle.Italic);
            var csh = CommentaryText.gameObject.AddComponent<Shadow>();
            csh.effectColor = new Color(0, 0, 0, 0.85f); csh.effectDistance = new Vector2(2.5f, -2.5f);
            HintText = Label(HudPanel.transform, "", 36, Gold, new Vector2(0.5f, 0.885f), Vector2.zero);
            MessageText = Label(HudPanel.transform, "", 84, Gold, new Vector2(0.5f, 0.62f), Vector2.zero);
            Btn(HudPanel.transform, "II", new Vector2(1f, 1f), new Vector2(-70, -60), new Vector2(84, 72), Ink, () => OnPause?.Invoke(), 36);
            // timing meter (batting) top-right area
            var meterBg = Panel(HudPanel.transform, "TimingBg", new Color(0, 0, 0, 0.55f));
            var mrt = meterBg.GetComponent<RectTransform>(); mrt.anchorMin = mrt.anchorMax = new Vector2(1f, 0f);
            mrt.anchorMin = mrt.anchorMax = new Vector2(1f, 1f); mrt.anchoredPosition = new Vector2(-330, -150); mrt.sizeDelta = new Vector2(560, 26);
            TimingFill = Panel(meterBg.transform, "TimingFill", Accent);
            var trt = TimingFill.GetComponent<RectTransform>(); trt.anchorMin = new Vector2(0, 0); trt.anchorMax = new Vector2(0, 1);
            trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
            MeterLabel = Label(HudPanel.transform, "", 28, Color.white, new Vector2(1f, 1f), new Vector2(-330, -112), TextAnchor.MiddleCenter, FontStyle.Normal);
            // shot buttons bottom-right: two rows of four (Phase 2 shot set)
            ShotPanel = new GameObject("Shots"); ShotPanel.transform.SetParent(HudPanel.transform, false);
            var srt2 = ShotPanel.AddComponent<RectTransform>(); srt2.anchorMin = Vector2.zero; srt2.anchorMax = Vector2.one; srt2.offsetMin = srt2.offsetMax = Vector2.zero;
            string[] shots = { "DEFEND", "DRIVE", "CUT", "PULL/HOOK", "SWEEP", "LATE CUT", "ON DRIVE", "LOFT" };
            shotBtns = new Button[8];
            for (int i = 0; i < 8; i++)
            {
                int idx = i; int row = i / 4, col = i % 4;
                shotBtns[i] = Btn(ShotPanel.transform, shots[i], new Vector2(1f, 0f),
                    new Vector2(-132 - (3 - col) * 238, 92 + row * 122), new Vector2(224, 108),
                    new Color(0.08f, 0.16f, 0.26f, 0.94f), () => OnShotSelect?.Invoke(idx), 30);
            }
            Btn(ShotPanel.transform, "HIT", new Vector2(1f, 0f), new Vector2(-150, 420), new Vector2(240, 150), Accent, () => OnHit?.Invoke(), 64);
            // manual running controls (shown while ball is in play)
            RunPanel = new GameObject("RunControls"); RunPanel.transform.SetParent(HudPanel.transform, false);
            var rrt = RunPanel.AddComponent<RectTransform>(); rrt.anchorMin = Vector2.zero; rrt.anchorMax = Vector2.one; rrt.offsetMin = rrt.offsetMax = Vector2.zero;
            runPromptText = Label(RunPanel.transform, "", 44, Gold, new Vector2(0.5f, 0.80f), Vector2.zero);
            runBtn = Btn(RunPanel.transform, "RUN ▶", new Vector2(0f, 0f), new Vector2(215, 330), new Vector2(340, 150),
                new Color(0.10f, 0.62f, 0.28f, 0.97f), () => OnRun?.Invoke(), 60);
            cancelBtn = Btn(RunPanel.transform, "✕ CANCEL", new Vector2(0f, 0f), new Vector2(215, 500), new Vector2(340, 110),
                new Color(0.62f, 0.16f, 0.14f, 0.97f), () => OnCancelRun?.Invoke(), 42);
            RunPanel.SetActive(false);
            // bowling buttons: two rows of four (Phase 2 delivery set)
            BowlPanel = new GameObject("Bowling"); BowlPanel.transform.SetParent(HudPanel.transform, false);
            var brt2 = BowlPanel.AddComponent<RectTransform>(); brt2.anchorMin = Vector2.zero; brt2.anchorMax = Vector2.one; brt2.offsetMin = brt2.offsetMax = Vector2.zero;
            string[] dels = { "FAST", "SWING", "OFF-SPIN", "LEG-SPIN", "YORKER", "BOUNCER", "SLOWER", "VARIATION" };
            bowlBtns = new Button[8];
            for (int i = 0; i < 8; i++)
            {
                int idx = i; int row = i / 4, col = i % 4;
                bowlBtns[i] = Btn(BowlPanel.transform, dels[i], new Vector2(1f, 0f),
                    new Vector2(-132 - (3 - col) * 238, 92 + row * 122), new Vector2(224, 108),
                    new Color(0.08f, 0.16f, 0.26f, 0.94f), () => OnDeliverySelect?.Invoke(idx), 30);
            }
            Btn(BowlPanel.transform, "BOWL", new Vector2(1f, 0f), new Vector2(-150, 420), new Vector2(240, 150), new Color(0.78f, 0.22f, 0.18f), () => OnBowl?.Invoke(), 56);
            Btn(BowlPanel.transform, "FIELD EDITOR", new Vector2(0f, 1f),
                new Vector2(215, -90), new Vector2(360, 92),
                new Color(0.35f, 0.22f, 0.08f, 0.96f), () => OnShowFieldEditor?.Invoke(), 34);
            fieldNameText = Label(BowlPanel.transform, "Field: BALANCED", 30, Gold,
                new Vector2(0f, 1f), new Vector2(215, -165), TextAnchor.MiddleCenter);
            fieldNameText.GetComponent<RectTransform>().sizeDelta = new Vector2(420, 44);
            // accuracy meter reuse TimingFill
            HudPanel.SetActive(false);
        }
        void BuildPause(Transform c)
        {
            PausePanel = Panel(c, "Pause", new Color(0.02f, 0.04f, 0.07f, 1f)).gameObject;
            Label(PausePanel.transform, "PAUSED", 76, Color.white, new Vector2(0.5f, 0.88f), Vector2.zero);
            Btn(PausePanel.transform, "RESUME", new Vector2(0.5f, 0.765f), Vector2.zero, new Vector2(560, 84), Accent, () => OnResume?.Invoke(), 40);
            Btn(PausePanel.transform, "SCORECARD", new Vector2(0.5f, 0.66f), new Vector2(-300, 0), new Vector2(560, 80), new Color(0.10f, 0.22f, 0.36f), () => OnShowScorecard?.Invoke(), 36);
            Btn(PausePanel.transform, "WAGON WHEEL / PITCH MAP", new Vector2(0.5f, 0.66f), new Vector2(300, 0), new Vector2(560, 80), new Color(0.10f, 0.22f, 0.36f), () => OnShowStats?.Invoke(), 32);
            declareBtn = Btn(PausePanel.transform, "DECLARE INNINGS", new Vector2(0.5f, 0.555f), new Vector2(-300, 0), new Vector2(560, 80), new Color(0.55f, 0.35f, 0.06f), () => OnDeclare?.Invoke(), 36);
            newBallBtn = Btn(PausePanel.transform, "TAKE NEW BALL", new Vector2(0.5f, 0.555f), new Vector2(300, 0), new Vector2(560, 80), new Color(0.55f, 0.12f, 0.12f), () => OnTakeNewBall?.Invoke(), 36);
            Btn(PausePanel.transform, "COMMENTARY FEED", new Vector2(0.5f, 0.45f), new Vector2(-300, 0), new Vector2(560, 80), new Color(0.10f, 0.30f, 0.42f), () => OnShowCommentary?.Invoke(), 36);
            Btn(PausePanel.transform, "FIELD EDITOR", new Vector2(0.5f, 0.45f), new Vector2(300, 0), new Vector2(560, 80), new Color(0.35f, 0.22f, 0.08f), () => OnShowFieldEditor?.Invoke(), 36);
            Btn(PausePanel.transform, "RESTART MATCH", new Vector2(0.5f, 0.345f), new Vector2(-300, 0), new Vector2(560, 80), new Color(0.10f, 0.22f, 0.36f), () => OnRestart?.Invoke(), 36);
            Btn(PausePanel.transform, "MAIN MENU (saved)", new Vector2(0.5f, 0.345f), new Vector2(300, 0), new Vector2(560, 80), new Color(0.16f, 0.18f, 0.22f), () => OnMenu?.Invoke(), 34);
            PausePanel.SetActive(false);
        }
        public void SetPauseOptions(bool canDeclare, bool canNewBall)
        {
            if (declareBtn != null) declareBtn.interactable = canDeclare;
            if (newBallBtn != null) newBallBtn.interactable = canNewBall;
        }
        void BuildSummary(Transform c)
        {
            SummaryPanel = Panel(c, "Summary", new Color(0.02f, 0.04f, 0.07f, 1f)).gameObject;
            Label(SummaryPanel.transform, "INNINGS SUMMARY", 72, Gold, new Vector2(0.5f, 0.84f), Vector2.zero);
            SummaryText = Label(SummaryPanel.transform, "", 36, Color.white, new Vector2(0.5f, 0.52f), Vector2.zero, TextAnchor.MiddleCenter, FontStyle.Normal);
            Btn(SummaryPanel.transform, "WAGON WHEEL / PITCH MAP", new Vector2(0.5f, 0.27f), Vector2.zero, new Vector2(680, 80), new Color(0.10f, 0.22f, 0.36f), () => OnShowStats?.Invoke(), 34);
            Btn(SummaryPanel.transform, "PLAY AGAIN", new Vector2(0.5f, 0.16f), new Vector2(-280, 0), new Vector2(480, 84), Accent, () => OnRestart?.Invoke(), 38);
            Btn(SummaryPanel.transform, "MAIN MENU", new Vector2(0.5f, 0.16f), new Vector2(280, 0), new Vector2(480, 84), new Color(0.16f, 0.18f, 0.22f), () => OnMenu?.Invoke(), 38);
            SummaryPanel.SetActive(false);
        }
        void BuildSettings(Transform c)
        {
            SettingsPanel = Panel(c, "Settings", new Color(0.02f, 0.04f, 0.07f, 1f)).gameObject;
            Label(SettingsPanel.transform, "SETTINGS", 62, Color.white, new Vector2(0.5f, 0.935f), Vector2.zero);
            Label(SettingsPanel.transform, "GRAPHICS QUALITY  (shadows / crowd / post / resolution — Medium = 60 FPS target)", 30, Gold, new Vector2(0.5f, 0.872f), Vector2.zero);
            string[] q = { "LOW", "MEDIUM", "HIGH", "ULTRA" }; qualityBtns = new Button[4];
            for (int i = 0; i < 4; i++) { int idx = i;
                qualityBtns[i] = Btn(SettingsPanel.transform, q[i], new Vector2(0.5f, 0.805f), new Vector2((i - 1.5f) * 420, 0), new Vector2(390, 76),
                    new Color(0.10f, 0.22f, 0.36f), () => { SetQualitySelected(idx); OnQuality?.Invoke(idx); }, 36); }
            Label(SettingsPanel.transform, "PERFORMANCE", 32, Gold, new Vector2(0.5f, 0.728f), Vector2.zero);
            var fpsBtn = Btn(SettingsPanel.transform, "FPS COUNTER: OFF", new Vector2(0.5f, 0.662f), new Vector2(-430, 0), new Vector2(820, 72),
                new Color(0.10f, 0.30f, 0.42f), () => OnFpsToggle?.Invoke(), 34);
            fpsToggleLabel = fpsBtn.GetComponentInChildren<Text>();
            var capBtn = Btn(SettingsPanel.transform, "FRAME CAP: 60 FPS", new Vector2(0.5f, 0.662f), new Vector2(430, 0), new Vector2(820, 72),
                new Color(0.10f, 0.30f, 0.42f), () => OnFpsCap?.Invoke(), 34);
            fpsCapLabel = capBtn.GetComponentInChildren<Text>();
            Label(SettingsPanel.transform, "CAMERA", 32, Gold, new Vector2(0.5f, 0.588f), Vector2.zero);
            string[] cams = { "BROADCAST", "BEHIND BOWLER", "SIDE ON" }; camBtns = new Button[3];
            for (int i = 0; i < 3; i++) { int idx = i;
                camBtns[i] = Btn(SettingsPanel.transform, cams[i], new Vector2(0.5f, 0.522f), new Vector2((i - 1) * 560, 0), new Vector2(520, 72),
                    new Color(0.10f, 0.22f, 0.36f), () => { SetCameraSelected(idx); OnCameraMode?.Invoke(idx); }, 32); }
            camZoomLabel = Label(SettingsPanel.transform, "CAMERA HEIGHT / ZOOM", 30, Gold, new Vector2(0.5f, 0.452f), new Vector2(-520, 0));
            camZoomSlider = BuildSlider(SettingsPanel.transform, new Vector2(0.5f, 0.452f),
                new Vector2(260, 0), new Vector2(760, 56), 0.5f,
                v => OnCameraZoom?.Invoke(v));
            Label(SettingsPanel.transform, "AUDIO (tap to cycle)              DIFFICULTY (timing window + AI)", 30, Gold, new Vector2(0.5f, 0.388f), Vector2.zero);
            string[] vl = { "SFX 100%", "CROWD 100%", "MUSIC 70%" }; channelBtnLabels = new Text[3];
            for (int i = 0; i < 3; i++) { int idx = i;
                var cb = Btn(SettingsPanel.transform, vl[i], new Vector2(0.5f, 0.322f), new Vector2(-860 + i * 330, 0), new Vector2(310, 70),
                    new Color(0.10f, 0.22f, 0.36f), () => OnChannelVolume?.Invoke(idx), 30);
                channelBtnLabels[i] = cb.GetComponentInChildren<Text>(); }
            string[] diffs = { "BEGINNER", "NORMAL", "HARD" }; diffBtns = new Button[3];
            for (int i = 0; i < 3; i++) { int idx = i;
                diffBtns[i] = Btn(SettingsPanel.transform, diffs[i], new Vector2(0.5f, 0.322f), new Vector2(330 + i * 330, 0), new Vector2(310, 70),
                    new Color(0.10f, 0.22f, 0.36f), () => { SetDifficultySelected(idx); OnDifficulty?.Invoke(idx); }, 30); }
            var cov = Btn(SettingsPanel.transform, "CUSTOM OVERS: 20", new Vector2(0.5f, 0.205f), new Vector2(-430, 0), new Vector2(820, 76),
                new Color(0.28f, 0.18f, 0.42f), () => OnCustomOversCycle?.Invoke(), 34);
            customOversBtnLabel = cov.GetComponentInChildren<Text>();
            Btn(SettingsPanel.transform, "PRACTICE NETS", new Vector2(0.5f, 0.205f), new Vector2(430, 0), new Vector2(820, 76),
                new Color(0.06f, 0.42f, 0.30f), () => { SettingsPanel.SetActive(false); OnOpenNets?.Invoke(); }, 36);
            Btn(SettingsPanel.transform, "BACK", new Vector2(0.5f, 0.085f), Vector2.zero, new Vector2(560, 84), Accent,
                () => SettingsPanel.SetActive(false), 40);
            SettingsPanel.SetActive(false);
        }
        public void SetQualitySelected(int idx)
        {
            if (qualityBtns == null) return;
            for (int i = 0; i < qualityBtns.Length; i++)
                qualityBtns[i].GetComponent<Image>().color = i == idx ? Accent : new Color(0.10f, 0.22f, 0.36f);
        }
        public void SetPerfLabels(bool showFps, int fpsCap)
        {
            if (fpsToggleLabel != null) fpsToggleLabel.text = "FPS COUNTER: " + (showFps ? "ON" : "OFF");
            if (fpsCapLabel != null) fpsCapLabel.text = "FRAME CAP: " + fpsCap + " FPS";
        }
        Slider BuildSlider(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size,
            float value, Action<float> onChange)
        {
            var g = new GameObject("Slider"); g.transform.SetParent(parent, false);
            var rt = g.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = anchor; rt.anchoredPosition = pos; rt.sizeDelta = size;
            var bg = new GameObject("Background"); bg.transform.SetParent(g.transform, false);
            var bgImg = bg.AddComponent<Image>(); bgImg.color = new Color(0.16f, 0.22f, 0.30f);
            if (uiMaterial != null) bgImg.material = uiMaterial;
            var brt = bg.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0f, 0.32f); brt.anchorMax = new Vector2(1f, 0.68f);
            brt.offsetMin = brt.offsetMax = Vector2.zero;
            var fillArea = new GameObject("Fill Area"); fillArea.transform.SetParent(g.transform, false);
            var fart = fillArea.AddComponent<RectTransform>();
            fart.anchorMin = new Vector2(0f, 0.32f); fart.anchorMax = new Vector2(1f, 0.68f);
            fart.offsetMin = new Vector2(6f, 0f); fart.offsetMax = new Vector2(-6f, 0f);
            var fill = new GameObject("Fill"); fill.transform.SetParent(fillArea.transform, false);
            var fillImg = fill.AddComponent<Image>(); fillImg.color = Accent;
            if (uiMaterial != null) fillImg.material = uiMaterial;
            var frt = fill.GetComponent<RectTransform>();
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
            frt.offsetMin = frt.offsetMax = Vector2.zero;
            var handleArea = new GameObject("Handle Slide Area"); handleArea.transform.SetParent(g.transform, false);
            var hart = handleArea.AddComponent<RectTransform>();
            hart.anchorMin = Vector2.zero; hart.anchorMax = Vector2.one;
            hart.offsetMin = new Vector2(20f, 0f); hart.offsetMax = new Vector2(-20f, 0f);
            var handle = new GameObject("Handle"); handle.transform.SetParent(handleArea.transform, false);
            var hImg = handle.AddComponent<Image>(); hImg.color = Color.white;
            if (uiMaterial != null) hImg.material = uiMaterial;
            var hrt = handle.GetComponent<RectTransform>();
            hrt.sizeDelta = new Vector2(40f, 54f);
            var slider = g.AddComponent<Slider>();
            slider.fillRect = frt; slider.handleRect = hrt;
            slider.targetGraphic = hImg;
            slider.minValue = 0f; slider.maxValue = 1f; slider.value = value;
            slider.onValueChanged.AddListener(v => onChange?.Invoke(v));
            return slider;
        }
        public void SetCameraZoomLabel(float z01)
        {
            if (camZoomSlider != null && Mathf.Abs(camZoomSlider.value - z01) > 0.001f)
                camZoomSlider.SetValueWithoutNotify(z01);
            if (camZoomLabel != null)
                camZoomLabel.text = "CAMERA HEIGHT / ZOOM  " + Mathf.RoundToInt(z01 * 100f) + "%";
        }
        GameObject errorPanel; Text errorText;
        public void ShowError(string message)
        {
            // Last-resort readable overlay: never leave the user on a blue screen.
            try
            {
                if (errorPanel == null)
                {
                    // Root canvas is a sibling GameObject, not a child of this
                    // component, so use the stored reference (scaler applies).
                    Transform parent = rootCanvasTransform != null ? rootCanvasTransform : transform;
                    errorPanel = Panel(parent, "ErrorOverlay", new Color(0.25f, 0.03f, 0.03f, 0.96f)).gameObject;
                    MakeModal(errorPanel, 900); // above every modal incl. loading
                    Label(errorPanel.transform, "SOMETHING WENT WRONG", 64, Color.white, new Vector2(0.5f, 0.78f), Vector2.zero);
                    errorText = Label(errorPanel.transform, "", 34, new Color(1, 0.85f, 0.85f), new Vector2(0.5f, 0.48f), Vector2.zero, TextAnchor.MiddleCenter, FontStyle.Normal);
                    Label(errorPanel.transform, "Please screenshot this and send it to the developer.", 30, Gold, new Vector2(0.5f, 0.14f), Vector2.zero, TextAnchor.MiddleCenter, FontStyle.Normal);
                }
                errorText.text = message;
                errorPanel.SetActive(true);
                errorPanel.transform.SetAsLastSibling();
            }
            catch (System.Exception e) { Debug.LogError("ShowError failed: " + e); }
        }
        public void ShowMenu() { HidePhase6Panels(); HideSplash(); MenuPanel.SetActive(true); HudPanel.SetActive(false); PausePanel.SetActive(false); SummaryPanel.SetActive(false); if (StadiumPanel != null) StadiumPanel.SetActive(false); if (TourPanel != null) TourPanel.SetActive(false); HideMatchPanels(); drsHidHud = drsHidMenu = fieldHidPause = false; }
        public void HideMatchPanels()
        {
            if (TossPanel != null) TossPanel.SetActive(false);
            if (XiPanel != null) XiPanel.SetActive(false);
            if (BreakPanel != null) BreakPanel.SetActive(false);
            if (ScorecardPanel != null) ScorecardPanel.SetActive(false);
            if (IntroPanel != null) IntroPanel.SetActive(false);
            if (DrsPanel != null) DrsPanel.SetActive(false);
            if (FieldPanel != null) FieldPanel.SetActive(false);
            if (StatsPanel != null) StatsPanel.SetActive(false);
            if (CommentaryPanel != null) CommentaryPanel.SetActive(false);
            if (SettingsPanel != null) SettingsPanel.SetActive(false);
        }
        public void HidePhase6Panels()
        {
            if (ModesPanel != null) ModesPanel.SetActive(false);
            if (TeamPanel != null) TeamPanel.SetActive(false);
            if (XiEditorPanel != null) XiEditorPanel.SetActive(false);
            if (CareerPanel != null) CareerPanel.SetActive(false);
            if (IntroPanel != null) IntroPanel.SetActive(false);
            if (NetsPanel != null) NetsPanel.SetActive(false);
        }
        public void ShowHud(bool batting) { HidePhase6Panels(); HideSplash(); MenuPanel.SetActive(false); HudPanel.SetActive(true); PausePanel.SetActive(false); SummaryPanel.SetActive(false); if (StadiumPanel != null) StadiumPanel.SetActive(false); if (TourPanel != null) TourPanel.SetActive(false); HideMatchPanels(); drsHidHud = drsHidMenu = fieldHidPause = false;
            ShotPanel.SetActive(batting); BowlPanel.SetActive(!batting);
            if (HintText != null) HintText.text = batting
                ? "Drag = direction  •  Pick shot (2 rows)  •  HIT on arrival  •  RUN button to run"
                : "Drag = aim  •  Pick delivery (2 rows)  •  BOWL near full meter (low = no-ball risk)";
            if (RunPanel != null) RunPanel.SetActive(false); }
        public void SetShotSelected(int idx) { for (int i = 0; i < shotBtns.Length; i++)
            shotBtns[i].GetComponent<Image>().color = i == idx ? Accent : new Color(0.08f, 0.16f, 0.26f, 0.92f); }
        public void SetDeliverySelected(int idx) { for (int i = 0; i < bowlBtns.Length; i++)
            bowlBtns[i].GetComponent<Image>().color = i == idx ? new Color(0.78f, 0.22f, 0.18f) : new Color(0.08f, 0.16f, 0.26f, 0.92f); }
        public void SetFieldSelected(int idx)
        {
            if (fieldNameText != null && idx >= 0 && idx < Tactics.FieldNames.Length)
                fieldNameText.text = "Field: " + Tactics.FieldNames[idx];
            if (fieldEditorBtns != null)
                for (int i = 0; i < fieldEditorBtns.Length; i++)
                    fieldEditorBtns[i].GetComponent<Image>().color = i == idx ? Accent : new Color(0.10f, 0.22f, 0.36f, 0.94f);
        }
        public void SetFieldNameLabel(string text)
        { if (fieldNameText != null) fieldNameText.text = text; }
        public void SetDifficultySelected(int idx)
        {
            if (diffBtns == null) return;
            for (int i = 0; i < diffBtns.Length; i++)
                diffBtns[i].GetComponent<Image>().color = i == idx ? Accent : new Color(0.10f, 0.22f, 0.36f);
        }
        public void SetCameraSelected(int idx)
        {
            if (camBtns == null) return;
            for (int i = 0; i < camBtns.Length; i++)
                camBtns[i].GetComponent<Image>().color = i == idx ? Accent : new Color(0.10f, 0.22f, 0.36f);
        }
        public void ShowRunControls(bool show, string prompt)
        {
            if (RunPanel == null) return;
            RunPanel.SetActive(show);
            if (runPromptText != null) runPromptText.text = prompt;
        }
        // ---- Wagon wheel / pitch map / Manhattan (Phase 2) ----
        Transform statsContent;
        void BuildStats(Transform c)
        {
            StatsPanel = Panel(c, "Stats", new Color(0.02f, 0.05f, 0.08f, 1f)).gameObject;
            Label(StatsPanel.transform, "WAGON WHEEL", 52, Gold, new Vector2(0.25f, 0.92f), Vector2.zero);
            Label(StatsPanel.transform, "PITCH MAP", 52, Gold, new Vector2(0.72f, 0.92f), Vector2.zero);
            Label(StatsPanel.transform, "Runs per over (Manhattan) at bottom  •  gold = boundary  •  white = runs", 28,
                new Color(1,1,1,0.8f), new Vector2(0.5f, 0.865f), Vector2.zero, TextAnchor.MiddleCenter, FontStyle.Normal);
            var content = new GameObject("StatsContent"); content.transform.SetParent(StatsPanel.transform, false);
            var crt = content.AddComponent<RectTransform>(); crt.anchorMin = Vector2.zero; crt.anchorMax = Vector2.one;
            crt.offsetMin = crt.offsetMax = Vector2.zero; statsContent = content.transform;
            Btn(StatsPanel.transform, "◀  BACK", new Vector2(0.5f, 0.055f), Vector2.zero, new Vector2(420, 84), Accent,
                () => StatsPanel.SetActive(false), 40);
            StatsPanel.SetActive(false);
        }
        Image Dot(Transform parent, Vector2 pos, float size, Color col)
        {
            var g = new GameObject("Dot"); g.transform.SetParent(parent, false);
            var img = g.AddComponent<Image>(); img.color = col; img.raycastTarget = false;
            if (uiMaterial != null) img.material = uiMaterial;
            var rt = g.GetComponent<RectTransform>(); rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(size, size); return img;
        }
        void Line(Transform parent, Vector2 from, Vector2 to, float width, Color col)
        {
            var g = new GameObject("Line"); g.transform.SetParent(parent, false);
            var img = g.AddComponent<Image>(); img.color = col; img.raycastTarget = false;
            if (uiMaterial != null) img.material = uiMaterial;
            var rt = g.GetComponent<RectTransform>(); rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            Vector2 d = to - from;
            rt.anchoredPosition = (from + to) / 2f;
            rt.sizeDelta = new Vector2(d.magnitude, width);
            rt.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }
        public void ShowStats(System.Collections.Generic.List<ShotRecord> wagon,
            System.Collections.Generic.List<PitchRecord> pitch,
            System.Collections.Generic.List<int> manhattan)
        {
            if (StatsPanel == null) return;
            for (int i = statsContent.childCount - 1; i >= 0; i--)
                Destroy(statsContent.GetChild(i).gameObject);
            // Wagon wheel: oval boundary + pitch strip + shot lines from striker.
            Vector2 wc = new Vector2(-480, 40); float wrx = 400, wry = 300;
            for (int i = 0; i < 48; i++)
            {
                float a0 = i / 48f * Mathf.PI * 2f, a1 = (i + 1) / 48f * Mathf.PI * 2f;
                Line(statsContent, wc + new Vector2(Mathf.Cos(a0) * wrx, Mathf.Sin(a0) * wry),
                     wc + new Vector2(Mathf.Cos(a1) * wrx, Mathf.Sin(a1) * wry), 4f, new Color(0.3f, 0.8f, 0.45f));
            }
            foreach (float ring in new[] { 0.38f, 0.68f })
                for (int i = 0; i < 48; i++)
                {
                    float a0 = i / 48f * Mathf.PI * 2f, a1 = (i + 1) / 48f * Mathf.PI * 2f;
                    Line(statsContent, wc + new Vector2(Mathf.Cos(a0) * wrx * ring, Mathf.Sin(a0) * wry * ring),
                         wc + new Vector2(Mathf.Cos(a1) * wrx * ring, Mathf.Sin(a1) * wry * ring),
                         2.5f, new Color(1, 1, 1, 0.20f));
                }
            Line(statsContent, wc + new Vector2(0, -70), wc + new Vector2(0, 70), 26f, new Color(0.85f, 0.74f, 0.52f));
            Vector2 strikerPos = wc + new Vector2(0, 55);
            if (wagon != null) foreach (var sh in wagon)
            {
                float a = sh.AngleDeg * Mathf.Deg2Rad;
                float len = sh.Boundary ? 0.97f : 0.35f + 0.18f * Mathf.Min(3, sh.Runs);
                Vector2 end = wc + new Vector2(Mathf.Sin(a) * wrx * len, Mathf.Cos(a) * wry * len);
                // shot angle 0 = straight down the ground (toward bowler, -y on wheel)
                end = wc + new Vector2(Mathf.Sin(a) * wrx * len, -Mathf.Cos(a) * wry * len) + new Vector2(0, 55) * (1f - len);
                Line(statsContent, strikerPos, end, sh.Boundary ? 7f : 4f,
                    sh.Boundary ? Gold : new Color(1, 1, 1, 0.9f));
                Dot(statsContent, end, 14f, sh.Boundary ? Gold : Color.white);
            }
            // Pitch map: pitch rectangle, stumps both ends, bounce dots.
            Vector2 pc = new Vector2(430, 40); float pw = 300, ph = 560;
            var pitchBg = Dot(statsContent, pc, 10f, new Color(0.82f, 0.70f, 0.48f));
            pitchBg.GetComponent<RectTransform>().sizeDelta = new Vector2(pw, ph);
            // Length bands: yorker/full, good length, short (bowler at bottom).
            var bandCols = new[] { new Color(0.85f, 0.25f, 0.20f, 0.30f),
                new Color(0.20f, 0.75f, 0.35f, 0.30f), new Color(0.95f, 0.70f, 0.20f, 0.28f) };
            var bandNames = new[] { "FULL", "GOOD", "SHORT" };
            for (int i = 0; i < 3; i++)
            {
                float by = ph / 2f - 95f - i * 105f;
                var band = Dot(statsContent, pc + new Vector2(0, by), 10f, bandCols[i]);
                band.GetComponent<RectTransform>().sizeDelta = new Vector2(pw - 12f, 100f);
                Label(statsContent, bandNames[i], 22, new Color(1, 1, 1, 0.85f),
                    new Vector2(0.5f, 0.5f), pc + new Vector2(pw / 2f + 52f, by),
                    TextAnchor.MiddleLeft, FontStyle.Bold);
            }
            Line(statsContent, pc + new Vector2(-pw / 2, ph / 2 - 40), pc + new Vector2(pw / 2, ph / 2 - 40), 5f, Color.white);
            Line(statsContent, pc + new Vector2(-pw / 2, -ph / 2 + 40), pc + new Vector2(pw / 2, -ph / 2 + 40), 5f, Color.white);
            if (pitch != null) foreach (var pr in pitch)
            {
                float x = Mathf.Clamp(pr.X / 1.6f, -1f, 1f) * (pw / 2 - 16);
                float y = Mathf.Clamp((pr.Z + 1f) / 12f, 0f, 1f) * (ph - 90) - (ph - 90) / 2f;
                Color col = pr.Type.Contains("spin") || pr.Type.Contains("Googly") || pr.Type.Contains("Arm")
                    ? new Color(0.35f, 0.75f, 1f) : new Color(0.95f, 0.30f, 0.25f);
                Dot(statsContent, pc + new Vector2(x, y), 24f, Color.white);
                Dot(statsContent, pc + new Vector2(x, y), 18f, col);
            }
            Label(statsContent, "red = pace   blue = spin", 26, new Color(1,1,1,0.85f),
                new Vector2(0.5f, 0.5f), pc + new Vector2(0, -ph / 2 - 34), TextAnchor.MiddleCenter, FontStyle.Normal);
            // Manhattan bars along the bottom.
            if (manhattan != null && manhattan.Count > 0)
            {
                int max = 6; foreach (var v in manhattan) max = Mathf.Max(max, v);
                float bw = Mathf.Min(64f, 1500f / manhattan.Count);
                for (int i = 0; i < manhattan.Count; i++)
                {
                    float h = 18f + 120f * manhattan[i] / max;
                    var bar = Dot(statsContent, new Vector2(-750 + bw * (i + 0.5f), -455 + h / 2f), 10f, Accent);
                    bar.GetComponent<RectTransform>().sizeDelta = new Vector2(bw * 0.72f, h);
                    Label(statsContent, manhattan[i].ToString(), 24, Color.white, new Vector2(0.5f, 0.5f),
                        new Vector2(-750 + bw * (i + 0.5f), -455 + h + 22), TextAnchor.MiddleCenter, FontStyle.Bold);
                }
            }
            StatsPanel.SetActive(true);
            StatsPanel.transform.SetAsLastSibling();
        }

        // ---- Phase 3: toss, Playing XI, break cards, scorecard ----
        GameObject tossCallRow, tossChoiceRow, tossContinueRow;
        void BuildToss(Transform c)
        {
            TossPanel = Panel(c, "Toss", new Color(0.02f, 0.05f, 0.09f, 0.78f)).gameObject;
            Label(TossPanel.transform, "THE  TOSS", 92, Color.white, new Vector2(0.5f, 0.86f), Vector2.zero);
            TossText = WrapLabel(TossPanel.transform, "", 42, Gold, new Vector2(0, 150), new Vector2(1500, 300), FontStyle.Bold);
            tossCallRow = new GameObject("TossCall"); tossCallRow.transform.SetParent(TossPanel.transform, false);
            var rt1 = tossCallRow.AddComponent<RectTransform>(); rt1.anchorMin = Vector2.zero; rt1.anchorMax = Vector2.one; rt1.offsetMin = rt1.offsetMax = Vector2.zero;
            Btn(tossCallRow.transform, "HEADS", new Vector2(0.5f, 0.42f), new Vector2(-330, 0), new Vector2(560, 120), Accent, () => OnTossCall?.Invoke(true), 54);
            Btn(tossCallRow.transform, "TAILS", new Vector2(0.5f, 0.42f), new Vector2(330, 0), new Vector2(560, 120), new Color(0.10f, 0.22f, 0.36f, 0.97f), () => OnTossCall?.Invoke(false), 54);
            tossChoiceRow = new GameObject("TossChoice"); tossChoiceRow.transform.SetParent(TossPanel.transform, false);
            var rt2 = tossChoiceRow.AddComponent<RectTransform>(); rt2.anchorMin = Vector2.zero; rt2.anchorMax = Vector2.one; rt2.offsetMin = rt2.offsetMax = Vector2.zero;
            Btn(tossChoiceRow.transform, "BAT FIRST", new Vector2(0.5f, 0.42f), new Vector2(-330, 0), new Vector2(560, 120), Accent, () => OnTossChoice?.Invoke(true), 50);
            Btn(tossChoiceRow.transform, "BOWL FIRST", new Vector2(0.5f, 0.42f), new Vector2(330, 0), new Vector2(560, 120), new Color(0.62f, 0.16f, 0.14f, 0.97f), () => OnTossChoice?.Invoke(false), 50);
            tossContinueRow = new GameObject("TossContinue"); tossContinueRow.transform.SetParent(TossPanel.transform, false);
            var rt3 = tossContinueRow.AddComponent<RectTransform>(); rt3.anchorMin = Vector2.zero; rt3.anchorMax = Vector2.one; rt3.offsetMin = rt3.offsetMax = Vector2.zero;
            Btn(tossContinueRow.transform, "CONTINUE TO PLAYING XI  ▶", new Vector2(0.5f, 0.42f), Vector2.zero, new Vector2(780, 116), Accent, () => OnTossContinue?.Invoke(), 46);
            TossPanel.SetActive(false);
        }
        public void ShowTossCall(string text)
        {
            HideMatchPanels(); MenuPanel.SetActive(false); StadiumPanel.SetActive(false); HudPanel.SetActive(false);
            PausePanel.SetActive(false); SummaryPanel.SetActive(false);
            TossPanel.SetActive(true); TossText.text = text;
            tossCallRow.SetActive(true); tossChoiceRow.SetActive(false); tossContinueRow.SetActive(false);
        }
        public void ShowTossChoice(string text)
        {
            TossPanel.SetActive(true); TossText.text = text;
            tossCallRow.SetActive(false); tossChoiceRow.SetActive(true); tossContinueRow.SetActive(false);
        }
        public void ShowTossResult(string text)
        {
            TossPanel.SetActive(true); TossText.text = text;
            tossCallRow.SetActive(false); tossChoiceRow.SetActive(false); tossContinueRow.SetActive(true);
        }
        void BuildXi(Transform c)
        {
            XiPanel = Panel(c, "PlayingXI", new Color(0.02f, 0.05f, 0.09f, 1f)).gameObject;
            Label(XiPanel.transform, "PLAYING  XI", 80, Color.white, new Vector2(0.5f, 0.925f), Vector2.zero);
            XiText = WrapLabel(XiPanel.transform, "", 34, Color.white, new Vector2(0, 30), new Vector2(1760, 720));
            XiText.alignment = TextAnchor.UpperCenter;
            Btn(XiPanel.transform, "▶  START MATCH", new Vector2(0.5f, 0.085f), Vector2.zero, new Vector2(680, 104), Accent, () => OnStartMatchFromXi?.Invoke(), 52);
            XiPanel.SetActive(false);
        }
        public void ShowXi(string text)
        {
            HideMatchPanels(); MenuPanel.SetActive(false); StadiumPanel.SetActive(false); HudPanel.SetActive(false);
            PausePanel.SetActive(false); SummaryPanel.SetActive(false);
            XiPanel.SetActive(true); XiText.text = text;
        }
        Action[] breakActions;
        void BuildBreak(Transform c)
        {
            BreakPanel = Panel(c, "BreakCard", new Color(0.02f, 0.05f, 0.09f, 1f)).gameObject;
            BreakTitle = Label(BreakPanel.transform, "", 76, Gold, new Vector2(0.5f, 0.88f), Vector2.zero);
            BreakText = WrapLabel(BreakPanel.transform, "", 38, Color.white, new Vector2(0, 60), new Vector2(1600, 620));
            breakBtns = new Button[3]; breakBtnLabels = new Text[3]; breakActions = new Action[3];
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                float x = (i - 1) * 560f;
                breakBtns[i] = Btn(BreakPanel.transform, "", new Vector2(0.5f, 0.13f), new Vector2(x, 0),
                    new Vector2(520, 104), i == 1 ? Accent : new Color(0.10f, 0.22f, 0.36f, 0.97f),
                    () => breakActions[idx]?.Invoke(), 40);
                breakBtnLabels[i] = breakBtns[i].GetComponentInChildren<Text>();
            }
            BreakPanel.SetActive(false);
        }
        /// Generic card: innings break, session break, follow-on choice, result.
        public void ShowBreak(string title, string body,
            string btn1, Action act1, string btn2 = null, Action act2 = null,
            string btn3 = null, Action act3 = null)
        {
            HideMatchPanels();
            BreakPanel.SetActive(true);
            BreakTitle.text = title; BreakText.text = body;
            string[] labels = { btn1, btn2, btn3 };
            Action[] acts = { act1, act2, act3 };
            int count = btn3 != null ? 3 : btn2 != null ? 2 : 1;
            for (int i = 0; i < 3; i++)
            {
                bool show = i < count;
                breakBtns[i].gameObject.SetActive(show);
                if (!show) continue;
                breakBtnLabels[i].text = labels[i];
                breakActions[i] = acts[i];
                var rt = breakBtns[i].GetComponent<RectTransform>();
                rt.anchoredPosition = new Vector2(count == 1 ? 0 : count == 2 ? (i == 0 ? -300 : 300) : (i - 1) * 560f, 0);
                breakBtns[i].gameObject.name = "Btn_" + labels[i];
            }
        }
        void BuildScorecard(Transform c)
        {
            ScorecardPanel = Panel(c, "Scorecard", new Color(0.015f, 0.04f, 0.07f, 1f)).gameObject;
            Label(ScorecardPanel.transform, "SCORECARD", 64, Gold, new Vector2(0.5f, 0.94f), Vector2.zero);
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                Btn(ScorecardPanel.transform, "INNINGS " + (i + 1), new Vector2(0.5f, 0.865f),
                    new Vector2((i - 1.5f) * 360f, 0), new Vector2(330, 72),
                    new Color(0.10f, 0.22f, 0.36f, 0.97f), () => OnScorecardInnings?.Invoke(idx), 34);
            }
            ScorecardText = WrapLabel(ScorecardPanel.transform, "", 32, Color.white,
                new Vector2(0, -30), new Vector2(1780, 700));
            ScorecardText.alignment = TextAnchor.UpperCenter;
            Btn(ScorecardPanel.transform, "◀  BACK", new Vector2(0.5f, 0.05f), Vector2.zero, new Vector2(420, 80), Accent,
                () => ScorecardPanel.SetActive(false), 40);
            ScorecardPanel.SetActive(false);
        }
        public void ShowScorecard(string text)
        {
            ScorecardPanel.SetActive(true);
            ScorecardPanel.transform.SetAsLastSibling();
            ScorecardText.text = text;
        }

        // ---- Phase 4: field editor + commentary feed ----
        Transform fieldDots;
        void BuildFieldEditor(Transform c)
        {
            FieldPanel = Panel(c, "FieldEditor", new Color(0.02f, 0.05f, 0.09f, 1f)).gameObject;
            Label(FieldPanel.transform, "FIELD  EDITOR", 72, Color.white, new Vector2(0.5f, 0.925f), Vector2.zero);
            FieldTitleText = Label(FieldPanel.transform, "", 34, Gold, new Vector2(0.5f, 0.855f), Vector2.zero);
            var dots = new GameObject("FieldDots"); dots.transform.SetParent(FieldPanel.transform, false);
            var drt = dots.AddComponent<RectTransform>(); drt.anchorMin = Vector2.zero; drt.anchorMax = Vector2.one;
            drt.offsetMin = drt.offsetMax = Vector2.zero; fieldDots = dots.transform;
            fieldEditorBtns = new Button[Tactics.FieldNames.Length];
            for (int i = 0; i < Tactics.FieldNames.Length; i++)
            {
                int idx = i;
                float x = -690 + (i % 4) * 460f;
                float y = i < 4 ? 0.30f : 0.185f;
                fieldEditorBtns[i] = Btn(FieldPanel.transform, Tactics.FieldNames[i],
                    new Vector2(0.5f, y), new Vector2(x, 0), new Vector2(430, 92),
                    new Color(0.10f, 0.22f, 0.36f, 0.96f),
                    () => { SetFieldSelected(idx); OnFieldEditorPreset?.Invoke(idx); }, 34);
            }
            Btn(FieldPanel.transform, "MOVE FIELDER ▶", new Vector2(0.5f, 0.075f), new Vector2(-560, 0),
                new Vector2(500, 88), new Color(0.28f, 0.18f, 0.42f, 0.97f), () => OnMoveFielder?.Invoke(), 34);
            Btn(FieldPanel.transform, "CHANGE BOWLER", new Vector2(0.5f, 0.075f), new Vector2(0, 0),
                new Vector2(500, 88), new Color(0.55f, 0.12f, 0.12f, 0.97f), () => OnChangeBowler?.Invoke(), 34);
            Btn(FieldPanel.transform, "DONE ✓", new Vector2(0.5f, 0.075f), new Vector2(560, 0),
                new Vector2(500, 88), Accent, () => HideFieldEditor(), 40);
            FieldPanel.SetActive(false);
        }
        /// Draw top-down field: oval, pitch, 9 fielders + keeper dots.
        public void ShowFieldEditor(int preset, Vector3[] positions, string title)
        {
            if (FieldPanel == null) return;
            // Field (360) sorts below Pause (400): if opened from pause, hide
            // pause while editing and restore it on Done (see HideFieldEditor).
            if (PausePanel != null && PausePanel.activeSelf && !FieldPanel.activeSelf)
            { fieldHidPause = true; PausePanel.SetActive(false); }
            FieldPanel.SetActive(true); FieldPanel.transform.SetAsLastSibling();
            if (FieldTitleText != null) FieldTitleText.text = title;
            SetFieldSelected(preset);
            for (int i = fieldDots.childCount - 1; i >= 0; i--)
                Destroy(fieldDots.GetChild(i).gameObject);
            Vector2 centre = new Vector2(0, 150); float rx = 620, ry = 250;
            for (int i = 0; i < 56; i++)
            {
                float a0 = i / 56f * Mathf.PI * 2f, a1 = (i + 1) / 56f * Mathf.PI * 2f;
                Line(fieldDots, centre + new Vector2(Mathf.Cos(a0) * rx, Mathf.Sin(a0) * ry),
                     centre + new Vector2(Mathf.Cos(a1) * rx, Mathf.Sin(a1) * ry), 5f, new Color(0.3f, 0.8f, 0.45f));
            }
            var pitch = Dot(fieldDots, centre, 10f, new Color(0.85f, 0.74f, 0.52f));
            pitch.GetComponent<RectTransform>().sizeDelta = new Vector2(46, 190);
            Label(fieldDots, "OFF SIDE", 26, new Color(1,1,1,0.7f), new Vector2(0.5f, 0.5f),
                centre + new Vector2(-rx - 90, 0), TextAnchor.MiddleCenter, FontStyle.Normal);
            Label(fieldDots, "LEG SIDE", 26, new Color(1,1,1,0.7f), new Vector2(0.5f, 0.5f),
                centre + new Vector2(rx + 90, 0), TextAnchor.MiddleCenter, FontStyle.Normal);
            // keeper + striker markers
            Dot(fieldDots, centre + new Vector2(0, 108), 30f, Gold);
            Dot(fieldDots, centre + new Vector2(0, 82), 24f, Color.white);
            if (positions != null) foreach (var pos in positions)
            {
                float x = Mathf.Clamp(pos.x / 46f, -1f, 1f) * rx;
                float y = Mathf.Clamp(pos.z / 52f, -1f, 1f) * ry;
                Dot(fieldDots, centre + new Vector2(x, y), 34f, Accent);
            }
            if (preset >= 0 && preset < Tactics.FieldDescriptions.Length)
                Label(fieldDots, Tactics.FieldDescriptions[preset], 30, new Color(1,1,1,0.9f),
                    new Vector2(0.5f, 0.5f), centre + new Vector2(0, -ry - 42), TextAnchor.MiddleCenter, FontStyle.Normal);
        }
        public void HideFieldEditor()
        {
            if (FieldPanel != null) FieldPanel.SetActive(false);
            if (fieldHidPause && PausePanel != null &&
                (MenuPanel == null || !MenuPanel.activeSelf))
                PausePanel.SetActive(true);
            fieldHidPause = false;
        }
        void BuildCommentary(Transform c)
        {
            CommentaryPanel = Panel(c, "CommentaryFeed", new Color(0.015f, 0.04f, 0.07f, 1f)).gameObject;
            Label(CommentaryPanel.transform, "BALL-BY-BALL  COMMENTARY", 60, Gold, new Vector2(0.5f, 0.94f), Vector2.zero);
            CommentaryFeedText = WrapLabel(CommentaryPanel.transform, "", 31, Color.white,
                new Vector2(0, -20), new Vector2(1720, 760));
            CommentaryFeedText.alignment = TextAnchor.UpperLeft;
            Btn(CommentaryPanel.transform, "◀  BACK", new Vector2(0.5f, 0.05f), Vector2.zero, new Vector2(420, 80), Accent,
                () => CommentaryPanel.SetActive(false), 40);
            CommentaryPanel.SetActive(false);
        }
        public void ShowCommentaryFeed(string text)
        {
            if (CommentaryPanel == null) return;
            CommentaryPanel.SetActive(true); CommentaryPanel.transform.SetAsLastSibling();
            CommentaryFeedText.text = text;
        }

        // ---- v0.8.0 Stadium Tour overlay: caption lower-third + controls ----
        void BuildTour(Transform c)
        {
            TourPanel = new GameObject("StadiumTour"); TourPanel.transform.SetParent(c, false);
            var rt = TourPanel.AddComponent<RectTransform>(); rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            // Caption bar bottom-left; NEXT/EXIT stacked bottom-right, clear of it.
            var bar = Panel(TourPanel.transform, "TourCaptionBar", Ink);
            bar.raycastTarget = false;
            var brt = bar.GetComponent<RectTransform>(); brt.anchorMin = brt.anchorMax = new Vector2(0f, 0f);
            brt.anchoredPosition = new Vector2(620, 105); brt.sizeDelta = new Vector2(1180, 180);
            var stripe = Panel(bar.transform, "TourStripe", Gold);
            stripe.raycastTarget = false;
            var srt = stripe.GetComponent<RectTransform>(); srt.anchorMin = srt.anchorMax = new Vector2(0f, 0.5f);
            srt.anchoredPosition = new Vector2(8, 0); srt.sizeDelta = new Vector2(14, 180);
            TourCaptionText = WrapLabel(bar.transform, "", 38, Color.white,
                new Vector2(18, 0), new Vector2(1100, 164), FontStyle.Bold);
            Btn(TourPanel.transform, "NEXT STOP ▶", new Vector2(1f, 0f), new Vector2(-230, 162),
                new Vector2(400, 92), Accent, () => OnTourNext?.Invoke(), 42);
            Btn(TourPanel.transform, "EXIT TOUR", new Vector2(1f, 0f), new Vector2(-230, 58),
                new Vector2(400, 80), new Color(0.16f, 0.18f, 0.22f, 0.97f), () => OnTourExit?.Invoke(), 38);
            TourPanel.SetActive(false);
        }
        public void ShowTour(string caption)
        {
            HidePhase6Panels(); HideSplash();
            MenuPanel.SetActive(false); HudPanel.SetActive(false);
            PausePanel.SetActive(false); SummaryPanel.SetActive(false);
            if (StadiumPanel != null) StadiumPanel.SetActive(false);
            HideMatchPanels();
            if (TourPanel != null) { TourPanel.SetActive(true); TourPanel.transform.SetAsLastSibling(); }
            SetTourCaption(caption);
        }
        public void SetTourCaption(string caption)
        {
            if (TourCaptionText != null) TourCaptionText.text = caption;
        }
        public void HideTour()
        {
            if (TourPanel != null) TourPanel.SetActive(false);
        }


        // ---- Phase 6: modes, team select, XI editor, career, intro ----
        Text modesStatusText; Button modeContinueBtn; Text modeContinueLabel;
        void BuildModes(Transform c)
        {
            ModesPanel = Panel(c, "Modes", new Color(0.02f, 0.05f, 0.09f, 1f)).gameObject;
            Label(ModesPanel.transform, "MODES  &  TEAMS", 80, Color.white, new Vector2(0.5f, 0.925f), Vector2.zero);
            modesStatusText = WrapLabel(ModesPanel.transform, "", 25, Gold, Vector2.zero, new Vector2(1760, 270), FontStyle.Bold);
            modesStatusText.rectTransform.anchorMin = modesStatusText.rectTransform.anchorMax = new Vector2(0.5f, 0.825f);
            modeContinueBtn = Btn(ModesPanel.transform, "CONTINUE MODE", new Vector2(0.5f, 0.72f), Vector2.zero,
                new Vector2(900, 92), new Color(0.85f, 0.55f, 0.08f, 0.98f), () => OnContinueMode?.Invoke(), 42);
            modeContinueLabel = modeContinueBtn.GetComponentInChildren<Text>();
            Btn(ModesPanel.transform, "TEAM SELECT (8 TEAMS)", new Vector2(0.5f, 0.615f), new Vector2(-460, 0), new Vector2(860, 88),
                new Color(0.10f, 0.30f, 0.42f, 0.97f), () => OnOpenTeamSelect?.Invoke(), 40);
            Btn(ModesPanel.transform, "CUSTOM XI (SQUAD OF 15)", new Vector2(0.5f, 0.615f), new Vector2(460, 0), new Vector2(860, 88),
                new Color(0.10f, 0.22f, 0.36f, 0.97f), () => OnOpenXiEditor?.Invoke(), 40);
            Btn(ModesPanel.transform, "3-TEST SERIES", new Vector2(0.5f, 0.505f), new Vector2(-460, 0), new Vector2(860, 88),
                Accent, () => OnStartSeries?.Invoke(), 42);
            Btn(ModesPanel.transform, "TOURNAMENT (KNOCKOUT)", new Vector2(0.5f, 0.505f), new Vector2(460, 0), new Vector2(860, 88),
                new Color(0.55f, 0.35f, 0.06f, 0.97f), () => OnStartTournament?.Invoke(), 40);
            Btn(ModesPanel.transform, "WTC LEAGUE (POINTS TABLE)", new Vector2(0.5f, 0.395f), new Vector2(-460, 0), new Vector2(860, 88),
                new Color(0.28f, 0.18f, 0.42f, 0.97f), () => OnStartLeague?.Invoke(), 40);
            Btn(ModesPanel.transform, "CAREER MODE", new Vector2(0.5f, 0.395f), new Vector2(460, 0), new Vector2(860, 88),
                new Color(0.42f, 0.20f, 0.48f, 0.97f), () => OnOpenCareer?.Invoke(), 42);
            Btn(ModesPanel.transform, "PRACTICE NETS — DRILLS", new Vector2(0.5f, 0.285f), Vector2.zero, new Vector2(900, 84),
                new Color(0.06f, 0.42f, 0.30f, 0.97f), () => OnOpenNets?.Invoke(), 40);
            Label(ModesPanel.transform, "Series / Tournament / League / Career progress auto-saves. Commentary is text; crowd audio reacts live.",
                28, new Color(1,1,1,0.8f), new Vector2(0.5f, 0.195f), Vector2.zero, TextAnchor.MiddleCenter, FontStyle.Normal);
            Btn(ModesPanel.transform, "◀  BACK", new Vector2(0.5f, 0.095f), Vector2.zero, new Vector2(460, 84),
                new Color(0.16f, 0.18f, 0.22f, 0.97f), () => ShowMenu(), 40);
            ModesPanel.SetActive(false);
        }
        public void ShowModes(string status, string continueLabel)
        {
            HidePhase6Panels(); HideMatchPanels(); MenuPanel.SetActive(false); HudPanel.SetActive(false);
            PausePanel.SetActive(false); SummaryPanel.SetActive(false);
            if (StadiumPanel != null) StadiumPanel.SetActive(false);
            ModesPanel.SetActive(true); ModesPanel.transform.SetAsLastSibling();
            if (modesStatusText != null) modesStatusText.text = status;
            bool show = !string.IsNullOrEmpty(continueLabel);
            if (modeContinueBtn != null) modeContinueBtn.gameObject.SetActive(show);
            if (show && modeContinueLabel != null) modeContinueLabel.text = continueLabel;
        }
        Button[] userTeamBtns, oppTeamBtns; Text[] userTeamLabels, oppTeamLabels; Text teamStatusText;
        void BuildTeamSelect(Transform c)
        {
            TeamPanel = Panel(c, "TeamSelect", new Color(0.02f, 0.05f, 0.09f, 1f)).gameObject;
            Label(TeamPanel.transform, "TEAM  SELECT", 78, Color.white, new Vector2(0.5f, 0.93f), Vector2.zero);
            teamStatusText = WrapLabel(TeamPanel.transform, "", 32, Gold, Vector2.zero, new Vector2(1700, 90), FontStyle.Bold);
            teamStatusText.rectTransform.anchorMin = teamStatusText.rectTransform.anchorMax = new Vector2(0.5f, 0.862f);
            Label(TeamPanel.transform, "YOUR TEAM", 36, Accent, new Vector2(0.5f, 0.795f), Vector2.zero);
            userTeamBtns = new Button[8]; userTeamLabels = new Text[8];
            oppTeamBtns = new Button[8]; oppTeamLabels = new Text[8];
            for (int i = 0; i < 8; i++)
            {
                int idx = i; float x = (i % 4 - 1.5f) * 460f; float y = i < 4 ? 0.69f : 0.565f;
                userTeamBtns[i] = Btn(TeamPanel.transform, "TEAM " + (i + 1), new Vector2(0.5f, y), new Vector2(x, 0),
                    new Vector2(430, 104), new Color(0.10f, 0.22f, 0.36f, 0.97f), () => OnPickUserTeam?.Invoke(idx), 34);
                userTeamBtns[i].gameObject.name = "Btn_USERTEAM_" + i;
                userTeamLabels[i] = userTeamBtns[i].GetComponentInChildren<Text>();
            }
            Label(TeamPanel.transform, "OPPONENT", 36, new Color(0.95f, 0.45f, 0.40f), new Vector2(0.5f, 0.455f), Vector2.zero);
            for (int i = 0; i < 8; i++)
            {
                int idx = i; float x = (i % 4 - 1.5f) * 460f; float y = i < 4 ? 0.355f : 0.245f;
                oppTeamBtns[i] = Btn(TeamPanel.transform, "OPP " + (i + 1), new Vector2(0.5f, y), new Vector2(x, 0),
                    new Vector2(430, 92), new Color(0.22f, 0.14f, 0.16f, 0.97f), () => OnPickOppTeam?.Invoke(idx), 32);
                oppTeamBtns[i].gameObject.name = "Btn_OPPTEAM_" + i;
                oppTeamLabels[i] = oppTeamBtns[i].GetComponentInChildren<Text>();
            }
            Btn(TeamPanel.transform, "◀  BACK", new Vector2(0.5f, 0.10f), new Vector2(-460, 0), new Vector2(520, 92),
                new Color(0.16f, 0.18f, 0.22f, 0.97f), () => OnOpenModes?.Invoke(), 38);
            Btn(TeamPanel.transform, "CONFIRM TEAMS  ▶", new Vector2(0.5f, 0.10f), new Vector2(360, 0), new Vector2(720, 100),
                Accent, () => OnConfirmTeams?.Invoke(), 44);
            TeamPanel.SetActive(false);
        }
        public void ShowTeamSelect(string[] lines, Color[] cols, int selUser, int selOpp, string status)
        {
            HidePhase6Panels(); MenuPanel.SetActive(false); HudPanel.SetActive(false);
            PausePanel.SetActive(false); SummaryPanel.SetActive(false);
            if (StadiumPanel != null) StadiumPanel.SetActive(false);
            TeamPanel.SetActive(true); TeamPanel.transform.SetAsLastSibling();
            if (teamStatusText != null) teamStatusText.text = status;
            for (int i = 0; i < 8; i++)
            {
                if (lines != null && i < lines.Length)
                { userTeamLabels[i].text = lines[i]; oppTeamLabels[i].text = lines[i]; }
                Color baseCol = cols != null && i < cols.Length ? cols[i] : new Color(0.10f,0.22f,0.36f);
                userTeamBtns[i].GetComponent<Image>().color = i == selUser ? Accent
                    : new Color(baseCol.r * 0.55f, baseCol.g * 0.55f, baseCol.b * 0.55f, 0.97f);
                oppTeamBtns[i].GetComponent<Image>().color = i == selOpp ? new Color(0.78f, 0.22f, 0.18f)
                    : new Color(baseCol.r * 0.4f, baseCol.g * 0.4f, baseCol.b * 0.4f, 0.97f);
                userTeamBtns[i].transform.localScale = i == selUser ? Vector3.one * 1.05f : Vector3.one;
                oppTeamBtns[i].transform.localScale = i == selOpp ? Vector3.one * 1.05f : Vector3.one;
            }
        }
        Button[] xiBtns; Text[] xiLabels; Text xiStatusText;
        void BuildXiEditor(Transform c)
        {
            XiEditorPanel = Panel(c, "XiEditor", new Color(0.02f, 0.05f, 0.09f, 1f)).gameObject;
            Label(XiEditorPanel.transform, "CUSTOM  XI", 72, Color.white, new Vector2(0.5f, 0.935f), Vector2.zero);
            xiStatusText = WrapLabel(XiEditorPanel.transform, "", 32, Gold, new Vector2(0, 410), new Vector2(1750, 80), FontStyle.Bold);
            xiBtns = new Button[15]; xiLabels = new Text[15];
            for (int i = 0; i < 15; i++)
            {
                int idx = i; float x = (i % 3 - 1) * 600f; float y = 0.76f - (i / 3) * 0.112f;
                xiBtns[i] = Btn(XiEditorPanel.transform, "PLAYER " + (i + 1), new Vector2(0.5f, y), new Vector2(x, 0),
                    new Vector2(560, 96), new Color(0.10f, 0.22f, 0.36f, 0.97f), () => OnToggleXiPlayer?.Invoke(idx), 29);
                xiBtns[i].gameObject.name = "Btn_XIPLAYER_" + i;
                xiLabels[i] = xiBtns[i].GetComponentInChildren<Text>();
            }
            Btn(XiEditorPanel.transform, "AUTO XI", new Vector2(0.5f, 0.085f), new Vector2(-640, 0), new Vector2(420, 88),
                new Color(0.10f, 0.30f, 0.42f, 0.97f), () => OnAutoXi?.Invoke(), 38);
            Btn(XiEditorPanel.transform, "CLEAR", new Vector2(0.5f, 0.085f), new Vector2(-210, 0), new Vector2(420, 88),
                new Color(0.62f, 0.16f, 0.14f, 0.97f), () => OnClearXi?.Invoke(), 38);
            Btn(XiEditorPanel.transform, "CONFIRM XI  ▶", new Vector2(0.5f, 0.085f), new Vector2(430, 0), new Vector2(700, 96),
                Accent, () => OnConfirmXi?.Invoke(), 42);
            XiEditorPanel.SetActive(false);
        }
        /// order[squadIdx] = batting position 0..10 or -1 if not selected.
        public void ShowXiEditor(string[] lines, int[] order, string status)
        {
            HidePhase6Panels(); MenuPanel.SetActive(false); HudPanel.SetActive(false);
            PausePanel.SetActive(false); SummaryPanel.SetActive(false);
            if (StadiumPanel != null) StadiumPanel.SetActive(false);
            XiEditorPanel.SetActive(true); XiEditorPanel.transform.SetAsLastSibling();
            if (xiStatusText != null) xiStatusText.text = status;
            for (int i = 0; i < 15; i++)
            {
                int ord = order != null && i < order.Length ? order[i] : -1;
                if (lines != null && i < lines.Length)
                    xiLabels[i].text = (ord >= 0 ? (ord + 1) + ". " : "— ") + lines[i];
                xiBtns[i].GetComponent<Image>().color = ord >= 0 ? Accent
                    : new Color(0.10f, 0.22f, 0.36f, 0.97f);
            }
        }
        Text careerText; Text[] careerBtnLabels;
        void BuildCareer(Transform c)
        {
            CareerPanel = Panel(c, "Career", new Color(0.02f, 0.05f, 0.09f, 1f)).gameObject;
            Label(CareerPanel.transform, "CAREER  MODE", 80, Color.white, new Vector2(0.5f, 0.925f), Vector2.zero);
            careerText = WrapLabel(CareerPanel.transform, "", 38, Color.white, new Vector2(0, 210), new Vector2(1600, 380));
            careerBtnLabels = new Text[4];
            string[] names = { "NAME", "ROLE", "STYLE", "TEAM" };
            Action[] acts = null; // wired via lambdas below (fields may be set after build)
            for (int i = 0; i < 4; i++)
            {
                int idx = i; float x = (i % 2 == 0 ? -460f : 460f); float y = i < 2 ? 0.46f : 0.345f;
                var b = Btn(CareerPanel.transform, names[i], new Vector2(0.5f, y), new Vector2(x, 0),
                    new Vector2(860, 92), new Color(0.10f, 0.22f, 0.36f, 0.97f),
                    () => { if (idx == 0) OnCareerName?.Invoke(); else if (idx == 1) OnCareerRole?.Invoke();
                            else if (idx == 2) OnCareerStyle?.Invoke(); else OnCareerTeam?.Invoke(); }, 38);
                careerBtnLabels[i] = b.GetComponentInChildren<Text>();
            }
            Btn(CareerPanel.transform, "◀  BACK", new Vector2(0.5f, 0.16f), new Vector2(-460, 0), new Vector2(520, 92),
                new Color(0.16f, 0.18f, 0.22f, 0.97f), () => OnOpenModes?.Invoke(), 38);
            Btn(CareerPanel.transform, "START CAREER MATCH  ▶", new Vector2(0.5f, 0.16f), new Vector2(360, 0), new Vector2(760, 100),
                Accent, () => OnCareerStart?.Invoke(), 42);
            CareerPanel.SetActive(false);
        }
        public void ShowCareer(string body, string[] btnLabels)
        {
            HidePhase6Panels(); MenuPanel.SetActive(false); HudPanel.SetActive(false);
            PausePanel.SetActive(false); SummaryPanel.SetActive(false);
            if (StadiumPanel != null) StadiumPanel.SetActive(false);
            CareerPanel.SetActive(true); CareerPanel.transform.SetAsLastSibling();
            if (careerText != null) careerText.text = body;
            if (btnLabels != null)
                for (int i = 0; i < 4 && i < btnLabels.Length; i++)
                    careerBtnLabels[i].text = btnLabels[i];
        }
        Text introTitle, introBody;
        void BuildIntro(Transform c)
        {
            IntroPanel = Panel(c, "BroadcastIntro", new Color(0.01f, 0.04f, 0.08f, 0.72f)).gameObject;
            Label(IntroPanel.transform, "TEST  CRICKET  •  BROADCAST", 40, Gold, new Vector2(0.5f, 0.90f), Vector2.zero);
            introTitle = WrapLabel(IntroPanel.transform, "", 84, Color.white, new Vector2(0, 260), new Vector2(1750, 220), FontStyle.Bold);
            introBody = WrapLabel(IntroPanel.transform, "", 40, new Color(1,1,1,0.94f), new Vector2(0, -30), new Vector2(1650, 420));
            Btn(IntroPanel.transform, "TO THE TOSS  ▶", new Vector2(0.5f, 0.13f), Vector2.zero, new Vector2(720, 108),
                Accent, () => OnIntroContinue?.Invoke(), 48);
            IntroPanel.SetActive(false);
        }
        public void ShowIntro(string title, string body)
        {
            HidePhase6Panels(); HideMatchPanels();
            MenuPanel.SetActive(false); HudPanel.SetActive(false);
            PausePanel.SetActive(false); SummaryPanel.SetActive(false);
            if (StadiumPanel != null) StadiumPanel.SetActive(false);
            IntroPanel.SetActive(true); IntroPanel.transform.SetAsLastSibling();
            introTitle.text = title; introBody.text = body;
        }
        public void SetChannelLabels(float sfx, float crowd, float music)
        {
            if (channelBtnLabels == null) return;
            channelBtnLabels[0].text = "SFX " + Mathf.RoundToInt(sfx * 100) + "%";
            channelBtnLabels[1].text = "CROWD " + Mathf.RoundToInt(crowd * 100) + "%";
            channelBtnLabels[2].text = "MUSIC " + Mathf.RoundToInt(music * 100) + "%";
        }

        void BuildPlayerCard(Transform c)
        {
            PlayerCardPanel = new GameObject("PlayerCard");
            PlayerCardPanel.transform.SetParent(c, false);
            var rt = PlayerCardPanel.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(500, 480);
            rt.sizeDelta = new Vector2(900, 190);
            var bg = PlayerCardPanel.AddComponent<Image>();
            bg.color = new Color(0.02f, 0.05f, 0.09f, 0.94f);
            bg.raycastTarget = false;
            if (uiMaterial != null) bg.material = uiMaterial;
            var stripe = Panel(PlayerCardPanel.transform, "PlayerCardStripe", Accent);
            var srt = stripe.GetComponent<RectTransform>();
            srt.anchorMin = srt.anchorMax = new Vector2(0f, 0.5f);
            srt.anchoredPosition = new Vector2(8, 0); srt.sizeDelta = new Vector2(16, 190);
            stripe.raycastTarget = false;
            playerCardStripe = stripe;
            playerCardKicker = Label(PlayerCardPanel.transform, "", 25, Gold,
                new Vector2(0.5f, 0.86f), new Vector2(18, 0), TextAnchor.MiddleLeft);
            playerCardKicker.GetComponent<RectTransform>().sizeDelta = new Vector2(830, 36);
            PlayerCardTitle = Label(PlayerCardPanel.transform, "", 44, Color.white,
                new Vector2(0.5f, 0.64f), new Vector2(18, 0), TextAnchor.MiddleLeft);
            PlayerCardTitle.GetComponent<RectTransform>().sizeDelta = new Vector2(830, 66);
            PlayerCardBody = Label(PlayerCardPanel.transform, "", 31, new Color(1, 1, 1, 0.88f),
                new Vector2(0.5f, 0.26f), new Vector2(18, 0), TextAnchor.MiddleLeft, FontStyle.Normal);
            PlayerCardBody.GetComponent<RectTransform>().sizeDelta = new Vector2(830, 86);
            PlayerCardPanel.SetActive(false);
        }
        /// Broadcast intro / milestone / pitch-report lower-third card.
        public void ShowPlayerCard(string title, string body, Color accent, float seconds = 2.6f,
            string kicker = "")
        {
            if (PlayerCardPanel == null) return;
            PlayerCardTitle.text = title;
            PlayerCardBody.text = body;
            if (playerCardKicker != null)
            {
                playerCardKicker.text = kicker;
                playerCardKicker.color = accent;
            }
            if (playerCardStripe != null) playerCardStripe.color = accent;
            playerCardTimer = seconds; playerCardAge = 0f;
            PlayerCardPanel.SetActive(true);
            PlayerCardPanel.transform.SetAsLastSibling();
            var rt = PlayerCardPanel.GetComponent<RectTransform>();
            rt.anchoredPosition = new Vector2(360f, 480f); // slides to 500 in Update
        }
        /// Team-colour score bug (batting side accent).
        public void SetBroadcastAccent(Color accent)
        {
            if (scoreBugStripe != null) scoreBugStripe.color = accent;
            if (scoreBugRule != null) scoreBugRule.color = accent;
        }
        void BuildBroadcastWipe(Transform c)
        {
            wipePanel = new GameObject("BroadcastWipe");
            wipePanel.transform.SetParent(c, false);
            var rt = wipePanel.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(-1500f, 0f);
            rt.sizeDelta = new Vector2(760f, 1500f);
            rt.localRotation = Quaternion.Euler(0, 0, -16f);
            wipeBars = new Image[3];
            var cols = new[] { Accent, Gold, new Color(0.04f, 0.07f, 0.12f, 0.96f) };
            for (int i = 0; i < 3; i++)
            {
                var bar = Panel(wipePanel.transform, "WipeBar" + i, cols[i]);
                bar.raycastTarget = false;
                var brt = bar.GetComponent<RectTransform>();
                brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f);
                brt.anchoredPosition = new Vector2((i - 1) * 150f, 0f);
                brt.sizeDelta = new Vector2(i == 2 ? 430f : 130f, 1500f);
                wipeBars[i] = bar;
            }
            wipeLabel = Label(wipePanel.transform, "REPLAY", 64, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(150f, 0f));
            wipeLabel.GetComponent<RectTransform>().localRotation = Quaternion.Euler(0, 0, 16f);
            wipePanel.SetActive(false);
        }
        /// Diagonal broadcast wipe across the screen (replay / over break).
        public void ShowReplayWipe(string label, Color accent)
        {
            if (wipePanel == null) return;
            if (wipeLabel != null) wipeLabel.text = label;
            if (wipeBars != null && wipeBars.Length > 0) wipeBars[0].color = accent;
            wipeTimer = 0f;
            wipePanel.SetActive(true);
            wipePanel.transform.SetAsLastSibling();
        }
        public void HidePlayerCard()
        {
            playerCardTimer = 0f;
            if (PlayerCardPanel != null) PlayerCardPanel.SetActive(false);
        }

        // ---- Phase 7: DRS review panel (offer + ball-tracking/snicko replay) ----
        Text drsTitle, drsBody, drsVerdict, drsCountdown;
        Button drsReviewBtn, drsAcceptBtn;
        Image[] drsDots; Text[] drsRowLabels; Image[] snickoBars; GameObject snickoGo, trackGo;
        void BuildDrs(Transform c)
        {
            DrsPanel = Panel(c, "Drs", new Color(0.01f, 0.03f, 0.07f, 1f)).gameObject;
            Label(DrsPanel.transform, "DRS  •  DECISION REVIEW", 64, Gold, new Vector2(0.5f, 0.92f), Vector2.zero);
            drsTitle = Label(DrsPanel.transform, "", 54, Color.white, new Vector2(0.5f, 0.845f), Vector2.zero);
            drsBody = WrapLabel(DrsPanel.transform, "", 38, new Color(1,1,1,0.95f),
                new Vector2(0, 250), new Vector2(1600, 190), FontStyle.Bold);
            // Ball-tracking rows: PITCHING / IMPACT / WICKETS with status dots.
            trackGo = new GameObject("BallTracking"); trackGo.transform.SetParent(DrsPanel.transform, false);
            var trt = trackGo.AddComponent<RectTransform>(); trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f);
            trt.anchoredPosition = new Vector2(0, 10); trt.sizeDelta = new Vector2(1300, 300);
            string[] rows = { "PITCHING", "IMPACT", "WICKETS" };
            drsDots = new Image[3]; drsRowLabels = new Text[3];
            for (int i = 0; i < 3; i++)
            {
                float y = 95 - i * 95;
                var lab = Label(trackGo.transform, rows[i], 40, Color.white,
                    new Vector2(0.5f, 0.5f), new Vector2(-330, y), TextAnchor.MiddleRight);
                lab.GetComponent<RectTransform>().sizeDelta = new Vector2(420, 60);
                drsDots[i] = Dot(trackGo.transform, new Vector2(-60, y), 54, Color.grey);
                drsRowLabels[i] = Label(trackGo.transform, "—", 40, Gold,
                    new Vector2(0.5f, 0.5f), new Vector2(300, y), TextAnchor.MiddleLeft);
                drsRowLabels[i].GetComponent<RectTransform>().sizeDelta = new Vector2(620, 60);
            }
            // Snicko graph: 28 bars, spike highlighted by height/colour.
            snickoGo = new GameObject("Snicko"); snickoGo.transform.SetParent(DrsPanel.transform, false);
            var srt = snickoGo.AddComponent<RectTransform>(); srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 0.5f);
            srt.anchoredPosition = new Vector2(0, 10); srt.sizeDelta = new Vector2(1300, 300);
            Label(snickoGo.transform, "ULTRA-EDGE  (sound spike as ball passes bat)", 34, Gold,
                new Vector2(0.5f, 0.5f), new Vector2(0, 150), TextAnchor.MiddleCenter);
            snickoBars = new Image[28];
            for (int i = 0; i < 28; i++)
            {
                var bar = Dot(snickoGo.transform, new Vector2(-540 + i * 40, -40), 26, new Color(0.35f, 0.75f, 0.95f));
                bar.GetComponent<RectTransform>().sizeDelta = new Vector2(26, 30);
                snickoBars[i] = bar;
            }
            drsVerdict = Label(DrsPanel.transform, "", 66, Accent, new Vector2(0.5f, 0.30f), Vector2.zero);
            drsCountdown = Label(DrsPanel.transform, "", 40, Gold, new Vector2(0.5f, 0.235f), Vector2.zero);
            drsReviewBtn = Btn(DrsPanel.transform, "REVIEW  (T)", new Vector2(0.5f, 0.13f), new Vector2(-380, 0),
                new Vector2(700, 110), new Color(0.80f, 0.20f, 0.16f, 0.98f), () => OnDrsReview?.Invoke(), 52);
            drsAcceptBtn = Btn(DrsPanel.transform, "ACCEPT DECISION", new Vector2(0.5f, 0.13f), new Vector2(380, 0),
                new Vector2(700, 110), new Color(0.16f, 0.18f, 0.22f, 0.98f), () => OnDrsAccept?.Invoke(), 44);
            DrsPanel.SetActive(false);
        }
        // DRS is opaque and topmost (500); also hide menu/HUD outright so no
        // underlying text can bleed through, remembering what to restore.
        void HideUnderDrs()
        {
            if (DrsPanel != null && DrsPanel.activeSelf) return; // already captured
            drsHidHud = HudPanel != null && HudPanel.activeSelf;
            drsHidMenu = MenuPanel != null && MenuPanel.activeSelf;
            if (HudPanel != null) HudPanel.SetActive(false);
            if (MenuPanel != null) MenuPanel.SetActive(false);
        }
        public void ShowDrsOffer(string title, string body)
        {
            if (DrsPanel == null) return;
            HideUnderDrs();
            DrsPanel.SetActive(true); DrsPanel.transform.SetAsLastSibling();
            drsTitle.text = title; drsBody.text = body; drsVerdict.text = "";
            if (trackGo != null) trackGo.SetActive(false);
            if (snickoGo != null) snickoGo.SetActive(false);
            drsReviewBtn.gameObject.SetActive(true); drsAcceptBtn.gameObject.SetActive(true);
        }
        /// rows: 3 status texts + 3 colours for LBW; snicko: bar heights 0..1 (28) for edge.
        public void ShowDrsReplay(string title, string body, string verdict, Color verdictCol,
            string[] rowTexts, Color[] rowCols, float[] snicko)
        {
            if (DrsPanel == null) return;
            HideUnderDrs();
            DrsPanel.SetActive(true); DrsPanel.transform.SetAsLastSibling();
            drsTitle.text = title; drsBody.text = body;
            drsVerdict.text = verdict; drsVerdict.color = verdictCol;
            drsCountdown.text = "";
            drsReviewBtn.gameObject.SetActive(false); drsAcceptBtn.gameObject.SetActive(false);
            bool edge = snicko != null;
            if (trackGo != null) trackGo.SetActive(!edge);
            if (snickoGo != null) snickoGo.SetActive(edge);
            if (!edge && rowTexts != null)
                for (int i = 0; i < 3 && i < rowTexts.Length; i++)
                {
                    drsRowLabels[i].text = rowTexts[i];
                    if (rowCols != null && i < rowCols.Length) drsDots[i].color = rowCols[i];
                }
            if (edge && snickoBars != null)
                for (int i = 0; i < snickoBars.Length; i++)
                {
                    float h = i < snicko.Length ? Mathf.Clamp01(snicko[i]) : 0.05f;
                    var rt = snickoBars[i].GetComponent<RectTransform>();
                    rt.sizeDelta = new Vector2(26, 24 + h * 220f);
                    rt.anchoredPosition = new Vector2(-540 + i * 40, -130 + (24 + h * 220f) / 2f);
                    snickoBars[i].color = h > 0.55f ? new Color(0.95f, 0.35f, 0.25f)
                        : h > 0.28f ? Gold : new Color(0.35f, 0.75f, 0.95f);
                }
        }
        public void SetDrsCountdown(string text)
        { if (drsCountdown != null) drsCountdown.text = text; }
        public void HideDrs()
        {
            if (DrsPanel != null) DrsPanel.SetActive(false);
            // Restore whatever DRS hid, unless another screen took over meanwhile.
            bool otherActive = (HudPanel != null && HudPanel.activeSelf) ||
                               (MenuPanel != null && MenuPanel.activeSelf);
            if (!otherActive)
            {
                if (drsHidHud && HudPanel != null) HudPanel.SetActive(true);
                else if (drsHidMenu && MenuPanel != null) MenuPanel.SetActive(true);
            }
            drsHidHud = drsHidMenu = false;
        }
        public bool DrsVisible => DrsPanel != null && DrsPanel.activeInHierarchy;

        // ---- Phase 7: Practice nets drills ----
        Text netsBody; Button[] netDrillBtns;
        void BuildNets(Transform c)
        {
            NetsPanel = Panel(c, "PracticeNets", new Color(0.02f, 0.05f, 0.08f, 1f)).gameObject;
            Label(NetsPanel.transform, "PRACTICE  NETS", 78, Color.white, new Vector2(0.5f, 0.925f), Vector2.zero);
            netsBody = WrapLabel(NetsPanel.transform, "", 40, new Color(1,1,1,0.95f),
                new Vector2(0, 230), new Vector2(1650, 330), FontStyle.Bold);
            string[] drills = { "TARGET ZONES", "BOWLING MACHINE", "YORKER CHALLENGE", "SPIN TRAP", "TIMING DRILL" };
            netDrillBtns = new Button[5];
            for (int i = 0; i < 5; i++) { int idx = i;
                netDrillBtns[i] = Btn(NetsPanel.transform, drills[i], new Vector2(0.5f, 0.40f),
                    new Vector2((i - 2f) * 370, 0), new Vector2(350, 96),
                    new Color(0.10f, 0.30f, 0.42f, 0.97f), () => OnNetDrill?.Invoke(idx), 34); }
            Label(NetsPanel.transform, "Pick a drill, then bat in the nets. Score: target zone + middled = 10, zone = 6, middled = 3, streak bonus on top.",
                30, new Color(1,1,1,0.85f), new Vector2(0.5f, 0.295f), Vector2.zero, TextAnchor.MiddleCenter, FontStyle.Normal);
            Btn(NetsPanel.transform, "◀  BACK TO MENU", new Vector2(0.5f, 0.14f), Vector2.zero,
                new Vector2(620, 96), Accent, () => ShowMenu(), 42);
            NetsPanel.SetActive(false);
        }
        public void ShowNets(string body, int selectedDrill)
        {
            HidePhase6Panels(); HideMatchPanels(); MenuPanel.SetActive(false); HudPanel.SetActive(false);
            PausePanel.SetActive(false); SummaryPanel.SetActive(false);
            if (StadiumPanel != null) StadiumPanel.SetActive(false);
            if (TourPanel != null) TourPanel.SetActive(false);
            NetsPanel.SetActive(true); NetsPanel.transform.SetAsLastSibling();
            if (netsBody != null) netsBody.text = body;
            if (netDrillBtns != null)
                for (int i = 0; i < netDrillBtns.Length; i++)
                    netDrillBtns[i].GetComponent<Image>().color = i == selectedDrill
                        ? Accent : new Color(0.10f, 0.30f, 0.42f, 0.97f);
        }
        public void HideNets() { if (NetsPanel != null) NetsPanel.SetActive(false); }

        // ---- v1.0.0: splash screen (boot identity, tap to skip) ----
        void BuildSplash(Transform c)
        {
            SplashPanel = Panel(c, "Splash", new Color(0.02f, 0.05f, 0.09f, 1f)).gameObject;
            // Broadcast rules top/bottom.
            Rect(SplashPanel.transform, new Vector2(0, 492), new Vector2(2800, 10), Accent);
            Rect(SplashPanel.transform, new Vector2(0, 478), new Vector2(2800, 4), Gold);
            Rect(SplashPanel.transform, new Vector2(0, -492), new Vector2(2800, 10), Accent);
            Rect(SplashPanel.transform, new Vector2(0, -478), new Vector2(2800, 4), Gold);
            BuildLogo(SplashPanel.transform, new Vector2(0.5f, 0.665f), Vector2.zero, 300f);
            Label(SplashPanel.transform, "TEST  CRICKET", 92, Color.white, new Vector2(0.5f, 0.445f), Vector2.zero);
            Label(SplashPanel.transform, "AUTHENTIC  TEST  MATCH  CRICKET", 32, Gold, new Vector2(0.5f, 0.372f), Vector2.zero);
            Label(SplashPanel.transform, "v2.1.0  •  Player + Animation Upgrade", 30, new Color(1, 1, 1, 0.85f), new Vector2(0.5f, 0.315f), Vector2.zero, TextAnchor.MiddleCenter, FontStyle.Normal);
            Label(SplashPanel.transform, "TAP TO CONTINUE", 26, new Color(1, 1, 1, 0.55f), new Vector2(0.5f, 0.10f), Vector2.zero, TextAnchor.MiddleCenter, FontStyle.Normal);
            // Whole panel is the skip button (labels/logo don't raycast).
            var skip = SplashPanel.AddComponent<Button>();
            skip.targetGraphic = SplashPanel.GetComponent<Image>();
            skip.transition = Selectable.Transition.None;
            skip.onClick.AddListener(() => HideSplash());
            SplashPanel.name = "SplashSkip";
            splashGraphics = SplashPanel.GetComponentsInChildren<Graphic>(true);
            splashBaseCols = new Color[splashGraphics.Length];
            for (int i = 0; i < splashGraphics.Length; i++)
                splashBaseCols[i] = splashGraphics[i].color;
            SplashPanel.SetActive(false);
        }
        public bool IsSplashVisible => SplashPanel != null && SplashPanel.activeInHierarchy;
        public void ShowSplash()
        {
            if (SplashPanel == null) return;
            splashElapsed = 0f;
            // Never block headless verification: AutoTest screenshots the menu
            // after 1.5s, so the splash dismisses almost immediately there.
            splashDuration = AutoTest.Requested ? 0.35f : 1.6f;
            SetSplashAlpha(1f);
            SplashPanel.SetActive(true);
        }
        public void HideSplash()
        {
            if (SplashPanel == null) return;
            splashElapsed = 0f;
            SplashPanel.SetActive(false);
            SetSplashAlpha(1f); // ready for a clean re-show
        }
        void SetSplashAlpha(float a)
        {
            if (splashGraphics == null) return;
            for (int i = 0; i < splashGraphics.Length; i++)
            {
                if (splashGraphics[i] == null) continue;
                var col = splashBaseCols[i]; col.a *= a;
                splashGraphics[i].color = col;
            }
        }

        // ---- v1.0.0: loading panel (tips + progress; hidden by default) ----
        void BuildLoading(Transform c)
        {
            LoadingPanel = Panel(c, "Loading", new Color(0.02f, 0.05f, 0.09f, 1f)).gameObject;
            BuildLogo(LoadingPanel.transform, new Vector2(0.5f, 0.745f), Vector2.zero, 150f);
            Label(LoadingPanel.transform, "LOADING", 54, Color.white, new Vector2(0.5f, 0.605f), Vector2.zero);
            // Wrap label: callers may pass a two-line status (title + tip).
            loadingStatusText = WrapLabel(LoadingPanel.transform, "", 32, Gold, new Vector2(0, 38), new Vector2(1600, 110));
            var barBg = Rect(LoadingPanel.transform, new Vector2(0, -38), new Vector2(920, 28),
                new Color(0.13f, 0.19f, 0.27f, 1f));
            barBg.raycastTarget = false;
            var fillGo = new GameObject("LoadingFill"); fillGo.transform.SetParent(barBg.transform, false);
            loadingFill = fillGo.AddComponent<Image>(); loadingFill.color = Accent;
            loadingFill.raycastTarget = false;
            if (uiMaterial != null) loadingFill.material = uiMaterial;
            var frt = fillGo.GetComponent<RectTransform>();
            frt.anchorMin = frt.anchorMax = new Vector2(0f, 0.5f); frt.pivot = new Vector2(0f, 0.5f);
            frt.anchoredPosition = new Vector2(4, 0); frt.sizeDelta = new Vector2(0, 20);
            loadingPctText = Label(LoadingPanel.transform, "0%", 30, Color.white, new Vector2(0.5f, 0.415f), Vector2.zero, TextAnchor.MiddleCenter, FontStyle.Normal);
            loadingTipText = WrapLabel(LoadingPanel.transform, LoadingTips[0], 31,
                new Color(1, 1, 1, 0.9f), new Vector2(0, -215), new Vector2(1500, 110));
            LoadingPanel.SetActive(false);
        }
        public bool IsLoadingVisible => LoadingPanel != null && LoadingPanel.activeInHierarchy;
        /// Show the loading panel. Progress is kept (set it before or after);
        /// HideLoading resets it to 0 for the next use.
        public void ShowLoading(string status)
        {
            if (LoadingPanel == null) return;
            if (loadingStatusText != null) loadingStatusText.text = status ?? "";
            loadingTipTimer = 0f;
            if (loadingTipText != null) loadingTipText.text = LoadingTips[loadingTipIdx % LoadingTips.Length];
            SetLoadingProgress(loadingProgress);
            LoadingPanel.SetActive(true);
        }
        public void HideLoading()
        {
            if (LoadingPanel != null) LoadingPanel.SetActive(false);
            loadingProgress = 0f;
            SetLoadingProgress(0f);
        }
        public void SetLoadingProgress(float v01)
        {
            loadingProgress = Mathf.Clamp01(v01);
            if (loadingFill != null)
                loadingFill.GetComponent<RectTransform>().sizeDelta =
                    new Vector2(912f * loadingProgress, 20f);
            if (loadingPctText != null)
                loadingPctText.text = Mathf.RoundToInt(loadingProgress * 100f) + "%";
        }
        void Update()
        {
            if (playerCardTimer > 0f)
            {
                playerCardTimer -= Time.unscaledDeltaTime;
                playerCardAge += Time.unscaledDeltaTime;
                if (PlayerCardPanel != null && PlayerCardPanel.activeSelf)
                {
                    var rt = PlayerCardPanel.GetComponent<RectTransform>();
                    float slide = WipeX01(playerCardAge / 0.38f);
                    rt.anchoredPosition = new Vector2(Mathf.Lerp(360f, 500f, slide), 480f);
                }
                if (playerCardTimer <= 0f && PlayerCardPanel != null)
                    PlayerCardPanel.SetActive(false);
            }
            if (wipeTimer >= 0f && wipePanel != null)
            {
                wipeTimer += Time.unscaledDeltaTime;
                float t = wipeTimer / 0.8f;
                var rt = wipePanel.GetComponent<RectTransform>();
                rt.anchoredPosition = new Vector2(Mathf.Lerp(-1500f, 1500f, WipeX01(t)), 0f);
                if (t >= 1f) { wipeTimer = -1f; wipePanel.SetActive(false); }
            }
            if (SplashPanel != null && SplashPanel.activeSelf)
            {
                splashElapsed += Time.unscaledDeltaTime;
                float fade = Mathf.Min(0.35f, splashDuration * 0.4f);
                if (splashElapsed >= splashDuration) HideSplash();
                else if (splashElapsed > splashDuration - fade)
                    SetSplashAlpha(Mathf.Clamp01((splashDuration - splashElapsed) / fade));
            }
            if (LoadingPanel != null && LoadingPanel.activeSelf)
            {
                loadingTipTimer += Time.unscaledDeltaTime;
                if (loadingTipTimer >= 2.8f)
                {
                    loadingTipTimer = 0f;
                    loadingTipIdx = (loadingTipIdx + 1) % LoadingTips.Length;
                    if (loadingTipText != null) loadingTipText.text = LoadingTips[loadingTipIdx];
                }
            }
        }
        public void SetMeter(float v01, string label)
        {
            var rt = TimingFill.GetComponent<RectTransform>();
            rt.anchorMax = new Vector2(Mathf.Clamp01(v01), 1f);
            TimingFill.color = v01 > 0.82f ? Gold : Accent;
            if (MeterLabel != null) MeterLabel.text = label;
        }
    }
}
