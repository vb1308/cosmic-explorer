using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace CosmicExplorer
{
    /// <summary>
    /// Builds the entire UI from code at runtime, so nothing has to be set up by hand
    /// in the editor: HUD, destination markers, Nova's messages, info card, quiz,
    /// result, title and end screens.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        static readonly Color PanelColor = new Color(0.03f, 0.06f, 0.13f, 0.9f);
        static readonly Color Accent = new Color(0.45f, 0.82f, 1f);
        static readonly Color Gold = new Color(1f, 0.82f, 0.35f);
        static readonly Color Good = new Color(0.35f, 0.9f, 0.5f);
        static readonly Color Bad = new Color(1f, 0.4f, 0.4f);
        static readonly Color ButtonColor = new Color(0.12f, 0.24f, 0.42f, 0.95f);

        GameManager gm;
        Font font;
        RectTransform root;
        Camera cam;

        // HUD
        GameObject hud;
        Text hudExplored, hudSpeed, hudNext, prompt, hudRank, hudHull;
        GameObject hangarPanel, logPanel, mapPanel;
        RectTransform logList, mapArea;
        Text logTitle, logBody, mapTitle;
        Sprite dotSprite, ringSprite, arrowSprite;
        Text hangarStardust;
        Transform hangarList;
        Image toastBox;
        Text toastText;
        readonly Queue<(string text, float dur)> sayQueue = new Queue<(string, float)>();
        float sayTimer;

        // Markers
        RectTransform markerLayer;
        readonly Dictionary<Destination, Text> markers = new Dictionary<Destination, Text>();
        RectTransform starLayer;
        RectTransform arrow;
        Image flash, fade;
        GameObject creditsPanel, pausePanel;
        Canvas canvas;
        Text pauseAchievements;
        Image achBox;
        Text achText;
        readonly Queue<string> achQueue = new Queue<string>();
        float achTimer;
        Text photoHint;
        // telescope
        GameObject telePanel;
        RectTransform teleArea, teleLines;
        Text teleTitle, teleStatus;
        ConstellationViewer teleCv;
        Action<bool> teleDone;
        readonly List<RectTransform> teleStars = new List<RectTransform>();
        readonly HashSet<int> teleDrawn = new HashSet<int>();
        int teleSelected = -1;
        bool teleFinished;
        RectTransform barTop, barBottom;
        Text caption, skipHint;
        public bool IsTalking => sayTimer > 0f || revealing;
        bool revealing;
        Coroutine revealRoutine;
        Text creditsText;
        Text arrowLabel;
        readonly List<(Transform star, Text label)> starLabels = new List<(Transform, Text)>();
        readonly List<(ConstellationViewer cv, Text label)> constellationLabels = new List<(ConstellationViewer, Text)>();
        readonly List<(SkyObject obj, Text label)> skyLabels = new List<(SkyObject, Text)>();

        // Panels
        GameObject titlePanel, infoPanel, quizPanel, resultPanel, endPanel;
        Text infoTitle, infoSub, infoStats, infoFacts, infoNote, infoStartText;
        Text quizProgress, quizQuestion, quizFeedback;
        readonly Button[] quizButtons = new Button[4];
        readonly Text[] quizButtonTexts = new Text[4];
        Text resultTitle, resultBody;
        Text resultButtonText;
        Text endBody, titleStart;

        // ------------------------------------------------------------------
        public void Build()
        {
            gm = GameManager.I;
            cam = Camera.main;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            EnsureEventSystem();

            var cgo = new GameObject("UI Canvas", typeof(RectTransform));
            canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            cgo.AddComponent<GraphicRaycaster>();
            root = (RectTransform)cgo.transform;

            markerLayer = NewRect("Markers", root);
            Stretch(markerLayer, 0);
            foreach (var d in Destination.All)
            {
                var t = Txt(markerLayer, "", 22, Accent, TextAnchor.LowerCenter);
                t.rectTransform.sizeDelta = new Vector2(400, 60);
                t.rectTransform.pivot = new Vector2(0.5f, 0f);
                markers[d] = t;
            }

            starLayer = NewRect("Star Names", root);
            Stretch(starLayer, 0);
            foreach (var cv in FindObjectsByType<ConstellationViewer>(FindObjectsSortMode.None))
            {
                if (cv.starNames != null)
                    for (int i = 0; i < cv.stars.Length && i < cv.starNames.Length; i++)
                    {
                        var t = Txt(starLayer, cv.starNames[i], 19, new Color(0.8f, 0.9f, 1f, 0.85f), TextAnchor.UpperCenter, FontStyle.Italic);
                        t.rectTransform.sizeDelta = new Vector2(240, 40);
                        t.rectTransform.pivot = new Vector2(0.5f, 1f);
                        starLabels.Add((cv.stars[i], t));
                    }
                var title = Txt(starLayer, cv.constellationName, 34, new Color(0.55f, 0.82f, 1f, 0.9f), TextAnchor.MiddleCenter, FontStyle.Bold);
                title.rectTransform.sizeDelta = new Vector2(600, 60);
                constellationLabels.Add((cv, title));
            }

            foreach (var so in SkyObject.All)
            {
                var t = Txt(starLayer, $"<b>{so.displayName}</b>\n<i><size=17>{so.description}</size></i>", 21,
                    new Color(0.85f, 0.88f, 1f, 0.75f), TextAnchor.UpperCenter);
                t.rectTransform.sizeDelta = new Vector2(420, 70);
                t.rectTransform.pivot = new Vector2(0.5f, 1f);
                skyLabels.Add((so, t));
            }

            BuildHud();
            BuildArrow();
            BuildInfo();
            BuildQuiz();
            BuildResult();
            BuildEnd();
            BuildTitle();
            BuildCinematic();
            BuildTelescope();
            BuildAchievementBanner();
            BuildOverlays();
            BuildPause();
            BuildHangar();
            BuildLog();
            BuildMap();
            HideAll();
        }

        void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            es.AddComponent<InputSystemUIInputModule>();
#else
            es.AddComponent<StandaloneInputModule>();
#endif
        }

        // ------------------------------------------------------------------ builders
        void BuildHud()
        {
            hud = NewRect("HUD", root).gameObject;
            Stretch((RectTransform)hud.transform, 0);

            var box = Box("Status", hud.transform, new Color(0.03f, 0.06f, 0.13f, 0.65f));
            Place(box.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(30, -30), new Vector2(420, 225));
            var v = Vertical(box.gameObject, 24, 8);
            v.padding = new RectOffset(24, 24, 18, 18);
            Txt(box.transform, "COSMIC EXPLORER", 22, Accent, TextAnchor.MiddleLeft, FontStyle.Bold);
            hudExplored = Txt(box.transform, "", 34, Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            hudRank = Txt(box.transform, "", 24, new Color(0.75f, 0.9f, 1f), TextAnchor.MiddleLeft);
            hudSpeed = Txt(box.transform, "", 24, Color.white, TextAnchor.MiddleLeft);
            hudHull = Txt(box.transform, "", 24, Color.white, TextAnchor.MiddleLeft);

            hudNext = Txt(hud.transform, "", 28, Color.white, TextAnchor.UpperCenter);
            Place(hudNext.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -36), new Vector2(1000, 50));

            var cross = Txt(hud.transform, "+", 34, new Color(1, 1, 1, 0.6f), TextAnchor.MiddleCenter);
            Place(cross.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60, 60));

            prompt = Txt(hud.transform, "", 38, Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            Place(prompt.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(1200, 60));

            toastBox = Box("Nova", root, new Color(0.03f, 0.06f, 0.13f, 0.85f));
            Place(toastBox.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 230), new Vector2(1100, 110));
            toastBox.gameObject.AddComponent<Outline>().effectColor = new Color(Accent.r, Accent.g, Accent.b, 0.6f);
            toastText = Txt(toastBox.transform, "", 30, Color.white, TextAnchor.MiddleCenter);
            Stretch(toastText.rectTransform, 30);
            toastBox.gameObject.SetActive(false);

            var help = Txt(hud.transform,
                "Mouse steer   W/S thrust   Shift boost   E explore   M map   Tab log   U hangar   F photo   Esc pause",
                20, new Color(1, 1, 1, 0.55f), TextAnchor.LowerLeft);
            Place(help.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(30, 24), new Vector2(1400, 40));
        }

        static Sprite CircleSprite(bool ring)
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = ring ? Mathf.Clamp01(1f - Mathf.Abs(r - 0.97f) * n * 0.5f) : Mathf.Clamp01((1f - r) * n * 0.5f);
                    px[y * n + x] = new Color(1, 1, 1, a);
                }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        static void ClearChildren(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                var c = t.GetChild(i);
                c.SetParent(null, false);
                Destroy(c.gameObject);
            }
        }

        // ---------------- Explorer's Log ----------------
        void BuildLog()
        {
            var bg = Box("Explorer's Log", root, PanelColor);
            Place(bg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1560, 940));
            bg.gameObject.AddComponent<Outline>().effectColor = new Color(Accent.r, Accent.g, Accent.b, 0.7f);
            logPanel = bg.gameObject;

            logTitle = Txt(bg.transform, "", 46, Accent, TextAnchor.MiddleLeft, FontStyle.Bold);
            Place(logTitle.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(50, -24), new Vector2(1400, 70));

            logList = NewRect("List", bg.transform);
            Place(logList, new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -110), new Vector2(470, 780));
            var v = logList.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 4; v.childControlHeight = true; v.childControlWidth = true;
            v.childForceExpandHeight = false; v.childForceExpandWidth = true;

            logBody = Txt(bg.transform, "", 27, Color.white, TextAnchor.UpperLeft);
            Place(logBody.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(550, -110), new Vector2(960, 760));

            var hint = Txt(bg.transform, "Tab or Esc to close", 22, new Color(1, 1, 1, 0.5f), TextAnchor.MiddleRight);
            Place(hint.rectTransform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-40, 18), new Vector2(500, 40));
        }

        public void ShowLog(string selectedId)
        {
            HideAll();
            logPanel.SetActive(true);
            logTitle.text = $"EXPLORER'S LOG     <size=30><color=#FFD15A>{gm.ExploredCount} / {gm.Total} explored</color></size>";
            ClearChildren(logList);

            var dests = new List<Destination>(Destination.All);
            dests.Sort((a, b) => GameData.OrderOf(a.id).CompareTo(GameData.OrderOf(b.id)));
            Destination selected = null;
            foreach (var d in dests)
            {
                bool done = gm.IsExplored(d.id);
                string id = d.id;
                var b = Btn(logList, done ? d.DisplayName : "???   (not explored yet)", () => ShowLog(id), out var t);
                b.GetComponent<LayoutElement>().preferredHeight = 36;
                t.fontSize = 22;
                t.alignment = TextAnchor.MiddleLeft;
                t.color = done ? Color.white : new Color(1, 1, 1, 0.4f);
                b.interactable = done;
                if (d.id == selectedId) { selected = d; ((Image)b.targetGraphic).color = new Color(0.2f, 0.42f, 0.7f, 1f); }
            }

            if (selected == null || selected.Info == null)
            {
                logBody.text = gm.ExploredCount == 0
                    ? "Your log is empty.\n\nExplore a world and pass its quiz to unlock its card here."
                    : "Pick an explored stop on the left to read its card again.\n\nGreat for revising before a tricky quiz!";
                return;
            }
            var info = selected.Info;
            var sb = new System.Text.StringBuilder();
            sb.Append($"<size=48><b><color=#73D1FF>{info.name}</color></b></size>");
            if (!string.IsNullOrEmpty(info.indianName)) sb.Append($"   <color=#BBBBBB>({info.indianName})</color>");
            sb.Append($"\n<i>{info.subtitle}</i>\n");
            if (info.stats != null) sb.Append($"<color=#FFD15A>{string.Join("     ", info.stats)}</color>\n");
            sb.Append("\n");
            if (info.facts != null) foreach (var f in info.facts) sb.Append("•  ").Append(f).Append("\n\n");
            logBody.text = sb.ToString().TrimEnd();
        }

        // ---------------- Star map ----------------
        void BuildMap()
        {
            dotSprite = CircleSprite(false);
            ringSprite = CircleSprite(true);
            var bg = Box("Star Map", root, PanelColor);
            Place(bg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500, 960));
            bg.gameObject.AddComponent<Outline>().effectColor = new Color(Accent.r, Accent.g, Accent.b, 0.7f);
            mapPanel = bg.gameObject;
            mapTitle = Txt(bg.transform, "", 44, Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            Place(mapTitle.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(1400, 64));
            var area = Box("Area", bg.transform, new Color(0, 0, 0, 0.55f));
            Place(area.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(1400, 760));
            mapArea = area.rectTransform;
            var legend = Txt(bg.transform,
                "<color=#5BE38A>●</color> explored     <color=#FFD15A>●</color> next stop     <color=#73D1FF>●</color> to explore     <color=#9A7CFF>○</color> warp gate     <color=#FFFFFF>▲</color> you          M or Esc to close",
                22, new Color(1, 1, 1, 0.8f), TextAnchor.MiddleCenter);
            Place(legend.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 22), new Vector2(1400, 40));
        }

        public void ShowMap()
        {
            HideAll();
            mapPanel.SetActive(true);
            ClearChildren(mapArea);
            int zone = gm.CurrentZone;
            Vector3 c = GameManager.ZoneCenters[zone];
            mapTitle.text = $"STAR MAP:  {GameManager.ZoneNames[zone].ToUpper()}";
            gm.GetNextTarget(out _, out Vector3 nextPos, out Destination nextDest);

            // Gather everything in this zone to work out the scale.
            var pts = new List<Vector3> { gm.ship.transform.position - c };
            foreach (var d in Destination.All) if (d.Zone == zone) pts.Add(d.transform.position - c);
            foreach (var g in WarpGate.All) if (g.zone == zone) pts.Add(g.transform.position - c);
            float mx = 50f, mz = 50f;
            foreach (var p in pts) { mx = Mathf.Max(mx, Mathf.Abs(p.x)); mz = Mathf.Max(mz, Mathf.Abs(p.z)); }
            float scale = Mathf.Min(640f / mx, 340f / mz) * 0.92f;
            Vector2 ToMap(Vector3 w) { var p = w - c; return new Vector2(p.x, p.z) * scale; }

            // Orbit rings (Solar System)
            foreach (var d in Destination.All)
            {
                if (d.Zone != zone) continue;
                var o = d.GetComponent<Orbit>();
                if (o == null || o.center != null) continue;
                var ring = Box("Orbit", mapArea, new Color(0.35f, 0.6f, 1f, 0.25f));
                ring.sprite = ringSprite; ring.raycastTarget = false;
                Place(ring.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * o.radius * 2f * scale);
            }

            foreach (var d in Destination.All)
            {
                if (d.Zone != zone) continue;
                bool done = gm.IsExplored(d.id);
                Color col = done ? Good : d == nextDest ? Gold : Accent;
                float size = Mathf.Clamp(d.bodyRadius * scale * 2f, 12f, 40f);
                var dot = Box("Dot", mapArea, col);
                dot.sprite = dotSprite; dot.raycastTarget = false;
                Place(dot.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), ToMap(d.transform.position), Vector2.one * size);
                var lbl = Txt(mapArea, d.DisplayName, 20, col, TextAnchor.UpperCenter);
                Place(lbl.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), ToMap(d.transform.position) + new Vector2(0, -size * 0.5f - 2f), new Vector2(260, 30));
            }

            foreach (var g in WarpGate.All)
            {
                if (g.zone != zone) continue;
                var gr = Box("Gate", mapArea, g.IsOpen ? new Color(0.6f, 0.5f, 1f) : Bad);
                gr.sprite = ringSprite; gr.raycastTarget = false;
                Place(gr.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), ToMap(g.transform.position), Vector2.one * 30f);
                var lbl = Txt(mapArea, g.label + (g.IsOpen ? "" : " (locked)"), 18, new Color(0.75f, 0.65f, 1f), TextAnchor.UpperCenter);
                Place(lbl.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), ToMap(g.transform.position) + new Vector2(0, -18f), new Vector2(320, 30));
            }

            // You
            var me = Box("Ship", mapArea, Color.white);
            me.sprite = arrowSprite; me.raycastTarget = false;
            Place(me.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), ToMap(gm.ship.transform.position), new Vector2(26, 26));
            Vector3 f = gm.ship.transform.forward;
            me.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(f.z, f.x) * Mathf.Rad2Deg - 90f);
            var you = Txt(mapArea, "YOU", 18, Color.white, TextAnchor.LowerCenter, FontStyle.Bold);
            Place(you.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), ToMap(gm.ship.transform.position) + new Vector2(0, 16f), new Vector2(100, 26));
        }

        void BuildArrow()
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    // Triangle pointing up: apex at top centre.
                    float fy = (y + 0.5f) / n, fx = Mathf.Abs((x + 0.5f) / n - 0.5f) * 2f;
                    float edge = (1f - fy) - fx;          // > 0 inside
                    float a = Mathf.Clamp01(edge * n * 0.5f) * Mathf.Clamp01(fy * n * 0.5f);
                    px[y * n + x] = new Color(1, 1, 1, a);
                }
            tex.SetPixels(px);
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
            arrowSprite = sprite;

            var img = Box("Next Arrow", root, Gold);
            img.sprite = sprite;
            img.raycastTarget = false;
            arrow = img.rectTransform;
            arrow.anchorMin = arrow.anchorMax = Vector2.zero;
            arrow.sizeDelta = new Vector2(46, 46);
            arrowLabel = Txt(root, "", 24, Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            arrowLabel.rectTransform.anchorMin = arrowLabel.rectTransform.anchorMax = Vector2.zero;
            arrowLabel.rectTransform.sizeDelta = new Vector2(300, 40);
            arrow.gameObject.SetActive(false);
            arrowLabel.gameObject.SetActive(false);
        }

        void UpdateArrow(bool active, string nextName, Vector3 nextPos)
        {
            bool show = false;
            if (active)
            {
                if (cam == null) cam = Camera.main;
                Vector3 sp = cam.WorldToScreenPoint(nextPos);
                Vector2 c = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                Vector2 p = new Vector2(sp.x, sp.y);
                bool behind = sp.z < 0f;
                if (behind) p = c - (p - c);
                bool onScreen = !behind && p.x > Screen.width * 0.06f && p.x < Screen.width * 0.94f
                                && p.y > Screen.height * 0.08f && p.y < Screen.height * 0.92f;
                show = !onScreen;
                if (show)
                {
                    Vector2 d = p - c;
                    if (d.sqrMagnitude < 1f) d = Vector2.down;
                    d.Normalize();
                    float rx = Screen.width * 0.42f, ry = Screen.height * 0.38f;
                    float k = 1f / Mathf.Sqrt(d.x * d.x / (rx * rx) + d.y * d.y / (ry * ry));
                    arrow.position = c + d * k;
                    arrow.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
                    float pulse = 1f + 0.12f * Mathf.Sin(Time.time * 6f);
                    arrow.localScale = Vector3.one * pulse;
                    arrowLabel.rectTransform.position = c + d * (k - 55f * root.localScale.x);
                    arrowLabel.text = nextName;
                }
            }
            arrow.gameObject.SetActive(show);
            arrowLabel.gameObject.SetActive(show);
        }

        void BuildInfo()
        {
            infoPanel = Window("Info Card", 1100, 860);
            infoTitle = Txt(infoPanel.transform, "", 60, Accent, TextAnchor.MiddleLeft, FontStyle.Bold);
            infoSub = Txt(infoPanel.transform, "", 28, new Color(0.8f, 0.85f, 0.95f), TextAnchor.MiddleLeft, FontStyle.Italic);
            infoStats = Txt(infoPanel.transform, "", 25, Gold, TextAnchor.MiddleLeft);
            infoFacts = Txt(infoPanel.transform, "", 28, Color.white, TextAnchor.UpperLeft);
            infoFacts.lineSpacing = 1.1f;
            infoNote = Txt(infoPanel.transform, "", 24, Good, TextAnchor.MiddleLeft);

            var row = Row(infoPanel.transform);
            Btn(row, "Start quiz  [Space]", () => gm.StartQuiz(), out infoStartText);
            Btn(row, "Back to flying  [Esc]", () => gm.ReturnToFlight(), out _);
        }

        void BuildQuiz()
        {
            quizPanel = Window("Quiz", 1100, 820);
            quizProgress = Txt(quizPanel.transform, "", 26, Accent, TextAnchor.MiddleLeft, FontStyle.Bold);
            quizQuestion = Txt(quizPanel.transform, "", 40, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                quizButtons[i] = Btn(quizPanel.transform, "", () => gm.Answer(idx), out quizButtonTexts[i]);
                quizButtonTexts[i].alignment = TextAnchor.MiddleLeft;
            }
            quizFeedback = Txt(quizPanel.transform, "", 30, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Txt(quizPanel.transform, "Click an answer or press 1-4", 22, new Color(1, 1, 1, 0.5f), TextAnchor.MiddleCenter);
        }

        void BuildResult()
        {
            resultPanel = Window("Result", 900, 640);
            resultTitle = Txt(resultPanel.transform, "", 58, Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            resultBody = Txt(resultPanel.transform, "", 30, Color.white, TextAnchor.MiddleCenter);
            Btn(resultPanel.transform, "", () => gm.ResultContinue(), out resultButtonText);
        }

        void BuildEnd()
        {
            endPanel = Window("End", 1200, 760);
            Txt(endPanel.transform, "MISSION COMPLETE", 72, Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            endBody = Txt(endPanel.transform, "", 32, Color.white, TextAnchor.MiddleCenter);
            Txt(endPanel.transform, "Thank you for playing Cosmic Explorer!", 28, Accent, TextAnchor.MiddleCenter, FontStyle.Italic);
            var row = Row(endPanel.transform);
            Btn(row, "Keep exploring  [Enter]", () => gm.KeepExploring(), out _);
            Btn(row, "Quit", () => gm.QuitGame(), out _);
        }

        void BuildTitle()
        {
            var bg = Box("Title", root, new Color(0, 0, 0, 0.55f));
            Stretch(bg.rectTransform, 0);
            titlePanel = bg.gameObject;
            var v = Vertical(titlePanel, 30, 0);
            v.childAlignment = TextAnchor.MiddleCenter;
            v.padding = new RectOffset(100, 100, 200, 200);
            Txt(titlePanel.transform, "COSMIC EXPLORER", 120, Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            Txt(titlePanel.transform, "A journey through the Milky Way", 40, Color.white, TextAnchor.MiddleCenter, FontStyle.Italic);
            Txt(titlePanel.transform, " ", 30, Color.white);
            titleStart = Txt(titlePanel.transform, "Press ENTER to start", 46, Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            Txt(titlePanel.transform, "Fly to each world, learn its secrets and pass its quiz to complete the mission.",
                28, new Color(1, 1, 1, 0.8f), TextAnchor.MiddleCenter);
        }

        // ------------------------------------------------------------------ public API
        public void HideAll()
        {
            if (revealRoutine != null) { StopCoroutine(revealRoutine); revealRoutine = null; }
            revealing = false;
            titlePanel.SetActive(false);
            infoPanel.SetActive(false);
            quizPanel.SetActive(false);
            resultPanel.SetActive(false);
            endPanel.SetActive(false);
            if (hangarPanel) hangarPanel.SetActive(false);
            if (telePanel) telePanel.SetActive(false);
            if (logPanel) logPanel.SetActive(false);
            if (mapPanel) mapPanel.SetActive(false);
        }

        public void ShowTitle(bool hasSave, int explored, int total)
        {
            HideAll();
            titlePanel.SetActive(true);
            titleStart.text = hasSave
                ? $"Press ENTER to continue  ({explored}/{total} explored)\n<size=30>or press N for a new game</size>"
                : "Press ENTER to start";
        }

        void BuildHangar()
        {
            hangarPanel = Window("Hangar", 1000, 1000);
            var v = hangarPanel.GetComponent<VerticalLayoutGroup>();
            v.spacing = 10;
            v.padding = new RectOffset(60, 60, 36, 36);
            Txt(hangarPanel.transform, "HANGAR", 58, Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            hangarStardust = Txt(hangarPanel.transform, "", 30, Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            var list = NewRect("Items", hangarPanel.transform);
            var lv = list.gameObject.AddComponent<VerticalLayoutGroup>();
            lv.spacing = 8; lv.childControlHeight = true; lv.childControlWidth = true;
            lv.childForceExpandHeight = false; lv.childForceExpandWidth = true;
            hangarList = list;
            Btn(hangarPanel.transform, "Back to flying  [U]", () => gm.ReturnToFlight(), out _);
        }

        public void ShowHangar()
        {
            HideAll();
            hangarPanel.SetActive(true);
            var p = gm.Progress;
            hangarStardust.text = $"Stardust: {p.stardust}";
            for (int i = hangarList.childCount - 1; i >= 0; i--)
            {
                var c = hangarList.GetChild(i);
                c.SetParent(null, false);
                Destroy(c.gameObject);
            }
            foreach (var item in Shop.Items)
            {
                bool owned = p.owned.Contains(item.id);
                bool equipped = item.id == p.hull || item.id == p.trail || (item.kind == "engine" && owned);
                string state = equipped ? "<color=#5BE38A>EQUIPPED</color>" : owned ? "Owned: click to equip" : $"<color=#FFD15A>{item.cost} Stardust</color>";
                string id = item.id;
                var b = Btn(hangarList, $"{item.name}     {state}", () => gm.BuyOrEquip(id), out var t);
                b.GetComponent<LayoutElement>().preferredHeight = 54;
                t.fontSize = 24;
                t.alignment = TextAnchor.MiddleLeft;
                if (item.kind != "engine")
                {
                    var swatch = Box("Swatch", b.transform, item.color.maxColorComponent > 1f ? item.color / item.color.maxColorComponent : item.color);
                    Place(swatch.rectTransform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-14, 0), new Vector2(34, 34));
                    swatch.raycastTarget = false;
                }
            }
        }

        public void ShowInfo(DestinationInfo d, bool explored)
        {
            HideAll();
            infoPanel.SetActive(true);
            infoTitle.text = string.IsNullOrEmpty(d.indianName) ? d.name : $"{d.name}   <size=34><color=#BBBBBB>({d.indianName})</color></size>";
            infoSub.text = d.subtitle;
            infoStats.text = d.stats != null ? string.Join("     ", d.stats) : "";
            bool bonus = d.quiz == null || d.quiz.Length == 0;
            bool challenge = d.kind == "challenge";
            infoStartText.text = challenge ? "Start the run!  [Space]" : bonus ? (explored ? "Back to flying  [Space]" : "Collect  +20 Stardust  [Space]") : "Start quiz  [Space]";
            infoNote.text = challenge ? (gm.BestRunText()) : bonus ? (d.kind == "constellation" ? "Bonus rashi: no quiz needed." : "Bonus moon: no quiz needed.") : explored ? "Already explored. You can take the quiz again for practice." : "";
            if (revealRoutine != null) StopCoroutine(revealRoutine);
            revealRoutine = StartCoroutine(RevealFacts(d.facts, explored));
        }

        IEnumerator RevealFacts(string[] facts, bool instant)
        {
            infoFacts.text = "";
            if (facts == null) yield break;
            if (instant)
            {
                var all = new System.Text.StringBuilder();
                foreach (var f in facts) all.Append("•  ").Append(f).Append("\n\n");
                infoFacts.text = all.ToString().TrimEnd();
                yield break;
            }
            revealing = true;
            var sb = new System.Text.StringBuilder();
            foreach (var f in facts)
            {
                string line = "•  " + f;
                for (int i = 1; i <= line.Length; i += 3)
                {
                    infoFacts.text = sb + line.Substring(0, Mathf.Min(i, line.Length));
                    yield return null;
                }
                sb.Append(line).Append("\n\n");
                infoFacts.text = sb.ToString().TrimEnd();
                yield return new WaitForSeconds(0.9f);
            }
            revealing = false;
        }

        public void ShowQuestion(QuizQuestion q, int index, int total)
        {
            if (revealRoutine != null) { StopCoroutine(revealRoutine); revealing = false; }
            HideAll();
            quizPanel.SetActive(true);
            quizProgress.text = $"QUESTION {index + 1} OF {total}";
            quizQuestion.text = q.q;
            for (int i = 0; i < 4; i++)
            {
                bool has = q.options != null && i < q.options.Length;
                quizButtons[i].gameObject.SetActive(has);
                quizButtons[i].interactable = true;
                ((Image)quizButtons[i].targetGraphic).color = ButtonColor;
                if (has) quizButtonTexts[i].text = $"{i + 1}.   {q.options[i]}";
            }
            quizFeedback.text = "";
        }

        public void ShowAnswerFeedback(int chosen, int correctIndex)
        {
            for (int i = 0; i < 4; i++)
            {
                quizButtons[i].interactable = false;
                var img = (Image)quizButtons[i].targetGraphic;
                if (i == correctIndex) img.color = new Color(0.15f, 0.55f, 0.25f, 1f);
                else if (i == chosen) img.color = new Color(0.6f, 0.15f, 0.15f, 1f);
            }
            bool ok = chosen == correctIndex;
            quizFeedback.text = ok ? "Correct!" : "Not quite. The right answer is highlighted in green.";
            quizFeedback.color = ok ? Good : Bad;
        }

        public void ShowResult(bool passed, int correct, int total, string placeName, bool firstTime, int explored, int all, int reward, string rankUp)
        {
            HideAll();
            resultPanel.SetActive(true);
            if (passed)
            {
                resultTitle.text = $"{placeName} explored!";
                resultTitle.color = Gold;
                resultBody.text = $"You got {correct} out of {total} correct.\n<color=#FFD15A>+{reward} Stardust</color>\n\n" +
                                  (firstTime ? $"Stops explored: {explored} / {all}" : "You already completed this one. Nice revision!") +
                                  (rankUp != null ? $"\n\n<color=#73D1FF><b>RANK UP! You are now a {rankUp}!</b></color>" : "");
                resultButtonText.text = explored >= all && firstTime ? "Finish the mission  [Space]" : "Continue flying  [Space]";
            }
            else
            {
                resultTitle.text = "So close!";
                resultTitle.color = Bad;
                resultBody.text = $"You got {correct} out of {total} correct.\nYou need all of them right to complete {placeName}.";
                resultButtonText.text = "Read again and retry  [Space]";
            }
        }

        public void ShowEnd(string playerName)
        {
            HideAll();
            endPanel.SetActive(true);
            endBody.text = $"Amazing work, {playerName}!\nYou explored the Solar System, the stars and the heart of the Milky Way.\n\nTO BE CONTINUED... IN ANDROMEDA";
        }

        void BuildOverlays()
        {
            creditsPanel = Box("Credits", root, Color.black).gameObject;
            Stretch((RectTransform)creditsPanel.transform, 0);
            creditsText = Txt(creditsPanel.transform, "", 42, Color.white, TextAnchor.UpperCenter);
            var cr = creditsText.rectTransform;
            cr.anchorMin = cr.anchorMax = new Vector2(0.5f, 0f);
            cr.pivot = new Vector2(0.5f, 1f);
            cr.sizeDelta = new Vector2(1400, 2600);
            creditsText.lineSpacing = 1.15f;
            creditsPanel.SetActive(false);

            fade = Box("Fade", root, new Color(0, 0, 0, 0));
            Stretch(fade.rectTransform, 0);
            fade.raycastTarget = false;
            flash = Box("Warp Flash", root, new Color(0.85f, 0.93f, 1f, 0));
            Stretch(flash.rectTransform, 0);
            flash.raycastTarget = false;

            warpFact = Txt(root, "", 40, new Color(0.05f, 0.1f, 0.25f), TextAnchor.MiddleCenter);
            Place(warpFact.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300, 500));
            warpFact.gameObject.SetActive(false);

            challengeText = Txt(root, "", 34, Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            Place(challengeText.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -240), new Vector2(1400, 60));
            challengeText.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);
        }

        void BuildPause()
        {
            pausePanel = Window("Pause", 900, 1000);
            Txt(pausePanel.transform, "PAUSED", 70, Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            Txt(pausePanel.transform,
                "Mouse: steer     W / S: thrust     A / D: strafe\nZ / C: roll     Shift: boost     E: explore\nP or Esc: pause menu (resume, quit)",
                26, Color.white, TextAnchor.MiddleCenter);
            pauseAchievements = Txt(pausePanel.transform, "", 22, Color.white, TextAnchor.UpperLeft);
            Btn(pausePanel.transform, "Resume  [P]", () => gm.TogglePause(), out _);
            Btn(pausePanel.transform, "Quit game", () => gm.QuitGame(), out _);
            pausePanel.SetActive(false);
        }

        public void ShowPause(bool show)
        {
            pausePanel.SetActive(show);
            if (!show) return;
            var sb = new System.Text.StringBuilder();
            int got = 0;
            foreach (var a in Achievements.All) if (gm.Progress.achievements.Contains(a.id)) got++;
            sb.Append($"<b><color=#FFD15A>ACHIEVEMENTS  {got} / {Achievements.All.Length}</color></b>\n");
            foreach (var a in Achievements.All)
            {
                bool has = gm.Progress.achievements.Contains(a.id);
                sb.Append(has ? $"<color=#5BE38A>[x]  {a.title}</color>" : $"<color=#888888>[  ]  {a.title}</color>");
                sb.Append($"<color=#AAAAAA><size=18>   {a.desc}</size></color>\n");
            }
            sb.Append($"\nSecrets found: {gm.Progress.secrets.Count} / 3");
            pauseAchievements.text = sb.ToString();
        }

        // ---------------- Achievement banner ----------------
        void BuildAchievementBanner()
        {
            achBox = Box("Achievement", root, new Color(0.18f, 0.12f, 0.02f, 0.92f));
            Place(achBox.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -100), new Vector2(760, 100));
            achBox.gameObject.AddComponent<Outline>().effectColor = Gold;
            achText = Txt(achBox.transform, "", 30, Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(achText.rectTransform, 20);
            achBox.gameObject.SetActive(false);
        }

        public void ShowAchievement(string title) { achQueue.Enqueue(title); }

        void UpdateAchievementBanner()
        {
            if (achTimer > 0f)
            {
                achTimer -= Time.unscaledDeltaTime;
                if (achTimer <= 0f) achBox.gameObject.SetActive(false);
                return;
            }
            if (achQueue.Count == 0) return;
            achText.text = "<size=20>ACHIEVEMENT UNLOCKED</size>\n" + achQueue.Dequeue();
            achBox.gameObject.SetActive(true);
            achTimer = 3.5f;
        }

        // ---------------- Photo mode ----------------
        public void SetPhotoMode(bool on)
        {
            if (photoHint == null)
            {
                photoHint = Txt(root, "PHOTO MODE      Mouse: move camera     W / S: zoom     Space: take photo     F: exit",
                    26, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                Place(photoHint.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(1600, 50));
            }
            photoHint.gameObject.SetActive(on);
            markerLayer.gameObject.SetActive(false);
            starLayer.gameObject.SetActive(false);
        }

        public void SetPhotoHintVisible(bool v) { canvas.enabled = v; }

        // ---------------- Telescope mini-game ----------------
        void BuildTelescope()
        {
            var bg = Box("Telescope", root, new Color(0.01f, 0.02f, 0.05f, 0.96f));
            Place(bg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400, 960));
            bg.gameObject.AddComponent<Outline>().effectColor = new Color(Accent.r, Accent.g, Accent.b, 0.7f);
            telePanel = bg.gameObject;
            teleTitle = Txt(bg.transform, "", 42, Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            Place(teleTitle.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(1300, 60));
            teleStatus = Txt(bg.transform, "", 26, Color.white, TextAnchor.MiddleCenter);
            Place(teleStatus.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -85), new Vector2(1300, 40));
            var area = Box("Sky", bg.transform, new Color(0, 0, 0, 0.6f));
            Place(area.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -20), new Vector2(1200, 680));
            teleArea = area.rectTransform;
            teleLines = NewRect("Lines", teleArea);
            Stretch(teleLines, 0);
            var row = Row(bg.transform);
            var rr = (RectTransform)row;
            Place(rr, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(900, 70));
            Btn(row, "Hint  [H]", TelescopeHint, out _);
            Btn(row, "Skip  [Esc]", TelescopeSkip, out _);
            telePanel.SetActive(false);
        }

        public void ShowTelescope(ConstellationViewer cv, string name, Action<bool> done)
        {
            HideAll();
            telePanel.SetActive(true);
            teleCv = cv; teleDone = done; teleSelected = -1; teleFinished = false;
            teleDrawn.Clear();
            teleStars.Clear();
            ClearChildren(teleLines);
            for (int i = teleArea.childCount - 1; i >= 0; i--)
                if (teleArea.GetChild(i) != teleLines) { var c = teleArea.GetChild(i); c.SetParent(null, false); Destroy(c.gameObject); }
            teleTitle.text = $"TELESCOPE:  draw {name}";

            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            foreach (var st in cv.stars)
            {
                var p = st.localPosition;
                minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
            }
            float scale = Mathf.Min(1000f / Mathf.Max(1f, maxX - minX), 540f / Mathf.Max(1f, maxY - minY));
            Vector2 mid = new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);

            for (int i = 0; i < cv.stars.Length; i++)
            {
                int idx = i;
                Vector2 pos = ((Vector2)cv.stars[i].localPosition - mid) * scale;
                float size = Mathf.Clamp(cv.stars[i].localScale.x * 4f, 22f, 46f);
                var img = Box("Star", teleArea, new Color(0.85f, 0.92f, 1f));
                img.sprite = dotSprite;
                Place(img.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, Vector2.one * size);
                var b = img.gameObject.AddComponent<Button>();
                b.onClick.AddListener(() => TelescopeClick(idx));
                teleStars.Add(img.rectTransform);
                string nm = cv.starNames != null && i < cv.starNames.Length ? cv.starNames[i] : "";
                if (!string.IsNullOrEmpty(nm))
                {
                    var l = Txt(teleArea, nm, 18, new Color(0.8f, 0.85f, 1f, 0.7f), TextAnchor.UpperCenter, FontStyle.Italic);
                    Place(l.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), pos + new Vector2(0, -size * 0.5f - 2f), new Vector2(200, 26));
                }
            }
            UpdateTeleStatus("Click a star, then click the star it connects to.");
        }

        void UpdateTeleStatus(string msg)
        {
            teleStatus.text = $"{msg}     <color=#FFD15A>Lines: {teleDrawn.Count} / {teleCv.lines.Length}</color>";
        }

        RectTransform TeleLine(int a, int b, Color col, float width)
        {
            var img = Box("Line", teleLines, col);
            img.raycastTarget = false;
            var pa = teleStars[a].anchoredPosition;
            var pb = teleStars[b].anchoredPosition;
            var r = img.rectTransform;
            Place(r, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), (pa + pb) * 0.5f, new Vector2((pb - pa).magnitude, width));
            r.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(pb.y - pa.y, pb.x - pa.x) * Mathf.Rad2Deg);
            return r;
        }

        void TelescopeClick(int i)
        {
            if (teleFinished) return;
            if (teleSelected < 0 || teleSelected == i)
            {
                teleSelected = teleSelected == i ? -1 : i;
                HighlightTeleStars();
                AudioManager.Play("click", 0.6f);
                return;
            }
            int found = -1;
            for (int k = 0; k < teleCv.lines.Length; k++)
            {
                var ln = teleCv.lines[k];
                if ((ln.x == teleSelected && ln.y == i) || (ln.y == teleSelected && ln.x == i)) { found = k; break; }
            }
            if (found >= 0 && !teleDrawn.Contains(found))
            {
                teleDrawn.Add(found);
                TeleLine(teleSelected, i, new Color(0.45f, 0.82f, 1f, 0.95f), 5f);
                AudioManager.Play("correct", 0.6f);
                UpdateTeleStatus("Nice! Keep going.");
            }
            else if (found < 0)
            {
                AudioManager.Play("wrong", 0.5f);
                UpdateTeleStatus("Those two aren't connected. Try another star. (H for a hint)");
            }
            teleSelected = i;
            HighlightTeleStars();
            if (teleDrawn.Count >= teleCv.lines.Length)
            {
                teleFinished = true;
                UpdateTeleStatus("<color=#5BE38A>Constellation complete!</color>");
                StartCoroutine(FinishTelescope(true, 1.5f));
            }
        }

        void HighlightTeleStars()
        {
            for (int k = 0; k < teleStars.Count; k++)
            {
                var img = teleStars[k].GetComponent<Image>();
                img.color = k == teleSelected ? Gold : new Color(0.85f, 0.92f, 1f);
                teleStars[k].localScale = k == teleSelected ? Vector3.one * 1.4f : Vector3.one;
            }
        }

        public void TelescopeHint()
        {
            if (teleFinished || !telePanel.activeSelf) return;
            StartCoroutine(HintRoutine());
        }

        IEnumerator HintRoutine()
        {
            var guides = new List<RectTransform>();
            for (int k = 0; k < teleCv.lines.Length; k++)
                if (!teleDrawn.Contains(k)) guides.Add(TeleLine(teleCv.lines[k].x, teleCv.lines[k].y, new Color(1f, 0.82f, 0.35f, 0.35f), 3f));
            yield return new WaitForSeconds(1.5f);
            foreach (var g in guides) if (g) Destroy(g.gameObject);
        }

        public void TelescopeSkip()
        {
            if (teleFinished || !telePanel.activeSelf) return;
            teleFinished = true;
            StartCoroutine(FinishTelescope(false, 0f));
        }

        IEnumerator FinishTelescope(bool completed, float delay)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            telePanel.SetActive(false);
            teleDone?.Invoke(completed);
        }

        void BuildCinematic()
        {
            var top = Box("Letterbox Top", root, Color.black);
            barTop = top.rectTransform;
            barTop.anchorMin = new Vector2(0, 1); barTop.anchorMax = new Vector2(1, 1); barTop.pivot = new Vector2(0.5f, 1);
            barTop.sizeDelta = new Vector2(0, 0);
            var bot = Box("Letterbox Bottom", root, Color.black);
            barBottom = bot.rectTransform;
            barBottom.anchorMin = new Vector2(0, 0); barBottom.anchorMax = new Vector2(1, 0); barBottom.pivot = new Vector2(0.5f, 0);
            barBottom.sizeDelta = new Vector2(0, 0);
            caption = Txt(root, "", 40, Color.white, TextAnchor.MiddleCenter, FontStyle.Italic);
            Place(caption.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 50), new Vector2(1600, 80));
            skipHint = Txt(root, "Space: skip", 20, new Color(1, 1, 1, 0.5f), TextAnchor.MiddleRight);
            Place(skipHint.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-30, -40), new Vector2(300, 40));
            caption.gameObject.SetActive(false);
            skipHint.gameObject.SetActive(false);
        }

        public void SetCinematic(bool on)
        {
            barTop.sizeDelta = new Vector2(0, on ? 130 : 0);
            barBottom.sizeDelta = new Vector2(0, on ? 130 : 0);
            caption.gameObject.SetActive(on);
            skipHint.gameObject.SetActive(on);
            caption.text = "";
            hud.SetActive(!on);
        }

        public void SetCaption(string text) { caption.text = text; }

        Text warpFact, challengeText;

        public void ShowWarpFact(string fact)
        {
            warpFact.gameObject.SetActive(!string.IsNullOrEmpty(fact));
            warpFact.text = string.IsNullOrEmpty(fact) ? "" :
                "<size=30><b>DID YOU KNOW?</b></size>\n\n" + fact + "\n\n<size=22><color=#3A4A70>Press Space to continue</color></size>";
        }

        public void SetChallenge(string text, Color c)
        {
            challengeText.text = text;
            challengeText.color = c;
        }

        float hitFlash;
        public void HitFlash() { hitFlash = 0.6f; }
        public void CancelHitFlash() { hitFlash = 0f; }

        public void SetFlash(float a) { flash.color = new Color(flash.color.r, flash.color.g, flash.color.b, Mathf.Clamp01(a)); }

        public IEnumerator FadeBlack(float target, float seconds)
        {
            float start = fade.color.a, t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                fade.color = new Color(0, 0, 0, Mathf.Lerp(start, target, t / seconds));
                yield return null;
            }
            fade.color = new Color(0, 0, 0, target);
        }

        public IEnumerator RollCredits(string text, float seconds)
        {
            HideAll();
            hud.SetActive(false);
            creditsPanel.SetActive(true);
            creditsText.text = text;
            fade.color = new Color(0, 0, 0, 0);
            var r = creditsText.rectTransform;
            float h = creditsText.preferredHeight;
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime * (GameInput.Held(KeyCode.Space) ? 4f : 1f);
                r.anchoredPosition = new Vector2(0, Mathf.Lerp(0f, 1080f + h, t / seconds));
                yield return null;
            }
            fade.color = Color.black;
            creditsPanel.SetActive(false);
        }

        public void Say(string text, float duration)
        {
            sayQueue.Enqueue((text, duration));
        }

        // ------------------------------------------------------------------ per frame
        void Update()
        {
            if (gm == null) return;
            bool flying = gm.Current == GameManager.State.Flying;
            hud.SetActive(gm.Current != GameManager.State.Title && gm.Current != GameManager.State.End
                          && gm.Current != GameManager.State.Cutscene && gm.Current != GameManager.State.Photo);
            markerLayer.gameObject.SetActive(flying);

            hudExplored.text = $"Explored {gm.ExploredCount} / {gm.Total}";
            hudRank.text = $"{gm.Rank}     Stardust: <color=#FFD15A>{gm.Progress.stardust}</color>";
            hudSpeed.text = $"Speed  {gm.ship.Speed * 10f:0} km/s" + (gm.ship.Boosting ? "   BOOST" : "");
            int hullBars = Mathf.CeilToInt(gm.Hull / 10f);
            string hullCol = gm.Hull > 60f ? "#5BE37A" : gm.Hull > 30f ? "#FFD15A" : "#FF5A4A";
            hudHull.text = $"Hull  <color={hullCol}>{new string('■', hullBars)}</color><color=#FFFFFF33>{new string('■', 10 - hullBars)}</color>  {gm.Hull:0}%";
            if (hitFlash > 0f)
            {
                hitFlash -= Time.deltaTime;
                fade.color = new Color(0.8f, 0f, 0f, Mathf.Clamp01(hitFlash) * 0.35f);
                if (hitFlash <= 0f) fade.color = new Color(0, 0, 0, 0);
            }

            bool hasNext = gm.GetNextTarget(out string nextName, out Vector3 nextPos, out Destination next);
            hudNext.text = hasNext && flying
                ? $"<color=#9AD8FF>{GameManager.ZoneNames[gm.CurrentZone]}</color>     Next: <color=#FFD15A>{nextName}</color>   {Vector3.Distance(gm.ship.transform.position, nextPos) * 10f:0} km"
                : "";

            prompt.text = flying && gm.InRange != null
                ? (gm.IsExplored(gm.InRange.id) ? $"Press E to revisit {gm.InRange.DisplayName}" : $"Press E to explore {gm.InRange.DisplayName}")
                : "";

            if (titlePanel.activeSelf)
                titleStart.color = new Color(Gold.r, Gold.g, Gold.b, 0.55f + 0.45f * Mathf.Sin(Time.time * 3f));

            if (flying) UpdateMarkers(next);
            UpdateArrow(flying && hasNext, nextName, nextPos);
            bool showStars = flying || gm.Current == GameManager.State.Info;
            starLayer.gameObject.SetActive(showStars);
            if (showStars) { UpdateStarLabels(); UpdateSkyLabels(); }
            UpdateToast();
            UpdateAchievementBanner();
        }

        void UpdateMarkers(Destination next)
        {
            if (cam == null) cam = Camera.main;
            Vector3 shipPos = gm.ship.transform.position;
            foreach (var kv in markers)
            {
                var d = kv.Key;
                var t = kv.Value;
                Vector3 top = d.transform.position + cam.transform.up * (d.bodyRadius * 1.15f);
                Vector3 sp = cam.WorldToScreenPoint(top);
                float dist = Vector3.Distance(shipPos, d.transform.position);
                bool visible = sp.z > 0 && dist > d.bodyRadius * 2.5f && dist < (d.optional && d.constellation == null && (d.Info == null || d.Info.kind != "challenge") ? 350f : 4500f);
                t.enabled = visible;
                if (!visible) continue;
                t.rectTransform.position = sp + new Vector3(0, 6, 0);
                bool done = gm.IsExplored(d.id);
                t.color = done ? Good : (d == next ? Gold : Accent);
                t.fontSize = d == next ? 26 : d.optional ? 18 : 22;
                if (d.optional && !done) t.color = new Color(0.8f, 0.82f, 0.92f, 0.85f);
                t.text = done ? $"{d.DisplayName}  (explored)\n{dist * 10f:0} km" : $"{d.DisplayName}\n{dist * 10f:0} km";
            }
        }

        void UpdateStarLabels()
        {
            if (cam == null) cam = Camera.main;
            foreach (var (star, label) in starLabels)
            {
                Vector3 sp = cam.WorldToScreenPoint(star.position - cam.transform.up * star.lossyScale.y * 0.8f);
                label.enabled = sp.z > 0 && sp.z < 2500f;
                if (label.enabled) label.rectTransform.position = sp;
            }
            foreach (var (cv, label) in constellationLabels)
            {
                // Place the title above the top-most star.
                Transform top = cv.stars[0];
                foreach (var st in cv.stars)
                    if (Vector3.Dot(st.position - top.position, cv.transform.up) > 0) top = st;
                Vector3 sp = cam.WorldToScreenPoint(top.position + cv.transform.up * top.lossyScale.y * 3f);
                label.enabled = sp.z > 0 && sp.z < 2500f;
                if (label.enabled) label.rectTransform.position = sp;
            }
        }

        void UpdateSkyLabels()
        {
            foreach (var (obj, label) in skyLabels)
            {
                Vector3 sp = cam.WorldToScreenPoint(obj.transform.position - cam.transform.up * obj.labelOffset);
                bool on = sp.z > 0 && sp.x > -100 && sp.x < Screen.width + 100 && sp.y > -100 && sp.y < Screen.height + 100;
                label.enabled = on;
                if (on) label.rectTransform.position = sp;
            }
        }

        void UpdateToast()
        {
            if (sayTimer > 0f)
            {
                sayTimer -= Time.unscaledDeltaTime;
                if (sayTimer <= 0f) toastBox.gameObject.SetActive(false);
                return;
            }
            if (sayQueue.Count > 0)
            {
                var (text, dur) = sayQueue.Dequeue();
                toastText.text = $"<color=#73D1FF><b>NOVA:</b></color>  {text}";
                toastBox.gameObject.SetActive(true);
                sayTimer = dur;
            }
        }

        // ------------------------------------------------------------------ helpers
        static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static void Stretch(RectTransform r, float pad)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(pad, 0);
            r.offsetMax = new Vector2(-pad, 0);
        }

        static void Place(RectTransform r, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = pivot;
            r.anchoredPosition = pos;
            r.sizeDelta = size;
        }

        Image Box(string name, Transform parent, Color c)
        {
            var r = NewRect(name, parent);
            var img = r.gameObject.AddComponent<Image>();
            img.color = c;
            return img;
        }

        Text Txt(Transform parent, string s, int size, Color c, TextAnchor a = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Normal)
        {
            var r = NewRect("Text", parent);
            var t = r.gameObject.AddComponent<Text>();
            t.font = font;
            t.text = s;
            t.fontSize = size;
            t.color = c;
            t.alignment = a;
            t.fontStyle = style;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var sh = r.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, 0.85f);
            sh.effectDistance = new Vector2(2, -2);
            return t;
        }

        static VerticalLayoutGroup Vertical(GameObject go, int spacing, int pad)
        {
            var v = go.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = new RectOffset(pad, pad, pad, pad);
            v.childControlHeight = true;
            v.childControlWidth = true;
            v.childForceExpandHeight = false;
            v.childForceExpandWidth = true;
            return v;
        }

        GameObject Window(string name, float w, float h)
        {
            var img = Box(name, root, PanelColor);
            Place(img.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w, h));
            img.gameObject.AddComponent<Outline>().effectColor = new Color(Accent.r, Accent.g, Accent.b, 0.7f);
            var v = Vertical(img.gameObject, 18, 0);
            v.padding = new RectOffset(60, 60, 50, 50);
            v.childAlignment = TextAnchor.UpperCenter;
            return img.gameObject;
        }

        Transform Row(Transform parent)
        {
            var r = NewRect("Row", parent);
            var h = r.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 30;
            h.childControlHeight = true;
            h.childControlWidth = true;
            h.childForceExpandWidth = true;
            h.childForceExpandHeight = false;
            r.gameObject.AddComponent<LayoutElement>().preferredHeight = 76;
            return r;
        }

        Button Btn(Transform parent, string label, Action onClick, out Text text)
        {
            var img = Box("Button", parent, ButtonColor);
            var b = img.gameObject.AddComponent<Button>();
            var cb = b.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(0.75f, 0.9f, 1f);
            cb.pressedColor = new Color(0.6f, 0.7f, 0.8f);
            cb.disabledColor = Color.white;
            b.colors = cb;
            b.onClick.AddListener(() => onClick());
            img.gameObject.AddComponent<LayoutElement>().preferredHeight = 76;
            text = Txt(img.transform, label, 30, Color.white);
            Stretch(text.rectTransform, 28);
            return b;
        }
    }
}
