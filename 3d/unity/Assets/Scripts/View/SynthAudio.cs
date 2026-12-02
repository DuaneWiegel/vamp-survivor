// Crimson Vigil 3D: every sound effect and the music loop are synthesised into AudioClips at start-up,
// mirroring the WebAudio code of the 2D version (src/audio.js). No audio files.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace CrimsonVigil.View
{
    public sealed class SynthAudio : MonoBehaviour
    {
        const int SR = 44100;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, float> last = new Dictionary<string, float>();
        readonly List<AudioSource> voices = new List<AudioSource>();
        AudioSource music;
        AudioClip musicClip;
        int nextVoice;
        static readonly System.Random noiseRng = new System.Random(7);

        static readonly Dictionary<string, float> Gap = new Dictionary<string, float>
        {
            ["hit"] = 0.045f, ["gem"] = 0.035f, ["bolt"] = 0.07f, ["slash"] = 0.08f, ["dagger"] = 0.06f, ["zap"] = 0.09f,
            ["throw"] = 0.09f, ["hurt"] = 0.12f, ["axe"] = 0.09f, ["splash"] = 0.1f, ["break"] = 0.1f,
        };

        // ------------------------------------------------------------------ synthesis primitives
        sealed class Buf
        {
            public float[] d;
            public Buf(float seconds) { d = new float[Mathf.CeilToInt(seconds * SR)]; }

            public void Tone(string type, float f0, float f1, float dur, float vol, float when = 0)
            {
                int start = (int)(when * SR), n = (int)((dur + 0.02f) * SR);
                double phase = 0;
                for (int i = 0; i < n && start + i < d.Length; i++)
                {
                    float t = i / (float)SR;
                    float k = Mathf.Clamp01(t / dur);
                    float f = f0 == f1 ? f0 : f0 * Mathf.Pow(Mathf.Max(20, f1) / f0, k);
                    phase += f / SR;
                    double p = phase - Math.Floor(phase);
                    float s;
                    switch (type)
                    {
                        case "square": s = p < 0.5 ? 1 : -1; break;
                        case "sawtooth": s = (float)(2 * p - 1); break;
                        case "triangle": s = (float)(1 - 4 * Math.Abs(p - 0.5)); break;
                        default: s = Mathf.Sin((float)(p * Math.PI * 2)); break;
                    }
                    // exponential attack (8 ms) and decay to silence, like the WebAudio ramps
                    float env = t < 0.008f ? Mathf.Lerp(0.0001f, vol, t / 0.008f) : vol * Mathf.Pow(0.0001f / vol, Mathf.Clamp01((t - 0.008f) / Mathf.Max(0.001f, dur - 0.008f)));
                    if (t > dur) env = 0;
                    d[start + i] += s * env;
                }
            }

            public void Noise(float dur, float vol, float cutoff, float when = 0)
            {
                int start = (int)(when * SR), n = (int)(dur * SR);
                float rc = 1f / (2 * Mathf.PI * cutoff), dt = 1f / SR, a = dt / (rc + dt);
                float y = 0;
                for (int i = 0; i < n && start + i < d.Length; i++)
                {
                    float x = (float)(noiseRng.NextDouble() * 2 - 1);
                    y += a * (x - y);
                    float t = i / (float)SR;
                    float env = vol * Mathf.Pow(0.0001f / vol, t / dur);
                    d[start + i] += y * env * 1.6f;
                }
            }

            public AudioClip Clip(string name, float gain = 1f)
            {
                for (int i = 0; i < d.Length; i++) d[i] = Mathf.Clamp(d[i] * gain, -1, 1);
                var c = AudioClip.Create(name, d.Length, 1, SR, false);
                c.SetData(d, 0);
                return c;
            }
        }

        void Awake()
        {
            for (int i = 0; i < 12; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0;
                voices.Add(src);
            }
            music = gameObject.AddComponent<AudioSource>();
            music.loop = true;
            music.playOnAwake = false;
            Build();
            ApplySettings();
        }

        void Add(string name, float len, Action<Buf> fn)
        {
            var b = new Buf(len);
            fn(b);
            clips[name] = b.Clip(name, 2.2f);
        }

        void Build()
        {
            Add("hit", 0.08f, b => b.Tone("square", 260, 90, 0.05f, 0.04f));
            Add("gem", 0.1f, b => b.Tone("sine", 1000, 1500, 0.06f, 0.05f));
            Add("bolt", 0.12f, b => b.Tone("triangle", 700, 300, 0.08f, 0.05f));
            Add("slash", 0.12f, b => b.Noise(0.09f, 0.12f, 2600));
            Add("dagger", 0.07f, b => b.Tone("square", 1200, 700, 0.04f, 0.025f));
            Add("axe", 0.14f, b => b.Tone("sawtooth", 220, 140, 0.1f, 0.04f));
            Add("zap", 0.2f, b => { b.Noise(0.16f, 0.2f, 5000); b.Tone("square", 1400, 200, 0.12f, 0.05f); });
            Add("throw", 0.12f, b => b.Tone("sine", 500, 900, 0.08f, 0.05f));
            Add("splash", 0.2f, b => { b.Noise(0.15f, 0.08f, 1800); b.Tone("sine", 600, 200, 0.1f, 0.03f); });
            Add("break", 0.25f, b => { b.Noise(0.2f, 0.14f, 1400); b.Tone("triangle", 300, 120, 0.15f, 0.05f); });
            Add("hurt", 0.2f, b => b.Tone("sawtooth", 220, 70, 0.16f, 0.09f));
            Add("levelup", 0.5f, b => { float[] f = { 523, 659, 784, 1047 }; for (int i = 0; i < f.Length; i++) b.Tone("triangle", f[i], f[i], 0.18f, 0.09f, i * 0.07f); });
            Add("select", 0.12f, b => b.Tone("triangle", 660, 990, 0.09f, 0.08f));
            Add("chest", 0.8f, b => { float[] f = { 392, 523, 659, 784, 1047, 1319 }; for (int i = 0; i < f.Length; i++) b.Tone("triangle", f[i], f[i], 0.22f, 0.08f, i * 0.09f); });
            Add("heal", 0.22f, b => b.Tone("sine", 520, 880, 0.18f, 0.08f));
            Add("coin", 0.15f, b => { b.Tone("square", 1320, 1320, 0.05f, 0.035f); b.Tone("square", 1760, 1760, 0.08f, 0.035f, 0.05f); });
            Add("boom", 0.7f, b => { b.Noise(0.6f, 0.5f, 900); b.Tone("sine", 120, 40, 0.5f, 0.2f); });
            Add("death", 1.0f, b => { float[] f = { 392, 330, 262, 196 }; for (int i = 0; i < f.Length; i++) b.Tone("sawtooth", f[i], f[i] * 0.98f, 0.3f, 0.07f, i * 0.18f); });
            Add("boss", 1.5f, b => { b.Tone("sawtooth", 80, 60, 1.4f, 0.15f); b.Tone("sawtooth", 120, 90, 1.4f, 0.1f); });
            Add("win", 1.2f, b => { float[] f = { 523, 659, 784, 1047, 784, 1047, 1319 }; for (int i = 0; i < f.Length; i++) b.Tone("triangle", f[i], f[i], 0.3f, 0.09f, i * 0.13f); });
            Add("evolve", 0.6f, b => { float[] f = { 262, 330, 392, 523, 659, 784, 1047 }; for (int i = 0; i < f.Length; i++) b.Tone("square", f[i], f[i], 0.15f, 0.05f, i * 0.06f); });
            Add("click", 0.05f, b => b.Tone("square", 880, 880, 0.03f, 0.03f));
            musicClip = BuildMusic();
        }

        // A dark minor arpeggio over a slow bass line: Dm - Bb - C - A at 112 bpm, rendered as one loop.
        static AudioClip BuildMusic()
        {
            float spb = 60f / 112f / 4f;
            int[][] prog = { new[] { 50, 53, 57, 62 }, new[] { 46, 50, 53, 58 }, new[] { 48, 52, 55, 60 }, new[] { 45, 49, 52, 57 } };
            int[] arp = { 0, 1, 2, 3, 2, 1, 2, 3 };
            Func<int, float> mtof = m => 440f * Mathf.Pow(2, (m - 69) / 12f);
            int steps = 16 * prog.Length;
            var b = new Buf(steps * spb + 1f);
            for (int step = 0; step < steps; step++)
            {
                int s = step % 16;
                var chord = prog[step / 16];
                float when = step * spb;
                if (s % 2 == 0) { float f = mtof(chord[arp[(s / 2) % 8]] + 12); b.Tone("triangle", f, f, spb * 1.8f, 0.05f, when); }
                if (s == 0 || s == 8) { float f = mtof(chord[0] - 12); b.Tone("sawtooth", f, f, spb * 7, 0.06f, when); }
                if (s == 4 || s == 12) b.Tone("sine", 70, 40, 0.12f, 0.08f, when);
            }
            // fold the tail of the last notes back onto the start so the loop is seamless
            int loopLen = Mathf.RoundToInt(steps * spb * SR);
            var loop = new float[loopLen];
            for (int i = 0; i < b.d.Length; i++) loop[i % loopLen] += b.d[i];
            for (int i = 0; i < loop.Length; i++) loop[i] = Mathf.Clamp(loop[i] * 2.2f, -1, 1);
            var c = AudioClip.Create("music", loop.Length, 1, SR, false);
            c.SetData(loop, 0);
            return c;
        }

        public void ApplySettings()
        {
            var d = Progress.Data;
            float master = d.volume;
            foreach (var v in voices) v.volume = d.sound ? 0.5f * master : 0;
            music.volume = d.music ? 0.22f * master : 0;
        }

        public void Play(string name)
        {
            if (!Progress.Data.sound) return;
            if (!clips.TryGetValue(name, out var clip)) return;
            float now = Time.unscaledTime;
            if (Gap.TryGetValue(name, out float gap) && last.TryGetValue(name, out float t) && now - t < gap) return;
            last[name] = now;
            var src = voices[nextVoice];
            nextVoice = (nextVoice + 1) % voices.Count;
            src.pitch = name == "gem" ? UnityEngine.Random.Range(0.92f, 1.18f) : name == "hit" ? UnityEngine.Random.Range(0.9f, 1.1f) : 1f;
            src.PlayOneShot(clip);
        }

        public void StartMusic()
        {
            if (music.isPlaying) return;
            music.clip = musicClip;
            music.Play();
        }

        public void StopMusic() => music.Stop();
    }
}
