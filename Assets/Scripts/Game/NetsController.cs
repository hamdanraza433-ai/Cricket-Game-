using FreshCricket.Ball;
using FreshCricket.Batting;
using FreshCricket.Core;
using FreshCricket.Presentation;
using UnityEngine;

namespace FreshCricket.Game
{
    /// <summary>
    /// Stage 1: Batting Nets. Seeded net bowler (pace + spin), swipe batting with
    /// graded timing, edge/bowled/beaten outcomes, boundary carry, session tally.
    /// Run/Cancel-run buttons arrive in Stage 2 and are deliberately not shown.
    /// </summary>
    public class NetsController : MonoBehaviour
    {
        private enum State { Menu, RunUp, Live, Dead }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("NetsController");
            go.AddComponent<NetsController>();
            DontDestroyOnLoad(go);
        }

        private State _state = State.Menu;
        private Camera _cam;
        private Light _sun;
        private SynthAudio _audio;
        private PlayerFigure _batter, _bowler, _keeper, _slip;
        private GameObject _ball;
        private TrailRenderer _trail;
        private Transform[] _bails;
        private Vector3[] _bailVel;
        private bool _bailsFlying;

        private int _sessionSeed = 20270101;
        private int _ballIndex;
        private DeliverySpec _spec;
        private BallTrajectory _traj;
        private float _stateTime;
        private float _ballTime;
        private bool _shotTaken;
        private bool _bounced;
        private Vector3 _freeVel;          // ball velocity once free (after contact / past stumps)
        private bool _freeBall;
        private bool _freeBounced;
        private float _shotAnim = -1f;
        private ShotDirection _lastDir;
        private string _readout = "";
        private string _outcome = "";
        private Color _outcomeColor = Color.white;

        private ShotType _shotType = ShotType.Normal;
        private Footwork _foot = Footwork.FrontFoot;

        private int _balls, _perfect, _good, _earlyLate, _misses, _edges, _bowledCount, _fours, _sixes;
        private int _streak, _bestStreak;

        private bool _showHelp;
        private bool _showFps = true;
        private bool _mediumQuality;
        private float _fpsSmooth = 60f;

        private Vector2 _touchStart;
        private int _touchId = -999;
        private bool _swipeFired;
        private bool _mouseDown;
        private Vector2 _mouseStart;

        private string _screenshotPath;
        private float _screenshotAt = -1f;

