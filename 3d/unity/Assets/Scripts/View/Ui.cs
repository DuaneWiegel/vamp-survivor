// Crimson Vigil 3D: every menu, the in-run HUD and all input, drawn with Unity's immediate-mode GUI.
// Layout is done in a virtual 1280x720 space and scaled to the window, with fonts rendered at the
// real size so text stays crisp. Input comes from GUI events (keyboard and mouse/touch drag), which
// works whichever input backend the project uses.
using System.Collections.Generic;
using UnityEngine;

namespace CrimsonVigil.View
{
    public sealed class Ui : MonoBehaviour
    {
        enum Screen { None, Title, Select, Shop, Options, Confirm, LevelUp, Chest, Pause, End }

        GameRoot root;
        Game G => root.Game;
        Screen screen = Screen.Title;
        Screen optionsFrom = Screen.Title, confirmFrom = Screen.Title;
        string confirmText;
        System.Action confirmYes;
        string selected;
        float guardUntil;
        ChestResult chest;
        RunResult result;
        string bannerText;
        bool bannerBig;
        float bannerUntil, bannerStart;

        // ------------------------------------------------------------------ scaling
        float sc = 1, VW = 1280, VH = 720;
        Rect Sc(Rect r) => new Rect(r.x * sc, r.y * sc, r.width * sc, r.height * sc);
        Rect Sc(float x, float y, float w, float h) => new Rect(x * sc, y * sc, w * sc, h * sc);

        // ------------------------------------------------------------------ colours and styles
        static readonly Color Ink = new Color(0.94f, 0.9f, 0.82f);
        static readonly Color Muted = new Color(0.64f, 0.58f, 0.58f);
        static readonly Color Gold = new Color(1f, 0.82f, 0.25f);
        static readonly Color Crimson = new Color(0.75f, 0.16f, 0.24f);
        static readonly Color Green = new Color(0.45f, 0.9f, 0.5f);
        static readonly Color Violet = new Color(0.72f, 0.58f, 1f);

        GUIStyle lbl, btn, btnPrimary, card, cardSel, panel, slotStyle;
        Texture2D vignette, ringTex, dotTex, arrowTex;

        static Texture2D Frame(Color fill, Color border, int bw = 2)
        {
            const int n = 12;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    px[y * n + x] = x < bw || y < bw || x >= n - bw || y >= n - bw ? border : fill;
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        static GUIStyle Boxed(Texture2D normal, Texture2D hover = null, Texture2D active = null)
        {
            var s = new GUIStyle
            {
                border = new RectOffset(3, 3, 3, 3),
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                clipping = TextClipping.Clip,
            };
            s.normal.background = normal;
            s.normal.textColor = Ink;
            s.hover.background = hover ?? normal;
            s.hover.textColor = Color.white;
            s.active.background = active ?? hover ?? normal;
            s.active.textColor = Color.white;
            s.focused.background = normal;
            s.focused.textColor = Ink;
            return s;
        }

        void BuildStyles()
        {
            if (lbl != null) return;
            lbl = new GUIStyle(GUI.skin.label)
            {
                richText = false, wordWrap = false, clipping = TextClipping.Overflow,
                padding = new RectOffset(0, 0, 0, 0), margin = new RectOffset(0, 0, 0, 0),
            };
            var edge = new Color(0.42f, 0.13f, 0.2f);
            btn = Boxed(Frame(new Color(0.13f, 0.06f, 0.09f, 0.95f), edge),
                        Frame(new Color(0.26f, 0.09f, 0.14f, 0.97f), new Color(0.75f, 0.2f, 0.3f)),
                        Frame(new Color(0.38f, 0.1f, 0.17f, 1f), Gold));
            btnPrimary = Boxed(Frame(new Color(0.48f, 0.08f, 0.15f, 0.97f), new Color(0.85f, 0.25f, 0.33f)),
                               Frame(new Color(0.62f, 0.12f, 0.2f, 1f), Gold),
                               Frame(new Color(0.72f, 0.15f, 0.24f, 1f), Gold));
            card = Boxed(Frame(new Color(0.08f, 0.04f, 0.07f, 0.9f), new Color(0.3f, 0.12f, 0.18f)),
                         Frame(new Color(0.15f, 0.06f, 0.1f, 0.94f), new Color(0.75f, 0.2f, 0.3f)),
                         Frame(new Color(0.22f, 0.08f, 0.13f, 0.97f), Gold));
            cardSel = Boxed(Frame(new Color(0.2f, 0.07f, 0.11f, 0.95f), Gold, 3));
            panel = Boxed(Frame(new Color(0.04f, 0.02f, 0.05f, 0.9f), new Color(0.45f, 0.14f, 0.22f)));
            slotStyle = Boxed(Frame(new Color(0.04f, 0.02f, 0.05f, 0.75f), new Color(0.29f, 0.12f, 0.19f), 1));

            vignette = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var v = new Color[64 * 64];
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float dx = (x + 0.5f) / 32f - 1, dy = (y + 0.5f) / 32f - 1;
                    float d = Mathf.Sqrt(dx * dx * 0.8f + dy * dy);
                    v[y * 64 + x] = new Color(0.02f, 0, 0.03f, Mathf.Clamp01((d - 0.55f) * 0.9f));
                }
            vignette.SetPixels(v);
            vignette.Apply();

            ringTex = Circle(64, true);
            dotTex = Circle(64, false);
            arrowTex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            var a = new Color[32 * 32];
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                    a[y * 32 + x] = x >= 4 && Mathf.Abs(y - 15.5f) <= (28 - x) * 0.6f ? Color.white : Color.clear;
            arrowTex.SetPixels(a);
            arrowTex.Apply();
        }

