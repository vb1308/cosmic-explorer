using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CosmicExplorer.EditorTools
{
    /// <summary>
    /// One click: menu "Cosmic Explorer > Build Game Scene" creates the whole game scene
    /// (Sun, planets, Moon, asteroid belt, Orion, ship, camera, lights, post effects, game logic).
    /// Safe to run again: it rebuilds the scene from scratch.
    /// </summary>
    public static class SceneBuilder
    {
        const string Root = "Assets/CosmicExplorer";
        const string Tex = Root + "/Textures";
        const string Gen = Root + "/Generated";
        const string ScenePath = Root + "/Scenes/Space.unity";

        struct Body
        {
            public string id; public float radius, orbit, speed, start, tilt, spin;
            public Body(string id, float radius, float orbit, float speed, float start, float tilt, float spin)
            { this.id = id; this.radius = radius; this.orbit = orbit; this.speed = speed; this.start = start; this.tilt = tilt; this.spin = spin; }
        }

        static readonly Body[] Planets =
        {
            new Body("mercury", 2.2f,  60f, 4.0f,  20f,   0f,  4f),
            new Body("venus",   3.6f,  90f, 2.6f, 140f, 177f,  3f),
            new Body("earth",   3.8f, 125f, 1.6f, -90f,  23f, 12f),
            new Body("mars",    2.8f, 165f, 1.2f, 200f,  25f, 12f),
            new Body("jupiter", 11f,  300f, 0.5f, -60f,   3f, 25f),
            new Body("saturn",  9f,   390f, 0.35f, 30f,  27f, 22f),
            new Body("uranus",  6f,   470f, 0.25f,110f,  98f, 15f),
            new Body("neptune", 5.8f, 545f, 0.18f,170f,  28f, 15f),
        };

        const float PlanetScale = 1.5f;

        // parent planet, moon id, radius, orbit radius, degrees per second, start angle
        static readonly (string planet, string id, float r, float orbit, float speed, float start)[] Moons =
        {
            ("mars", "phobos", 0.6f, 8.5f, 18f, 0f),
            ("mars", "deimos", 0.45f, 12f, 11f, 140f),
            ("jupiter", "io", 1.1f, 23f, 9f, 20f),
            ("jupiter", "europa", 1.0f, 28f, 7f, 110f),
            ("jupiter", "ganymede", 1.6f, 34f, 5f, 200f),
            ("jupiter", "callisto", 1.4f, 41f, 3.5f, 290f),
            ("saturn", "titan", 1.6f, 48f, 4f, 60f),
            ("saturn", "enceladus", 0.7f, 40f, 6f, 190f),
            ("saturn", "mimas", 0.6f, 35f, 8f, 300f),
            ("uranus", "titania", 1.0f, 17f, 6f, 30f),
            ("uranus", "miranda", 0.6f, 13f, 9f, 200f),
            ("neptune", "triton", 1.1f, 16f, -6f, 90f),
        };

        static void BuildMoons(Dictionary<string, Transform> bodies)
        {
            foreach (var m in Moons)
            {
                if (!bodies.TryGetValue(m.planet, out var planet)) continue;
                var root = new GameObject(Cap(m.id) + " (moon of " + Cap(m.planet) + ")").transform;
                var o = root.gameObject.AddComponent<Orbit>();
                o.center = planet; o.radius = m.orbit; o.degreesPerSecond = m.speed; o.angle = m.start;
                root.position = planet.position + new Vector3(Mathf.Cos(m.start * Mathf.Deg2Rad), 0, Mathf.Sin(m.start * Mathf.Deg2Rad)) * m.orbit;
                Sphere(Cap(m.id) + " Mesh", m.r, PlanetMat(m.id == "deimos" ? "phobos" : m.id, m.planet == "uranus" || m.planet == "neptune" ? 0.55f : 0.25f, "Moon " + Cap(m.id)), root)
                    .AddComponent<Spin>().degreesPerSecond = 8f;
                var d = root.gameObject.AddComponent<Destination>();
                d.id = m.id; d.bodyRadius = m.r; d.exploreRange = 5f + m.r * 2f; d.focusDistance = Mathf.Max(5f, m.r * 4f);
                d.optional = true;
            }
        }

        [MenuItem("Cosmic Explorer/Build Game Scene")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EnsureFolder(Gen);
            EnsureFolder(Root + "/Scenes");
            ConfigureTextures();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            BuildEnvironment();
            var sun = BuildSun();
            var bodies = new Dictionary<string, Transform>();
            foreach (var p in Planets) bodies[p.id] = BuildPlanet(p);
            BuildMoon(bodies["earth"]);
            BuildMoons(bodies);
            BuildAsteroidBelt();
            BuildOrion();
            BuildOuterSolarSystem();
            BuildDeepSpace();
            BuildMoreDeepSpace();
            BuildZodiacRing();
            BuildSecrets(bodies["earth"]);
            BuildGalacticCentre();
            var andromedaParts = BuildAndromeda();
            var launch = BuildLaunchSite();
            BuildGates();
            BuildSkyObjects();
            var ship = BuildShip();
            var chase = BuildCamera(ship);
            BuildNova(ship);
            BuildPostFx();

            var gmGo = new GameObject("Game Manager");
            var gm = gmGo.AddComponent<GameManager>();
            gm.ship = ship;
            gm.chaseCamera = chase;
            gm.ui = gmGo.AddComponent<UIManager>();
            gm.andromeda = andromedaParts.galaxy;
            gm.andromedaView = andromedaParts.view;
            gm.introSite = launch.site;
            gm.arjun = launch.arjun;

            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Debug.Log("Cosmic Explorer: scene built at " + ScenePath);
            EditorUtility.DisplayDialog("Cosmic Explorer", "The game scene is built.\n\nPress Play to fly!", "Let's go");
        }

        // ------------------------------------------------------------------ world
        static void BuildEnvironment()
        {
            var sky = Mat("Skybox", Shader.Find("Skybox/Panoramic"));
            var skyTex = T("skybox");
            if (skyTex == null) { AssetDatabase.Refresh(); skyTex = T("skybox"); }
            sky.SetTexture("_MainTex", skyTex);
            sky.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            if (skyTex == null)
                EditorUtility.DisplayDialog("Cosmic Explorer", "The star background texture didn't load. Please run Build Game Scene again.", "OK");
            sky.SetFloat("_Mapping", 1f);
            sky.SetFloat("_ImageType", 0f);
            sky.SetFloat("_Exposure", 1.0f);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.05f, 0.055f, 0.07f);
            RenderSettings.fog = false;
        }

        static Transform BuildSun()
        {
            var root = new GameObject("Sun").transform;
            var mat = Mat("Sun", Unlit);
            mat.SetTexture("_BaseMap", T("sun"));
            mat.SetColor("_BaseColor", new Color(2.6f, 2.0f, 1.4f));
            var mesh = Sphere("Sun Mesh", 20f, mat, root);
            mesh.AddComponent<Spin>().degreesPerSecond = 2f;

            var glowMat = Mat("Sun Glow", Unlit);
            glowMat.SetColor("_BaseColor", new Color(1f, 0.55f, 0.2f, 0.10f));
            MakeTransparent(glowMat, true);
            Sphere("Sun Glow", 27f, glowMat, root);

            var light = new GameObject("Sunlight").AddComponent<Light>();
            light.transform.SetParent(root, false);
            light.type = LightType.Point;
            light.range = 1500f;
            light.intensity = 30000f;
            light.color = new Color(1f, 0.95f, 0.88f);
            light.shadows = LightShadows.None;

            var d = root.gameObject.AddComponent<Destination>();
            d.id = "sun"; d.bodyRadius = 20f; d.exploreRange = 45f; d.focusDistance = 75f;
            return root;
        }

        static Transform BuildPlanet(Body b)
        {
            var root = new GameObject(Cap(b.id)).transform;
            var orbit = root.gameObject.AddComponent<Orbit>();
            orbit.radius = b.orbit; orbit.degreesPerSecond = b.speed; orbit.angle = b.start;
            root.position = new Vector3(Mathf.Cos(b.start * Mathf.Deg2Rad), 0, Mathf.Sin(b.start * Mathf.Deg2Rad)) * b.orbit;

            var tilt = new GameObject("Tilt").transform;
            tilt.SetParent(root, false);
            tilt.localRotation = Quaternion.Euler(0, 0, b.tilt);

            float glow = 0.05f + 0.65f * Mathf.Pow(b.orbit / 545f, 2f);
            b.radius *= PlanetScale;
            var mesh = Sphere(Cap(b.id) + " Mesh", b.radius, PlanetMat(b.id, glow), tilt);
            mesh.AddComponent<Spin>().degreesPerSecond = b.spin;

            if (b.id == "saturn") BuildRings(tilt, b.radius);
            if (b.id == "earth")
            {
                var atmo = Mat("Earth Atmosphere", Unlit);
                atmo.SetColor("_BaseColor", new Color(0.3f, 0.6f, 1f, 0.12f));
                MakeTransparent(atmo, true);
                Sphere("Atmosphere", b.radius * 1.06f, atmo, tilt);
            }

            OrbitLine(Cap(b.id) + " Orbit", b.orbit);

            var d = root.gameObject.AddComponent<Destination>();
            d.id = b.id; d.bodyRadius = b.radius; d.exploreRange = b.radius * 2.5f + 12f;
            return root;
        }

        static void BuildMoon(Transform earth)
        {
            var root = new GameObject("Moon").transform;
            var orbit = root.gameObject.AddComponent<Orbit>();
            orbit.center = earth; orbit.radius = 15f; orbit.degreesPerSecond = 10f; orbit.angle = 40f;
            root.position = earth.position + new Vector3(15f, 0, 0);
            var mesh = Sphere("Moon Mesh", 1.6f, PlanetMat("moon", 0.04f), root);
            mesh.AddComponent<Spin>().degreesPerSecond = 10f;
            var d = root.gameObject.AddComponent<Destination>();
            d.id = "moon"; d.bodyRadius = 1.6f; d.exploreRange = 8f; d.focusDistance = 10f;
        }

        static void BuildRings(Transform parent, float r)
        {
            float inner = r * 1.25f, outer = r * 2.3f;
            const int seg = 128;
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                verts.Add(dir * inner); uvs.Add(new Vector2(0, i / (float)seg));
                verts.Add(dir * outer); uvs.Add(new Vector2(1, i / (float)seg));
                if (i < seg)
                {
                    int k = i * 2;
                    tris.AddRange(new[] { k, k + 1, k + 3, k, k + 3, k + 2 });
                }
            }
            var mesh = new Mesh { name = "Saturn Rings" };
            mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            SaveAsset(mesh, Gen + "/SaturnRings.asset");

            var mat = Mat("Saturn Rings", Unlit);
            mat.SetTexture("_BaseMap", T("saturn_ring"));
            mat.SetColor("_BaseColor", new Color(1.1f, 1.05f, 1f, 1f));
            MakeTransparent(mat, false);

            var go = new GameObject("Rings");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        static void BuildAsteroidBelt()
        {
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var src = tmp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(tmp);

            var rng = new System.Random(7);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var combine = new List<CombineInstance>();
            var rockPos = new List<Vector3>();
            var rockRad = new List<float>();
            for (int i = 0; i < 650; i++)
            {
                float ang = R(0, Mathf.PI * 2), rad = R(195f, 235f);
                var pos = new Vector3(Mathf.Cos(ang) * rad, R(-1, 1) * R(0, 4f), Mathf.Sin(ang) * rad);
                float s = Mathf.Pow(R(0, 1), 3f) * 1.6f + 0.25f;
                var scale = new Vector3(s * R(0.6f, 1.5f), s * R(0.5f, 1.1f), s * R(0.6f, 1.5f));
                var rot = Quaternion.Euler(R(0, 360), R(0, 360), R(0, 360));
                combine.Add(new CombineInstance { mesh = src, transform = Matrix4x4.TRS(pos, rot, scale) });
                rockPos.Add(pos);
                rockRad.Add(0.5f * Mathf.Max(scale.x, Mathf.Max(scale.y, scale.z)));
            }
            var mesh = new Mesh { name = "Asteroid Belt", indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(combine.ToArray(), true, true);
            SaveAsset(mesh, Gen + "/AsteroidBelt.asset");

            var belt = new GameObject("Asteroid Belt");
            belt.AddComponent<MeshFilter>().sharedMesh = mesh;
            var rockMat = PlanetMat("rock", 0.05f);
            belt.AddComponent<MeshRenderer>().sharedMaterial = rockMat;
            belt.AddComponent<Spin>().degreesPerSecond = 0.6f;
            var field = belt.AddComponent<AsteroidField>();
            field.positions = rockPos.ToArray();
            field.radii = rockRad.ToArray();

            // Ceres: the explorable stop inside the belt.
            var root = new GameObject("Ceres (Asteroid Belt)").transform;
            var orbit = root.gameObject.AddComponent<Orbit>();
            orbit.radius = 215f; orbit.degreesPerSecond = 0.6f; orbit.angle = 250f;
            root.position = new Vector3(Mathf.Cos(250f * Mathf.Deg2Rad), 0, Mathf.Sin(250f * Mathf.Deg2Rad)) * 215f;
            var m = Sphere("Ceres Mesh", 1.8f, PlanetMat("ceres", 0.06f), root);
            m.AddComponent<Spin>().degreesPerSecond = 15f;
            var d = root.gameObject.AddComponent<Destination>();
            d.id = "asteroids"; d.bodyRadius = 1.8f; d.exploreRange = 22f; d.focusDistance = 16f;
        }

        // ------------------------------------------------------------------ Orion
        static void BuildOrion()
        {
            // name, RA (hours), Dec (deg), size, colour
            var stars = new (string n, float ra, float dec, float size, Color c)[]
            {
                ("Betelgeuse", 5.919f,  7.41f, 7.0f, new Color(4.0f, 1.6f, 0.6f)),
                ("Bellatrix",  5.419f,  6.35f, 5.0f, new Color(2.6f, 3.0f, 4.5f)),
                ("Meissa",     5.585f,  9.93f, 3.5f, new Color(2.6f, 3.0f, 4.5f)),
                ("Alnitak",    5.679f, -1.94f, 5.0f, new Color(2.6f, 3.0f, 4.5f)),
                ("Alnilam",    5.603f, -1.20f, 5.0f, new Color(2.6f, 3.0f, 4.5f)),
                ("Mintaka",    5.533f, -0.30f, 4.5f, new Color(2.6f, 3.0f, 4.5f)),
                ("Saiph",      5.796f, -9.67f, 4.5f, new Color(2.6f, 3.0f, 4.5f)),
                ("Rigel",      5.242f, -8.20f, 7.0f, new Color(2.2f, 2.8f, 5.0f)),
            };
            var lines = new[]
            {
                new Vector2Int(2, 0), new Vector2Int(2, 1), new Vector2Int(0, 1),
                new Vector2Int(0, 3), new Vector2Int(1, 5),
                new Vector2Int(5, 4), new Vector2Int(4, 3),
                new Vector2Int(3, 6), new Vector2Int(5, 7), new Vector2Int(6, 7),
            };

            Vector3 beaconPos = new Vector3(0f, 40f, 640f);
            Vector3 center = new Vector3(0f, 300f, 980f);
            const float degScale = 14f;

            var group = new GameObject("Orion (constellation)").transform;
            group.position = center;
            group.rotation = Quaternion.LookRotation(center - beaconPos, Vector3.up);

            var starTs = new Transform[stars.Length];
            for (int i = 0; i < stars.Length; i++)
            {
                var s = stars[i];
                float x = -(s.ra - 5.6f) * 15f * Mathf.Cos(s.dec * Mathf.Deg2Rad);
                float y = s.dec;
                var m = Mat("Star " + s.n, Unlit);
                m.SetColor("_BaseColor", s.c);
                var go = Sphere(s.n, s.size, m, group);
                go.transform.localScale *= 1.8f;
                go.transform.localPosition = new Vector3(x, y, 0) * degScale * 1.5f;
                starTs[i] = go.transform;
            }

            // Orion Nebula glow below the belt
            var neb = Mat("Orion Nebula", Unlit);
            neb.SetColor("_BaseColor", new Color(1f, 0.35f, 0.65f, 0.12f));
            MakeTransparent(neb, true);
            var nebGo = Sphere("Orion Nebula", 16f, neb, group);
            nebGo.transform.localPosition = new Vector3(-(5.588f - 5.6f) * 15f, -5.4f, 0) * degScale;

            var lineMat = Mat("Constellation Lines", Unlit);
            lineMat.SetColor("_BaseColor", new Color(0.5f, 0.8f, 1.6f, 0.75f));
            MakeTransparent(lineMat, true);

            var dimMat = Mat("Constellation Lines Dim", Unlit);
            dimMat.SetColor("_BaseColor", new Color(0.5f, 0.75f, 1f, 0.18f));
            MakeTransparent(dimMat, true);

            var viewer = group.gameObject.AddComponent<ConstellationViewer>();
            viewer.dimLineMaterial = dimMat;
            viewer.constellationName = "ORION  (Mriga)";
            viewer.starNames = System.Array.ConvertAll(stars, x => x.n);
            viewer.stars = starTs;
            viewer.lines = lines;
            viewer.lineMaterial = lineMat;
            viewer.lineWidth = 1.6f;

            // Observation point the player flies to
            var beacon = new GameObject("Orion Observation Point").transform;
            beacon.position = beaconPos;
            var bm = Mat("Beacon", Unlit);
            bm.SetColor("_BaseColor", new Color(3f, 2.2f, 0.6f));
            Sphere("Beacon Light", 1.5f, bm, beacon);
            var ringMat = Mat("Beacon Ring", Unlit);
            ringMat.SetColor("_BaseColor", new Color(2f, 1.5f, 0.4f, 0.8f));
            MakeTransparent(ringMat, true);
            Circle("Beacon Ring", beacon, 10f, 0.4f, ringMat, true);

            var d = beacon.gameObject.AddComponent<Destination>();
            d.id = "orion"; d.bodyRadius = 1.5f; d.exploreRange = 30f; d.solid = false;
            d.focusPoint = group; d.focusDistance = 45f; d.constellation = viewer;
        }

        // ------------------------------------------------------------------ zones beyond the Solar System
        static readonly Vector3 DeepCenter = new Vector3(0f, 0f, 6000f);
        static readonly Vector3 CoreCenter = new Vector3(0f, 0f, -6000f);
        static readonly Vector3 AndromedaCenter = new Vector3(15000f, 0f, 0f);

        static Transform BuildStar(string id, string label, Vector3 pos, float radius, Color core, Color glow, float range = -1f)
        {
            var root = new GameObject(label).transform;
            root.position = pos;
            var m = Mat("Star " + label, Unlit);
            m.SetColor("_BaseColor", core);
            Sphere(label + " Mesh", radius, m, root);
            var g = Mat("Star Glow " + label, Unlit);
            g.SetColor("_BaseColor", glow);
            MakeTransparent(g, true);
            bool giant = radius > 100f;
            Sphere(label + " Glow", radius * (giant ? 1.15f : 1.7f), g, root);
            Sphere(label + " Outer Glow", radius * (giant ? 1.35f : 3.0f), g, root);
            if (id != null)
            {
                var d = root.gameObject.AddComponent<Destination>();
                d.id = id; d.bodyRadius = radius;
                d.exploreRange = range > 0 ? range : radius * 1.3f + 60f;
                d.focusDistance = Mathf.Max(radius * 3.2f, 90f);
            }
            return root;
        }

        static void BuildExoplanet(string id, string label, Transform star, float r, float orbitR, float speed, float glow, float lightIntensity, Color lightColor)
        {
            var light = new GameObject(label + " Starlight").AddComponent<Light>();
            light.transform.SetParent(star, false);
            light.type = LightType.Point;
            light.range = orbitR * 3f;
            light.intensity = lightIntensity;
            light.color = lightColor;
            light.shadows = LightShadows.None;

            var root = new GameObject(label + " (exoplanet)").transform;
            var o = root.gameObject.AddComponent<Orbit>();
            o.center = star; o.radius = orbitR; o.degreesPerSecond = speed; o.angle = 30f;
            root.position = star.position + new Vector3(Mathf.Cos(30f * Mathf.Deg2Rad), 0, Mathf.Sin(30f * Mathf.Deg2Rad)) * orbitR;
            Sphere(label + " Mesh", r, PlanetMat(id, glow), root).AddComponent<Spin>().degreesPerSecond = 10f;
            var d = root.gameObject.AddComponent<Destination>();
            d.id = id; d.bodyRadius = r; d.exploreRange = r * 2.5f + 15f; d.focusDistance = r * 4f + 8f;
        }

        static void BuildAsteroidRun()
        {
            const float radius = 215f, a0 = 20f;
            var root = new GameObject("Asteroid Run").transform;
            float y = 22f + 20f * Mathf.Sin(1f);
            root.position = new Vector3(Mathf.Cos(a0 * Mathf.Deg2Rad) * radius, y, Mathf.Sin(a0 * Mathf.Deg2Rad) * radius);

            var bm = AssetDatabase.LoadAssetAtPath<Material>(Gen + "/Beacon.mat");
            var startRing = Mat("Run Start Ring", Unlit);
            startRing.SetColor("_BaseColor", new Color(3f, 2.2f, 0.6f, 0.9f));
            MakeTransparent(startRing, true);
            Sphere("Start Beacon", 1.8f, bm, root);
            Circle("Start Ring", root, 12f, 0.6f, startRing, true);

            var ringMat = Mat("Run Ring", Unlit);
            ringMat.SetColor("_BaseColor", new Color(3f, 2.2f, 0.6f, 1f));
            MakeTransparent(ringMat, true);

            var runner = root.gameObject.AddComponent<AsteroidRun>();
            runner.rockMat = PlanetMat("rock", 0.08f, "Run Rock");
            runner.ringMat = ringMat;
            runner.radius = radius; runner.startAngle = a0; runner.endAngle = 150f;

            var d = root.gameObject.AddComponent<Destination>();
            d.id = "asteroidrun"; d.bodyRadius = 1.8f; d.exploreRange = 22f; d.solid = false;
            d.focusDistance = 30f; d.optional = true;
        }

        static void BuildDeepSpace()
        {
            var D = DeepCenter;
            // Sirius A + its white dwarf companion
            var sirius = BuildStar("sirius", "Sirius", D + new Vector3(-570, 65, 0), 34f,
                new Color(3.0f, 3.4f, 5.0f), new Color(0.5f, 0.7f, 1f, 0.12f));
            var siriusB = BuildStar(null, "Sirius B", sirius.position + new Vector3(120, 0, 0), 3f,
                new Color(4f, 4f, 5f), new Color(0.7f, 0.8f, 1f, 0.15f));
            var ob = siriusB.gameObject.AddComponent<Orbit>();
            ob.center = sirius; ob.radius = 120f; ob.degreesPerSecond = 8f;

            BuildStar("vega", "Vega", D + new Vector3(570, 175, 130), 48f,
                new Color(3.2f, 3.5f, 5.0f), new Color(0.55f, 0.7f, 1f, 0.12f));
            BuildStar("polaris", "Polaris", D + new Vector3(0, 1300, 400), 300f,
                new Color(5.0f, 4.4f, 2.8f), new Color(1f, 0.9f, 0.6f, 0.12f));

            // Alpha Centauri A, B and Proxima
            var ac = BuildStar("alphacen", "Alpha Centauri", D + new Vector3(375, -240, -375), 24f,
                new Color(5.0f, 4.2f, 2.4f), new Color(1f, 0.85f, 0.5f, 0.12f));
            var acB = BuildStar(null, "Alpha Centauri B", ac.position + new Vector3(80, 0, 0), 17f,
                new Color(5.0f, 3.4f, 1.6f), new Color(1f, 0.7f, 0.4f, 0.12f));
            var o2 = acB.gameObject.AddComponent<Orbit>();
            o2.center = ac; o2.radius = 80f; o2.degreesPerSecond = 6f;
            var proxima = BuildStar(null, "Proxima Centauri", ac.position + new Vector3(-200, 110, -130), 6f,
                new Color(4.0f, 1.0f, 0.4f), new Color(1f, 0.3f, 0.1f, 0.15f));
            BuildExoplanet("proxima_b", "Proxima b", proxima, 3f, 40f, 9f, 0.25f, 4000f, new Color(1f, 0.55f, 0.4f));

            // 51 Pegasi and its hot Jupiter
            var peg = BuildStar(null, "51 Pegasi", D + new Vector3(-350, -520, -950), 24f,
                new Color(5.0f, 4.4f, 3.0f), new Color(1f, 0.9f, 0.6f, 0.1f));
            BuildExoplanet("pegasi_b", "51 Pegasi b", peg, 14f, 95f, 22f, 0.45f, 14000f, new Color(1f, 0.92f, 0.8f));

            BuildConstellation("bigdipper", "BIG DIPPER  (Saptarishi)", 12.4f, 55f, 16f,
                new (string, float, float, float, Color)[]
                {
                    ("Dubhe", 11.062f, 61.75f, 6f, new Color(4.5f, 3.6f, 2.2f)),
                    ("Merak", 11.031f, 56.38f, 5f, new Color(2.8f, 3.2f, 4.5f)),
                    ("Phecda", 11.897f, 53.69f, 5f, new Color(2.8f, 3.2f, 4.5f)),
                    ("Megrez", 12.257f, 57.03f, 4f, new Color(2.8f, 3.2f, 4.5f)),
                    ("Alioth", 12.900f, 55.96f, 6f, new Color(2.8f, 3.2f, 4.5f)),
                    ("Mizar", 13.399f, 54.93f, 5.5f, new Color(2.8f, 3.2f, 4.5f)),
                    ("Alkaid", 13.792f, 49.31f, 5.5f, new Color(2.6f, 3.0f, 5.0f)),
                },
                new[] { new Vector2Int(0, 1), new Vector2Int(1, 2), new Vector2Int(2, 3), new Vector2Int(3, 0),
                        new Vector2Int(3, 4), new Vector2Int(4, 5), new Vector2Int(5, 6) },
                D + new Vector3(-505, -130, -570), D + new Vector3(-1430, 835, 925));

            BuildConstellation("scorpius", "SCORPIUS  (Vrischika)", 16.8f, -32f, 14f,
                new (string, float, float, float, Color)[]
                {
                    ("Acrab", 16.091f, -19.81f, 4.5f, new Color(2.8f, 3.2f, 4.5f)),
                    ("Dschubba", 16.006f, -22.62f, 5f, new Color(2.8f, 3.2f, 4.5f)),
                    ("Fang", 15.981f, -26.11f, 4f, new Color(2.8f, 3.2f, 4.5f)),
                    ("Alniyat", 16.353f, -25.59f, 4f, new Color(2.8f, 3.2f, 4.5f)),
                    ("Antares", 16.490f, -26.43f, 8f, new Color(5.0f, 1.5f, 0.5f)),
                    ("", 16.598f, -28.22f, 3.5f, new Color(2.8f, 3.2f, 4.5f)),
                    ("Larawag", 16.836f, -34.29f, 4.5f, new Color(4.0f, 3.0f, 2.0f)),
                    ("", 16.864f, -38.05f, 3.5f, new Color(2.8f, 3.2f, 4.5f)),
                    ("", 16.910f, -42.36f, 3.5f, new Color(2.8f, 3.2f, 4.5f)),
                    ("", 17.203f, -43.24f, 3.5f, new Color(2.8f, 3.2f, 4.5f)),
                    ("Sargas", 17.622f, -43.00f, 5f, new Color(4.0f, 3.6f, 2.6f)),
                    ("", 17.793f, -40.13f, 3.5f, new Color(2.8f, 3.2f, 4.5f)),
                    ("", 17.708f, -39.03f, 3.5f, new Color(2.8f, 3.2f, 4.5f)),
                    ("Shaula", 17.560f, -37.10f, 6f, new Color(2.6f, 3.0f, 5.0f)),
                    ("Lesath", 17.513f, -37.30f, 3.5f, new Color(2.8f, 3.2f, 4.5f)),
                },
                new[] { new Vector2Int(0, 1), new Vector2Int(1, 2), new Vector2Int(1, 3), new Vector2Int(3, 4),
                        new Vector2Int(4, 5), new Vector2Int(5, 6), new Vector2Int(6, 7), new Vector2Int(7, 8),
                        new Vector2Int(8, 9), new Vector2Int(9, 10), new Vector2Int(10, 11), new Vector2Int(11, 12),
                        new Vector2Int(12, 13), new Vector2Int(13, 14) },
                D + new Vector3(530, -110, -615), D + new Vector3(1500, -570, 925));
        }

        // The 12 rashis (zodiac): Scorpius is built in BuildDeepSpace, the other 11 sit in a ring around Deep Space.
        static void BuildZodiacRing()
        {
            var D = DeepCenter;
            BuildConstellation("aries", "ARIES  (Mesha)", 2.2f, 23f, 15f,
                new (string, float, float, float, Color)[]
                {
                    ("Hamal", 2.12f, 23.46f, 6f, new Color(5.0f, 2.6f, 1.0f)),
                    ("Sheratan", 1.911f, 20.81f, 5f, new Color(2.8f, 3.2f, 4.5f)),
                    ("Mesarthim", 1.892f, 19.29f, 4f, new Color(2.8f, 3.2f, 4.5f)),
                    ("41 Arietis", 2.833f, 27.26f, 4f, new Color(2.8f, 3.2f, 4.5f)),
                },
                new[] { new Vector2Int(3, 0), new Vector2Int(0, 1), new Vector2Int(1, 2) },
                D + new Vector3(1300f, 0f, 0f), D + new Vector3(1950f, 250f, 0f), true);
            BuildConstellation("taurus", "TAURUS  (Vrishabha)", 4.6f, 19f, 15f,
                new (string, float, float, float, Color)[]
                {
                    ("Aldebaran", 4.599f, 16.51f, 8f, new Color(5.0f, 2.6f, 1.0f)),
                    ("Elnath", 5.438f, 28.61f, 5.5f, new Color(2.8f, 3.2f, 4.5f)),
                    ("Tianguan", 5.627f, 21.14f, 4.5f, new Color(2.8f, 3.2f, 4.5f)),
                    ("", 4.477f, 15.87f, 4f, new Color(2.8f, 3.2f, 4.5f)),
                    ("", 4.33f, 15.63f, 4f, new Color(4.5f, 3.8f, 2.4f)),
                    ("", 4.382f, 17.54f, 4f, new Color(4.5f, 3.8f, 2.4f)),
                    ("", 4.477f, 19.18f, 4f, new Color(4.5f, 3.8f, 2.4f)),
                    ("", 4.011f, 12.49f, 4f, new Color(2.8f, 3.2f, 4.5f)),
                    ("Pleiades", 3.791f, 24.11f, 6f, new Color(2.6f, 3.0f, 5.0f)),
                },
                new[] { new Vector2Int(7, 4), new Vector2Int(4, 5), new Vector2Int(5, 6), new Vector2Int(6, 1), new Vector2Int(4, 3), new Vector2Int(3, 0), new Vector2Int(0, 2) },
                D + new Vector3(1094f, 119f, 703f), D + new Vector3(1640f, 369f, 1054f), true);
            BuildConstellation("gemini", "GEMINI  (Mithuna)", 7.1f, 23f, 15f,
                new (string, float, float, float, Color)[]
                {
                    ("Castor", 7.577f, 31.89f, 6f, new Color(2.8f, 3.2f, 4.5f)),
                    ("Pollux", 7.755f, 28.03f, 6.5f, new Color(5.0f, 2.6f, 1.0f)),
                    ("Alhena", 6.629f, 16.4f, 5.5f, new Color(2.8f, 3.2f, 4.5f)),
                    ("Mebsuta", 6.732f, 25.13f, 4.5f, new Color(4.5f, 3.8f, 2.4f)),
                    ("Tejat", 6.383f, 22.51f, 4.5f, new Color(5.0f, 2.6f, 1.0f)),
                    ("Wasat", 7.335f, 21.98f, 4f, new Color(2.8f, 3.2f, 4.5f)),
                },
                new[] { new Vector2Int(0, 1), new Vector2Int(0, 3), new Vector2Int(3, 4), new Vector2Int(1, 5), new Vector2Int(5, 2) },
                D + new Vector3(540f, -34f, 1183f), D + new Vector3(810f, 216f, 1774f), true);
            BuildConstellation("cancer", "CANCER  (Karka)", 8.6f, 18f, 15f,
                new (string, float, float, float, Color)[]
                {
                    ("Acubens", 8.975f, 11.86f, 4f, new Color(2.8f, 3.2f, 4.5f)),
                    ("Asellus Australis", 8.745f, 18.15f, 4.5f, new Color(5.0f, 2.6f, 1.0f)),
                    ("Asellus Borealis", 8.721f, 21.47f, 4f, new Color(2.8f, 3.2f, 4.5f)),
                    ("Tarf", 8.275f, 9.19f, 4.5f, new Color(5.0f, 2.6f, 1.0f)),
                    ("", 8.778f, 28.76f, 4f, new Color(4.5f, 3.8f, 2.4f)),
                    ("Beehive Cluster", 8.667f, 19.67f, 5f, new Color(2.6f, 3.0f, 5.0f)),
                },
                new[] { new Vector2Int(3, 1), new Vector2Int(1, 0), new Vector2Int(1, 2), new Vector2Int(2, 4) },
                D + new Vector3(-185f, -109f, 1287f), D + new Vector3(-278f, 141f, 1930f), true);
            BuildConstellation("leo", "LEO  (Simha)", 10.6f, 18f, 15f,
                new (string, float, float, float, Color)[]
                {
                    ("Regulus", 10.14f, 11.97f, 7f, new Color(2.6f, 3.0f, 5.0f)),
                    ("", 10.122f, 16.76f, 4f, new Color(2.8f, 3.2f, 4.5f)),
                    ("Algieba", 10.333f, 19.84f, 6f, new Color(5.0f, 2.6f, 1.0f)),
                    ("Adhafera", 10.278f, 23.42f, 4f, new Color(2.8f, 3.2f, 4.5f)),
                    ("Rasalas", 9.879f, 26.01f, 4f, new Color(5.0f, 2.6f, 1.0f)),
                    ("Ras Elased", 9.764f, 23.77f, 4.5f, new Color(4.5f, 3.8f, 2.4f)),
                    ("Zosma", 11.235f, 20.52f, 5f, new Color(2.8f, 3.2f, 4.5f)),
                    ("Chertan", 11.237f, 15.43f, 4.5f, new Color(2.8f, 3.2f, 4.5f)),
                    ("Denebola", 11.818f, 14.57f, 6f, new Color(2.8f, 3.2f, 4.5f)),
                },
                new[] { new Vector2Int(0, 1), new Vector2Int(1, 2), new Vector2Int(2, 3), new Vector2Int(3, 4), new Vector2Int(4, 5), new Vector2Int(2, 6), new Vector2Int(6, 8), new Vector2Int(8, 7), new Vector2Int(7, 0), new Vector2Int(6, 7) },
                D + new Vector3(-851f, 65f, 982f), D + new Vector3(-1277f, 315f, 1474f), true);
            BuildConstellation("virgo", "VIRGO  (Kanya)", 12.7f, 0f, 15f,
                new (string, float, float, float, Color)[]
                {
                    ("Spica", 13.42f, -11.16f, 7.5f, new Color(2.6f, 3.0f, 5.0f)),
                    ("Porrima", 12.694f, -1.45f, 5f, new Color(2.8f, 3.2f, 4.5f)),
                    ("Vindemiatrix", 13.036f, 10.96f, 5f, new Color(4.5f, 3.8f, 2.4f)),
                    ("Zaniah", 12.332f, -0.67f, 4f, new Color(2.8f, 3.2f, 4.5f)),
                    ("Zavijava", 11.845f, 1.76f, 4.5f, new Color(4.5f, 3.8f, 2.4f)),
                    ("Minelauva", 12.927f, 3.4f, 4.5f, new Color(5.0f, 2.6f, 1.0f)),
                    ("Heze", 13.578f, -0.6f, 4f, new Color(2.8f, 3.2f, 4.5f)),
                },
                new[] { new Vector2Int(4, 3), new Vector2Int(3, 1), new Vector2Int(1, 5), new Vector2Int(5, 2), new Vector2Int(1, 0), new Vector2Int(5, 6), new Vector2Int(6, 0) },
                D + new Vector3(-1247f, 91f, 366f), D + new Vector3(-1871f, 341f, 549f), true);
            BuildConstellation("libra", "LIBRA  (Tula)", 15.2f, -18f, 15f,
                new (string, float, float, float, Color)[]
                {
                    ("Zubenelgenubi", 14.848f, -16.04f, 5.5f, new Color(2.8f, 3.2f, 4.5f)),
                    ("Zubeneschamali", 15.283f, -9.38f, 5.5f, new Color(2.6f, 3.0f, 5.0f)),
                    ("Zubenelakrab", 15.592f, -14.79f, 4.5f, new Color(5.0f, 2.6f, 1.0f)),
                    ("Brachium", 15.068f, -25.28f, 4.5f, new Color(5.0f, 2.6f, 1.0f)),
                    ("", 15.617f, -28.13f, 4f, new Color(5.0f, 2.6f, 1.0f)),
                },
                new[] { new Vector2Int(0, 1), new Vector2Int(1, 2), new Vector2Int(2, 0), new Vector2Int(0, 3), new Vector2Int(2, 4) },
                D + new Vector3(-1247f, -91f, -366f), D + new Vector3(-1871f, 159f, -549f), true);
            BuildConstellation("sagittarius", "SAGITTARIUS  (Dhanu)", 18.6f, -29f, 15f,
                new (string, float, float, float, Color)[]
                {
                    ("Kaus Australis", 18.403f, -34.38f, 6f, new Color(2.8f, 3.2f, 4.5f)),
                    ("Kaus Media", 18.35f, -29.83f, 4.5f, new Color(5.0f, 2.6f, 1.0f)),
                    ("Kaus Borealis", 18.466f, -25.42f, 5f, new Color(5.0f, 2.6f, 1.0f)),
                    ("Nunki", 18.921f, -26.3f, 6f, new Color(2.6f, 3.0f, 5.0f)),
                    ("Ascella", 19.044f, -29.88f, 5f, new Color(2.8f, 3.2f, 4.5f)),
                    ("", 18.761f, -26.99f, 4f, new Color(2.8f, 3.2f, 4.5f)),
                    ("", 19.116f, -27.67f, 4f, new Color(5.0f, 2.6f, 1.0f)),
                    ("Alnasl", 18.097f, -30.42f, 4.5f, new Color(5.0f, 2.6f, 1.0f)),
                },
                new[] { new Vector2Int(7, 1), new Vector2Int(1, 0), new Vector2Int(0, 7), new Vector2Int(1, 2), new Vector2Int(2, 5), new Vector2Int(1, 5), new Vector2Int(5, 3), new Vector2Int(3, 6), new Vector2Int(6, 4), new Vector2Int(4, 5), new Vector2Int(4, 0) },
                D + new Vector3(-851f, -65f, -982f), D + new Vector3(-1277f, 185f, -1474f), true);
            BuildConstellation("capricornus", "CAPRICORNUS  (Makara)", 21.0f, -19f, 15f,
                new (string, float, float, float, Color)[]
                {
                    ("Algedi", 20.3f, -12.54f, 5f, new Color(4.5f, 3.8f, 2.4f)),
                    ("Dabih", 20.35f, -14.78f, 5.5f, new Color(4.5f, 3.8f, 2.4f)),
                    ("", 20.768f, -25.27f, 4f, new Color(2.8f, 3.2f, 4.5f)),
                    ("", 20.864f, -26.92f, 4f, new Color(5.0f, 2.6f, 1.0f)),
                    ("", 21.444f, -22.41f, 4f, new Color(4.5f, 3.8f, 2.4f)),
                    ("Deneb Algedi", 21.784f, -16.13f, 5.5f, new Color(2.8f, 3.2f, 4.5f)),
                    ("Nashira", 21.668f, -16.66f, 4.5f, new Color(2.8f, 3.2f, 4.5f)),
                    ("", 21.099f, -17.23f, 4f, new Color(2.8f, 3.2f, 4.5f)),
                },
                new[] { new Vector2Int(0, 1), new Vector2Int(1, 2), new Vector2Int(2, 3), new Vector2Int(3, 4), new Vector2Int(4, 5), new Vector2Int(5, 6), new Vector2Int(6, 7), new Vector2Int(7, 0) },
                D + new Vector3(-185f, 109f, -1287f), D + new Vector3(-278f, 359f, -1930f), true);
            BuildConstellation("aquarius", "AQUARIUS  (Kumbha)", 22.0f, -6f, 15f,
                new (string, float, float, float, Color)[]
                {
                    ("Sadalsuud", 21.526f, -5.57f, 6f, new Color(4.5f, 3.8f, 2.4f)),
                    ("Sadalmelik", 22.096f, -0.32f, 6f, new Color(4.5f, 3.8f, 2.4f)),
                    ("Sadachbia", 22.361f, -1.39f, 4.5f, new Color(2.8f, 3.2f, 4.5f)),
                    ("", 22.481f, -0.02f, 4f, new Color(2.8f, 3.2f, 4.5f)),
                    ("", 22.589f, -0.12f, 4f, new Color(2.8f, 3.2f, 4.5f)),
                    ("Skat", 22.911f, -15.82f, 4.5f, new Color(2.8f, 3.2f, 4.5f)),
                    ("", 22.877f, -7.58f, 4f, new Color(5.0f, 2.6f, 1.0f)),
                    ("Albali", 20.795f, -9.5f, 4f, new Color(2.8f, 3.2f, 4.5f)),
                },
                new[] { new Vector2Int(7, 0), new Vector2Int(0, 1), new Vector2Int(1, 2), new Vector2Int(2, 3), new Vector2Int(3, 4), new Vector2Int(1, 6), new Vector2Int(6, 5) },
                D + new Vector3(540f, 34f, -1183f), D + new Vector3(810f, 284f, -1774f), true);
            BuildConstellation("pisces", "PISCES  (Meena)", 0.6f, 7f, 15f,
                new (string, float, float, float, Color)[]
                {
                    ("Alrescha", 2.034f, 2.76f, 5f, new Color(2.8f, 3.2f, 4.5f)),
                    ("", 1.525f, 15.35f, 4.5f, new Color(4.5f, 3.8f, 2.4f)),
                    ("", 1.757f, 9.16f, 4f, new Color(5.0f, 2.6f, 1.0f)),
                    ("", -0.011f, 6.86f, 4f, new Color(2.8f, 3.2f, 4.5f)),
                    ("", -0.334f, 5.63f, 4f, new Color(2.8f, 3.2f, 4.5f)),
                    ("", -0.714f, 3.28f, 4.5f, new Color(4.5f, 3.8f, 2.4f)),
                    ("", -0.551f, 1.26f, 4f, new Color(2.8f, 3.2f, 4.5f)),
                    ("", -0.3f, 1.78f, 4f, new Color(2.8f, 3.2f, 4.5f)),
                    ("", 0.811f, 7.59f, 4f, new Color(5.0f, 2.6f, 1.0f)),
                    ("", 1.049f, 7.89f, 4f, new Color(5.0f, 2.6f, 1.0f)),
                    ("", -0.534f, 6.38f, 4f, new Color(5.0f, 2.6f, 1.0f)),
                },
                new[] { new Vector2Int(0, 9), new Vector2Int(9, 8), new Vector2Int(8, 3), new Vector2Int(3, 4), new Vector2Int(4, 10), new Vector2Int(10, 5), new Vector2Int(5, 6), new Vector2Int(6, 7), new Vector2Int(7, 4), new Vector2Int(0, 2), new Vector2Int(2, 1) },
                D + new Vector3(1094f, -119f, -703f), D + new Vector3(1640f, 131f, -1054f), true);
        }

        static void BuildConstellation(string id, string title, float raC, float decC, float degScale,
            (string n, float ra, float dec, float size, Color c)[] stars, Vector2Int[] lines, Vector3 beaconPos, Vector3 center, bool optional = false)
        {
            var group = new GameObject(title + " (constellation)").transform;
            group.position = center;
            group.rotation = Quaternion.LookRotation(center - beaconPos, Vector3.up);
            var starTs = new Transform[stars.Length];
            for (int i = 0; i < stars.Length; i++)
            {
                var st = stars[i];
                float x = -(st.ra - raC) * 15f * Mathf.Cos(st.dec * Mathf.Deg2Rad);
                float y = st.dec - decC;
                var m = Mat($"Star {id} {i}", Unlit);
                m.SetColor("_BaseColor", st.c);
                var go = Sphere(string.IsNullOrEmpty(st.n) ? "Star" : st.n, st.size, m, group);
                go.transform.localScale *= 1.8f;
                go.transform.localPosition = new Vector3(x, y, 0) * degScale * 1.5f;
                starTs[i] = go.transform;
            }
            var lineMat = AssetDatabase.LoadAssetAtPath<Material>(Gen + "/Constellation Lines.mat");
            var dimMat = AssetDatabase.LoadAssetAtPath<Material>(Gen + "/Constellation Lines Dim.mat");
            var viewer = group.gameObject.AddComponent<ConstellationViewer>();
            viewer.stars = starTs;
            viewer.lines = lines;
            viewer.lineMaterial = lineMat;
            viewer.dimLineMaterial = dimMat;
            viewer.lineWidth = 1.6f;
            viewer.constellationName = title;
            viewer.starNames = System.Array.ConvertAll(stars, x => x.n);

            var beacon = new GameObject(title + " Observation Point").transform;
            beacon.position = beaconPos;
            var bm = AssetDatabase.LoadAssetAtPath<Material>(Gen + "/Beacon.mat");
            var rm = AssetDatabase.LoadAssetAtPath<Material>(Gen + "/Beacon Ring.mat");
            Sphere("Beacon Light", 1.5f, bm, beacon);
            Circle("Beacon Ring", beacon, 10f, 0.4f, rm, true);
            var d = beacon.gameObject.AddComponent<Destination>();
            d.id = id; d.bodyRadius = 1.5f; d.exploreRange = 30f; d.solid = false;
            d.focusPoint = group; d.focusDistance = 45f; d.constellation = viewer;
            d.optional = optional;
        }

        static void BuildGalacticCentre()
        {
            var G = CoreCenter;
            var root = new GameObject("Sagittarius A* (black hole)").transform;
            root.position = G;
            const float R = 20f;

            var black = Mat("Event Horizon", Unlit);
            black.SetColor("_BaseColor", Color.black);
            Sphere("Event Horizon", R, black, root);

            var halo = Mat("Black Hole Halo", Unlit);
            halo.SetTexture("_BaseMap", T("black_hole_halo"));
            halo.SetColor("_BaseColor", new Color(3.0f, 2.2f, 1.4f, 1f));
            MakeTransparent(halo, true);
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Photon Ring";
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(root, false);
            q.transform.localScale = Vector3.one * (R * 1.08f / 0.52f) * 2f;
            q.GetComponent<MeshRenderer>().sharedMaterial = halo;
            q.AddComponent<Billboard>();

            var diskMesh = RingMesh("Accretion Disk", R * 1.6f, R * 5.5f, 160);
            var diskMat = Mat("Accretion Disk", Unlit);
            diskMat.SetTexture("_BaseMap", T("accretion_disk"));
            diskMat.SetColor("_BaseColor", new Color(3.2f, 2.4f, 1.6f, 1f));
            MakeTransparent(diskMat, true);
            var disk = new GameObject("Accretion Disk");
            disk.transform.SetParent(root, false);
            disk.transform.localRotation = Quaternion.Euler(12f, 0f, 0f);
            disk.AddComponent<MeshFilter>().sharedMesh = diskMesh;
            disk.AddComponent<MeshRenderer>().sharedMaterial = diskMat;
            disk.AddComponent<Spin>().degreesPerSecond = 25f;

            var d = root.gameObject.AddComponent<Destination>();
            d.id = "sgra"; d.bodyRadius = R; d.exploreRange = 90f; d.focusDistance = 170f; d.gravity = 25f;

            // S-stars racing around the black hole
            var rng = new System.Random(4);
            for (int i = 0; i < 7; i++)
            {
                float rad = 170f + i * 28f;
                var m = Mat("S-Star " + i, Unlit);
                m.SetColor("_BaseColor", new Color(3.5f, 3.8f, 5f));
                var s = new GameObject("S-Star " + i).transform;
                Sphere("Star", 2.2f, m, s);
                var o = s.gameObject.AddComponent<Orbit>();
                o.center = root; o.radius = rad; o.degreesPerSecond = 14f - i * 1.4f; o.angle = (float)rng.NextDouble() * 360f;
                s.position = G + new Vector3(rad, 0, 0);
            }
        }

        static (Transform galaxy, Transform view) BuildAndromeda()
        {
            var A = AndromedaCenter;
            var galaxy = new GameObject("Andromeda Galaxy").transform;
            galaxy.position = A + new Vector3(0, 120, 900);
            var m = Mat("Andromeda", Unlit);
            m.SetTexture("_BaseMap", T("andromeda"));
            m.SetColor("_BaseColor", new Color(2.2f, 2.0f, 1.9f, 1f));
            MakeTransparent(m, true);
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Andromeda Disk";
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(galaxy, false);
            q.transform.localRotation = Quaternion.Euler(-68f, 0f, 38f);
            q.transform.localScale = Vector3.one * 1700f;
            q.GetComponent<MeshRenderer>().sharedMaterial = m;

            var view = new GameObject("Andromeda Viewpoint").transform;
            view.position = A + new Vector3(0, 0, -150);
            view.rotation = Quaternion.LookRotation(galaxy.position - view.position, Vector3.up);
            return (galaxy, view);
        }

        static void BuildGates()
        {
            var D = DeepCenter; var G = CoreCenter;
            Gate("Warp Gate to Deep Space", new Vector3(-260, 10, 640), Vector3.forward, 0, 1,
                D + new Vector3(0, 30, -750), Vector3.forward, false,
                "Welcome to Deep Space! These are famous stars and star patterns near our Sun. Explore them all!");
            Gate("Warp Gate to the Solar System", D + new Vector3(-160, 0, -900), Vector3.back, 1, 0,
                new Vector3(0, 10, -210), Vector3.forward, false,
                "Back home in the Solar System.");
            Gate("Warp Gate to the Galactic Centre", D + new Vector3(0, 0, 740), Vector3.forward, 1, 2,
                G + new Vector3(0, 40, -480), Vector3.forward, true,
                "We're at the centre of the Milky Way, 26,000 light-years from home. Careful... that's a black hole. Its gravity will pull us in!");
        }

        static void Gate(string label, Vector3 pos, Vector3 facing, int zone, int target, Vector3 exitPos, Vector3 exitFacing, bool locked, string msg)
        {
            var root = new GameObject(label).transform;
            root.position = pos;
            root.rotation = Quaternion.LookRotation(facing, Vector3.up);
            const float r = 22f;

            var portal = AssetDatabase.LoadAssetAtPath<Material>(Gen + "/Warp Portal.mat");
            if (portal == null)
            {
                portal = Mat("Warp Portal", Unlit);
                portal.SetTexture("_BaseMap", T("warp_portal"));
                portal.SetColor("_BaseColor", new Color(1.6f, 2.0f, 3.0f, 1f));
                MakeTransparent(portal, true);
            }
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Portal";
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(root, false);
            q.transform.localScale = Vector3.one * r * 2f;
            q.GetComponent<MeshRenderer>().sharedMaterial = portal;
            var sp = q.AddComponent<Spin>();
            sp.axis = Vector3.forward; sp.degreesPerSecond = 40f;

            var ringMat = AssetDatabase.LoadAssetAtPath<Material>(Gen + (locked ? "/Gate Ring Locked.mat" : "/Gate Ring.mat"));
            if (ringMat == null)
            {
                ringMat = Mat(locked ? "Gate Ring Locked" : "Gate Ring", Unlit);
                ringMat.SetColor("_BaseColor", locked ? new Color(3f, 0.6f, 0.4f, 0.9f) : new Color(1.2f, 2.2f, 4f, 0.9f));
                MakeTransparent(ringMat, true);
            }
            var ringHolder = new GameObject("Ring").transform;
            ringHolder.SetParent(root, false);
            ringHolder.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Circle("Ring", ringHolder, r, 1.6f, ringMat, true);

            var exit = new GameObject(label + " Exit").transform;
            exit.position = exitPos;
            exit.rotation = Quaternion.LookRotation(exitFacing, Vector3.up);

            var g = root.gameObject.AddComponent<WarpGate>();
            g.label = label; g.zone = zone; g.targetZone = target; g.exit = exit; g.radius = r;
            g.requiresAllOtherStops = locked; g.arrivalMessage = msg;
        }

        static Mesh RingMesh(string name, float inner, float outer, int seg)
        {
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                verts.Add(dir * inner); uvs.Add(new Vector2(0, i / (float)seg));
                verts.Add(dir * outer); uvs.Add(new Vector2(1, i / (float)seg));
                if (i < seg) { int k = i * 2; tris.AddRange(new[] { k, k + 1, k + 3, k, k + 3, k + 2 }); }
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            SaveAsset(mesh, $"{Gen}/{name}.asset");
            return mesh;
        }

        // ------------------------------------------------------------------ far-away sky objects
        static void BuildSkyObjects()
        {
            var layer = new GameObject("Sky Objects (unreachable)");
            layer.AddComponent<SkyLayer>();
            const float D = 3200f;
            var skyMats = new Dictionary<string, Material>();

            Transform Obj(string name, string desc, Vector3 dir, float labelOffset)
            {
                var t = new GameObject(name).transform;
                t.SetParent(layer.transform, false);
                t.localPosition = dir.normalized * D;
                t.gameObject.AddComponent<Billboard>();
                var so = t.gameObject.AddComponent<SkyObject>();
                so.displayName = name; so.description = desc; so.labelOffset = labelOffset;
                return t;
            }
            GameObject Quad(Transform parent, string tex, Color col, float size, Vector3 local, float rotZ = 0f)
            {
                string key = tex + col;
                if (!skyMats.TryGetValue(key, out var m))
                {
                    m = Mat($"Sky {tex} {skyMats.Count}", Unlit);
                    m.SetTexture("_BaseMap", T(tex));
                    m.SetColor("_BaseColor", col);
                    MakeTransparent(m, true);
                    skyMats[key] = m;
                }
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(q.GetComponent<Collider>());
                q.name = tex;
                q.transform.SetParent(parent, false);
                q.transform.localPosition = local;
                q.transform.localRotation = Quaternion.Euler(0, 0, rotZ);
                q.transform.localScale = new Vector3(size, size, 1f);
                var mr = q.GetComponent<MeshRenderer>();
                mr.sharedMaterial = m;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                return q;
            }

            var eagle = Obj("Eagle Nebula (M16)", "Star-forming cloud, 5,700 light-years away", new Vector3(0.55f, 0.35f, 0.76f), 270f);
            Quad(eagle, "sky_eagle", new Color(1.4f, 1.3f, 1.3f, 1f), 520f, Vector3.zero);

            var crab = Obj("Crab Nebula (M1)", "Remains of a star seen exploding in 1054", new Vector3(-0.7f, 0.25f, 0.67f), 200f);
            Quad(crab, "sky_crab", new Color(1.5f, 1.3f, 1.2f, 1f), 380f, Vector3.zero, 20f);
            Quad(crab, "sky_glow", new Color(2f, 2.4f, 3f, 1f), 30f, Vector3.zero);

            var helix = Obj("Helix Nebula", "A dying Sun-like star, 650 light-years away", new Vector3(-0.45f, -0.5f, -0.74f), 190f);
            Quad(helix, "sky_helix", new Color(1.4f, 1.4f, 1.4f, 1f), 360f, Vector3.zero);

            var carina = Obj("Carina Nebula", "Giant star nursery, 8,500 light-years away", new Vector3(0.8f, -0.3f, -0.52f), 330f);
            Quad(carina, "sky_carina", new Color(1.2f, 1.1f, 1.0f, 1f), 650f, Vector3.zero, -15f);

            var vela = Obj("Vela Pulsar", "Spinning neutron star: 11 turns every second", new Vector3(-0.85f, -0.2f, -0.48f), 120f);
            Quad(vela, "sky_glow", new Color(3f, 3.6f, 5f, 1f), 70f, Vector3.zero);
            var beams = new GameObject("Beams").transform;
            beams.SetParent(vela, false);
            beams.localRotation = Quaternion.Euler(0, 0, 25f);
            var spin = beams.gameObject.AddComponent<Spin>();
            spin.axis = Vector3.forward; spin.degreesPerSecond = 300f;
            var b1 = Quad(beams, "sky_beam", new Color(1.2f, 1.8f, 3f, 1f), 1f, new Vector3(0, -230f, 0));
            b1.transform.localScale = new Vector3(110f, 460f, 1f);
            var b2 = Quad(beams, "sky_beam", new Color(1.2f, 1.8f, 3f, 1f), 1f, new Vector3(0, 230f, 0), 180f);
            b2.transform.localScale = new Vector3(110f, 460f, 1f);

            var cyg = Obj("Cygnus X-1", "Black hole pulling gas off a giant blue star", new Vector3(0.3f, 0.7f, -0.65f), 120f);
            Quad(cyg, "black_hole_halo", new Color(2.2f, 1.7f, 1.2f, 1f), 130f, Vector3.zero);
            Quad(cyg, "sky_glow", new Color(2.2f, 2.8f, 5f, 1f), 120f, new Vector3(190f, 30f, 0));
            var stream = Quad(cyg, "sky_beam", new Color(2.5f, 1.6f, 1f, 1f), 1f, new Vector3(95f, 15f, 0), 98f);
            stream.transform.localScale = new Vector3(24f, 175f, 1f);

            var lmc = Obj("Large Magellanic Cloud", "Small galaxy orbiting the Milky Way, 160,000 light-years away", new Vector3(-0.2f, -0.85f, 0.48f), 300f);
            Quad(lmc, "sky_lmc", new Color(1.1f, 1.1f, 1.2f, 1f), 600f, Vector3.zero, 30f);

            var m51 = Obj("Whirlpool Galaxy (M51)", "Spiral galaxy, 31 million light-years away", new Vector3(0.15f, 0.9f, 0.4f), 140f);
            Quad(m51, "andromeda", new Color(1.4f, 1.4f, 1.6f, 1f), 260f, Vector3.zero, 50f);

            var ple = Obj("Pleiades (Krittika)", "The Seven Sisters star cluster, 444 light-years away", new Vector3(0.35f, 0.45f, 0.82f), 150f);
            Quad(ple, "sky_pleiades_haze", new Color(1.2f, 1.2f, 1.4f, 1f), 300f, Vector3.zero);
            var sis = new[] { new Vector2(-60, 40), new Vector2(-20, 55), new Vector2(15, 30), new Vector2(50, 50), new Vector2(30, -10), new Vector2(-30, -5), new Vector2(70, 5) };
            foreach (var p in sis) Quad(ple, "sky_glow", new Color(2.4f, 2.8f, 4.5f, 1f), 34f, new Vector3(p.x, p.y, -1f));

            var q3c = Obj("Quasar 3C 273", "A feeding giant black hole, 2.4 billion light-years away", new Vector3(0.92f, 0.08f, 0.38f), 110f);
            Quad(q3c, "sky_glow", new Color(3.5f, 3.2f, 4.5f, 1f), 60f, Vector3.zero);
            var jet = Quad(q3c, "sky_beam", new Color(1.5f, 1.8f, 3f, 1f), 1f, new Vector3(-70f, 0, 0), -90f);
            jet.transform.localScale = new Vector3(26f, 150f, 1f);
        }

        // ------------------------------------------------------------------ outer Solar System, more stars, secrets
        static void BuildOuterSolarSystem()
        {
            // Pluto + Charon
            var pluto = new GameObject("Pluto").transform;
            var po = pluto.gameObject.AddComponent<Orbit>();
            po.radius = 625f; po.degreesPerSecond = 0.12f; po.angle = 250f;
            pluto.position = new Vector3(Mathf.Cos(250f * Mathf.Deg2Rad), 0, Mathf.Sin(250f * Mathf.Deg2Rad)) * 625f;
            Sphere("Pluto Mesh", 2.6f, PlanetMat("pluto", 1.0f), pluto).AddComponent<Spin>().degreesPerSecond = 6f;
            OrbitLine("Pluto Orbit", 625f);
            var pd = pluto.gameObject.AddComponent<Destination>();
            pd.id = "pluto"; pd.bodyRadius = 2.6f; pd.exploreRange = 18f; pd.focusDistance = 14f;
            var charon = new GameObject("Charon").transform;
            var co = charon.gameObject.AddComponent<Orbit>();
            co.center = pluto; co.radius = 8f; co.degreesPerSecond = 15f;
            charon.position = pluto.position + new Vector3(8, 0, 0);
            Sphere("Charon Mesh", 1.3f, PlanetMat("moon", 0.8f, "Charon"), charon);
            var chd = charon.gameObject.AddComponent<Destination>();
            chd.id = "charon"; chd.bodyRadius = 1.3f; chd.exploreRange = 7f; chd.focusDistance = 6f; chd.optional = true;

            // Kuiper Belt: a sparse ring of icy bodies
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var src = tmp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(tmp);
            var rng = new System.Random(11);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var combine = new List<CombineInstance>();
            for (int i = 0; i < 520; i++)
            {
                float ang = R(0, Mathf.PI * 2), rad = R(590f, 760f);
                var pos = new Vector3(Mathf.Cos(ang) * rad, R(-1, 1) * R(0, 22f), Mathf.Sin(ang) * rad);
                float s = Mathf.Pow(R(0, 1), 3f) * 2.2f + 0.35f;
                combine.Add(new CombineInstance { mesh = src, transform = Matrix4x4.TRS(pos, Quaternion.Euler(R(0, 360), R(0, 360), 0), new Vector3(s * R(0.6f, 1.4f), s * R(0.5f, 1f), s * R(0.6f, 1.4f))) });
            }
            var kmesh = new Mesh { name = "Kuiper Belt", indexFormat = IndexFormat.UInt32 };
            kmesh.CombineMeshes(combine.ToArray(), true, true);
            SaveAsset(kmesh, Gen + "/KuiperBelt.asset");
            var kb = new GameObject("Kuiper Belt");
            kb.AddComponent<MeshFilter>().sharedMesh = kmesh;
            kb.AddComponent<MeshRenderer>().sharedMaterial = PlanetMat("ice", 0.3f, "Kuiper Ice");
            kb.AddComponent<Spin>().degreesPerSecond = 0.15f;

            // Arrokoth: the snowman-shaped stop inside the belt
            var arr = new GameObject("Arrokoth (Kuiper Belt)").transform;
            var ao = arr.gameObject.AddComponent<Orbit>();
            ao.radius = 700f; ao.degreesPerSecond = 0.1f; ao.angle = 30f;
            arr.position = new Vector3(Mathf.Cos(30f * Mathf.Deg2Rad), 0, Mathf.Sin(30f * Mathf.Deg2Rad)) * 700f;
            var redIce = Mat("Arrokoth", Lit);
            redIce.SetColor("_BaseColor", new Color(0.62f, 0.36f, 0.26f));
            redIce.EnableKeyword("_EMISSION");
            redIce.SetColor("_EmissionColor", new Color(0.12f, 0.07f, 0.05f));
            var lobe1 = Sphere("Lobe 1", 1.6f, redIce, arr);
            lobe1.transform.localScale = new Vector3(3.6f, 2.6f, 3.0f);
            var lobe2 = Sphere("Lobe 2", 1.1f, redIce, arr);
            lobe2.transform.localPosition = new Vector3(2.7f, 0.1f, 0);
            arr.gameObject.AddComponent<Spin>().degreesPerSecond = 10f;
            var ad = arr.gameObject.AddComponent<Destination>();
            ad.id = "kuiper"; ad.bodyRadius = 2.2f; ad.exploreRange = 22f; ad.focusDistance = 14f;
        }

        static void BuildMoreDeepSpace()
        {
            var D = DeepCenter;
            BuildStar("betelgeuse", "Betelgeuse", D + new Vector3(-1300, -1500, 900), 900f,
                new Color(5f, 1.6f, 0.5f), new Color(1f, 0.35f, 0.1f, 0.12f));
            BuildStar("rigel", "Rigel", D + new Vector3(600, -1700, 1300), 450f,
                new Color(2.4f, 3.0f, 5.2f), new Color(0.5f, 0.65f, 1f, 0.13f));

            BuildConstellation("cassiopeia", "CASSIOPEIA", 1.0f, 60f, 16f,
                new (string, float, float, float, Color)[]
                {
                    ("Caph", 0.153f, 59.15f, 5f, new Color(4.2f, 3.8f, 2.8f)),
                    ("Schedar", 0.675f, 56.54f, 6f, new Color(4.5f, 3.2f, 1.8f)),
                    ("Navi", 0.945f, 60.72f, 6f, new Color(2.8f, 3.2f, 4.8f)),
                    ("Ruchbah", 1.430f, 60.24f, 5f, new Color(2.8f, 3.2f, 4.5f)),
                    ("Segin", 1.907f, 63.67f, 4.5f, new Color(2.8f, 3.2f, 4.5f)),
                },
                new[] { new Vector2Int(0, 1), new Vector2Int(1, 2), new Vector2Int(2, 3), new Vector2Int(3, 4) },
                D + new Vector3(-725, 285, -395), D + new Vector3(-1670, 1410, 130));

            BuildConstellation("crux", "SOUTHERN CROSS  (Trishanku)", 12.5f, -60f, 34f,
                new (string, float, float, float, Color)[]
                {
                    ("Acrux", 12.443f, -63.10f, 7f, new Color(2.6f, 3.0f, 5.0f)),
                    ("Mimosa", 12.795f, -59.69f, 6.5f, new Color(2.6f, 3.0f, 5.0f)),
                    ("Gacrux", 12.519f, -57.11f, 6.5f, new Color(5.0f, 1.8f, 0.7f)),
                    ("Imai", 12.252f, -58.75f, 5f, new Color(2.8f, 3.2f, 4.5f)),
                    ("Ginan", 12.356f, -60.40f, 3.5f, new Color(4.0f, 3.0f, 2.0f)),
                },
                new[] { new Vector2Int(2, 0), new Vector2Int(3, 1) },
                D + new Vector3(750, -350, -330), D + new Vector3(1715, -1190, 220));
        }

        static void BuildSecrets(Transform earth)
        {
            // Voyager 1
            var white = Mat("Probe White", Lit);
            white.SetColor("_BaseColor", new Color(0.9f, 0.9f, 0.88f));
            white.SetFloat("_Smoothness", 0.6f);
            var gold = Mat("Probe Gold", Lit);
            gold.SetColor("_BaseColor", new Color(1f, 0.75f, 0.3f));
            gold.SetFloat("_Metallic", 0.8f); gold.SetFloat("_Smoothness", 0.7f);
            var v = new GameObject("Voyager 1 (secret)").transform;
            v.position = new Vector3(-520f, 120f, -380f);
            Part(PrimitiveType.Cylinder, "Dish", v, white, Vector3.zero, new Vector3(90, 0, 0), new Vector3(3.6f, 0.15f, 3.6f));
            Part(PrimitiveType.Cube, "Bus", v, gold, new Vector3(0, 0, -0.9f), Vector3.zero, new Vector3(1.6f, 1.6f, 1.2f));
            Part(PrimitiveType.Cylinder, "Boom", v, white, new Vector3(0, 0, -0.9f), new Vector3(0, 0, 90), new Vector3(0.08f, 6f, 0.08f));
            Part(PrimitiveType.Cylinder, "RTG", v, white, new Vector3(-3.2f, -0.4f, -0.9f), new Vector3(0, 0, 90), new Vector3(0.4f, 1.2f, 0.4f));
            v.gameObject.AddComponent<Spin>().degreesPerSecond = 4f;
            var s1 = v.gameObject.AddComponent<SecretSpot>();
            s1.id = "voyager"; s1.title = "Voyager 1"; s1.radius = 30f;
            s1.message = "You found Voyager 1! Launched in 1977, it is the farthest human-made object. It carries a Golden Record of sounds and music from Earth.";

            // Halley's Comet
            var comet = new GameObject("Halley's Comet (secret)").transform;
            comet.position = new Vector3(330f, 50f, -300f);
            Sphere("Nucleus", 1.4f, PlanetMat("rock", 0.1f, "Comet Nucleus"), comet);
            var coma = Mat("Comet Coma", Unlit);
            coma.SetTexture("_BaseMap", T("sky_glow"));
            coma.SetColor("_BaseColor", new Color(1.2f, 1.6f, 2.2f, 1f));
            MakeTransparent(coma, true);
            var cq = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(cq.GetComponent<Collider>());
            cq.name = "Coma"; cq.transform.SetParent(comet, false); cq.transform.localScale = Vector3.one * 14f;
            cq.GetComponent<MeshRenderer>().sharedMaterial = coma;
            cq.AddComponent<Billboard>();
            var tailMat = Mat("Comet Tail", Unlit);
            tailMat.SetTexture("_BaseMap", T("sky_beam"));
            tailMat.SetColor("_BaseColor", new Color(1.0f, 1.4f, 2.2f, 1f));
            MakeTransparent(tailMat, true);
            var pivot = new GameObject("Tail").transform;
            pivot.SetParent(comet, false);
            pivot.gameObject.AddComponent<TailBillboard>();
            var tq = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(tq.GetComponent<Collider>());
            tq.name = "Tail Quad"; tq.transform.SetParent(pivot, false);
            tq.transform.localPosition = new Vector3(0, -45f, 0);
            tq.transform.localScale = new Vector3(18f, 90f, 1f);
            tq.GetComponent<MeshRenderer>().sharedMaterial = tailMat;
            var s2 = comet.gameObject.AddComponent<SecretSpot>();
            s2.id = "halley"; s2.title = "Halley's Comet"; s2.radius = 35f;
            s2.message = "You found Halley's Comet! It swings past Earth about every 76 years. Its tail always points away from the Sun. Next visit: 2061.";

            // Hubble Space Telescope, orbiting Earth
            var silver = Mat("Hubble Silver", Lit);
            silver.SetColor("_BaseColor", new Color(0.8f, 0.82f, 0.85f));
            silver.SetFloat("_Metallic", 0.9f); silver.SetFloat("_Smoothness", 0.8f);
            var panel = Mat("Solar Panel", Lit);
            panel.SetColor("_BaseColor", new Color(0.1f, 0.15f, 0.45f));
            panel.SetFloat("_Smoothness", 0.8f);
            var h = new GameObject("Hubble Space Telescope (secret)").transform;
            var ho = h.gameObject.AddComponent<Orbit>();
            ho.center = earth; ho.radius = 9.5f; ho.degreesPerSecond = 22f; ho.angle = 200f;
            h.position = earth.position + new Vector3(-7.5f, 0, 0);
            Part(PrimitiveType.Cylinder, "Tube", h, silver, Vector3.zero, new Vector3(90, 0, 0), new Vector3(0.5f, 0.9f, 0.5f));
            Part(PrimitiveType.Cube, "Panel L", h, panel, new Vector3(-0.8f, 0, 0), Vector3.zero, new Vector3(1.0f, 0.03f, 0.45f));
            Part(PrimitiveType.Cube, "Panel R", h, panel, new Vector3(0.8f, 0, 0), Vector3.zero, new Vector3(1.0f, 0.03f, 0.45f));
            var s3 = h.gameObject.AddComponent<SecretSpot>();
            s3.id = "hubble"; s3.title = "Hubble Space Telescope"; s3.radius = 5f;
            s3.message = "You found the Hubble Space Telescope! Launched in 1990, it orbits Earth and has taken some of the most famous pictures of space ever.";
        }

        // ------------------------------------------------------------------ launch pad on Earth + Arjun (intro)
        static readonly Vector3 LaunchSite = new Vector3(-15000f, 0f, 0f);

        static Material Col(string name, Color c, float smooth = 0.3f, Color? emit = null)
        {
            var m = Mat(name, Lit);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            if (emit.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emit.Value); }
            return m;
        }

        static GameObject Block(string name, Transform parent, Material m, Vector3 pos, Vector3 scale, Vector3 euler = default)
        {
            return Part(PrimitiveType.Cube, name, parent, m, pos, euler, scale);
        }

        static (Transform site, ArjunCharacter arjun) BuildLaunchSite()
        {
            var L = LaunchSite;
            var site = new GameObject("Launch Site (intro)").transform;
            site.position = L;

            var grass = Col("Ground Grass", new Color(0.06f, 0.14f, 0.06f), 0.1f);
            var concrete = Col("Concrete", new Color(0.36f, 0.36f, 0.38f), 0.2f);
            var yellow = Col("Pad Yellow", new Color(0.9f, 0.7f, 0.1f), 0.3f, new Color(0.25f, 0.18f, 0.02f));
            var metal = Col("Gantry Metal", new Color(0.55f, 0.56f, 0.6f), 0.6f);
            var building = Col("Building", new Color(0.7f, 0.72f, 0.76f), 0.3f);
            var window = Col("Window Glow", new Color(1f, 0.85f, 0.5f), 0.8f, new Color(2.2f, 1.7f, 0.9f));
            var lamp = Col("Lamp Glow", new Color(1f, 0.9f, 0.7f), 0.8f, new Color(6f, 5f, 3.5f));

            var g = Part(PrimitiveType.Cylinder, "Ground", site, grass, new Vector3(0, -0.5f, 0), Vector3.zero, new Vector3(900f, 0.5f, 900f));
            g.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            Part(PrimitiveType.Cylinder, "Launch Pad", site, concrete, new Vector3(0, 0.1f, 0), Vector3.zero, new Vector3(26f, 0.1f, 26f));
            var ringHolder = new GameObject("Pad Ring").transform; ringHolder.SetParent(site, false); ringHolder.localPosition = new Vector3(0, 0.22f, 0);
            Circle("Pad Ring Line", ringHolder, 9f, 0.35f, yellow, true);
            Block("Pad Stripe A", site, yellow, new Vector3(0, 0.21f, 0), new Vector3(18f, 0.02f, 0.4f));
            Block("Pad Stripe B", site, yellow, new Vector3(0, 0.21f, 0), new Vector3(0.4f, 0.02f, 18f));

            // landing legs under the ship
            foreach (var p in new[] { new Vector3(-1.6f, 1.1f, -1.2f), new Vector3(1.6f, 1.1f, -1.2f), new Vector3(0, 1.1f, 2.0f) })
                Part(PrimitiveType.Cylinder, "Landing Leg", site, metal, p, Vector3.zero, new Vector3(0.18f, 1.0f, 0.18f));

            // ramp up to the cockpit
            Vector3 rb = new Vector3(-7f, 0.3f, 0.6f), rt = new Vector3(-1.7f, 2.85f, 0.6f);
            var ramp = Block("Ramp", site, metal, (rb + rt) * 0.5f - new Vector3(0, 0.1f, 0), new Vector3(1.3f, 0.12f, (rt - rb).magnitude));
            ramp.transform.localRotation = Quaternion.LookRotation(rt - rb);
            Block("Ramp Rail", site, yellow, (rb + rt) * 0.5f + new Vector3(0, 0.5f, -0.65f), new Vector3(0.06f, 0.06f, (rt - rb).magnitude)).transform.localRotation = Quaternion.LookRotation(rt - rb);

            // Mission Control building
            var mc = new GameObject("Mission Control").transform; mc.SetParent(site, false); mc.localPosition = new Vector3(-26f, 0, -20f);
            mc.localRotation = Quaternion.Euler(0, 35f, 0);
            Block("Building", mc, building, new Vector3(0, 2.5f, 0), new Vector3(12f, 5f, 8f));
            for (int i = 0; i < 5; i++)
            {
                Block("Window", mc, window, new Vector3(-4.4f + i * 2.2f, 3.2f, 4.02f), new Vector3(1.4f, 1.0f, 0.05f));
                Block("Window", mc, window, new Vector3(-4.4f + i * 2.2f, 1.3f, 4.02f), new Vector3(1.4f, 1.0f, 0.05f));
            }
            Part(PrimitiveType.Cylinder, "Dish Mast", mc, metal, new Vector3(3.5f, 6.0f, 0), Vector3.zero, new Vector3(0.3f, 1.0f, 0.3f));
            Part(PrimitiveType.Sphere, "Dish", mc, building, new Vector3(3.5f, 7.3f, 0), new Vector3(-35f, 0, 0), new Vector3(2.6f, 0.6f, 2.6f));

            // floodlights
            foreach (var p in new[] { new Vector3(-15, 0, -15), new Vector3(15, 0, -15), new Vector3(-15, 0, 15), new Vector3(15, 0, 15) })
            {
                Part(PrimitiveType.Cylinder, "Light Pole", site, metal, p + new Vector3(0, 4f, 0), Vector3.zero, new Vector3(0.25f, 4f, 0.25f));
                Part(PrimitiveType.Sphere, "Lamp", site, lamp, p + new Vector3(0, 8.2f, 0), Vector3.zero, Vector3.one * 0.9f);
                var lo = new GameObject("Flood Light").AddComponent<Light>();
                lo.transform.SetParent(site, false);
                lo.transform.localPosition = p + new Vector3(0, 8f, 0);
                lo.type = LightType.Point; lo.range = 60f; lo.intensity = 260f; lo.color = new Color(1f, 0.9f, 0.75f);
                lo.shadows = LightShadows.None;
            }
            var moon = new GameObject("Moonlight").AddComponent<Light>();
            moon.transform.SetParent(site, false); moon.transform.localPosition = new Vector3(60, 160, -80);
            moon.type = LightType.Point; moon.range = 600f; moon.intensity = 9000f; moon.color = new Color(0.6f, 0.7f, 1f);
            moon.shadows = LightShadows.None;

            // markers used by the intro
            void Mark(string n, Vector3 p, Vector3 lookAt)
            {
                var t = new GameObject(n).transform; t.SetParent(site, false); t.localPosition = p;
                var d = lookAt - p; if (d.sqrMagnitude > 0.001f) t.localRotation = Quaternion.LookRotation(d.normalized);
            }
            Mark("ShipSpot", new Vector3(0, 2.3f, 0), new Vector3(0, 2.3f, 10));
            Mark("ArjunStart", new Vector3(-13f, 0.2f, -12f), new Vector3(0, 0.2f, 0));
            Mark("RampBottom", rb, rt);
            Mark("RampTop", rt, new Vector3(0, 2.85f, 0.6f));
            Mark("Cockpit", new Vector3(0, 2.85f, 0.6f), new Vector3(0, 2.85f, 5));
            Mark("Cam1", new Vector3(-34f, 9f, -40f), Vector3.zero);
            Mark("Cam2", new Vector3(-9.3f, 2.0f, -8.6f), new Vector3(-13f, 2f, -12f));
            Mark("Cam3", new Vector3(-12f, 5f, 8f), new Vector3(-5f, 1f, 0));
            Mark("Cam4", new Vector3(-30f, 3f, -26f), Vector3.zero);

            var arjun = BuildArjun(site);
            arjun.transform.position = site.Find("ArjunStart").position;
            arjun.transform.rotation = site.Find("ArjunStart").rotation;
            return (site, arjun);
        }

        static ArjunCharacter BuildArjun(Transform parent)
        {
            var root = new GameObject("Arjun").transform;
            root.SetParent(parent, false);
            var skin = Col("Arjun Skin", new Color32(146, 92, 62, 255), 0.25f);
            var face = Mat("Arjun Face", Lit);
            face.SetTexture("_BaseMap", T("arjun_face"));
            face.SetColor("_BaseColor", Color.white);
            face.SetFloat("_Smoothness", 0.25f);
            var hair = Col("Arjun Hair", new Color(0.03f, 0.028f, 0.028f), 0.45f);
            var shirt = Col("Arjun Polo", new Color(0.66f, 0.66f, 0.74f), 0.15f);
            var teal = Col("Arjun Collar Stripe", new Color(0.1f, 0.45f, 0.5f), 0.3f);
            var pants = Col("Arjun Jeans", new Color(0.09f, 0.12f, 0.25f), 0.15f);
            var shoe = Col("Arjun Shoes", new Color(0.92f, 0.92f, 0.92f), 0.3f);
            var gold = Col("Arjun Gold", new Color(1f, 0.75f, 0.3f), 0.85f);
            gold.SetFloat("_Metallic", 1f);

            var body = new GameObject("Body").transform; body.SetParent(root, false);
            var c = root.gameObject.AddComponent<ArjunCharacter>();
            c.body = body;

            Transform Pivot(string n, Vector3 p) { var t = new GameObject(n).transform; t.SetParent(body, false); t.localPosition = p; return t; }
            c.legL = Pivot("Leg L", new Vector3(-0.19f, 0.77f, 0));
            c.legR = Pivot("Leg R", new Vector3(0.19f, 0.77f, 0));
            foreach (var leg in new[] { c.legL, c.legR })
            {
                Block("Leg", leg, pants, new Vector3(0, -0.37f, 0), new Vector3(0.37f, 0.72f, 0.37f));
                Block("Shoe", leg, shoe, new Vector3(0, -0.71f, 0.03f), new Vector3(0.38f, 0.13f, 0.44f));
            }
            Block("Torso", body, shirt, new Vector3(0, 1.14f, 0), new Vector3(0.76f, 0.76f, 0.38f));
            foreach (float s in new[] { -1f, 1f })
            {
                Block("Collar", body, shirt, new Vector3(0.09f * s, 1.48f, 0.17f), new Vector3(0.16f, 0.1f, 0.06f), new Vector3(0, 0, 20 * s));
                Block("Collar Stripe", body, teal, new Vector3(0.11f * s, 1.47f, 0.205f), new Vector3(0.14f, 0.02f, 0.01f), new Vector3(0, 0, 20 * s));
            }
            c.armL = Pivot("Arm L", new Vector3(-0.57f, 1.5f, 0));
            c.armR = Pivot("Arm R", new Vector3(0.57f, 1.5f, 0));
            foreach (var arm in new[] { c.armL, c.armR })
            {
                Block("Sleeve", arm, shirt, new Vector3(0, -0.12f, 0), new Vector3(0.37f, 0.3f, 0.39f));
                Block("Arm", arm, skin, new Vector3(0, -0.5f, 0), new Vector3(0.34f, 0.5f, 0.34f));
            }
            var head = Pivot("Head", new Vector3(0, 1.78f, 0));
            c.head = head;
            Block("Head Block", head, skin, Vector3.zero, new Vector3(0.5f, 0.5f, 0.48f));
            var fq = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(fq.GetComponent<Collider>());
            fq.name = "Face"; fq.transform.SetParent(head, false);
            fq.transform.localPosition = new Vector3(0, -0.01f, 0.242f);
            fq.transform.localRotation = Quaternion.Euler(0, 180f, 0);
            fq.transform.localScale = new Vector3(0.46f, 0.46f, 1f);
            fq.GetComponent<MeshRenderer>().sharedMaterial = face;
            foreach (float s in new[] { -1f, 1f })
                Block("Ear", head, skin, new Vector3(0.27f * s, -0.02f, 0.02f), new Vector3(0.05f, 0.14f, 0.1f));
            Part(PrimitiveType.Cylinder, "Earring", head, gold, new Vector3(0.3f, -0.1f, 0.03f), new Vector3(0, 0, 90), new Vector3(0.06f, 0.01f, 0.06f));
            // blocky hair: cap, tall swept quiff, back, sides, a flick
            Block("Hair Cap", head, hair, new Vector3(0.01f, 0.28f, -0.03f), new Vector3(0.56f, 0.16f, 0.54f));
            Block("Hair Quiff", head, hair, new Vector3(-0.04f, 0.39f, 0.08f), new Vector3(0.52f, 0.2f, 0.34f), new Vector3(-12f, 0, -8f));
            Block("Hair Top", head, hair, new Vector3(-0.07f, 0.44f, -0.06f), new Vector3(0.42f, 0.14f, 0.34f), new Vector3(0, 0, -10f));
            Block("Hair Back", head, hair, new Vector3(0, 0.1f, -0.2f), new Vector3(0.54f, 0.42f, 0.14f));
            foreach (float s in new[] { -1f, 1f })
                Block("Hair Side", head, hair, new Vector3(0.265f * s, 0.18f, -0.07f), new Vector3(0.06f, 0.22f, 0.36f));
            Block("Hair Flick", head, hair, new Vector3(-0.24f, 0.46f, 0.12f), new Vector3(0.14f, 0.1f, 0.12f), new Vector3(20f, 0, -30f));
            return c;
        }

        // ------------------------------------------------------------------ ship + camera
        static ShipController BuildShip()
        {
            var root = new GameObject("Player Ship");
            root.transform.position = new Vector3(0f, 4f, -152f);
            root.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            var ctrl = root.AddComponent<ShipController>();

            var model = new GameObject("Model").transform;
            model.SetParent(root.transform, false);

            var hull = Mat("Ship Hull", Lit);
            hull.SetColor("_BaseColor", new Color(0.86f, 0.88f, 0.92f));
            hull.SetFloat("_Metallic", 0.4f); hull.SetFloat("_Smoothness", 0.6f);
            var accent = Mat("Ship Accent", Lit);
            accent.SetColor("_BaseColor", new Color(1f, 0.42f, 0.08f));
            accent.SetFloat("_Smoothness", 0.5f);
            var glass = Mat("Ship Glass", Lit);
            glass.SetColor("_BaseColor", new Color(0.05f, 0.18f, 0.35f));
            glass.SetFloat("_Smoothness", 0.95f); glass.SetFloat("_Metallic", 0.2f);
            var dark = Mat("Ship Dark", Lit);
            dark.SetColor("_BaseColor", new Color(0.12f, 0.13f, 0.15f));
            var glowMat = Mat("Engine Glow", Unlit);
            glowMat.SetColor("_BaseColor", new Color(0.6f, 2.4f, 5f));
            var trailMat = Mat("Engine Trail", Unlit);
            trailMat.SetColor("_BaseColor", new Color(0.4f, 1.4f, 3f, 0.5f));
            MakeTransparent(trailMat, true);

            var enginePts = new List<Vector3> { new Vector3(-1.0f, -0.15f, -3.15f), new Vector3(1.0f, -0.15f, -3.15f) };
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Models/Ship.fbx");
            bool imported = fbx != null && ImportShipModel(fbx, model, glowMat, enginePts);
            if (!imported)
            {
            Part(PrimitiveType.Capsule, "Body", model, hull, new Vector3(0, 0, 0), new Vector3(90, 0, 0), new Vector3(1.4f, 2.6f, 1.4f));
            Part(PrimitiveType.Sphere, "Cockpit", model, glass, new Vector3(0, 0.55f, 1.1f), Vector3.zero, new Vector3(0.95f, 0.75f, 1.7f));
            Part(PrimitiveType.Cube, "Wing L", model, hull, new Vector3(-2.2f, -0.2f, -0.7f), new Vector3(0, -18, 0), new Vector3(3.4f, 0.16f, 1.7f));
            Part(PrimitiveType.Cube, "Wing R", model, hull, new Vector3(2.2f, -0.2f, -0.7f), new Vector3(0, 18, 0), new Vector3(3.4f, 0.16f, 1.7f));
            Part(PrimitiveType.Cube, "Wing Stripe L", model, accent, new Vector3(-3.4f, -0.1f, -1.1f), new Vector3(0, -18, 0), new Vector3(1.0f, 0.18f, 1.2f));
            Part(PrimitiveType.Cube, "Wing Stripe R", model, accent, new Vector3(3.4f, -0.1f, -1.1f), new Vector3(0, 18, 0), new Vector3(1.0f, 0.18f, 1.2f));
            Part(PrimitiveType.Cube, "Fin", model, accent, new Vector3(0, 0.95f, -1.7f), new Vector3(-20, 0, 0), new Vector3(0.16f, 1.3f, 1.3f));
            Part(PrimitiveType.Cylinder, "Engine L", model, dark, new Vector3(-1.0f, -0.15f, -2.3f), new Vector3(90, 0, 0), new Vector3(0.7f, 0.8f, 0.7f));
            Part(PrimitiveType.Cylinder, "Engine R", model, dark, new Vector3(1.0f, -0.15f, -2.3f), new Vector3(90, 0, 0), new Vector3(0.7f, 0.8f, 0.7f));
            }

            var glows = new List<Transform>();
            var trails = new List<TrailRenderer>();
            foreach (var pt in enginePts)
            {
                var g = Part(PrimitiveType.Sphere, "Engine Glow", model, glowMat, pt, Vector3.zero, new Vector3(0.6f, 0.6f, 1.0f));
                glows.Add(g.transform);
                var tr = g.AddComponent<TrailRenderer>();
                tr.time = 0.5f;
                tr.widthMultiplier = 0.55f;
                tr.widthCurve = AnimationCurve.Linear(0, 1, 1, 0);
                tr.minVertexDistance = 0.3f;
                tr.sharedMaterial = trailMat;
                tr.shadowCastingMode = ShadowCastingMode.Off;
                trails.Add(tr);
            }
            ctrl.engineGlows = glows.ToArray();
            ctrl.trails = trails.ToArray();
            return ctrl;
        }

        /// <summary>Places the Blender ship: nose to +Z, canopy up, about 7.2 units long, glass canopy.</summary>
        static bool ImportShipModel(GameObject fbx, Transform model, Material glowMat, List<Vector3> enginePts)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            inst.name = "Ship Model";
            inst.transform.SetParent(model, false);
            var nose = FindDeep(inst.transform, "Nose");
            var canopy = FindDeep(inst.transform, "Canopy");
            if (nose == null) { Object.DestroyImmediate(inst); return false; }

            Vector3 dir = model.InverseTransformDirection(nose.position - inst.transform.position);
            dir.y = 0; // nose sits on the body axis
            if (dir.sqrMagnitude < 1e-6f) dir = model.InverseTransformDirection(nose.position - inst.transform.position);
            inst.transform.localRotation = Quaternion.FromToRotation(dir.normalized, Vector3.forward) * inst.transform.localRotation;
            if (canopy != null && model.InverseTransformPoint(canopy.position).y < model.InverseTransformPoint(inst.transform.position).y)
                inst.transform.localRotation = Quaternion.AngleAxis(180f, Vector3.forward) * inst.transform.localRotation;

            var b = LocalBounds(model, inst);
            if (b.size.z > 0.01f) inst.transform.localScale *= 7.2f / b.size.z;
            b = LocalBounds(model, inst);
            inst.transform.localPosition -= b.center;

            var glass = Mat("Ship Glass Clear", Lit);
            glass.SetColor("_BaseColor", new Color(0.35f, 0.7f, 1f, 0.35f));
            glass.SetFloat("_Smoothness", 0.95f);
            MakeTransparent(glass, false);
            foreach (var r in inst.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                if (r.name.StartsWith("Canopy")) r.sharedMaterial = glass;
                else if (r.name.StartsWith("Glow")) r.sharedMaterial = glowMat;
            }

            var l = FindDeep(inst.transform, "EngineL");
            var rr = FindDeep(inst.transform, "EngineR");
            if (l != null && rr != null)
            {
                enginePts.Clear();
                enginePts.Add(model.InverseTransformPoint(l.position));
                enginePts.Add(model.InverseTransformPoint(rr.position));
            }
            return true;
        }

        static Transform FindDeep(Transform t, string name)
        {
            foreach (var c in t.GetComponentsInChildren<Transform>(true))
                if (c.name == name) return c;
            return null;
        }

        static Bounds LocalBounds(Transform space, GameObject go)
        {
            bool any = false;
            var b = new Bounds();
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                var m = space.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = m.MultiplyPoint3x4(c);
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            return b;
        }

        static void BuildNova(ShipController ship)
        {
            var root = new GameObject("Nova (robot co-pilot)");
            root.transform.position = ship.transform.TransformPoint(new Vector3(3f, 1.6f, 0.5f));
            var body = Mat("Nova Body", Lit);
            body.SetColor("_BaseColor", new Color(0.92f, 0.94f, 0.98f));
            body.SetFloat("_Smoothness", 0.8f);
            var visor = Mat("Nova Visor", Lit);
            visor.SetColor("_BaseColor", new Color(0.03f, 0.05f, 0.1f));
            visor.SetFloat("_Smoothness", 0.95f);
            var eye = Mat("Nova Eye", Unlit);
            eye.SetColor("_BaseColor", new Color(0.5f, 2.2f, 4f));
            var tip = Mat("Nova Antenna Tip", Unlit);
            tip.SetColor("_BaseColor", new Color(4f, 1.2f, 2.5f));
            var accent = AssetDatabase.LoadAssetAtPath<Material>(Gen + "/Ship Accent.mat");

            var t = root.transform;
            Part(PrimitiveType.Sphere, "Body", t, body, Vector3.zero, Vector3.zero, Vector3.one * 1.1f);
            Part(PrimitiveType.Sphere, "Visor", t, visor, new Vector3(0, 0.06f, 0.3f), Vector3.zero, new Vector3(0.82f, 0.56f, 0.55f));
            var eL = Part(PrimitiveType.Sphere, "Eye L", t, eye, new Vector3(-0.15f, 0.08f, 0.56f), Vector3.zero, new Vector3(0.13f, 0.17f, 0.06f));
            var eR = Part(PrimitiveType.Sphere, "Eye R", t, eye, new Vector3(0.15f, 0.08f, 0.56f), Vector3.zero, new Vector3(0.13f, 0.17f, 0.06f));
            Part(PrimitiveType.Cylinder, "Antenna", t, body, new Vector3(0, 0.66f, 0), Vector3.zero, new Vector3(0.05f, 0.16f, 0.05f));
            Part(PrimitiveType.Sphere, "Antenna Tip", t, tip, new Vector3(0, 0.86f, 0), Vector3.zero, Vector3.one * 0.14f);
            if (accent != null)
            {
                Part(PrimitiveType.Cube, "Ear L", t, accent, new Vector3(-0.56f, 0.05f, 0), Vector3.zero, new Vector3(0.1f, 0.3f, 0.3f));
                Part(PrimitiveType.Cube, "Ear R", t, accent, new Vector3(0.56f, 0.05f, 0), Vector3.zero, new Vector3(0.1f, 0.3f, 0.3f));
            }
            var haloMat = Mat("Nova Halo", Unlit);
            haloMat.SetColor("_BaseColor", new Color(0.5f, 1.6f, 3f, 0.7f));
            MakeTransparent(haloMat, true);
            var halo = new GameObject("Halo").transform;
            halo.SetParent(t, false);
            halo.localPosition = new Vector3(0, -0.45f, 0);
            Circle("Halo Ring", halo, 0.7f, 0.05f, haloMat, true);

            var bot = root.AddComponent<NovaBot>();
            bot.ship = ship;
            bot.eyes = new Renderer[] { eL.GetComponent<Renderer>(), eR.GetComponent<Renderer>() };
            bot.halo = halo;
        }

        static ChaseCamera BuildCamera(ShipController ship)
        {
            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            var cam = go.AddComponent<Camera>();
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 5000f;
            cam.fieldOfView = 60f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.allowHDR = true;
            go.AddComponent<AudioListener>();
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            go.transform.position = ship.transform.TransformPoint(new Vector3(0, 3.2f, -13f));
            go.transform.rotation = ship.transform.rotation;
            var chase = go.AddComponent<ChaseCamera>();
            chase.ship = ship;
            return chase;
        }

        static void BuildPostFx()
        {
            string path = Gen + "/PostFX.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.2f);
            bloom.intensity.Override(0.8f);
            bloom.scatter.Override(0.75f);
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.28f);
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);

            var go = new GameObject("Post Processing");
            var vol = go.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
        }

        // ------------------------------------------------------------------ helpers
        static Shader Lit => Shader.Find("Universal Render Pipeline/Lit");
        static Shader Unlit => Shader.Find("Universal Render Pipeline/Unlit");

        static string Cap(string s) => char.ToUpper(s[0]) + s.Substring(1);

        static Texture2D T(string n)
        {
            string path = $"{Tex}/{n}.png";
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (t == null)
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            if (t == null) Debug.LogError("Cosmic Explorer: could not load texture " + path);
            return t;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int i = path.LastIndexOf('/');
            string parent = path.Substring(0, i);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(i + 1));
        }

        static void ConfigureTextures()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Tex }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                if (ti == null) continue;
                bool sky = p.EndsWith("skybox.png");
                bool ring = p.EndsWith("saturn_ring.png") || p.EndsWith("accretion_disk.png");
                ti.maxTextureSize = sky ? 4096 : 2048;
                ti.mipmapEnabled = !sky;
                ti.wrapModeU = ring ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                ti.wrapModeV = TextureWrapMode.Clamp;
                ti.alphaIsTransparency = ring || p.EndsWith("warp_portal.png") || p.EndsWith("black_hole_halo.png") || p.EndsWith("andromeda.png");
                if (p.Contains("/sky_")) { ti.alphaIsTransparency = true; ti.wrapModeU = TextureWrapMode.Clamp; }
                if (p.EndsWith("warp_portal.png") || p.EndsWith("black_hole_halo.png") || p.EndsWith("andromeda.png"))
                    ti.wrapModeU = TextureWrapMode.Clamp;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                AssetDatabase.WriteImportSettingsIfDirty(p);
                AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceSynchronousImport);
            }
        }

        static Material Mat(string name, Shader shader)
        {
            string path = $"{Gen}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) AssetDatabase.DeleteAsset(path);
            m = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static Material PlanetMat(string id, float selfGlow, string matName = null)
        {
            var m = Mat(matName ?? "Planet " + Cap(id), Lit);
            var tex = T(id);
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.12f);
            m.SetFloat("_Metallic", 0f);
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", tex);
            m.SetColor("_EmissionColor", new Color(selfGlow, selfGlow, selfGlow));
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return m;
        }

        static void MakeTransparent(Material m, bool additive)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        static GameObject Sphere(string name, float radius, Material m, Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            if (parent) go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * radius * 2f;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        static GameObject Part(PrimitiveType type, string name, Transform parent, Material m, Vector3 pos, Vector3 euler, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            return go;
        }

        static void OrbitLine(string name, float radius)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(Gen + "/Orbit Line.mat");
            if (mat == null)
            {
                mat = Mat("Orbit Line", Unlit);
                mat.SetColor("_BaseColor", new Color(0.35f, 0.6f, 1f, 0.22f));
                MakeTransparent(mat, true);
            }
            var holder = GameObject.Find("Orbit Lines") ?? new GameObject("Orbit Lines");
            Circle(name, holder.transform, radius, 0.3f, mat, false);
        }

        static void Circle(string name, Transform parent, float radius, float width, Material mat, bool local)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            const int n = 256;
            lr.positionCount = n;
            lr.loop = true;
            lr.useWorldSpace = !local;
            lr.widthMultiplier = width;
            lr.sharedMaterial = mat;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            Vector3 c = local ? Vector3.zero : parent.position;
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                lr.SetPosition(i, c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * radius);
            }
        }

        static void SaveAsset(Object obj, string path)
        {
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(obj, path);
        }
    }
}
