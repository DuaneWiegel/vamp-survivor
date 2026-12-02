// Crimson Vigil 3D: draws the simulation. Builds the night-time graveyard (camera, moonlight, fog,
// procedural ground and decor), then mirrors every entity of the Game into pooled 3D models each frame.
// Simulation units are 2D "pixels"; the world maps (x, y) to (x, 0, -y) / 32.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CrimsonVigil.View
{
    public sealed class WorldView : MonoBehaviour
    {
        public const float S = 1f / 32f;
        public static Vector3 W(float x, float y, float h = 0) => new Vector3(x * S, h, -y * S);

        // camera framing chosen so the visible ground matches the 2D game's 1280x720 view
        const float CamPitch = 62f, CamFov = 28f, CamDist = 46f, CamLookBack = 1.7f;
        static readonly Color FogNight = new Color(0.055f, 0.045f, 0.085f);
        static readonly Color FogDawn = new Color(0.42f, 0.30f, 0.36f);
        static readonly Color AmbNight = new Color(0.21f, 0.18f, 0.31f);
        static readonly Color AmbDawn = new Color(0.62f, 0.5f, 0.48f);
        static readonly Color MoonNight = new Color(0.62f, 0.68f, 1f);
        static readonly Color MoonDawn = new Color(1f, 0.72f, 0.5f);

        Game g;
        public Camera Cam { get; private set; }
        Light moon, playerLight;
        Transform actors, decorRoot, menuRoot;
        Transform ground;
        Vector3 camTarget;
        float dawn, time;
        int frame;

        // ------------------------------------------------------------------ bound views
        sealed class Bound
        {
            public GameObject go;
            public Transform t;
            public Rig rig;
            public int stamp;
            public float dieT = -1, seed, age;
            public Light light;
            public Material mat;
            public LineRenderer line;
            public Vector3 scale = Vector3.one;
            public string key;
        }

        readonly List<Bound> live = new List<Bound>();
        readonly List<Bound> dying = new List<Bound>();
        readonly Dictionary<string, Stack<Bound>> fxPool = new Dictionary<string, Stack<Bound>>();
        readonly List<Bound> fxLive = new List<Bound>();
        Bound hero;
        readonly Dictionary<WeaponInst, List<Bound>> orbViews = new Dictionary<WeaponInst, List<Bound>>();
        readonly Dictionary<WeaponInst, Bound> auraViews = new Dictionary<WeaponInst, Bound>();

        ParticleSystem bits, sparks;
        Mesh discMesh, crescentMesh, ringMesh;

        // ------------------------------------------------------------------ setup
        public void Init(Game game)
        {
            g = game;
            actors = new GameObject("Actors").transform;
            actors.SetParent(transform, false);
            decorRoot = new GameObject("Decor").transform;
            decorRoot.SetParent(transform, false);
            menuRoot = new GameObject("Menu stage").transform;
            menuRoot.SetParent(transform, false);

            SetupCameraAndLights();
            SetupGround();
            discMesh = MeshKit.Disc(40);
            crescentMesh = MeshKit.Crescent(28);
            ringMesh = MeshKit.Ring(48, 0.86f);
            bits = MakeBits();
            sparks = MakeSparks();
        }

        void SetupCameraAndLights()
        {
            Cam = Camera.main;
            foreach (var c in FindObjectsByType<Camera>(FindObjectsSortMode.None)) if (c != Cam) c.gameObject.SetActive(false);
            if (!Cam)
            {
                var cg = new GameObject("Main Camera") { tag = "MainCamera" };
                Cam = cg.AddComponent<Camera>();
                cg.AddComponent<AudioListener>();
            }
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = FogNight;
            Cam.fieldOfView = CamFov;
            Cam.nearClipPlane = 0.5f;
            Cam.farClipPlane = 160f;
            Cam.allowMSAA = true;

            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) l.gameObject.SetActive(false);
            moon = new GameObject("Moonlight").AddComponent<Light>();
            moon.transform.SetParent(transform, false);
            moon.type = LightType.Directional;
            moon.color = MoonNight;
            moon.intensity = 0.8f;
            moon.shadows = LightShadows.Soft;
            moon.shadowStrength = 0.75f;
            moon.transform.rotation = Quaternion.Euler(52, -35, 0);

            playerLight = new GameObject("Lantern").AddComponent<Light>();
            playerLight.transform.SetParent(transform, false);
            playerLight.type = LightType.Point;
            playerLight.color = new Color(1f, 0.7f, 0.45f);
            playerLight.range = 9;
            playerLight.intensity = 1.6f;
            playerLight.shadows = LightShadows.None;

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = AmbNight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = FogNight;
            RenderSettings.fogStartDistance = 44;
            RenderSettings.fogEndDistance = 64;
            RenderSettings.skybox = null;

            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowResolution = ShadowResolution.High;
            QualitySettings.shadowDistance = 75;
            QualitySettings.shadowCascades = 2;
            QualitySettings.pixelLightCount = 8;
            QualitySettings.antiAliasing = 4;
        }

        void SetupGround()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Ground";
            Destroy(go.GetComponent<Collider>());
            ground = go.transform;
            ground.SetParent(transform, false);
            ground.rotation = Quaternion.Euler(90, 0, 0);
            ground.localScale = new Vector3(240, 240, 1);
            var mat = new Material(ModelLibrary.Standard) { name = "Ground" };
            mat.mainTexture = TextureKit.Ground(256);
            mat.mainTextureScale = new Vector2(30, 30); // one tile = 8 world units
            mat.SetFloat("_Glossiness", 0.05f);
            mat.color = new Color(0.85f, 0.85f, 0.9f);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = true;
        }

        ParticleSystem MakeBits()
        {
            var go = new GameObject("Bits");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 3000;
            main.gravityModifier = 2.4f;
            main.startSpeed = 0;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var col = ps.collision;
            col.enabled = true;
            col.type = ParticleSystemCollisionType.Planes;
            var floor = new GameObject("Floor plane").transform;
            floor.SetParent(transform, false);
            col.AddPlane(floor);
            col.bounce = 0.25f;
            col.dampen = 0.6f;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1), new Keyframe(0.7f, 0.9f), new Keyframe(1, 0)));
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-6, 6);
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = ParticleSystemRenderMode.Mesh;
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pr.mesh = cube.GetComponent<MeshFilter>().sharedMesh;
            Destroy(cube);
            var shader = Shader.Find("Particles/Standard Surface") ?? Shader.Find("Particles/Standard Unlit");
            pr.sharedMaterial = shader ? new Material(shader) { name = "Bits" } : ModelLibrary.Solid(Color.white);
            pr.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        ParticleSystem MakeSparks()
        {
            var go = new GameObject("Sparks");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 4000;
            main.gravityModifier = -0.15f;
            main.startSpeed = 0;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0));
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            var shader = Shader.Find("Legacy Shaders/Particles/Additive") ?? Shader.Find("Particles/Standard Unlit");
            var m = new Material(shader) { name = "Sparks", mainTexture = TextureKit.SoftDot(32) };
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            pr.sharedMaterial = m;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        // ------------------------------------------------------------------ particles (also used by hooks)
        public void Burst(float x, float y, string color, int n)
        {
            var c = ModelLibrary.Hex(color);
            var p = new ParticleSystem.EmitParams();
            Vector3 at = W(x, y, 0.7f);
            for (int i = 0; i < n; i++)
            {
                float a = Random.Range(0, Mathf.PI * 2), s = Random.Range(1.2f, 5.5f);
                p.position = at + Random.insideUnitSphere * 0.2f;
                p.velocity = new Vector3(Mathf.Cos(a) * s, Random.Range(2.5f, 6.5f), Mathf.Sin(a) * s);
                p.startColor = Color.Lerp(c, Color.black, Random.Range(0, 0.35f));
                p.startSize = Random.Range(0.07f, 0.17f);
                p.startLifetime = Random.Range(0.45f, 0.9f);
                p.rotation3D = Random.insideUnitSphere * 180;
                bits.Emit(p, 1);
            }
        }

        public void Spark(Vector3 at, Color c, float size, float life, Vector3 vel = default)
        {
            var p = new ParticleSystem.EmitParams
            {
                position = at, velocity = vel, startColor = c, startSize = size, startLifetime = life,
            };
            sparks.Emit(p, 1);
        }

        public void SparkBurst(Vector3 at, Color c, int n, float speed, float size = 0.3f)
        {
            for (int i = 0; i < n; i++) Spark(at, c, size * Random.Range(0.6f, 1.3f), Random.Range(0.3f, 0.8f), Random.onUnitSphere * speed);
        }

        public void LevelUpFx()
        {
            if (g.player == null) return;
            var at = W(g.player.x, g.player.y, 0.2f);
            for (int i = 0; i < 40; i++)
            {
                float a = i / 40f * Mathf.PI * 2;
                Spark(at + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.9f, new Color(1f, 0.82f, 0.3f), 0.35f, 0.9f, new Vector3(0, Random.Range(2f, 4f), 0));
            }
        }

        // ------------------------------------------------------------------ pooling helpers
        Bound Bind(string model)
        {
            var go = ModelLibrary.Get(model, actors);
            return new Bound { go = go, t = go.transform, rig = go.GetComponent<Rig>(), seed = Random.value * 100, key = model };
        }

        void Free(Bound b)
        {
            if (b.light) b.light.enabled = false;
            ModelLibrary.Release(b.go);
        }

        Bound Fx(string kind)
        {
            Bound b;
            if (fxPool.TryGetValue(kind, out var st) && st.Count > 0) b = st.Pop();
            else
            {
                var go = new GameObject("fx_" + kind);
                go.transform.SetParent(actors, false);
                b = new Bound { go = go, t = go.transform, key = kind };
                switch (kind)
                {
                    case "slash":
                    case "disc":
                    case "ring":
                    {
                        go.AddComponent<MeshFilter>().sharedMesh = kind == "slash" ? crescentMesh : kind == "ring" ? ringMesh : discMesh;
                        var mr = go.AddComponent<MeshRenderer>();
                        b.mat = new Material(Shader.Find("Sprites/Default")) { renderQueue = 3100 };
                        mr.sharedMaterial = b.mat;
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        mr.receiveShadows = false;
                        break;
                    }
                    case "bolt":
                    {
                        b.line = go.AddComponent<LineRenderer>();
                        b.line.useWorldSpace = true;
                        b.mat = new Material(Shader.Find("Sprites/Default"));
                        b.line.sharedMaterial = b.mat;
                        b.line.numCornerVertices = 2;
                        b.line.shadowCastingMode = ShadowCastingMode.Off;
                        b.light = go.AddComponent<Light>();
                        b.light.type = LightType.Point;
                        b.light.range = 7;
                        b.light.shadows = LightShadows.None;
                        break;
                    }
                    case "shot":
                    {
                        var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        Destroy(s.GetComponent<Collider>());
                        s.transform.SetParent(go.transform, false);
                        var r = s.GetComponent<MeshRenderer>();
                        r.shadowCastingMode = ShadowCastingMode.Off;
                        b.rig = null;
                        b.mat = null;
                        break;
                    }
                }
            }
            b.go.SetActive(true);
            b.dieT = -1;
            b.age = 0;
            fxLive.Add(b);
            return b;
        }

        void FreeFx(Bound b)
        {
            b.go.SetActive(false);
            if (!fxPool.TryGetValue(b.key, out var st)) fxPool[b.key] = st = new Stack<Bound>();
            st.Push(b);
        }

        // ------------------------------------------------------------------ menu stage
        Bound menuHero;
        readonly List<Bound> menuProps = new List<Bound>();
        string menuHeroId;
        bool menuShown;

        public void ShowMenu(string hunterId, bool closeUp, float dt)
        {
            time += dt;
            if (!menuShown) { ClearRun(); menuShown = true; }
            if (menuProps.Count == 0)
            {
                void Prop(string m, float x, float z, float yaw, float s = 1)
                {
                    var b = Bind(m);
                    b.t.SetParent(menuRoot, false);
                    b.t.localPosition = new Vector3(x, 0, z);
                    b.t.localRotation = Quaternion.Euler(0, yaw, 0);
                    b.t.localScale = Vector3.one * s;
                    if (m == "prop_brazier") b.light = MakeLight(b.go, new Color(1f, 0.55f, 0.2f), 6, 2.2f, 1.2f);
                    menuProps.Add(b);
                }
                Prop("prop_brazier", -2.4f, 1.2f, 20);
                Prop("prop_brazier", 2.4f, 1.2f, -20);
                Prop("prop_grave", -1.3f, 3.0f, 8);
                Prop("prop_grave", 1.4f, 3.3f, -12, 1.1f);
                Prop("prop_cross", 0.1f, 4.4f, 0, 1.2f);
                Prop("prop_deadtree", -4.6f, 5.5f, 40, 1.3f);
                Prop("prop_deadtree", 5.2f, 6.5f, 200, 1.1f);
                Prop("prop_fence", -3.5f, 3.2f, 0);
                Prop("prop_fence", 3.6f, 3.4f, 0);
                Prop("prop_bush", -3.1f, -0.6f, 0);
                Prop("prop_mushroom", 1.8f, -1.0f, 60);
                Prop("prop_bones", -1.1f, -1.4f, 30);
                Prop("prop_flowers", 0.9f, 1.8f, 0);
                Prop("enemy_skeleton", -6.0f, 7.5f, 160, 1.0f);
                Prop("enemy_wraith", 6.4f, 8.5f, 200, 1.0f);
            }
            menuRoot.gameObject.SetActive(true);
            if (menuHeroId != hunterId)
            {
                if (menuHero != null) Free(menuHero);
                menuHero = Bind("hero_" + hunterId);
                menuHero.t.SetParent(menuRoot, false);
                menuHero.t.localPosition = Vector3.zero;
                menuHeroId = hunterId;
                SparkBurst(new Vector3(0, 0.8f, 0), new Color(1f, 0.8f, 0.4f), 18, 1.6f, 0.25f);
            }
            menuHero.t.localRotation = Quaternion.Euler(0, 180 + Mathf.Sin(time * 0.5f) * 25, 0);
            menuHero.rig.Idle(time);
            foreach (var b in menuProps)
            {
                b.rig.Flicker(time, b.seed);
                if (b.key == "enemy_wraith") b.rig.Hover(0.25f + Mathf.Sin(time * 1.7f) * 0.12f);
                if (b.light) b.light.intensity = 2.0f + Mathf.Sin(time * 11 + b.seed) * 0.25f + Mathf.Sin(time * 17 + b.seed) * 0.15f;
            }
            if (Random.value < 0.4f) Spark(new Vector3(Random.Range(-2.6f, -2.2f), 1.2f, 1.2f), new Color(1f, 0.5f, 0.15f), 0.16f, 0.8f, new Vector3(0, 1.2f, 0));
            if (Random.value < 0.4f) Spark(new Vector3(Random.Range(2.2f, 2.6f), 1.2f, 1.2f), new Color(1f, 0.5f, 0.15f), 0.16f, 0.8f, new Vector3(0, 1.2f, 0));

            // slow orbit; the select screen frames the hunter on the left half of the screen
            float yaw = Mathf.Sin(time * 0.08f) * 14f;
            float dist = closeUp ? 7.2f : 11f;
            Vector3 focus = closeUp ? new Vector3(1.55f, 0.9f, 0) : new Vector3(0, 1.4f, 1.5f);
            var rot = Quaternion.Euler(closeUp ? 14 : 20, yaw, 0);
            Cam.transform.rotation = rot;
            Cam.transform.position = focus - rot * Vector3.forward * dist;
            Cam.fieldOfView = 38;
            playerLight.transform.position = new Vector3(0, 2.2f, -1.2f);
            ground.position = Vector3.zero;
            SetDawn(0);
            UpdateDecor(Vector3.zero);
            AgeFx(dt);
        }

        public void HideMenu()
        {
            menuRoot.gameObject.SetActive(false);
        }

        Light MakeLight(GameObject host, Color c, float range, float intensity, float height)
        {
            var lg = new GameObject("light");
            lg.transform.SetParent(host.transform, false);
            lg.transform.localPosition = new Vector3(0, height, 0);
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            return l;
        }

        // ------------------------------------------------------------------ run
        public void BeginRun()
        {
            menuShown = false;
            ClearRun();
            HideMenu();
            Cam.fieldOfView = CamFov;
            hero = Bind("hero_" + g.hunter.Id);
            camTarget = Vector3.zero;
            dawn = 0;
            SetDawn(0);
        }

        public void ClearRun()
        {
            foreach (var b in live) Free(b);
            live.Clear();
            foreach (var b in dying) Free(b);
            dying.Clear();
            foreach (var b in fxLive.ToArray()) FreeFx(b);
            fxLive.Clear();
            foreach (var kv in orbViews) foreach (var b in kv.Value) Free(b);
            orbViews.Clear();
            foreach (var kv in auraViews) { Free(kv.Value); }
            auraViews.Clear();
            if (hero != null) { Free(hero); hero = null; }
            if (g != null)
            {
                foreach (var e in g.enemies) e.View = null;
                foreach (var e in g.projectiles) e.View = null;
                foreach (var e in g.enemyShots) e.View = null;
                foreach (var e in g.gems) e.View = null;
                foreach (var e in g.pickups) e.View = null;
                foreach (var e in g.braziers) e.View = null;
                foreach (var e in g.pools) e.View = null;
                foreach (var e in g.effects) e.View = null;
            }
        }

        void SetDawn(float k)
        {
            RenderSettings.fogColor = Color.Lerp(FogNight, FogDawn, k);
            RenderSettings.ambientLight = Color.Lerp(AmbNight, AmbDawn, k);
            Cam.backgroundColor = RenderSettings.fogColor;
            moon.color = Color.Lerp(MoonNight, MoonDawn, k);
            moon.intensity = Mathf.Lerp(0.8f, 1.25f, k);
            moon.transform.rotation = Quaternion.Euler(Mathf.Lerp(52, 22, k), Mathf.Lerp(-35, -70, k), 0);
        }

        Bound Track(object ent, ref object slot, string model)
        {
            var b = slot as Bound;
            if (b == null)
            {
                b = Bind(model);
                slot = b;
                live.Add(b);
            }
            b.stamp = frame;
            return b;
        }

        // Called every frame while a run exists.
        public void Sync(float dt, float interp)
        {
            frame++;
            time += dt;
            var p = g.player;
            if (p == null) return;
            Vector3 pp = W(p.x, p.y);

            // ---------------------------------------------------------- camera
            camTarget = Vector3.Lerp(camTarget, pp, 1 - Mathf.Exp(-dt * 10));
            var rot = Quaternion.Euler(CamPitch, 0, 0);
            Vector3 look = camTarget + new Vector3(0, 0, -CamLookBack);
            Vector3 shake = g.shake > 0 ? Random.insideUnitSphere * g.shake * 0.035f : Vector3.zero;
            Cam.transform.rotation = rot;
            Cam.transform.position = look - rot * Vector3.forward * CamDist + shake;
            ground.position = new Vector3(Mathf.Round(pp.x / 8) * 8, 0, Mathf.Round(pp.z / 8) * 8);
            playerLight.transform.position = pp + new Vector3(0, 2.6f, -0.6f);
            playerLight.intensity = 1.6f + Mathf.Sin(time * 9) * 0.06f;

            if (g.state == GameState.Won || g.state == GameState.Over && g.result != null && g.result.victory) dawn = Mathf.MoveTowards(dawn, 1, dt / 2.5f);
            SetDawn(dawn);

            UpdateDecor(pp);
            SyncHero(dt);
            SyncEnemies(dt);
            SyncProjectiles(dt);
            SyncShots(dt);
            SyncPickups(dt);
            SyncWeapons(dt);
            SyncEffects(dt);

            // anything whose entity vanished goes back to its pool (monsters get a short death pop)
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var b = live[i];
                if (b.stamp == frame) continue;
                live.RemoveAt(i);
                if (b.key.StartsWith("enemy_")) { b.dieT = 0; dying.Add(b); }
                else Free(b);
            }
            for (int i = dying.Count - 1; i >= 0; i--)
            {
                var b = dying[i];
                b.dieT += dt;
                float k = b.dieT / 0.22f;
                if (k >= 1) { dying.RemoveAt(i); Free(b); continue; }
                b.t.localScale = b.scale * (1 + k * 0.25f) * (1 - k);
                b.rig.Tint(new Color(1, 0.4f, 0.4f) * (1 - k));
            }
            AgeFx(dt);
        }

        void SyncHero(float dt)
        {
            var p = g.player;
            var t = hero.t;
            t.position = W(p.x, p.y);
            Vector3 dir = new Vector3(p.dirX, 0, -p.dirY);
            if (dir.sqrMagnitude > 0.01f)
                t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(dir), 1 - Mathf.Exp(-dt * 14));
            if (g.state == GameState.Dying || (g.state == GameState.Over && !(g.result?.victory ?? false)))
            {
                float k = Mathf.Clamp01((1.8f - g.endT) / 0.6f);
                hero.rig.Lean(-80 * k);
                hero.rig.Walk(0, 0);
                hero.rig.Tint(new Color(0.6f, 0, 0) * (1 - k));
                return;
            }
            if (p.moving) hero.rig.Walk(p.anim * 11, 1);
            else hero.rig.Idle(time);
            hero.rig.Lean(p.moving ? 6 : 0);
            if (p.flash > 0) hero.rig.Tint(new Color(0.9f, 0.1f, 0.1f));
            else if (p.invuln > 0) hero.rig.Tint(Mathf.Repeat(time * 8, 1) < 0.5f ? new Color(1, 0.9f, 0.6f) * 0.6f : Color.black);
            else hero.rig.Tint(Color.black);
        }

        void SyncEnemies(float dt)
        {
            var p = g.player;
            var ps = W(p.x, p.y);
            foreach (var e in g.enemies)
            {
                if (e.dead) continue;
                var b = Track(e, ref e.View, "enemy_" + e.type);
                var t = b.t;
                t.position = W(e.x, e.y);
                Vector3 dir = e.behavior == Behavior.Straight ? new Vector3(e.vx, 0, -e.vy) : ps - t.position;
                dir.y = 0;
                if (dir.sqrMagnitude > 1e-4f)
                    t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(dir), 1 - Mathf.Exp(-dt * 8));
                b.scale = Vector3.one * e.scale;
                t.localScale = b.scale;
                float a = e.anim;
                var rig = b.rig;
                switch (e.type)
                {
                    case "bat":
                        rig.Flap(Mathf.Sin(a * (e.behavior == Behavior.Straight ? 22 : 16)) * 45);
                        rig.Hover(Mathf.Sin(a * 3 + e.phase) * 0.15f);
                        break;
                    case "ghoul": rig.Walk(a * 8, 1, 30); rig.Lean(8); break;
                    case "skeleton": rig.Walk(a * 9, 1, 30); break;
                    case "werewolf": rig.Walk(a * 11, 1, 38); rig.Lean(10); break;
                    case "golem": rig.Walk(a * 4.5f, 1, 18); rig.Lean(0, Mathf.Sin(a * 2.25f) * 4); break;
                    case "cultist":
                        rig.Walk(a * 6, 0.5f, 20);
                        if (e.shotT < 0.35f) rig.Reach(1 - e.shotT / 0.35f);
                        break;
                    case "wraith":
                        rig.Hover(0.25f + Mathf.Sin(a * 2 + e.phase) * 0.14f);
                        rig.Reach(0.35f + Mathf.Sin(a * 3) * 0.15f);
                        rig.Lean(12);
                        break;
                    case "boss":
                    {
                        var bs = e.bs;
                        rig.Flap(Mathf.Sin(a * (bs != null && bs.mode == "dash" ? 9 : 2.6f)) * 22);
                        rig.Hover(0.35f + Mathf.Sin(a * 1.6f) * 0.2f);
                        rig.Lean(bs != null && bs.mode == "dash" ? 22 : bs != null && bs.mode == "wind" ? -12 : 4);
                        if (bs != null && bs.mode == "wind") rig.Reach(1);
                        else rig.Reach(0.2f + Mathf.Sin(a * 2) * 0.1f);
                        if (bs != null && bs.mode == "dash" && Random.value < 0.7f)
                            Spark(t.position + Vector3.up * Random.Range(0.5f, 3.5f) + Random.insideUnitSphere, new Color(0.9f, 0.1f, 0.2f), 0.5f, 0.5f);
                        break;
                    }
                }
                Color tint = Color.black;
                if (e.flash > 0) tint = new Color(0.75f, 0.75f, 0.75f);
                else if (e.isBoss && e.bs != null && e.bs.mode == "wind") tint = new Color(0.6f, 0.05f, 0.1f) * (0.5f + 0.5f * Mathf.Sin(time * 30));
                else if (e.elite) tint = new Color(1f, 0.75f, 0.2f) * (0.22f + 0.12f * Mathf.Sin(time * 5 + e.phase));
                else if (e.slowT > 0) tint = new Color(0.25f, 0.4f, 0.9f) * 0.35f;
                rig.Tint(tint);
                if (e.elite && Random.value < 0.25f) Spark(t.position + Vector3.up * Random.Range(0.3f, 2.2f) + Random.insideUnitSphere * 0.6f, new Color(1f, 0.8f, 0.3f), 0.22f, 0.6f, Vector3.up);
            }
        }

        static float Yaw(float vx, float vy) => Mathf.Atan2(vx, -vy) * Mathf.Rad2Deg;

        void SyncProjectiles(float dt)
        {
            foreach (var pr in g.projectiles)
            {
                if (pr.dead) continue;
                string model;
                switch (pr.kind)
                {
                    case ProjKind.Bolt: model = pr.evolved ? "proj_hexstorm" : "proj_hexbolt"; break;
                    case ProjKind.Dagger: model = pr.evolved ? "proj_quicksilver" : "proj_dagger"; break;
                    case ProjKind.Axe: model = pr.evolved ? "proj_cleaver" : "proj_axe"; break;
                    default: model = pr.evolved ? "proj_font" : "proj_flask"; break;
                }
                var b = Track(pr, ref pr.View, model);
                var t = b.t;
                float age = pr.maxLife - pr.life;
                switch (pr.kind)
                {
                    case ProjKind.Bolt:
                    {
                        t.position = W(pr.x, pr.y, 1.0f);
                        t.rotation = Quaternion.Euler(0, Yaw(pr.vx, pr.vy), 0) * Quaternion.Euler(0, 0, time * 540);
                        t.localScale = Vector3.one * (1.2f * pr.scale);
                        var c = pr.evolved ? new Color(1f, 0.25f, 0.45f) : new Color(0.7f, 0.4f, 1f);
                        Spark(t.position + Random.insideUnitSphere * 0.08f, c, 0.35f * pr.scale, 0.3f);
                        break;
                    }
                    case ProjKind.Dagger:
                        t.position = W(pr.x, pr.y, 0.9f);
                        t.rotation = Quaternion.Euler(0, Yaw(pr.vx, pr.vy), 0);
                        t.localScale = Vector3.one * (1.25f * pr.scale);
                        if (pr.evolved) Spark(t.position, new Color(0.4f, 0.9f, 1f), 0.2f, 0.18f);
                        break;
                    case ProjKind.Axe:
                    {
                        float h = 1.0f + 4.2f * Mathf.Sin(Mathf.Clamp01(age / 1.25f) * Mathf.PI);
                        t.position = W(pr.x, pr.y, h);
                        t.rotation = Quaternion.Euler(0, pr.spin > 0 ? 90 : -90, 0) * Quaternion.Euler(pr.rot * Mathf.Rad2Deg, 0, 0);
                        t.localScale = Vector3.one * (1.5f * pr.scale);
                        if (pr.evolved) Spark(t.position, new Color(1f, 0.8f, 0.2f), 0.4f, 0.25f);
                        break;
                    }
                    default:
                        t.position = W(pr.x, pr.y, 0.8f + pr.arc * 2.8f);
                        t.rotation = Quaternion.Euler(pr.rot * 60, pr.rot * 25, 0);
                        t.localScale = Vector3.one * 1.3f;
                        break;
                }
            }

            foreach (var pool in g.pools)
            {
                if (pool.dead) continue;
                var b = pool.View as Bound;
                if (b == null)
                {
                    b = Fx("disc");
                    pool.View = b;
                    b.age = 0;
                }
                b.stamp = frame;
                b.dieT = -2; // owned by an entity, not by AgeFx
                float k = Mathf.Clamp01(pool.life / 0.35f) * Mathf.Clamp01((pool.max - pool.life) / 0.15f);
                float wob = 1 + Mathf.Sin(time * 6 + pool.seed) * 0.04f;
                b.t.position = W(pool.x, pool.y, 0.03f);
                b.t.rotation = Quaternion.Euler(0, time * 20, 0);
                b.t.localScale = new Vector3(pool.R * S * wob, 1, pool.R * S * wob);
                var c = pool.evolved ? new Color(0.48f, 0.17f, 1f) : new Color(0.25f, 0.62f, 1f);
                c.a = 0.55f * k;
                b.mat.color = c;
                if (Random.value < 0.35f)
                {
                    var r = Random.insideUnitCircle * pool.R * S;
                    Spark(b.t.position + new Vector3(r.x, 0.05f, r.y), new Color(c.r, c.g, c.b) * 0.9f, 0.3f, 0.7f, Vector3.up * 0.8f);
                }
            }
        }

        void SyncShots(float dt)
        {
            foreach (var s in g.enemyShots)
            {
                if (s.dead) continue;
                var b = s.View as Bound;
                if (b == null)
                {
                    b = Fx("shot");
                    s.View = b;
                    var r = b.go.GetComponentInChildren<MeshRenderer>();
                    r.sharedMaterial = ModelLibrary.Glow(s.big ? new Color(0.85f, 0.25f, 1f) : new Color(1f, 0.25f, 0.3f), 2.2f);
                }
                b.stamp = frame;
                b.dieT = -2;
                b.t.position = W(s.x, s.y, 1.0f);
                b.t.localScale = Vector3.one * (s.r * S * 2.6f) * (1 + Mathf.Sin(time * 20 + s.x) * 0.1f);
                if (Random.value < 0.5f) Spark(b.t.position, s.big ? new Color(0.7f, 0.2f, 1f) : new Color(1f, 0.2f, 0.25f), 0.3f, 0.25f);
            }
        }

        void SyncPickups(float dt)
        {
            foreach (var gm in g.gems)
            {
                if (gm.dead) continue;
                string model = gm.big ? "gem_red" : gm.v >= 10 ? "gem_red" : gm.v >= 3 ? "gem_green" : "gem_blue";
                var b = Track(gm, ref gm.View, model);
                b.t.position = W(gm.x, gm.y, Mathf.Sin(time * 3 + gm.x * 0.1f) * 0.08f);
                b.t.rotation = Quaternion.Euler(0, time * 90 + gm.y, 0);
                b.t.localScale = Vector3.one * (gm.big ? 2.4f : 1.4f);
            }
            foreach (var k in g.pickups)
            {
                if (k.dead) continue;
                string model;
                switch (k.type)
                {
                    case PickupType.Heart: model = "pickup_heart"; break;
                    case PickupType.Coin: model = "pickup_coin"; break;
                    case PickupType.Bag: model = "pickup_bag"; break;
                    case PickupType.Magnet: model = "pickup_magnet"; break;
                    case PickupType.Star: model = "pickup_star"; break;
                    default: model = "pickup_chest"; break;
                }
                var b = Track(k, ref k.View, model);
                bool chest = k.type == PickupType.Chest;
                b.t.position = W(k.x, k.y, chest ? 0 : 0.1f + Mathf.Sin(time * 3 + k.x) * 0.1f);
                b.t.rotation = chest ? Quaternion.Euler(0, 180 + Mathf.Sin(time) * 10, 0) : Quaternion.Euler(0, time * 120, 0);
                b.t.localScale = Vector3.one * (chest ? 1.3f : 1.8f);
                if (chest)
                {
                    if (!b.light) b.light = MakeLight(b.go, new Color(1f, 0.8f, 0.35f), 5, 1.8f, 1.2f);
                    b.light.enabled = true;
                    b.light.intensity = 1.6f + Mathf.Sin(time * 4) * 0.4f;
                    if (Random.value < 0.3f) Spark(b.t.position + new Vector3(Random.Range(-0.5f, 0.5f), 0.6f, Random.Range(-0.3f, 0.3f)), new Color(1f, 0.8f, 0.3f), 0.25f, 0.8f, Vector3.up * 1.2f);
                }
            }
            foreach (var br in g.braziers)
            {
                if (br.dead) continue;
                var b = Track(br, ref br.View, "prop_brazier");
                b.t.position = W(br.x, br.y);
                b.t.localScale = Vector3.one * 1.1f;
                b.rig.Flicker(time, b.seed);
                if (!b.light) b.light = MakeLight(b.go, new Color(1f, 0.55f, 0.2f), 7, 2.2f, 1.3f);
                b.light.enabled = true;
                b.light.intensity = 2.1f + Mathf.Sin(time * 11 + b.seed) * 0.25f + Mathf.Sin(time * 17 + b.seed) * 0.15f;
                if (Random.value < 0.3f) Spark(b.t.position + new Vector3(Random.Range(-0.2f, 0.2f), 1.4f, Random.Range(-0.2f, 0.2f)), new Color(1f, 0.5f, 0.15f), 0.18f, 0.8f, Vector3.up * 1.4f);
            }
        }

        void SyncWeapons(float dt)
        {
            var p = g.player;
            // drop views of weapons that were replaced by their evolution
            foreach (var w in new List<WeaponInst>(orbViews.Keys))
                if (!g.weapons.Contains(w) || w.def.Kind != WeaponKind.Orbit) { foreach (var b in orbViews[w]) Free(b); orbViews.Remove(w); }
            foreach (var w in new List<WeaponInst>(auraViews.Keys))
                if (!g.weapons.Contains(w) || w.def.Kind != WeaponKind.Aura) { Free(auraViews[w]); auraViews.Remove(w); }

            foreach (var w in g.weapons)
            {
                var s = w.state;
                if (w.def.Kind == WeaponKind.Orbit && s.orbs != null)
                {
                    if (!orbViews.TryGetValue(w, out var list)) orbViews[w] = list = new List<Bound>();
                    string model = w.def.Evolved ? "proj_vigil" : "proj_candle";
                    if (list.Count > 0 && list[0].key != model) { foreach (var b in list) Free(b); list.Clear(); }
                    while (list.Count < s.orbs.Count) list.Add(Bind(model));
                    while (list.Count > s.orbs.Count) { Free(list[list.Count - 1]); list.RemoveAt(list.Count - 1); }
                    for (int i = 0; i < list.Count; i++)
                    {
                        var o = s.orbs[i];
                        var b = list[i];
                        float vis = s.fade;
                        b.go.SetActive(vis > 0.02f);
                        b.t.position = W(o.x, o.y, 0.55f + Mathf.Sin(time * 4 + i) * 0.08f);
                        b.t.localScale = Vector3.one * (2.2f * s.rr / 12f * vis);
                        b.rig.Flicker(time, i * 3.1f);
                        if (vis > 0.5f && Random.value < 0.5f)
                            Spark(b.t.position + Vector3.up * 0.8f * b.t.localScale.y, w.def.Evolved ? new Color(0.3f, 0.8f, 1f) : new Color(1f, 0.7f, 0.25f), 0.3f, 0.35f, Vector3.up * 0.5f);
                    }
                }
                else if (w.def.Kind == WeaponKind.Aura)
                {
                    string model = w.def.Evolved ? "fx_bramble" : "fx_thorns";
                    if (!auraViews.TryGetValue(w, out var b) || b.key != model)
                    {
                        if (b != null) Free(b);
                        b = Bind(model);
                        auraViews[w] = b;
                    }
                    float R = s.R * S * (1 + s.pulse * 0.06f);
                    b.t.position = W(p.x, p.y, 0.02f);
                    b.t.rotation = Quaternion.Euler(0, s.spin * Mathf.Rad2Deg, 0);
                    b.t.localScale = new Vector3(R, 1 + s.pulse * 0.4f, R);
                    if (s.pulse > 0.95f)
                    {
                        var fx = Fx("ring");
                        fx.dieT = 0;
                        fx.t.position = W(p.x, p.y, 0.05f);
                        fx.scale = new Vector3(s.R * S, 1, s.R * S);
                        fx.t.localScale = fx.scale;
                        fx.mat.color = w.def.Evolved ? new Color(0.7f, 0.35f, 1f, 0.5f) : new Color(0.45f, 0.85f, 0.35f, 0.45f);
                        fx.seed = 0.35f; // lifetime
                    }
                }
            }
        }

        void SyncEffects(float dt)
        {
            var p = g.player;
            foreach (var fx in g.effects)
            {
                if (fx.dead || fx.View != null) continue;
                switch (fx.kind)
                {
                    case FxKind.Slash:
                    {
                        var b = Fx("slash");
                        fx.View = b;
                        b.dieT = 0;
                        b.seed = fx.life;
                        b.t.position = W(p.x + fx.ox, p.y + fx.oy, 0.7f);
                        b.t.rotation = Quaternion.Euler(0, fx.dir > 0 ? 0 : 180, 0);
                        b.scale = new Vector3(fx.W * S * 1.15f, 1, fx.H * S * 1.9f);
                        b.t.localScale = b.scale;
                        b.mat.color = fx.evolved ? new Color(1f, 0.3f, 0.4f, 0.9f) : new Color(0.92f, 0.95f, 1f, 0.85f);
                        Burst(p.x + fx.ox, p.y + fx.oy, fx.evolved ? "#ff4058" : "#d8e0f0", 3);
                        break;
                    }
                    case FxKind.Strike:
                    case FxKind.Arc:
                    {
                        var b = Fx("bolt");
                        fx.View = b;
                        b.dieT = 0;
                        b.seed = fx.life;
                        var rnd = new System.Random((int)fx.seed);
                        Vector3 a, z;
                        if (fx.kind == FxKind.Strike) { z = W(fx.x, fx.y, 0.1f); a = z + new Vector3((float)rnd.NextDouble() * 2 - 1, 16, 2); }
                        else { a = W(fx.x, fx.y, 1.0f); z = W(fx.x2, fx.y2, 1.0f); }
                        int n = fx.kind == FxKind.Strike ? 10 : 7;
                        b.line.positionCount = n;
                        for (int i = 0; i < n; i++)
                        {
                            float k = i / (float)(n - 1);
                            var jitter = (i == 0 || i == n - 1) ? Vector3.zero : new Vector3((float)rnd.NextDouble() - 0.5f, ((float)rnd.NextDouble() - 0.5f) * 0.4f, (float)rnd.NextDouble() - 0.5f) * (fx.kind == FxKind.Strike ? 1.4f : 0.7f);
                            b.line.SetPosition(i, Vector3.Lerp(a, z, k) + jitter);
                        }
                        var col = fx.evolved || fx.kind == FxKind.Arc ? new Color(0.55f, 0.75f, 1f) : new Color(0.85f, 0.95f, 1f);
                        b.mat.color = col;
                        b.line.startWidth = fx.kind == FxKind.Strike ? 0.32f : 0.16f;
                        b.line.endWidth = fx.kind == FxKind.Strike ? 0.16f : 0.12f;
                        b.light.enabled = fx.kind == FxKind.Strike;
                        b.light.color = col;
                        b.light.transform.position = z + Vector3.up * 1.5f;
                        if (fx.kind == FxKind.Strike)
                        {
                            SparkBurst(z + Vector3.up * 0.2f, col, 10, 3f, 0.35f);
                            var ring = Fx("ring");
                            ring.dieT = 0;
                            ring.seed = 0.3f;
                            ring.t.position = z;
                            ring.scale = new Vector3(fx.R * S * 1.2f, 1, fx.R * S * 1.2f);
                            ring.t.localScale = ring.scale;
                            ring.mat.color = new Color(col.r, col.g, col.b, 0.8f);
                        }
                        break;
                    }
                }
            }
        }

        // Effects that run on their own clock (slashes, lightning, rings). dieT counts up to seed seconds.
        void AgeFx(float dt)
        {
            for (int i = fxLive.Count - 1; i >= 0; i--)
            {
                var b = fxLive[i];
                if (b.dieT == -2)
                {
                    // entity-owned (pools, shots): free once the entity stopped refreshing it
                    if (b.stamp != frame) { fxLive.RemoveAt(i); FreeFx(b); }
                    continue;
                }
                if (b.dieT < 0) continue;
                b.dieT += dt;
                float life = Mathf.Max(0.05f, b.seed);
                float k = b.dieT / life;
                if (k >= 1) { fxLive.RemoveAt(i); FreeFx(b); continue; }
                switch (b.key)
                {
                    case "slash":
                    {
                        var c = b.mat.color; c.a = (1 - k) * 0.9f; b.mat.color = c;
                        b.t.localScale = new Vector3(b.scale.x * (0.8f + 0.3f * k), 1, b.scale.z * (0.8f + 0.25f * k));
                        break;
                    }
                    case "ring":
                    {
                        var c = b.mat.color; c.a = (1 - k) * 0.6f; b.mat.color = c;
                        b.t.localScale = new Vector3(b.scale.x * (0.6f + 0.6f * k), 1, b.scale.z * (0.6f + 0.6f * k));
                        break;
                    }
                    case "bolt":
                    {
                        var c = b.mat.color; c.a = 1 - k; b.mat.color = c;
                        b.light.intensity = 6 * (1 - k);
                        break;
                    }
                }
            }
        }

        // ------------------------------------------------------------------ decor
        const float Chunk = 10f;
        readonly Dictionary<long, List<GameObject>> chunks = new Dictionary<long, List<GameObject>>();
        readonly List<long> stale = new List<long>();
        static readonly string[] DecorTypes = { "prop_grave", "prop_cross", "prop_bush", "prop_bones", "prop_flowers", "prop_mushroom", "prop_stump", "prop_deadtree", "prop_rock", "prop_fence" };
        static readonly float[] DecorWeights = { 20, 7, 18, 9, 14, 10, 7, 6, 10, 4 };

        void UpdateDecor(Vector3 center)
        {
            int cx0 = Mathf.FloorToInt(center.x / Chunk), cz0 = Mathf.FloorToInt(center.z / Chunk);
            var want = new HashSet<long>();
            for (int cx = cx0 - 3; cx <= cx0 + 3; cx++)
                for (int cz = cz0 - 2; cz <= cz0 + 3; cz++)
                {
                    long key = ((long)cx << 32) ^ (uint)cz;
                    want.Add(key);
                    if (!chunks.ContainsKey(key)) chunks[key] = BuildChunk(cx, cz);
                }
            stale.Clear();
            foreach (var kv in chunks) if (!want.Contains(kv.Key)) stale.Add(kv.Key);
            foreach (var k in stale)
            {
                foreach (var go in chunks[k]) ModelLibrary.Release(go);
                chunks.Remove(k);
            }
        }

        List<GameObject> BuildChunk(int cx, int cz)
        {
            var list = new List<GameObject>();
            int n = Mathf.FloorToInt(M.Hash2(cx, cz, 11) * 4.2f);
            float total = 0;
            foreach (var w in DecorWeights) total += w;
            for (int i = 0; i < n; i++)
            {
                float r = M.Hash2(cx * 7 + i, cz * 13 - i, 3) * total;
                int type = 0;
                for (; type < DecorWeights.Length - 1; type++) { r -= DecorWeights[type]; if (r <= 0) break; }
                float x = (cx + M.Hash2(cx, cz + i * 31, 5)) * Chunk;
                float z = (cz + M.Hash2(cx + i * 17, cz, 7)) * Chunk;
                // keep the spawn point clear
                if (Mathf.Abs(x) < 7.5f && z > -14 && z < 4) continue;
                var go = ModelLibrary.Get(DecorTypes[type], decorRoot);
                go.transform.position = new Vector3(x, 0, z);
                go.transform.rotation = Quaternion.Euler(0, M.Hash2(cx - i, cz + i, 9) * 360, 0);
                go.transform.localScale = Vector3.one * (0.85f + M.Hash2(cx + i, cz - i, 13) * 0.45f);
                list.Add(go);
            }
            return list;
        }
    }
}