        static Texture2D Circle(int n, bool ring)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt(Mathf.Pow(x + 0.5f - n / 2f, 2) + Mathf.Pow(y + 0.5f - n / 2f, 2)) / (n / 2f);
                    float a = ring ? Mathf.Clamp01(1 - Mathf.Abs(d - 0.93f) * 25) : Mathf.Clamp01((1 - d) * n / 2f);
                    px[y * n + x] = new Color(1, 1, 1, a);
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        // ------------------------------------------------------------------ drawing helpers
        void Text(float x, float y, float w, float h, string s, float size, Color c,
                  TextAnchor a = TextAnchor.UpperLeft, bool bold = true, bool wrap = false, bool shadow = true)
        {
            lbl.fontSize = Mathf.Max(6, Mathf.RoundToInt(size * sc));
            lbl.alignment = a;
            lbl.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            lbl.wordWrap = wrap;
            var r = Sc(x, y, w, h);
            if (shadow)
            {
                float o = Mathf.Max(1, Mathf.Round(2 * sc));
                lbl.normal.textColor = new Color(0, 0, 0, 0.85f * c.a);
                GUI.Label(new Rect(r.x + o, r.y + o, r.width, r.height), s, lbl);
            }
            lbl.normal.textColor = c;
            GUI.Label(r, s, lbl);
        }

        void Fill(float x, float y, float w, float h, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(Sc(x, y, w, h), TextureKit.White);
            GUI.color = old;
        }

        void Tex(float x, float y, float w, float h, Texture t, Color c)
        {
            if (!t) return;
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(Sc(x, y, w, h), t, ScaleMode.StretchToFill);
            GUI.color = old;
        }

        void Icon(float x, float y, float s, string id)
        {
            var t = TextureKit.Icon(id);
            if (t) GUI.DrawTexture(Sc(x, y, s, s), t, ScaleMode.ScaleToFit);
        }

        void Panel(float x, float y, float w, float h) => GUI.Box(Sc(x, y, w, h), GUIContent.none, panel);

        bool Button(float x, float y, float w, float h, string label, bool enabled = true, bool primary = false, float size = 18)
        {
            var st = primary ? btnPrimary : btn;
            st.fontSize = Mathf.RoundToInt(size * sc);
            bool old = GUI.enabled;
            GUI.enabled = old && enabled;
            bool hit = GUI.Button(Sc(x, y, w, h), label, st);
            GUI.enabled = old;
            if (hit) root.Audio.Play("click");
            return hit;
        }

        void GoldLine(float x, float y, float size, int amount, TextAnchor a = TextAnchor.MiddleLeft)
        {
            string s = amount + " gold";
            if (a == TextAnchor.MiddleRight)
            {
                Text(x - 400, y - size, 400 - size * 1.4f, size * 2, s, size, Gold, TextAnchor.MiddleRight);
                Icon(x - size * 1.2f, y - size * 0.6f, size * 1.2f, "coin");
            }
            else
            {
                Icon(x, y - size * 0.6f, size * 1.2f, "coin");
                Text(x + size * 1.5f, y - size, 400, size * 2, s, size, Gold, TextAnchor.MiddleLeft);
            }
        }

        // ------------------------------------------------------------------ public API
        public void Init(GameRoot r)
        {
            root = r;
            selected = Progress.Data.lastChar;
            screen = Screen.Title;
        }

        public string MenuHunter => screen == Screen.Select ? selected : Progress.Data.lastChar ?? "mara";
        public bool MenuCloseUp => screen == Screen.Select;

        public void ShowBanner(string text, bool big)
        {
            bannerText = text;
            bannerBig = big;
            bannerStart = Time.unscaledTime;
            bannerUntil = Time.unscaledTime + (big ? 3.2f : 2.2f);
        }

        public void ShowLevelUp()
        {
            guardUntil = Time.unscaledTime + 0.3f;
            Show(Screen.LevelUp);
        }

        public void ShowChest(ChestResult r)
        {
            chest = r;
            Show(Screen.Chest);
        }

        public void ShowEnd(RunResult r)
        {
            result = r;
            Show(Screen.End);
        }

        public void OnFocusLost()
        {
            held.Clear();
            joy = false;
            Pause();
        }

        void Show(Screen s)
        {
            screen = s;
            if (s != Screen.None) bannerUntil = 0;
        }

        void Pause()
        {
            if (G.state != GameState.Play) return;
            G.state = GameState.Paused;
            Show(Screen.Pause);
        }

        void Resume()
        {
            if (G.state != GameState.Paused) return;
            G.state = GameState.Play;
            Show(Screen.None);
        }

        void Confirm(string text, System.Action yes, Screen from)
        {
            confirmText = text;
            confirmYes = yes;
            confirmFrom = from;
            Show(Screen.Confirm);
        }

        void Back()
        {
            if (screen == Screen.Options) Show(optionsFrom);
            else Show(Screen.Title);
        }

        void StartRun(string id)
        {
            root.StartRun(id);
            Show(Screen.None);
        }

        void StartOrUnlock()
        {
            var h = Data.Hunter(selected);
            var d = Progress.Data;
            if (d.IsUnlocked(h.Id)) { StartRun(h.Id); return; }
            if (d.gold < h.Cost) return;
            d.gold -= h.Cost;
            d.unlocked.Add(h.Id);
            Progress.Save();
            root.Audio.Play("chest");
        }

        void Choose(int i)
        {
            if (Time.unscaledTime < guardUntil || G.state != GameState.LevelUp) return;
            if (i < 0 || i >= G.levelOptions.Count) return;
            root.Audio.Play("select");
            G.ApplyOption(G.levelOptions[i]);
            AfterModal();
        }

        // After a level-up or chest closes: back to the run, or straight into the next queued level-up.
        void AfterModal()
        {
            if (G.state == GameState.Play) Show(Screen.None);
            else if (G.state == GameState.LevelUp) ShowLevelUp();
        }

        // ------------------------------------------------------------------ input
        readonly HashSet<KeyCode> held = new HashSet<KeyCode>();
        bool joy;
        Vector2 joyOrigin, joyDelta;
        const float JoyR = 46;
        Rect pauseRect;

        public void ApplyInput(Game g)
        {
            if (g.state != GameState.Play) joy = false;
            float x = 0, y = 0;
            if (joy)
            {
                x = Mathf.Abs(joyDelta.x) < 0.15f ? 0 : joyDelta.x;
                y = Mathf.Abs(joyDelta.y) < 0.15f ? 0 : joyDelta.y;
            }
            else
            {
                if (held.Contains(KeyCode.W) || held.Contains(KeyCode.UpArrow) || held.Contains(KeyCode.Z)) y -= 1;
                if (held.Contains(KeyCode.S) || held.Contains(KeyCode.DownArrow)) y += 1;
                if (held.Contains(KeyCode.A) || held.Contains(KeyCode.LeftArrow) || held.Contains(KeyCode.Q)) x -= 1;
                if (held.Contains(KeyCode.D) || held.Contains(KeyCode.RightArrow)) x += 1;
            }
            g.inputX = x;
            g.inputY = y;
        }

