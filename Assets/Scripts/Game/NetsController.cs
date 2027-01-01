using FreshCricket.Ball;
using FreshCricket.Batting;
using FreshCricket.Core;
using FreshCricket.Fielding;
using FreshCricket.Presentation;
using UnityEngine;

namespace FreshCricket.Game
{
    /// <summary>
    /// Stage 2: open-field batting practice vs the seeded bowler, with automatic
    /// fielding (11 fielders, Attacking/Balanced/Defensive presets, chase/catch/
    /// throw to the correct end) and running between wickets (RUN / CANCEL RUN,
    /// run-outs, boundaries, practice score). Full Laws/Test/save are Stage 4;
    /// wides/no-balls/LBW/byes are deliberately NOT implemented yet.
    ///
    /// Stage 1 swipe bug fix: swipes are detected by SwipeInput in any state and
    /// the shot animation plays immediately; timing is measured at threshold
    /// crossing minus 40 ms allowance (see SwipeInput). Swings crossing more than
    /// 350 ms before ideal contact are practice swings and may be repeated.
    /// </summary>
    public class NetsController : MonoBehaviour
    {
        private enum State { Menu, RunUp, Live, Play, Resolved }
        private enum PlayPhase { Chase, Pickup, Throw, Edge, KeeperTake, Settled }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("NetsController");
            go.AddComponent<NetsController>();
            DontDestroyOnLoad(go);
        }

        private State _state = State.Menu;
        private PlayPhase _phase;
        private Camera _cam;
        private Light _sun;
        private SynthAudio _audio;
        private PlayerFigure _batterA, _batterB;
        private PlayerFigure[] _fielders;          // 0 bowler, 1 keeper, 2..10 preset others
        private string[] _fielderNames;
        private FieldPreset _preset = FieldPreset.Balanced;
        private GameObject _ball;
        private TrailRenderer _trail;
        private Transform[] _bailsNear, _bailsFar;
        private Vector3[] _bailVelNear, _bailVelFar;
        private bool _bailsNearFlying, _bailsFarFlying;

        private int _sessionSeed = 20270101;
        private int _ballIndex;
        private DeliverySpec _spec;
        private BallTrajectory _traj;
        private float _stateTime;
        private float _ballTime;
        private float _releaseAbsTime;
        private float _contactAbsTime;
        private bool _shotTaken;
        private bool _bounced;
        private Vector3 _freeVel;
        private bool _freeBall;
        private bool _freeBounced;
        private float _contactPlayTime;            // Time.time of bat contact
        private float _shotAnim = -1f;
        private ShotDirection _lastDir;
        private string _readout = "";
        private string _outcome = "";
        private string _lastBall = "";
        private Color _outcomeColor = Color.white;
        private string _swipeIndicator = "";
        private float _swipeIndicatorUntil = -1f;

        private ShotType _shotType = ShotType.Normal;
        private Footwork _foot = Footwork.FrontFoot;
        private readonly SwipeInput _swipe = new SwipeInput();
        private readonly SwipeInput _imguiSwipe = new SwipeInput();
        private readonly SwipeGate _swipeGate = new SwipeGate();
        private const int MouseId = -777;
        private const int ImguiId = -888;
        public const string VersionLabel = "v0.3.0";
        private StrokeDefinition _currentStroke;   // v0.3.0: selected of the 24 strokes
        private float _ballSpinRpm;                // spin imparted by the stroke
        // On-screen input diagnostics (v0.2.1): proves what the phone registers.
        private int _diagTouchCount;
        private string _diagLastTouch = "none";
        private string _diagLastSwipe = "none";
        private Vector2 _diagTouchGuiPos;
        private float _diagTouchDotUntil = -1f;

        // Practice score (not full Laws).
        private int _runs, _wickets, _balls;
        private int _perfect, _good, _earlyLate, _misses, _edges, _bowledCount, _fours, _sixes;
        private int _streak, _bestStreak;
        private int _runsAddedThisBall;
        private bool _wicketThisBall;
        private readonly RunnerPair _runner = new RunnerPair();
        private bool _strikerIsA = true;
        private Vector3 _visualA, _visualB;

        // Fielding play state.
        private int _chaser = -1, _support = -1, _thrower = -1, _backup = -1, _catcher = -1;
        private int _ballHeldBy = -1;
        private float _phaseTime;
        private float _throwDuration;
        private Vector3 _throwFrom, _throwTo;
        private PitchEnd _throwEnd;
        private bool _throwIsReturn;               // no run attempted: return to keeper/bowler
        private bool _edgeAttempted;
        private float _celebrateUntil = -1f;
        private float _catchPoseUntil = -1f;

        private bool _showHelp;
        private bool _showFps = true;
        private bool _mediumQuality;
        private float _fpsSmooth = 60f;

        private string _screenshotPath;
        private bool _autoPlay;
        private bool _autoRan;
        private float _screenshotAt = -1f;

        private PlayerFigure StrikerFigure { get { return _strikerIsA ? _batterA : _batterB; } }

        private void Awake()
        {
            Screen.orientation = ScreenOrientation.LandscapeLeft;
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Input.multiTouchEnabled = true;
            Input.simulateMouseWithTouches = true; // IMGUI buttons need it; SwipeGate dedupes
            Application.targetFrameRate = 60;
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;

            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-freshScreenshot" && i + 1 < args.Length) _screenshotPath = args[i + 1];
                if (args[i] == "-freshAutoPlay") _autoPlay = true;
            }