        private void Awake()
        {
            Screen.orientation = ScreenOrientation.LandscapeLeft;
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Application.targetFrameRate = 60;
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;

            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-freshScreenshot") _screenshotPath = args[i + 1];

            BuildScene();
            ApplyQuality();
            if (_screenshotPath != null)
            {
                StartSession();
                _screenshotAt = Time.time + 1.7f;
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
            var ground = SceneBuilder.BuildGround();
            _bails = SceneBuilder.BuildStumps(ground, 0f, true);
            SceneBuilder.BuildStumps(ground, CricketScale.PitchLength, false);
            _bailVel = new Vector3[2];

            _batter = PlayerFigure.Create("Batter", new Color(0.08f, 0.32f, 0.62f),
                                          new Color(0.92f, 0.92f, 0.90f), new Color(0.62f, 0.42f, 0.30f),
                                          true, true, true);
            _batter.transform.position = new Vector3(-0.28f, 0f, 0.95f);
            _bowler = PlayerFigure.Create("Bowler", new Color(0.62f, 0.12f, 0.16f),
                                          new Color(0.92f, 0.92f, 0.90f), new Color(0.48f, 0.32f, 0.22f),
                                          false, false, false);
            _keeper = PlayerFigure.Create("Keeper", new Color(0.08f, 0.32f, 0.62f),
                                          new Color(0.92f, 0.92f, 0.90f), new Color(0.72f, 0.52f, 0.38f),
                                          false, true, false);
            _keeper.transform.position = new Vector3(0.15f, 0f, -3.4f);
            _slip = PlayerFigure.Create("Slip", new Color(0.08f, 0.32f, 0.62f),
                                        new Color(0.92f, 0.92f, 0.90f), new Color(0.55f, 0.38f, 0.26f),
                                        false, false, false);
            _slip.transform.position = new Vector3(1.7f, 0f, -4.1f);

            _ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _ball.name = "Ball";
            _ball.transform.localScale = Vector3.one * CricketScale.BallRadius * 2f * 1.6f; // slight visual exaggeration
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

        private void ApplyQuality()
        {
            _sun.shadows = _mediumQuality ? LightShadows.Soft : LightShadows.None;
            if (!_mediumQuality && Screen.width > 1600)
                Screen.SetResolution(1600, Mathf.RoundToInt(1600f * Screen.height / Screen.width), true);
        }

        private void StartSession()
        {
            _balls = _perfect = _good = _earlyLate = _misses = _edges = _bowledCount = _fours = _sixes = 0;
            _streak = _bestStreak = 0;
            _ballIndex = 0;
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
            ResetBails();
            _trail.Clear();
            float runStart = _spec.IsSpin ? 25.5f : 31f;
            _bowler.transform.position = new Vector3(0.55f, 0f, runStart);
            _bowler.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            SetBattingCamera(1f);
        }

        private void ResetBails()
        {
            _bailsFlying = false;
            for (int i = 0; i < _bails.Length; i++)
            {
                _bails[i].localPosition = new Vector3(i == 0 ? -0.0485f : 0.0485f,
                                                      CricketScale.StumpHeight + 0.012f, 0f);
                _bails[i].localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
        }

        private float RunUpDuration { get { return _spec != null && _spec.IsSpin ? 1.15f : 1.55f; } }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt > 0f) _fpsSmooth = Mathf.Lerp(_fpsSmooth, 1f / dt, 0.06f);
            _stateTime += dt;
            float t = Time.time;

            if (_screenshotAt > 0f && t >= _screenshotAt)
            {
                ScreenCapture.CaptureScreenshot(_screenshotPath);
                _screenshotAt = -1f;
                Invoke("QuitApp", 0.6f);
            }

            _keeper.PoseKeeper(t, _state == State.Dead ? 1f : 0f);
            _slip.PoseIdle(t + 2f);
            if (_shotAnim >= 0f)
            {
                _shotAnim += dt / 0.5f;
                float yaw = Mathf.Atan2(BattingModel.DirectionVector(_lastDir).x,
                                        BattingModel.DirectionVector(_lastDir).z) * Mathf.Rad2Deg;
                _batter.PoseShot(Mathf.Clamp01(_shotAnim), yaw, _shotType == ShotType.Loft,
                                 _shotType == ShotType.Defend, _foot == Footwork.FrontFoot);
                if (_shotAnim >= 1.15f) _shotAnim = -1f;
            }
            else if (_state != State.Menu) _batter.PoseBatterStance(t);
            else _batter.PoseBatterStance(t);

            switch (_state)
            {
                case State.Menu:
                    _bowler.transform.position = new Vector3(0.55f, 0f, 27f);
                    _bowler.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                    _bowler.PoseIdle(t);
                    _ball.transform.position = new Vector3(0.35f, 1.25f, 26.6f);
                    break;
                case State.RunUp: UpdateRunUp(dt); break;
                case State.Live: UpdateLive(dt); break;
                case State.Dead: UpdateDead(dt); break;
            }

            if (_bailsFlying)
                for (int i = 0; i < _bails.Length; i++)
                {
                    _bailVel[i] += Vector3.down * CricketScale.Gravity * dt;
                    _bails[i].position += _bailVel[i] * dt;
                    _bails[i].Rotate(420f * dt, 180f * dt, 0f);
                    if (_bails[i].position.y < 0.03f)
                        _bails[i].position = new Vector3(_bails[i].position.x, 0.03f, _bails[i].position.z);
                }

            HandleInput();
        }

        private void QuitApp() { Application.Quit(); }

        private void UpdateRunUp(float dt)
        {
            float runStart = _spec.IsSpin ? 25.5f : 31f;
            float releaseZ = CricketScale.ReleaseZ + 0.55f;
            float dur = RunUpDuration;
            float f = Mathf.Clamp01(_stateTime / dur);
            float ease = f * f * (3f - 2f * f);
            float z = Mathf.Lerp(runStart, releaseZ, ease);
            _bowler.transform.position = new Vector3(0.55f, 0f, z);
            if (f < 0.82f) _bowler.PoseRunUp(_stateTime * (_spec.IsSpin ? 1.5f : 2.1f));
            else _bowler.PoseDelivery((f - 0.82f) / 0.18f);
            _ball.transform.position = _bowler.transform.position + new Vector3(-0.2f, 1.45f, -0.35f);
            if (f >= 1f)
            {
                _state = State.Live;
                _stateTime = 0f;
                _ballTime = 0f;
                _audio.Whoosh();
            }
        }

        private void UpdateLive(float dt)
        {
            _bowler.PoseDelivery(1f);
            _ballTime += dt;
            if (!_freeBall)
            {
                _ball.transform.position = _traj.PositionAt(_ballTime);
                if (!_bounced && _ballTime >= _traj.TimeToBounce)
                {
                    _bounced = true;
                    _audio.Bounce();
                }
                if (!_shotTaken && _ballTime >= _traj.TimeToStumps)
                    ResolveNoShot();
            }
            else UpdateFreeBall(dt);
        }

        private void ResolveNoShot()
        {
            _balls++;
            _misses++;
            _streak = 0;
            bool hitsStumps = Mathf.Abs(_traj.StumpPos.x) <= CricketScale.StumpWidth / 2f + CricketScale.BallRadius
                              && _traj.StumpPos.y <= CricketScale.StumpHeight;
            if (hitsStumps)
            {
                _bowledCount++;
                _outcome = "BOWLED!";
                _outcomeColor = new Color(1f, 0.35f, 0.3f);
                _audio.Stumps();
                _bailsFlying = true;
                _bailVel[0] = new Vector3(-0.8f, 2.4f, -3.2f);
                _bailVel[1] = new Vector3(0.9f, 2.8f, -3.8f);
            }
            else
            {
                _outcome = "Beaten — no shot";
                _outcomeColor = new Color(1f, 0.8f, 0.4f);
            }
            ShowReadout("No shot");
            StartFreeBall(_traj.StumpPos, _traj.VelocityAt(_traj.TimeToStumps) * 0.55f);
            _state = State.Dead;
            _stateTime = 0f;
        }

        private void TakeShot(ShotDirection dir)
        {
            if (_state != State.Live || _shotTaken || _freeBall) return;
            _shotTaken = true;
            _lastDir = dir;
            _shotAnim = 0f;
            float errorMs = (_ballTime - _traj.TimeToContact) * 1000f;
            var result = BattingModel.Resolve(dir, _shotType, _foot, _spec.Band, errorMs,
                                              _spec.Seed * 31 + _ballIndex);
            _balls++;
            string gradeText = result.Grade == TimingGrade.Miss ? "Miss"
                : result.Grade + " (" + (errorMs >= 0 ? "+" : "") + Mathf.RoundToInt(errorMs) + " ms)";

            if (result.Grade == TimingGrade.Miss)
            {
                // Swing and a miss: ball carries on to stumps/keeper.
                _misses++;
                _streak = 0;
                _audio.Whoosh();
                bool hitsStumps = Mathf.Abs(_traj.StumpPos.x) <= CricketScale.StumpWidth / 2f + CricketScale.BallRadius
                                  && _traj.StumpPos.y <= CricketScale.StumpHeight;
                if (hitsStumps)
                {
                    _bowledCount++;
                    _outcome = "BOWLED — swing and a miss!";
                    _outcomeColor = new Color(1f, 0.35f, 0.3f);
                    _audio.Stumps();
                    _bailsFlying = true;
                    _bailVel[0] = new Vector3(-0.7f, 2.2f, -3f);
                    _bailVel[1] = new Vector3(0.8f, 2.6f, -3.6f);
                }
                else
                {
                    _outcome = "Swing and a miss";
                    _outcomeColor = new Color(1f, 0.8f, 0.4f);
                }
                ShowReadout(gradeText);
                _freeBall = true;
                _state = State.Dead;
                _stateTime = 0f;
                StartFreeBall(_ball.transform.position, _traj.VelocityAt(_ballTime));
                return;
            }

            if (result.Grade == TimingGrade.Perfect) { _perfect++; _streak++; }
            else if (result.Grade == TimingGrade.Good) { _good++; _streak++; }
            else { _earlyLate++; _streak = 0; }
            _bestStreak = Mathf.Max(_bestStreak, _streak);

            if (result.Edged)
            {
                _edges++;
                _outcome = "EDGED — taken behind!";
                _outcomeColor = new Color(1f, 0.55f, 0.3f);
                _audio.Edge();
            }
            else
            {
                _outcome = result.Grade == TimingGrade.Perfect ? "PERFECT — middled it!"
                         : result.Grade == TimingGrade.Good ? "Good contact"
                         : result.Grade + " — mistimed";
                _outcomeColor = result.Grade == TimingGrade.Perfect
                    ? new Color(0.45f, 1f, 0.55f) : Color.white;
                _audio.Bat(_shotType == ShotType.Defend ? 0.55f : 1f);
            }
            ShowReadout(gradeText + "  •  " + dir);
            _state = State.Dead;
            _stateTime = 0f;
            StartFreeBall(_traj.ContactPos, result.ExitVelocity);
        }

        private void ShowReadout(string timing)
        {
            _readout = Mathf.RoundToInt(_spec.SpeedKmh) + " km/h  •  " + _spec.MovementLabel +
                       "  •  " + _spec.Band + " (" + _spec.LengthFromStumps.ToString("0.0") + " m)  •  " + timing;
        }

        private void StartFreeBall(Vector3 pos, Vector3 vel)
        {
            _freeBall = true;
            _freeBounced = false;
            _ball.transform.position = pos;
            _freeVel = vel;
        }

        private void UpdateDead(float dt)
        {
            if (_freeBall) UpdateFreeBall(dt);
            // Ball-follow camera only while the ball is travelling into the outfield;
            // edges/beaten balls keep the batting camera.
            if (_stateTime < 2.6f && _ball.transform.position.z > 7f) FollowCamera(dt);
            if (_stateTime > 3.1f)
            {
                _ballIndex++;
                NextBall();
            }
        }

        private void UpdateFreeBall(float dt)
        {
            _freeVel += Vector3.down * CricketScale.Gravity * dt;
            Vector3 p = _ball.transform.position + _freeVel * dt;
            // Nets cage behind/around the batter stops edges and beaten balls.
            if (p.z < -4.35f) { p.z = -4.35f; _freeVel.z = Mathf.Abs(_freeVel.z) * 0.25f; }
            if (Mathf.Abs(p.x) > 3.05f && p.z < 6f && p.y < 3.4f)
            {
                p.x = Mathf.Sign(p.x) * 3.05f;
                _freeVel.x = -_freeVel.x * 0.22f;
            }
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
                _freeVel.x *= 0.82f;
                _freeVel.z *= 0.82f;
            }
            _ball.transform.position = p;

            float distFromCentre = Vector2.Distance(new Vector2(p.x, p.z),
                                                    new Vector2(0f, CricketScale.PitchLength / 2f));
            if (distFromCentre >= CricketScale.BoundaryRadius && _outcome.IndexOf("FOUR") < 0
                && _outcome.IndexOf("SIX") < 0)
            {
                if (_freeBounced) { _fours++; _outcome = "FOUR!"; }
                else { _sixes++; _outcome = "SIX!"; }
                _outcomeColor = new Color(0.5f, 0.95f, 1f);
                _audio.Crowd();
            }
        }