        void HandleEvents()
        {
            var e = Event.current;
            switch (e.type)
            {
                case EventType.KeyDown:
                    if (e.keyCode == KeyCode.None) break;
                    bool repeat = held.Contains(e.keyCode);
                    held.Add(e.keyCode);
                    if (!repeat && Key(e.keyCode)) e.Use();
                    break;
                case EventType.KeyUp:
                    held.Remove(e.keyCode);
                    break;
                case EventType.MouseDown:
                {
                    var m = e.mousePosition / sc;
                    if (screen == Screen.None && G.state == GameState.Play && !joy && !pauseRect.Contains(m))
                    {
                        joy = true;
                        joyOrigin = m;
                        joyDelta = Vector2.zero;
                        e.Use();
                    }
                    break;
                }
                case EventType.MouseDrag:
                    if (joy)
                    {
                        var d = (e.mousePosition / sc - joyOrigin) / JoyR;
                        if (d.magnitude > 1) d.Normalize();
                        joyDelta = d;
                        e.Use();
                    }
                    break;
                case EventType.MouseUp:
                    if (joy) { joy = false; joyDelta = Vector2.zero; e.Use(); }
                    break;
            }
        }

        bool Key(KeyCode k)
        {
            var g = G;
            if (screen == Screen.LevelUp)
            {
                int n = k >= KeyCode.Alpha1 && k <= KeyCode.Alpha4 ? k - KeyCode.Alpha1 : k >= KeyCode.Keypad1 && k <= KeyCode.Keypad4 ? k - KeyCode.Keypad1 : -1;
                if (n >= 0) { Choose(n); return true; }
                if (k == KeyCode.R) { g.Reroll(); guardUntil = Time.unscaledTime + 0.15f; return true; }
                return false;
            }
            if (k == KeyCode.Escape || k == KeyCode.P)
            {
                if (screen == Screen.None && g.state == GameState.Play) { Pause(); return true; }
                if (screen == Screen.Pause) { Resume(); return true; }
                if (k != KeyCode.Escape) return false;
                if (screen == Screen.Select || screen == Screen.Shop || screen == Screen.Options) { Back(); return true; }
                if (screen == Screen.Confirm) { Show(confirmFrom); return true; }
            }
            if (k == KeyCode.Return || k == KeyCode.KeypadEnter)
            {
                switch (screen)
                {
                    case Screen.Title: Show(Screen.Select); return true;
                    case Screen.Select: StartOrUnlock(); return true;
                    case Screen.Chest: g.CloseChest(); AfterModal(); return true;
                    case Screen.Pause: Resume(); return true;
                    case Screen.End: StartRun(result.hunter.Id); return true;
                }
            }
            if (screen == Screen.Select)
            {
                int i = System.Array.FindIndex(Data.Hunters, h => h.Id == selected);
                int j = i;
                if (k == KeyCode.LeftArrow || k == KeyCode.A || k == KeyCode.Q) j = i - 1;
                if (k == KeyCode.RightArrow || k == KeyCode.D) j = i + 1;
                if (k == KeyCode.UpArrow || k == KeyCode.W || k == KeyCode.Z) j = i - 2;
                if (k == KeyCode.DownArrow || k == KeyCode.S) j = i + 2;
                if (j != i && j >= 0 && j < Data.Hunters.Length) { selected = Data.Hunters[j].Id; root.Audio.Play("click"); return true; }
            }
            return false;
        }

        // ------------------------------------------------------------------ frame
        void OnGUI()
        {
            BuildStyles();
            sc = Mathf.Min(UnityEngine.Screen.width / 1280f, UnityEngine.Screen.height / 720f);
            if (sc <= 0) return;
            VW = UnityEngine.Screen.width / sc;
            VH = UnityEngine.Screen.height / sc;
            HandleEvents();
            GUI.depth = 0;

            var g = G;
            bool inRun = g.player != null && g.state != GameState.Menu;
            // keep the UI in step with the game if a state change happened outside the UI
            if (inRun && screen == Screen.None && g.state == GameState.LevelUp) ShowLevelUp();

            GUI.DrawTexture(new Rect(0, 0, UnityEngine.Screen.width, UnityEngine.Screen.height), vignette);
            if (inRun && screen != Screen.End) DrawHud(g);

            if (screen != Screen.None && screen != Screen.Title && screen != Screen.Select)
                Fill(0, 0, VW, VH, new Color(0.02f, 0, 0.03f, screen == Screen.Shop || screen == Screen.Options && !inRun ? 0.45f : 0.6f));

            switch (screen)
            {
                case Screen.Title: DrawTitle(); break;
                case Screen.Select: DrawSelect(); break;
                case Screen.Shop: DrawShop(); break;
                case Screen.Options: DrawOptions(); break;
                case Screen.Confirm: DrawConfirm(); break;
                case Screen.LevelUp: DrawLevelUp(); break;
                case Screen.Chest: DrawChest(); break;
                case Screen.Pause: DrawPause(); break;
                case Screen.End: DrawEnd(); break;
            }
        }

        // ------------------------------------------------------------------ title
        void DrawTitle()
        {
            var d = Progress.Data;
            float cx = VW / 2;
            float t = Time.unscaledTime;
            Text(0, 70, VW, 90, "CRIMSON VIGIL", 76, new Color(0.86f, 0.15f, 0.24f, 0.9f + Mathf.Sin(t * 2) * 0.1f), TextAnchor.MiddleCenter);
            Text(0, 160, VW, 30, "Survive the night. Greet the dawn.", 20, Muted, TextAnchor.MiddleCenter, false);

            float bw = 300, by = VH - 300;
            if (Button(cx - bw / 2, by, bw, 54, "Play", true, true, 24)) Show(Screen.Select);
            if (Button(cx - bw / 2, by + 66, bw, 46, "Armory", true, false, 20)) Show(Screen.Shop);
            if (Button(cx - bw / 2, by + 124, bw, 46, "Options", true, false, 20)) { optionsFrom = Screen.Title; Show(Screen.Options); }

            GoldLine(cx - 70, by + 200, 18, d.gold);
            if (d.runs > 0)
            {
                string best = "Best: " + M.FmtTime(d.bestTime) + "  ·  " + d.bestKills + " kills  ·  level " + d.bestLevel +
                              (d.wins > 0 ? "  ·  dawns seen: " + d.wins : "");
                Text(0, by + 226, VW, 24, best, 15, Muted, TextAnchor.MiddleCenter, false);
            }
            Text(0, VH - 30, VW - 16, 24, "WASD / arrows to move  ·  weapons fire on their own  ·  Esc to pause", 13, new Color(1, 1, 1, 0.35f), TextAnchor.MiddleRight, false, false);
        }

