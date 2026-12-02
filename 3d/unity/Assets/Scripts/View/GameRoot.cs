// Crimson Vigil 3D: owns the simulation and wires it to the 3D world, the audio and the UI.
// The simulation runs at a fixed 60 steps per second, exactly like the 2D version.
using System.Collections.Generic;
using UnityEngine;

namespace CrimsonVigil.View
{
    public sealed class GameRoot : MonoBehaviour, IGameHooks
    {
        public static GameRoot Instance { get; private set; }

        public Game Game { get; private set; }
        public WorldView World { get; private set; }
        public SynthAudio Audio { get; private set; }
        public Ui Ui { get; private set; }

        const float Step = 1f / 60f;
        float acc;

        public struct FloatText
        {
            public float x, y, life, max;
            public string text;
            public Color color;
            public bool important;
        }
        public readonly List<FloatText> Texts = new List<FloatText>();

        void Awake()
        {
            Instance = this;
            QualitySettings.vSyncCount = 1;
            Application.targetFrameRate = -1;
            Application.runInBackground = false;

            Progress.Store = new UnitySaveStore();
            Progress.Load();
            Rng.Seed(System.Environment.TickCount);

            Game = new Game { hooks = this };
            World = gameObject.AddComponent<WorldView>();
            World.Init(Game);
            Audio = gameObject.AddComponent<SynthAudio>();
            Ui = gameObject.AddComponent<Ui>();
            Ui.Init(this);
            PrewarmModels();
        }

        // Instantiate the most common models up front so the first waves don't hitch.
        void PrewarmModels()
        {
            var t = transform;
            ModelLibrary.Prewarm("enemy_bat", 60, t);
            ModelLibrary.Prewarm("enemy_ghoul", 40, t);
            ModelLibrary.Prewarm("gem_blue", 80, t);
            ModelLibrary.Prewarm("enemy_skeleton", 20, t);
            foreach (var h in Data.Hunters) ModelLibrary.Prewarm("hero_" + h.Id, 1, t);
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            var g = Game;
            Ui.ApplyInput(g);

            acc += dt;
            int n = 0;
            while (acc >= Step && n < 6)
            {
                g.Update(Step);
                if (g.state == GameState.Play || g.state == GameState.Dying || g.state == GameState.Won) AgeTexts(Step);
                acc -= Step;
                n++;
            }
            if (n >= 6) acc = 0;

            if (g.player != null && g.state != GameState.Menu) World.Sync(dt, acc / Step);
            else World.ShowMenu(Ui.MenuHunter, Ui.MenuCloseUp, dt);
        }

        void AgeTexts(float dt)
        {
            for (int i = Texts.Count - 1; i >= 0; i--)
            {
                var t = Texts[i];
                t.life -= dt;
                t.y -= 30 * dt;
                if (t.life <= 0) Texts.RemoveAt(i);
                else Texts[i] = t;
            }
        }

        public void StartRun(string hunterId)
        {
            Texts.Clear();
            Audio.StartMusic();
            Game.NewRun(hunterId);
            World.BeginRun();
            acc = 0;
            Banner("Survive until dawn", false);
        }

        public void QuitToMenu()
        {
            Game.Quit();
            World.ClearRun();
            Texts.Clear();
            Audio.StopMusic();
        }

        void OnApplicationFocus(bool focus)
        {
            if (!focus) Ui.OnFocusLost();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) Ui.OnFocusLost();
        }

        // ------------------------------------------------------------------ IGameHooks
        public void Sound(string name) => Audio.Play(name);

        public void Burst(float x, float y, string color, int n) => World.Burst(x, y, color, n);

        public void Particle(float x, float y, string color, float life, float size) =>
            World.Spark(WorldView.W(x, y, 0.8f), ModelLibrary.Hex(color), size * 0.08f, life, Vector3.up * 0.6f);

        public void Text(float x, float y, string text, string color, bool important)
        {
            // keep big fights readable: drop small numbers once the screen is busy
            if (!important && Texts.Count > 40) return;
            if (Texts.Count > 70) Texts.RemoveAt(0);
            Texts.Add(new FloatText { x = x, y = y, text = text, color = ModelLibrary.Hex(color), life = 0.7f, max = 0.7f, important = important });
        }

        public void Banner(string text, bool big) => Ui.ShowBanner(text, big);

        public void LevelUp(List<Option> options)
        {
            World.LevelUpFx();
            Ui.ShowLevelUp();
        }

        public void Chest(ChestResult result) => Ui.ShowChest(result);

        public void End(RunResult result)
        {
            Audio.StopMusic();
            Ui.ShowEnd(result);
        }

        public void BossSpawned(Enemy boss)
        {
            World.SparkBurst(WorldView.W(boss.x, boss.y, 1.5f), new Color(0.8f, 0.1f, 0.2f), 60, 5, 0.6f);
        }
    }
}
