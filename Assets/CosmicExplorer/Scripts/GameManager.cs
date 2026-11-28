using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CosmicExplorer
{
    /// <summary>
    /// The game loop: title -> fly -> explore a destination -> info card -> quiz -> result,
    /// warping between zones, and the ending (credits + Andromeda) once everything is explored.
    /// Zones: 0 Solar System, 1 Deep Space (stars), 2 Galactic Centre, 3 Andromeda view.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager I { get; private set; }
        public static bool OrbitsPaused;

        public static readonly Vector3[] ZoneCenters =
        {
            Vector3.zero,
            new Vector3(0f, 0f, 6000f),
            new Vector3(0f, 0f, -6000f),
            new Vector3(15000f, 0f, 0f),
        };
        public static readonly string[] ZoneNames = { "Solar System", "Deep Space", "Galactic Centre", "Beyond the Milky Way" };

        public static int ZoneOf(Vector3 p)
        {
            int best = 0;
            float bd = float.MaxValue;
            for (int i = 0; i < ZoneCenters.Length; i++)
            {
                float d = (p - ZoneCenters[i]).sqrMagnitude;
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        public ShipController ship;
        public ChaseCamera chaseCamera;
        public UIManager ui;
        public Transform andromedaView;
        public Transform andromeda;
        public Transform introSite;
        public ArjunCharacter arjun;
        public string playerName = "Arjun";
        public string creditsName = "Vishnu Bargav";
        public string supportedBy = "Vishal";
        public float answerDelay = 1.4f;

        public enum State { Title, Flying, Info, Quiz, Result, End, Hangar, Log, Map, Cutscene, Telescope, Photo }
        public State Current { get; private set; }

        public Destination InRange { get; private set; }
        public Destination Active { get; private set; }
        public int ExploredCount
        {
            get
            {
                int n = 0;
                foreach (var d in Destination.All) if (!d.optional && explored.Contains(d.id)) n++;
                return n;
            }
        }
        public int Total
        {
            get
            {
                int n = 0;
                foreach (var d in Destination.All) if (!d.optional) n++;
                return n;
            }
        }
        public bool IsExplored(string id) => explored.Contains(id);
        public int CurrentZone => ZoneOf(ship.transform.position);

        readonly HashSet<string> explored = new HashSet<string>();
        public ProgressData Progress { get; private set; }
        public string Rank => Shop.RankFor(ExploredCount);
        ShipCustomizer customizer;
        NovaBot nova;
        Vector3 shipStartPos;
        AsteroidRun run;

        // ---------------- Demo video (autopilot + recorder, editor only) ----------------
        public static bool DemoMode { get; private set; }

        Destination Dest(string id)
        {
            foreach (var d in Destination.All) if (d.id == id) return d;
            return null;
        }

        IEnumerator DemoCut(Vector3 pos, Vector3 lookAt)
        {
            yield return ui.FadeBlack(1f, 0.5f);
            ship.Teleport(pos, Quaternion.LookRotation(lookAt - pos, Vector3.up));
            ship.SetVelocity(Vector3.zero);
            chaseCamera.Snap();
            yield return new WaitForSeconds(0.3f);
            yield return ui.FadeBlack(0f, 0.5f);
        }

        IEnumerator DemoFlyTo(string id, float cutIfFurther = 900f)
        {
            var d = Dest(id);
            if (d == null) yield break;
            Vector3 p = d.transform.position;
            float dist = Vector3.Distance(ship.transform.position, p);
            if (dist > cutIfFurther)
            {
                Vector3 dir = (ship.transform.position - p).normalized;
                dir = (dir + Vector3.up * 0.15f).normalized;
                yield return DemoCut(p + dir * (d.exploreRange + 320f), p);
            }
            ship.autopilot = true;
            float t = 0f;
            while (t < 40f && Current == State.Flying && InRange != d)
            {
                p = d.transform.position;
                float dd = Vector3.Distance(ship.transform.position, p);
                ship.autoTarget = p;
                float remaining = dd - d.exploreRange;
                ship.autoSpeed = remaining > 250f ? ship.boostSpeed : remaining > 60f ? ship.cruiseSpeed : 30f;
                t += Time.deltaTime;
                yield return null;
            }
            ship.autoSpeed = 0f;
            ship.autopilot = false;
        }

        IEnumerator DemoExplore(string id, bool quiz, float readTime = 8f)
        {
            var d = Dest(id);
            if (d == null) yield break;
            OpenInfo(d);
            yield return new WaitForSeconds(readTime);
            if (!quiz) { ReturnToFlight(); yield return new WaitForSeconds(1f); yield break; }
            StartQuiz();
            while (Current == State.Quiz)
            {
                yield return new WaitForSeconds(2.2f);
                if (Current != State.Quiz) break;
                Answer(Active.Info.quiz[qIndex].answer);
                yield return new WaitUntil(() => !answering);
            }
            yield return new WaitForSeconds(3.5f);
            if (Current == State.Result && !(ExploredCount >= Total)) ResultContinue();
            yield return new WaitForSeconds(1f);
        }

        IEnumerator RunDemo()
        {
            DemoMode = true;
            Progress = new ProgressData();
            explored.Clear();
            customizer.Apply(Progress);
            var cap = gameObject.AddComponent<DemoCapture>();
            EnterTitle();
            yield return new WaitForSeconds(3f);

            DemoCapture.LogMark("intro");
            StartCoroutine(Intro());
            yield return new WaitUntil(() => Current == State.Flying);
            yield return new WaitForSeconds(4f);

            DemoCapture.LogMark("earth");
            yield return DemoFlyTo("earth");
            yield return DemoExplore("earth", true, 9f);

            yield return DemoFlyTo("moon");
            yield return DemoExplore("moon", false, 5f);

            DemoCapture.LogMark("saturn");
            yield return DemoFlyTo("saturn", 600f);
            yield return DemoExplore("saturn", false, 7f);

            yield return DemoFlyTo("jupiter", 600f);
            yield return DemoExplore("jupiter", false, 5f);

            // Warp gate to Deep Space
            DemoCapture.LogMark("warp");
            WarpGate gate = null;
            foreach (var g in WarpGate.All) if (g.zone == 0 && g.targetZone == 1) gate = g;
            if (gate != null)
            {
                Vector3 gp = gate.transform.position, gf = gate.transform.forward;
                yield return DemoCut(gp - gf * 160f + Vector3.up * 8f, gp);
                ship.autopilot = true;
                float t = 0f;
                while (!warping && t < 15f) { ship.autoTarget = gp + gf * 60f; ship.autoSpeed = ship.cruiseSpeed; t += Time.deltaTime; yield return null; }
                ship.autopilot = false;
                yield return new WaitUntil(() => !warping);
                yield return new WaitForSeconds(4f);
            }

            DemoCapture.LogMark("deepspace");
            yield return DemoFlyTo("sirius", 1200f);
            yield return DemoExplore("sirius", false, 6f);
            yield return DemoFlyTo("scorpius", 700f);
            yield return DemoExplore("scorpius", false, 7f);
            yield return DemoFlyTo("betelgeuse", 700f);
            yield return DemoExplore("betelgeuse", false, 6f);
            yield return DemoFlyTo("pegasi_b", 700f);
            yield return DemoExplore("pegasi_b", false, 6f);

            // Finale: everything else counts as explored, cut to the black hole.
            DemoCapture.LogMark("blackhole");
            foreach (var d in Destination.All) if (d.id != "sgra") explored.Add(d.id);
            var bh = Dest("sgra");
            if (bh != null)
            {
                Vector3 c = bh.transform.position;
                yield return DemoCut(c + new Vector3(0f, 60f, 420f), c);
                yield return new WaitForSeconds(2f);
                yield return DemoFlyTo("sgra", 5000f);
                yield return DemoExplore("sgra", true, 8f);
                ResultContinue();
                yield return new WaitUntil(() => escaping);
                ship.autopilot = true;
                while (escaping)
                {
                    Vector3 away = ship.transform.position - c;
                    ship.autoTarget = ship.transform.position + away.normalized * 500f;
                    ship.autoSpeed = ship.controlsEnabled ? ship.boostSpeed : 0f;
                    yield return null;
                }
                ship.autopilot = false;
            }
            DemoCapture.LogMark("ending");
            yield return new WaitUntil(() => endScreenShown);
            yield return new WaitForSeconds(4f);
            cap.Stop();
            DemoMode = false;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        // ---------------- Ship health ----------------
        public float Hull { get; private set; } = 100f;
        float lastHitTime = -100f;

        public void ShipHitAsteroid(Vector3 rockPos, float reach)
        {
            if (Time.time - lastHitTime < 0.6f || warping || escaping || DemoMode) return;
            lastHitTime = Time.time;
            float speed = ship.Speed;
            int damage = Mathf.RoundToInt(Mathf.Clamp(speed * 0.25f, 2f, 60f));
            Hull = Mathf.Max(0f, Hull - damage);

            Vector3 away = ship.transform.position - rockPos;
            away = away.sqrMagnitude > 0.001f ? away.normalized : -ship.transform.forward;
            ship.transform.position = rockPos + away * (reach + 1.5f);
            ship.SetVelocity(Vector3.Reflect(ship.Velocity, away) * 0.3f);
            AudioManager.Play("wrong", 0.9f);
            ui.HitFlash();
            ui.Say($"CRASH! Hit an asteroid at {speed * 10f:0} km/s.  Hull -{damage}%", 2.5f);
            if (Hull <= 0f) StartCoroutine(HullBreach());
        }

        IEnumerator HullBreach()
        {
            warping = true;
            ship.controlsEnabled = false;
            yield return new WaitForSeconds(0.7f);
            ui.CancelHitFlash();
            yield return ui.FadeBlack(1f, 1f);
            ship.Teleport(shipStartPos, shipStartRot);
            ship.SetVelocity(Vector3.zero);
            chaseCamera.Snap();
            Hull = 100f;
            yield return ui.FadeBlack(0f, 1f);
            ship.controlsEnabled = true;
            warping = false;
            ui.Say("Nova: Hull breach! I towed us back to Earth and fixed the ship. Fly slowly through the asteroid belt!", 6f);
        }

        void RepairHull()
        {
            if (Hull < 100f && Time.time - lastHitTime > 4f) Hull = Mathf.Min(100f, Hull + 3f * Time.deltaTime);
        }
        bool escaping;
        bool endScreenShown;
        Quaternion shipStartRot;
        bool skipRequested;
        public bool SkipRequested => skipRequested;
        int qIndex, correct;
        bool answering, lastPassed, endStarted, warping;

        static readonly string[] Cheers =
        {
            "Brilliant! Your brain is bigger than Jupiter.",
            "Perfect score. The universe approves.",
            "Nailed it! Where to next, Captain?",
            "Correct on every one. You're a natural explorer.",
            "Mission complete. Onwards!"
        };

        void Awake()
        {
            I = this;
            OrbitsPaused = false;
        }

        void Start()
        {
            AudioManager.Ensure();
            EnsureStarrySky();
            foreach (var d in Destination.All) d.Info = GameData.Get(d.id);
            Progress = SaveSystem.Load();
            foreach (var id in Progress.explored) explored.Add(id);
            nova = FindAnyObjectByType<NovaBot>();
            run = FindAnyObjectByType<AsteroidRun>();
            if (arjun) arjun.gameObject.SetActive(false);
            shipStartPos = ship.transform.position;
            shipStartRot = ship.transform.rotation;
            customizer = ship.gameObject.AddComponent<ShipCustomizer>();
            customizer.Apply(Progress);
            ui.Build();
            EnterTitle();
#if UNITY_EDITOR
            string flag = System.IO.Path.Combine(DemoCapture.Folder, "demo.flag");
            if (System.IO.File.Exists(flag))
            {
                System.IO.File.Delete(flag);
                StartCoroutine(RunDemo());
            }
#endif
        }

        // Safety net: if the scene's star background lost its texture, load it again so space never turns grey.
        static void EnsureStarrySky()
        {
            var cam = Camera.main;
            if (cam) cam.backgroundColor = Color.black;
            var sky = RenderSettings.skybox;
            if (sky != null && sky.HasProperty("_MainTex") && sky.GetTexture("_MainTex") != null) return;
            var tex = Resources.Load<Texture2D>("SkyStars");
            var shader = Shader.Find("Skybox/Panoramic");
            if (tex == null || shader == null)
            {
                if (cam) cam.clearFlags = CameraClearFlags.SolidColor;
                return;
            }
            var m = new Material(shader);
            m.SetTexture("_MainTex", tex);
            m.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            m.SetFloat("_Mapping", 1f);
            m.SetFloat("_ImageType", 0f);
            m.SetFloat("_Exposure", 1f);
            RenderSettings.skybox = m;
            Debug.LogWarning("Cosmic Explorer: star background was missing, reloaded it.");
        }

        void Update()
        {
            switch (Current)
            {
                case State.Title:
                    if (GameInput.Down(KeyCode.Return) || GameInput.Down(KeyCode.Space)) StartGame();
                    else if (GameInput.Down(KeyCode.N)) NewGame();
                    break;
                case State.Cutscene:
                    if (GameInput.Down(KeyCode.Space) || GameInput.Down(KeyCode.Return) || GameInput.Down(KeyCode.Escape)) skipRequested = true;
                    break;
                case State.Hangar:
                    if (GameInput.Down(KeyCode.U) || GameInput.Down(KeyCode.Escape)) ReturnToFlight();
                    break;
                case State.Photo:
                    if (GameInput.Down(KeyCode.F) || GameInput.Down(KeyCode.Escape)) ExitPhotoMode();
                    else if (GameInput.Down(KeyCode.Space) || GameInput.Down(KeyCode.Return)) StartCoroutine(TakePhoto());
                    break;
                case State.Telescope:
                    if (GameInput.Down(KeyCode.H)) ui.TelescopeHint();
                    else if (GameInput.Down(KeyCode.Escape)) ui.TelescopeSkip();
                    break;
                case State.Log:
                    if (GameInput.Down(KeyCode.Tab) || GameInput.Down(KeyCode.Escape)) ReturnToFlight();
                    break;
                case State.Map:
                    if (GameInput.Down(KeyCode.M) || GameInput.Down(KeyCode.Escape)) ReturnToFlight();
                    break;
                case State.Flying:
                    RepairHull();
                    UpdateFlying();
                    break;
                case State.Info:
                    if (GameInput.Down(KeyCode.Space) || GameInput.Down(KeyCode.Return)) StartQuiz();
                    else if (GameInput.Down(KeyCode.Escape)) ReturnToFlight();
                    break;
                case State.Quiz:
                    if (!answering)
                        for (int i = 0; i < 4; i++)
                            if (GameInput.Down((KeyCode)((int)KeyCode.Alpha1 + i))) Answer(i);
                    break;
                case State.Result:
                    if (GameInput.Down(KeyCode.Space) || GameInput.Down(KeyCode.Return)) ResultContinue();
                    break;
                case State.End:
                    if (endScreenShown && GameInput.Down(KeyCode.Return)) KeepExploring();
                    break;
            }
        }

        // ---------------- Flow ----------------

        void EnterTitle()
        {
            Current = State.Title;
            ship.controlsEnabled = false;
            SetCursor(false);
            ui.ShowTitle(ExploredCount > 0, ExploredCount, Total);
        }

        public void NewGame()
        {
            SaveSystem.Reset();
            Progress = new ProgressData();
            explored.Clear();
            customizer.Apply(Progress);
            StartGame();
        }

        void SaveProgress()
        {
            Progress.explored = new List<string>(explored);
            SaveSystem.Save(Progress);
        }

        // ---------------- Hangar ----------------

        public void OpenHangar()
        {
            Current = State.Hangar;
            ship.controlsEnabled = false;
            OrbitsPaused = true;
            SetCursor(false);
            AudioManager.Play("click");
            ui.ShowHangar();
        }

        void OpenMenu(State s)
        {
            Current = s;
            ship.controlsEnabled = false;
            OrbitsPaused = true;
            SetCursor(false);
            AudioManager.Play("click");
            if (s == State.Log) ui.ShowLog(null);
            else ui.ShowMap();
        }

        public void BuyOrEquip(string id)
        {
            var item = Shop.Get(id);
            if (item == null) return;
            bool owned = Progress.owned.Contains(id);
            if (!owned)
            {
                if (item.requires != null && !Progress.owned.Contains(item.requires))
                {
                    AudioManager.Play("wrong");
                    ui.Say("Buy the previous engine upgrade first!", 3f);
                    return;
                }
                if (Progress.stardust < item.cost)
                {
                    AudioManager.Play("wrong");
                    ui.Say($"Not enough Stardust. You need {item.cost - Progress.stardust} more. Explore more worlds!", 3.5f);
                    return;
                }
                Progress.stardust -= item.cost;
                Progress.owned.Add(id);
                Unlock("shopper");
                AudioManager.Play("complete");
            }
            else AudioManager.Play("click");
            if (item.kind == "hull") Progress.hull = id;
            if (item.kind == "trail") Progress.trail = id;
            customizer.Apply(Progress);
            SaveProgress();
            ui.ShowHangar();
        }

        public void StartGame()
        {
            if (ExploredCount == 0) { StartCoroutine(Intro()); return; }
            BeginFlight();
        }

        // ---------------- Intro cutscene ----------------

        IEnumerator Wait(float seconds)
        {
            float t = 0f;
            while (t < seconds && !skipRequested) { t += Time.deltaTime; yield return null; }
        }

        IEnumerator Intro()
        {
            Current = State.Cutscene;
            skipRequested = false;
            ui.HideAll();
            ship.controlsEnabled = false;
            OrbitsPaused = true;
            SetCursor(false);
            yield return ui.FadeBlack(1f, 0.6f);

            Transform P(string n) => introSite != null ? introSite.Find(n) : null;
            if (introSite != null && arjun != null && P("ShipSpot") != null)
            {
                // --- Shot 1: the launch pad at night
                ship.Teleport(P("ShipSpot").position, P("ShipSpot").rotation);
                ship.SetVelocity(Vector3.zero);
                SetCockpitBoyVisible(false);
                arjun.gameObject.SetActive(true);
                arjun.transform.SetPositionAndRotation(P("ArjunStart").position, P("ArjunStart").rotation);
                chaseCamera.cinematic = true;
                chaseCamera.cinematicLook = null;
                chaseCamera.cinematicPos = P("Cam1").position;
                chaseCamera.SnapCinematic();
                ui.SetCinematic(true);
                yield return ui.FadeBlack(0f, 1.5f);
                ui.SetCaption("Planet Earth. A launch pad, late at night...");
                yield return Wait(3.5f);

                // --- Shot 2: Arjun gets his mission from Nova
                chaseCamera.cinematicLook = arjun.head;
                chaseCamera.cinematicPos = P("Cam2").position;
                ui.SetCaption($"This is {playerName}.");
                if (nova) { nova.followTarget = arjun.transform; nova.Appear(NovaBot.Mode.Follow); }
                yield return Wait(2f);
                ui.SetCaption("");
                ui.Say($"{playerName}! Mission Control has a job for us!", 3f);
                yield return Wait(3f);
                ui.Say("Explore every planet in the Solar System... and then the stars beyond!", 4f);
                ui.SetCaption("The mission: explore all the planets... and beyond.");
                yield return Wait(1.2f);
                yield return arjun.Wave(2f);
                ui.SetCaption($"{playerName}: \"Let's go, Nova!\"");
                yield return Wait(1.6f);

                // --- Shot 3: walk to the ship and climb in
                ui.SetCaption("");
                chaseCamera.cinematicPos = P("Cam3").position;
                yield return arjun.WalkTo(P("RampBottom").position);
                if (!skipRequested) AudioManager.Play("huss");
                yield return arjun.ClimbTo(P("RampTop").position, 1.8f);
                yield return arjun.WalkTo(P("Cockpit").position, 1.4f);
                arjun.gameObject.SetActive(false);
                SetCockpitBoyVisible(true);
                if (nova) { nova.followTarget = ship.transform; nova.followOffset = new Vector3(0, 0.8f, 0.6f); }
                yield return Wait(0.8f);
                if (nova) { nova.HideNow(); nova.followOffset = new Vector3(1.1f, 2.4f, 0.3f); }

                // --- Shot 4: countdown and liftoff
                chaseCamera.cinematicLook = null;
                chaseCamera.cinematicPos = P("Cam4").position;
                ui.SetCaption("3...");
                yield return Wait(1f);
                ui.SetCaption("2...");
                yield return Wait(1f);
                ui.SetCaption("1...");
                yield return Wait(1f);
                ui.SetCaption("LIFTOFF!");
                if (!skipRequested) AudioManager.Play("liftoff");
                float t = 0f;
                while (t < 2.5f && !skipRequested)
                {
                    t += Time.deltaTime;
                    ship.SetVelocity(Vector3.up * Mathf.Lerp(1f, 22f, t / 2.5f));
                    yield return null;
                }
                if (!skipRequested) AudioManager.Play("warp");
                t = 0f;
                Quaternion from = ship.transform.rotation;
                Quaternion to = Quaternion.LookRotation((ship.transform.forward + Vector3.up * 1.6f).normalized, Vector3.up);
                while (t < 2.2f && !skipRequested)
                {
                    t += Time.deltaTime;
                    ship.transform.rotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0, 1, t / 1.2f));
                    ship.SetVelocity(ship.transform.forward * Mathf.Lerp(25f, 260f, t / 2.2f));
                    chaseCamera.extraFov = Mathf.Lerp(0f, 20f, t / 2.2f);
                    yield return null;
                }
                ui.SetCaption("");
                yield return ui.FadeBlack(1f, 0.8f);
            }

            // Into space, near Earth.
            if (arjun) arjun.gameObject.SetActive(false);
            SetCockpitBoyVisible(true);
            if (nova) nova.HideNow();
            ship.Teleport(shipStartPos, shipStartRot);
            chaseCamera.cinematic = false;
            chaseCamera.cinematicLook = null;
            chaseCamera.extraFov = 0f;
            chaseCamera.Snap();
            ui.SetCinematic(false);
            skipRequested = false;
            BeginFlight();
            yield return ui.FadeBlack(0f, 1f);
        }

        void SetCockpitBoyVisible(bool v)
        {
            foreach (var r in ship.GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith("Boy_")) r.enabled = v;
        }

        IEnumerator Hover(Vector3 dir, float seconds)
        {
            float t = 0f;
            while (t < seconds && !skipRequested)
            {
                t += Time.deltaTime;
                ship.SetVelocity(dir * 3f);
                yield return null;
            }
        }

        void BeginFlight()
        {
            ui.HideAll();
            ReturnToFlight();
            AudioManager.Play("complete", 0.6f);
            if (ExploredCount > 0)
            {
                ui.Say($"Welcome back, {Rank} {playerName}! {ExploredCount} of {Total} stops explored. Let's keep going!", 5f);
                return;
            }
            ui.Say($"Welcome aboard, {playerName}! I'm Nova, your co-pilot.", 4f);
            ui.Say("Our mission: explore the Solar System, the stars beyond it, and the heart of the galaxy.", 5f);
            ui.Say("Fly close to a world and press E to explore it. Pass its quiz to earn Stardust!", 5f);
            ui.Say("Spend Stardust on ship upgrades in the hangar: press U. Follow the gold arrow. Let's go!", 5f);
        }

        public bool Paused { get; private set; }

        public void TogglePause()
        {
            Paused = !Paused;
            Time.timeScale = Paused ? 0f : 1f;
            AudioListener.pause = Paused;
            ui.ShowPause(Paused);
            SetCursor(!Paused);
        }

        /// <summary>Presenter shortcut: completes every stop except the finale.</summary>
        void PresenterUnlock()
        {
            foreach (var d in Destination.All)
                if (d.id != "sgra") explored.Add(d.id);
            AudioManager.Play("complete");
            ui.Say("Presenter mode: every stop except the black hole is complete. The Galactic Centre gate is open!", 5f);
        }

        // Presenter shortcut: complete everything except the black hole and warp right next to it.
        IEnumerator JumpToFinale()
        {
            Destination bh = null;
            foreach (var d in Destination.All) if (d.id == "sgra") bh = d;
            if (bh == null) yield break;
            PresenterUnlock();
            warping = true;
            ship.controlsEnabled = false;
            AudioManager.Play("warp");
            float t = 0f;
            while (t < 0.6f) { t += Time.deltaTime; ui.SetFlash(t / 0.6f); yield return null; }
            Vector3 pos = bh.transform.position + new Vector3(0f, 40f, 260f);
            ship.Teleport(pos, Quaternion.LookRotation(bh.transform.position - pos, Vector3.up));
            ship.SetVelocity(Vector3.zero);
            chaseCamera.Snap();
            t = 0f;
            while (t < 0.8f) { t += Time.deltaTime; ui.SetFlash(1f - t / 0.8f); yield return null; }
            ui.SetFlash(0f);
            ship.controlsEnabled = true;
            warping = false;
            ui.Say("Sagittarius A*, the black hole at the heart of the Milky Way. Fly closer and press E!", 6f);
        }

        void UpdateFlying()
        {
            if (GameInput.Down(KeyCode.P) || GameInput.Down(KeyCode.Escape)) { TogglePause(); return; }
            if (Paused || warping || escaping) return;
            if (GameInput.Down(KeyCode.F9)) PresenterUnlock();
            if (GameInput.Down(KeyCode.F10)) { StartCoroutine(JumpToFinale()); return; }
            if (GameInput.Down(KeyCode.U)) { OpenHangar(); return; }
            if (GameInput.Down(KeyCode.Tab)) { OpenMenu(State.Log); return; }
            if (GameInput.Down(KeyCode.M)) { OpenMenu(State.Map); return; }
            if (GameInput.Down(KeyCode.F)) { EnterPhotoMode(); return; }
            InRange = FindInRange();
            if (InRange != null && GameInput.Down(KeyCode.E)) OpenInfo(InRange);
        }

        Destination FindInRange()
        {
            Destination best = null;
            float bestScore = float.MaxValue;
            Vector3 p = ship.transform.position;
            foreach (var d in Destination.All)
            {
                float dist = Vector3.Distance(p, d.transform.position) - d.bodyRadius;
                if (dist > d.exploreRange) continue;
                float score = dist / d.exploreRange;
                if (score < bestScore) { bestScore = score; best = d; }
            }
            return best;
        }

        public void OpenInfo(Destination d)
        {
            if (d == null || d.Info == null) return;
            Active = d;
            Current = State.Info;
            ship.controlsEnabled = false;
            OrbitsPaused = true;
            chaseCamera.focus = d.Focus;
            chaseCamera.focusDistance = d.FocusDistance;
            if (d.constellation) d.constellation.Play();
            AudioManager.Play("explore");
            if (nova) nova.Appear(NovaBot.Mode.BesideCamera);
            if (!IsExplored(d.id)) ui.Say(d.Info != null && d.Info.kind == "challenge" ? "Ready to race? Fly through the rings and dodge the rocks!" : d.optional ? (d.constellation != null ? $"{d.DisplayName}, one of the 12 rashis! Look at its stars." : $"Ooh, {d.DisplayName}! A bonus moon. Check this out!") : NovaIntroLine(d), 4f);
            SetCursor(false);
            ui.ShowInfo(d.Info, IsExplored(d.id));
        }

        public void StartQuiz()
        {
            if (Active == null) return;
            if (Active.Info != null && Active.Info.kind == "challenge")
            {
                if (run == null) return;
                ReturnToFlight();
                run.Begin();
                return;
            }
            if (Active.optional || Active.Info.quiz == null || Active.Info.quiz.Length == 0) { CollectBonus(); return; }
            if (Current == State.Info && Active.constellation != null && !IsExplored(Active.id) && !Progress.telescopeDone.Contains(Active.id))
            {
                Current = State.Telescope;
                AudioManager.Play("click");
                ui.Say("Telescope time! Click a star, then the star it connects to. Draw the whole pattern!", 5f);
                ui.ShowTelescope(Active.constellation, Active.DisplayName, OnTelescopeDone);
                return;
            }
            Current = State.Quiz;
            AudioManager.Play("click");
            qIndex = 0;
            correct = 0;
            answering = false;
            ShowQuestion();
        }

        void CollectBonus()
        {
            if (Current != State.Info) return;
            if (explored.Add(Active.id))
            {
                Progress.stardust += 20;
                AudioManager.Play("complete", 0.7f);
                ui.Say($"{Active.DisplayName} added to your Explorer's Log! +20 Stardust", 3.5f);
                int moons = 0;
                foreach (var d in Destination.All)
                    if (d.optional && d.constellation == null && d.Info != null && d.Info.kind == "moon" && explored.Contains(d.id)) moons++;
                if (moons >= 6) Unlock("moon_collector");
                CheckRashis();
                SaveProgress();
            }
            ReturnToFlight();
        }

        void OnTelescopeDone(bool completed)
        {
            if (Active == null) return;
            if (completed)
            {
                Progress.stardust += 25;
                Progress.telescopeDone.Add(Active.id);
                Unlock("astronomer");
                SaveProgress();
                ui.Say("Beautiful! +25 Stardust for your star drawing. Now, quiz time!", 3.5f);
            }
            Current = State.Info;   // lets StartQuiz continue straight into the quiz
            ForceQuiz();
        }

        void ForceQuiz()
        {
            Current = State.Quiz;
            qIndex = 0;
            correct = 0;
            answering = false;
            ShowQuestion();
        }

        void ShowQuestion()
        {
            var quiz = Active.Info.quiz;
            ui.ShowQuestion(quiz[qIndex], qIndex, quiz.Length);
        }

        public void Answer(int choice)
        {
            if (Current != State.Quiz || answering) return;
            answering = true;
            var q = Active.Info.quiz[qIndex];
            if (choice == q.answer) correct++;
            AudioManager.Play(choice == q.answer ? "correct" : "wrong");
            ui.ShowAnswerFeedback(choice, q.answer);
            StartCoroutine(NextAfterDelay());
        }

        IEnumerator NextAfterDelay()
        {
            yield return new WaitForSeconds(answerDelay);
            answering = false;
            qIndex++;
            if (qIndex < Active.Info.quiz.Length) ShowQuestion();
            else FinishQuiz();
        }

        void FinishQuiz()
        {
            Current = State.Result;
            int total = Active.Info.quiz.Length;
            lastPassed = correct == total;
            string rankBefore = Rank;
            bool firstTime = lastPassed && explored.Add(Active.id);
            int reward = 0;
            if (lastPassed) reward = firstTime ? (Progress.failed.Contains(Active.id) ? 100 : 150) : 10;
            else if (!Progress.failed.Contains(Active.id)) Progress.failed.Add(Active.id);
            Progress.stardust += reward;
            string rankUp = Rank != rankBefore ? Rank : null;
            if (firstTime) CheckExploreAchievements(Active.id, !Progress.failed.Contains(Active.id));
            SaveProgress();
            AudioManager.Play(lastPassed ? "complete" : "wrong");
            ui.ShowResult(lastPassed, correct, total, Active.DisplayName, firstTime, ExploredCount, Total, reward, rankUp);
        }

        public void ResultContinue()
        {
            if (Current != State.Result) return;
            if (lastPassed)
            {
                if (ExploredCount >= Total && !endStarted) { StartCoroutine(EscapeThenEnd()); return; }
                ReturnToFlight();
                ui.Say(Cheers[Random.Range(0, Cheers.Length)], 3.5f);
                if (AllExploredInZone(CurrentZone))
                    ui.Say($"The {ZoneNames[CurrentZone]} is complete! Follow the arrow to the warp gate.", 5f);
            }
            else
            {
                OpenInfo(Active);
                ui.Say("No worries! Read the facts again, then press Space to retry.", 4f);
            }
        }

        // ---------------- Achievements & secrets ----------------

        public void Unlock(string id)
        {
            if (Progress == null || Progress.achievements.Contains(id)) return;
            Progress.achievements.Add(id);
            SaveProgress();
            AudioManager.Play("complete", 0.7f);
            ui.ShowAchievement(Achievements.Title(id));
        }

        static readonly string[] Rashis = { "aries", "taurus", "gemini", "cancer", "leo", "virgo", "libra",
            "scorpius", "sagittarius", "capricornus", "aquarius", "pisces" };

        void CheckRashis()
        {
            foreach (var r in Rashis) if (!IsExplored(r)) return;
            Unlock("rashi_master");
        }

        void CheckExploreAchievements(string id, bool firstTry)
        {
            CheckRashis();
            Unlock("first_steps");
            if (id == "moon") Unlock("moonwalker");
            if (id == "saturn") Unlock("ring_master");
            if (id == "sgra") Unlock("event_horizon");
            if (firstTry) { Progress.perfectCount++; if (Progress.perfectCount >= 5) Unlock("perfect_mind"); }
            bool allPlanets = true;
            foreach (var p in new[] { "mercury", "venus", "earth", "mars", "jupiter", "saturn", "uranus", "neptune" })
                if (!IsExplored(p)) allPlanets = false;
            if (allPlanets) Unlock("planet_hunter");
            int consts = 0;
            foreach (var d in Destination.All)
                if (d.constellation != null && IsExplored(d.id)) consts++;
            if (consts >= 3) Unlock("star_gazer");
            if (ExploredCount >= Total) Unlock("cosmic_legend");
        }

        public void FoundSecret(SecretSpot s)
        {
            if (Progress.secrets.Contains(s.id)) return;
            Progress.secrets.Add(s.id);
            Progress.stardust += 100;
            SaveProgress();
            AudioManager.Play("explore");
            ui.Say(s.message + "  (+100 Stardust)", 7f);
            Unlock("secret_finder");
            if (Progress.secrets.Count >= 3) Unlock("treasure_hunter");
        }

        // ---------------- Photo mode ----------------

        void EnterPhotoMode()
        {
            Current = State.Photo;
            ship.controlsEnabled = false;
            chaseCamera.StartPhotoMode();
            ui.SetPhotoMode(true);
            SetCursor(true);
        }

        void ExitPhotoMode()
        {
            chaseCamera.photoMode = false;
            ui.SetPhotoMode(false);
            ReturnToFlight();
        }

        IEnumerator TakePhoto()
        {
            ui.SetPhotoHintVisible(false);
            yield return new WaitForEndOfFrame();
            string dir = System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyPictures), "CosmicExplorer");
            System.IO.Directory.CreateDirectory(dir);
            string path = System.IO.Path.Combine(dir, "photo_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png");
            ScreenCapture.CaptureScreenshot(path);
            yield return null;
            yield return null;
            ui.SetPhotoHintVisible(true);
            AudioManager.Play("click");
            ui.Say("Photo saved to your Pictures folder, in CosmicExplorer.", 3f);
            Unlock("photographer");
        }

        static string NovaIntroLine(Destination d)
        {
            string n = d.DisplayName;
            switch (d.Info != null ? d.Info.kind : "")
            {
                case "constellation": return $"Look at those stars, {I.playerName}! Together they make {n}. Let me tell you about it.";
                case "star": return $"Wow, {n}! This star has an amazing story. Listen up!";
                case "blackhole": return $"Careful, {I.playerName}... this is {n}. Here's what makes it so extreme.";
                case "region": return $"Welcome to {n}! Here's what's going on out here.";
                default: return $"Welcome to {n}! Let me tell you all about it.";
            }
        }

        // After the ending: fly home to the Solar System and keep exploring the bonus stops.
        public void KeepExploring()
        {
            endScreenShown = false;
            ReturnToFlight();
            ship.Teleport(shipStartPos, shipStartRot);
            ship.SetVelocity(Vector3.zero);
            chaseCamera.Snap();
            ui.Say("Free exploring! Every gate is open. Find the bonus moons, the 12 rashis and the hidden secrets.", 7f);
        }

        static readonly string[] WarpFacts =
        {
            "Light from the Sun takes about 8 minutes to reach Earth.",
            "One million Earths could fit inside the Sun.",
            "A day on Venus is longer than its year.",
            "There are more stars in the universe than grains of sand on all of Earth's beaches.",
            "Neutron stars are so dense that a teaspoon of one would weigh about a billion tonnes.",
            "Saturn is so light for its size that it would float in a giant bathtub of water.",
            "Footprints left on the Moon will last for millions of years, because there is no wind.",
            "Jupiter's Great Red Spot is a storm bigger than Earth.",
            "The Milky Way has between 100 and 400 billion stars.",
            "Space is completely silent, because there is no air to carry sound.",
            "Astronomers have found more than 5,000 planets orbiting other stars.",
            "The International Space Station circles Earth about 16 times a day.",
            "Chandrayaan-3 made India the first country to land near the Moon's south pole, in 2023.",
            "Mangalyaan made India the first country to reach Mars orbit on its first try, in 2014.",
            "A year on Neptune lasts about 165 Earth years.",
            "The Andromeda Galaxy will merge with the Milky Way in about 4.5 billion years.",
            "Olympus Mons on Mars is about three times taller than Mount Everest.",
            "The Sun makes up about 99.8% of all the mass in the Solar System.",
        };

        // ---------------- Asteroid Run ----------------

        public string BestRunText()
        {
            float best = PlayerPrefs.GetFloat("ce_best_run", 0f);
            return best > 0f ? $"Your best time: {best:0.0} seconds" : "No record yet. Can you finish in under 45 seconds?";
        }

        public void OnAsteroidRunFinished(bool completed, float time, float limit, string why)
        {
            if (!completed) { ui.Say(why + " Fly back to the start beacon to try again.", 4f); return; }
            float best = PlayerPrefs.GetFloat("ce_best_run", 0f);
            bool record = best <= 0f || time < best;
            if (record) { PlayerPrefs.SetFloat("ce_best_run", time); PlayerPrefs.Save(); }
            if (time <= limit)
            {
                bool first = explored.Add("asteroidrun");
                int reward = first ? 100 : 25;
                Progress.stardust += reward;
                AudioManager.Play("complete");
                Unlock("rock_dodger");
                ui.Say($"Finished in {time:0.0} seconds{(record ? ", a new record" : "")}! +{reward} Stardust", 5f);
                SaveProgress();
            }
            else
            {
                AudioManager.Play("wrong");
                ui.Say($"You finished in {time:0.0} seconds. Beat {limit:0} seconds to win Stardust. Try again!", 5f);
            }
        }

        // ---------------- Black hole escape ----------------

        IEnumerator EscapeThenEnd()
        {
            endStarted = true;
            Destination bh = null;
            foreach (var d in Destination.All) if (d.id == "sgra") bh = d;
            if (bh == null) { StartCoroutine(EndSequence()); yield break; }

            ReturnToFlight();
            InRange = null;
            escaping = true;
            Vector3 c = bh.transform.position;
            Vector3 dir = ship.transform.position - c;
            dir.y = 0f;
            dir = dir.sqrMagnitude > 1f ? dir.normalized : Vector3.back;
            const float startDist = 130f, safeDist = 520f;
            ship.Teleport(c + dir * startDist, Quaternion.LookRotation(dir, Vector3.up));
            ship.SetVelocity(Vector3.zero);
            chaseCamera.Snap();
            AudioManager.Play("wrong");
            ui.Say("Uh oh! The black hole's gravity has caught us! Hold W and Shift to boost away!", 5f);

            float pull = ship.boostSpeed * 0.72f;
            float t = 0f;
            while (true)
            {
                float dt = Time.deltaTime;
                t += dt;
                Vector3 off = ship.transform.position - c;
                float dist = off.magnitude;
                float strength = Mathf.SmoothStep(0f, 1f, t / 1.5f);
                ship.transform.position -= off.normalized * pull * strength * dt;
                chaseCamera.extraFov = Mathf.Lerp(30f, 0f, (dist - 40f) / (safeDist - 40f));

                float prog = Mathf.Clamp01((dist - startDist) / (safeDist - startDist));
                int bars = Mathf.RoundToInt(prog * 20f);
                ui.SetChallenge("ESCAPE THE BLACK HOLE!   [" + new string('|', bars) + new string('.', 20 - bars) + "]   Hold W + Shift",
                    Color.Lerp(new Color(1f, 0.35f, 0.25f), new Color(0.5f, 1f, 0.6f), prog));

                if (dist < 45f)
                {
                    AudioManager.Play("boost");
                    ui.Say("Nova: Emergency thrusters! Point away from the black hole and BOOST!", 3.5f);
                    ship.Teleport(c + off.normalized * startDist, Quaternion.LookRotation(off.normalized, Vector3.up));
                    ship.SetVelocity(Vector3.zero);
                    chaseCamera.Snap();
                    pull *= 0.85f;
                    t = 0f;
                }
                if (dist >= safeDist) break;
                yield return null;
            }

            ui.SetChallenge("", Color.white);
            chaseCamera.extraFov = 0f;
            AudioManager.Play("complete");
            Unlock("escape_artist");
            ui.Say("WE MADE IT! We escaped the black hole!", 3f);
            yield return new WaitForSeconds(3f);
            escaping = false;
            StartCoroutine(EndSequence());
        }

        public void ReturnToFlight()
        {
            if (nova) nova.Leave();
            ui.HideAll();
            Active = null;
            chaseCamera.focus = null;
            ship.controlsEnabled = true;
            OrbitsPaused = false;
            Current = State.Flying;
            SetCursor(true);
        }

        // ---------------- Progress helpers ----------------

        public bool AllExploredInZone(int zone)
        {
            foreach (var d in Destination.All)
                if (!d.optional && d.Zone == zone && !IsExplored(d.id)) return false;
            return true;
        }

        /// <summary>True when everything outside the given zone is explored.</summary>
        public bool AllExploredExcept(int zone)
        {
            foreach (var d in Destination.All)
                if (!d.optional && d.Zone != zone && !IsExplored(d.id)) return false;
            return true;
        }

        public Destination NearestUnexplored(int zone)
        {
            Destination best = null;
            float bestD = float.MaxValue;
            Vector3 p = ship.transform.position;
            foreach (var d in Destination.All)
            {
                if (d.optional || IsExplored(d.id) || d.Zone != zone) continue;
                float dist = Vector3.Distance(p, d.transform.position);
                if (dist < bestD) { bestD = dist; best = d; }
            }
            return best;
        }

        /// <summary>Where the gold arrow points: the nearest unexplored stop here, or the right warp gate.</summary>
        public bool GetNextTarget(out string name, out Vector3 position, out Destination dest)
        {
            int zone = CurrentZone;
            dest = NearestUnexplored(zone);
            if (dest != null)
            {
                name = dest.DisplayName;
                position = dest.transform.position;
                return true;
            }
            WarpGate bestGate = null;
            foreach (var g in WarpGate.All)
            {
                if (g.zone != zone || !g.IsOpen || AllExploredInZone(g.targetZone)) continue;
                // Prefer the gate that leads deeper (higher zone number).
                if (bestGate == null || g.targetZone > bestGate.targetZone) bestGate = g;
            }
            if (bestGate != null)
            {
                name = bestGate.label;
                position = bestGate.transform.position;
                return true;
            }
            name = null;
            position = default;
            return false;
        }

        // ---------------- Warp ----------------

        public void Warp(WarpGate gate)
        {
            if (warping || gate.exit == null) return;
            StartCoroutine(WarpRoutine(gate));
        }

        IEnumerator WarpRoutine(WarpGate gate)
        {
            warping = true;
            ship.controlsEnabled = false;
            AudioManager.Play("warp");
            float t = 0f;
            while (t < 1.1f)
            {
                t += Time.deltaTime;
                ship.SetVelocity(ship.transform.forward * Mathf.Lerp(ship.cruiseSpeed, 900f, t / 1.1f));
                chaseCamera.extraFov = Mathf.Lerp(0f, 45f, t / 1.1f);
                ui.SetFlash(Mathf.Clamp01((t - 0.6f) / 0.5f));
                yield return null;
            }
            ship.Teleport(gate.exit.position, gate.exit.rotation);
            chaseCamera.Snap();
            t = 0f;
            while (t < 0.8f)
            {
                t += Time.deltaTime;
                chaseCamera.extraFov = Mathf.Lerp(45f, 0f, t / 0.8f);
                ui.SetFlash(1f - t / 0.8f);
                yield return null;
            }
            ui.SetFlash(0f);
            chaseCamera.extraFov = 0f;
            Unlock("warp_speed");
            ship.controlsEnabled = true;
            warping = false;
            if (!string.IsNullOrEmpty(gate.arrivalMessage)) ui.Say(gate.arrivalMessage, 6f);
        }

        // ---------------- Ending ----------------

        IEnumerator EndSequence()
        {
            endStarted = true;
            Current = State.End;
            ship.controlsEnabled = false;
            OrbitsPaused = false;
            chaseCamera.focus = null;
            SetCursor(false);
            ui.HideAll();

            ui.Say($"You did it, {playerName}! Every world, every star, even the black hole!", 5f);
            yield return new WaitForSeconds(3f);

            // Credits
            yield return ui.FadeBlack(1f, 1.5f);
            string credits =
                "COSMIC EXPLORER\n\n\n" +
                $"Created by\n{creditsName}\n\n\n" +
                $"Supported by\n{supportedBy}\n\n\n" +
                "Starring\nArjun the Explorer\nNova the Robot Co-pilot\n\n\n" +
                "3D models made in Blender\nGame built in Unity\n\n\n" +
                "Destinations explored\nThe Sun, 8 planets, the Moon, Pluto,\nthe Asteroid Belt and the Kuiper Belt,\n6 famous stars, 2 exoplanets,\n5 constellations and Sagittarius A*\n\n\n" +
                "Thank you for playing!";
            yield return ui.RollCredits(credits, 20f);

            // Post-credits: Andromeda
            if (andromedaView != null)
            {
                ship.Teleport(andromedaView.position, andromedaView.rotation);
                ship.SetVelocity(ship.transform.forward * 6f);
                chaseCamera.focus = andromeda;
                chaseCamera.focusDistance = 30f;
                chaseCamera.Snap();
            }
            yield return ui.FadeBlack(0f, 2f);
            ui.Say("Wait... what's that glowing swirl?", 3.5f);
            ui.Say("It's the Andromeda Galaxy, 2.5 million light-years away, with about a trillion stars!", 5.5f);
            ui.Say("Our next adventure starts there...", 4f);
            yield return new WaitForSeconds(14f);
            ui.ShowEnd(playerName);
            endScreenShown = true;
            SetCursor(false);
        }

        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        static void SetCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