        // ------------------------------------------------------------------ hunter select
        void DrawSelect()
        {
            var d = Progress.Data;
            var sel = Data.Hunter(selected);
            selected = sel.Id;
            bool owned = d.IsUnlocked(sel.Id);

            // left: the hunter on stage, with their story underneath
            var w = Data.Weapons[sel.Weapon];
            float lx = 40, ly = VH - 170;
            Text(lx, ly, 560, 44, sel.Name, 40, Ink);
            Text(lx, ly + 44, 560, 26, sel.Title, 20, Muted, TextAnchor.UpperLeft, false);
            Icon(lx, ly + 80, 28, w.Icon);
            Text(lx + 36, ly + 82, 520, 24, w.Name + " - " + w.Desc, 15, Ink, TextAnchor.UpperLeft, false, true);
            Text(lx, ly + 116, 560, 22, sel.Perk, 15, Green, TextAnchor.UpperLeft, false);

            // right: the roster
            float pw = 660, px = VW - pw - 30, py = 30;
            Text(px, py, pw, 40, "Choose your hunter", 30, Ink);
            GoldLine(px + pw, py + 20, 18, d.gold, TextAnchor.MiddleRight);
            float cw = (pw - 12) / 2, ch = 112;
            for (int i = 0; i < Data.Hunters.Length; i++)
            {
                var h = Data.Hunters[i];
                bool own = d.IsUnlocked(h.Id);
                float x = px + (i % 2) * (cw + 12), y = py + 56 + (i / 2) * (ch + 10);
                if (GUI.Button(Sc(x, y, cw, ch), GUIContent.none, h.Id == selected ? cardSel : card))
                {
                    root.Audio.Play("click");
                    if (h.Id == selected && own) { StartRun(h.Id); return; }
                    selected = h.Id;
                }
                var hw = Data.Weapons[h.Weapon];
                var accent = ModelLibrary.Hex(h.Accent);
                Fill(x + 3, y + 3, 6, ch - 6, accent);
                Icon(x + 18, y + 14, 52, hw.Icon);
                float a = own ? 1 : 0.55f;
                Text(x + 82, y + 10, cw - 90, 26, h.Name, 20, new Color(Ink.r, Ink.g, Ink.b, a));
                Text(x + 82, y + 36, cw - 90, 20, h.Title, 14, new Color(Muted.r, Muted.g, Muted.b, a), TextAnchor.UpperLeft, false);
                Text(x + 82, y + 58, cw - 90, 20, hw.Name, 14, new Color(Violet.r, Violet.g, Violet.b, a), TextAnchor.UpperLeft, false);
                if (own) Text(x + 82, y + 80, cw - 90, 20, h.Perk, 13, Green, TextAnchor.UpperLeft, false);
                else Text(x + 82, y + 80, cw - 90, 20, "Locked  ·  " + h.Cost + " gold", 14, d.gold >= h.Cost ? Gold : Crimson, TextAnchor.UpperLeft);
            }
            float by = py + 56 + 4 * (ch + 10) + 8;
            string label = owned ? "Start as " + sel.Name : "Unlock for " + sel.Cost + " gold";
            if (Button(px + pw - 320, by, 320, 54, label, owned || d.gold >= sel.Cost, true, 22)) StartOrUnlock();
            if (Button(px, by + 6, 140, 44, "Back", true, false, 18)) Back();
        }

        // ------------------------------------------------------------------ armory
        void DrawShop()
        {
            var d = Progress.Data;
            float pw = Mathf.Min(VW - 40, 1220), px = (VW - pw) / 2, py = 24;
            Text(px, py, pw, 44, "The Armory", 34, Ink);
            Text(px + 260, py + 12, 500, 24, "Permanent upgrades, bought with gold found in the night.", 15, Muted, TextAnchor.UpperLeft, false);
            GoldLine(px + pw, py + 22, 20, d.gold, TextAnchor.MiddleRight);
            int cols = 4;
            float gap = 10, cw = (pw - gap * (cols - 1)) / cols, ch = 122;
            for (int i = 0; i < Data.Shop.Length; i++)
            {
                var it = Data.Shop[i];
                int rank = d.Rank(it.Id);
                bool maxed = rank >= it.Max;
                int price = it.Price(rank);
                bool afford = d.gold >= price;
                float x = px + (i % cols) * (cw + gap), y = py + 64 + (i / cols) * (ch + gap);
                bool old = GUI.enabled;
                GUI.enabled = !maxed && afford;
                if (GUI.Button(Sc(x, y, cw, ch), GUIContent.none, card) && !maxed && afford)
                {
                    d.gold -= price;
                    d.spent += price;
                    d.SetRank(it.Id, rank + 1);
                    Progress.Save();
                    root.Audio.Play("coin");
                }
                GUI.enabled = old;
                Icon(x + 12, y + 14, 44, it.Icon);
                Text(x + 66, y + 10, cw - 76, 24, it.Name, 18, Ink);
                Text(x + 66, y + 36, cw - 76, 44, it.Desc, 13, Muted, TextAnchor.UpperLeft, false, true);
                for (int k = 0; k < it.Max; k++)
                    Fill(x + 66 + k * 16, y + 88, 12, 12, k < rank ? Gold : new Color(0.25f, 0.12f, 0.17f));
                Text(x, y + 84, cw - 12, 24, maxed ? "MAX" : price + " gold", 15, maxed ? Gold : afford ? Gold : Crimson, TextAnchor.UpperRight);
            }
            float by = py + 64 + 4 * (ch + gap) + 10;
            if (Button(px, by, 140, 46, "Back", true, true, 18)) Back();
            if (Button(px + pw - 220, by, 220, 46, "Refund all", d.spent > 0, false, 17))
            {
                Confirm("Refund every armory upgrade?", () =>
                {
                    var dd = Progress.Data;
                    dd.gold += dd.spent;
                    dd.spent = 0;
                    dd.shop.Clear();
                    Progress.Save();
                    Show(Screen.Shop);
                }, Screen.Shop);
            }
        }