        private void SetBattingCamera(float snap)
        {
            Vector3 pos = new Vector3(2.1f, 3.4f, 27.5f);
            _cam.transform.position = Vector3.Lerp(_cam.transform.position, pos, snap);
            _cam.transform.LookAt(new Vector3(-0.1f, 0.75f, 1.5f));
        }

        private void FollowCamera(float dt)
        {
            Vector3 ball = _ball.transform.position;
            Vector3 desired = new Vector3(ball.x * 0.35f + 13f, 5.5f + ball.y * 0.25f,
                                          ball.z * 0.45f + 12f);
            _cam.transform.position = Vector3.Lerp(_cam.transform.position, desired, dt * 2.2f);
            Vector3 look = Vector3.Lerp(new Vector3(0f, 0.8f, 2f), ball, 0.75f);
            _cam.transform.LookAt(look);
        }

        // ---- Input: swipe = shot direction, buttons = shot type / footwork ----

        private void HandleInput()
        {
            if (_state == State.Menu) return;
            float buttonZone = Screen.height * 0.20f;
            for (int i = 0; i < Input.touchCount; i++)
            {
                var touch = Input.GetTouch(i);
                if (touch.phase == TouchPhase.Began && touch.position.y > buttonZone)
                {
                    _touchId = touch.fingerId;
                    _touchStart = touch.position;
                    _swipeFired = false;
                }
                else if (touch.fingerId == _touchId && !_swipeFired &&
                         (touch.phase == TouchPhase.Moved || touch.phase == TouchPhase.Ended))
                {
                    Vector2 delta = touch.position - _touchStart;
                    if (delta.magnitude > Screen.height * 0.07f)
                    {
                        _swipeFired = true;
                        TakeShot(BattingModel.DirectionFromSwipe(delta.x, delta.y));
                    }
                }
            }
            if (Input.GetMouseButtonDown(0) && Input.mousePosition.y > buttonZone)
            {
                _mouseDown = true;
                _mouseStart = Input.mousePosition;
                _swipeFired = false;
            }
            if (_mouseDown && !_swipeFired)
            {
                Vector2 delta = (Vector2)Input.mousePosition - _mouseStart;
                if (delta.magnitude > Screen.height * 0.07f)
                {
                    _swipeFired = true;
                    _mouseDown = false;
                    TakeShot(BattingModel.DirectionFromSwipe(delta.x, delta.y));
                }
            }
            if (Input.GetMouseButtonUp(0)) _mouseDown = false;

            // Keyboard fallback (editor/desktop testing): arrows/WASD combos.
            float kx = (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D) ? 1f : 0f)
                     - (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A) ? 1f : 0f);
            float ky = (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W) ? 1f : 0f)
                     - (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S) ? 1f : 0f);
            if ((kx != 0f || ky != 0f) && Input.anyKeyDown)
                TakeShot(BattingModel.DirectionFromSwipe(kx, ky));
        }

        // ---- IMGUI HUD ----

        private GUIStyle _title, _big, _mid, _small, _btn, _btnOn;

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
        }

        private void OnGUI()
        {
            EnsureStyles();
            float w = Screen.width, h = Screen.height;
            float u = h / 720f;

            if (_showFps)
            {
                _small.normal.textColor = Color.white;
                GUI.Label(new Rect(w - 150f * u, 8f * u, 140f * u, 30f * u),
                          Mathf.RoundToInt(_fpsSmooth) + " FPS", _small);
            }

            if (_state == State.Menu)
            {
                DrawPanel(new Rect(w * 0.5f - 330f * u, h * 0.10f, 660f * u, h * 0.80f));
                _title.normal.textColor = Color.white;
                GUI.Label(new Rect(w * 0.5f - 320f * u, h * 0.13f, 640f * u, 60f * u),
                          "FRESH TEST CRICKET", _title);
                _mid.normal.textColor = new Color(0.85f, 0.92f, 1f);
                GUI.Label(new Rect(w * 0.5f - 320f * u, h * 0.22f, 640f * u, 34f * u),
                          "Stage 1 — Batting Nets  •  v0.1.0", _mid);
                if (GUI.Button(new Rect(w * 0.5f - 170f * u, h * 0.32f, 340f * u, 64f * u),
                               "START NETS", _btn))
                    StartSession();
                if (GUI.Button(new Rect(w * 0.5f - 170f * u, h * 0.45f, 340f * u, 52f * u),
                               _showHelp ? "HIDE CONTROLS" : "CONTROLS HELP", _btn))
                    _showHelp = !_showHelp;
                if (GUI.Button(new Rect(w * 0.5f - 170f * u, h * 0.56f, 340f * u, 52f * u),
                               "QUALITY: " + (_mediumQuality ? "MEDIUM (shadows)" : "LOW (fast)"), _btn))
                {
                    _mediumQuality = !_mediumQuality;
                    ApplyQuality();
                }
                if (GUI.Button(new Rect(w * 0.5f - 170f * u, h * 0.67f, 340f * u, 52f * u),
                               "FPS COUNTER: " + (_showFps ? "ON" : "OFF"), _btn))
                    _showFps = !_showFps;
                if (_showHelp)
                {
                    _small.normal.textColor = Color.white;
                    GUI.Label(new Rect(w * 0.5f - 310f * u, h * 0.78f, 620f * u, h * 0.20f),
                        "Swipe = shot direction (8 ways). Buttons pick Defend/Normal/Loft and " +
                        "Front/Back foot. Front foot to full balls, back foot to short balls — " +
                        "wrong foot halves your timing window. Time the swipe as the ball reaches you.",
                        _small);
                }
                return;
            }

            // Session bar.
            DrawPanel(new Rect(10f * u, 8f * u, 620f * u, 46f * u));
            _small.normal.textColor = Color.white;
            GUI.Label(new Rect(20f * u, 14f * u, 610f * u, 36f * u),
                "Balls " + _balls + "  •  Perfect " + _perfect + "  •  Good " + _good +
                "  •  E/L " + _earlyLate + "  •  Miss " + _misses +
                "  •  Edge " + _edges + "  •  Bowled " + _bowledCount +
                "  •  4s " + _fours + "  •  6s " + _sixes +
                "  •  Streak " + _streak + "/" + _bestStreak, _small);

            if (_readout.Length > 0)
            {
                DrawPanel(new Rect(w * 0.5f - 430f * u, 56f * u, 860f * u, 40f * u));
                _mid.normal.textColor = Color.white;
                GUI.Label(new Rect(w * 0.5f - 430f * u, 60f * u, 860f * u, 34f * u), _readout, _mid);
            }
            if (_outcome.Length > 0)
            {
                _big.normal.textColor = _outcomeColor;
                GUI.Label(new Rect(w * 0.5f - 400f * u, h * 0.16f, 800f * u, 52f * u), _outcome, _big);
            }
            if (_state == State.RunUp)
            {
                _mid.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
                GUI.Label(new Rect(w * 0.5f - 300f * u, h * 0.16f, 600f * u, 36f * u),
                          "Bowler running in… get ready", _mid);
            }

            // Shot-type buttons (bottom-left), footwork (bottom-right).
            float bw = 168f * u, bh = 58f * u, by = h - bh - 14f * u;
            ShotButton(new Rect(14f * u, by, bw, bh), "DEFEND", ShotType.Defend);
            ShotButton(new Rect(14f * u + bw + 10f * u, by, bw, bh), "NORMAL", ShotType.Normal);
            ShotButton(new Rect(14f * u + (bw + 10f * u) * 2f, by, bw, bh), "LOFT", ShotType.Loft);
            FootButton(new Rect(w - 14f * u - bw * 2f - 10f * u, by, bw, bh), "FRONT FOOT", Footwork.FrontFoot);
            FootButton(new Rect(w - 14f * u - bw, by, bw, bh), "BACK FOOT", Footwork.BackFoot);

            if (GUI.Button(new Rect(w - 130f * u, 44f * u, 120f * u, 44f * u), "MENU", _btn))
            {
                _state = State.Menu;
                _readout = "";
                _outcome = "";
                SetBattingCamera(1f);
            }
            if (GUI.Button(new Rect(w - 260f * u, 44f * u, 120f * u, 44f * u), "RESET", _btn))
                StartSession();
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