            BuildScene();
            ApplyQuality();
            _runner.ResetForBall(true);
            PlaceBattersInstant();
            PlaceFieldersInstant();
            if (_screenshotPath != null)
            {
                _preset = FieldPreset.Attacking;
                StartSession();
                _screenshotAt = Time.time + (_autoPlay ? 8.5f : 1.25f);
            }
        }

        private void BuildScene()
        {
            RenderSettings.skybox = null;
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.62f, 0.78f, 0.92f);
            RenderSettings.fogStartDistance = 90f;
            RenderSettings.fogEndDistance = 220f;
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.62f);

            var camGo = new GameObject("MainCamera");
            camGo.tag = "MainCamera";
            _cam = camGo.AddComponent<Camera>();
            _cam.backgroundColor = new Color(0.45f, 0.68f, 0.92f);
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.fieldOfView = 46f;
            _cam.farClipPlane = 300f;
            camGo.AddComponent<AudioListener>();
            SetBattingCamera(1f);

            var sunGo = new GameObject("Sun");
            _sun = sunGo.AddComponent<Light>();
            _sun.type = LightType.Directional;
            _sun.color = new Color(1f, 0.96f, 0.88f);
            _sun.intensity = 1.25f;
            sunGo.transform.rotation = Quaternion.Euler(52f, -32f, 0f);
            _sun.shadows = LightShadows.Soft;
            QualitySettings.shadowDistance = 55f;

            _audio = gameObject.AddComponent<SynthAudio>();
            var ground = SceneBuilder.BuildGround(false); // open field, no nets cage
            _bailsNear = SceneBuilder.BuildStumps(ground, 0f, true);
            _bailsFar = SceneBuilder.BuildStumps(ground, CricketScale.PitchLength, false);
            _bailVelNear = new Vector3[2];
            _bailVelFar = new Vector3[2];

            _batterA = PlayerFigure.Create("BatterA", new Color(0.08f, 0.32f, 0.62f),
                                          new Color(0.92f, 0.92f, 0.90f), new Color(0.62f, 0.42f, 0.30f),
                                          true, true, true);
            _batterB = PlayerFigure.Create("BatterB", new Color(0.10f, 0.42f, 0.55f),
                                          new Color(0.92f, 0.92f, 0.90f), new Color(0.48f, 0.32f, 0.22f),
                                          true, true, true);

            // 11 fielders, fictional red kit (original design).
            _fielders = new PlayerFigure[11];
            var skins = new[]
            {
                new Color(0.48f, 0.32f, 0.22f), new Color(0.72f, 0.52f, 0.38f),
                new Color(0.55f, 0.38f, 0.26f), new Color(0.65f, 0.45f, 0.32f),
                new Color(0.40f, 0.28f, 0.20f), new Color(0.70f, 0.50f, 0.36f),
                new Color(0.58f, 0.40f, 0.28f), new Color(0.45f, 0.30f, 0.21f),
                new Color(0.68f, 0.48f, 0.34f), new Color(0.52f, 0.36f, 0.25f),
                new Color(0.60f, 0.42f, 0.30f),
            };
            for (int i = 0; i < 11; i++)
            {
                _fielders[i] = PlayerFigure.Create("Fielder" + i, new Color(0.62f, 0.12f, 0.16f),
                    new Color(0.92f, 0.92f, 0.90f), skins[i],
                    false, i == 1, false); // keeper wears pads
            }
            RefreshFielderNames();

            _ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _ball.name = "Ball";
            _ball.transform.localScale = Vector3.one * CricketScale.BallRadius * 2f * 1.6f;
            _ball.GetComponent<MeshRenderer>().sharedMaterial =
                SceneBuilder.Mat(new Color(0.72f, 0.06f, 0.08f), 0.55f);
            Object.Destroy(_ball.GetComponent<Collider>());
            _trail = _ball.AddComponent<TrailRenderer>();
            _trail.time = 0.28f;
            _trail.startWidth = 0.05f;
            _trail.endWidth = 0.005f;
            _trail.material = new Material(Shader.Find("Sprites/Default"));
            _trail.startColor = new Color(1f, 1f, 1f, 0.55f);
            _trail.endColor = new Color(1f, 1f, 1f, 0f);
            _ball.transform.position = new Vector3(0.35f, 1.4f, 30f);
        }

        private void RefreshFielderNames()
        {
            var preset = FieldingModel.Preset(_preset);
            _fielderNames = new string[11];
            for (int i = 0; i < 11; i++) _fielderNames[i] = preset[i].Name;
        }

        private void ApplyQuality()
        {
            _sun.shadows = _mediumQuality ? LightShadows.Soft : LightShadows.None;
            if (!_mediumQuality && Screen.width > 1600)
                Screen.SetResolution(1600, Mathf.RoundToInt(1600f * Screen.height / Screen.width), true);
        }

        private void StartSession()
        {
            _runs = _wickets = _balls = 0;
            _perfect = _good = _earlyLate = _misses = _edges = _bowledCount = _fours = _sixes = 0;
            _streak = _bestStreak = 0;
            _ballIndex = 0;
            _strikerIsA = true;
            _lastBall = "";
            _sessionSeed = System.Environment.TickCount & 0x7fffffff;
            if (_screenshotPath != null) _sessionSeed = 20270101;
            NextBall();
        }

        private void NextBall()
        {
            _spec = DeliveryGenerator.Generate(_sessionSeed, _ballIndex);
            _traj = new BallTrajectory(_spec);
            _state = State.RunUp;
            _stateTime = 0f;
            _ballTime = 0f;
            _shotTaken = false;
            _bounced = false;
            _freeBall = false;
            _freeBounced = false;
            _shotAnim = -1f;
            _outcome = "";
            _runsAddedThisBall = 0;
            _wicketThisBall = false;
            _chaser = _support = _thrower = _backup = _catcher = -1;
            _ballHeldBy = -1;
            _edgeAttempted = false;
            _runner.ResetForBall(_strikerIsA);
            ResetBails();
            _trail.Clear();
            float runStart = _spec.IsSpin ? 25.5f : 31f;
            _fielders[0].transform.position = new Vector3(0.55f, 0f, runStart);
            _fielders[0].transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            SetBattingCamera(1f);
        }

        private void ResetBails()
        {
            _bailsNearFlying = _bailsFarFlying = false;
            ResetBailSet(_bailsNear);
            ResetBailSet(_bailsFar);
        }

        private void ResetBailSet(Transform[] bails)
        {
            for (int i = 0; i < bails.Length; i++)
            {
                bails[i].localPosition = new Vector3(i == 0 ? -0.0485f : 0.0485f,
                                                     CricketScale.StumpHeight + 0.012f, 0f);
                bails[i].localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
        }

        private void FlyBails(PitchEnd end, Vector3 dir)
        {
            if (end == PitchEnd.BatterEnd)
            {
                _bailsNearFlying = true;
                _bailVelNear[0] = dir + new Vector3(-0.7f, 2.4f, 0f);
                _bailVelNear[1] = dir + new Vector3(0.8f, 2.8f, 0f);
            }
            else
            {
                _bailsFarFlying = true;
                _bailVelFar[0] = dir + new Vector3(-0.7f, 2.4f, 0f);
                _bailVelFar[1] = dir + new Vector3(0.8f, 2.8f, 0f);
            }
        }

        private float RunUpDuration { get { return _spec != null && _spec.IsSpin ? 1.15f : 1.55f; } }

        private Vector3 PresetPos(int i)
        {
            Vector3 p = FieldingModel.Preset(_preset)[i].Pos;
            if (i == 1 && _spec != null && _spec.IsSpin) p.z = -1.9f; // keeper stands up to spin
            return p;
        }

        private void PlaceFieldersInstant()
        {
            for (int i = 0; i < 11; i++)
            {
                _fielders[i].transform.position = PresetPos(i);
                FaceTowards(_fielders[i], new Vector3(0f, 0f, 1f));
            }
        }

        private void PlaceBattersInstant()
        {
            _visualA = BatterHome(true);
            _visualB = BatterHome(false);
            _batterA.transform.position = _visualA;
            _batterB.transform.position = _visualB;
        }

        private Vector3 BatterHome(bool isA)
        {
            bool striker = isA == _strikerIsA;
            return striker ? new Vector3(-0.28f, 0f, 0.95f)
                           : new Vector3(1.75f, 0f, FieldingModel.CreaseZ(PitchEnd.BowlerEnd));
        }

        private static void FaceTowards(PlayerFigure f, Vector3 target)
        {
            Vector3 d = target - f.transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.001f)
                f.transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            HandleInput(); // FIRST: an exception later in the frame must not kill input
            if (dt > 0f) _fpsSmooth = Mathf.Lerp(_fpsSmooth, 1f / dt, 0.06f);
            _stateTime += dt;
            float t = Time.time;

            if (_screenshotAt > 0f && t >= _screenshotAt)
            {
                Debug.Log("SCREENSHOT_STATE state=" + _state + " phase=" + _phase
                          + " ball=" + _ball.transform.position + " cam=" + _cam.transform.position
                          + " chaser=" + _chaser + " score=" + _runs + "/" + _wickets);
                ScreenCapture.CaptureScreenshot(_screenshotPath);
                _screenshotAt = -1f;
                Invoke("QuitApp", 0.6f);
            }

            if (_autoPlay) UpdateAutoPlay(); // before state update: low headless FPS
            switch (_state)
            {
                case State.Menu: UpdateMenu(dt, t); break;
                case State.RunUp: UpdateRunUp(dt); break;
                case State.Live: UpdateLive(dt); break;
                case State.Play: UpdatePlay(dt); break;
                case State.Resolved: UpdateResolved(dt); break;
            }

            UpdateBatterFigures(dt, t);
            UpdateFielderPoses(dt, t);
            UpdateBails(dt);
            if (_ballHeldBy >= 0)
            {
                var holder = _fielders[_ballHeldBy];
                _ball.transform.position = holder.transform.position
                    + holder.transform.forward * 0.45f + Vector3.up * 1.15f;
            }
        }

        private void QuitApp() { Application.Quit(); }

        /// <summary>Debug smoke harness (-freshAutoPlay): injects a perfectly timed
        /// swipe through the real OnSwipe path, then presses RUN. Used headless only.</summary>
        private void UpdateAutoPlay()
        {
            if (_state == State.Live && !_shotTaken
                && _ballTime >= _traj.TimeToContact - 0.30f)
            {
                _shotType = ShotType.Loft;      // autoplay shows a lofted stroke
                _foot = Footwork.FrontFoot;
                OnSwipe(new SwipeInput.SwipeEvent
                {
                    Direction = ShotDirection.Cover,
                    StartTime = _contactAbsTime - 0.04f,
                    CrossTime = _contactAbsTime + SwipeInput.TimingAllowanceSeconds,
                    Delta = new Vector2(120f, 120f),
                });
            }
            if (_state == State.Play && !_autoRan && _phaseTime > 0.35f)
            {
                _autoRan = true;
                PressRun();
            }
        }

        private void UpdateMenu(float dt, float t)
        {
            MoveFieldersToPreset(dt);
            _ball.transform.position = _fielders[0].transform.position + new Vector3(-0.2f, 1.25f, -0.4f);
        }

        private void MoveFieldersToPreset(float dt)
        {
            for (int i = 0; i < 11; i++)
            {
                if (_state == State.RunUp && i == 0) continue; // bowler is running in
                Vector3 target = PresetPos(i);
                Vector3 pos = _fielders[i].transform.position;
                Vector3 next = Vector3.MoveTowards(pos, target, 4.6f * dt);
                _fielders[i].transform.position = next;
                if (Vector3.Distance(next, target) > 0.05f) FaceTowards(_fielders[i], target);
                else FaceTowards(_fielders[i], new Vector3(0f, 0f, 1f));
            }
        }

        private void UpdateRunUp(float dt)
        {
            MoveFieldersToPreset(dt);
            float runStart = _spec.IsSpin ? 25.5f : 31f;
            float releaseZ = CricketScale.ReleaseZ + 0.55f;
            float dur = RunUpDuration;
            float f = Mathf.Clamp01(_stateTime / dur);
            float ease = f * f * (3f - 2f * f);
            float z = Mathf.Lerp(runStart, releaseZ, ease);
            _fielders[0].transform.position = new Vector3(0.55f, 0f, z);
            _fielders[0].transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            if (f < 0.82f) _fielders[0].PoseRunUp(_stateTime * (_spec.IsSpin ? 1.5f : 2.1f));
            else _fielders[0].PoseDelivery((f - 0.82f) / 0.18f);
            _ball.transform.position = _fielders[0].transform.position + new Vector3(-0.2f, 1.45f, -0.35f);
            if (f >= 1f)
            {
                _state = State.Live;
                _stateTime = 0f;
                _ballTime = 0f;
                _releaseAbsTime = Time.time;
                _contactAbsTime = _releaseAbsTime + _traj.TimeToContact;
                _audio.Whoosh();
            }
        }

        private void UpdateLive(float dt)
        {
            _fielders[0].PoseDelivery(1f);
            // Bowler follow-through towards his fielding position.
            _fielders[0].transform.position = Vector3.MoveTowards(
                _fielders[0].transform.position, PresetPos(0), 3.2f * dt);
            _ballTime += dt;
            _ball.transform.position = _traj.PositionAt(_ballTime);
            if (!_bounced && _ballTime >= _traj.TimeToBounce)
            {
                _bounced = true;
                _audio.Bounce();
            }
            if (!_shotTaken && _ballTime >= _traj.TimeToStumps)
                ResolveNoShot();
        }

        private bool BallHitsStumps()
        {
            return Mathf.Abs(_traj.StumpPos.x) <= CricketScale.StumpWidth / 2f + CricketScale.BallRadius
                   && _traj.StumpPos.y <= CricketScale.StumpHeight;
        }

        private void ResolveNoShot()
        {
            _balls++;
            _misses++;
            _streak = 0;
            ShowReadout("No shot");
            if (BallHitsStumps())
            {
                _bowledCount++;
                _wicketThisBall = true;
                _outcome = "BOWLED!";
                _outcomeColor = new Color(1f, 0.35f, 0.3f);
                _audio.Stumps();
                FlyBails(PitchEnd.BatterEnd, new Vector3(0f, 0f, -3.2f));
            }
            else
            {
                _outcome = "Beaten — keeper takes it";
                _outcomeColor = new Color(1f, 0.8f, 0.4f);
            }
            BeginPlay(PlayPhase.KeeperTake, _traj.StumpPos,
                      _traj.VelocityAt(_traj.TimeToStumps) * 0.55f);
        }

        /// <summary>Swipe fired (any state): animation immediately, contact only if live.</summary>
        /// <summary>Incoming ball as the stroke system sees it (line/length/height/pace/movement).</summary>
        private BallContext CurrentBallContext()
        {
            if (_spec == null || _traj == null)
                return new BallContext
                {
                    Band = LengthBand.Good, LengthFromStumps = 7f, ContactX = 0.25f,
                    ContactHeight = 0.6f, SpeedKmh = 135f, IsSpin = false, MovementMetres = 0f
                };
            return new BallContext
            {
                Band = _spec.Band,
                LengthFromStumps = _spec.LengthFromStumps,
                ContactX = _traj.ContactPos.x,
                ContactHeight = _traj.ContactPos.y,
                SpeedKmh = _spec.SpeedKmh,
                IsSpin = _spec.IsSpin,
                MovementMetres = Mathf.Abs(_spec.SwingMetres) + Mathf.Abs(_spec.DeviationMetres)
            };
        }

        private void OnSwipe(SwipeInput.SwipeEvent ev)
        {
            _diagLastSwipe = DirectionLabel(ev.Direction);
            _swipeIndicator = "SWIPE: " + DirectionLabel(ev.Direction);
            _swipeIndicatorUntil = Time.time + 0.9f;
            if (_state == State.Menu) return;
            _lastDir = ev.Direction;
            _currentStroke = StrokeSystem.Select(_shotType, _foot, ev.Direction, CurrentBallContext());
            _shotAnim = 0f; // batsman moves NOW, whatever the ball is doing
            if (_state != State.Live || _shotTaken) return;
            float errorMs = SwipeInput.TimingErrorMs(ev, _contactAbsTime);
            if (SwipeInput.IsPracticeSwing(ev, _contactAbsTime))
            {
                _swipeIndicator += " (practice swing)";
                return; // too early to count; batter may swing again
            }
            TakeShot(ev.Direction, errorMs);
        }

        private static string DirectionLabel(ShotDirection d)
        {
            switch (d)
            {
                case ShotDirection.Straight: return "STRAIGHT";
                case ShotDirection.Cover: return "COVER";
                case ShotDirection.Point: return "POINT";
                case ShotDirection.ThirdMan: return "THIRD MAN";
                case ShotDirection.FineLeg: return "FINE LEG";
                case ShotDirection.SquareLeg: return "SQUARE LEG";
                case ShotDirection.Midwicket: return "MIDWICKET";
                default: return "LONG ON";
            }
        }

        private void TakeShot(ShotDirection dir, float errorMs)
        {
            _shotTaken = true;
            var ballCtx = CurrentBallContext();
            _currentStroke = StrokeSystem.Select(_shotType, _foot, dir, ballCtx);
            var result = StrokeSystem.Resolve(_currentStroke, _foot, ballCtx, errorMs,
                                              _spec.Seed * 31 + _ballIndex);
            _ballSpinRpm = result.SpinRpm;
            _balls++;
            string gradeText = result.Grade == TimingGrade.Miss ? "Miss"
                : result.Grade + " (" + (errorMs >= 0 ? "+" : "") + Mathf.RoundToInt(errorMs) + " ms)";

            if (result.Grade == TimingGrade.Miss)
            {
                _misses++;
                _streak = 0;
                _audio.Whoosh();
                if (BallHitsStumps())
                {
                    _bowledCount++;
                    _wicketThisBall = true;
                    _outcome = "BOWLED — swing and a miss!";
                    _outcomeColor = new Color(1f, 0.35f, 0.3f);
                    _audio.Stumps();
                    FlyBails(PitchEnd.BatterEnd, new Vector3(0f, 0f, -3f));
                }
                else
                {
                    _outcome = "Swing and a miss";
                    _outcomeColor = new Color(1f, 0.8f, 0.4f);
                }
                ShowReadout(_currentStroke.Name + "  •  " + gradeText);
                BeginPlay(PlayPhase.KeeperTake, _ball.transform.position,
                          _traj.VelocityAt(_ballTime));
                return;
            }

            if (result.Grade == TimingGrade.Perfect) { _perfect++; _streak++; }
            else if (result.Grade == TimingGrade.Good) { _good++; _streak++; }
            else { _earlyLate++; _streak = 0; }
            _bestStreak = Mathf.Max(_bestStreak, _streak);
            _contactPlayTime = Time.time;
            ShowReadout(_currentStroke.Name + "  •  " + gradeText);

            if (result.Edged)
            {
                _edges++;
                _outcome = "EDGED…";
                _outcomeColor = new Color(1f, 0.55f, 0.3f);
                _audio.Edge();
                BeginPlay(PlayPhase.Edge, _traj.ContactPos, result.ExitVelocity);
            }
            else
            {
                _outcome = _currentStroke.Name + " — " +
                           (result.Grade == TimingGrade.Perfect ? "PERFECT, middled it!"
                            : result.Grade == TimingGrade.Good ? "good contact"
                            : result.Grade.ToString().ToLowerInvariant());
                _outcomeColor = result.Grade == TimingGrade.Perfect
                    ? new Color(0.45f, 1f, 0.55f) : Color.white;
                _audio.Bat(0.35f + 0.65f * _currentStroke.Power);
                BeginPlay(PlayPhase.Chase, _traj.ContactPos, result.ExitVelocity);
                ChooseChaser();
            }
        }

        private void ShowReadout(string timing)
        {
            _readout = Mathf.RoundToInt(_spec.SpeedKmh) + " km/h  •  " + _spec.MovementLabel +
                       "  •  " + _spec.Band + " (" + _spec.LengthFromStumps.ToString("0.0") + " m)  •  " + timing;
        }

        private void BeginPlay(PlayPhase phase, Vector3 pos, Vector3 vel)
        {
            _state = State.Play;
            _phase = phase;
            _phaseTime = 0f;
            _stateTime = 0f;
            _freeBall = true;
            _freeBounced = false;
            _ballHeldBy = -1;
            _ball.transform.position = pos;
            _freeVel = vel;
        }

        private Vector3 BallStopPoint()
        {
            Vector3 bp = _ball.transform.position;
            Vector3 gv = new Vector3(_freeVel.x, 0f, _freeVel.z);
            float speed = gv.magnitude;
            if (speed < 0.1f) return new Vector3(bp.x, 0f, bp.z);
            // Rolling/bounce losses: rough stopping distance, capped at the rope.
            float travel = speed * speed / (2f * 4.0f) + speed * 0.55f;
            Vector3 p = bp + gv.normalized * travel;
            Vector2 c = new Vector2(0f, CricketScale.PitchLength / 2f);
            Vector2 rel = new Vector2(p.x, p.z) - c;
            if (rel.magnitude > CricketScale.BoundaryRadius - 1.5f)
            {
                rel = rel.normalized * (CricketScale.BoundaryRadius - 1.5f);
                p.x = c.x + rel.x; p.z = c.y + rel.y;
            }
            p.y = 0f;
            return p;
        }

        private void ChooseChaser()
        {
            var positions = new Vector3[11];
            for (int i = 0; i < 11; i++) positions[i] = _fielders[i].transform.position;
            Vector3 groundVel = new Vector3(_freeVel.x, 0f, _freeVel.z);
            // Fast ball nobody can intercept in flight: race to where it will stop.
            bool anyIntercept = false;
            for (int i = 0; i < 11; i++)
                if (!float.IsInfinity(FieldingModel.TimeToIntercept(
                        positions[i], _ball.transform.position, groundVel)))
                    anyIntercept = true;
            if (anyIntercept)
            {
                _chaser = FieldingModel.ChooseChaser(positions, _ball.transform.position, groundVel);
                _support = -1;
                float bestSupport = float.MaxValue;
                for (int i = 0; i < 11; i++)
                {
                    if (i == _chaser) continue;
                    float t = FieldingModel.TimeToIntercept(positions[i], _ball.transform.position, groundVel);
                    if (t < bestSupport) { bestSupport = t; _support = i; }
                }
            }
            else
            {
                Vector3 stop = BallStopPoint();
                float best = float.MaxValue, second = float.MaxValue;
                _chaser = _support = -1;
                for (int i = 0; i < 11; i++)
                {
                    float d = Vector3.Distance(positions[i], stop);
                    if (d < best) { second = best; _support = _chaser; best = d; _chaser = i; }
                    else if (d < second) { second = d; _support = i; }
                }
            }
        }

        // ---------------- Play: fielding + running ----------------

        private void UpdatePlay(float dt)
        {
            _phaseTime += dt;
            bool runCompleted = _runner.Update(dt);
            if (runCompleted)
            {
                _runs++;
                _runsAddedThisBall++;
                _strikerIsA = _runner.StrikerIsA;
                _audio.Crowd();
            }

            switch (_phase)
            {
                case PlayPhase.Chase: UpdateChase(dt); break;
                case PlayPhase.Pickup:
                    if (_phaseTime >= 0.38f) StartThrow();
                    break;
                case PlayPhase.Throw: UpdateThrow(dt); break;
                case PlayPhase.Edge: UpdateEdge(dt); break;
                case PlayPhase.KeeperTake: UpdateKeeperTake(dt); break;
                case PlayPhase.Settled:
                    if (!_runner.Running && _phaseTime > 0.4f)
                        ResolveBall(_outcome, _outcomeColor);
                    break;
            }

            // Wider fielding camera while the ball is in the outfield.
            Vector3 bp = _ball.transform.position;
            float distCentre = Vector2.Distance(new Vector2(bp.x, bp.z),
                                                new Vector2(0f, CricketScale.PitchLength / 2f));
            if (distCentre > 16f || bp.z > 9f) FieldingCamera(dt);
            else SetBattingCamera(dt * 2.5f);
        }

        private void UpdateChase(float dt)
        {
            UpdateFreeBall(dt);
            if (_state != State.Play) return; // boundary resolved inside
            Vector3 bp = _ball.transform.position;

            // Outfield catch: airborne, in the documented window, after 0.65 s reaction.
            if (!_freeBounced && Time.time - _contactPlayTime > 0.65f)
            {
                for (int i = 0; i < 11; i++)
                {
                    Vector3 fp = _fielders[i].transform.position;
                    float horiz = Vector2.Distance(new Vector2(fp.x, fp.z), new Vector2(bp.x, bp.z));
                    if (FieldingModel.CanCatch(horiz, bp.y, _freeBounced))
                    {
                        _catcher = i;
                        _ballHeldBy = i;
                        _freeBall = false;
                        _wicketThisBall = true;
                        // Runs completed before a catch do not count (practice rule, documented).
                        _runs -= _runsAddedThisBall;
                        _runsAddedThisBall = 0;
                        _outcome = "CAUGHT — " + _fielderNames[i] + "!";
                        _outcomeColor = new Color(1f, 0.45f, 0.35f);
                        _audio.Catch();
                        _catchPoseUntil = Time.time + 0.9f;
                        ResolveBall(_outcome, _outcomeColor);
                        return;
                    }
                }
            }

            // Chaser (+ support) run to the predicted intercept / stop point.
            if (_chaser >= 0 && Time.time - _contactPlayTime > FieldingModel.ReactionSeconds)
            {
                Vector3 target = PredictedBallPoint();
                MoveFielder(_chaser, target, FieldingModel.FielderSpeed, dt);
                if (_support >= 0 && _support != _chaser)
                    MoveFielder(_support, target, FieldingModel.FielderSpeed, dt);
                int picker = -1;
                foreach (int idx in new[] { _chaser, _support })
                {
                    if (idx < 0) continue;
                    Vector3 fp = _fielders[idx].transform.position;
                    float horiz = Vector2.Distance(new Vector2(fp.x, fp.z), new Vector2(bp.x, bp.z));
                    if (horiz < 0.9f && bp.y < 1.1f) { picker = idx; break; }
                }
                if (picker >= 0)
                {
                    _thrower = picker;
                    _ballHeldBy = picker;
                    _freeBall = false;
                    _phase = PlayPhase.Pickup;
                    _phaseTime = 0f;
                    FaceTowards(_fielders[picker], new Vector3(0f, 0f, CricketScale.PitchLength / 2f));
                    return;
                }
            }
            MoveBackups(dt);
            if (_phaseTime > 14f) ResolveBall("Ball retrieved", Color.white); // safety net
        }

        private Vector3 PredictedBallPoint()
        {
            Vector3 bp = _ball.transform.position;
            Vector3 groundVel = new Vector3(_freeVel.x, 0f, _freeVel.z);
            float t = FieldingModel.TimeToIntercept(_fielders[_chaser].transform.position, bp, groundVel);
            if (float.IsInfinity(t)) return BallStopPoint();
            if (t > 4f) t = 0.8f;
            Vector3 p = bp + groundVel * t;
            // Keep the chase inside the rope.
            Vector2 c = new Vector2(0f, CricketScale.PitchLength / 2f);
            Vector2 rel = new Vector2(p.x, p.z) - c;
            if (rel.magnitude > CricketScale.BoundaryRadius - 1f)
            {
                rel = rel.normalized * (CricketScale.BoundaryRadius - 1f);
                p.x = c.x + rel.x; p.z = c.y + rel.y;
            }
            p.y = 0f;
            return p;
        }

        private void MoveFielder(int i, Vector3 target, float speed, float dt)
        {
            Vector3 pos = _fielders[i].transform.position;
            Vector3 next = Vector3.MoveTowards(pos, target, speed * dt);
            _fielders[i].transform.position = next;
            if (Vector3.Distance(next, pos) > 0.001f) FaceTowards(_fielders[i], target);
        }

        /// <summary>Keeper backs up the batter's end, bowler the bowler's end (unless chasing).</summary>
        private void MoveBackups(float dt)
        {
            if (_chaser != 1 && _support != 1)
                MoveFielder(1, new Vector3(0f, 0f, -2.4f), 5.5f, dt);
            if (_chaser != 0 && _support != 0)
                MoveFielder(0, new Vector3(0f, 0f, CricketScale.PitchLength + 2.2f), 5.5f, dt);
        }

        private void StartThrow()
        {
            bool running = _runner.Running;
            _throwEnd = FieldingModel.ChooseThrowEnd(running,
                _runner.PosA, _runner.DestEndA, _runner.PosB, _runner.DestEndB);
            _throwIsReturn = !running;
            _backup = _throwEnd == PitchEnd.BatterEnd ? 1 : 0;
            if (_backup == _thrower) _backup = _throwEnd == PitchEnd.BatterEnd ? 2 : 3;
            _throwFrom = _fielders[_thrower].transform.position + Vector3.up * 1.7f;
            _throwTo = _throwIsReturn
                ? _fielders[_backup].transform.position + Vector3.up * 1.1f
                : new Vector3(0f, 0.62f, FieldingModel.StumpsZ(_throwEnd));
            float dist = Vector3.Distance(_throwFrom, _throwTo);
            _throwDuration = Mathf.Clamp(dist / 24f, 0.45f, 1.7f);
            _ballHeldBy = -1;
            _phase = PlayPhase.Throw;
            _phaseTime = 0f;
            FaceTowards(_fielders[_thrower], _throwTo);
            _audio.Throw();
        }

        private void UpdateThrow(float dt)
        {
            // Backup gets behind the stumps.
            Vector3 backupPos = _throwEnd == PitchEnd.BatterEnd
                ? new Vector3(0f, 0f, -2.4f)
                : new Vector3(0f, 0f, CricketScale.PitchLength + 2.2f);
            if (_backup != _thrower) MoveFielder(_backup, backupPos, 6.5f, dt);

            float f = Mathf.Clamp01(_phaseTime / _throwDuration);
            Vector3 p = Vector3.Lerp(_throwFrom, _throwTo, f);
            float arc = Vector3.Distance(_throwFrom, _throwTo) * 0.06f;
            p.y += Mathf.Sin(f * Mathf.PI) * arc;
            _ball.transform.position = p;
            if (f < 1f) return;

            if (_throwIsReturn)
            {
                _ballHeldBy = _backup;
                _catcher = _backup;
                _catchPoseUntil = Time.time + 0.7f;
                _audio.Catch();
                ResolveBall(RunsOutcomeText(), Color.white);
                return;
            }
            // Throw at the stumps: run-out judged on actual positions right now.
            bool aIncoming = _runner.DestEndA == _throwEnd;
            float incomingZ = aIncoming ? _runner.PosA : _runner.PosB;
            bool safe = FieldingModel.IsSafeAtEnd(incomingZ, _throwEnd);
            _audio.Stumps();
            FlyBails(_throwEnd, new Vector3(0f, 0f, _throwEnd == PitchEnd.BatterEnd ? -2.4f : 2.4f));
            if (!safe && _runner.Running)
            {
                _wicketThisBall = true;
                _outcome = "RUN OUT — " + _fielderNames[_thrower] + "'s throw!";
                _outcomeColor = new Color(1f, 0.4f, 0.3f);
                _ballHeldBy = _backup;
                ResolveBall(_outcome, _outcomeColor);
            }
            else
            {
                _ballHeldBy = _backup;
                _catcher = _backup;
                _catchPoseUntil = Time.time + 0.7f;
                _phase = PlayPhase.Settled;
                _phaseTime = 0f;
                _outcome = RunsOutcomeText();
                _outcomeColor = new Color(0.6f, 1f, 0.7f);
                if (!_runner.Running) ResolveBall(_outcome, _outcomeColor);
            }
        }

        private string RunsOutcomeText()
        {
            int r = _runner.CompletedThisBall;
            if (r == 0) return "No run";
            return r + (r == 1 ? " run" : " runs") + " completed";
        }

        private void UpdateEdge(float dt)
        {
            UpdateFreeBall(dt);
            if (_state != State.Play) return;
            Vector3 bp = _ball.transform.position;
            // Keeper/slips/gully converge on the edge; one documented catch attempt.
            int best = -1;
            float bestDist = float.MaxValue;
            for (int i = 1; i < 11; i++)
            {
                if (i > 1 && !FieldingModel.Preset(_preset)[i].CloseCatcher) continue;
                Vector3 fp = _fielders[i].transform.position;
                float horiz = Vector2.Distance(new Vector2(fp.x, fp.z), new Vector2(bp.x, bp.z));
                if (horiz < bestDist) { bestDist = horiz; best = i; }
                MoveFielder(i, new Vector3(bp.x, 0f, fp.z), 4.5f, dt);
            }
            if (!_edgeAttempted && best >= 0 && bestDist < 1.6f && bp.y < 2.3f)
            {
                _edgeAttempted = true;
                float speed = _freeVel.magnitude;
                if (FieldingModel.RollEdgeCatch(bestDist, speed, _spec.Seed * 57 + _ballIndex))
                {
                    _catcher = best;
                    _ballHeldBy = best;
                    _freeBall = false;
                    _wicketThisBall = true;
                    _outcome = "CAUGHT BEHIND — " + _fielderNames[best] + "!";
                    _outcomeColor = new Color(1f, 0.45f, 0.35f);
                    _audio.Catch();
                    _catchPoseUntil = Time.time + 0.9f;
                    ResolveBall(_outcome, _outcomeColor);
                    return;
                }
                _outcome = "DROPPED by " + _fielderNames[best] + "!";
                _outcomeColor = new Color(1f, 0.85f, 0.4f);
                _freeVel = new Vector3(_freeVel.x * 0.3f, -1f, _freeVel.z * 0.25f);
                _phase = PlayPhase.Settled;
                _phaseTime = 0f;
                return;
            }
            if (bp.z < -7f || _phaseTime > 3f)
            {
                _outcome = "Edge races away — no catch";
                _phase = PlayPhase.Settled;
                _phaseTime = 0f;
            }
        }

        private void UpdateKeeperTake(float dt)
        {
            UpdateFreeBall(dt);
            if (_state != State.Play) return;
            Vector3 bp = _ball.transform.position;
            MoveFielder(1, new Vector3(bp.x, 0f, _fielders[1].transform.position.z), 5f, dt);
            if (bp.z <= _fielders[1].transform.position.z + 0.35f || _phaseTime > 2.5f)
            {
                _ballHeldBy = 1;
                _catcher = 1;
                _catchPoseUntil = Time.time + 0.7f;
                _freeBall = false;
                _audio.Catch();
                ResolveBall(_outcome, _outcomeColor);
            }
        }

        private void UpdateFreeBall(float dt)
        {
            if (!_freeBall) return;
            _freeVel += Vector3.down * CricketScale.Gravity * dt;
            // Stroke-imparted spin curves the ball sideways while airborne
            // (Magnus-style, scaled small so fielding prediction stays sane).
            if (!_freeBounced && Mathf.Abs(_ballSpinRpm) > 1f)
            {
                Vector3 horiz = new Vector3(_freeVel.x, 0f, _freeVel.z);
                if (horiz.sqrMagnitude > 1f)
                {
                    Vector3 side = Vector3.Cross(Vector3.up, horiz.normalized);
                    _freeVel += side * (_ballSpinRpm * 0.0009f) * dt;
                }
            }
            Vector3 p = _ball.transform.position + _freeVel * dt;
            if (p.y < CricketScale.BallRadius)
            {
                p.y = CricketScale.BallRadius;
                if (!_freeBounced)
                {
                    _freeBounced = true;
                    _audio.Bounce();
                }
                _freeVel.y = Mathf.Abs(_freeVel.y) * 0.52f;
                if (_freeVel.y < 0.9f) _freeVel.y = 0f;
                _freeVel.x *= 0.85f;
                _freeVel.z *= 0.85f;
            }
            if (p.y <= CricketScale.BallRadius + 0.001f && _freeVel.y == 0f)
            {
                // Rolling friction on the outfield.
                Vector2 hv = new Vector2(_freeVel.x, _freeVel.z);
                float sp = hv.magnitude;
                if (sp > 0f)
                {
                    float decel = 4.0f + Mathf.Max(0f, 8f - sp) * 0.9f; // grass grabs a slow ball
                    float ns = Mathf.Max(0f, sp - decel * dt);
                    hv *= ns / sp;
                    _freeVel.x = hv.x; _freeVel.z = hv.y;
                }
            }
            _ball.transform.position = p;

            float distCentre = Vector2.Distance(new Vector2(p.x, p.z),
                                                new Vector2(0f, CricketScale.PitchLength / 2f));
            int boundary = FieldingModel.BoundaryRuns(distCentre, _freeBounced);
            if (boundary > 0 && _phase == PlayPhase.Chase)
            {
                if (boundary == 4) _fours++; else _sixes++;
                // Boundary allowance replaces runs run — never double-counted.
                _runs += boundary - _runsAddedThisBall;
                _runsAddedThisBall = boundary;
                _outcome = boundary == 4 ? "FOUR!" : "SIX!";
                _outcomeColor = new Color(0.5f, 0.95f, 1f);
                _audio.Crowd();
                ResolveBall(_outcome, _outcomeColor);
            }
        }

        private void ResolveBall(string outcome, Color color)
        {
            if (_state == State.Resolved) return;
            _outcome = outcome;
            _outcomeColor = color;
            _lastBall = outcome;
            if (_wicketThisBall)
            {
                _wickets++;
                _celebrateUntil = Time.time + 2.2f;
                _audio.Celebrate();
                _strikerIsA = true; // practice: new batter, A takes strike next ball
            }
            else
            {
                _strikerIsA = _runner.StrikerIsA;
            }
            _state = State.Resolved;
            _stateTime = 0f;
            Debug.Log("BALL_RESULT " + outcome + " score=" + _runs + "/" + _wickets
                      + " balls=" + _balls);
        }

        private void UpdateResolved(float dt)
        {
            if (_freeBall) UpdateFreeBall(dt);
            MoveFieldersToPreset(dt);
            if (_stateTime > 2.6f)
            {
                _ballIndex++;
                NextBall();
            }
        }

        // ---------------- Figures ----------------

        private void UpdateBatterFigures(float dt, float t)
        {
            // Visual positions: exact runner positions in play, walk home otherwise.
            Vector3 targetA, targetB;
            if (_state == State.Play)
            {
                float laneA = _runner.Running ? -0.75f : (_strikerIsA ? -0.28f : 1.75f);
                float laneB = _runner.Running ? 0.75f : (_strikerIsA ? 1.75f : -0.28f);
                targetA = new Vector3(laneA, 0f, _runner.PosA);
                targetB = new Vector3(laneB, 0f, _runner.PosB);
                if (!_runner.Running && _runner.CompletedThisBall == 0)
                {
                    targetA = BatterHome(true);
                    targetB = BatterHome(false);
                }
                _visualA = Vector3.MoveTowards(_visualA, targetA, 14f * dt);
                _visualB = Vector3.MoveTowards(_visualB, targetB, 14f * dt);
            }
            else
            {
                _visualA = Vector3.MoveTowards(_visualA, BatterHome(true), 7f * dt);
                _visualB = Vector3.MoveTowards(_visualB, BatterHome(false), 7f * dt);
            }
            _batterA.transform.position = _visualA;
            _batterB.transform.position = _visualB;

            bool running = _state == State.Play && _runner.Running;
            PoseBatter(_batterA, true, running, t);
            PoseBatter(_batterB, false, running, t);
        }

        private void PoseBatter(PlayerFigure fig, bool isA, bool running, float t)
        {
            bool isStriker = isA == _strikerIsA;
            if (running)
            {
                float dest = isA ? _runner.DestEndA == PitchEnd.BowlerEnd ? 1f : -1f
                                 : _runner.DestEndB == PitchEnd.BowlerEnd ? 1f : -1f;
                fig.transform.rotation = Quaternion.Euler(0f, dest > 0 ? 0f : 180f, 0f);
                fig.PoseFieldRun(t * 2.3f + (isA ? 0f : 0.5f));
                return;
            }
            // Face the bowler from the striker's end, face the striker from the far end.
            bool atNearEnd = fig.transform.position.z < CricketScale.PitchLength / 2f;
            fig.transform.rotation = Quaternion.Euler(0f, atNearEnd ? 0f : 180f, 0f);
            if (isStriker && _shotAnim >= 0f && _currentStroke != null)
            {
                fig.PoseStroke(_currentStroke, Mathf.Clamp01(_shotAnim));
            }
            else if (isStriker && _shotAnim >= 0f)
            {
                float yaw = Mathf.Atan2(BattingModel.DirectionVector(_lastDir).x,
                                        BattingModel.DirectionVector(_lastDir).z) * Mathf.Rad2Deg;
                fig.PoseShot(Mathf.Clamp01(_shotAnim), yaw, _shotType == ShotType.Loft,
                             _shotType == ShotType.Defend, _foot == Footwork.FrontFoot);
            }
            else if (isStriker) fig.PoseBatterStance(t);
            else fig.PoseIdle(t + (isA ? 0f : 1.7f));
        }

        private void UpdateFielderPoses(float dt, float t)
        {
            if (_shotAnim >= 0f)
            {
                float dur = _currentStroke != null ? _currentStroke.AnimDurationSec : 0.75f;
                _shotAnim += dt / dur;
                if (_shotAnim >= 1.1f) _shotAnim = -1f;
            }
            bool celebrating = t < _celebrateUntil;
            for (int i = 0; i < 11; i++)
            {
                var fig = _fielders[i];
                if (_state == State.RunUp && i == 0) continue;   // posed in UpdateRunUp
                if (_state == State.Live && i == 0) continue;    // delivery follow-through
                if (celebrating && _state == State.Resolved)
                {
                    fig.PoseCelebrate(t + i * 0.37f);
                    continue;
                }
                if (i == _catcher && t < _catchPoseUntil)
                {
                    fig.PoseCatch(1f - Mathf.Clamp01((_catchPoseUntil - t) / 0.9f));
                    continue;
                }
                if (_state == State.Play && _phase == PlayPhase.Pickup && i == _thrower)
                {
                    fig.PosePickup(Mathf.Clamp01(_phaseTime / 0.38f));
                    continue;
                }
                if (_state == State.Play && _phase == PlayPhase.Throw && i == _thrower
                    && _phaseTime < 0.5f)
                {
                    fig.PoseThrow(Mathf.Clamp01(_phaseTime / 0.5f));
                    continue;
                }
                if (i == 1 && _state != State.Play)
                {
                    fig.PoseKeeper(t, _state == State.Resolved ? 1f : 0f);
                    continue;
                }
                // Moving fielders run; stationary fielders idle.
                Vector3 target = (_state == State.Play && i == _chaser && _phase == PlayPhase.Chase)
                    ? PredictedBallPoint() : PresetPos(i);
                float dist = Vector3.Distance(fig.transform.position, target);
                bool active = _state == State.Play && (i == _chaser || i == _backup || i <= 1);
                if (dist > 0.4f && (_state != State.Play || active))
                    fig.PoseFieldRun(t * 2.4f + i * 0.61f);
                else
                    fig.PoseIdle(t + i * 1.31f);
            }
        }

        private void UpdateBails(float dt)
        {
            UpdateBailSet(_bailsNear, _bailVelNear, _bailsNearFlying, dt);
            UpdateBailSet(_bailsFar, _bailVelFar, _bailsFarFlying, dt);
        }

        private void UpdateBailSet(Transform[] bails, Vector3[] vel, bool flying, float dt)
        {
            if (!flying) return;
            for (int i = 0; i < bails.Length; i++)
            {
                vel[i] += Vector3.down * CricketScale.Gravity * dt;
                bails[i].position += vel[i] * dt;
                bails[i].Rotate(420f * dt, 180f * dt, 0f);
                if (bails[i].position.y < 0.03f)
                    bails[i].position = new Vector3(bails[i].position.x, 0.03f, bails[i].position.z);
            }
        }

        private void SetBattingCamera(float snap)
        {
            Vector3 pos = new Vector3(2.1f, 3.4f, 27.5f);
            _cam.transform.position = Vector3.Lerp(_cam.transform.position, pos,
                                                   Mathf.Clamp01(snap));
            _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, 38f, Mathf.Clamp01(snap)); // tighter: striker swing unmissable
            _cam.transform.LookAt(new Vector3(-0.1f, 0.75f, 1.5f));
        }

        private void FieldingCamera(float dt)
        {
            Vector3 ball = _ball.transform.position;
            Vector3 focus = ball;
            Vector3 desired = new Vector3(focus.x * 0.35f + 23f, 14f + ball.y * 0.2f,
                                          focus.z * 0.35f + 2f);
            _cam.transform.position = Vector3.Lerp(_cam.transform.position, desired, dt * 2.0f);
            _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, 55f, dt * 2.0f);
            _cam.transform.LookAt(Vector3.Lerp(new Vector3(0f, 0.8f, 8f), focus, 0.85f));
        }

        // ---------------- Input ----------------

        /// <summary>
        /// Exact button rectangles (GUI space, origin top-left), mirroring OnGUI.
        /// v0.2.1: ONLY these exclude a swipe start — the old bottom-strip /
        /// right-quadrant zones covered the natural thumb-swipe area and ate
        /// real swipes on the user's phone. Disabled buttons do not exclude.
        /// </summary>
        private System.Collections.Generic.List<Rect> ButtonRects()
        {
            float w = Screen.width, h = Screen.height, u = h / 720f;
            float bw = 168f * u, bh = 58f * u, by = h - bh - 14f * u;
            var rects = new System.Collections.Generic.List<Rect>
            {
                new Rect(14f * u, by, bw, bh),                                   // DEFEND
                new Rect(14f * u + bw + 10f * u, by, bw, bh),                    // NORMAL
                new Rect(14f * u + (bw + 10f * u) * 2f, by, bw, bh),             // LOFT
                new Rect(w - 14f * u - bw * 2f - 10f * u, by, bw, bh),           // FRONT FOOT
                new Rect(w - 14f * u - bw, by, bw, bh),                          // BACK FOOT
                new Rect(w - 130f * u, 44f * u, 120f * u, 44f * u),              // MENU
                new Rect(w - 260f * u, 44f * u, 120f * u, 44f * u),              // RESET
            };
            if (_state == State.Play)
            {
                float ry = by - bh - 12f * u;
                rects.Add(new Rect(w - 14f * u - bw * 2f - 10f * u, ry, bw, bh)); // RUN
                rects.Add(new Rect(w - 14f * u - bw, ry, bw, bh));                // CANCEL
            }
            if (_state == State.RunUp || _state == State.Resolved)
                rects.Add(new Rect(w - 520f * u, 44f * u, 250f * u, 44f * u));    // FIELD
            return rects;
        }

        /// <param name="touchPos">Legacy-input coords (origin bottom-left).</param>
        private bool IsExcludedStart(Vector2 touchPos)
        {
            var guiPos = new Vector2(touchPos.x, Screen.height - touchPos.y);
            return SwipeInput.IsInsideAny(guiPos, ButtonRects());
        }

        /// <summary>Single funnel for every input path; gate dedupes parallels.</summary>
        private void FireSwipe(SwipeInput.SwipeEvent ev)
        {
            if (!_swipeGate.TryFire(Time.time)) return;
            OnSwipe(ev);
        }

        private void HandleInput()
        {
            _diagTouchCount = Input.touchCount;
            if (_state == State.Menu) return;
            float now = Time.time;
            for (int i = 0; i < Input.touchCount; i++)
            {
                var touch = Input.GetTouch(i);
                _diagLastTouch = touch.phase + " (" +
                    Mathf.RoundToInt(touch.position.x / Mathf.Max(1f, Screen.width) * 100f) + "%," +
                    Mathf.RoundToInt(touch.position.y / Mathf.Max(1f, Screen.height) * 100f) + "%)";
                _diagTouchGuiPos = new Vector2(touch.position.x, Screen.height - touch.position.y);
                _diagTouchDotUntil = now + 0.4f;
                if (touch.phase == TouchPhase.Began)
                    _swipe.PointerDown(touch.fingerId, touch.position, now,
                                       IsExcludedStart(touch.position));
                else
                {
                    // Moved/Stationary/Ended/Canceled. Recover a track whose
                    // Began was coalesced away (fast swipe) from deltaPosition,
                    // and always test the final position so Began->Ended with
                    // no Moved still fires.
                    _swipe.EnsureTrack(touch.fingerId, touch.position, touch.deltaPosition,
                                       now, IsExcludedStart(touch.position - touch.deltaPosition));
                    SwipeInput.SwipeEvent ev;
                    if (_swipe.PointerMove(touch.fingerId, touch.position, now, Screen.height, out ev))
                        FireSwipe(ev);
                    if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                        _swipe.PointerUp(touch.fingerId);
                }
            }
            // Mouse uses the identical processor path (desktop/editor; on Android
            // this is touch emulation — SwipeGate stops double-firing).
            if (Input.GetMouseButtonDown(0))
                _swipe.PointerDown(MouseId, Input.mousePosition, now,
                                   IsExcludedStart(Input.mousePosition));
            if (Input.GetMouseButton(0))
            {
                SwipeInput.SwipeEvent ev;
                if (_swipe.PointerMove(MouseId, Input.mousePosition, now, Screen.height, out ev))
                    FireSwipe(ev);
            }
            if (Input.GetMouseButtonUp(0))
            {
                SwipeInput.SwipeEvent ev;
                if (_swipe.PointerMove(MouseId, Input.mousePosition, now, Screen.height, out ev))
                    FireSwipe(ev);
                _swipe.PointerUp(MouseId);
            }

            // Keyboard fallback (editor/desktop): arrows/WASD = swipe, R = run, C = cancel.
            float kx = (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D) ? 1f : 0f)
                     - (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A) ? 1f : 0f);
            float ky = (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W) ? 1f : 0f)
                     - (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S) ? 1f : 0f);
            if ((kx != 0f || ky != 0f) && Input.anyKeyDown)
            {
                FireSwipe(new SwipeInput.SwipeEvent
                {
                    Direction = BattingModel.DirectionFromSwipe(kx, ky),
                    StartTime = now,
                    CrossTime = now,
                    Delta = new Vector2(kx, ky) * 100f,
                });
            }
            if (Input.GetKeyDown(KeyCode.R)) PressRun();
            if (Input.GetKeyDown(KeyCode.C)) PressCancel();
        }

        /// <summary>
        /// Second, independent input path: IMGUI mouse/touch-drag events.
        /// If legacy touch polling ever fails on a device, this still fires;
        /// SwipeGate ensures one physical swipe counts once.
        /// </summary>
        private void HandleImguiInput()
        {
            if (_state == State.Menu) return;
            var e = Event.current;
            if (e == null) return;
            if (e.type != EventType.MouseDown && e.type != EventType.MouseDrag
                && e.type != EventType.MouseUp) return;
            float now = Time.time;
            // Event.mousePosition is GUI space (y down); convert to touch space.
            var pos = new Vector2(e.mousePosition.x, Screen.height - e.mousePosition.y);
            var delta = new Vector2(e.delta.x, -e.delta.y);
            if (e.type == EventType.MouseDown)
                _imguiSwipe.PointerDown(ImguiId, pos, now, IsExcludedStart(pos));
            else
            {
                _imguiSwipe.EnsureTrack(ImguiId, pos, delta, now, IsExcludedStart(pos - delta));
                SwipeInput.SwipeEvent ev;
                if (_imguiSwipe.PointerMove(ImguiId, pos, now, Screen.height, out ev))
                    FireSwipe(ev);
                if (e.type == EventType.MouseUp) _imguiSwipe.PointerUp(ImguiId);
            }
        }

        private void PressRun()
        {
            if (_state == State.Play) _runner.PressRun();
        }

        private void PressCancel()
        {
            if (_state == State.Play) _runner.PressCancel();
        }

        private void SetPreset(FieldPreset preset)
        {
            _preset = preset;
            RefreshFielderNames();
        }

        // ---------------- IMGUI HUD ----------------

        private GUIStyle _title, _big, _mid, _small, _btn, _btnOn, _btnRun, _btnCancel;

        private void EnsureStyles()
        {
            float s = Screen.height / 720f;
            if (_title != null && Mathf.Abs(_title.fontSize - 44f * s) < 1f) return;
            _title = new GUIStyle(GUI.skin.label)
            { fontSize = Mathf.RoundToInt(44f * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _big = new GUIStyle(GUI.skin.label)
            { fontSize = Mathf.RoundToInt(34f * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _mid = new GUIStyle(GUI.skin.label)
            { fontSize = Mathf.RoundToInt(21f * s), alignment = TextAnchor.MiddleCenter };
            _small = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(16f * s) };
            _btn = new GUIStyle(GUI.skin.button)
            { fontSize = Mathf.RoundToInt(18f * s), fontStyle = FontStyle.Bold };
            _btnOn = new GUIStyle(_btn);
            _btnOn.normal.textColor = new Color(1f, 0.85f, 0.3f);
            _btnRun = new GUIStyle(_btn);
            _btnRun.normal.textColor = new Color(0.45f, 1f, 0.55f);
            _btnCancel = new GUIStyle(_btn);
            _btnCancel.normal.textColor = new Color(1f, 0.55f, 0.45f);
        }

        private void OnGUI()
        {
            HandleImguiInput();
            EnsureStyles();
            float w = Screen.width, h = Screen.height;
            float u = h / 720f;

            if (_showFps)
            {
                _small.normal.textColor = Color.white;
                GUI.Label(new Rect(w - 150f * u, 8f * u, 140f * u, 30f * u),
                          Mathf.RoundToInt(_fpsSmooth) + " FPS", _small);
            }
            if (Time.time < _swipeIndicatorUntil)
            {
                DrawPanel(new Rect(w * 0.5f - 190f * u, h * 0.24f, 380f * u, 38f * u));
                _mid.normal.textColor = new Color(0.55f, 0.95f, 1f);
                GUI.Label(new Rect(w * 0.5f - 190f * u, h * 0.24f + 4f * u, 380f * u, 32f * u),
                          _swipeIndicator, _mid);
            }

            if (_state == State.Menu)
            {
                DrawPanel(new Rect(w * 0.5f - 360f * u, h * 0.06f, 720f * u, h * 0.88f));
                _title.normal.textColor = Color.white;
                GUI.Label(new Rect(w * 0.5f - 350f * u, h * 0.09f, 700f * u, 60f * u),
                          "FRESH TEST CRICKET", _title);
                _mid.normal.textColor = new Color(0.85f, 0.92f, 1f);
                GUI.Label(new Rect(w * 0.5f - 350f * u, h * 0.18f, 700f * u, 34f * u),
                          "Stage 2 — Fielding & Running  •  " + VersionLabel, _mid);
                if (GUI.Button(new Rect(w * 0.5f - 190f * u, h * 0.26f, 380f * u, 62f * u),
                               "START PRACTICE", _btn))
                    StartSession();
                _small.normal.textColor = Color.white;
                GUI.Label(new Rect(w * 0.5f - 190f * u, h * 0.37f, 380f * u, 28f * u),
                          "FIELD PRESET:", _small);
                PresetButton(new Rect(w * 0.5f - 330f * u, h * 0.41f, 210f * u, 50f * u),
                             "ATTACKING", FieldPreset.Attacking);
                PresetButton(new Rect(w * 0.5f - 105f * u, h * 0.41f, 210f * u, 50f * u),
                             "BALANCED", FieldPreset.Balanced);
                PresetButton(new Rect(w * 0.5f + 120f * u, h * 0.41f, 210f * u, 50f * u),
                             "DEFENSIVE", FieldPreset.Defensive);
                if (GUI.Button(new Rect(w * 0.5f - 190f * u, h * 0.52f, 380f * u, 50f * u),
                               _showHelp ? "HIDE CONTROLS" : "CONTROLS HELP", _btn))
                    _showHelp = !_showHelp;
                if (GUI.Button(new Rect(w * 0.5f - 190f * u, h * 0.62f, 380f * u, 50f * u),
                               "QUALITY: " + (_mediumQuality ? "MEDIUM (shadows)" : "LOW (fast)"), _btn))
                {
                    _mediumQuality = !_mediumQuality;
                    ApplyQuality();
                }
                if (GUI.Button(new Rect(w * 0.5f - 190f * u, h * 0.72f, 380f * u, 50f * u),
                               "FPS COUNTER: " + (_showFps ? "ON" : "OFF"), _btn))
                    _showFps = !_showFps;
                if (_showHelp)
                {
                    _small.normal.textColor = Color.white;
                    GUI.Label(new Rect(w * 0.5f - 340f * u, h * 0.82f, 680f * u, h * 0.16f),
                        "Swipe = shot (8 directions) — batsman swings as soon as you swipe. " +
                        "DEFEND/NORMAL/LOFT + FRONT/BACK foot buttons. After contact tap RUN " +
                        "to run, CANCEL to send batters back. Field preset can change between balls.",
                        _small);
                }
                return;
            }

            // Score bar (practice scoring — full Laws arrive in Stage 4).
            DrawPanel(new Rect(10f * u, 8f * u, 700f * u, 70f * u));
            _mid.normal.textColor = Color.white;
            _mid.alignment = TextAnchor.MiddleLeft;
            GUI.Label(new Rect(22f * u, 10f * u, 690f * u, 34f * u),
                "Score " + _runs + "/" + _wickets + "  •  Balls " + _balls +
                "  •  4s " + _fours + "  •  6s " + _sixes +
                "  •  Field: " + _preset, _mid);
            _small.normal.textColor = new Color(0.85f, 0.92f, 1f);
            GUI.Label(new Rect(22f * u, 44f * u, 690f * u, 28f * u),
                "Perfect " + _perfect + "  •  Good " + _good + "  •  E/L " + _earlyLate +
                "  •  Miss " + _misses + "  •  Edge " + _edges + "  •  Bowled " + _bowledCount +
                "  •  Streak " + _streak + "/" + _bestStreak +
                (_lastBall.Length > 0 ? "  •  Last: " + _lastBall : ""), _small);
            _mid.alignment = TextAnchor.MiddleCenter;

            // Input diagnostics: version + what touch/swipe last registered.
            DrawPanel(new Rect(14f * u, h - 108f * u, 760f * u, 28f * u));
            _small.normal.textColor = new Color(0.65f, 0.95f, 1f);
            _small.alignment = TextAnchor.MiddleCenter;
            GUI.Label(new Rect(14f * u, h - 106f * u, 760f * u, 26f * u),
                VersionLabel + "  •  touches: " + _diagTouchCount +
                "  •  last touch: " + _diagLastTouch +
                "  •  last swipe: " + _diagLastSwipe + "  •  " + _state, _small);
            _small.alignment = TextAnchor.MiddleLeft;
            if (Time.time < _diagTouchDotUntil)
            {
                Color oldC = GUI.color;
                GUI.color = new Color(1f, 0.85f, 0.2f, 0.9f);
                GUI.DrawTexture(new Rect(_diagTouchGuiPos.x - 14f * u, _diagTouchGuiPos.y - 14f * u,
                                         28f * u, 28f * u), Texture2D.whiteTexture);
                GUI.color = oldC;
            }

            if (_readout.Length > 0)
            {
                DrawPanel(new Rect(w * 0.5f - 430f * u, 84f * u, 860f * u, 38f * u));
                _mid.normal.textColor = Color.white;
                GUI.Label(new Rect(w * 0.5f - 430f * u, 88f * u, 860f * u, 32f * u), _readout, _mid);
            }
            if (_outcome.Length > 0)
            {
                _big.normal.textColor = _outcomeColor;
                GUI.Label(new Rect(w * 0.5f - 450f * u, h * 0.155f, 900f * u, 52f * u), _outcome, _big);
            }
            if (_state == State.RunUp)
            {
                _mid.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
                GUI.Label(new Rect(w * 0.5f - 300f * u, h * 0.155f, 600f * u, 36f * u),
                          "Bowler running in… swipe as the ball reaches you", _mid);
            }

            // Shot-type buttons (bottom-left), footwork (bottom-right).
            float bw = 168f * u, bh = 58f * u, by = h - bh - 14f * u;
            ShotButton(new Rect(14f * u, by, bw, bh), "DEFEND", ShotType.Defend);
            ShotButton(new Rect(14f * u + bw + 10f * u, by, bw, bh), "NORMAL", ShotType.Normal);
            ShotButton(new Rect(14f * u + (bw + 10f * u) * 2f, by, bw, bh), "LOFT", ShotType.Loft);
            FootButton(new Rect(w - 14f * u - bw * 2f - 10f * u, by, bw, bh), "FRONT FOOT", Footwork.FrontFoot);
            FootButton(new Rect(w - 14f * u - bw, by, bw, bh), "BACK FOOT", Footwork.BackFoot);

            // RUN / CANCEL above the footwork buttons (live during Play).
            float ry = by - bh - 12f * u;
            bool canRun = _state == State.Play;
            GUI.enabled = canRun;
            if (GUI.Button(new Rect(w - 14f * u - bw * 2f - 10f * u, ry, bw, bh), "RUN", _btnRun))
                PressRun();
            if (GUI.Button(new Rect(w - 14f * u - bw, ry, bw, bh), "CANCEL RUN", _btnCancel))
                PressCancel();
            GUI.enabled = true;
            if (_runner.Running)
            {
                _small.normal.textColor = Color.white;
                GUI.Label(new Rect(w - 14f * u - bw * 2f - 10f * u, ry - 30f * u, bw * 2f, 26f * u),
                          _runner.Cancelling ? "Batters returning…"
                          : "Running… runs this ball: " + _runner.CompletedThisBall, _small);
            }

            if (GUI.Button(new Rect(w - 130f * u, 44f * u, 120f * u, 44f * u), "MENU", _btn))
            {
                _state = State.Menu;
                _readout = "";
                _outcome = "";
                SetBattingCamera(1f);
            }
            if (GUI.Button(new Rect(w - 260f * u, 44f * u, 120f * u, 44f * u), "RESET", _btn))
                StartSession();
            // Preset changeable between balls (not mid-delivery).
            bool canChangePreset = _state == State.RunUp || _state == State.Resolved;
            GUI.enabled = canChangePreset;
            if (GUI.Button(new Rect(w - 520f * u, 44f * u, 250f * u, 44f * u),
                           "FIELD: " + _preset.ToString().ToUpper(), _btn))
            {
                SetPreset(_preset == FieldPreset.Attacking ? FieldPreset.Balanced
                        : _preset == FieldPreset.Balanced ? FieldPreset.Defensive
                        : FieldPreset.Attacking);
            }
            GUI.enabled = true;
        }

        private void PresetButton(Rect r, string label, FieldPreset preset)
        {
            if (GUI.Button(r, label, _preset == preset ? _btnOn : _btn)) SetPreset(preset);
        }

        private void ShotButton(Rect r, string label, ShotType type)
        {
            if (GUI.Button(r, label, _shotType == type ? _btnOn : _btn)) _shotType = type;
        }

        private void FootButton(Rect r, string label, Footwork foot)
        {
            if (GUI.Button(r, label, _foot == foot ? _btnOn : _btn)) _foot = foot;
        }

        private void DrawPanel(Rect r)
        {
            Color old = GUI.color;
            GUI.color = new Color(0.04f, 0.08f, 0.14f, 0.72f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