        // ------------------------------------------------------------------ options
        void DrawOptions()
        {
            var d = Progress.Data;
            float pw = 460, ph = 420, px = (VW - pw) / 2, py = (VH - ph) / 2;
            Panel(px, py, pw, ph);
            Text(px, py + 20, pw, 40, "Options", 30, Ink, TextAnchor.UpperCenter);
            float y = py + 80, bx = px + 40, bw = pw - 80;
            if (Button(bx, y, bw, 44, "Sound effects: " + (d.sound ? "ON" : "OFF"))) { d.sound = !d.sound; Progress.Save(); root.Audio.ApplySettings(); }
            if (Button(bx, y + 54, bw, 44, "Music: " + (d.music ? "ON" : "OFF"))) { d.music = !d.music; Progress.Save(); root.Audio.ApplySettings(); }
            if (Button(bx, y + 108, bw, 44, "Damage numbers: " + (d.dmgNums ? "ON" : "OFF"))) { d.dmgNums = !d.dmgNums; Progress.Save(); }
            Text(bx, y + 166, bw, 24, "Volume  " + Mathf.RoundToInt(d.volume * 100) + "%", 16, Ink);
            float v = GUI.HorizontalSlider(Sc(bx, y + 196, bw, 20), d.volume, 0, 1);
            if (Mathf.Abs(v - d.volume) > 0.001f) { d.volume = v; root.Audio.ApplySettings(); }
            if (Event.current.type == EventType.MouseUp) Progress.Save();
            if (optionsFrom == Screen.Title && Button(bx, y + 236, bw, 40, "Reset all progress", true, false, 16))
            {
                Confirm("Erase all progress and gold?", () =>
                {
                    Progress.Reset();
                    selected = Progress.Data.lastChar;
                    root.Audio.ApplySettings();
                    Show(Screen.Title);
                }, Screen.Options);
            }
            if (Button(px + pw / 2 - 80, py + ph - 64, 160, 46, "Back", true, true, 18)) { Progress.Save(); Back(); }
        }

        void DrawConfirm()
        {
            float pw = 520, ph = 200, px = (VW - pw) / 2, py = (VH - ph) / 2;
            Panel(px, py, pw, ph);
            Text(px + 20, py + 30, pw - 40, 60, confirmText, 20, Ink, TextAnchor.UpperCenter, true, true);
            if (Button(px + pw / 2 - 170, py + ph - 70, 160, 46, "Yes", true, true))
            {
                var cb = confirmYes;
                confirmYes = null;
                cb?.Invoke();
            }
            if (Button(px + pw / 2 + 10, py + ph - 70, 160, 46, "No")) Show(confirmFrom);
        }

        // ------------------------------------------------------------------ level-up and chest
        void OptionCard(float x, float y, float w, float h, Option o, int key, bool evo = false)
        {
            if (key >= 0) Text(x + 10, y + 8, 24, 24, (key + 1).ToString(), 15, Muted);
            Icon(x + 34, y + (h - 56) / 2, 56, o.icon);
            string name = o.name;
            Text(x + 104, y + 12, w - 120, 26, name, 20, evo ? Gold : Ink);
            if (o.kind == "weapon" || o.kind == "passive")
            {
                string tag = o.isNew ? "NEW" : "LV " + o.level;
                lbl.fontSize = Mathf.RoundToInt(20 * sc);
                float nameW = lbl.CalcSize(new GUIContent(name)).x / sc;
                Text(x + 104 + nameW + 10, y + 16, 80, 20, tag, 13, o.isNew ? Gold : Violet);
            }
            Text(x + 104, y + 40, w - 120, 40, o.desc ?? "", 14, Ink, TextAnchor.UpperLeft, false, true);
            if (!string.IsNullOrEmpty(o.hint)) Text(x + 104, y + h - 24, w - 120, 20, o.hint, 12, Violet, TextAnchor.UpperLeft, false);
        }

        void DrawLevelUp()
        {
            var g = G;
            var opts = g.levelOptions;
            float cw = 600, ch = 100, gap = 10;
            float total = 70 + opts.Count * (ch + gap) + 70;
            float px = (VW - cw - 40) / 2, py = Mathf.Max(10, (VH - total) / 2);
            Panel(px, py, cw + 40, total);
            Text(px, py + 16, cw + 40, 40, "Level up!", 32, Gold, TextAnchor.UpperCenter);
            for (int i = 0; i < opts.Count; i++)
            {
                float x = px + 20, y = py + 70 + i * (ch + gap);
                if (GUI.Button(Sc(x, y, cw, ch), GUIContent.none, card)) Choose(i);
                OptionCard(x, y, cw, ch, opts[i], i);
            }
            float by = py + total - 62;
            if (Button(px + 20, by, 200, 44, "Reroll (" + g.rerolls + ")", g.rerolls > 0, false, 16)) { g.Reroll(); guardUntil = Time.unscaledTime + 0.15f; }
            if (Button(px + cw + 20 - 200, by, 200, 44, "Skip (" + g.skips + ")", g.skips > 0, false, 16))
            {
                g.Skip();
                AfterModal();
            }
            Text(px, by + 12, cw + 40, 20, "1-4 to choose  ·  R to reroll", 12, Muted, TextAnchor.UpperCenter, false);
        }

