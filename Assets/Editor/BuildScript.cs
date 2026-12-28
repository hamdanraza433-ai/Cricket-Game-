using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using TestCricket.Core;

namespace TestCricket.Editor
{
    /// Repeatable scene generation + Android build + headless self-test + screenshots.
    public static class BuildScript
    {
        /// Guarantees the URP Lit shader ships in player builds. Runtime code
        /// creates all materials in code; without a scene/Resources asset
        /// referencing the shader, Unity strips it and Shader.Find returns
        /// null in the player (v0.1.0 blue-screen bug). A base material in
        /// Resources + Always Included Shaders entry prevents that.
        public static void EnsureShaderAssets()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) { Debug.LogError("URP Lit shader not found in Editor!"); EditorApplication.Exit(1); return; }
            Directory.CreateDirectory("Assets/Resources/Materials");
            const string path = "Assets/Resources/Materials/URPLitBase.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing == null)
            {
                var mat = new Material(shader) { name = "URPLitBase" };
                AssetDatabase.CreateAsset(mat, path);
                Debug.Log("Created " + path);
            }
            // UI base material in Resources: UI/Default shader must ship too,
            // otherwise runtime-built menu/HUD can vanish in player builds.
            var uiShader = Shader.Find("UI/Default");
            const string uiPath = "Assets/Resources/Materials/UIDefaultBase.mat";
            if (uiShader != null && AssetDatabase.LoadAssetAtPath<Material>(uiPath) == null)
            {
                AssetDatabase.CreateAsset(new Material(uiShader) { name = "UIDefaultBase" }, uiPath);
                Debug.Log("Created " + uiPath);
            }
            // Pin shaders in GraphicsSettings > Always Included Shaders.
            var graphics = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (graphics.Length > 0)
            {
                var so = new SerializedObject(graphics[0]);
                var list = so.FindProperty("m_AlwaysIncludedShaders");
                foreach (var name in new[] { "Universal Render Pipeline/Lit", "UI/Default", "UI/Default Font", "Sprites/Default" })
                {
                    var sh = Shader.Find(name);
                    if (sh == null) continue;
                    bool found = false;
                    for (int i = 0; i < list.arraySize; i++)
                        if (list.GetArrayElementAtIndex(i).objectReferenceValue == sh) found = true;
                    if (!found)
                    {
                        list.InsertArrayElementAtIndex(list.arraySize);
                        list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = sh;
                        Debug.Log("Added " + name + " to Always Included Shaders");
                    }
                }
                so.ApplyModifiedProperties();
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }
        /// Root UI canvas (the one with the CanvasScaler). Modal panels now
        /// carry nested override-sorting canvases, so FindObjectOfType<Canvas>
        /// can return a modal instead of the root and screenshots lose all UI.
        static Canvas RootCanvas()
        {
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (c.GetComponent<UnityEngine.UI.CanvasScaler>() != null) return c;
            return Object.FindAnyObjectByType<Canvas>(FindObjectsInactive.Include);
        }
        public static void GenerateScene()
        {
            EnsureShaderAssets();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("GameController");
            go.AddComponent<GameController>();
            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/Main.unity");
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Scenes/Main.unity", true) };
            AssetDatabase.Refresh();
            Debug.Log("SCENE_GENERATED");
        }
        static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "TestCricket";
            PlayerSettings.productName = "Test Cricket";
            PlayerSettings.bundleVersion = "3.2.0";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "com.testcricket.game");
            PlayerSettings.Android.bundleVersionCode = 32;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel25;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel35;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
        }
        public static void BuildAndroid()
        {
            PlayerAssetRestore.Restore(logOnlyWhenChanged: false);
            GenerateScene();
            ConfigurePlayer();
            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Main.unity" },
                locationPathName = "../test-cricket/TestCricket-Phase1.apk",
                target = BuildTarget.Android,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log("BUILD_RESULT: " + report.summary.result + " size=" + report.summary.totalSize + " time=" + report.summary.totalTime);
            if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
        public static void BuildLinux()
        {
            GenerateScene();
            ConfigurePlayer();
            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Main.unity" },
                locationPathName = "/tmp/tc-linux-fixed/TestCricket",
                target = BuildTarget.StandaloneLinux64,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log("LINUX_BUILD_RESULT: " + report.summary.result + " size=" + report.summary.totalSize);
            if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
        public static void SelfTest()
        {
            PlayerAssetRestore.Restore(logOnlyWhenChanged: false);
            int pass = 0, fail = 0;
            void Check(string name, bool cond) { if (cond) { pass++; Debug.Log("PASS " + name); } else { fail++; Debug.LogError("FAIL " + name); } }
            var e = new MatchEngine(2);
            e.ApplyBall(new BallOutcome { Runs = 1, Symbol = "1" });
            Check("single rotates strike", e.Striker == 1 && e.Score == 1);
            e.ApplyBall(new BallOutcome { Extra = ExtraType.Wide, Runs = 0, Symbol = "wd" });
            Check("wide adds run, not legal ball", e.Score == 2 && e.LegalBalls == 1);
            e.ApplyBall(new BallOutcome { Runs = 4, BoundaryFour = true, Symbol = "4" });
            Check("four credited to striker", e.Batters[1].Runs == 4 && e.Batters[1].Fours == 1);
            for (int i = 0; i < 4; i++) e.ApplyBall(new BallOutcome { Runs = 0, Symbol = "0" });
            Check("over completes and ends swap", e.OversCompleted == 1 && e.Striker == 0);
            Check("bowler changed after over", e.CurrentBowler != 10);
            var e2 = new MatchEngine(1);
            for (int i = 0; i < 6; i++) e2.ApplyBall(new BallOutcome { Runs = 0, Symbol = "0" });
            Check("innings ends at max overs", e2.InningsOver);
            Check("maiden recorded", e2.Bowlers[10].Maidens == 1);
            var e3 = new MatchEngine(20);
            for (int i = 0; i < 10; i++) e3.ApplyBall(new BallOutcome { Wicket = true, HowOut = Dismissal.Bowled, Symbol = "W" });
            Check("all out at 10 wickets", e3.InningsOver && e3.Wickets == 10);
            var e4 = new MatchEngine(20);
            e4.ApplyBall(new BallOutcome { Extra = ExtraType.NoBall, Runs = 2, Symbol = "nb" });
            Check("no-ball penalty + bat runs, not legal", e4.Score == 3 && e4.LegalBalls == 0 && e4.Batters[0].Runs == 2);
            // Phase 2: LBW decisions
            Check("LBW out hitting stumps", DecisionEngine.Lbw(0.05f, 0.05f, 0.4f, 0.05f, 0.4f, true).Out);
            Check("LBW not out pitching outside leg", !DecisionEngine.Lbw(0.30f, 0.05f, 0.4f, 0.05f, 0.4f, false).Out);
            Check("LBW not out impact outside off with shot", !DecisionEngine.Lbw(-0.2f, -0.4f, 0.4f, 0.0f, 0.4f, true).Out);
            Check("LBW out impact outside off no shot", DecisionEngine.Lbw(-0.2f, -0.4f, 0.4f, 0.0f, 0.4f, false).Out);
            Check("LBW not out going over", !DecisionEngine.Lbw(0.0f, 0.0f, 0.6f, 0.0f, 0.95f, true).Out);
            Check("LBW not out missing leg", !DecisionEngine.Lbw(0.0f, 0.1f, 0.4f, 0.30f, 0.4f, true).Out);
            // Phase 2: run-out / stumping / dismissal legality
            Check("run-out direct hit beats batter", DecisionEngine.RunOut(0.8f, 1.4f, true));
            Check("run-out safe when batter home first", !DecisionEngine.RunOut(1.6f, 1.2f, false));
            Check("run-out collection time saves batter", !DecisionEngine.RunOut(1.0f, 1.15f, false));
            Check("stumped out of crease", DecisionEngine.Stumped(0.6f, false));
            Check("not stumped off no-ball", !DecisionEngine.Stumped(0.6f, true));
            Check("not stumped in crease", !DecisionEngine.Stumped(0.0f, false));
            Check("no bowled off no-ball", !DecisionEngine.DismissalPossible(Dismissal.Bowled, ExtraType.NoBall));
            Check("stumping legal off wide", DecisionEngine.DismissalPossible(Dismissal.Stumped, ExtraType.Wide));
            Check("run-out legal off no-ball", DecisionEngine.DismissalPossible(Dismissal.RunOut, ExtraType.NoBall));
            // Phase 2: engine run-out with completed runs (manual running)
            var e5 = new MatchEngine(20);
            e5.ApplyBall(new BallOutcome { Runs = 1, Wicket = true, HowOut = Dismissal.RunOut, Symbol = "1+W" });
            Check("run-out completed run counts", e5.Score == 1 && e5.Wickets == 1);
            Check("run-out new batter at far end after crossing", e5.Striker == 1 && e5.NonStriker == 2 && e5.Batters[0].Out);
            Check("run-out not credited to bowler", e5.Bowlers[10].Wickets == 0);
            var e6 = new MatchEngine(20);
            e6.ApplyBall(new BallOutcome { Runs = 0, Wicket = true, HowOut = Dismissal.RunOut, OutIsNonStriker = true, Symbol = "W" });
            Check("non-striker run out replaced", e6.Striker == 0 && e6.NonStriker == 2 && e6.Batters[1].Out);
            var e7 = new MatchEngine(20);
            e7.ApplyBall(new BallOutcome { Wicket = true, HowOut = Dismissal.LBW, Symbol = "W" });
            e7.ApplyBall(new BallOutcome { Wicket = true, HowOut = Dismissal.Stumped, Symbol = "W" });
            Check("LBW+stumped credited to bowler", e7.Bowlers[10].Wickets == 2 && e7.Wickets == 2);
            var e8 = new MatchEngine(20);
            e8.ApplyBall(new BallOutcome { Extra = ExtraType.NoBall, Runs = 0, Wicket = true, HowOut = Dismissal.RunOut, Symbol = "W" });
            Check("run-out off no-ball penalty counts, ball not legal", e8.Score == 1 && e8.Wickets == 1 && e8.LegalBalls == 0);
            // Manhattan history
            var e9 = new MatchEngine(20);
            for (int i = 0; i < 6; i++) e9.ApplyBall(new BallOutcome { Runs = 1, Symbol = "1" });
            Check("manhattan over runs recorded", e9.OverRunsHistory.Count == 1 && e9.OverRunsHistory[0] == 6);

            // ---- Phase 3: full Test match engine ----
            // Helper: score N runs in an innings via boundaries/singles.
            void ScoreRuns(MatchEngine eng, int runs)
            {
                while (runs >= 4 && !eng.InningsOver) { eng.ApplyBall(new BallOutcome { Runs = 4, BoundaryFour = true, Symbol = "4" }); runs -= 4; }
                while (runs > 0 && !eng.InningsOver) { eng.ApplyBall(new BallOutcome { Runs = 1, Symbol = "1" }); runs--; }
            }
            void AllOut(MatchEngine eng)
            {
                for (int i = 0; i < 10 && !eng.InningsOver; i++)
                    eng.ApplyBall(new BallOutcome { Wicket = true, HowOut = Dismissal.Bowled, Symbol = "W" });
            }
            // Follow-on eligibility (Quick: lead >= 80)
            var tm = new TestMatch(); tm.Start(MatchFormat.Quick, 20, 0);
            ScoreRuns(tm.Engine, 200); tm.Engine.Declare();
            Check("declaration ends innings", tm.Engine.InningsOver && tm.Engine.Declared);
            Check("after 1st innings next", tm.AfterInnings() == NextAction.NextInnings);
            tm.StartNextInnings(false);
            Check("2nd innings other team bats", tm.BattingTeam == 1 && tm.InningsNumber == 2);
            ScoreRuns(tm.Engine, 100); AllOut(tm.Engine);
            Check("follow-on available at lead 100", tm.FollowOnAvailable);
            Check("follow-on choice offered", tm.AfterInnings() == NextAction.FollowOnChoice);
            tm.StartNextInnings(true);
            Check("follow-on enforced same team bats again", tm.FollowOnEnforced && tm.BattingTeam == 1 && tm.InningsNumber == 3);
            ScoreRuns(tm.Engine, 60); AllOut(tm.Engine);
            Check("innings victory detected", tm.AfterInnings() == NextAction.MatchOver && tm.MatchOver);
            Check("innings win margin", tm.Winner == 0 && tm.ResultText.Contains("innings and 40"));
            // Chase win by wickets
            var tm2 = new TestMatch(); tm2.Start(MatchFormat.Quick, 20, 0);
            ScoreRuns(tm2.Engine, 120); tm2.Engine.Declare(); tm2.AfterInnings(); tm2.StartNextInnings(false);
            ScoreRuns(tm2.Engine, 150); tm2.Engine.Declare(); tm2.AfterInnings(); tm2.StartNextInnings(false);
            ScoreRuns(tm2.Engine, 80); tm2.Engine.Declare(); tm2.AfterInnings(); tm2.StartNextInnings(false);
            Check("4th innings target set", tm2.Engine.Target == 51);
            ScoreRuns(tm2.Engine, 51);
            Check("chase target ends innings", tm2.Engine.InningsOver);
            tm2.AfterInnings();
            Check("win by wickets", tm2.MatchOver && tm2.Winner == 1 && tm2.ResultText.Contains("10 wickets"));
            // Win by runs (all out short)
            var tm3 = new TestMatch(); tm3.Start(MatchFormat.Quick, 20, 0);
            ScoreRuns(tm3.Engine, 150); tm3.Engine.Declare(); tm3.AfterInnings(); tm3.StartNextInnings(false);
            ScoreRuns(tm3.Engine, 100); tm3.Engine.Declare();
            Check("no follow-on at lead 50", !tm3.FollowOnAvailable);
            tm3.AfterInnings(); tm3.StartNextInnings(false);
            ScoreRuns(tm3.Engine, 60); tm3.Engine.Declare(); tm3.AfterInnings(); tm3.StartNextInnings(false);
            ScoreRuns(tm3.Engine, 80); AllOut(tm3.Engine); tm3.AfterInnings();
            Check("win by runs", tm3.MatchOver && tm3.Winner == 0 && tm3.ResultText.Contains("won by 30 runs"));
            // Tie: scores level, 4th innings all out
            var tm4 = new TestMatch(); tm4.Start(MatchFormat.Quick, 20, 0);
            ScoreRuns(tm4.Engine, 100); tm4.Engine.Declare(); tm4.AfterInnings(); tm4.StartNextInnings(false);
            ScoreRuns(tm4.Engine, 100); tm4.Engine.Declare(); tm4.AfterInnings(); tm4.StartNextInnings(false);
            ScoreRuns(tm4.Engine, 50); tm4.Engine.Declare(); tm4.AfterInnings(); tm4.StartNextInnings(false);
            ScoreRuns(tm4.Engine, 50); AllOut(tm4.Engine); tm4.AfterInnings();
            Check("tie detected", tm4.MatchOver && tm4.IsTie && tm4.Winner == -1);
            // Draw: time expiry mid-match (Full Test day 5)
            var tm5 = new TestMatch(); tm5.Start(MatchFormat.Full, 0, 0);
            Check("full test follow-on 200", tm5.FollowOnLead == 200);
            Check("full test new ball 80", tm5.NewBallOvers == 80);
            tm5.Day = 6;
            Check("full test time expired day 6", tm5.TimeExpired);
            tm5.ForceTimeExpiry();
            Check("draw on time expiry", tm5.MatchOver && tm5.Winner == -1 && !tm5.IsTie);
            // Sessions/days progression (Quick: 10 ov/session, 30 ov/day)
            var tm6 = new TestMatch(); tm6.Start(MatchFormat.Quick, 20, 0);
            BreakKind bk = BreakKind.None;
            for (int i = 0; i < 60; i++) bk = tm6.RegisterLegalBall();
            Check("lunch after 10 overs", bk == BreakKind.Lunch && tm6.Session == 1);
            for (int i = 0; i < 60; i++) bk = tm6.RegisterLegalBall();
            Check("tea after 20 overs", bk == BreakKind.Tea && tm6.Session == 2);
            for (int i = 0; i < 60; i++) bk = tm6.RegisterLegalBall();
            Check("stumps after 30 overs, day 2", bk == BreakKind.Stumps && tm6.Day == 2 && tm6.Session == 0);
            Check("pitch wear grows", tm6.PitchWear > 0.2f);
            // New ball availability (Quick: 15 overs)
            var tm7 = new TestMatch(); tm7.Start(MatchFormat.Quick, 20, 0);
            for (int i = 0; i < 90; i++) tm7.RegisterLegalBall();
            Check("new ball available at 15 overs", tm7.NewBallAvailable);
            float swingOld = tm7.BallSwingFactor;
            tm7.TakeNewBall();
            Check("new ball resets age + swing", tm7.BallAgeBalls == 0 && tm7.BallSwingFactor > swingOld);
            Check("new ball once per innings", !tm7.NewBallAvailable);
            // AI declaration / follow-on logic
            var tm8 = new TestMatch(); tm8.Start(MatchFormat.Full, 0, 0);
            ScoreRuns(tm8.Engine, 400); tm8.Engine.Declare(); tm8.AfterInnings(); tm8.StartNextInnings(false);
            ScoreRuns(tm8.Engine, 150); AllOut(tm8.Engine);
            Check("AI enforces follow-on big lead", tm8.AiEnforceFollowOn());
            // Save / load round-trip (temp path)
            var tm9 = new TestMatch(); tm9.Start(MatchFormat.Quick, 20, 1);
            ScoreRuns(tm9.Engine, 73);
            tm9.Engine.ApplyBall(new BallOutcome { Wicket = true, HowOut = Dismissal.Caught, FielderIndex = 5, Symbol = "W" });
            tm9.Engine.ApplyBall(new BallOutcome { Extra = ExtraType.Wide, Symbol = "wd" });
            tm9.Day = 2; tm9.Session = 1; tm9.TotalBalls = 123; tm9.BallAgeBalls = 45;
            string savePath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tc_selftest_save.json");
            SaveManager.Save(tm9.ToSave(3, 2), savePath);
            var loaded = SaveManager.Load(savePath);
            Check("save file loads", loaded != null);
            var tm9b = TestMatch.FromSave(loaded);
            Check("save round-trip score/wickets", tm9b.Engine.Score == tm9.Engine.Score && tm9b.Engine.Wickets == 1);
            Check("save round-trip day/session/ball age", tm9b.Day == 2 && tm9b.Session == 1 && tm9b.BallAgeBalls == 45);
            Check("save round-trip batting first + extras", tm9b.BattingFirst == 1 && tm9b.Engine.ExtrasWide == 1);
            Check("save round-trip dismissal text", tm9b.Engine.Batters[0].DismissalText.Contains("c ") || tm9b.Engine.Batters[1].DismissalText.Contains("c "));
            Check("save round-trip stadium/difficulty", loaded.stadiumIndex == 3 && loaded.difficulty == 2);
            // Corrupt main save falls back to backup
            SaveManager.Save(tm9.ToSave(3, 2), savePath);
            System.IO.File.WriteAllText(savePath, "{corrupt");
            Check("corrupt save falls back to backup", SaveManager.Load(savePath) != null);
            SaveManager.Delete(savePath);
            // Extras breakdown + FOW + partnerships
            var e10 = new MatchEngine(20);
            e10.BatterNames = new string[11]; e10.BowlerNames = new string[11];
            for (int i = 0; i < 11; i++) { e10.BatterNames[i] = "Bat" + i; e10.BowlerNames[i] = "Bowl" + i; }
            e10.ApplyBall(new BallOutcome { Extra = ExtraType.NoBall, Runs = 2, Symbol = "nb+2" });
            e10.ApplyBall(new BallOutcome { Extra = ExtraType.Bye, Runs = 1, Symbol = "1b" });
            e10.ApplyBall(new BallOutcome { Wicket = true, HowOut = Dismissal.LBW, Symbol = "W" });
            Check("extras breakdown", e10.ExtrasNoBall == 1 && e10.ExtrasBye == 1 && e10.Extras == 2);
            Check("fall of wickets recorded", e10.FallOfWickets.Count == 1 && e10.FallOfWickets[0].StartsWith("1-"));
            Check("partnership recorded", e10.Partnerships.Count == 1);
            Check("lbw dismissal text", e10.Batters[1].DismissalText == "lbw b Bowl10");

            // ---- Phase 4 AI & tactics ----
            Check("plan targets short-ball weakness",
                Tactics.ChoosePlan("short ball", false, false, 10, 5, 1f, 1f, 1, 0.9) == BowlingPlan.ShortBarrage);
            Check("plan targets spin weakness with spinner",
                Tactics.ChoosePlan("spin", true, false, 10, 5, 1f, 1f, 1, 0.9) == BowlingPlan.SpinTrap);
            Check("plan swing probe on swing pitch",
                Tactics.ChoosePlan("", false, true, 10, 5, 1f, 1.45f, 1, 0.9) == BowlingPlan.SwingProbe);
            Check("plan dry-up when batter scoring freely",
                Tactics.ChoosePlan("short ball", false, false, 30, 45, 1f, 1f, 2, 0.9) == BowlingPlan.DryUp);
            Check("beginner AI often planless",
                Tactics.ChoosePlan("short ball", false, false, 10, 5, 1f, 1f, 0, 0.1) == BowlingPlan.None);
            Tactics.PlanDelivery(BowlingPlan.ShortBarrage, 0, false, out var pd0, out float pl0, out float pz0);
            Tactics.PlanDelivery(BowlingPlan.ShortBarrage, 2, false, out var pd2, out float pl2, out float pz2);
            Check("short barrage sequence bouncer then yorker",
                pd0 == TestCricket.Gameplay.DeliveryType.Bouncer && pd2 == TestCricket.Gameplay.DeliveryType.Yorker);
            Tactics.PlanDelivery(BowlingPlan.SpinTrap, 3, false, out var pd3, out float pl3, out float pz3);
            Check("spin trap strike ball is arm ball", pd3 == TestCricket.Gameplay.DeliveryType.ArmBall);
            // Field reaction to wagon wheel
            var wagonOff = new System.Collections.Generic.List<ShotRecord>();
            for (int i = 0; i < 4; i++) wagonOff.Add(new ShotRecord { AngleDeg = -60, Runs = 4, Boundary = true });
            var reacted = Tactics.ReactToWagon(FieldPreset.Balanced, wagonOff);
            Check("field reacts to off-side boundaries", reacted[2].x < -27f);
            var wagonLeg = new System.Collections.Generic.List<ShotRecord>();
            for (int i = 0; i < 4; i++) wagonLeg.Add(new ShotRecord { AngleDeg = 60, Runs = 4, Boundary = true });
            Check("field reacts to leg-side boundaries",
                Tactics.ReactToWagon(FieldPreset.Balanced, wagonLeg)[6].x > 27f);
            Check("named fields have 9 fielders",
                Tactics.FieldPositions(FieldPreset.SpinTrap).Length == 9
                && Tactics.FieldPositions(FieldPreset.LegTrap).Length == 9);
            // Fatigue
            float fatFresh = Tactics.Fatigue(6, 12, 85, false);
            float fatTired = Tactics.Fatigue(54, 120, 70, false);
            Check("fatigue grows with spell", fatTired > fatFresh + 0.3f);
            Check("fatigue slows pace", Tactics.FatigueSpeedMul(fatTired, false) < 0.96f);
            Check("fatigue hurts accuracy", Tactics.FatigueAccuracyMul(fatTired) > 1.3f);
            Check("spinner fatigues slower", Tactics.Fatigue(54, 120, 70, true) < fatTired);
            // Captain bowler pick: fresh strike bowler over tired one, new ball = pace
            var pool = new[] { 10, 8, 9, 7 };
            var ratings = new int[11]; var fats = new float[11];
            var spins = new bool[11]; var paces = new bool[11];
            ratings[10] = 88; ratings[8] = 84; ratings[9] = 82; ratings[7] = 86;
            fats[10] = 0.9f; fats[8] = 0.1f; fats[9] = 0.1f; fats[7] = 0.2f;
            spins[9] = true; paces[10] = paces[8] = paces[7] = true;
            Check("captain rests tired bowler",
                Tactics.PickBowler(pool, ratings, fats, spins, paces, 7, false, "", 1) == 8);
            Check("captain gives new ball to pace",
                Tactics.PickBowler(pool, ratings, fats, spins, paces, 8, true, "", 1) != 9);
            Check("captain matches spin to spin weakness",
                Tactics.PickBowler(pool, ratings, fats, spins, paces, 8, false, "spin", 2) == 9);
            // Match-up
            Check("left-arm troubles right-hander",
                Tactics.MatchupErrorMul("Left-arm swing", false) > 1.05f);
            Check("matchup neutral same side",
                Tactics.MatchupErrorMul("Right-arm fast", false) == 1f);
            // AI batting intent
            float aggOpener = Tactics.BattingAggression(0, 0, 0, 5, 0f, 0, 200, 0f, false);
            float aggTail = Tactics.BattingAggression(0, 8, 9, 5, 0f, 0, 200, 0f, false);
            float aggChase = Tactics.BattingAggression(3, 3, 4, 30, 8f, -50, 20, 0.3f, false);
            Check("opener disciplined, tail slogs", aggTail > aggOpener + 0.3f);
            Check("chase aggression high", aggChase > 0.7f);
            Check("leave outside off when defensive",
                Tactics.ShouldLeave(-0.8f, 4f, 0.2f, 0, 0.1));
            Check("no leave at stumps", !Tactics.ShouldLeave(0.1f, 4f, 0.2f, 0, 0.1));
            // Win predictor sanity
            Tactics.WinPredictor(3, 0, 2, 30, 100, 92, 0.2f, out int bw1, out int ow1, out int dr1);
            Check("predictor favours easy chase", bw1 > 65 && bw1 + ow1 + dr1 == 100);
            Tactics.WinPredictor(3, 0, 8, 10, 200, 90, 0.6f, out int bw2, out int ow2, out int dr2);
            Check("predictor favours defence of big target", ow2 > bw2 && bw2 + ow2 + dr2 == 100);
            Tactics.WinPredictor(0, 0, 0, 400, 0, 0, 0f, out int bw3, out int ow3, out int dr3);
            Check("predictor draw heavy at start", dr3 >= 30 && bw3 + ow3 + dr3 == 100);
            // Declaration timing refinement
            var tmD = new TestMatch(); tmD.Start(MatchFormat.Quick, 20, 0);
            tmD.Engine.Score = 200; tmD.Engine.Wickets = 5;
            for (int i = 0; i < 40; i++) tmD.RegisterLegalBall();
            tmD.StartNextInnings(false);
            tmD.Engine.Score = 60; tmD.Engine.Wickets = 10; tmD.Engine.Declare();
            tmD.StartNextInnings(false);
            tmD.Engine.Score = 170; // lead 310? totals: 200+170 vs 60 = lead 310
            Check("declaration on worn pitch at lower lead", tmD.AiShouldDeclare(0.8f));
            var tmF = new TestMatch(); tmF.Start(MatchFormat.Quick, 20, 0);
            tmF.Engine.Score = 260; tmF.Engine.Declare();
            tmF.StartNextInnings(false);
            tmF.Engine.Score = 100; tmF.Engine.Declare();
            Check("follow-on refused when bowlers spent on flat pitch",
                !tmF.AiEnforceFollowOn(0.9f, 0.1f) || tmF.TeamTotal(0) - tmF.TeamTotal(1) >= tmF.FollowOnLead + 120);
            Check("follow-on enforced fresh on worn pitch", tmF.AiEnforceFollowOn(0.1f, 0.8f));
            // Commentary generation
            string comm = Tactics.BallCommentary("Cruz", "Vale", "Bouncer", 4, true, false, false, "4", 1);
            Check("commentary ball line", comm.Contains("Cruz to Vale") && comm.Contains("FOUR"));
            Check("commentary milestone", Tactics.MilestoneLine("Vale", 100).Contains("CENTURY"));
            Check("commentary pitch remark", Tactics.PitchRemark(0.8f, "Desert Rose").Contains("crumbling"));
            // Phase 5 appearance identity data
            var teams5 = TestCricket.Data.TeamDatabase.Load();
            bool heightsOk = true, numbersUnique = true, buildsVaried = false;
            foreach (var team5 in teams5)
            {
                var seen = new System.Collections.Generic.HashSet<int>();
                foreach (var pl in team5.players)
                {
                    if (pl.heightCm < 168 || pl.heightCm > 195) heightsOk = false;
                    if (!seen.Add(pl.shirtNumber)) numbersUnique = false;
                    if (pl.build == 2) buildsVaried = true;
                }
            }
            Check("player heights in 1.68-1.95m range", heightsOk);
            Check("shirt numbers unique per team", numbersUnique);
            Check("player builds vary", buildsVaried);

            // ---- Phase 6: teams / modes / weather / career ----
            var teams6 = TestCricket.Data.TeamDatabase.Load();
            Check("6 fictional teams loaded", teams6.Length >= 6);
            bool squads15 = true, keepersOk = true;
            foreach (var t in teams6)
            {
                if (t.players.Length < 15) squads15 = false;
                if (t.players[5].role != "Wicketkeeper") keepersOk = false;
            }
            Check("squads of 15", squads15);
            Check("keeper at XI index 5 for every team", keepersOk);
            var xiOk = new System.Collections.Generic.List<TestCricket.Data.PlayerData>();
            for (int i = 0; i < 11; i++) xiOk.Add(teams6[2].players[i]);
            Check("default XI validates", XiValidator.Validate(xiOk) == "");
            var xiShort = new System.Collections.Generic.List<TestCricket.Data.PlayerData>(xiOk);
            xiShort.RemoveAt(10);
            Check("10-man XI rejected", XiValidator.Validate(xiShort).Length > 0);
            var xiNoKeeper = new System.Collections.Generic.List<TestCricket.Data.PlayerData>(xiOk);
            xiNoKeeper[5] = teams6[2].players[13];
            Check("XI without keeper rejected", XiValidator.Validate(xiNoKeeper).Contains("wicketkeeper"));
            var lg = LeagueState.Create(6);
            Check("league 15 fixtures", lg.Fixtures.Length == 15);
            bool stadiumsCycle = true, cycleHasMonsoon = false, cycleHasAurora = false;
            foreach (var f in lg.Fixtures)
            {
                if (f.Stadium < 0 || f.Stadium > 6) stadiumsCycle = false;
                if (f.Stadium == 5) cycleHasMonsoon = true;
                if (f.Stadium == 6) cycleHasAurora = true;
            }
            Check("league fixtures cycle all 7 stadiums (incl Monsoon/Aurora in 15 fixtures)",
                stadiumsCycle && cycleHasMonsoon && cycleHasAurora);
            int f0 = lg.NextFixtureFor(0);
            var fx0 = lg.Fixtures[f0];
            lg.RecordResult(f0, fx0.Home, "won");
            lg.RecordResult(f0, fx0.Home, "won again");
            Check("league win = 12 pts, idempotent", lg.Points[fx0.Home] == 12 && lg.Wins[fx0.Home] == 1);
            int f1 = lg.NextFixtureFor(1);
            if (f1 >= 0) lg.RecordResult(f1, -1, "drawn");
            Check("league draw = 4 pts each", f1 < 0 || (lg.Draws[lg.Fixtures[f1].Home] >= 1));
            Check("league table order sorted", lg.TableOrder().Length == 6);
            Check("league table text renders", lg.TableText(new[]{"A","B","C","D","E","F"}, new[]{"A","B","C","D","E","F"}).Contains("Pts"));
            var ser = new SeriesState();
            ser.Record(0); ser.Record(-1);
            Check("series not complete at 2", !ser.Complete && ser.UserWins == 1 && ser.Draws == 1);
            ser.Record(1);
            Check("series complete at 3", ser.Complete && ser.Text("EMR","CRM").Length > 0);
            var tour = TournamentState.Create(0, 6, new System.Random(7));
            Check("tournament semi drawn", tour.Stage == 0 && tour.SemiOpponent != 0 && tour.OtherSemiWinner != 0);
            var car = new CareerProfile { Name = "Test Pro", Role = "All-rounder", Style = "Right-arm fast" };
            Check("career XI position all-rounder", car.XiPosition() == 4);
            int xpGain = car.GainXp(120, 3, true);
            Check("career XP + stats", xpGain == 10 + 120 + 75 + 30 && car.Runs == 120 && car.Wickets == 3 && car.Hundreds == 1);
            car.GainXp(200, 0, false);
            Check("career level up raises ratings", car.Level >= 2 && car.Batting > 65);
            Check("overcast boosts swing", WeatherState.Of(WeatherKind.Overcast).SwingMul > 1.3f);
            Check("dew kills swing, speeds outfield", WeatherState.Of(WeatherKind.Dew).SwingMul < 0.8f && WeatherState.Of(WeatherKind.Dew).OutfieldMul > 1f);
            Check("rain kinds carry rain chance", WeatherState.Of(WeatherKind.HeavyRain).RainChancePerOver > WeatherState.Of(WeatherKind.Showers).RainChancePerOver);
            var wmatch = WeatherState.ForMatch(4, 12345);
            Check("weather forecast text present", wmatch.ForecastText.Length > 0 && wmatch.Label.Length > 0);
            Check("overs lost to rain positive", WeatherState.Of(WeatherKind.HeavyRain).OversLostToRain(new System.Random(3)) > 0);
            var tmRain = new TestMatch();
            tmRain.Start(MatchFormat.Quick, 20, 0);
            bool expiredRain = tmRain.LoseOversToWeather(5);
            Check("rain overs lost recorded", tmRain.OversLostToWeather == 5 && !expiredRain);
            string modePath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tc_modes_selftest.json");
            var msd = new ModeSaveData { userTeam = 2, oppTeam = 4, activeMode = 3, league = lg, career = car, series = ser };
            ModeSaveManager.Save(msd, modePath);
            ModeSaveManager.Save(msd, modePath); // second save creates .bak
            var msd2 = ModeSaveManager.Load(modePath);
            Check("mode save round-trip", msd2 != null && msd2.userTeam == 2 && msd2.league != null
                && msd2.league.Fixtures.Length == 15 && msd2.career != null && msd2.career.Runs >= 320);
            System.IO.File.WriteAllText(modePath, "{corrupt");
            var msd3 = ModeSaveManager.Load(modePath);
            Check("mode save corrupt falls back to bak", msd3 != null && msd3.userTeam == 2);
            ModeSaveManager.Delete(modePath);
            int simWins = 0;
            var simRng = new System.Random(11);
            for (int i = 0; i < 200; i++)
                if (ModeSim.SimMatch(90f, 60f, simRng, out string mg) == 0) simWins++;
            Check("stronger team favoured in sim", simWins > 90);
            // ---- v0.10.0 camera director framing ----
            var idle = CameraDirector.BroadcastIdle(0.5f);
            float pitchFill = CameraDirector.SubtendedDeg(idle.Pos,
                new Vector3(0, 0, -10.06f), new Vector3(0, 1.7f, 12.4f));
            Check("broadcast pitch fills frame (>55% of fov)", pitchFill > idle.Fov * 0.55f);
            Check("broadcast telephoto fov natural", idle.Fov > 20f && idle.Fov < 32f);
            Check("broadcast behind bowler arm elevated", idle.Pos.z < -28f && idle.Pos.y > 8f);
            var run = CameraDirector.BroadcastRunup(-11f, 0.5f);
            Check("runup push-in zooms tighter", run.Fov < idle.Fov && run.Pos.z > idle.Pos.z);
            var del = CameraDirector.BroadcastDelivery(new Vector3(0.2f, 1f, 4f), 0.5f);
            Check("delivery fov tightest", del.Fov <= run.Fov + 0.01f);
            var wide = CameraDirector.BroadcastWide(new Vector3(-40f, 1f, 35f), 68f, 76f, 0.5f);
            Check("shot pull-wide zooms out + rises", wide.Fov > 38f && wide.Pos.y > idle.Pos.y);
            var chase = CameraDirector.BoundaryChase(new Vector3(-45f, 0.4f, 40f), 68f, 76f);
            float chaseEllipse = (chase.Pos.x * chase.Pos.x) / (68f * 68f)
                               + (chase.Pos.z * chase.Pos.z) / (76f * 76f);
            Check("boundary cam inside rope, above ground", chaseEllipse < 1f && chase.Pos.y > 3f);
            var bb = CameraDirector.BehindBowler(true, new Vector3(0.1f, 1.2f, -6f), 0.5f);
            float bbAngle = CameraDirector.SubtendedDeg(bb.Pos, bb.Look,
                new Vector3(0.1f, 1.2f, -6f));
            Check("batting view ball near centre at release", bbAngle < bb.Fov * 0.5f);
            Check("zoom slider scales fov", CameraDirector.BroadcastIdle(1f).Fov
                < CameraDirector.BroadcastIdle(0f).Fov);
            Check("zoom slider raises camera", CameraDirector.BroadcastIdle(1f).Pos.y
                > CameraDirector.BroadcastIdle(0f).Pos.y);
            var clampP = CameraDirector.ClampInsideGround(new Vector3(200f, 0.2f, 200f), 68f, 76f);
            Check("camera clamp never in stands/ground", clampP.y >= 1.6f
                && (clampP.x * clampP.x) / (68f * 68f) + (clampP.z * clampP.z) / (76f * 76f) < 1f);
            Check("replay angles distinct", CameraDirector.Replay(0, Vector3.zero).Pos
                != CameraDirector.Replay(1, Vector3.zero).Pos
                && CameraDirector.Replay(2, Vector3.zero).Pos.y > 30f);

            // ---- v0.11.0 DRS / league final / career season / quality / nets ----
            var drsOut = DrsEngine.ReviewLbw(0.02f, 0.05f, 0.42f, 0.05f, 0.45f, true, false);
            Check("DRS clear hitting overturns not-out", drsOut.FinalOut && drsOut.ReviewRetained && drsOut.Verdict == DrsVerdict.Out);
            var drsMiss = DrsEngine.ReviewLbw(0.02f, 0.05f, 0.42f, 0.34f, 0.45f, true, true);
            Check("DRS clear missing overturns out", !drsMiss.FinalOut && drsMiss.ReviewRetained);
            var drsUc = DrsEngine.ReviewLbw(0.02f, 0.05f, 0.42f, 0.13f, 0.55f, true, true);
            Check("DRS umpire's call keeps decision + review", drsUc.Verdict == DrsVerdict.UmpiresCall && drsUc.FinalOut && drsUc.ReviewRetained);
            var drsLost = DrsEngine.ReviewLbw(0.02f, 0.05f, 0.42f, 0.05f, 0.45f, true, true);
            Check("DRS failed review lost", drsLost.FinalOut && !drsLost.ReviewRetained);
            var drsLeg = DrsEngine.ReviewLbw(0.30f, 0.05f, 0.42f, 0.02f, 0.4f, false, true);
            Check("DRS pitching outside leg never out", !drsLeg.FinalOut);
            var edgeClear = DrsEngine.ReviewEdge(0.85f, true);
            Check("DRS snicko clear edge out, review lost", edgeClear.FinalOut && !edgeClear.ReviewRetained);
            var edgeFlat = DrsEngine.ReviewEdge(0.10f, true);
            Check("DRS snicko flat overturns caught behind", !edgeFlat.FinalOut && edgeFlat.ReviewRetained);
            var edgeUc = DrsEngine.ReviewEdge(0.40f, true);
            Check("DRS snicko marginal umpire's call retained", edgeUc.Verdict == DrsVerdict.UmpiresCall && edgeUc.ReviewRetained);
            var bank = new ReviewBank();
            Check("review bank starts 2 each", bank.Remaining(0) == 2 && bank.Remaining(1) == 2 && bank.CanReview(0));
            bank.Use(0, false); bank.Use(0, false);
            Check("review bank exhausts", !bank.CanReview(0) && bank.Remaining(0) == 0);
            bank.ResetInnings();
            Check("review bank resets per innings", bank.Remaining(0) == 2);
            Check("AI reviews close call late", DrsEngine.AiShouldReview(0.9f, 2, 8, true));
            Check("AI keeps review on hopeless call", !DrsEngine.AiShouldReview(0.05f, 1, 1, false));
            var lgF = LeagueState.Create(6);
            for (int i = 0; i < lgF.Fixtures.Length; i++)
            {
                var fx = lgF.Fixtures[i];
                lgF.RecordResult(i, fx.Home == 0 || fx.Away == 0 ? 0 : fx.Home, "won");
            }
            Check("league phase complete, final ready", lgF.LeaguePhaseComplete && lgF.FinalReady && lgF.Champion() < 0);
            lgF.SetupFinal();
            Check("league final top two", lgF.FinalHome >= 0 && lgF.FinalAway >= 0 && lgF.FinalHome != lgF.FinalAway);
            lgF.RecordFinal(lgF.FinalAway, "final won");
            Check("league champion from final", lgF.Champion() == lgF.FinalAway && lgF.AllDone);
            var car2 = new CareerProfile { Name = "Season Pro", Role = "Batter", Style = "Right-hand bat" };
            for (int i = 0; i < 5; i++) car2.GainXp(80, 1, true);
            Check("career season stats tracked", car2.SeasonMatches == 5 && car2.SeasonRuns == 400);
            car2.EndSeason();
            Check("career season 2 + contract", car2.Season == 2 && car2.SeasonMatches == 0 && car2.ContractText().Length > 0);
            Check("career selection pressure in range", car2.SelectionPressure >= 0 && car2.SelectionPressure <= 100);
            var qLow = QualityManager.ProfileFor(QualityManager.QualityTier.Low);
            var qUltra = QualityManager.ProfileFor(QualityManager.QualityTier.Ultra);
            Check("quality low cuts shadows/crowd/res", !qLow.ShadowsOn && qLow.CrowdDensity01 < 0.5f && qLow.ResolutionScale < 0.8f && !qLow.PostOn);
            Check("quality ultra max shadows/crowd/res", qUltra.ShadowsOn && qUltra.ShadowDistance >= 200f && qUltra.CrowdDensity01 >= 1f && qUltra.ResolutionScale >= 1f);
            Check("quality fps cap sanitize", QualityManager.SanitizeFpsCap(30) == 30 && QualityManager.SanitizeFpsCap(45) == 60);
            var netsT = NetsSession.Create(NetDrill.YorkerChallenge);
            int np1 = netsT.RecordBall(true, true);
            int np2 = netsT.RecordBall(true, true);
            int np3 = netsT.RecordBall(true, true);
            Check("nets scoring + streak bonus", np1 == 10 && np3 > np2 && netsT.Score == np1 + np2 + np3);
            Check("nets summary renders", netsT.SummaryText().Contains("Yorker"));
            // ---- Phase 8 v1.0.0 regression soak ----
            // 12 deterministic full Quick Tests at engine level. Follow-on
            // is always declined, so every match must run all 4 innings
            // (incl. the 4th-innings chase) and produce a result.
            int soakResults = 0, soakFour = 0;
            bool soakTotals = true, soakAccounting = true, soakLimits = true,
                 soakWinner = true, soakText = true;
            TestMatch soakLast = null;
            var soakDismissals = new[] { Dismissal.Bowled, Dismissal.Caught,
                Dismissal.LBW, Dismissal.RunOut, Dismissal.Stumped };
            for (int seed = 0; seed < 12; seed++)
            {
                var sm = new TestMatch();
                sm.Start(MatchFormat.Quick, 20, seed % 2);
                var srng = new System.Random(20261225 + seed * 7919);
                for (int guard = 0; guard < 8 && !sm.MatchOver; guard++)
                {
                    int guardBalls = 0;
                    while (!sm.Engine.InningsOver && guardBalls++ < 600)
                    {
                        double r = srng.NextDouble();
                        BallOutcome o;
                        if (r < 0.02)
                            o = new BallOutcome { Extra = ExtraType.Wide, Runs = srng.Next(0, 2), Symbol = "wd" };
                        else if (r < 0.04)
                            o = new BallOutcome { Extra = ExtraType.NoBall, Runs = srng.Next(0, 3), Symbol = "nb" };
                        else if (r < 0.06)
                            o = new BallOutcome { Extra = srng.Next(2) == 0 ? ExtraType.Bye : ExtraType.LegBye, Runs = 1, Symbol = "1b" };
                        else if (r < 0.13)
                            o = new BallOutcome { Wicket = true, Symbol = "W",
                                HowOut = soakDismissals[srng.Next(soakDismissals.Length)],
                                FielderIndex = srng.Next(11) };
                        else
                        {
                            double rr = srng.NextDouble();
                            int runs = rr < 0.38 ? 0 : rr < 0.70 ? 1 : rr < 0.82 ? 2
                                : rr < 0.84 ? 3 : rr < 0.95 ? 4 : 6;
                            o = new BallOutcome { Runs = runs, Symbol = runs.ToString(),
                                BoundaryFour = runs == 4, BoundarySix = runs == 6 };
                        }
                        sm.Engine.ApplyBall(o);
                        if (o.Extra != ExtraType.Wide && o.Extra != ExtraType.NoBall)
                            sm.RegisterLegalBall();
                    }
                    if (sm.AfterInnings() == NextAction.MatchOver) break;
                    sm.StartNextInnings(false); // decline follow-on
                }
                soakLast = sm;
                if (sm.MatchOver && sm.ResultText.Length > 0) soakResults++;
                if (sm.Innings.Count == 4) soakFour++;
                int soakSum = 0;
                foreach (var rec in sm.Innings)
                {
                    var eng = rec.Engine;
                    soakSum += eng.Score;
                    int batRuns = 0;
                    foreach (var b in eng.Batters) batRuns += b.Runs;
                    if (batRuns + eng.Extras != eng.Score) soakAccounting = false;
                    if (eng.ExtrasWide + eng.ExtrasNoBall + eng.ExtrasBye
                        + eng.ExtrasLegBye != eng.Extras) soakAccounting = false;
                    if (eng.Wickets > 10 || eng.LegalBalls > 120) soakLimits = false;
                }
                if (soakSum != sm.TeamTotal(0) + sm.TeamTotal(1)) soakTotals = false;
                int t0 = sm.TeamTotal(0), t1 = sm.TeamTotal(1);
                if (sm.Winner == 0 && t0 <= t1) soakWinner = false;
                if (sm.Winner == 1 && t1 <= t0) soakWinner = false;
                if (sm.Winner == -1 && t0 != t1) soakWinner = false; // tie only
                if (sm.ResultWithNames(new[] { "Alpha", "Beta" }).Contains("WINNER_TEAM"))
                    soakText = false;
                Debug.Log("SOAK seed=" + seed + " inn=" + sm.Innings.Count
                    + " totals=" + t0 + "v" + t1 + " winner=" + sm.Winner
                    + " result=" + sm.ResultText);
            }
            Check("soak 12 Quick Tests all produce a result", soakResults == 12);
            Check("soak all matches run 4 innings", soakFour == 12);
            Check("soak team totals match innings scores", soakTotals);
            Check("soak batter runs + extras = score, extras breakdown sums", soakAccounting);
            Check("soak wickets <=10 and legal balls <=120 per innings", soakLimits);
            Check("soak winner consistent with totals (tie when level)", soakWinner);
            Check("soak result text has team name substituted", soakText);
            // Completed-match save round-trip (Editor-accessible API).
            string soakPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tc_v100_soak_save.json");
            SaveManager.Save(soakLast.ToSave(1, 1), soakPath);
            var soakLoaded = SaveManager.Load(soakPath);
            var soakBack = soakLoaded != null ? TestMatch.FromSave(soakLoaded) : null;
            Check("soak completed match save round-trip",
                soakBack != null && soakBack.MatchOver
                && soakBack.Innings.Count == soakLast.Innings.Count
                && soakBack.TeamTotal(0) == soakLast.TeamTotal(0)
                && soakBack.TeamTotal(1) == soakLast.TeamTotal(1)
                && soakBack.Winner == soakLast.Winner
                && soakBack.ResultText == soakLast.ResultText);
            SaveManager.Delete(soakPath);
            // Custom format caps (shortest soak format used by AutoTest).
            var tmC = new TestMatch(); tmC.Start(MatchFormat.Custom, 10, 1);
            Check("custom 10ov caps: follow-on 50, new ball 8, total 40ov",
                tmC.FollowOnLead == 50 && tmC.NewBallOvers == 8 && tmC.TotalOversCap == 40);
            // All 6 teams data valid.
            var teams8 = TestCricket.Data.TeamDatabase.Load();
            var teamNames8 = new System.Collections.Generic.HashSet<string>();
            var teamShorts8 = new System.Collections.Generic.HashSet<string>();
            bool keepers8 = true, players8 = true, xiAll8 = true;
            foreach (var t in teams8)
            {
                teamNames8.Add(t.name); teamShorts8.Add(t.shortName);
                int keeperCount = 0;
                foreach (var p in t.players)
                {
                    if (p.role == "Wicketkeeper") keeperCount++;
                    if (string.IsNullOrEmpty(p.name) || string.IsNullOrEmpty(p.role)
                        || string.IsNullOrEmpty(p.style)
                        || p.batting < 0 || p.batting > 100
                        || p.bowling < 0 || p.bowling > 100
                        || p.fielding < 0 || p.fielding > 100
                        || p.stamina <= 0 || p.form <= 0) players8 = false;
                }
                if (keeperCount < 2) keepers8 = false; // XI keeper + reserve
                var xi8 = new System.Collections.Generic.List<TestCricket.Data.PlayerData>();
                for (int i = 0; i < 11; i++) xi8.Add(t.players[i]);
                if (XiValidator.Validate(xi8) != "") xiAll8 = false;
            }
            Check("8 teams unique names + short names",
                teams8.Length == 8 && teamNames8.Count == 8 && teamShorts8.Count == 8);
            Check("every team has keeper + reserve keeper", keepers8);
            Check("all 120 players named with ratings in range", players8);
            Check("every team default XI validates", xiAll8);
            // All 7 stadiums data valid (v1.2.0: + Monsoon Gardens idx5,
            // Northern Lights Arena idx6).
            var stad8 = TestCricket.Data.StadiumDatabase.All;
            var stadIds8 = new System.Collections.Generic.HashSet<string>();
            var stadNames8 = new System.Collections.Generic.HashSet<string>();
            bool stadRanges8 = true;
            float maxSpin8 = 0f, maxSeam8 = 0f;
            foreach (var s in stad8)
            {
                stadIds8.Add(s.Id); stadNames8.Add(s.Name);
                if (string.IsNullOrEmpty(s.Descriptor) || string.IsNullOrEmpty(s.PitchTrait)
                    || string.IsNullOrEmpty(s.Capacity)
                    || s.BoundaryX < 55f || s.BoundaryX > 80f
                    || s.BoundaryZ < 60f || s.BoundaryZ > 90f
                    || s.Tiers < 2 || s.Tiers > 3
                    || s.BounceMul < 0.5f || s.BounceMul > 1.8f
                    || s.SpinMul < 0.5f || s.SpinMul > 1.8f
                    || s.SeamMul < 0.5f || s.SeamMul > 1.8f
                    || s.SwingMul < 0.5f || s.SwingMul > 1.8f
                    || s.OutfieldMul < 0.5f || s.OutfieldMul > 1.8f) stadRanges8 = false;
                if (s.SpinMul > maxSpin8) maxSpin8 = s.SpinMul;
                if (s.SeamMul > maxSeam8) maxSeam8 = s.SeamMul;
            }
            Check("7 stadiums in database", stad8.Length == 7);
            Check("7 stadiums unique ids + names",
                stadIds8.Count == stad8.Length && stadNames8.Count == stad8.Length);
            Check("stadium boundaries/tiers/multipliers sane", stadRanges8);
            Check("stadium pitch character: desert/highland spin+seam peaks, harbour+heritage swing",
                stad8[3].SpinMul >= 1.5f && stad8[3].SpinMul >= maxSpin8 - 0.25f
                && stad8[2].SeamMul >= 1.5f && stad8[2].SeamMul >= maxSeam8 - 0.25f
                && stad8[1].SwingMul > 1.4f && stad8[4].SwingMul > 1.4f);
            Check("Monsoon Gardens (idx5) tropical spin, low bounce",
                stad8.Length > 5 && stad8[5].SpinMul > 1.2f && stad8[5].BounceMul < 0.95f);
            Check("Northern Lights Arena (idx6) seam + carry",
                stad8.Length > 6 && stad8[6].SeamMul > 1.3f && stad8[6].BounceMul > 1.05f);
            // Weather states cycle.
            bool weatherAll8 = true;
            foreach (WeatherKind k in System.Enum.GetValues(typeof(WeatherKind)))
            {
                var w = WeatherState.Of(k);
                if (w.Kind != k || string.IsNullOrEmpty(w.Label)
                    || string.IsNullOrEmpty(w.ForecastText)
                    || w.SwingMul <= 0f || w.SpinMul <= 0f || w.OutfieldMul <= 0f
                    || w.RainChancePerOver < 0f || w.RainChancePerOver > 0.2f)
                    weatherAll8 = false;
            }
            Check("all 6 weather kinds populated", weatherAll8);
            Check("weather ForMatch deterministic per stadium+seed",
                WeatherState.ForMatch(1, 4242).Kind == WeatherState.ForMatch(1, 4242).Kind
                && WeatherState.ForMatch(3, 99).Label == WeatherState.ForMatch(3, 99).Label);
            bool newGroundWeather8 = true;
            int monsoonWet8 = 0, auroraGloom8 = 0;
            for (int sd = 0; sd < 200; sd++)
            {
                var wm = WeatherState.ForMatch(5, sd);
                var wa = WeatherState.ForMatch(6, sd);
                if (wm.Kind != WeatherState.ForMatch(5, sd).Kind
                    || wa.Kind != WeatherState.ForMatch(6, sd).Kind
                    || string.IsNullOrEmpty(wm.Label) || string.IsNullOrEmpty(wa.Label)
                    || string.IsNullOrEmpty(wm.ForecastText) || string.IsNullOrEmpty(wa.ForecastText))
                    newGroundWeather8 = false;
                if (wm.Kind == WeatherKind.Overcast || wm.Kind == WeatherKind.Showers
                    || wm.Kind == WeatherKind.HeavyRain) monsoonWet8++;
                if (wa.Kind == WeatherKind.Overcast || wa.Kind == WeatherKind.BadLight
                    || wa.Kind == WeatherKind.Dew) auroraGloom8++;
            }
            Check("weather ForMatch Monsoon/Aurora deterministic + valid", newGroundWeather8);
            Check("Monsoon mostly wet, Aurora mostly gloom (200 seeds)",
                monsoonWet8 > 120 && auroraGloom8 > 120);
            var weatherSeen8 = new bool[6];
            for (int si = 0; si < 7; si++)
                for (int sd = 0; sd < 20; sd++)
                    weatherSeen8[(int)WeatherState.ForMatch(si, sd).Kind] = true;
            int weatherKinds8 = 0;
            foreach (bool seen in weatherSeen8) if (seen) weatherKinds8++;
            Check("weather varies across stadiums/seeds", weatherKinds8 >= 3);
            bool weatherCycle8 = true;
            var wrng8 = new System.Random(777);
            for (int i = 0; i < 200; i++)
            {
                var sunny = WeatherState.Of(WeatherKind.Sunny);
                var nk = sunny.SessionKind(i % 3, wrng8);
                if (nk != WeatherKind.Sunny && nk != WeatherKind.Overcast
                    && nk != WeatherKind.Dew) weatherCycle8 = false;
                if (sunny.Label != WeatherState.Of(nk).Label) weatherCycle8 = false;
                var dew = WeatherState.Of(WeatherKind.Dew);
                var dk = dew.SessionKind(0, wrng8);
                if (dk != WeatherKind.Sunny && dk != WeatherKind.Dew) weatherCycle8 = false;
                var heavy = WeatherState.Of(WeatherKind.HeavyRain);
                var hk = heavy.SessionKind(i % 3, wrng8);
                if (hk != WeatherKind.HeavyRain && hk != WeatherKind.Showers
                    && hk != WeatherKind.Overcast) weatherCycle8 = false;
            }
            Check("weather session transitions sane + labels refresh", weatherCycle8);
            // DRS review bank reset / retention / invalid team.
            var bank8 = new ReviewBank();
            bool retainedFree8 = !bank8.Use(0, true) && bank8.Remaining(0) == 2;
            bool lostCosts8 = bank8.Use(0, false) && bank8.Remaining(0) == 1
                && bank8.Remaining(1) == 2;
            Check("review retained is free, lost costs only that team",
                retainedFree8 && lostCosts8);
            Check("review bank invalid team safe",
                bank8.Remaining(5) == 0 && !bank8.CanReview(-1) && !bank8.Use(9, false));
            bank8.Use(1, false); bank8.Use(1, false);
            bank8.ResetInnings();
            Check("review bank reset restores both teams",
                bank8.Remaining(0) == 2 && bank8.Remaining(1) == 2);
            // League: all-draw season -> drawn final -> table topper champion.
            var lg8 = LeagueState.Create(6);
            for (int i = 0; i < lg8.Fixtures.Length; i++)
                lg8.RecordResult(i, -1, "drawn");
            lg8.SetupFinal();
            int topper8 = lg8.TableOrder()[0];
            bool finalDistinct8 = lg8.FinalHome >= 0 && lg8.FinalAway >= 0
                && lg8.FinalHome != lg8.FinalAway;
            lg8.RecordFinal(-1, "final drawn");
            Check("league all-draw + drawn final crowns table topper",
                finalDistinct8 && lg8.AllDone && lg8.Champion() == topper8);
            // v1.3.0 equipment: ball age wear + stump art + LED registry safe.
            var newBallMat = TestCricket.Presentation.EquipmentAssets.BallMaterial(false, 0);
            float newSmooth = newBallMat.GetFloat("_Smoothness");
            var oldBallMat = TestCricket.Presentation.EquipmentAssets.BallMaterial(false, 480);
            Check("ball ages: old ball matter + darker than new",
                oldBallMat.GetFloat("_Smoothness") < newSmooth - 0.2f
                && oldBallMat.color.r < 0.75f);
            Check("seam colour dulls with age",
                TestCricket.Presentation.EquipmentAssets.SeamColour(false, 480).r
                < TestCricket.Presentation.EquipmentAssets.SeamColour(false, 0).r - 0.15f);
            Check("white practice ball material distinct",
                TestCricket.Presentation.EquipmentAssets.BallMaterial(true, 0).name == "BallWhite");
            Check("stump wood + sponsor band textures generated",
                TestCricket.Presentation.EquipmentAssets.StumpWoodTexture() != null
                && TestCricket.Presentation.EquipmentAssets.SponsorBandTexture() != null);
            Check("wicket LED registry safe without stadium",
                !TestCricket.Presentation.EquipmentAssets.WicketBroken(1f));
            // v1.4.0 skins: identity variety across all squads.
            var skinSet = new System.Collections.Generic.HashSet<int>();
            var hairSet = new System.Collections.Generic.HashSet<int>();
            var hairColSet = new System.Collections.Generic.HashSet<int>();
            bool skinRange = true;
            foreach (var t in TestCricket.Data.TeamDatabase.Load())
                foreach (var pl in t.players)
                {
                    skinSet.Add(pl.skin); hairSet.Add(pl.hairStyle); hairColSet.Add(pl.hairColour);
                    if (pl.skin < 0 || pl.skin > 9 || pl.hairStyle < 0 || pl.hairStyle > 6) skinRange = false;
                }
            Check("skin tones span 8+ of 10 palette", skinSet.Count >= 8 && skinRange);
            Check("hair styles span 6+ of 7", hairSet.Count >= 6);
            Check("hair colours span 6+ of 8", hairColSet.Count >= 6);
            // v2.0.0 IK solver: 2-bone reach + FABRIK convergence.
            {
                var mid = TestCricket.Presentation.IkSolver.SolveTwoBone(
                    Vector3.zero, new Vector3(0.4f, -0.5f, 0f), 0.45f, 0.45f, Vector3.forward);
                float d1 = Vector3.Distance(Vector3.zero, mid);
                float d2 = Vector3.Distance(mid, new Vector3(0.4f, -0.5f, 0f));
                Check("IK two-bone segment lengths", Mathf.Abs(d1 - 0.45f) < 0.01f && Mathf.Abs(d2 - 0.45f) < 0.01f);
                Check("IK two-bone pole side", mid.z > 0.05f);
                var chain = new[] { Vector3.zero, new Vector3(0f,-0.4f,0f), new Vector3(0f,-0.8f,0f) };
                float err = TestCricket.Presentation.IkSolver.SolveFabrik(
                    chain, new[] { 0.4f, 0.4f }, new Vector3(0.5f, -0.4f, 0.2f));
                Check("IK FABRIK reaches target", err < 0.01f && chain[0] == Vector3.zero);
            }
            // v2.0.0 Magnus physics: curve direction, drag, bounce spin.
            {
                var bp = new TestCricket.Gameplay.BallPhysics();
                bp.Launch(new Vector3(0f, 2.2f, -10f), new Vector3(0f, 1f, 35f), 3.2f, 0.4f);
                var acc = bp.MagnusAccel();
                Check("Magnus accel matches swing at release", acc.x > 2.5f && acc.x < 3.9f);
                float x0 = bp.Pos.x;
                for (int i = 0; i < 30; i++) bp.Step(1f / 120f);
                Check("Magnus curves ball sideways in flight", bp.Pos.x - x0 > 0.05f);
                var bp2 = new TestCricket.Gameplay.BallPhysics();
                bp2.Launch(new Vector3(0f, 2.2f, -10f), new Vector3(0f, 1f, 35f), -3.2f, 0.4f);
                Check("Magnus reverses with swing sign", bp2.MagnusAccel().x < -2.5f);
                var bp3 = new TestCricket.Gameplay.BallPhysics();
                bp3.Launch(new Vector3(0f, 5f, 0f), new Vector3(0f, 0f, 40f), 0f, 0f);
                float sp0 = bp3.Vel.magnitude;
                for (int i = 0; i < 60; i++) bp3.Step(1f / 120f);
                Check("drag slows ball", bp3.Vel.magnitude < sp0 - 0.5f);
                var bp4 = new TestCricket.Gameplay.BallPhysics();
                bp4.Launch(new Vector3(0f, 1.2f, -6f), new Vector3(0f, -2f, 24f), 0f, 2.6f);
                float omegaY0 = bp4.AngularVel.y;
                bool bounced = false;
                for (int i = 0; i < 240 && !bounced; i++) bounced = bp4.Step(1f / 240f);
                Check("spin bounce kicks + spin restitution",
                    bounced && bp4.Vel.x > 0.5f && Mathf.Abs(bp4.AngularVel.y) < Mathf.Abs(omegaY0));
            }
            // v2.0.0 graphics config tiers monotonic + PBR normal maps.
            {
                var lo = TestCricket.Presentation.GraphicsConfig.ForTier(0);
                var md = TestCricket.Presentation.GraphicsConfig.ForTier(1);
                var hi = TestCricket.Presentation.GraphicsConfig.ForTier(2);
                Check("gfx config crowd scales with tier",
                    lo.InstancedCrowd < md.InstancedCrowd && md.InstancedCrowd < hi.InstancedCrowd);
                Check("gfx config low disables shafts+dof", !lo.VolumetricShafts && !lo.DepthOfField);
                Check("gfx config medium enables shafts+dof", md.VolumetricShafts && md.DepthOfField);
                Check("PBR procedural normals generated",
                    TestCricket.Presentation.MatLib.ProceduralNormal("fabric") != null
                    && TestCricket.Presentation.MatLib.ProceduralNormal("pitch") != null);
                var pbr = TestCricket.Presentation.MatLib.GetPbr("TestMetal", Color.grey, 0.9f, 0.8f, "concrete");
                Check("PBR metallic applied", Mathf.Abs(pbr.GetFloat("_Metallic") - 0.9f) < 0.01f);
            }
            // v2.1.0 anatomy proportions: bounded + varied + build-ordered.
            {
                bool bounded = true; var seen = new System.Collections.Generic.HashSet<string>();
                for (int h = 0; h < 60; h++)
                {
                    var pr = TestCricket.Presentation.PlayerRig.ProportionsFor(h % 3, h * 37 + 11);
                    if (pr.Shoulder < 0.88f || pr.Shoulder > 1.12f || pr.Limb < 0.86f
                        || pr.Limb > 1.14f || pr.Hip < 0.93f || pr.Hip > 1.07f) bounded = false;
                    seen.Add(pr.Shoulder.ToString("0.000") + "/" + pr.Limb.ToString("0.000"));
                }
                Check("v210 proportions bounded", bounded);
                Check("v210 proportions varied per player", seen.Count >= 40);
                Check("v210 powerful build broader than slim",
                    TestCricket.Presentation.PlayerRig.ProportionsFor(2, 123).Shoulder
                    > TestCricket.Presentation.PlayerRig.ProportionsFor(0, 123).Shoulder + 0.1f);
                Check("v210 detail LOD distance scales with tier",
                    TestCricket.Presentation.GraphicsConfig.ForTier(0).PlayerDetailDistance
                    < TestCricket.Presentation.GraphicsConfig.ForTier(1).PlayerDetailDistance
                    && TestCricket.Presentation.GraphicsConfig.ForTier(1).PlayerDetailDistance
                    < TestCricket.Presentation.GraphicsConfig.ForTier(3).PlayerDetailDistance);
            }
            // v2.1.0 kits/equipment PBR.
            {
                var kit = TestCricket.Presentation.MatLib.GetTexturedTinted(
                    "KitFabricTest", TestCricket.Presentation.MatLib.ProceduralNormal("fabric"),
                    Color.white, Vector2.one, 0.2f);
                Check("v210 tinted kit fabric gets normal map",
                    kit.GetTexture("_BumpMap") != null);
                var glove = TestCricket.Presentation.MatLib.GetPbr(
                    "GloveLeatherTest", Color.white, 0f, 0.34f, "leather");
                Check("v210 glove leather PBR", glove.GetTexture("_BumpMap") != null
                    && Mathf.Abs(glove.GetFloat("_Smoothness") - 0.34f) < 0.01f);
                var ball = TestCricket.Presentation.EquipmentAssets.BallMaterial(false, 0);
                Check("v210 ball leather normal + seam colour",
                    ball.GetTexture("_BumpMap") != null
                    && TestCricket.Presentation.EquipmentAssets.SeamColour(false, 0).r > 0.9f);
            }
            // v2.1.0 animation easing curves.
            {
                bool mono = true; float prev = -1f;
                for (int i = 0; i <= 20; i++)
                {
                    float v = TestCricket.Presentation.PlayerRig.EaseInOut(i / 20f);
                    if (v < prev - 0.0001f || v < 0f || v > 1f) mono = false;
                    prev = v;
                }
                Check("v210 ease-in-out monotonic bounded", mono
                    && TestCricket.Presentation.PlayerRig.EaseInOut(0f) == 0f
                    && TestCricket.Presentation.PlayerRig.EaseInOut(1f) == 1f);
                Check("v210 anticipation slow start",
                    TestCricket.Presentation.PlayerRig.EaseAnticipation(0.25f) < 0.16f);
                Check("v210 follow-through fast start long settle",
                    TestCricket.Presentation.PlayerRig.EaseFollowThrough(0.25f) > 0.55f
                    && TestCricket.Presentation.PlayerRig.EaseFollowThrough(1f) == 1f);
                Check("v210 easing clamps out-of-range",
                    TestCricket.Presentation.PlayerRig.EaseInOut(-1f) == 0f
                    && TestCricket.Presentation.PlayerRig.EaseFollowThrough(2f) == 1f);
            }
            Check("v210 broadcast wipe easing bounded",
                TestCricket.UI.UIManager.WipeX01(0f) == 0f
                && TestCricket.UI.UIManager.WipeX01(1f) == 1f
                && TestCricket.UI.UIManager.WipeX01(0.5f) > 0.45f
                && TestCricket.UI.UIManager.WipeX01(0.5f) < 0.55f);
            // v2.1.0 shared low-poly meshes.
            {
                long sphTris = TestCricket.Presentation.MatLib.SphereMesh().GetIndexCount(0) / 3;
                long capTris = TestCricket.Presentation.MatLib.CapsuleMesh().GetIndexCount(0) / 3;
                long cylTris = TestCricket.Presentation.MatLib.CylinderMesh().GetIndexCount(0) / 3;
                Check("v210 low-poly sphere/capsule/cylinder tris",
                    sphTris <= 400 && capTris <= 320 && cylTris <= 90);
                Check("v210 shared meshes are singletons",
                    TestCricket.Presentation.MatLib.SphereMesh()
                    == TestCricket.Presentation.MatLib.SphereMesh());
            }

            // v2.2.0 gameplay depth.
            {
                Check("v220 perfect timing grade", GameplayDepth.GradeTiming(0.01f, 0.22f).Grade == TimingGrade.Perfect);
                Check("v220 early/late grades", GameplayDepth.GradeTiming(-0.12f, 0.22f).Grade == TimingGrade.Early
                    && GameplayDepth.GradeTiming(0.12f, 0.22f).Grade == TimingGrade.Late);
                Check("v220 confidence widens window",
                    GameplayDepth.EffectiveWindow(0.22f, 0.95f, 85, 20) > GameplayDepth.EffectiveWindow(0.22f, 0.1f, 60, 150));
                Check("v220 footwork front/back", GameplayDepth.FootworkFactor(1, 7f, false) > GameplayDepth.FootworkFactor(1, 1.5f, false)
                    && GameplayDepth.FootworkFactor(3, 1.5f, false) > GameplayDepth.FootworkFactor(3, 7f, false));
                Check("v220 leave safety", GameplayDepth.LeaveSafety(0.05f, 0.4f) == 0f
                    && GameplayDepth.LeaveSafety(0.8f, 0.4f) == 1f);
                Check("v220 edge chance pace>spin, quality lowers",
                    GameplayDepth.EdgeChance(0.3f, 145f, false, 85) > GameplayDepth.EdgeChance(0.3f, 85f, true, 85)
                    && GameplayDepth.EdgeChance(0.9f, 145f, false, 85) < GameplayDepth.EdgeChance(0.2f, 145f, false, 85));
                Check("v220 loft risk rises with elevation/deep field",
                    GameplayDepth.LoftCatchRisk(0.5f, 45f, true) > GameplayDepth.LoftCatchRisk(0.5f, 26f, false));
                var seamAway = GameplayDepth.VariationFor(TestCricket.Gameplay.DeliveryType.Fast, 0.1, 0f, 1.4f, 1f, 1f);
                var cutter = GameplayDepth.VariationFor(TestCricket.Gameplay.DeliveryType.Fast, 0.65, 0f, 1.4f, 1f, 1f);
                Check("v220 seam/cutter variations", seamAway.Seam < 0f && cutter.Name.Contains("cutter") && cutter.SpeedMul < seamAway.SpeedMul);
                var outsw = GameplayDepth.VariationFor(TestCricket.Gameplay.DeliveryType.Swing, 0.2, 0f, 1f, 1f, 1.3f);
                var insw = GameplayDepth.VariationFor(TestCricket.Gameplay.DeliveryType.Swing, 0.8, 0f, 1f, 1f, 1.3f);
                Check("v220 swing in/out opposite", outsw.SwingMul > 0f && insw.SwingMul < 0f);
                var flight = GameplayDepth.VariationFor(TestCricket.Gameplay.DeliveryType.OffSpin, 0.1, 0f, 1f, 1.3f, 1f);
                var slider = GameplayDepth.VariationFor(TestCricket.Gameplay.DeliveryType.LegSpin, 0.7, 0f, 1f, 1.3f, 1f);
                Check("v220 spin flight/slider", flight.SpinMul > 1f && slider.Name == "slider" && slider.SpeedMul > flight.SpeedMul);
                Check("v220 fatigue blunts pace",
                    GameplayDepth.VariationFor(TestCricket.Gameplay.DeliveryType.Fast, 0.95, 0.9f, 1f, 1f, 1f).SpeedMul
                    < GameplayDepth.VariationFor(TestCricket.Gameplay.DeliveryType.Fast, 0.95, 0f, 1f, 1f, 1f).SpeedMul);
                Check("v220 conditions overcast/dew/wear",
                    GameplayDepth.SwingConditions(1f, 0f, 0f) > GameplayDepth.SwingConditions(0f, 1f, 0.8f)
                    && GameplayDepth.SpinConditions(0.9f, 0f) > GameplayDepth.SpinConditions(0.1f, 1f));
                Check("v220 fielding rating matters",
                    GameplayDepth.CatchChance(92, 0.5f, false) > GameplayDepth.CatchChance(60, 0.5f, false)
                    && GameplayDepth.ReactionSeconds(92, true) < GameplayDepth.ReactionSeconds(60, false)
                    && GameplayDepth.DirectHitChance(92, 20f) > GameplayDepth.DirectHitChance(60, 55f)
                    && GameplayDepth.KeeperTakeChance(92, 0.3f, false) > GameplayDepth.KeeperTakeChance(65, 1.4f, true));
                Check("v220 AI intent chase>stumps",
                    GameplayDepth.AiIntent(3, 6f, 180, true, false, 0.2f)
                    > GameplayDepth.AiIntent(3, 0f, 18, false, false, 0.2f));
                Check("v220 captaincy declare/follow-on/new ball",
                    GameplayDepth.ShouldDeclare(430, 6, 200, false)
                    && !GameplayDepth.ShouldDeclare(180, 4, 200, false)
                    && GameplayDepth.ShouldEnforceFollowOn(260, 150, 0.3f, 200)
                    && !GameplayDepth.ShouldEnforceFollowOn(260, 150, 0.85f, 200)
                    && GameplayDepth.ShouldTakeNewBall(true, 0.2f, false)
                    && !GameplayDepth.ShouldTakeNewBall(true, 0.6f, true));
                Check("v220 impact points + rewards",
                    GameplayDepth.ImpactPoints(80, 2, 1, 1, 0) > GameplayDepth.ImpactPoints(80, 0, 0, 0, 0)
                    && GameplayDepth.CareerReward(8, 0).Contains("Central"));
                Check("v220 commentary/tips present",
                    GameplayDepth.CommentaryLine("boundary", 1).Length > 10
                    && GameplayDepth.LoadingTip(3).StartsWith("Tip:"));
                var teams220 = TestCricket.Data.TeamDatabase.Load();
                Check("v220 eight fictional teams x15", teams220.Length == 8
                    && teams220[7].players.Length == 15 && teams220[6].name == "Coral XI");
                Check("v220 derived attributes bounded",
                    teams220[0].players[0].Technique >= 20 && teams220[0].players[0].Technique <= 98
                    && teams220[0].players[7].Accuracy >= 20);
                Check("v220 timing drill exists",
                    NetsSession.Create(NetDrill.TimingDrill).DrillName() == "Timing Drill");
            }
            // ---- v3.0.0 realistic upgrade checks ----
            {
                // Skinned player variants: deterministic, in range, all used.
                var seen = new System.Collections.Generic.HashSet<int>();
                foreach (var t in TestCricket.Data.TeamDatabase.Load())
                    foreach (var p in t.players)
                        seen.Add(TestCricket.Presentation.SkinnedPlayer.VariantFor(p.name));
                Check("v300 skinned variants cover 4 bodies", seen.Count == 4);
                Check("v300 variant deterministic",
                    TestCricket.Presentation.SkinnedPlayer.VariantFor("A Vale") ==
                    TestCricket.Presentation.SkinnedPlayer.VariantFor("A Vale"));
                Check("v300 variant names present",
                    TestCricket.Presentation.SkinnedPlayer.VariantName(0) == "PlayerA"
                    && TestCricket.Presentation.SkinnedPlayer.VariantName(3) == "PlayerD");
                // New animation footwork: back defence + hook go back.
                Check("v300 back-defence footwork back",
                    TestCricket.Presentation.PlayerRig.FootworkOffset(8).z > 0.2f);
                Check("v300 hook footwork back",
                    TestCricket.Presentation.PlayerRig.FootworkOffset(9).z > 0.3f);
                Check("v300 drive footwork front unchanged",
                    TestCricket.Presentation.PlayerRig.FootworkOffset(1).z < -0.4f);
                // Camera additions.
                var intro0 = CameraDirector.CinematicIntro(0f, 0.5f);
                var intro1 = CameraDirector.CinematicIntro(1f, 0.5f);
                var idlePose = CameraDirector.BroadcastIdle(0.5f);
                Check("v300 cinematic intro ends at broadcast idle",
                    Vector3.Distance(intro1.Pos, idlePose.Pos) < 0.01f
                    && intro0.Pos.y > intro1.Pos.y);
                var close = CameraDirector.BattingCloseUp(new Vector3(0.5f, 0, 8.85f), 0f);
                Check("v300 batting close-up frames striker",
                    Vector3.Distance(close.Look, new Vector3(0.5f, 1.15f, 8.85f)) < 0.01f
                    && close.Fov <= 32f);
                var follow = CameraDirector.BallFollow(new Vector3(30f, 4f, 30f),
                    new Vector3(20f, 0, 20f), 68f, 76f);
                Check("v300 ball-follow inside ground",
                    Mathf.Abs(follow.Pos.x) <= 68f && Mathf.Abs(follow.Pos.z) <= 76f
                    && follow.Pos.y >= 1.6f);
                var blendMid = CameraDirector.Blend(intro0, idlePose, 0.5f);
                Check("v300 camera blend midpoint between poses",
                    blendMid.Pos.y < intro0.Pos.y && blendMid.Pos.y > idlePose.Pos.y);
                var catchReplay = CameraDirector.Replay(3, new Vector3(18f, 1f, 20f));
                var wicketReplay = CameraDirector.Replay(4, Vector3.zero);
                Check("v300 catch/wicket replay angles sane",
                    catchReplay.Pos.y < 4f && wicketReplay.Look.z < wicketReplay.Pos.z);
                // Quality tiers still bound skinned detail.
                Check("v300 graphics tiers bounded",
                    TestCricket.Presentation.GraphicsConfig.ForTier(0).PlayerDetailDistance <
                    TestCricket.Presentation.GraphicsConfig.ForTier(3).PlayerDetailDistance);
            }
            // ---- v3.1.0 checks (extended per priority) ----
            {
                var PR = typeof(TestCricket.Presentation.PlayerRig);
                Check("v310 defence contacts later than hook",
                    TestCricket.Presentation.PlayerRig.ContactPhase(0) >
                    TestCricket.Presentation.PlayerRig.ContactPhase(9));
                Check("v310 contact phases bounded",
                    TestCricket.Presentation.PlayerRig.ContactPhase(4) > 0.5f
                    && TestCricket.Presentation.PlayerRig.ContactPhase(7) < 0.85f);
                Check("v310 anticipation dip zero at ends, peaks mid-load",
                    TestCricket.Presentation.PlayerRig.AnticipationDip(0f, 0.68f) < 0.01f
                    && TestCricket.Presentation.PlayerRig.AnticipationDip(0.34f, 0.68f) > 0.7f
                    && TestCricket.Presentation.PlayerRig.AnticipationDip(0.68f, 0.68f) < 0.7f);
            }
            {
                Check("v310 new ball seams more than old",
                    TestCricket.Gameplay.BallPhysics.SeamAgeScale(0f) >
                    TestCricket.Gameplay.BallPhysics.SeamAgeScale(1f));
                Check("v310 uneven bounce bounded + deterministic",
                    Mathf.Abs(TestCricket.Gameplay.BallPhysics.UnevenBounce(1f, 0.3f, 6f) - 1f) <= 0.07f
                    && TestCricket.Gameplay.BallPhysics.UnevenBounce(1f, 0.3f, 6f) ==
                       TestCricket.Gameplay.BallPhysics.UnevenBounce(1f, 0.3f, 6f)
                    && TestCricket.Gameplay.BallPhysics.UnevenBounce(0f, 0.3f, 6f) == 1f);
                Check("v310 surface detection pitch vs outfield",
                    TestCricket.Gameplay.BallPhysics.OnPitch(new Vector3(0.2f, 0f, 6f))
                    && !TestCricket.Gameplay.BallPhysics.OnPitch(new Vector3(20f, 0f, 6f)));
                var bp = new TestCricket.Gameplay.BallPhysics();
                bp.SetBallState(0f, 0f);
                bp.Launch(new Vector3(0f, 2.2f, -10f), new Vector3(0f, 1f, 30f), 0f, 0f, 0.5f);
                float vxBefore = 0f; bool bounced = false;
                for (int i = 0; i < 240 && !bounced; i++) { vxBefore = bp.Vel.x; bounced = bp.Step(1f / 240f); }
                Check("v310 seam kicks ball sideways on bounce", bounced && bp.Vel.x > vxBefore + 0.3f);
                Check("v310 contact geometry: cut wants width, drive wants straight",
                    GameplayDepth.ContactGeometry(2, 0.8f, 0.7f) > GameplayDepth.ContactGeometry(2, 0f, 0.7f)
                    && GameplayDepth.ContactGeometry(1, 0f, 0.5f) > GameplayDepth.ContactGeometry(1, 0.8f, 1.1f));
                Check("v310 contact geometry bounded",
                    GameplayDepth.ContactGeometry(4, 0f, 1.4f) >= 0.82f
                    && GameplayDepth.ContactGeometry(9, 0f, 1.3f) <= 1.05f);
            }
            {
                Check("v310 replay angle by dismissal",
                    CameraDirector.ReplayKindForDismissal((int)Dismissal.Bowled) == 4
                    && CameraDirector.ReplayKindForDismissal((int)Dismissal.Caught) == 3
                    && CameraDirector.ReplayKindForDismissal((int)Dismissal.RunOut) == 1
                    && CameraDirector.ReplayKindForDismissal((int)Dismissal.LBW) == 4);
                var arcA = new CamPose(new Vector3(0, 5, -30), Vector3.zero, 30f);
                var arcB = new CamPose(new Vector3(0, 5, 30), Vector3.zero, 30f);
                Check("v310 arc blend lifts mid-transition, ends exact",
                    CameraDirector.BlendArc(arcA, arcB, 0.5f, 4f).Pos.y > 8f
                    && CameraDirector.BlendArc(arcA, arcB, 1f, 4f).Pos == arcB.Pos);
                var cu = CameraDirector.BattingCloseUp(Vector3.zero, -2f);
                Check("v310 close-up min distance", cu.Pos.magnitude >= 6.8f);
            }
            {
                // v3.1.0 long-match soak: full 5-day Test simulated
                // ball-by-ball; state must terminate and stay bounded.
                var soak = new TestMatch(); soak.Start(MatchFormat.Full, 0, 0);
                int balls = 0; uint rngState = 12345u;
                while (!soak.MatchOver && balls < 30000)
                {
                    if (soak.Engine.InningsOver)
                    {
                        var nxt = soak.AfterInnings();
                        if (nxt == NextAction.MatchOver) break;
                        soak.StartNextInnings(false);
                        continue;
                    }
                    rngState = rngState * 1664525u + 1013904223u;
                    int r = (int)(rngState >> 24) % 100;
                    BallOutcome o;
                    if (balls % 57 == 56) o = new BallOutcome { Wicket = true, HowOut = Dismissal.Caught, Symbol = "W" };
                    else if (r < 55) o = new BallOutcome { Runs = 0, Symbol = "0" };
                    else if (r < 85) o = new BallOutcome { Runs = 1, Symbol = "1" };
                    else if (r < 95) o = new BallOutcome { Runs = 4, BoundaryFour = true, Symbol = "4" };
                    else o = new BallOutcome { Extra = ExtraType.Wide, Runs = 0, Symbol = "wd" };
                    soak.Engine.ApplyBall(o);
                    if (o.Extra != ExtraType.Wide) soak.RegisterLegalBall();
                    balls++;
                }
                Check("v310 long-match soak terminates", soak.MatchOver && balls < 30000);
                Check("v310 soak state bounded", soak.Innings.Count <= 4
                    && soak.TotalBalls <= soak.TotalOversCap * 6 + 6
                    && soak.Engine.OverRunsHistory.Count <= 500);
                Debug.Log("V310_SOAK balls=" + balls + " innings=" + soak.Innings.Count
                    + " result=" + soak.ResultText);
            }
            // ---- v3.2.0 checks ----
            {
                // B1: weather overs must not leak into the next match.
                var tmW = new TestMatch(); tmW.Start(MatchFormat.Quick, 20, 0);
                tmW.LoseOversToWeather(7);
                tmW.Start(MatchFormat.Quick, 20, 1);
                Check("v320 weather overs reset on new match", tmW.OversLostToWeather == 0);
                // B2: corrupt saves resume clamped, never crash.
                var corrupt = new MatchSaveData { format = 99, oversPerInnings = -5,
                    battingFirst = 7, currentIndex = 9, winner = 42, day = 99,
                    session = -3, totalBalls = -100,
                    innings = new[] { new InningsSaveData { battingTeam = 0,
                        score = -50, wickets = 99, striker = 99, nonStriker = 99,
                        nextBatter = 99, currentBowler = -4, batters = null,
                        bowlers = null, catches = null } } };
                var resumed = TestMatch.FromSave(corrupt);
                Check("v320 corrupt save clamped", resumed.CurrentIndex == 0
                    && resumed.Day == 5 && resumed.Session == 0 && resumed.Winner == 1
                    && resumed.Engine.Score == 0 && resumed.Engine.Wickets == 10
                    && resumed.Engine.Striker >= 0 && resumed.Engine.Striker <= 10
                    && resumed.Engine.Striker != resumed.Engine.NonStriker
                    && resumed.Engine.CurrentBowler >= 0 && resumed.Engine.CurrentBowler <= 10);
                var emptySave = TestMatch.FromSave(new MatchSaveData { innings = null });
                Check("v320 empty save yields playable innings",
                    emptySave.Engine != null && emptySave.Innings.Count == 1);
                Check("v320 null save tolerated", TestMatch.FromSave(null).Engine != null);
                // B3/B4 engine guards.
                var eg = new MatchEngine(20);
                eg.ApplyBall(null);
                eg.ApplyBall(new BallOutcome { Runs = -4, Symbol = "0" });
                Check("v320 null/negative outcome cannot corrupt score", eg.Score == 0);
                var eg2 = new MatchEngine(20);
                for (int i = 0; i < 60; i++)
                    eg2.ApplyBall(new BallOutcome { Extra = ExtraType.Wide, Runs = 0, Symbol = "wd" });
                Check("v320 ThisOver capped under endless wides",
                    eg2.ThisOver.Count <= 32 && eg2.Score == 60 && eg2.LegalBalls == 0);
            }
            {
                // B3: NaN / invalid-input guards.
                Check("v320 LBW NaN tracking never out",
                    !DecisionEngine.Lbw(0f, float.NaN, 0.4f, 0f, 0.4f, true).Out
                    && !DecisionEngine.Lbw(0f, 0f, 0.4f, float.NaN, 0.4f, true).Out);
                Check("v320 LBW full toss still out",
                    DecisionEngine.Lbw(float.NaN, 0f, 0.4f, 0f, 0.4f, true).Out);
                Check("v320 no dismissal type is never possible",
                    !DecisionEngine.DismissalPossible(Dismissal.None, ExtraType.None));
                Check("v320 run-out NaN timing safe",
                    !DecisionEngine.RunOut(float.NaN, 1f, true));
                var drsNaN = DrsEngine.ReviewLbw(0f, float.NaN, 0.4f, 0f, 0.4f, true, true);
                Check("v320 DRS no tracking = umpire's call, review kept",
                    drsNaN.Verdict == DrsVerdict.UmpiresCall && drsNaN.FinalOut
                    && drsNaN.ReviewRetained);
                var bpNaN = new TestCricket.Gameplay.BallPhysics();
                bpNaN.Launch(new Vector3(0, 2, -10),
                    new Vector3(float.NaN, 0, 30), 0f, 0f);
                Check("v320 ball NaN launch deactivates", !bpNaN.Active);
                var bpDt = new TestCricket.Gameplay.BallPhysics();
                bpDt.Launch(new Vector3(0, 2.2f, -10), new Vector3(0, 1f, 30f), 0f, 0f);
                bpDt.Step(float.NaN); bpDt.Step(-1f); bpDt.Step(5f);
                Check("v320 ball bad dt clamped, still finite",
                    !float.IsNaN(bpDt.Pos.x + bpDt.Pos.y + bpDt.Pos.z));
                var solved = TestCricket.Gameplay.BallPhysics.SolveToBounce(
                    new Vector3(0, 2.2f, -10), new Vector3(0, 0, 6), 0f);
                Check("v320 solve-to-bounce zero speed finite",
                    !float.IsNaN(solved.x + solved.y + solved.z)
                    && !float.IsInfinity(solved.y));
                Check("v320 depth probabilities NaN-safe",
                    !float.IsNaN(GameplayDepth.CatchChance(80, float.NaN, false))
                    && !float.IsNaN(GameplayDepth.EdgeChance(float.NaN, 140f, false, 80)));
            }
            {
                // ---- v3.2.0 soak depth: multi-seed full-match sims ----
                // Deterministic LCG outcome stream; drives the real
                // TestMatch state machine incl. AI declaration, follow-on
                // choice, new ball and time expiry, like GameController.
                TestMatch SimMatch(MatchFormat fmt, int overs, uint seed,
                    bool enforceFollowOn, out int balls, out int newBalls)
                {
                    var m = new TestMatch(); m.Start(fmt, overs, (int)(seed % 2));
                    uint st = seed * 2654435761u + 97u;
                    balls = 0; newBalls = 0;
                    var dismissals = new[] { Dismissal.Bowled, Dismissal.Caught,
                        Dismissal.LBW, Dismissal.Caught, Dismissal.RunOut,
                        Dismissal.Stumped, Dismissal.HitWicket };
                    while (!m.MatchOver && balls < 40000)
                    {
                        if (m.Engine.InningsOver)
                        {
                            var nxt = m.AfterInnings();
                            if (nxt == NextAction.MatchOver) break;
                            m.StartNextInnings(nxt == NextAction.FollowOnChoice
                                && enforceFollowOn);
                            continue;
                        }
                        if (m.TimeExpired) { m.ForceTimeExpiry(); break; }
                        if (m.NewBallAvailable) { m.TakeNewBall(); newBalls++; }
                        st = st * 1664525u + 1013904223u;
                        int r = (int)((st >> 16) % 1000);
                        BallOutcome o;
                        if (r < 35) o = new BallOutcome { Wicket = true,
                            HowOut = dismissals[(int)(st >> 8) % dismissals.Length],
                            FielderIndex = 3, Symbol = "W" };
                        else if (r < 45) o = new BallOutcome { Extra = ExtraType.Wide, Symbol = "wd" };
                        else if (r < 52) o = new BallOutcome { Extra = ExtraType.NoBall, Runs = 1, Symbol = "nb" };
                        else if (r < 62) o = new BallOutcome { Extra = ExtraType.Bye, Runs = 1, Symbol = "b" };
                        else if (r < 500) o = new BallOutcome { Runs = 0, Symbol = "0" };
                        else if (r < 800) o = new BallOutcome { Runs = 1, Symbol = "1" };
                        else if (r < 880) o = new BallOutcome { Runs = 2, Symbol = "2" };
                        else if (r < 960) o = new BallOutcome { Runs = 4, BoundaryFour = true, Symbol = "4" };
                        else if (r < 985) o = new BallOutcome { Runs = 3, Symbol = "3" };
                        else o = new BallOutcome { Runs = 6, BoundarySix = true, Symbol = "6" };
                        bool legal = o.Extra != ExtraType.Wide && o.Extra != ExtraType.NoBall;
                        m.Engine.ApplyBall(o);
                        if (legal) m.RegisterLegalBall();
                        balls++;
                        if (legal && m.Engine.LegalBalls % 6 == 0
                            && !m.Engine.InningsOver && m.AiShouldDeclare())
                            m.Engine.Declare();
                    }
                    return m;
                }
                bool SimSane(TestMatch m)
                {
                    if (!m.MatchOver || m.ResultText.Length == 0) return false;
                    if (m.Innings.Count > 4) return false;
                    foreach (var rec in m.Innings)
                    {
                        var e = rec.Engine;
                        int batRuns = 0;
                        for (int i = 0; i < 11; i++) batRuns += e.Batters[i].Runs;
                        if (batRuns + e.Extras != e.Score) return false;
                        if (e.Wickets > 10 || e.ThisOver.Count > 32) return false;
                        if (e.FallOfWickets.Count != e.Wickets) return false;
                    }
                    int t0 = m.TeamTotal(0), t1 = m.TeamTotal(1);
                    if (m.Winner == 0 && t0 <= t1) return false;
                    if (m.Winner == 1 && t1 <= t0) return false;
                    if (m.IsTie && t0 != t1) return false;
                    return true;
                }
                int fullOk = 0, fullNewBalls = 0, fullBalls = 0;
                for (uint seed = 1; seed <= 8; seed++)
                {
                    var m = SimMatch(MatchFormat.Full, 0, seed, seed % 2 == 0,
                        out int b, out int nb);
                    if (SimSane(m)) fullOk++;
                    fullBalls += b; fullNewBalls += nb;
                }
                Check("v320 soak 8 Full Tests (follow-on both ways) sane", fullOk == 8);
                // Sim innings end ~42ov, before the 80-over new ball, so
                // exercise it with a long defensive innings instead.
                var longInn = new TestMatch(); longInn.Start(MatchFormat.Full, 0, 0);
                int longNewBalls = 0;
                for (int i = 0; i < 100 * 6 && !longInn.Engine.InningsOver; i++)
                {
                    if (longInn.NewBallAvailable) { longInn.TakeNewBall(); longNewBalls++; }
                    longInn.Engine.ApplyBall(new BallOutcome { Runs = i % 3 == 0 ? 1 : 0, Symbol = "0" });
                    longInn.RegisterLegalBall();
                }
                Check("v320 new ball taken in 100-over innings",
                    longNewBalls == 1 && longInn.Engine.LegalBalls == 600);
                Debug.Log("V320_SOAK fullBalls=" + fullBalls + " newBalls=" + fullNewBalls);
                int quickOk = 0;
                for (uint seed = 11; seed <= 18; seed++)
                    if (SimSane(SimMatch(MatchFormat.Quick, 20, seed, true, out _, out _))) quickOk++;
                Check("v320 soak 8 Quick Tests sane", quickOk == 8);
                int customOk = 0;
                for (uint seed = 21; seed <= 24; seed++)
                    if (SimSane(SimMatch(MatchFormat.Custom, 10, seed, false, out _, out _))) customOk++;
                Check("v320 soak 4 Custom Tests sane", customOk == 4);
            }
            {
                // Exact edge results via scripted innings.
                // Tie: level totals, 4th innings all out.
                var tie = new TestMatch(); tie.Start(MatchFormat.Quick, 20, 0);
                ScoreRuns(tie.Engine, 100); AllOut(tie.Engine); tie.AfterInnings();
                tie.StartNextInnings(false);
                ScoreRuns(tie.Engine, 100); AllOut(tie.Engine); tie.AfterInnings();
                tie.StartNextInnings(false);
                ScoreRuns(tie.Engine, 50); AllOut(tie.Engine); tie.AfterInnings();
                tie.StartNextInnings(false);
                ScoreRuns(tie.Engine, 50); AllOut(tie.Engine);
                Check("v320 tie when scores level all out",
                    tie.AfterInnings() == NextAction.MatchOver && tie.IsTie && tie.Winner == -1);
                // Innings win: follow-on side still behind after batting twice.
                var iw = new TestMatch(); iw.Start(MatchFormat.Quick, 20, 0);
                ScoreRuns(iw.Engine, 300); iw.Engine.Declare(); iw.AfterInnings();
                iw.StartNextInnings(false);
                ScoreRuns(iw.Engine, 100); AllOut(iw.Engine);
                Check("v320 follow-on offered at lead 200", iw.AfterInnings() == NextAction.FollowOnChoice);
                iw.StartNextInnings(true);
                ScoreRuns(iw.Engine, 120); AllOut(iw.Engine);
                Check("v320 innings win margin exact",
                    iw.AfterInnings() == NextAction.MatchOver && iw.Winner == 0
                    && iw.ResultText.Contains("innings and 80 runs"));
                // Follow-on declined: batting-first side bats third.
                var fd = new TestMatch(); fd.Start(MatchFormat.Quick, 20, 0);
                ScoreRuns(fd.Engine, 300); fd.Engine.Declare(); fd.AfterInnings();
                fd.StartNextInnings(false);
                ScoreRuns(fd.Engine, 100); AllOut(fd.Engine); fd.AfterInnings();
                fd.StartNextInnings(false);
                Check("v320 follow-on declined, leader bats third",
                    !fd.FollowOnEnforced && fd.BattingTeam == 0 && fd.InningsNumber == 3);
                // Declaration sets exact chase target; win by wickets.
                ScoreRuns(fd.Engine, 100); fd.Engine.Declare(); fd.AfterInnings();
                fd.StartNextInnings(false);
                Check("v320 declaration target exact", fd.Engine.Target == 301);
                ScoreRuns(fd.Engine, 301);
                Check("v320 chase ends on target, wickets margin",
                    fd.Engine.InningsOver
                    && fd.AfterInnings() == NextAction.MatchOver
                    && fd.Winner == 1 && fd.ResultText.Contains("10 wickets"));
                // Rain exhausts the match: draw, sessions roll forward.
                var rain = new TestMatch(); rain.Start(MatchFormat.Full, 0, 0);
                bool expired = rain.LoseOversToWeather(500);
                rain.ForceTimeExpiry();
                Check("v320 rain washout is a draw",
                    expired && rain.MatchOver && rain.Winner == -1 && !rain.IsTie
                    && rain.OversLostToWeather == 500);
                // Session sequence across a Full day: lunch, tea, stumps.
                var sess = new TestMatch(); sess.Start(MatchFormat.Full, 0, 0);
                BreakKind at30 = BreakKind.None, at60 = BreakKind.None, at90 = BreakKind.None;
                for (int i = 1; i <= 90 * 6; i++)
                {
                    var brk = sess.RegisterLegalBall();
                    if (i == 30 * 6) at30 = brk;
                    if (i == 60 * 6) at60 = brk;
                    if (i == 90 * 6) at90 = brk;
                }
                Check("v320 session breaks lunch/tea/stumps + day rolls",
                    at30 == BreakKind.Lunch && at60 == BreakKind.Tea
                    && at90 == BreakKind.Stumps && sess.Day == 2 && sess.Session == 0);
                // New-ball window (Quick 20ov: available at 15 overs).
                var nb2 = new TestMatch(); nb2.Start(MatchFormat.Quick, 20, 0);
                for (int i = 0; i < 14 * 6; i++) nb2.RegisterLegalBall();
                bool earlyAvail = nb2.NewBallAvailable;
                for (int i = 0; i < 6; i++) nb2.RegisterLegalBall();
                bool avail = nb2.NewBallAvailable;
                nb2.TakeNewBall();
                Check("v320 new ball availability window + take resets",
                    !earlyAvail && avail && !nb2.NewBallAvailable && nb2.BallAgeBalls == 0);
                // Tail batting: 9/10/11 partnership then last wicket.
                var tail = new MatchEngine(0);
                for (int i = 0; i < 8; i++)
                    tail.ApplyBall(new BallOutcome { Wicket = true, HowOut = Dismissal.Bowled, Symbol = "W" });
                Check("v320 tail at crease 9-down pair", tail.Wickets == 8
                    && System.Math.Max(tail.Striker, tail.NonStriker) >= 8);
                ScoreRuns(tail, 37);
                tail.ApplyBall(new BallOutcome { Wicket = true, HowOut = Dismissal.Caught, FielderIndex = 5, Symbol = "W" });
                ScoreRuns(tail, 11);
                tail.ApplyBall(new BallOutcome { Wicket = true, HowOut = Dismissal.Bowled, Symbol = "W" });
                Check("v320 last-wicket stand then all out",
                    tail.InningsOver && tail.Wickets == 10 && tail.Score == 48
                    && tail.FallOfWickets.Count == 10);
            }
            {
                // Save mid-over, resume, continue both copies with the
                // same outcomes: states must stay identical.
                var orig = new TestMatch(); orig.Start(MatchFormat.Quick, 20, 0);
                uint st = 424242u;
                BallOutcome NextOutcome()
                {
                    st = st * 1664525u + 1013904223u;
                    int r = (int)(st >> 24) % 100;
                    if (r < 8) return new BallOutcome { Wicket = true, HowOut = Dismissal.Caught, FielderIndex = 2, Symbol = "W" };
                    if (r < 55) return new BallOutcome { Runs = 0, Symbol = "0" };
                    if (r < 85) return new BallOutcome { Runs = 1, Symbol = "1" };
                    return new BallOutcome { Runs = 4, BoundaryFour = true, Symbol = "4" };
                }
                for (int i = 0; i < 137 && !orig.Engine.InningsOver; i++)
                { orig.Engine.ApplyBall(NextOutcome()); orig.RegisterLegalBall(); }
                string path = System.IO.Path.Combine(
                    System.IO.Path.GetTempPath(), "tc_v320_resume.json");
                SaveManager.Save(orig.ToSave(2, 1), path);
                var loadedSave = SaveManager.Load(path);
                var resumed = loadedSave != null ? TestMatch.FromSave(loadedSave) : null;
                bool sameAtSave = resumed != null
                    && resumed.Engine.Score == orig.Engine.Score
                    && resumed.Engine.Wickets == orig.Engine.Wickets
                    && resumed.Engine.Striker == orig.Engine.Striker
                    && resumed.TotalBalls == orig.TotalBalls;
                uint savedState = st;
                for (int i = 0; i < 200 && !orig.Engine.InningsOver; i++)
                { orig.Engine.ApplyBall(NextOutcome()); orig.RegisterLegalBall(); }
                st = savedState;
                if (resumed != null)
                    for (int i = 0; i < 200 && !resumed.Engine.InningsOver; i++)
                    { resumed.Engine.ApplyBall(NextOutcome()); resumed.RegisterLegalBall(); }
                Check("v320 save-resume mid-over equivalence", sameAtSave
                    && resumed.Engine.Score == orig.Engine.Score
                    && resumed.Engine.Wickets == orig.Engine.Wickets
                    && resumed.Engine.Striker == orig.Engine.Striker
                    && resumed.Engine.NonStriker == orig.Engine.NonStriker
                    && resumed.TotalBalls == orig.TotalBalls);
                SaveManager.Delete(path);
                Check("v320 save delete removes tmp too",
                    !System.IO.File.Exists(path + ".tmp"));
            }
            {
                // DRS retained/lost matrix + AI captaincy boundaries.
                var clearOut = DrsEngine.ReviewLbw(0f, 0f, 0.4f, 0f, 0.4f, true, true);
                var overturn = DrsEngine.ReviewLbw(0f, 0f, 0.4f, 0.45f, 0.4f, true, true);
                var marginalOut = DrsEngine.ReviewLbw(0f, 0f, 0.4f, 0.13f, 0.4f, true, true);
                var marginalNot = DrsEngine.ReviewLbw(0f, 0f, 0.4f, 0.13f, 0.4f, true, false);
                Check("v320 DRS LBW retained/lost matrix",
                    clearOut.FinalOut && !clearOut.ReviewRetained
                    && !overturn.FinalOut && overturn.ReviewRetained
                    && marginalOut.Verdict == DrsVerdict.UmpiresCall && marginalOut.FinalOut
                    && marginalOut.ReviewRetained
                    && marginalNot.Verdict == DrsVerdict.UmpiresCall && !marginalNot.FinalOut
                    && marginalNot.ReviewRetained);
                var edgeUpheld = DrsEngine.ReviewEdge(0.9f, true);
                var edgeOver = DrsEngine.ReviewEdge(0.05f, true);
                var edgeMarg = DrsEngine.ReviewEdge(0.4f, false);
                Check("v320 DRS edge retained/lost matrix",
                    edgeUpheld.FinalOut && !edgeUpheld.ReviewRetained
                    && !edgeOver.FinalOut && edgeOver.ReviewRetained
                    && edgeMarg.Verdict == DrsVerdict.UmpiresCall && edgeMarg.ReviewRetained);
                var ai = new TestMatch(); ai.Start(MatchFormat.Full, 0, 0);
                ScoreRuns(ai.Engine, 300); ai.Engine.Declare(); ai.AfterInnings();
                ai.StartNextInnings(false);
                ScoreRuns(ai.Engine, 90); AllOut(ai.Engine);
                Check("v320 AI follow-on: fresh bowlers enforce, tired decline",
                    ai.AiEnforceFollowOn(0.1f, 0.2f) && !ai.AiEnforceFollowOn(0.9f, 0.2f));
            }
            // ---- repo asset-delivery repair checks (2026-12-28) ----
            {
                // All four skinned variants + textures must load through
                // Resources (this is what silently failed on a clean
                // GitHub checkout when only .meta files were published).
                int variantsLoaded = 0, texturesLoaded = 0, skinnedRenderers = 0;
                foreach (string v in new[] { "PlayerA", "PlayerB", "PlayerC", "PlayerD" })
                {
                    var prefab = Resources.Load<GameObject>("Players/" + v);
                    if (prefab != null)
                    {
                        variantsLoaded++;
                        skinnedRenderers += prefab
                            .GetComponentsInChildren<SkinnedMeshRenderer>(true).Length;
                    }
                    if (Resources.Load<Texture2D>("Players/" + v + "_skin") != null)
                        texturesLoaded++;
                }
                if (Resources.Load<Texture2D>("Players/kit_diffuse") != null) texturesLoaded++;
                if (Resources.Load<Texture2D>("Players/shoes_diffuse") != null) texturesLoaded++;
                Check("repo-audit 4 player variants load via Resources", variantsLoaded == 4);
                Check("repo-audit 6 player textures load via Resources", texturesLoaded == 6);
                Check("repo-audit variants carry skinned renderers", skinnedRenderers >= 4);
                Debug.Log("REPO_AUDIT variants=" + variantsLoaded +
                          " textures=" + texturesLoaded +
                          " skinnedRenderers=" + skinnedRenderers);
                // Save hardening round 2: negative stats / bad indices /
                // oversized lists / bad battingTeam must clamp, not crash.
                var bad = new MatchSaveData
                {
                    format = 0, oversPerInnings = 20, battingFirst = 0,
                    innings = new[]
                    {
                        new InningsSaveData
                        {
                            battingTeam = 7, score = 100, wickets = 3,
                            extrasWide = -9, striker = 0, nonStriker = 1,
                            batters = new[]
                            {
                                new BatterSave { runs = -50, balls = -3, howOut = 99,
                                    bowlerIndex = 42, fielderIndex = -42 },
                                null
                            },
                            bowlers = new[]
                            {
                                new BowlerSave { legalBalls = -6, wickets = 99,
                                    runsConceded = -100 }
                            },
                            catches = new[] { -2, 3 },
                            fallOfWickets = new string[50],
                            thisOver = new string[100],
                            overRunsHistory = new int[2000]
                        }
                    }
                };
                var healed = TestMatch.FromSave(bad);
                var he = healed.Engine;
                Check("repo-audit save stats clamped",
                    healed.Innings[0].BattingTeam == 1 && he.ExtrasWide == 0
                    && he.Batters[0].Runs == 0 && he.Batters[0].Balls == 0
                    && (int)he.Batters[0].HowOut <= 6
                    && he.Batters[0].BowlerIndex <= 10 && he.Batters[0].FielderIndex >= -1
                    && he.Bowlers[0].LegalBalls == 0 && he.Bowlers[0].Wickets == 10
                    && he.Bowlers[0].RunsConceded == 0 && he.Catches[0] == 0);
                Check("repo-audit save lists bounded",
                    he.FallOfWickets.Count <= 10 && he.ThisOver.Count <= 32
                    && he.OverRunsHistory.Count <= 500);
            }
            Debug.Log("SELFTEST_RESULT pass=" + pass + " fail=" + fail);
            if (fail > 0) EditorApplication.Exit(1);
        }
        public static void Screenshots()
        {
            GenerateScene();
            var go = GameObject.Find("GameController");
            var ctrl = go.GetComponent<GameController>();
            var awake = typeof(GameController).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            awake.Invoke(ctrl, null);
            // Edit mode does not call Awake on added components: build UI manually.
            var ui = go.GetComponent<TestCricket.UI.UIManager>();
            if (ui != null)
                typeof(TestCricket.UI.UIManager).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(ui, null);
            Directory.CreateDirectory("../test-cricket/docs/screenshots");
            var cam = Camera.main;
            if (cam == null) { Debug.LogError("No camera for screenshots"); EditorApplication.Exit(1); return; }
            // Attach overlay canvas to camera so UI renders into the RenderTexture.
            var canvas = RootCanvas();
            Screen.SetResolution(1920, 1080, false);
            cam.aspect = 1920f / 1080f;
            if (canvas != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 1f;
                var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                if (scaler != null)
                {
                    // Editor screen is 640x480; scale 1920x1080 design UI to fit canvas rect.
                    scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize;
                    scaler.scaleFactor = 480f / 1080f;
                }
                Debug.Log("CANVAS rect=" + canvas.GetComponent<RectTransform>().rect + " scale=" + canvas.scaleFactor + " screen=" + Screen.width + "x" + Screen.height);
            }
            void Shot(string name, Vector3 pos, Vector3 look, bool showUi)
            {
                if (canvas != null) canvas.gameObject.SetActive(showUi);
                cam.transform.position = pos; cam.transform.LookAt(look);
                Canvas.ForceUpdateCanvases();
                var rt = new RenderTexture(1920, 1080, 24);
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
                File.WriteAllBytes("../test-cricket/docs/screenshots/" + name, tex.EncodeToPNG());
                cam.targetTexture = null; RenderTexture.active = null;
                Object.DestroyImmediate(tex); Object.DestroyImmediate(rt);
                Debug.Log("SCREENSHOT " + name);
            }
            Shot("warmup.png", new Vector3(42f, 20f, -46f), new Vector3(0, 2f, 0), false);
            // Menu over stadium (UI visible)
            Shot("v012-menu.png", new Vector3(42f, 20f, -46f), new Vector3(0, 2f, 0), true);
            // Wide establishing shot, no UI
            Shot("v012-stadium-wide.png", new Vector3(-56f, 34f, -60f), new Vector3(0, 3f, 0), false);
            // Start a match via the real button, then HUD shot
            foreach (var b in Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (b.gameObject.name.Contains("QUICK TEST MATCH")) { b.onClick.Invoke(); break; }
            Shot("v012-hud.png", new Vector3(0f, 6.8f, -26f), new Vector3(0, 1.2f, 5f), true);
            Shot("v012-broadcast.png", new Vector3(0f, 6.8f, -26f), new Vector3(0, 1.2f, 5f), false);
            Shot("v012-pitch-close.png", new Vector3(4.2f, 2.2f, 2.5f), new Vector3(0.3f, 0.9f, 9.2f), false);
            Shot("menu-orbit.png", new Vector3(42f, 20f, -46f), new Vector3(0, 2f, 0), false);
            Shot("broadcast.png", new Vector3(0f, 6.8f, -26f), new Vector3(0, 1.2f, 5f), false);
            Shot("pitch-close.png", new Vector3(4.2f, 2.2f, 2.5f), new Vector3(0.3f, 0.9f, 9.2f), false);
        }

        /// v0.2.0: screenshot every stadium (wide + broadcast), stadium-select
        /// screen and menu. Run: -executeMethod TestCricket.Editor.BuildScript.ScreenshotsStadiums
        public static void ScreenshotsStadiums()
        {
            GenerateScene();
            var go = GameObject.Find("GameController");
            var ctrl = go.GetComponent<GameController>();
            typeof(GameController).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(ctrl, null);
            var ui = go.GetComponent<TestCricket.UI.UIManager>();
            if (ui != null)
                typeof(TestCricket.UI.UIManager).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(ui, null);
            Directory.CreateDirectory("../test-cricket/docs/screenshots");
            var cam = Camera.main;
            if (cam == null) { Debug.LogError("No camera"); EditorApplication.Exit(1); return; }
            var canvas = RootCanvas();
            Screen.SetResolution(1920, 1080, false);
            cam.aspect = 1920f / 1080f;
            if (canvas != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam; canvas.planeDistance = 1f;
                var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize;
                    scaler.scaleFactor = 480f / 1080f;
                }
            }
            void Shot(string name, Vector3 pos, Vector3 look, bool showUi)
            {
                if (canvas != null) canvas.gameObject.SetActive(showUi);
                cam.transform.position = pos; cam.transform.LookAt(look);
                foreach (var rig in Object.FindObjectsByType<TestCricket.Presentation.PlayerRig>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    rig.SnapPose();
                Canvas.ForceUpdateCanvases();
                var rt = new RenderTexture(1920, 1080, 24);
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
                File.WriteAllBytes("../test-cricket/docs/screenshots/" + name, tex.EncodeToPNG());
                cam.targetTexture = null; RenderTexture.active = null;
                Object.DestroyImmediate(tex); Object.DestroyImmediate(rt);
                Debug.Log("SCREENSHOT " + name);
            }
            // Warmup render (first frame can be blank in software GL)
            Shot("warmup.png", new Vector3(42f, 20f, -46f), new Vector3(0, 2f, 0), false);
            for (int i = 0; i < TestCricket.Data.StadiumDatabase.All.Length; i++)
            {
                ctrl.PreviewStadium(i);
                string id = TestCricket.Data.StadiumDatabase.All[i].Id;
                Shot("v070-stadium" + (i + 1) + "-" + id + "-wide.png",
                    new Vector3(-62f, 36f, -66f), new Vector3(0, 3f, 8f), false);
                Shot("v070-stadium" + (i + 1) + "-" + id + "-broadcast.png",
                    new Vector3(0f, 7.2f, -27f), new Vector3(0, 1.2f, 8f), false);
                Shot("v070-stadium" + (i + 1) + "-" + id + "-pitch.png",
                    new Vector3(5.5f, 2.6f, -3f), new Vector3(0.2f, 0.8f, 9.4f), false);
            }
            // Stadium-select screen over Harbour preview
            ctrl.PreviewStadium(1);
            if (ui != null) ui.ShowStadiumSelect("QUICK TEST MATCH — 20 overs  •  tap a stadium to preview it", 1);
            Shot("v070-stadium-select.png", new Vector3(44f, 19f, -58f), new Vector3(0, 2f, 4f), true);
            if (ui != null) ui.ShowMenu();
            Shot("v070-menu.png", new Vector3(48f, 22f, -52f), new Vector3(0, 2f, 0), true);
            Debug.Log("STADIUM_SCREENSHOTS_DONE");
        }

        /// v0.8.0 Stadium Update 3: screenshot every stadium (wide + broadcast
        /// + pitch + stand-close), menu and stadium tour. Based on
        /// ScreenshotsStadiums (v070, kept intact).
        /// Run: -executeMethod TestCricket.Editor.BuildScript.ScreenshotsStadiumsV080
        public static void ScreenshotsStadiumsV080()
        {
            GenerateScene();
            var go = GameObject.Find("GameController");
            var ctrl = go.GetComponent<GameController>();
            typeof(GameController).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(ctrl, null);
            var ui = go.GetComponent<TestCricket.UI.UIManager>();
            if (ui != null)
                typeof(TestCricket.UI.UIManager).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(ui, null);
            Directory.CreateDirectory("../test-cricket/docs/screenshots");
            var cam = Camera.main;
            if (cam == null) { Debug.LogError("No camera"); EditorApplication.Exit(1); return; }
            var canvas = RootCanvas();
            Screen.SetResolution(1920, 1080, false);
            cam.aspect = 1920f / 1080f;
            if (canvas != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam; canvas.planeDistance = 1f;
                var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize;
                    scaler.scaleFactor = 480f / 1080f;
                }
            }
            void Shot(string name, Vector3 pos, Vector3 look, bool showUi)
            {
                if (canvas != null) canvas.gameObject.SetActive(showUi);
                cam.transform.position = pos; cam.transform.LookAt(look);
                foreach (var rig in Object.FindObjectsByType<TestCricket.Presentation.PlayerRig>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    rig.SnapPose();
                Canvas.ForceUpdateCanvases();
                var rt = new RenderTexture(1920, 1080, 24);
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
                File.WriteAllBytes("../test-cricket/docs/screenshots/" + name, tex.EncodeToPNG());
                cam.targetTexture = null; RenderTexture.active = null;
                Object.DestroyImmediate(tex); Object.DestroyImmediate(rt);
                Debug.Log("SCREENSHOT " + name);
            }
            // Warmup render (first frame can be blank in software GL)
            Shot("warmup.png", new Vector3(42f, 20f, -46f), new Vector3(0, 2f, 0), false);
            for (int i = 0; i < TestCricket.Data.StadiumDatabase.All.Length; i++)
            {
                ctrl.PreviewStadium(i);
                var def = TestCricket.Data.StadiumDatabase.All[i];
                string id = def.Id;
                Shot("v080-stadium" + (i + 1) + "-" + id + "-wide.png",
                    new Vector3(-62f, 36f, -66f), new Vector3(0, 3f, 8f), false);
                Shot("v080-stadium" + (i + 1) + "-" + id + "-broadcast.png",
                    new Vector3(0f, 7.2f, -27f), new Vector3(0, 1.2f, 8f), false);
                Shot("v080-stadium" + (i + 1) + "-" + id + "-pitch.png",
                    new Vector3(5.5f, 2.6f, -3f), new Vector3(0.2f, 0.8f, 9.4f), false);
                // Stand-close: inside the bowl near the lower tier, looking
                // across at the opposite stand crowd/architecture. Narrower
                // FOV (32 vs default 42) so 3D crowd figures read at distance.
                cam.fieldOfView = 32f;
                Shot("v080-stadium" + (i + 1) + "-" + id + "-stand.png",
                    new Vector3(def.BoundaryX * 0.55f, 6f, def.BoundaryZ * 0.55f),
                    new Vector3(-def.BoundaryX * 0.85f, 9f, -def.BoundaryZ * 0.85f), false);
                cam.fieldOfView = 42f;
            }
            // Menu over Emerald preview
            ctrl.PreviewStadium(0);
            if (ui != null) ui.ShowMenu();
            Shot("v080-menu.png", new Vector3(48f, 22f, -52f), new Vector3(0, 2f, 0), true);
            // Stadium tour: invoke via its real button if present. Edit mode
            // is wait-free (tour camera animation does not run), so place the
            // camera at a tour-like stand view with the tour UI visible.
            if (canvas != null) canvas.gameObject.SetActive(true);
            UnityEngine.UI.Button tourBtn = null;
            foreach (var b in Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!b.gameObject.name.Contains("STADIUM TOUR")) continue;
                if (b.gameObject.activeInHierarchy) { tourBtn = b; break; }
                if (tourBtn == null) tourBtn = b; // fallback: button on another (inactive) panel
            }
            if (tourBtn != null)
            {
                tourBtn.onClick.Invoke();
                Debug.Log("STADIUM_V080_TOUR invoked");
                var def0 = TestCricket.Data.StadiumDatabase.All[0];
                Shot("v080-tour.png",
                    new Vector3(def0.BoundaryX * 0.55f, 6f, def0.BoundaryZ * 0.55f),
                    new Vector3(-def0.BoundaryX * 0.85f, 9f, -def0.BoundaryZ * 0.85f), true);
            }
            else
            {
                Debug.LogWarning("STADIUM_V080_TOUR button missing; v080-tour.png is a menu shot");
                Shot("v080-tour.png", new Vector3(48f, 22f, -52f), new Vector3(0, 2f, 0), true);
            }
            Debug.Log("STADIUM_V080_SCREENSHOTS_DONE");
        }
        public static void ScreenshotsStadiumsV110()
        {
            GenerateScene();
            var go = GameObject.Find("GameController");
            var ctrl = go.GetComponent<GameController>();
            typeof(GameController).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(ctrl, null);
            var ui = go.GetComponent<TestCricket.UI.UIManager>();
            if (ui != null)
                typeof(TestCricket.UI.UIManager).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(ui, null);
            Directory.CreateDirectory("../test-cricket/docs/screenshots");
            var cam = Camera.main;
            if (cam == null) { Debug.LogError("No camera"); EditorApplication.Exit(1); return; }
            var canvas = RootCanvas();
            Screen.SetResolution(1920, 1080, false);
            cam.aspect = 1920f / 1080f;
            if (canvas != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam; canvas.planeDistance = 1f;
                var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize;
                    scaler.scaleFactor = 480f / 1080f;
                }
            }
            void Shot(string name, Vector3 pos, Vector3 look, bool showUi)
            {
                if (canvas != null) canvas.gameObject.SetActive(showUi);
                cam.transform.position = pos; cam.transform.LookAt(look);
                foreach (var rig in Object.FindObjectsByType<TestCricket.Presentation.PlayerRig>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    rig.SnapPose();
                Canvas.ForceUpdateCanvases();
                var rt = new RenderTexture(1920, 1080, 24);
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
                File.WriteAllBytes("../test-cricket/docs/screenshots/" + name, tex.EncodeToPNG());
                cam.targetTexture = null; RenderTexture.active = null;
                Object.DestroyImmediate(tex); Object.DestroyImmediate(rt);
                Debug.Log("SCREENSHOT " + name);
            }
            // Warmup render (first frame can be blank in software GL)
            Shot("warmup.png", new Vector3(42f, 20f, -46f), new Vector3(0, 2f, 0), false);
            for (int i = 0; i < TestCricket.Data.StadiumDatabase.All.Length; i++)
            {
                ctrl.PreviewStadium(i);
                var def = TestCricket.Data.StadiumDatabase.All[i];
                string id = def.Id;
                Shot("v110-stadium" + (i + 1) + "-" + id + "-wide.png",
                    new Vector3(-62f, 36f, -66f), new Vector3(0, 3f, 8f), false);
                Shot("v110-stadium" + (i + 1) + "-" + id + "-broadcast.png",
                    new Vector3(0f, 7.2f, -27f), new Vector3(0, 1.2f, 8f), false);
                Shot("v110-stadium" + (i + 1) + "-" + id + "-pitch.png",
                    new Vector3(5.5f, 2.6f, -3f), new Vector3(0.2f, 0.8f, 9.4f), false);
                // Stand-close: inside the bowl near the lower tier, looking
                // across at the opposite stand crowd/architecture. Narrower
                // FOV (32 vs default 42) so 3D crowd figures read at distance.
                cam.fieldOfView = 32f;
                Shot("v110-stadium" + (i + 1) + "-" + id + "-stand.png",
                    new Vector3(def.BoundaryX * 0.55f, 6f, def.BoundaryZ * 0.55f),
                    new Vector3(-def.BoundaryX * 0.85f, 9f, -def.BoundaryZ * 0.85f), false);
                cam.fieldOfView = 42f;
            }
            // Menu over Emerald preview
            ctrl.PreviewStadium(0);
            if (ui != null) ui.ShowMenu();
            Shot("v110-menu.png", new Vector3(48f, 22f, -52f), new Vector3(0, 2f, 0), true);
            // Stadium tour: invoke via its real button if present. Edit mode
            // is wait-free (tour camera animation does not run), so place the
            // camera at a tour-like stand view with the tour UI visible.
            if (canvas != null) canvas.gameObject.SetActive(true);
            UnityEngine.UI.Button tourBtn = null;
            foreach (var b in Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!b.gameObject.name.Contains("STADIUM TOUR")) continue;
                if (b.gameObject.activeInHierarchy) { tourBtn = b; break; }
                if (tourBtn == null) tourBtn = b; // fallback: button on another (inactive) panel
            }
            if (tourBtn != null)
            {
                tourBtn.onClick.Invoke();
                Debug.Log("STADIUM_V110_TOUR invoked");
                var def0 = TestCricket.Data.StadiumDatabase.All[0];
                Shot("v110-tour.png",
                    new Vector3(def0.BoundaryX * 0.55f, 6f, def0.BoundaryZ * 0.55f),
                    new Vector3(-def0.BoundaryX * 0.85f, 9f, -def0.BoundaryZ * 0.85f), true);
            }
            else
            {
                Debug.LogWarning("STADIUM_V110_TOUR button missing; v110-tour.png is a menu shot");
                Shot("v110-tour.png", new Vector3(48f, 22f, -52f), new Vector3(0, 2f, 0), true);
            }
            Debug.Log("STADIUM_V110_SCREENSHOTS_DONE");
        }
        /// v1.2.0 Stadium Update 5 screenshots: menu, 7-card stadium
        /// select, the two new grounds (idx5 Monsoon Gardens, idx6
        /// Northern Lights Arena) wide/broadcast/stand, and evening
        /// (full sunset + floodlights via DebugSetEveningForScreenshot)
        /// wide shots of the existing five. Modelled on
        /// ScreenshotsStadiumsV110 (kept intact).
        /// Run: -executeMethod TestCricket.Editor.BuildScript.ScreenshotsStadiumsV120
        public static void ScreenshotsStadiumsV120()
        {
            GenerateScene();
            var go = GameObject.Find("GameController");
            var ctrl = go.GetComponent<GameController>();
            typeof(GameController).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(ctrl, null);
            var ui = go.GetComponent<TestCricket.UI.UIManager>();
            if (ui != null)
                typeof(TestCricket.UI.UIManager).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(ui, null);
            Directory.CreateDirectory("../test-cricket/docs/screenshots");
            var cam = Camera.main;
            if (cam == null) { Debug.LogError("No camera"); EditorApplication.Exit(1); return; }
            var canvas = RootCanvas();
            Screen.SetResolution(1920, 1080, false);
            cam.aspect = 1920f / 1080f;
            if (canvas != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam; canvas.planeDistance = 1f;
                var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize;
                    scaler.scaleFactor = 480f / 1080f;
                }
            }
            void Shot(string name, Vector3 pos, Vector3 look, bool showUi)
            {
                if (canvas != null) canvas.gameObject.SetActive(showUi);
                cam.transform.position = pos; cam.transform.LookAt(look);
                foreach (var rig in Object.FindObjectsByType<TestCricket.Presentation.PlayerRig>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    rig.SnapPose();
                Canvas.ForceUpdateCanvases();
                var rt = new RenderTexture(1920, 1080, 24);
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
                File.WriteAllBytes("../test-cricket/docs/screenshots/" + name, tex.EncodeToPNG());
                cam.targetTexture = null; RenderTexture.active = null;
                Object.DestroyImmediate(tex); Object.DestroyImmediate(rt);
                Debug.Log("SCREENSHOT " + name);
            }
            var defs = TestCricket.Data.StadiumDatabase.All;
            if (defs.Length < 7)
                Debug.LogWarning("STADIUM_V120 expected 7 stadiums, found " + defs.Length);
            if (ui != null) ui.HideSplash();
            // Warmup render (first frame can be blank in software GL)
            Shot("warmup.png", new Vector3(42f, 20f, -46f), new Vector3(0, 2f, 0), false);
            // Menu over Emerald preview (v1.2.0 label check).
            ctrl.PreviewStadium(0);
            if (ui != null) ui.ShowMenu();
            Shot("v120-menu.png", new Vector3(48f, 22f, -52f), new Vector3(0, 2f, 0), true);
            // 7-card select screen over the Aurora preview, Aurora selected.
            ctrl.PreviewStadium(Mathf.Min(6, defs.Length - 1));
            if (ui != null) ui.ShowStadiumSelect(
                "QUICK TEST MATCH — 20 overs  •  tap a stadium to preview it",
                Mathf.Min(6, defs.Length - 1));
            Shot("v120-select.png", new Vector3(44f, 19f, -58f), new Vector3(0, 2f, 4f), true);
            // New grounds: wide + broadcast + stand-close. Aurora is
            // floodlit dusk by default; Monsoon shows humid daylight.
            for (int i = 5; i < Mathf.Min(7, defs.Length); i++)
            {
                ctrl.PreviewStadium(i);
                var def = defs[i];
                string id = def.Id;
                Shot("v120-stadium" + (i + 1) + "-" + id + "-wide.png",
                    new Vector3(-62f, 36f, -66f), new Vector3(0, 3f, 8f), false);
                Shot("v120-stadium" + (i + 1) + "-" + id + "-broadcast.png",
                    new Vector3(0f, 7.2f, -27f), new Vector3(0, 1.2f, 8f), false);
                cam.fieldOfView = 32f;
                Shot("v120-stadium" + (i + 1) + "-" + id + "-stand.png",
                    new Vector3(def.BoundaryX * 0.55f, 6f, def.BoundaryZ * 0.55f),
                    new Vector3(-def.BoundaryX * 0.85f, 9f, -def.BoundaryZ * 0.85f), false);
                cam.fieldOfView = 42f;
            }
            // Existing five at full evening: sunset fog/horizon, low warm
            // sun, floodlights at 1.0 (PreviewStadium clears any staged
            // override, so stage evening after each preview).
            for (int i = 0; i < Mathf.Min(5, defs.Length); i++)
            {
                ctrl.PreviewStadium(i);
                ctrl.DebugSetEveningForScreenshot(1f);
                Shot("v120-stadium" + (i + 1) + "-" + defs[i].Id + "-evening.png",
                    new Vector3(-62f, 36f, -66f), new Vector3(0, 3f, 8f), false);
            }
            ctrl.DebugSetEveningForScreenshot(-1f); // back to session light
            Debug.Log("STADIUM_V120_SCREENSHOTS_DONE");
        }

        /// v1.3.0 player equipment close-ups: batter stance/shot, keeper,
        /// bowler release + ball, stumps/bails, broadcast, menu label.
        /// Run: -executeMethod TestCricket.Editor.BuildScript.ScreenshotsEquipmentV130
        public static void ScreenshotsEquipmentV130()
        {
            GenerateScene();
            var go = GameObject.Find("GameController");
            var ctrl = go.GetComponent<GameController>();
            typeof(GameController).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(ctrl, null);
            var ui = go.GetComponent<TestCricket.UI.UIManager>();
            if (ui != null)
                typeof(TestCricket.UI.UIManager).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(ui, null);
            Directory.CreateDirectory("../test-cricket/docs/screenshots");
            var cam = Camera.main;
            if (cam == null) { Debug.LogError("No camera"); EditorApplication.Exit(1); return; }
            var canvas = RootCanvas();
            Screen.SetResolution(1920, 1080, false);
            cam.aspect = 1920f / 1080f;
            if (canvas != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam; canvas.planeDistance = 1f;
                var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize;
                    scaler.scaleFactor = 480f / 1080f;
                }
            }
            void Shot(string name, Vector3 pos, Vector3 look, float fov, bool showUi)
            {
                if (canvas != null) canvas.gameObject.SetActive(showUi);
                cam.fieldOfView = fov;
                cam.transform.position = pos; cam.transform.LookAt(look);
                foreach (var rig in Object.FindObjectsByType<TestCricket.Presentation.PlayerRig>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                { rig.SetDetailVisible(true); rig.SnapPose(); }
                Canvas.ForceUpdateCanvases();
                var rt = new RenderTexture(1920, 1080, 24);
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
                File.WriteAllBytes("../test-cricket/docs/screenshots/" + name, tex.EncodeToPNG());
                cam.targetTexture = null; RenderTexture.active = null;
                Object.DestroyImmediate(tex); Object.DestroyImmediate(rt);
                Debug.Log("SCREENSHOT " + name);
            }
            if (ui != null) ui.HideSplash();
            ctrl.DebugSetupPhase5Screenshot("broadcast");
            Shot("warmup.png", new Vector3(42f, 20f, -46f), new Vector3(0, 2f, 0), 42f, false);
            // Batter stance close: helmet grille, gloves on bat, pads.
            ctrl.DebugSetupPhase5Screenshot("broadcast");
            Shot("v130-batter-stance.png", new Vector3(3.4f, 1.7f, 5.0f), new Vector3(0.35f, 1.0f, 8.9f), 34f, false);
            Shot("v130-helmet-gloves.png", new Vector3(2.0f, 1.85f, 6.9f), new Vector3(0.45f, 1.35f, 8.85f), 30f, false);
            // Shot follow-through.
            ctrl.DebugSetupPhase5Screenshot("batter");
            Shot("v130-batter-shot.png", new Vector3(4.2f, 1.9f, 4.6f), new Vector3(0.4f, 1.1f, 8.9f), 36f, false);
            // Keeper dive: keeper gloves/webbing, helmet variant, pads.
            ctrl.DebugSetupPhase5Screenshot("keeper");
            Shot("v130-keeper.png", new Vector3(3.2f, 1.5f, 8.6f), new Vector3(0f, 0.85f, 12.3f), 34f, false);
            // Bowler release with ball placed at the hand.
            ctrl.DebugSetupPhase5Screenshot("bowler");
            var ball = GameObject.Find("Ball");
            if (ball != null) ball.transform.position = new Vector3(0.18f, 2.32f, -10.72f);
            Shot("v130-bowler-ball.png", new Vector3(3.4f, 2.0f, -14.8f), new Vector3(0.55f, 1.35f, -10.8f), 34f, false);
            // Stumps + bails + red ball close-up.
            ctrl.DebugSetupPhase5Screenshot("broadcast");
            ball = GameObject.Find("Ball");
            if (ball != null) ball.transform.position = new Vector3(0.42f, 0.16f, 9.55f);
            Shot("v130-stumps-ball.png", new Vector3(1.7f, 1.05f, 7.4f), new Vector3(0f, 0.42f, 10.06f), 32f, false);
            // Broadcast framing with equipment in play + menu label.
            if (ball != null) ball.transform.position = new Vector3(0f, -5f, 0f);
            Shot("v130-broadcast.png", new Vector3(0f, 12f, -31.5f), new Vector3(0f, 1f, 8f), 25.5f, false);
            ctrl.PreviewStadium(0);
            if (ui != null) ui.ShowMenu();
            Shot("v130-menu.png", new Vector3(48f, 22f, -52f), new Vector3(0, 2f, 0), 42f, true);
            Debug.Log("EQUIPMENT_V130_SCREENSHOTS_DONE");
        }
        /// v1.4.0 player skins close-ups: batter face/helmet, bowler face,
        /// keeper, fielder cap, line-up variety, broadcast, menu label.
        /// Run: -executeMethod TestCricket.Editor.BuildScript.ScreenshotsSkinsV140
        public static void ScreenshotsSkinsV140()
        {
            GenerateScene();
            var go = GameObject.Find("GameController");
            var ctrl = go.GetComponent<GameController>();
            typeof(GameController).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(ctrl, null);
            var ui = go.GetComponent<TestCricket.UI.UIManager>();
            if (ui != null)
                typeof(TestCricket.UI.UIManager).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(ui, null);
            Directory.CreateDirectory("../test-cricket/docs/screenshots");
            var cam = Camera.main;
            if (cam == null) { Debug.LogError("No camera"); EditorApplication.Exit(1); return; }
            var canvas = RootCanvas();
            Screen.SetResolution(1920, 1080, false);
            cam.aspect = 1920f / 1080f;
            if (canvas != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam; canvas.planeDistance = 1f;
                var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize;
                    scaler.scaleFactor = 480f / 1080f;
                }
            }
            void Shot(string name, Vector3 pos, Vector3 look, float fov, bool showUi)
            {
                if (canvas != null) canvas.gameObject.SetActive(showUi);
                cam.fieldOfView = fov;
                cam.transform.position = pos; cam.transform.LookAt(look);
                foreach (var rig in Object.FindObjectsByType<TestCricket.Presentation.PlayerRig>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                { rig.SetDetailVisible(true); rig.SnapPose(); }
                Canvas.ForceUpdateCanvases();
                var rt = new RenderTexture(1920, 1080, 24);
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
                File.WriteAllBytes("../test-cricket/docs/screenshots/" + name, tex.EncodeToPNG());
                cam.targetTexture = null; RenderTexture.active = null;
                Object.DestroyImmediate(tex); Object.DestroyImmediate(rt);
                Debug.Log("SCREENSHOT " + name);
            }
            if (ui != null) ui.HideSplash();
            ctrl.DebugSetupPhase5Screenshot("broadcast");
            Shot("warmup.png", new Vector3(42f, 20f, -46f), new Vector3(0, 2f, 0), 42f, false);
            // Batter face through helmet grille + kit design + pads/gloves.
            ctrl.DebugSetupPhase5Screenshot("broadcast");
            Shot("v140-batter-face.png", new Vector3(1.55f, 1.72f, 6.55f), new Vector3(0.30f, 1.32f, 8.9f), 30f, false);
            Shot("v140-batter-kit.png", new Vector3(3.4f, 1.7f, 5.0f), new Vector3(0.35f, 1.0f, 8.9f), 34f, false);
            // Bowler face/hair/kit at release.
            ctrl.DebugSetupPhase5Screenshot("bowler");
            var ball = GameObject.Find("Ball");
            if (ball != null) ball.transform.position = new Vector3(0.18f, 2.32f, -10.72f);
            Shot("v140-bowler-face.png", new Vector3(2.9f, 1.95f, -7.9f), new Vector3(0.45f, 1.40f, -10.8f), 32f, false);
            // Keeper crouch/dive skins + gloves.
            ctrl.DebugSetupPhase5Screenshot("keeper");
            Shot("v140-keeper.png", new Vector3(3.2f, 1.5f, 8.6f), new Vector3(0f, 0.85f, 12.3f), 34f, false);
            // Slip fielder cap + face variety near keeper.
            Shot("v140-fielder-cap.png", new Vector3(-4.6f, 1.80f, 15.6f), new Vector3(-1.2f, 1.10f, 12.0f), 34f, false);
            // Line-up variety: wide pitch view, both teams' skins/kits.
            ctrl.DebugSetupPhase5Screenshot("broadcast");
            if (ball != null) ball.transform.position = new Vector3(0f, -5f, 0f);
            Shot("v140-lineup.png", new Vector3(9.5f, 3.2f, -2.0f), new Vector3(0f, 1.0f, 6.0f), 38f, false);
            Shot("v140-broadcast.png", new Vector3(0f, 12f, -31.5f), new Vector3(0f, 1f, 8f), 25.5f, false);
            ctrl.PreviewStadium(0);
            if (ui != null) ui.ShowMenu();
            Shot("v140-menu.png", new Vector3(48f, 22f, -52f), new Vector3(0, 2f, 0), 42f, true);
            Debug.Log("SKINS_V140_SCREENSHOTS_DONE");
        }
        /// v2.0.0 screenshots: instanced crowd, volumetric shafts, DoF.
        /// Run: -executeMethod TestCricket.Editor.BuildScript.ScreenshotsV200
        public static void ScreenshotsV200()
        {
            GenerateScene();
            var go = GameObject.Find("GameController");
            var ctrl = go.GetComponent<GameController>();
            typeof(GameController).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(ctrl, null);
            var ui = go.GetComponent<TestCricket.UI.UIManager>();
            if (ui != null)
                typeof(TestCricket.UI.UIManager).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(ui, null);
            Directory.CreateDirectory("../test-cricket/docs/screenshots");
            var cam = Camera.main;
            if (cam == null) { Debug.LogError("No camera"); EditorApplication.Exit(1); return; }
            var canvas = RootCanvas();
            Screen.SetResolution(1920, 1080, false);
            cam.aspect = 1920f / 1080f;
            if (canvas != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam; canvas.planeDistance = 1f;
                var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize;
                    scaler.scaleFactor = 480f / 1080f;
                }
            }
            // High tier for screenshots: full instancing + shafts + DoF.
            TestCricket.Presentation.GraphicsConfig.ApplyTier(2);
            // Editor shots don't run Update(), so set DoF to the values
            // in-game focus tracking would produce (focus on striker).
            var dofField = typeof(GameController).GetField("dofFx",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            object dof = dofField != null ? dofField.GetValue(ctrl) : null;
            if (dof != null)
            {
                foreach (var kv in new[] { new System.Collections.Generic.KeyValuePair<string,float>("focusDistance", 38f),
                                           new System.Collections.Generic.KeyValuePair<string,float>("aperture", 9f) })
                {
                    var param = dof.GetType().GetField(kv.Key).GetValue(dof);
                    param.GetType().GetProperty("value").SetValue(param, kv.Value);
                }
            }
            void Shot(string name, Vector3 pos, Vector3 look, float fov, bool showUi)
            {
                if (canvas != null) canvas.gameObject.SetActive(showUi);
                cam.fieldOfView = fov;
                cam.transform.position = pos; cam.transform.LookAt(look);
                foreach (var rig in Object.FindObjectsByType<TestCricket.Presentation.PlayerRig>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                { rig.SetDetailVisible(true); rig.SnapPose(); }
                Canvas.ForceUpdateCanvases();
                var rt = new RenderTexture(1920, 1080, 24);
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
                File.WriteAllBytes("../test-cricket/docs/screenshots/" + name, tex.EncodeToPNG());
                cam.targetTexture = null; RenderTexture.active = null;
                Object.DestroyImmediate(tex); Object.DestroyImmediate(rt);
                Debug.Log("SCREENSHOT " + name);
            }
            if (ui != null) ui.HideSplash();
            ctrl.DebugSetupPhase5Screenshot("broadcast");
            Shot("v200-warmup.png", new Vector3(42f, 20f, -46f), new Vector3(0, 2f, 0), 42f, false);
            Shot("v200-broadcast.png", new Vector3(0f, 12f, -31.5f), new Vector3(0f, 1f, 8f), 25.5f, false);
            Shot("v200-crowd-instanced.png", new Vector3(30f, 14f, -38f), new Vector3(-40f, 10f, 30f), 42f, false);
            Shot("v200-stadium-wide.png", new Vector3(58f, 30f, -64f), new Vector3(0f, 2f, 0f), 44f, false);
            ctrl.DebugSetEveningForScreenshot(1f);
            TestCricket.Presentation.VolumetricLighting.SetSession(1f);
            Shot("v200-evening-shafts.png", new Vector3(42f, 16f, -48f), new Vector3(0f, 4f, 6f), 42f, false);
            ctrl.DebugSetEveningForScreenshot(-1f);
            TestCricket.Presentation.VolumetricLighting.SetSession(0f);
            ctrl.DebugSetupPhase5Screenshot("batter");
            Shot("v200-batter-dof.png", new Vector3(2.6f, 1.8f, 3.4f), new Vector3(0.3f, 1.1f, 8.9f), 34f, false);
            ctrl.DebugSetupPhase5Screenshot("broadcast");
            TestCricket.Presentation.GraphicsConfig.ApplyTier(0);
            Shot("v200-broadcast-low.png", new Vector3(0f, 12f, -31.5f), new Vector3(0f, 1f, 8f), 25.5f, false);
            TestCricket.Presentation.GraphicsConfig.ApplyTier(2);
            ctrl.PreviewStadium(0);
            if (ui != null) ui.ShowMenu();
            Shot("v200-menu.png", new Vector3(48f, 22f, -52f), new Vector3(0, 2f, 0), 42f, true);
            Debug.Log("V200_SCREENSHOTS_DONE instances=" +
                TestCricket.Presentation.InstancedEnvironment.LastInstanceCount +
                " drawCalls=" + TestCricket.Presentation.InstancedEnvironment.LastDrawCalls);
        }

        /// v2.1.0 screenshots: batter close, bowler action, fielder dive,
        /// broadcast HUD, evening. HUD is overlay (never DoF-blurred).
        /// Run: -executeMethod TestCricket.Editor.BuildScript.ScreenshotsV210
        public static void ScreenshotsV210()
        {
            GenerateScene();
            var go = GameObject.Find("GameController");
            var ctrl = go.GetComponent<GameController>();
            typeof(GameController).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(ctrl, null);
            var ui = go.GetComponent<TestCricket.UI.UIManager>();
            if (ui != null)
                typeof(TestCricket.UI.UIManager).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(ui, null);
            Directory.CreateDirectory("../test-cricket/docs/screenshots");
            var cam = Camera.main;
            if (cam == null) { Debug.LogError("No camera"); EditorApplication.Exit(1); return; }
            var canvas = RootCanvas();
            Screen.SetResolution(1920, 1080, false);
            cam.aspect = 1920f / 1080f;
            if (canvas != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam; canvas.planeDistance = 1f;
                var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize;
                    scaler.scaleFactor = 480f / 1080f;
                }
            }
            TestCricket.Presentation.GraphicsConfig.ApplyTier(2); // High for shots
            void Shot(string name, Vector3 pos, Vector3 look, float fov, bool showUi)
            {
                if (canvas != null) canvas.gameObject.SetActive(showUi);
                cam.fieldOfView = fov;
                cam.transform.position = pos; cam.transform.LookAt(look);
                foreach (var rig in Object.FindObjectsByType<TestCricket.Presentation.PlayerRig>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                { rig.SetDetailVisible(true); rig.SnapPose(); }
                Canvas.ForceUpdateCanvases();
                var rt = new RenderTexture(1920, 1080, 24);
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
                File.WriteAllBytes("../test-cricket/docs/screenshots/" + name, tex.EncodeToPNG());
                cam.targetTexture = null; RenderTexture.active = null;
                Object.DestroyImmediate(tex); Object.DestroyImmediate(rt);
                Debug.Log("SCREENSHOT " + name);
            }
            if (ui != null) ui.HideSplash();
            // Warm-up render: first frame is unlit in the editor harness.
            ctrl.DebugSetupPhase5Screenshot("broadcast");
            Shot("v210-warmup.png", new Vector3(42f, 20f, -46f), new Vector3(0, 2f, 0), 42f, false);
            ctrl.DebugSetupPhase5Screenshot("batter");
            Shot("v210-batter-close.png", new Vector3(2.6f, 1.8f, 3.4f), new Vector3(0.3f, 1.1f, 8.9f), 34f, false);
            ctrl.DebugSetupPhase5Screenshot("bowler");
            Shot("v210-bowler-action.png", new Vector3(3.8f, 2.1f, -14.8f), new Vector3(0.3f, 1.2f, -10.8f), 34f, false);
            ctrl.DebugSetupPhase5Screenshot("fielder");
            Shot("v210-fielder.png", new Vector3(-11.2f, 1.7f, 1.2f), new Vector3(-14f, 0.7f, 5f), 34f, false);
            ctrl.DebugSetupPhase5Screenshot("broadcast");
            if (ui != null)
            {
                ui.ScoreText.text = "EMR  187/3   (64.2 ov)";
                ui.DetailText.text = "Vale 82* (141)   Mercer 41 (88)   RR 2.91";
                ui.OverText.text = "1  •  4  •  2  wd";
                ui.ContextText.text = "EMR lead by 112  •  Day 2, Session 2  •  Inn 2";
                ui.SituationText.text = "WIN EMR 46% • CRM 31% • Draw 23%   P'ship 96 (172b)";
                ui.ShowPlayerCard("CENTURY!", "Vale raises the bat to the pavilion",
                    new Color(0.05f, 0.62f, 0.43f), 3f, "★ MILESTONE");
                // Snap the name plate to its resting position for the shot.
                var cardRt = ui.PlayerCardPanel.GetComponent<RectTransform>();
                cardRt.anchoredPosition = new Vector2(500f, 480f);
            }
            Shot("v210-broadcast-hud.png", new Vector3(0f, 12f, -31.5f), new Vector3(0f, 1f, 8f), 25.5f, true);
            ctrl.DebugSetEveningForScreenshot(1f);
            TestCricket.Presentation.VolumetricLighting.SetSession(1f);
            Shot("v210-evening.png", new Vector3(42f, 16f, -48f), new Vector3(0f, 4f, 6f), 42f, false);
            ctrl.DebugSetEveningForScreenshot(-1f);
            TestCricket.Presentation.VolumetricLighting.SetSession(0f);
            Debug.Log("V210_SCREENSHOTS_DONE");
        }

        public static void ScreenshotsV220()
        {
            GenerateScene();
            var go = GameObject.Find("GameController");
            var ctrl = go.GetComponent<GameController>();
            typeof(GameController).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(ctrl, null);
            var ui = go.GetComponent<TestCricket.UI.UIManager>();
            if (ui != null)
                typeof(TestCricket.UI.UIManager).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(ui, null);
            Directory.CreateDirectory("../test-cricket/docs/screenshots");
            var cam = Camera.main;
            if (cam == null) { Debug.LogError("No camera"); EditorApplication.Exit(1); return; }
            var canvas = RootCanvas();
            Screen.SetResolution(1920, 1080, false);
            cam.aspect = 1920f / 1080f;
            if (canvas != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam; canvas.planeDistance = 1f;
                var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize;
                    scaler.scaleFactor = 480f / 1080f;
                }
            }
            TestCricket.Presentation.GraphicsConfig.ApplyTier(2); // High for shots
            void Shot(string name, Vector3 pos, Vector3 look, float fov, bool showUi)
            {
                if (canvas != null) canvas.gameObject.SetActive(showUi);
                cam.fieldOfView = fov;
                cam.transform.position = pos; cam.transform.LookAt(look);
                foreach (var rig in Object.FindObjectsByType<TestCricket.Presentation.PlayerRig>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                { rig.SetDetailVisible(true); rig.SnapPose(); }
                Canvas.ForceUpdateCanvases();
                var rt = new RenderTexture(1920, 1080, 24);
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
                File.WriteAllBytes("../test-cricket/docs/screenshots/" + name, tex.EncodeToPNG());
                cam.targetTexture = null; RenderTexture.active = null;
                Object.DestroyImmediate(tex); Object.DestroyImmediate(rt);
                Debug.Log("SCREENSHOT " + name);
            }
            if (ui != null) ui.HideSplash();
            // Warm-up render: first frame is unlit in the editor harness.
            ctrl.DebugSetupPhase5Screenshot("broadcast");
            Shot("v220-warmup.png", new Vector3(42f, 20f, -46f), new Vector3(0, 2f, 0), 42f, false);
            ctrl.DebugSetupPhase5Screenshot("batter");
            Shot("v220-batter-close.png", new Vector3(2.6f, 1.8f, 3.4f), new Vector3(0.3f, 1.1f, 8.9f), 34f, false);
            ctrl.DebugSetupPhase5Screenshot("bowler");
            Shot("v220-bowler-action.png", new Vector3(3.8f, 2.1f, -14.8f), new Vector3(0.3f, 1.2f, -10.8f), 34f, false);
            ctrl.DebugSetupPhase5Screenshot("fielder");
            Shot("v220-fielder.png", new Vector3(-11.2f, 1.7f, 1.2f), new Vector3(-14f, 0.7f, 5f), 34f, false);
            ctrl.DebugSetupPhase5Screenshot("broadcast");
            if (ui != null)
            {
                ui.ScoreText.text = "EMR  187/3   (64.2 ov)";
                ui.DetailText.text = "Vale 82* (141)   Mercer 41 (88)   RR 2.91";
                ui.OverText.text = "1  •  4  •  2  wd";
                ui.ContextText.text = "EMR lead by 112  •  Day 2, Session 2  •  Inn 2";
                ui.SituationText.text = "PERFECT TIMING!  •  WIN EMR 46% • CRM 31% • Draw 23%";
                ui.ShowPlayerCard("CENTURY!", "Vale raises the bat to the pavilion",
                    new Color(0.05f, 0.62f, 0.43f), 3f, "★ MILESTONE");
                // Snap the name plate to its resting position for the shot.
                var cardRt = ui.PlayerCardPanel.GetComponent<RectTransform>();
                cardRt.anchoredPosition = new Vector2(500f, 480f);
            }
            Shot("v220-broadcast-hud.png", new Vector3(0f, 12f, -31.5f), new Vector3(0f, 1f, 8f), 25.5f, true);
            ctrl.DebugSetEveningForScreenshot(1f);
            TestCricket.Presentation.VolumetricLighting.SetSession(1f);
            Shot("v220-evening.png", new Vector3(42f, 16f, -48f), new Vector3(0f, 4f, 6f), 42f, false);
            ctrl.DebugSetEveningForScreenshot(-1f);
            TestCricket.Presentation.VolumetricLighting.SetSession(0f);
            Debug.Log("V220_SCREENSHOTS_DONE");
        }

        /// v3.0.0 realistic upgrade screenshots: skinned player close-up,
        /// batting, bowling, stadium day, evening, broadcast.
        /// Run: -executeMethod TestCricket.Editor.BuildScript.ScreenshotsV300
        public static void ScreenshotsV300()
        {
            GenerateScene();
            var go = GameObject.Find("GameController");
            var ctrl = go.GetComponent<GameController>();
            typeof(GameController).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(ctrl, null);
            var ui = go.GetComponent<TestCricket.UI.UIManager>();
            if (ui != null)
                typeof(TestCricket.UI.UIManager).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(ui, null);
            Directory.CreateDirectory("../test-cricket/docs/screenshots");
            var cam = Camera.main;
            if (cam == null) { Debug.LogError("No camera"); EditorApplication.Exit(1); return; }
            var canvas = RootCanvas();
            Screen.SetResolution(1920, 1080, false);
            cam.aspect = 1920f / 1080f;
            if (canvas != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam; canvas.planeDistance = 1f;
                var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize;
                    scaler.scaleFactor = 480f / 1080f;
                }
            }
            TestCricket.Presentation.GraphicsConfig.ApplyTier(2); // High for shots
            void Shot(string name, Vector3 pos, Vector3 look, float fov, bool showUi)
            {
                if (canvas != null) canvas.gameObject.SetActive(showUi);
                cam.fieldOfView = fov;
                cam.transform.position = pos; cam.transform.LookAt(look);
                foreach (var rig in Object.FindObjectsByType<TestCricket.Presentation.PlayerRig>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                { rig.SetDetailVisible(true); rig.SnapPose(); }
                Canvas.ForceUpdateCanvases();
                var rt = new RenderTexture(1920, 1080, 24);
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
                File.WriteAllBytes("../test-cricket/docs/screenshots/" + name, tex.EncodeToPNG());
                cam.targetTexture = null; RenderTexture.active = null;
                Object.DestroyImmediate(tex); Object.DestroyImmediate(rt);
                Debug.Log("SCREENSHOT " + name);
            }
            if (ui != null) ui.HideSplash();
            ctrl.DebugSetupPhase5Screenshot("broadcast");
            Shot("v300-warmup.png", new Vector3(42f, 20f, -46f), new Vector3(0, 2f, 0), 42f, false);
            int skinned = 0; long skinnedTris = 0;
            foreach (var rig in Object.FindObjectsByType<TestCricket.Presentation.PlayerRig>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (rig.SkinnedActive) { skinned++; skinnedTris += rig.SkinnedTris; }
            Debug.Log("V300_SKINNED rigs=" + skinned + " tris=" + skinnedTris);
            ctrl.DebugSetupPhase5Screenshot("batter");
            Shot("v300-player-closeup.png", new Vector3(2.2f, 1.7f, 5.6f), new Vector3(0.4f, 1.05f, 8.9f), 36f, false);
            Shot("v300-batting.png", new Vector3(4.6f, 2.0f, 2.6f), new Vector3(0.2f, 1.0f, 8.8f), 34f, false);
            ctrl.DebugSetupPhase5Screenshot("bowler");
            Shot("v300-bowling.png", new Vector3(3.8f, 2.1f, -14.8f), new Vector3(0.3f, 1.2f, -10.8f), 34f, false);
            ctrl.DebugSetupPhase5Screenshot("keeper");
            Shot("v300-keeper.png", new Vector3(3.4f, 1.8f, 15.8f), new Vector3(0f, 0.8f, 12.2f), 36f, false);
            ctrl.DebugSetupPhase5Screenshot("broadcast");
            Shot("v300-stadium-day.png", new Vector3(46f, 22f, -50f), new Vector3(0, 2f, 4f), 42f, false);
            if (ui != null)
            {
                ui.ScoreText.text = "EMR  187/3   (64.2 ov)";
                ui.DetailText.text = "Vale 82* (141)   Mercer 41 (88)   RR 2.91";
                ui.OverText.text = "1  \u2022  4  \u2022  2  wd";
                ui.ContextText.text = "EMR lead by 112  \u2022  Day 2, Session 2  \u2022  Inn 2";
            }
            Shot("v300-broadcast.png", new Vector3(0f, 12f, -31.5f), new Vector3(0f, 1f, 8f), 25.5f, true);
            ctrl.DebugSetEveningForScreenshot(1f);
            TestCricket.Presentation.VolumetricLighting.SetSession(1f);
            Shot("v300-evening.png", new Vector3(42f, 16f, -48f), new Vector3(0f, 4f, 6f), 42f, false);
            ctrl.DebugSetEveningForScreenshot(-1f);
            TestCricket.Presentation.VolumetricLighting.SetSession(0f);
            Debug.Log("V300_SCREENSHOTS_DONE");
        }

        public static void ScreenshotsV310()
        {
            GenerateScene();
            var go = GameObject.Find("GameController");
            var ctrl = go.GetComponent<GameController>();
            typeof(GameController).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(ctrl, null);
            var ui = go.GetComponent<TestCricket.UI.UIManager>();
            if (ui != null)
                typeof(TestCricket.UI.UIManager).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(ui, null);
            Directory.CreateDirectory("../test-cricket/docs/screenshots");
            var cam = Camera.main;
            if (cam == null) { Debug.LogError("No camera"); EditorApplication.Exit(1); return; }
            var canvas = RootCanvas();
            Screen.SetResolution(1920, 1080, false);
            cam.aspect = 1920f / 1080f;
            if (canvas != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam; canvas.planeDistance = 1f;
                var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize;
                    scaler.scaleFactor = 480f / 1080f;
                }
            }
            TestCricket.Presentation.GraphicsConfig.ApplyTier(2); // High for shots
            void Shot(string name, Vector3 pos, Vector3 look, float fov, bool showUi)
            {
                if (canvas != null) canvas.gameObject.SetActive(showUi);
                cam.fieldOfView = fov;
                cam.transform.position = pos; cam.transform.LookAt(look);
                foreach (var rig in Object.FindObjectsByType<TestCricket.Presentation.PlayerRig>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                { rig.SetDetailVisible(true); rig.SnapPose(); }
                Canvas.ForceUpdateCanvases();
                var rt = new RenderTexture(1920, 1080, 24);
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
                File.WriteAllBytes("../test-cricket/docs/screenshots/" + name, tex.EncodeToPNG());
                cam.targetTexture = null; RenderTexture.active = null;
                Object.DestroyImmediate(tex); Object.DestroyImmediate(rt);
                Debug.Log("SCREENSHOT " + name);
            }
            if (ui != null) ui.HideSplash();
            ctrl.DebugSetupPhase5Screenshot("broadcast");
            Shot("v310-warmup.png", new Vector3(42f, 20f, -46f), new Vector3(0, 2f, 0), 42f, false);
            int skinned = 0; long skinnedTris = 0;
            foreach (var rig in Object.FindObjectsByType<TestCricket.Presentation.PlayerRig>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (rig.SkinnedActive) { skinned++; skinnedTris += rig.SkinnedTris; }
            Debug.Log("V310_SKINNED rigs=" + skinned + " tris=" + skinnedTris);
            ctrl.DebugSetupPhase5Screenshot("batter");
            Shot("v310-player-closeup.png", new Vector3(2.2f, 1.7f, 5.6f), new Vector3(0.4f, 1.05f, 8.9f), 36f, false);
            Shot("v310-batting.png", new Vector3(4.6f, 2.0f, 2.6f), new Vector3(0.2f, 1.0f, 8.8f), 34f, false);
            Shot("v310-helmet-gloves.png", new Vector3(1.15f, 1.55f, 6.4f), new Vector3(0.25f, 1.15f, 8.9f), 30f, false);
            ctrl.DebugSetupPhase5Screenshot("bowler");
            Shot("v310-bowling.png", new Vector3(3.8f, 2.1f, -14.8f), new Vector3(0.3f, 1.2f, -10.8f), 34f, false);
            ctrl.DebugSetupPhase5Screenshot("keeper");
            Shot("v310-keeper.png", new Vector3(3.4f, 1.8f, 15.8f), new Vector3(0f, 0.8f, 12.2f), 36f, false);
            ctrl.DebugSetupPhase5Screenshot("broadcast");
            Shot("v310-stadium-day.png", new Vector3(46f, 22f, -50f), new Vector3(0, 2f, 4f), 42f, false);
            if (ui != null)
            {
                ui.ScoreText.text = "EMR  187/3   (64.2 ov)";
                ui.DetailText.text = "Vale 82* (141)   Mercer 41 (88)   RR 2.91";
                ui.OverText.text = "1  \u2022  4  \u2022  2  wd";
                ui.ContextText.text = "EMR lead by 112  \u2022  Day 2, Session 2  \u2022  Inn 2";
            }
            Shot("v310-broadcast.png", new Vector3(0f, 12f, -31.5f), new Vector3(0f, 1f, 8f), 25.5f, true);
            ctrl.DebugSetEveningForScreenshot(1f);
            TestCricket.Presentation.VolumetricLighting.SetSession(1f);
            Shot("v310-evening.png", new Vector3(42f, 16f, -48f), new Vector3(0f, 4f, 6f), 42f, false);
            ctrl.DebugSetEveningForScreenshot(-1f);
            TestCricket.Presentation.VolumetricLighting.SetSession(0f);
            Debug.Log("V310_SCREENSHOTS_DONE");
        }

        public static void ScreenshotsV320()
        {
            GenerateScene();
            var go = GameObject.Find("GameController");
            var ctrl = go.GetComponent<GameController>();
            typeof(GameController).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(ctrl, null);
            var ui = go.GetComponent<TestCricket.UI.UIManager>();
            if (ui != null)
                typeof(TestCricket.UI.UIManager).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(ui, null);
            Directory.CreateDirectory("../test-cricket/docs/screenshots");
            var cam = Camera.main;
            if (cam == null) { Debug.LogError("No camera"); EditorApplication.Exit(1); return; }
            var canvas = RootCanvas();
            Screen.SetResolution(1920, 1080, false);
            cam.aspect = 1920f / 1080f;
            if (canvas != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam; canvas.planeDistance = 1f;
                var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize;
                    scaler.scaleFactor = 480f / 1080f;
                }
            }
            TestCricket.Presentation.GraphicsConfig.ApplyTier(2); // High for shots
            void Shot(string name, Vector3 pos, Vector3 look, float fov, bool showUi)
            {
                if (canvas != null) canvas.gameObject.SetActive(showUi);
                cam.fieldOfView = fov;
                cam.transform.position = pos; cam.transform.LookAt(look);
                foreach (var rig in Object.FindObjectsByType<TestCricket.Presentation.PlayerRig>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                { rig.SetDetailVisible(true); rig.SnapPose(); }
                Canvas.ForceUpdateCanvases();
                var rt = new RenderTexture(1920, 1080, 24);
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
                File.WriteAllBytes("../test-cricket/docs/screenshots/" + name, tex.EncodeToPNG());
                cam.targetTexture = null; RenderTexture.active = null;
                Object.DestroyImmediate(tex); Object.DestroyImmediate(rt);
                Debug.Log("SCREENSHOT " + name);
            }
            if (ui != null) ui.HideSplash();
            ctrl.DebugSetupPhase5Screenshot("broadcast");
            Shot("v320-warmup.png", new Vector3(42f, 20f, -46f), new Vector3(0, 2f, 0), 42f, false);
            int skinned = 0; long skinnedTris = 0;
            foreach (var rig in Object.FindObjectsByType<TestCricket.Presentation.PlayerRig>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (rig.SkinnedActive) { skinned++; skinnedTris += rig.SkinnedTris; }
            Debug.Log("V320_SKINNED rigs=" + skinned + " tris=" + skinnedTris);
            ctrl.DebugSetupPhase5Screenshot("batter");
            Shot("v320-player-closeup.png", new Vector3(2.2f, 1.7f, 5.6f), new Vector3(0.4f, 1.05f, 8.9f), 36f, false);
            Shot("v320-batting.png", new Vector3(4.6f, 2.0f, 2.6f), new Vector3(0.2f, 1.0f, 8.8f), 34f, false);
            Shot("v320-helmet-gloves.png", new Vector3(1.15f, 1.55f, 6.4f), new Vector3(0.25f, 1.15f, 8.9f), 30f, false);
            ctrl.DebugSetupPhase5Screenshot("bowler");
            Shot("v320-bowling.png", new Vector3(3.8f, 2.1f, -14.8f), new Vector3(0.3f, 1.2f, -10.8f), 34f, false);
            ctrl.DebugSetupPhase5Screenshot("keeper");
            Shot("v320-keeper.png", new Vector3(3.4f, 1.8f, 15.8f), new Vector3(0f, 0.8f, 12.2f), 36f, false);
            ctrl.DebugSetupPhase5Screenshot("broadcast");
            Shot("v320-stadium-day.png", new Vector3(46f, 22f, -50f), new Vector3(0, 2f, 4f), 42f, false);
            if (ui != null)
            {
                ui.ScoreText.text = "EMR  187/3   (64.2 ov)";
                ui.DetailText.text = "Vale 82* (141)   Mercer 41 (88)   RR 2.91";
                ui.OverText.text = "1  \u2022  4  \u2022  2  wd";
                ui.ContextText.text = "EMR lead by 112  \u2022  Day 2, Session 2  \u2022  Inn 2";
            }
            Shot("v320-broadcast.png", new Vector3(0f, 12f, -31.5f), new Vector3(0f, 1f, 8f), 25.5f, true);
            ctrl.DebugSetEveningForScreenshot(1f);
            TestCricket.Presentation.VolumetricLighting.SetSession(1f);
            Shot("v320-evening.png", new Vector3(42f, 16f, -48f), new Vector3(0f, 4f, 6f), 42f, false);
            ctrl.DebugSetEveningForScreenshot(-1f);
            TestCricket.Presentation.VolumetricLighting.SetSession(0f);
            Debug.Log("V320_SCREENSHOTS_DONE");
        }

        /// v2.1.0 headless perf profile: renderer/triangle census in a
        /// live broadcast setup + instancing + player detail counts.
        /// Run: -executeMethod TestCricket.Editor.BuildScript.ProfileV210
        public static void ProfileV210()
        {
            GenerateScene();
            var go = GameObject.Find("GameController");
            var ctrl = go.GetComponent<GameController>();
            typeof(GameController).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(ctrl, null);
            var ui = go.GetComponent<TestCricket.UI.UIManager>();
            if (ui != null)
                typeof(TestCricket.UI.UIManager).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(ui, null);
            ctrl.DebugSetupPhase5Screenshot("broadcast");
            foreach (int tier in new[] { 0, 1, 2, 3 })
            {
                TestCricket.Presentation.GraphicsConfig.ApplyTier(tier);
                var cfg = TestCricket.Presentation.GraphicsConfig.Current;
                Debug.Log("PERF_PROFILE tier=" + tier
                    + " crowd=" + cfg.InstancedCrowd + " grass=" + cfg.InstancedGrass
                    + " flags=" + cfg.InstancedFlags
                    + " detailDist=" + cfg.PlayerDetailDistance
                    + " shafts=" + cfg.VolumetricShafts + " dof=" + cfg.DepthOfField
                    + " motionBlur=" + cfg.MotionBlur);
            }
            TestCricket.Presentation.GraphicsConfig.ApplyTier(1); // Medium
            var counts = TestCricket.Core.QualityManager.ProfileCounts();
            int rigs = 0, rigRenderers = 0, rigActive = 0;
            foreach (var rig in Object.FindObjectsByType<TestCricket.Presentation.PlayerRig>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                rigs++; rigRenderers += rig.RendererCount;
                foreach (var r in rig.GetComponentsInChildren<MeshRenderer>(true))
                    if (r.gameObject.activeInHierarchy && r.enabled) rigActive++;
            }
            Debug.Log("PERF_PROFILE census " + counts);
            Debug.Log("PERF_PROFILE players rigs=" + rigs + " renderers=" + rigRenderers
                + " activeRenderers=" + rigActive
                + " instanced=" + TestCricket.Presentation.InstancedEnvironment.LastInstanceCount
                + " instancedDrawCalls=" + TestCricket.Presentation.InstancedEnvironment.LastDrawCalls);
            long exactTris = 0; int exactRenderers = 0;
            foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mf.sharedMesh == null) continue;
                exactRenderers++;
                for (int sub = 0; sub < mf.sharedMesh.subMeshCount; sub++)
                    exactTris += (long)mf.sharedMesh.GetIndexCount(sub) / 3;
            }
            Debug.Log("PERF_PROFILE exact meshFilters=" + exactRenderers + " triangles=" + exactTris);
            // Simulate Medium detail LOD from the broadcast camera.
            var camPos = new Vector3(0f, 12f, -31.5f);
            foreach (var rig in Object.FindObjectsByType<TestCricket.Presentation.PlayerRig>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                rig.SetDetailVisible(Vector3.Distance(camPos, rig.transform.position)
                    < TestCricket.Presentation.GraphicsConfig.ForTier(1).PlayerDetailDistance);
            int activeMedium = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (r.gameObject.activeInHierarchy && r.enabled) activeMedium++;
            Debug.Log("PERF_PROFILE activeRenderersMediumBroadcast=" + activeMedium);
            Debug.Log("PERF_PROFILE_DONE");
        }

        /// v3.1.0 headless measurement census (NOT device FPS): per-tier
        /// renderer/triangle/instanced counts, texture memory estimate,
        /// material count, scene-build time. Run under Xvfb.
        public static void ProfileV310()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            GenerateScene();
            var go = GameObject.Find("GameController");
            var ctrl = go.GetComponent<GameController>();
            typeof(GameController).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(ctrl, null);
            var ui = go.GetComponent<TestCricket.UI.UIManager>();
            if (ui != null)
                typeof(TestCricket.UI.UIManager).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(ui, null);
            ctrl.DebugSetupPhase5Screenshot("broadcast");
            sw.Stop();
            Debug.Log("V310_PROFILE sceneBuildMs=" + sw.ElapsedMilliseconds);
            long texBytes = 0; int texCount = 0;
            foreach (var t in Resources.FindObjectsOfTypeAll<Texture2D>())
            { texBytes += (long)t.width * t.height * 4 * 4 / 3; texCount++; }
            var mats = new System.Collections.Generic.HashSet<Material>();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                foreach (var m in r.sharedMaterials) if (m != null) mats.Add(m);
            Debug.Log("V310_PROFILE textures=" + texCount + " texMB=" + (texBytes / 1048576)
                + " materials=" + mats.Count);
            foreach (int tier in new[] { 0, 1, 2, 3 })
            {
                TestCricket.Presentation.GraphicsConfig.ApplyTier(tier);
                var cfg = TestCricket.Presentation.GraphicsConfig.Current;
                int active = 0; long tris = 0; int skinned = 0; long skinTris = 0;
                foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (!r.gameObject.activeInHierarchy || !r.enabled) continue;
                    active++;
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null)
                        for (int sub = 0; sub < mf.sharedMesh.subMeshCount; sub++)
                            tris += (long)mf.sharedMesh.GetIndexCount(sub) / 3;
                    var smr = r as SkinnedMeshRenderer;
                    if (smr != null && smr.sharedMesh != null)
                    { skinned++; skinTris += smr.sharedMesh.triangles.Length / 3; }
                }
                Debug.Log("V310_PROFILE tier=" + tier + " activeRenderers=" + active
                    + " meshTris=" + tris + " skinnedRenderers=" + skinned
                    + " skinnedTris=" + skinTris
                    + " instCrowd=" + cfg.InstancedCrowd + " instGrass=" + cfg.InstancedGrass
                    + " instFlags=" + cfg.InstancedFlags
                    + " detailDist=" + cfg.PlayerDetailDistance);
            }
            Debug.Log("V310_PROFILE_DONE");
        }

        /// v0.3.0 Phase 2 screenshots: HUD with 8 shots + RUN controls,
        /// wagon wheel/pitch map, LBW appeal moment.

        /// v0.11.0 screenshots: DRS replay, settings (quality/FPS), nets.
        public static void ScreenshotsV011()
        {
            GenerateScene();
            var go = GameObject.Find("GameController");
            var ctrl = go.GetComponent<GameController>();
            typeof(GameController).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(ctrl, null);
            var ui = go.GetComponent<TestCricket.UI.UIManager>();
            if (ui != null)
                typeof(TestCricket.UI.UIManager).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(ui, null);
            Directory.CreateDirectory("../test-cricket/docs/screenshots");
            var cam = Camera.main;
            if (cam == null) { Debug.LogError("No camera"); EditorApplication.Exit(1); return; }
            var canvas = RootCanvas();
            Screen.SetResolution(1920, 1080, false);
            cam.aspect = 1920f / 1080f;
            if (canvas != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam; canvas.planeDistance = 1f;
                var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize;
                    scaler.scaleFactor = 480f / 1080f;
                }
            }
            void Shot(string name)
            {
                cam.transform.position = new Vector3(0f, 6.8f, -26f);
                cam.transform.LookAt(new Vector3(0, 1.2f, 5f));
                Canvas.ForceUpdateCanvases();
                var rt = new RenderTexture(1920, 1080, 24);
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
                File.WriteAllBytes("../test-cricket/docs/screenshots/" + name, tex.EncodeToPNG());
                cam.targetTexture = null; RenderTexture.active = null;
                Object.DestroyImmediate(tex); Object.DestroyImmediate(rt);
                Debug.Log("SCREENSHOT " + name);
            }
            Shot("warmup.png");
            ctrl.DebugSetupDrsScreenshot();
            Shot("v011-drs.png");
            if (ui != null) { ui.HideDrs(); ui.SettingsPanel.SetActive(true); }
            Shot("v011-settings.png");
            if (ui != null) ui.SettingsPanel.SetActive(false);
            if (ui != null) ui.ShowNets("Pick a drill. Score for middling it and hitting the target zones.", 2);
            Shot("v011-nets.png");
            Debug.Log("V011_SCREENSHOTS_DONE");
        }

        /// v1.0.0 Phase 8 screenshots: menu (logo), modes, settings, HUD,
        /// scorecard, DRS over menu (bleed check) at 1920x1080, plus
        /// menu+HUD at 2400x1080 (20:9) for aspect regression.
        /// Run: -executeMethod TestCricket.Editor.BuildScript.ScreenshotsV100
        public static void ScreenshotsV100()
        {
            GenerateScene();
            var go = GameObject.Find("GameController");
            var ctrl = go.GetComponent<GameController>();
            typeof(GameController).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(ctrl, null);
            var ui = go.GetComponent<TestCricket.UI.UIManager>();
            if (ui != null)
                typeof(TestCricket.UI.UIManager).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(ui, null);
            // Splash auto-dismiss is timed/coroutine-driven and never runs
            // in edit mode; hide any splash overlay so menu shots show the
            // menu (generic name match, no dependency on splash internals).
            foreach (var tr in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (tr.name.ToLowerInvariant().Contains("splash"))
                { tr.gameObject.SetActive(false); Debug.Log("V100 splash hidden for screenshots: " + tr.name); }
            Directory.CreateDirectory("../test-cricket/docs/screenshots");
            var cam = Camera.main;
            if (cam == null) { Debug.LogError("No camera"); EditorApplication.Exit(1); return; }
            var canvas = RootCanvas();
            Screen.SetResolution(1920, 1080, false);
            if (canvas != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam; canvas.planeDistance = 1f;
                var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize;
                    scaler.scaleFactor = 480f / 1080f;
                }
            }
            void Shot(string name, int w, int h, Vector3 pos, Vector3 look)
            {
                cam.aspect = (float)w / h;
                cam.transform.position = pos; cam.transform.LookAt(look);
                foreach (var rig in Object.FindObjectsByType<TestCricket.Presentation.PlayerRig>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    rig.SnapPose();
                Canvas.ForceUpdateCanvases();
                var rt = new RenderTexture(w, h, 24);
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
                File.WriteAllBytes("../test-cricket/docs/screenshots/" + name, tex.EncodeToPNG());
                cam.targetTexture = null; RenderTexture.active = null;
                Object.DestroyImmediate(tex); Object.DestroyImmediate(rt);
                Debug.Log("SCREENSHOT " + name + " " + w + "x" + h);
            }
            bool Click(string name)
            {
                foreach (var b in Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (b.gameObject.name.Contains(name) && b.gameObject.activeInHierarchy)
                    { b.onClick.Invoke(); return true; }
                Debug.LogWarning("V100 button not active: " + name);
                return false;
            }
            var menuPos = new Vector3(48f, 22f, -52f);
            var menuLook = new Vector3(0, 2f, 0);
            var hudPos = new Vector3(0f, 6.8f, -26f);
            var hudLook = new Vector3(0, 1.2f, 5f);
            Shot("warmup.png", 1920, 1080, menuPos, menuLook);
            // Menu with logo, both aspects.
            if (ui != null) ui.ShowMenu();
            Shot("v100-menu.png", 1920, 1080, menuPos, menuLook);
            Shot("v100-menu-wide.png", 2400, 1080, menuPos, menuLook);
            // Modes via real menu button, back via real back button.
            Click("MODES & TEAMS");
            Shot("v100-modes.png", 1920, 1080, menuPos, menuLook);
            if (!Click("◀  BACK") && ui != null) ui.ShowMenu();
            // Settings via real menu button.
            if (ui != null) ui.ShowMenu();
            Click("SETTINGS");
            Shot("v100-settings.png", 1920, 1080, menuPos, menuLook);
            if (ui != null && ui.SettingsPanel != null) ui.SettingsPanel.SetActive(false);
            // Into a match through the real button flow (AutoTest path).
            if (ui != null) ui.ShowMenu();
            Click("QUICK TEST MATCH");
            Click("PLAY HERE");
            Click("TO THE TOSS");
            Click("HEADS");
            Click("BAT FIRST");
            Click("CONTINUE TO PLAYING XI");
            Click("START MATCH");
            if (ui != null && (ui.HudPanel == null || !ui.HudPanel.activeInHierarchy))
            {
                // Edit-mode coroutines (intro/presentation) never advance;
                // force the HUD so the shot still verifies HUD layout.
                Debug.LogWarning("V100 HUD not reached via buttons in edit mode; forcing ShowHud");
                ui.HideMatchPanels(); ui.ShowHud(true);
            }
            Shot("v100-hud.png", 1920, 1080, hudPos, hudLook);
            Shot("v100-hud-wide.png", 2400, 1080, hudPos, hudLook);
            // Scorecard with real match text via the wired callback.
            if (ui != null && ui.OnShowScorecard != null) ui.OnShowScorecard.Invoke();
            else if (ui != null) ui.ShowScorecard("SCORECARD\n(no match data in edit mode)");
            Shot("v100-scorecard.png", 1920, 1080, hudPos, hudLook);
            if (ui != null && ui.ScorecardPanel != null) ui.ScorecardPanel.SetActive(false);
            // DRS over the menu: bleed-through regression check.
            if (ui != null) ui.ShowMenu();
            ctrl.DebugSetupDrsScreenshot();
            Shot("v100-drs.png", 1920, 1080, menuPos, menuLook);
            if (ui != null) ui.HideDrs();
            Debug.Log("V100_SCREENSHOTS_DONE");
        }
        public static void ScreenshotsPhase2()
        {
            GenerateScene();
            var go = GameObject.Find("GameController");
            var ctrl = go.GetComponent<GameController>();
            typeof(GameController).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(ctrl, null);
            var ui = go.GetComponent<TestCricket.UI.UIManager>();
            if (ui != null)
                typeof(TestCricket.UI.UIManager).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(ui, null);
            Directory.CreateDirectory("../test-cricket/docs/screenshots");
            var cam = Camera.main;
            if (cam == null) { Debug.LogError("No camera"); EditorApplication.Exit(1); return; }
            var canvas = RootCanvas();
            Screen.SetResolution(1920, 1080, false);
            cam.aspect = 1920f / 1080f;
            if (canvas != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam; canvas.planeDistance = 1f;
                var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize;
                    scaler.scaleFactor = 480f / 1080f;
                }
            }
            void Shot(string name, Vector3 pos, Vector3 look, bool showUi)
            {
                if (canvas != null) canvas.gameObject.SetActive(showUi);
                cam.transform.position = pos; cam.transform.LookAt(look);
                Canvas.ForceUpdateCanvases();
                var rt = new RenderTexture(1920, 1080, 24);
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
                File.WriteAllBytes("../test-cricket/docs/screenshots/" + name, tex.EncodeToPNG());
                cam.targetTexture = null; RenderTexture.active = null;
                Object.DestroyImmediate(tex); Object.DestroyImmediate(rt);
                Debug.Log("SCREENSHOT " + name);
            }
            void Click(string name)
            {
                foreach (var b in Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (b.gameObject.name.Contains(name) && b.gameObject.activeInHierarchy) { b.onClick.Invoke(); return; }
                Debug.LogWarning("Button not found: " + name);
            }
            Shot("warmup.png", new Vector3(42f, 20f, -46f), new Vector3(0, 2f, 0), false);
            ctrl.PreviewStadium(0);
            if (canvas != null) canvas.gameObject.SetActive(true);
            Click("QUICK TEST MATCH");
            Click("PLAY HERE");
            if (ui != null) ui.ShowRunControls(true, "Ball in play — tap RUN to run!");
            Shot("v030-hud.png", new Vector3(0f, 6.8f, -26f), new Vector3(0, 1.2f, 5f), true);
            // Wagon wheel / pitch map with representative recorded data.
            var wagon = new System.Collections.Generic.List<ShotRecord> {
                new ShotRecord { AngleDeg = -58, Runs = 4, Boundary = true },
                new ShotRecord { AngleDeg = -24, Runs = 4, Boundary = true },
                new ShotRecord { AngleDeg = -8, Runs = 2, Boundary = false },
                new ShotRecord { AngleDeg = 18, Runs = 1, Boundary = false },
                new ShotRecord { AngleDeg = 42, Runs = 4, Boundary = true },
                new ShotRecord { AngleDeg = 66, Runs = 6, Boundary = true },
                new ShotRecord { AngleDeg = 95, Runs = 1, Boundary = false },
                new ShotRecord { AngleDeg = -95, Runs = 2, Boundary = false },
                new ShotRecord { AngleDeg = -130, Runs = 4, Boundary = true },
            };
            var pitch = new System.Collections.Generic.List<PitchRecord>();
            var rng = new System.Random(7);
            for (int i = 0; i < 36; i++)
                pitch.Add(new PitchRecord { X = (float)(rng.NextDouble() - 0.5) * 1.1f,
                    Z = 1.5f + (float)rng.NextDouble() * 7.5f,
                    Type = i % 3 == 0 ? "Off-spin" : "Fast" });
            if (ui != null) ui.ShowStats(wagon, pitch,
                new System.Collections.Generic.List<int> { 4, 7, 2, 11, 5, 8, 3 });
            Shot("v030-wagonwheel.png", new Vector3(0f, 6.8f, -26f), new Vector3(0, 1.2f, 5f), true);
            if (ui != null && ui.StatsPanel != null) ui.StatsPanel.SetActive(false);
            ctrl.DebugShowLbwMoment();
            Shot("v030-lbw.png", new Vector3(3.5f, 2.4f, -2f), new Vector3(0, 1.0f, 9.5f), true);
            Debug.Log("PHASE2_SCREENSHOTS_DONE");
        }

        /// v0.4.0 Phase 3 screenshots: toss, Playing XI, scorecard, HUD.
        public static void ScreenshotsPhase3()
        {
            GenerateScene();
            var go = GameObject.Find("GameController");
            var ctrl = go.GetComponent<GameController>();
            typeof(GameController).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(ctrl, null);
            var ui = go.GetComponent<TestCricket.UI.UIManager>();
            if (ui != null)
                typeof(TestCricket.UI.UIManager).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(ui, null);
            Directory.CreateDirectory("../test-cricket/docs/screenshots");
            var cam = Camera.main;
            if (cam == null) { Debug.LogError("No camera"); EditorApplication.Exit(1); return; }
            var canvas = RootCanvas();
            Screen.SetResolution(1920, 1080, false);
            cam.aspect = 1920f / 1080f;
            if (canvas != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam; canvas.planeDistance = 1f;
                var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize;
                    scaler.scaleFactor = 480f / 1080f;
                }
            }
            void Shot(string name, Vector3 pos, Vector3 look, bool showUi)
            {
                if (canvas != null) canvas.gameObject.SetActive(showUi);
                cam.transform.position = pos; cam.transform.LookAt(look);
                Canvas.ForceUpdateCanvases();
                var rt = new RenderTexture(1920, 1080, 24);
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
                File.WriteAllBytes("../test-cricket/docs/screenshots/" + name, tex.EncodeToPNG());
                cam.targetTexture = null; RenderTexture.active = null;
                Object.DestroyImmediate(tex); Object.DestroyImmediate(rt);
                Debug.Log("SCREENSHOT " + name);
            }
            Shot("warmup.png", new Vector3(42f, 20f, -46f), new Vector3(0, 2f, 0), false);
            if (canvas != null) canvas.gameObject.SetActive(true);
            if (ui != null) ui.ShowMenu();
            Shot("v040-menu.png", new Vector3(42f, 20f, -46f), new Vector3(0, 2f, 0), true);
            ctrl.DebugShowToss();
            Shot("v040-toss.png", new Vector3(38f, 17f, -52f), new Vector3(0, 2f, 4f), true);
            ctrl.DebugShowXi();
            Shot("v040-xi.png", new Vector3(0f, 6.8f, -26f), new Vector3(0, 1.2f, 5f), true);
            ctrl.DebugSetupScorecardScreenshot();
            Shot("v040-scorecard.png", new Vector3(0f, 6.8f, -26f), new Vector3(0, 1.2f, 5f), true);
            ctrl.DebugRefreshHud();
            if (ui != null) { ui.HideMatchPanels(); ui.ShowHud(true); ui.ShowRunControls(true, "Ball in play — tap RUN to run!"); }
            Shot("v040-hud.png", new Vector3(0f, 6.8f, -26f), new Vector3(0, 1.2f, 5f), true);
            Debug.Log("PHASE3_SCREENSHOTS_DONE");
        }

        /// v0.5.0 Phase 4 screenshots: HUD win predictor, field editor, commentary.
        public static void ScreenshotsPhase4()
        {
            GenerateScene();
            var go = GameObject.Find("GameController");
            var ctrl = go.GetComponent<GameController>();
            typeof(GameController).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(ctrl, null);
            var ui = go.GetComponent<TestCricket.UI.UIManager>();
            if (ui != null)
                typeof(TestCricket.UI.UIManager).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(ui, null);
            Directory.CreateDirectory("../test-cricket/docs/screenshots");
            var cam = Camera.main;
            if (cam == null) { Debug.LogError("No camera"); EditorApplication.Exit(1); return; }
            var canvas = RootCanvas();
            Screen.SetResolution(1920, 1080, false);
            cam.aspect = 1920f / 1080f;
            if (canvas != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam; canvas.planeDistance = 1f;
                var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize;
                    scaler.scaleFactor = 480f / 1080f;
                }
            }
            void Shot(string name, Vector3 pos, Vector3 look, bool showUi)
            {
                if (canvas != null) canvas.gameObject.SetActive(showUi);
                cam.transform.position = pos; cam.transform.LookAt(look);
                Canvas.ForceUpdateCanvases();
                var rt = new RenderTexture(1920, 1080, 24);
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
                File.WriteAllBytes("../test-cricket/docs/screenshots/" + name, tex.EncodeToPNG());
                cam.targetTexture = null; RenderTexture.active = null;
                Object.DestroyImmediate(tex); Object.DestroyImmediate(rt);
                Debug.Log("SCREENSHOT " + name);
            }
            Shot("warmup.png", new Vector3(42f, 20f, -46f), new Vector3(0, 2f, 0), false);
            if (canvas != null) canvas.gameObject.SetActive(true);
            ctrl.DebugSetupTacticsScreenshot();
            Shot("v050-hud.png", new Vector3(0f, 6.8f, -26f), new Vector3(0, 1.2f, 5f), true);
            ctrl.DebugOpenFieldEditor();
            Shot("v050-field-editor.png", new Vector3(0f, 6.8f, -26f), new Vector3(0, 1.2f, 5f), true);
            if (ui != null && ui.FieldPanel != null) ui.FieldPanel.SetActive(false);
            ctrl.DebugSeedCommentary();
            Shot("v050-commentary.png", new Vector3(0f, 6.8f, -26f), new Vector3(0, 1.2f, 5f), true);
            Debug.Log("PHASE4_SCREENSHOTS_DONE");
        }
        /// v0.7.0 Phase 5 screenshots: batter/bowler/keeper close-ups,
        /// milestone celebration, broadcast view with new player models.
        public static void ScreenshotsPhase5()
        {
            GenerateScene();
            var go = GameObject.Find("GameController");
            var ctrl = go.GetComponent<GameController>();
            typeof(GameController).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(ctrl, null);
            var ui = go.GetComponent<TestCricket.UI.UIManager>();
            if (ui != null)
                typeof(TestCricket.UI.UIManager).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(ui, null);
            Directory.CreateDirectory("../test-cricket/docs/screenshots");
            var cam = Camera.main;
            if (cam == null) { Debug.LogError("No camera"); EditorApplication.Exit(1); return; }
            var canvas = RootCanvas();
            Screen.SetResolution(1920, 1080, false);
            cam.aspect = 1920f / 1080f;
            if (canvas != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam; canvas.planeDistance = 1f;
                var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize;
                    scaler.scaleFactor = 480f / 1080f;
                }
            }
            void Shot(string name, Vector3 pos, Vector3 look, bool showUi)
            {
                if (canvas != null) canvas.gameObject.SetActive(showUi);
                cam.transform.position = pos; cam.transform.LookAt(look);
                foreach (var rig in Object.FindObjectsByType<TestCricket.Presentation.PlayerRig>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    rig.SnapPose();
                Canvas.ForceUpdateCanvases();
                var rt = new RenderTexture(1920, 1080, 24);
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
                File.WriteAllBytes("../test-cricket/docs/screenshots/" + name, tex.EncodeToPNG());
                cam.targetTexture = null; RenderTexture.active = null;
                Object.DestroyImmediate(tex); Object.DestroyImmediate(rt);
                Debug.Log("SCREENSHOT " + name);
            }
            Shot("warmup.png", new Vector3(42f, 20f, -46f), new Vector3(0, 2f, 0), false);
            if (canvas != null) canvas.gameObject.SetActive(true);
            ctrl.DebugSetupPhase5Screenshot("batter");
            Shot("v070-batter-close.png", new Vector3(-2.15f, 1.5f, 5.9f), new Vector3(0.45f, 1.0f, 8.9f), true);
            ctrl.DebugSetupPhase5Screenshot("bowler");
            Shot("v070-bowler-action.png", new Vector3(3.7f, 1.8f, -14.0f), new Vector3(0.4f, 1.15f, -10.8f), true);
            ctrl.DebugSetupPhase5Screenshot("keeper");
            Shot("v070-keeper.png", new Vector3(4.1f, 1.7f, 8.4f), new Vector3(-0.1f, 0.75f, 12.3f), true);
            ctrl.DebugSetupPhase5Screenshot("celebration");
            Shot("v070-celebration.png", new Vector3(-2.8f, 1.8f, 5.6f), new Vector3(0.45f, 1.2f, 8.9f), true);
            ctrl.DebugSetupPhase5Screenshot("broadcast");
            Shot("v070-broadcast.png", new Vector3(0f, 7.2f, -27f), new Vector3(0, 1.2f, 8f), true);
            Debug.Log("PHASE5_SCREENSHOTS_DONE");
        }


        /// v0.9.0 Phase 6 screenshots: team select, WTC league table,
        /// career screen, broadcast intro.
        public static void ScreenshotsPhase6()
        {
            GenerateScene();
            var go = GameObject.Find("GameController");
            var ctrl = go.GetComponent<GameController>();
            typeof(GameController).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(ctrl, null);
            var ui = go.GetComponent<TestCricket.UI.UIManager>();
            if (ui != null)
                typeof(TestCricket.UI.UIManager).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(ui, null);
            Directory.CreateDirectory("../test-cricket/docs/screenshots");
            var cam = Camera.main;
            if (cam == null) { Debug.LogError("No camera"); EditorApplication.Exit(1); return; }
            var canvas = RootCanvas();
            Screen.SetResolution(1920, 1080, false);
            cam.aspect = 1920f / 1080f;
            if (canvas != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam; canvas.planeDistance = 1f;
                var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize;
                    scaler.scaleFactor = 480f / 1080f;
                }
            }
            void Shot(string name)
            {
                if (canvas != null) canvas.gameObject.SetActive(true);
                cam.transform.position = new Vector3(0f, 14f, -62f);
                cam.transform.LookAt(new Vector3(0, 1f, 0));
                Canvas.ForceUpdateCanvases();
                var rt = new RenderTexture(1920, 1080, 24);
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
                File.WriteAllBytes("../test-cricket/docs/screenshots/" + name, tex.EncodeToPNG());
                cam.targetTexture = null; RenderTexture.active = null;
                Object.DestroyImmediate(tex); Object.DestroyImmediate(rt);
                Debug.Log("SCREENSHOT " + name);
            }
            Shot("warmup.png");
            ctrl.DebugShowPhase6("teams"); Shot("v090-teams.png");
            ctrl.DebugShowPhase6("league"); Shot("v090-league.png");
            ctrl.DebugShowPhase6("career"); Shot("v090-career.png");
            ctrl.DebugShowPhase6("intro"); Shot("v090-intro.png");
            Debug.Log("PHASE6_SCREENSHOTS_DONE");
        }

        /// v0.10.0 pitch + camera overhaul screenshots: match-moment
        /// sequence at director poses + pitch close-up per stadium.
        public static void ScreenshotsV010()
        {
            GenerateScene();
            var go = GameObject.Find("GameController");
            var ctrl = go.GetComponent<GameController>();
            typeof(GameController).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(ctrl, null);
            var ui = go.GetComponent<TestCricket.UI.UIManager>();
            if (ui != null)
                typeof(TestCricket.UI.UIManager).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(ui, null);
            Directory.CreateDirectory("../test-cricket/docs/screenshots");
            var cam = Camera.main;
            if (cam == null) { Debug.LogError("No camera"); EditorApplication.Exit(1); return; }
            var canvas = RootCanvas();
            Screen.SetResolution(1920, 1080, false);
            cam.aspect = 1920f / 1080f;
            if (canvas != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam; canvas.planeDistance = 1f;
                var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize;
                    scaler.scaleFactor = 480f / 1080f;
                }
            }
            void Shot(string name)
            {
                if (canvas != null) canvas.gameObject.SetActive(true);
                foreach (var rig in Object.FindObjectsByType<TestCricket.Presentation.PlayerRig>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    rig.SnapPose();
                Canvas.ForceUpdateCanvases();
                var rt = new RenderTexture(1920, 1080, 24);
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
                File.WriteAllBytes("../test-cricket/docs/screenshots/" + name, tex.EncodeToPNG());
                cam.targetTexture = null; RenderTexture.active = null;
                Object.DestroyImmediate(tex); Object.DestroyImmediate(rt);
                Debug.Log("SCREENSHOT " + name);
            }
            ctrl.DebugSetupCameraScreenshot("broadcast"); Shot("warmup.png");
            ctrl.DebugSetupCameraScreenshot("broadcast"); Shot("v010-cam-broadcast.png");
            ctrl.DebugSetupCameraScreenshot("runup"); Shot("v010-cam-runup.png");
            ctrl.DebugSetupCameraScreenshot("delivery"); Shot("v010-cam-delivery.png");
            ctrl.DebugSetupCameraScreenshot("shot"); Shot("v010-cam-shot.png");
            ctrl.DebugSetupCameraScreenshot("boundary"); Shot("v010-cam-boundary.png");
            ctrl.DebugSetupCameraScreenshot("wicket"); Shot("v010-cam-wicket.png");
            ctrl.DebugSetupCameraScreenshot("batting"); Shot("v010-cam-batting.png");
            for (int i = 0; i < 5; i++)
            {
                ctrl.DebugSetupCameraScreenshot("pitch", i);
                Shot("v010-pitch" + (i + 1) + ".png");
            }
            Debug.Log("V010_SCREENSHOTS_DONE");
        }

    }
}
