using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TestCricket.Core
{
    /// Headless visual verification: run player with -tc-autotest [-tc-outdir <dir>].
    /// Screenshots menu -> HUD -> live delivery, simulates aim+shot, logs TC_AUTOTEST lines, quits.
    public static class AutoTest
    {
        public static bool Requested
        {
            get
            {
                foreach (var a in System.Environment.GetCommandLineArgs())
                    if (a == "-tc-autotest") return true;
                return false;
            }
        }
        static string OutDir
        {
            get
            {
                var args = System.Environment.GetCommandLineArgs();
                for (int i = 0; i + 1 < args.Length; i++)
                    if (args[i] == "-tc-outdir") return args[i + 1];
                return Application.persistentDataPath;
            }
        }
        public static IEnumerator Run(GameController gc)
        {
            string dir = OutDir;
            try { Directory.CreateDirectory(dir); } catch { }
            // v1.0.0 splash (~1.6s auto-dismiss) sits over the menu at
            // launch: wait it out, then poll for the menu button to be
            // active in hierarchy before diagnosing/shooting the menu.
            yield return new WaitForSeconds(2.5f);
            float splashWait = 0f;
            while (splashWait < 3f)
            {
                var qb = FindButton("QUICK TEST MATCH");
                if (qb != null && qb.gameObject.activeInHierarchy) break;
                splashWait += 0.25f;
                yield return new WaitForSeconds(0.25f);
            }
            Debug.Log("TC_AUTOTEST splashDismissed waitExtra=" + splashWait.ToString("0.00"));
            Diagnose("menu");
            yield return Shot(dir, "autotest-menu.png");
            // v0.8.0: stadium tour, if its button lives on the menu. Exiting
            // the tour returns to the menu, so match flow below is unaffected.
            yield return TryStadiumTour(dir, "menu");


            // v0.11.0: settings quality/FPS + practice nets through real buttons.
            gc.DrsAutoReview = true;
            var setBtn = FindButton("SETTINGS");
            Debug.Log("TC_AUTOTEST settingsButton=" + (setBtn != null && setBtn.gameObject.activeInHierarchy));
            if (setBtn != null && setBtn.gameObject.activeInHierarchy)
            {
                setBtn.onClick.Invoke(); yield return new WaitForSeconds(0.6f);
                yield return Shot(dir, "autotest-settings.png");
                foreach (var qn in new[] { "LOW", "ULTRA", "HIGH" })
                {
                    var qb = FindButton(qn);
                    if (qb != null && qb.gameObject.activeInHierarchy) qb.onClick.Invoke();
                    yield return new WaitForSeconds(0.4f);
                    Debug.Log("TC_AUTOTEST quality " + qn + " " + gc.QualitySummary);
                }
                var fpsB = FindButton("FPS COUNTER: OFF");
                if (fpsB != null && fpsB.gameObject.activeInHierarchy) fpsB.onClick.Invoke();
                yield return new WaitForSeconds(0.3f);
                var capB = FindButton("FRAME CAP: 60 FPS");
                if (capB != null && capB.gameObject.activeInHierarchy) capB.onClick.Invoke();
                yield return new WaitForSeconds(0.3f);
                Debug.Log("TC_AUTOTEST perf " + gc.QualitySummary);
                var netsBtn = FindButton("PRACTICE NETS");
                Debug.Log("TC_AUTOTEST netsButton=" + (netsBtn != null && netsBtn.gameObject.activeInHierarchy));
                if (netsBtn != null && netsBtn.gameObject.activeInHierarchy)
                {
                    netsBtn.onClick.Invoke(); yield return new WaitForSeconds(0.6f);
                    yield return Shot(dir, "autotest-nets.png");
                    var backN = FindButton("◀  BACK TO MENU");
                    if (backN != null && backN.gameObject.activeInHierarchy) backN.onClick.Invoke();
                    yield return new WaitForSeconds(0.5f);
                }
                else
                {
                    var backS = FindButton("◀  BACK");
                    if (backS != null && backS.gameObject.activeInHierarchy) backS.onClick.Invoke();
                    yield return new WaitForSeconds(0.5f);
                }
            }
            // v0.9.0 Phase 6: modes -> team select -> custom XI -> career -> back.
            var modesBtn = FindButton("MODES & TEAMS");
            Debug.Log("TC_AUTOTEST modesButton=" + (modesBtn != null && modesBtn.gameObject.activeInHierarchy));
            if (modesBtn != null && modesBtn.gameObject.activeInHierarchy)
            {
                modesBtn.onClick.Invoke(); yield return new WaitForSeconds(0.7f);
                Diagnose("modes"); yield return Shot(dir, "autotest-modes.png");
                var ts = FindButton("TEAM SELECT (8 TEAMS)");
                if (ts != null) ts.onClick.Invoke();
                yield return new WaitForSeconds(0.7f);
                Diagnose("team-select"); yield return Shot(dir, "autotest-teams.png");
                var ut = FindButton("USERTEAM_2"); if (ut != null) ut.onClick.Invoke();
                yield return new WaitForSeconds(0.4f);
                var ot = FindButton("OPPTEAM_3"); if (ot != null) ot.onClick.Invoke();
                yield return new WaitForSeconds(0.4f);
                Debug.Log("TC_AUTOTEST phase6 " + gc.Phase6Summary);
                var ct = FindButton("CONFIRM TEAMS  ▶"); if (ct != null) ct.onClick.Invoke();
                yield return new WaitForSeconds(0.7f);
                var xi = FindButton("CUSTOM XI (SQUAD OF 15)");
                if (xi != null) xi.onClick.Invoke();
                yield return new WaitForSeconds(0.7f);
                var auto = FindButton("AUTO XI"); if (auto != null) auto.onClick.Invoke();
                yield return new WaitForSeconds(0.4f);
                var cxi = FindButton("CONFIRM XI  ▶"); if (cxi != null) cxi.onClick.Invoke();
                yield return new WaitForSeconds(0.7f);
                var car = FindButton("CAREER MODE");
                if (car != null) car.onClick.Invoke();
                yield return new WaitForSeconds(0.7f);
                Diagnose("career"); yield return Shot(dir, "autotest-career.png");
                var backBtn = FindButton("◀  BACK");
                if (backBtn != null && backBtn.gameObject.activeInHierarchy) backBtn.onClick.Invoke();
                yield return new WaitForSeconds(0.5f);
                backBtn = FindButton("◀  BACK");
                if (backBtn != null && backBtn.gameObject.activeInHierarchy) backBtn.onClick.Invoke();
                yield return new WaitForSeconds(0.7f);
                Debug.Log("TC_AUTOTEST phase6After " + gc.Phase6Summary);
            }
            // Click QUICK TEST MATCH through the real Button onClick path.
            var btn = FindButton("QUICK TEST MATCH");
            Debug.Log("TC_AUTOTEST quickButton=" + (btn != null));
            if (btn != null) btn.onClick.Invoke();
            yield return new WaitForSeconds(1.0f);
            Diagnose("stadium-select");
            yield return Shot(dir, "autotest-stadium-select.png");
            // Preview every stadium via its real card, then PLAY HERE.
            // v1.2.0: discover cards by name prefix and order by sibling
            // index (= creation/database order) so all 7 grounds are
            // covered whatever their ids are.
            var stadiumCards = new System.Collections.Generic.List<Button>();
            foreach (var b in Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (b.gameObject.name.StartsWith("StadiumCard_")) stadiumCards.Add(b);
            stadiumCards.Sort((a, b) =>
                a.transform.GetSiblingIndex().CompareTo(b.transform.GetSiblingIndex()));
            Debug.Log("TC_AUTOTEST stadiumCards=" + stadiumCards.Count);
            int cardsPreviewed = 0;
            foreach (var card in stadiumCards)
            {
                Debug.Log("TC_AUTOTEST card " + card.gameObject.name
                    + " active=" + card.gameObject.activeInHierarchy);
                card.onClick.Invoke();
                cardsPreviewed++;
                yield return new WaitForSeconds(1.2f);
                Debug.Log("TC_AUTOTEST stadium now=" + gc.CurrentStadiumName);
            }
            Debug.Log("TC_AUTOTEST stadiumCardsPreviewed=" + cardsPreviewed
                + "/" + stadiumCards.Count);
            // v0.8.0: if the tour button lives on stadium-select instead of
            // the menu, run the tour here (after previews, before match start).
            bool tourWasDone = tourDone;
            if (!tourDone) yield return TryStadiumTour(dir, "stadium-select");
            if (!tourDone) Debug.Log("TC_AUTOTEST tour=missing");
            if (!tourWasDone && tourDone)
            {
                // Tour exit may land back on the menu rather than stadium
                // select; restore the select screen so PLAY HERE below is
                // the real active button, not a hidden fallback invoke.
                var playCheck = FindButton("PLAY HERE");
                if (playCheck == null || !playCheck.gameObject.activeInHierarchy)
                {
                    var quickAgain = FindButton("QUICK TEST MATCH");
                    if (quickAgain != null && quickAgain.gameObject.activeInHierarchy)
                    {
                        Debug.Log("TC_AUTOTEST tourExitToMenu=true reopening stadium-select");
                        quickAgain.onClick.Invoke();
                        yield return new WaitForSeconds(1.0f);
                    }
                }
            }
            var play = FindButton("PLAY HERE");
            Debug.Log("TC_AUTOTEST playHere=" + (play != null));
            if (play != null) play.onClick.Invoke();
            yield return new WaitForSeconds(1.0f);
            // v0.9.0 broadcast intro -> TO THE TOSS.
            Diagnose("intro");
            yield return Shot(dir, "autotest-intro.png");
            var toToss = FindButton("TO THE TOSS  ▶");
            Debug.Log("TC_AUTOTEST intro=" + (toToss != null && toToss.gameObject.activeInHierarchy)
                + " " + gc.Phase6Summary);
            if (toToss != null && toToss.gameObject.activeInHierarchy) toToss.onClick.Invoke();
            yield return new WaitForSeconds(0.8f);
            // Phase 3: toss -> (choice | result) -> Playing XI -> start.
            Diagnose("toss");
            yield return Shot(dir, "autotest-toss.png");
            var heads = FindButton("HEADS");
            Debug.Log("TC_AUTOTEST tossHeads=" + (heads != null && heads.gameObject.activeInHierarchy));
            if (heads != null) heads.onClick.Invoke();
            yield return new WaitForSeconds(0.8f);
            var batFirst = FindButton("BAT FIRST");
            var tossCont = FindButton("CONTINUE TO PLAYING XI");
            Debug.Log("TC_AUTOTEST tossChoice=" + (batFirst != null && batFirst.gameObject.activeInHierarchy)
                + " tossResult=" + (tossCont != null && tossCont.gameObject.activeInHierarchy));
            if (batFirst != null && batFirst.gameObject.activeInHierarchy) batFirst.onClick.Invoke();
            yield return new WaitForSeconds(0.8f);
            tossCont = FindButton("CONTINUE TO PLAYING XI");
            if (tossCont != null && tossCont.gameObject.activeInHierarchy) tossCont.onClick.Invoke();
            yield return new WaitForSeconds(0.8f);
            Diagnose("xi");
            yield return Shot(dir, "autotest-xi.png");
            var startMatch = FindButton("START MATCH");
            Debug.Log("TC_AUTOTEST startMatch=" + (startMatch != null && startMatch.gameObject.activeInHierarchy));
            if (startMatch != null) startMatch.onClick.Invoke();
            yield return new WaitForSeconds(1.0f);
            Diagnose("hud");
            yield return Shot(dir, "autotest-hud.png");
            Debug.Log("TC_AUTOTEST matchState " + gc.MatchStateSummary);
            Debug.Log("TC_AUTOTEST presentation " + gc.PresentationSummary);
            // Play deliveries in innings 1 (bat or bowl depending on toss).
            yield return PlayDeliveries(gc, dir, 3, "inn1");
            Debug.Log("TC_AUTOTEST decisions " + gc.DecisionSelfCheck());
            // Save + resume mid-match must preserve state.
            Debug.Log("TC_AUTOTEST saveResume=" + gc.DebugSaveResumeCheck()
                + " state=" + gc.MatchStateSummary);
            yield return new WaitForSeconds(1.0f);
            // Force innings transition: declare/end innings 1, go to innings 2.
            gc.DebugEndInnings();
            yield return new WaitForSeconds(1.0f);
            yield return Shot(dir, "autotest-innings-break.png");
            var nextInn = FindButton("NEXT INNINGS");
            var enforce = FindButton("ENFORCE FOLLOW-ON");
            var batAgain = FindButton("BAT AGAIN");
            var cont = FindButton("CONTINUE");
            Debug.Log("TC_AUTOTEST breakButtons next=" + (nextInn != null && nextInn.gameObject.activeInHierarchy)
                + " enforce=" + (enforce != null && enforce.gameObject.activeInHierarchy));
            if (nextInn != null && nextInn.gameObject.activeInHierarchy) nextInn.onClick.Invoke();
            else if (batAgain != null && batAgain.gameObject.activeInHierarchy) batAgain.onClick.Invoke();
            else if (cont != null && cont.gameObject.activeInHierarchy) cont.onClick.Invoke();
            yield return new WaitForSeconds(1.0f);
            Debug.Log("TC_AUTOTEST afterTransition " + gc.MatchStateSummary);
            // Play deliveries in innings 2 (opposite role).
            yield return PlayDeliveries(gc, dir, 3, "inn2");
            Debug.Log("TC_AUTOTEST finalState " + gc.MatchStateSummary + " score=" + gc.ScoreSummary);
            // Open pause -> wagon wheel/pitch map via real buttons.
            var pause = FindButton("II");
            if (pause != null) pause.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.6f); // pause sets timeScale=0
            var stats = FindButton("WAGON WHEEL");
            Debug.Log("TC_AUTOTEST statsButton=" + (stats != null));
            if (stats != null) stats.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot(dir, "autotest-stats.png");
            Button back = null;
            foreach (var b in Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (b.gameObject.name.Contains("BACK") && b.gameObject.activeInHierarchy) { back = b; break; }
            Debug.Log("TC_AUTOTEST statsBack=" + (back != null));
            if (back != null) back.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.5f);
            var scorecard = FindButton("SCORECARD");
            Debug.Log("TC_AUTOTEST scorecardButton=" + (scorecard != null && scorecard.gameObject.activeInHierarchy));
            if (scorecard != null) scorecard.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot(dir, "autotest-scorecard.png");
            // Phase 4: commentary feed + field editor via real buttons.
            Debug.Log("TC_AUTOTEST tactics " + gc.TacticsSummary);
            var comm = FindButton("COMMENTARY FEED");
            Debug.Log("TC_AUTOTEST commentaryButton=" + (comm != null && comm.gameObject.activeInHierarchy));
            if (comm != null && comm.gameObject.activeInHierarchy) comm.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot(dir, "autotest-commentary.png");
            Button back2 = null;
            foreach (var b in Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (b.gameObject.name.Contains("BACK") && b.gameObject.activeInHierarchy) { back2 = b; break; }
            if (back2 != null) back2.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.4f);
            var fieldEd = FindButton("FIELD EDITOR");
            Debug.Log("TC_AUTOTEST fieldEditorButton=" + (fieldEd != null && fieldEd.gameObject.activeInHierarchy));
            if (fieldEd != null && fieldEd.gameObject.activeInHierarchy) fieldEd.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot(dir, "autotest-field-editor.png");
            var spinTrap = FindButton("SPIN TRAP");
            if (spinTrap != null && spinTrap.gameObject.activeInHierarchy) spinTrap.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.4f);
            Debug.Log("TC_AUTOTEST tacticsAfterField " + gc.TacticsSummary);
            var doneBtn = FindButton("DONE");
            if (doneBtn != null && doneBtn.gameObject.activeInHierarchy) doneBtn.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.4f);
            // v0.6.0: cycle all camera modes through the real setting path.
            foreach (var camName in new[] { "BEHIND BOWLER", "SIDE ON", "BROADCAST" })
            {
                var camBtn = FindButton(camName);
                Debug.Log("TC_AUTOTEST cameraButton " + camName + "=" + (camBtn != null));
                if (camBtn != null) camBtn.onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.4f);
                Debug.Log("TC_AUTOTEST cameraMode=" + gc.CameraMode);
            }
            // v0.10.0: camera height/zoom slider path + framing log.
            gc.SetCameraZoom(0.85f);
            yield return new WaitForSecondsRealtime(0.5f);
            Debug.Log("TC_AUTOTEST camZoom=" + gc.CameraZoom01.ToString("0.00")
                + " camPos=" + Camera.main.transform.position
                + " fov=" + Camera.main.fieldOfView.ToString("0.0"));
            gc.SetCameraZoom(0.5f);
            gc.DebugShowCelebrationMoment();
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shot(dir, "autotest-celebration.png");
            gc.CamEstablishingShot(); gc.CamCelebrationShot();
            yield return new WaitForSecondsRealtime(0.5f);

            // v0.11.0 DRS staging + summaries (live DRS flow auto-reviews).
            gc.DebugSetupDrsScreenshot();
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot(dir, "autotest-drs.png");
            Debug.Log("TC_AUTOTEST drs " + gc.DrsSummary + " " + gc.QualitySummary + " " + gc.NetsSummary);
            // v1.0.0 Phase 8 soak: fast-forward the live match through the
            // remaining innings to the result card, then back to the menu.
            yield return SoakToResult(gc, dir);
            Debug.Log("TC_AUTOTEST v100 summary soakResult=" + soakResultText
                + " quality=" + gc.QualitySummary
                + " state=" + gc.MatchStateSummary);
            Debug.Log("TC_AUTOTEST done stadium=" + gc.CurrentStadiumName + " score=" + gc.ScoreSummary);
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }

        static string soakResultText = "not-run";
        /// v1.0.0 soak: from wherever the flow above left the match
        /// (innings 2, paused, DRS staged), resume, then loop
        /// DebugEndInnings + real break-button clicks until the result
        /// card (PLAY AGAIN / NEXT FIXTURE) appears, max 8 iterations.
        /// BAT AGAIN is preferred over ENFORCE FOLLOW-ON so the soak
        /// always exercises the 4th-innings path. Ends back on the menu.
        /// Realtime waits throughout: pause leaves timeScale=0 until the
        /// RESUME click, and break cards must not depend on game time.
        static IEnumerator SoakToResult(GameController gc, string dir)
        {
            var resume = FindActiveButton("RESUME");
            Debug.Log("TC_AUTOTEST soakResume=" + (resume != null));
            if (resume != null) resume.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.5f);
            bool resultReached = false;
            for (int iter = 0; iter < 8 && !resultReached; iter++)
            {
                if (FindActiveButton("PLAY AGAIN") != null
                    || FindActiveButton("NEXT FIXTURE") != null)
                { resultReached = true; break; }
                gc.DebugEndInnings();
                yield return new WaitForSecondsRealtime(0.8f);
                if (iter == 0) yield return Shot(dir, "autotest-soak-break.png");
                if (FindActiveButton("PLAY AGAIN") != null
                    || FindActiveButton("NEXT FIXTURE") != null)
                { resultReached = true; break; }
                Button next = null; string clicked = "none";
                foreach (var label in new[] { "NEXT INNINGS", "BAT AGAIN", "CONTINUE", "ENFORCE FOLLOW-ON" })
                {
                    next = FindActiveButton(label);
                    if (next != null) { clicked = label; break; }
                }
                Debug.Log("TC_AUTOTEST soak iter=" + iter + " clicked=" + clicked
                    + " state=" + gc.MatchStateSummary);
                if (next == null) break;
                next.onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.8f);
            }
            soakResultText = resultReached
                ? "reached " + gc.MatchStateSummary + " score=" + gc.ScoreSummary
                : "NOT-REACHED " + gc.MatchStateSummary + " score=" + gc.ScoreSummary;
            Debug.Log("TC_AUTOTEST soakResult=" + soakResultText);
            if (resultReached) yield return Shot(dir, "autotest-result.png");
            // Back to the menu through the result card's real button
            // (exact Btn_MAIN MENU, not pause's MAIN MENU (saved)).
            var menuBtn = FindActiveButton("MAIN MENU");
            Debug.Log("TC_AUTOTEST soakMenuButton=" + (menuBtn != null));
            if (menuBtn != null) menuBtn.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.8f);
            var quick = FindButton("QUICK TEST MATCH");
            Debug.Log("TC_AUTOTEST soakMenuReturned="
                + (quick != null && quick.gameObject.activeInHierarchy));
            yield return Shot(dir, "autotest-menu-return.png");
        }
        /// Active-in-hierarchy button lookup for the soak: exact
        /// Btn_<label> first, then name-contains, never a hidden copy
        /// (unlike FindButton's fallback, which break/result detection
        /// must not trip over).
        static Button FindActiveButton(string label)
        {
            Button contains = null;
            foreach (var b in Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!b.gameObject.activeInHierarchy) continue;
                if (b.gameObject.name == "Btn_" + label) return b;
                if (contains == null && b.gameObject.name.Contains(label)) contains = b;
            }
            return contains;
        }
        static bool tourDone;
        /// v0.8.0 stadium tour: STADIUM TOUR -> wait -> NEXT STOP -> wait ->
        /// EXIT TOUR, all through real Button onClick paths. Only clicks
        /// buttons active in hierarchy, so a hidden menu/select copy is never
        /// invoked from the wrong screen. Sets tourDone and logs tour=ok on
        /// success; logs tourButton missing and leaves tourDone false if the
        /// button is not on this screen (caller retries / logs tour=missing).
        static IEnumerator TryStadiumTour(string dir, string stage)
        {
            var tour = FindButton("STADIUM TOUR");
            bool tourActive = tour != null && tour.gameObject.activeInHierarchy;
            Debug.Log("TC_AUTOTEST tourButton stage=" + stage + "=" + tourActive);
            if (!tourActive) yield break;
            tour.onClick.Invoke();
            yield return new WaitForSeconds(2.5f);
            yield return Shot(dir, "autotest-tour.png");
            var next = FindButton("NEXT STOP");
            bool nextActive = next != null && next.gameObject.activeInHierarchy;
            Debug.Log("TC_AUTOTEST tourNextStop=" + nextActive);
            if (nextActive) next.onClick.Invoke();
            yield return new WaitForSeconds(1.0f);
            yield return Shot(dir, "autotest-tour-next.png");
            var exit = FindButton("EXIT TOUR");
            bool exitActive = exit != null && exit.gameObject.activeInHierarchy;
            Debug.Log("TC_AUTOTEST tourExit=" + exitActive);
            if (exitActive) exit.onClick.Invoke();
            yield return new WaitForSeconds(0.8f);
            tourDone = true;
            Debug.Log("TC_AUTOTEST tour=ok stage=" + stage);
        }
        static IEnumerator PlayDeliveries(GameController gc, string dir, int count, string tag)
        {
            for (int ball = 0; ball < count; ball++)
            {
                // If we are bowling, press BOWL to start the delivery.
                var bowlBtn = FindButton("BOWL");
                float w = 0f;
                while (!gc.BallIsLive && w < 25f)
                {
                    if (gc.RunControlsVisible) gc.AutoTestPressRun();
                    if (bowlBtn != null && bowlBtn.gameObject.activeInHierarchy && w > 0.5f)
                    { bowlBtn.onClick.Invoke(); yield return new WaitForSeconds(0.5f); }
                    w += Time.deltaTime; yield return null;
                }
                Debug.Log("TC_AUTOTEST " + tag + " ballLive=" + gc.BallIsLive);
                if (!gc.BallIsLive) break;
                yield return new WaitForSeconds(0.15f);
                if (ball == 0) yield return Shot(dir, "autotest-" + tag + "-delivery.png");
                gc.AutoTestSwing();
                float w2 = 0f;
                while (w2 < 4f)
                {
                    if (gc.RunControlsVisible) gc.AutoTestPressRun();
                    w2 += Time.deltaTime; yield return null;
                }
                Debug.Log("TC_AUTOTEST " + tag + " ball " + ball + " score=" + gc.ScoreSummary
                    + " state=" + gc.MatchStateSummary);
            }
        }
        static IEnumerator Shot(string dir, string name)
        {
            string path = Path.Combine(dir, name);
            yield return new WaitForEndOfFrame();
            var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
            tex.Apply();
            // Write PPM (no ImageConversion module dependency); converted to PNG externally.
            var px = tex.GetPixels32();
            using (var fs = new FileStream(path + ".ppm", FileMode.Create))
            {
                var header = System.Text.Encoding.ASCII.GetBytes("P6\n" + tex.width + " " + tex.height + "\n255\n");
                fs.Write(header, 0, header.Length);
                var row = new byte[tex.width * 3];
                for (int y = tex.height - 1; y >= 0; y--)
                {
                    for (int x = 0; x < tex.width; x++)
                    {
                        var c = px[y * tex.width + x];
                        row[x * 3] = c.r; row[x * 3 + 1] = c.g; row[x * 3 + 2] = c.b;
                    }
                    fs.Write(row, 0, row.Length);
                }
            }
            Object.Destroy(tex);
            Debug.Log("TC_AUTOTEST screenshot " + path + " exists=" + File.Exists(path));
        }
        static Button FindButton(string name)
        {
            Button fallback = null;
            foreach (var b in Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (b.gameObject.name == "Btn_" + name && b.gameObject.activeInHierarchy) return b;
                if (fallback == null && b.gameObject.name.Contains(name)) fallback = b;
            }
            return fallback;
        }
        static void Diagnose(string stage)
        {
            Canvas canvas = null; foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (c.GetComponent<CanvasScaler>() != null) { canvas = c; break; }
            var es = EventSystem.current;
            var module = es != null ? es.currentInputModule : null;
            var texts = Object.FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int visibleTexts = 0; string fontName = "none";
            foreach (var t in texts)
            {
                if (t.gameObject.activeInHierarchy && !string.IsNullOrEmpty(t.text)) visibleTexts++;
                if (t.font != null) fontName = t.font.name;
            }
            var images = Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int visibleImages = 0;
            foreach (var im in images) if (im.gameObject.activeInHierarchy) visibleImages++;
            Debug.Log("TC_DIAG stage=" + stage
                + " screen=" + Screen.width + "x" + Screen.height
                + " orientation=" + Screen.orientation
                + " canvas=" + (canvas != null ? canvas.renderMode.ToString() + " active=" + canvas.gameObject.activeInHierarchy : "null")
                + " eventSystem=" + (es != null) + " module=" + (module != null ? module.GetType().Name : "null")
                + " uiShader=" + (Shader.Find("UI/Default") != null)
                + " uiFontShader=" + (Shader.Find("UI/Default Font") != null)
                + " urpLit=" + (Shader.Find("Universal Render Pipeline/Lit") != null)
                + " font=" + fontName
                + " visibleTexts=" + visibleTexts + " visibleImages=" + visibleImages
                + " buttons=" + Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);
        }
    }
    /// Separate host so GameController.StopAllCoroutines() cannot kill the test.
    public class AutoTestHost : MonoBehaviour
    {
        public void Begin(GameController gc) { StartCoroutine(AutoTest.Run(gc)); }
    }
}