        void DrawChest()
        {
            var r = chest;
            if (r == null) { Show(Screen.None); return; }
            bool evo = r.rewards.Exists(o => o.kind == "evolve");
            float cw = 600, ch = 100, gap = 10;
            int rows = Mathf.Max(1, r.rewards.Count);
            float total = 70 + rows * (ch + gap) + 120;
            float px = (VW - cw - 40) / 2, py = Mathf.Max(10, (VH - total) / 2);
            Panel(px, py, cw + 40, total);
            Text(px, py + 16, cw + 40, 40, evo ? "Evolution!" : "Treasure!", 32, Gold, TextAnchor.UpperCenter);
            if (r.rewards.Count == 0) Text(px, py + 100, cw + 40, 30, "The chest holds only gold.", 16, Muted, TextAnchor.UpperCenter, false);
            for (int i = 0; i < r.rewards.Count; i++)
            {
                var o = r.rewards[i];
                float x = px + 20, y = py + 70 + i * (ch + gap);
                bool isEvo = o.kind == "evolve";
                GUI.Box(Sc(x, y, cw, ch), GUIContent.none, isEvo ? cardSel : card);
                var shown = isEvo ? new Option { name = o.name, icon = o.icon, desc = o.desc, hint = o.from + " has evolved", kind = "evolve" } : o;
                OptionCard(x, y, cw, ch, shown, -1, isEvo);
            }
            float gy = py + 70 + rows * (ch + gap) + 6;
            GoldLine(px + (cw + 40) / 2 - 60, gy + 12, 18, r.gold);
            if (Button(px + (cw + 40) / 2 - 110, py + total - 62, 220, 46, "Continue", true, true, 18))
            {
                G.CloseChest();
                AfterModal();
            }
        }

        // ------------------------------------------------------------------ pause
        static string Pct(float v) => (v >= 1 ? "+" : "") + Mathf.RoundToInt((v - 1) * 100) + "%";

        void DrawPause()
        {
            var g = G;
            if (g.player == null) return;
            float pw = Mathf.Min(VW - 40, 1100), ph = 560, px = (VW - pw) / 2, py = (VH - ph) / 2;
            Panel(px, py, pw, ph);
            Text(px, py + 16, pw, 40, "Paused", 32, Ink, TextAnchor.UpperCenter);
            float colW = (pw - 80) / 3, top = py + 74;

            // build
            float x = px + 20, y = top;
            Text(x, y, colW, 24, "Build", 18, Gold);
            y += 32;
            foreach (var w in g.weapons)
            {
                Icon(x, y, 26, w.def.Icon);
                Text(x + 34, y + 3, colW - 120, 22, w.def.Name, 15, Ink, TextAnchor.UpperLeft, false);
                Text(x, y + 3, colW, 22, w.def.Evolved ? "EVOLVED" : "LV " + w.level + "/" + w.def.MaxLevel, 13, w.def.Evolved ? Gold : Violet, TextAnchor.UpperRight);
                y += 32;
            }
            foreach (var p in g.passives)
            {
                Icon(x, y, 26, p.def.Icon);
                Text(x + 34, y + 3, colW - 120, 22, p.def.Name, 15, Ink, TextAnchor.UpperLeft, false);
                Text(x, y + 3, colW, 22, "LV " + p.level + "/" + p.def.Max, 13, Violet, TextAnchor.UpperRight);
                y += 32;
            }

            // stats
            x = px + 40 + colW;
            y = top;
            Text(x, y, colW, 24, "Stats", 18, Gold);
            y += 32;
            var s = g.stats;
            var rows = new (string, string)[]
            {
                ("Health", Mathf.CeilToInt(g.player.hp) + " / " + g.player.maxHp), ("Recovery", s.recovery.ToString("0.0") + "/s"),
                ("Armor", s.armor.ToString("0")), ("Move speed", Pct(s.moveSpeed)), ("Might", Pct(s.might)), ("Area", Pct(s.area)),
                ("Speed", Pct(s.speed)), ("Duration", Pct(s.duration)), ("Amount", "+" + s.amount), ("Cooldown", Pct(s.cooldown)),
                ("Luck", Pct(s.luck)), ("Growth", Pct(s.growth)), ("Magnet", Pct(s.magnet)), ("Revivals", g.player.revivals.ToString()),
            };
            foreach (var (a, b) in rows)
            {
                Text(x, y, colW, 20, a, 14, Muted, TextAnchor.UpperLeft, false);
                Text(x, y, colW, 20, b, 14, Ink, TextAnchor.UpperRight);
                y += 23;
            }

            // evolutions
            x = px + 60 + colW * 2;
            y = top;
            Text(x, y, colW, 24, "Evolutions", 18, Gold);
            y += 32;
            foreach (var id in Data.BaseWeapons)
            {
                var def = Data.Weapons[id];
                if (def.EvolveInto == null) continue;
                var into = Data.Weapons[def.EvolveInto];
                var pas = Data.Passives[def.EvolvePassive];
                var w = g.OwnedWeapon(id);
                bool ready = w != null && w.level >= def.MaxLevel && g.OwnedPassive(pas.Id) != null;
                bool done = g.OwnedWeapon(into.Id) != null;
                float a = ready || done ? 1 : 0.45f;
                var c = new Color(1, 1, 1, a);
                var old = GUI.color;
                GUI.color = c;
                Icon(x, y, 22, def.Icon);
                Icon(x + 40, y, 22, pas.Icon);
                Icon(x + 84, y, 22, into.Icon);
                GUI.color = old;
                Text(x + 26, y + 2, 14, 20, "+", 14, new Color(Muted.r, Muted.g, Muted.b, a), TextAnchor.UpperCenter);
                Text(x + 66, y + 2, 18, 20, ">", 14, new Color(Muted.r, Muted.g, Muted.b, a), TextAnchor.UpperCenter);
                Text(x + 114, y + 3, colW - 114, 20, into.Name + (done ? "  (done)" : ""), 13, done || ready ? Gold : new Color(Ink.r, Ink.g, Ink.b, a), TextAnchor.UpperLeft, false);
                y += 28;
            }
            Text(x, y + 6, colW, 40, "Max a weapon, own its relic, then open a chest.", 12, Muted, TextAnchor.UpperLeft, false, true);

            float by = py + ph - 66;
            float cx = px + pw / 2;
            if (Button(cx - 330, by, 200, 46, "Resume", true, true, 18)) Resume();
            if (Button(cx - 100, by, 200, 46, "Options", true, false, 18)) { optionsFrom = Screen.Pause; Show(Screen.Options); }
            if (Button(cx + 130, by, 200, 46, "Abandon run", true, false, 18))
                Confirm("Abandon this run? You keep the gold you found.", () => G.Abandon(), Screen.Pause);
        }

        // ------------------------------------------------------------------ results
        void DrawEnd()
        {
            var r = result;
            if (r == null) { Show(Screen.Title); return; }
            float pw = 780, rowsH = 34 + r.weapons.Count * 30;
            float ph = 300 + rowsH, px = (VW - pw) / 2, py = Mathf.Max(10, (VH - ph) / 2);
            Panel(px, py, pw, ph);
            Text(px, py + 20, pw, 44, r.victory ? "Dawn breaks. You survived." : "The night claims you", 34, r.victory ? Gold : Crimson, TextAnchor.UpperCenter);
            string sub = r.hunter.FullName;
            var g = G;
            if (!r.victory && !string.IsNullOrEmpty(r.slainBy) && r.time > 0 && g.player != null && g.player.hp <= 0)
            {
                string art = r.slainBy.StartsWith("The ") ? "" : "AEIOU".IndexOf(r.slainBy[0]) >= 0 ? "an " : "a ";
                sub += "  ·  slain by " + art + r.slainBy;
            }
            Text(px, py + 68, pw, 24, sub, 16, Muted, TextAnchor.UpperCenter, false);

            float sw = (pw - 40) / 4, sy = py + 108;
            void Stat(int i, string v, string l, Color c)
            {
                float x = px + 20 + i * sw;
                Text(x, sy, sw, 34, v, 28, c, TextAnchor.UpperCenter);
                Text(x, sy + 36, sw, 20, l, 13, Muted, TextAnchor.UpperCenter, false);
            }
            Stat(0, M.FmtTime(r.time), "Survived", Ink);
            Stat(1, r.level.ToString(), "Level", Ink);
            Stat(2, M.FmtNum(r.kills), "Kills", Ink);
            Stat(3, r.gold.ToString(), r.bonus > 0 ? "Gold (+" + r.bonus + " dawn bonus)" : "Gold earned", Gold);

            float ty = sy + 80, tx = px + 30, tw = pw - 60;
            Fill(tx, ty + 28, tw, 1, new Color(0.45f, 0.14f, 0.22f));
            float[] colX = { tx + 34, tx + tw * 0.5f, tx + tw * 0.62f, tx + tw * 0.79f, tx + tw };
            Text(colX[0], ty, 200, 22, "Weapon", 13, Muted);
            Text(colX[1] - 60, ty, 60, 22, "Lv", 13, Muted, TextAnchor.UpperRight);
            Text(colX[2], ty, tw * 0.17f - 10, 22, "Damage", 13, Muted, TextAnchor.UpperRight);
            Text(colX[3], ty, tw * 0.1f, 22, "DPS", 13, Muted, TextAnchor.UpperRight);
            Text(colX[3], ty, tw * 0.21f, 22, "Kills", 13, Muted, TextAnchor.UpperRight);
            float y = ty + 36;
            foreach (var w in r.weapons)
            {
                Icon(tx, y - 2, 24, w.icon);
                Text(colX[0], y, 260, 22, w.name, 15, w.evolved ? Gold : Ink, TextAnchor.UpperLeft, false);
                Text(colX[1] - 60, y, 60, 22, w.evolved ? "EVO" : w.level.ToString(), 15, w.evolved ? Gold : Ink, TextAnchor.UpperRight);
                Text(colX[2], y, tw * 0.17f - 10, 22, M.FmtNum(w.dmg), 15, Ink, TextAnchor.UpperRight, false);
                Text(colX[3], y, tw * 0.1f, 22, M.FmtNum(w.dps), 15, Ink, TextAnchor.UpperRight, false);
                Text(colX[3], y, tw * 0.21f, 22, M.FmtNum(w.kills), 15, Ink, TextAnchor.UpperRight, false);
                y += 30;
            }

            float by = py + ph - 68;
            if (Button(px + pw / 2 - 230, by, 220, 48, "Hunt again", true, true, 19)) StartRun(r.hunter.Id);
            if (Button(px + pw / 2 + 10, by, 220, 48, "Main menu", true, false, 19))
            {
                root.QuitToMenu();
                Show(Screen.Title);
            }
        }

        // ------------------------------------------------------------------ HUD
        Vector2 ToScreen(Vector3 world)
        {
            var cam = root.World.Cam;
            var p = cam.WorldToScreenPoint(world);
            return new Vector2(p.x / sc, (UnityEngine.Screen.height - p.y) / sc);
        }

        void Slot(float x, float y, float s, string icon, string lvl, bool gold)
        {
            GUI.Box(Sc(x, y, s, s), GUIContent.none, gold ? cardSel : slotStyle);
            if (icon == null) return;
            Icon(x + 3, y + 3, s - 6, icon);
            if (lvl != null) Text(x, y + s - 14, s - 2, 14, lvl, 11, gold ? Gold : Color.white, TextAnchor.UpperRight);
        }

        void DrawHud(Game g)
        {
            var p = g.player;
            var cam = root.World.Cam;
            bool playing = g.state == GameState.Play || g.state == GameState.LevelUp || g.state == GameState.Chest || g.state == GameState.Paused;

            // full-screen tints
            if (g.state == GameState.Won) Fill(0, 0, VW, VH, new Color(1f, 0.78f, 0.55f, Mathf.Clamp(1 - g.endT / 3.2f, 0, 0.35f)));
            if (g.flash > 0) Fill(0, 0, VW, VH, new Color(1, 1, 0.94f, g.flash * 0.7f));
            if (p.flash > 0) Fill(0, 0, VW, VH, new Color(0.8f, 0, 0.12f, 0.18f));

            // floating damage numbers
            foreach (var t in root.Texts)
            {
                var sp = ToScreen(WorldView.W(t.x, t.y, 1.4f));
                float a = Mathf.Min(1, t.life / t.max * 2);
                Text(sp.x - 60, sp.y - 12, 120, 24, t.text, t.important ? 17 : 14, new Color(t.color.r, t.color.g, t.color.b, a), TextAnchor.MiddleCenter);
            }

            // player health bar under the hunter
            if (playing)
            {
                var hp = ToScreen(WorldView.W(p.x, p.y, 0) + new Vector3(0, 0, -0.6f));
                float bw = 52;
                Fill(hp.x - bw / 2 - 2, hp.y - 2, bw + 4, 10, Color.black);
                Fill(hp.x - bw / 2, hp.y, bw, 6, new Color(0.23f, 0.04f, 0.08f));
                Fill(hp.x - bw / 2, hp.y, bw * Mathf.Clamp01(p.hp / p.maxHp), 6, new Color(0.88f, 0.16f, 0.25f));
            }
            // health bars on wounded elites
            foreach (var e in g.enemies)
            {
                if (e.dead || !e.elite || e.hp >= e.maxHp) continue;
                var ep = ToScreen(WorldView.W(e.x, e.y, 0) + new Vector3(0, 0, -0.8f));
                float bw = 44;
                Fill(ep.x - bw / 2 - 1, ep.y - 1, bw + 2, 6, Color.black);
                Fill(ep.x - bw / 2, ep.y, bw * Mathf.Clamp01(e.hp / e.maxHp), 4, Gold);
            }

            // XP bar
            Fill(0, 0, VW, 20, new Color(0.04f, 0.02f, 0.06f));
            float f = Mathf.Clamp01(g.xp / Mathf.Max(1, g.xpNext));
            Fill(2, 2, (VW - 4) * f, 16, new Color(0.25f, 0.5f, 0.92f));
            Fill(2, 2, (VW - 4) * f, 6, new Color(0.45f, 0.78f, 1f));
            Fill(0, 20, VW, 2, new Color(0.23f, 0.1f, 0.16f));
            Text(0, 1, VW - 8, 18, "LV " + g.level, 13, Color.white, TextAnchor.MiddleRight);

            // timer
            Text(0, 26, VW, 40, M.FmtTime(g.time), 32, g.bossSpawned ? new Color(1, 0.31f, 0.38f) : Color.white, TextAnchor.MiddleCenter);
            if (!g.bossSpawned && Game.BOSS_TIME - g.time < 60)
                Text(0, 64, VW, 20, "Something stirs...", 14, new Color(1, 0.5f, 0.56f), TextAnchor.MiddleCenter);

            // kills and gold, with the pause button beside them
            pauseRect = new Rect(VW - 50, 30, 40, 40);
            Text(VW - 360, 30, 300, 22, M.FmtNum(g.kills) + " kills", 16, Ink, TextAnchor.MiddleRight);
            GoldLine(VW - 60, 64, 16, Mathf.FloorToInt(g.gold), TextAnchor.MiddleRight);
            if (screen == Screen.None && g.state == GameState.Play && Button(pauseRect.x, pauseRect.y, pauseRect.width, pauseRect.height, "II", true, false, 16)) Pause();

            // weapon and relic slots
            float sz = 34, pad = 4, x0 = 10, y0 = 28;
            for (int i = 0; i < Game.MAX_SLOTS; i++)
            {
                var w = i < g.weapons.Count ? g.weapons[i] : null;
                Slot(x0 + i * (sz + pad), y0, sz, w?.def.Icon, w == null ? null : w.def.Evolved ? "MAX" : w.level.ToString(), w != null && w.def.Evolved);
            }
            for (int i = 0; i < Game.MAX_SLOTS; i++)
            {
                var pa = i < g.passives.Count ? g.passives[i] : null;
                Slot(x0 + i * (sz + pad), y0 + sz + pad + 2, sz, pa?.def.Icon, pa?.level.ToString(), false);
            }

            // boss bar
            if (g.boss != null && !g.boss.dead)
            {
                float bw = Mathf.Min(620, VW * 0.8f), bx = (VW - bw) / 2, by = VH - 46;
                Fill(bx - 3, by - 3, bw + 6, 22, Color.black);
                Fill(bx, by, bw, 16, new Color(0.23f, 0.04f, 0.08f));
                float k = Mathf.Clamp01(g.boss.hp / g.boss.maxHp);
                Fill(bx, by, bw * k, 16, Crimson);
                Fill(bx, by, bw * k, 5, new Color(1, 0.38f, 0.44f));
                Text(0, by - 30, VW, 24, "THE DUSK SOVEREIGN", 16, Gold, TextAnchor.MiddleCenter);
            }

            // arrows toward chests that are off screen
            if (playing)
            {
                var ps = ToScreen(WorldView.W(p.x, p.y, 0.5f));
                foreach (var k in g.pickups)
                {
                    if (k.dead || k.type != PickupType.Chest) continue;
                    var cs = ToScreen(WorldView.W(k.x, k.y, 0.5f));
                    if (cs.x > 20 && cs.x < VW - 20 && cs.y > 90 && cs.y < VH - 20) continue;
                    var dir = cs - ps;
                    float a = Mathf.Atan2(dir.y, dir.x);
                    float m = 40;
                    float hw = VW / 2 - m, hh = VH / 2 - m;
                    float t = Mathf.Min(hw / Mathf.Max(1e-4f, Mathf.Abs(Mathf.Cos(a))), hh / Mathf.Max(1e-4f, Mathf.Abs(Mathf.Sin(a))));
                    var at = new Vector2(VW / 2 + Mathf.Cos(a) * t, VH / 2 + Mathf.Sin(a) * t);
                    var pivot = new Vector2(at.x * sc, at.y * sc);
                    var saved = GUI.matrix;
                    GUIUtility.RotateAroundPivot(a * Mathf.Rad2Deg, pivot);
                    Tex(at.x + 4, at.y - 10, 20, 20, arrowTex, Gold);
                    GUI.matrix = saved;
                    float pulse = 1 + Mathf.Sin(Time.unscaledTime * 6) * 0.08f;
                    Text(at.x - 40, at.y - 10, 80, 20, "CHEST", 11 * pulse, Gold, TextAnchor.MiddleCenter);
                }
            }

            // banner
            if (screen == Screen.None && Time.unscaledTime < bannerUntil && !string.IsNullOrEmpty(bannerText))
            {
                float age = Time.unscaledTime - bannerStart, left = bannerUntil - Time.unscaledTime;
                float a = Mathf.Clamp01(age * 4) * Mathf.Clamp01(left * 2);
                Text(0, VH * 0.26f, VW, 60, bannerText, bannerBig ? 44 : 28, new Color(bannerBig ? 1 : 0.95f, bannerBig ? 0.82f : 0.92f, bannerBig ? 0.25f : 0.85f, a), TextAnchor.MiddleCenter);
            }

            // touch / drag joystick
            if (joy)
            {
                Tex(joyOrigin.x - JoyR, joyOrigin.y - JoyR, JoyR * 2, JoyR * 2, ringTex, new Color(1, 1, 1, 0.4f));
                var k = joyOrigin + joyDelta * JoyR;
                Tex(k.x - 20, k.y - 20, 40, 40, dotTex, new Color(1, 1, 1, 0.35f));
            }
        }
    }
}
