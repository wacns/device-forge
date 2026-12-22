using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace DeviceForge.Client.UI
{
    /// <summary>
    /// The procedural sound bank (GAME_DESIGN §14.6). A small synth (sine/square/saw/triangle oscillators,
    /// noise, ADSR, one-pole low-pass, a state-variable band-pass, FM bells and a short feedback-delay reverb)
    /// renders every UI sound into a float buffer at load, then into an AudioClip. Nothing is loaded from disk.
    ///
    /// Entry points: <see cref="Get"/> (also wired to <see cref="Sfx.Clip"/>), <see cref="SetChime(int[])"/>
    /// (the player's 4-note company chime), <see cref="SetMusicVolume"/> (the music bus), and the pure
    /// <see cref="RenderSamples"/> / <see cref="RenderPadSamples"/> for tests.
    /// UI clips render on the main thread at Attach; coin, chime, fanfare and the ambient pad render on a worker
    /// thread (stored from the music driver a moment later), so startup stays cheap. The pad fades in when ready.
    /// </summary>
    public static partial class Synth
    {
        public const int Rate = 44100;

        /// <summary>Music source volume at full sound volume and a full music bus (it follows Sfx.Volume automatically).</summary>
        public const float MusicBase = 0.12f;

        /// <summary>Every clip name the bank renders (the names Sfx plays).</summary>
        public static readonly string[] Names = { "click", "tick", "solder", "stamp", "thump", "coin", "fanfare", "chime", "error", "whoosh", "toast" };

        /// <summary>The chime's 8 notes: a major pentatonic over two octaves (§11). Steps index into this.</summary>
        public static readonly string[] ChimeNoteNames = { "C", "D", "E", "G", "A", "C'", "D'", "E'" };
        public const int ChimeNoteCount = 8;
        public static readonly int[] DefaultChime = { 0, 2, 3, 5 };
        static readonly float[] ChimeHz = { 523.25f, 587.33f, 659.26f, 783.99f, 880.00f, 1046.50f, 1174.66f, 1318.51f };

        static readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        static bool _attached;
        static int[] _chime = { 0, 2, 3, 5 };
        static AudioSource _music;
        static float _musicLevel = 1f;
        static volatile float[] _padData;
        static volatile string _padError;

        /// <summary>Milliseconds the one-shot clips took to render at startup (the pad renders in the background).</summary>
        public static float RenderMs { get; private set; }

        /// <summary>The music bus level, 0..1 (default 1).</summary>
        public static float MusicVolume => _musicLevel;

        /// <summary>The player's current chime steps (4 indices into <see cref="ChimeNoteNames"/>).</summary>
        public static int[] Chime => (int[])_chime.Clone();

        /// <summary>Clips needed in the first second (UI feedback): rendered on the main thread at Attach.</summary>
        static readonly string[] Immediate = { "click", "tick", "solder", "stamp", "thump", "error", "whoosh", "toast" };

        /// <summary>Clips for later moments: rendered on the worker before the pad, stored by the music driver.</summary>
        static readonly string[] Deferred = { "coin", "chime", "fanfare" };

        static readonly System.Collections.Concurrent.ConcurrentQueue<KeyValuePair<string, float[]>> _ready =
            new System.Collections.Concurrent.ConcurrentQueue<KeyValuePair<string, float[]>>();
        static volatile int _chimeVersion;
        static int _workerChimeVersion;

        static partial void AttachBank()
        {
            if (_attached) return;
            _attached = true;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            foreach (var n in Immediate) RenderAndStore(n);
            Sfx.Clip = Get;
            RenderMs = (float)sw.Elapsed.TotalMilliseconds;
            bool background = false;
            try { StartMusic(); background = true; }
            catch (Exception e) { Debug.LogWarning("Synth: ambient pad not started: " + e.Message); }
            if (!background) foreach (var n in Deferred) RenderAndStore(n);
            Debug.Log("Synth: rendered " + _clips.Count + " clips in " + RenderMs.ToString("0") + " ms; "
                      + (background ? "coin, chime, fanfare and the ambient pad render in the background." : "no ambient pad."));
        }

        static void RenderAndStore(string n)
        {
            try { Store(n, RenderSamples(n)); }
            catch (Exception e) { Debug.LogWarning("Synth: could not render '" + n + "': " + e.Message); }
        }

        /// <summary>The clip for a sound name, or null.</summary>
        public static AudioClip Get(string name)
        {
            if (name == null) return null;
            return _clips.TryGetValue(name, out var c) ? c : null;
        }

        /// <summary>Sets the separate music bus, 0..1 (default 1). Source volume = MusicBase x level x Sfx.Volume, eased; Sfx.Volume is polled, so do not pass it here.</summary>
        public static void SetMusicVolume(float v)
        {
            _musicLevel = Mathf.Clamp01(v);
        }

        /// <summary>
        /// Sets the company's 4-note chime (indices 0..7 into <see cref="ChimeNoteNames"/>) and re-renders it.
        /// Null or empty brings the standard tune back.
        /// </summary>
        public static void SetChime(int[] steps)
        {
            if (steps == null || steps.Length < 4) steps = DefaultChime;
            var s = new int[4];
            for (int i = 0; i < 4; i++) s[i] = Mathf.Clamp(steps[i], 0, ChimeNoteCount - 1);
            bool same = true;
            for (int i = 0; i < 4; i++) if (s[i] != _chime[i]) same = false;
            if (same) return;   // rendered already, or on its way from the worker
            _chime = s;
            _chimeVersion++; // a chime still rendering on the worker is now stale and will be dropped
            if (_attached) Store("chime", RenderChime(s));
        }

        public static void SetChime(int a, int b, int c, int d) { SetChime(new[] { a, b, c, d }); }

        /// <summary>One key of the chime, rendered the first time it is asked for (the chime editor warms all eight).</summary>
        public static string Note(int step)
        {
            step = Mathf.Clamp(step, 0, ChimeNoteCount - 1);
            string name = "note" + step;
            if (_attached && !_clips.ContainsKey(name)) Store(name, RenderNote(step));
            return name;
        }

        /// <summary>Renders one named sound to mono samples at <see cref="Rate"/> (pure: no Unity calls).</summary>
        public static float[] RenderSamples(string name)
        {
            switch (name)
            {
                case "click": return RenderClick();
                case "tick": return RenderTick();
                case "solder": return RenderSolder();
                case "stamp": return RenderStamp();
                case "thump": return RenderThump();
                case "coin": return RenderCoin();
                case "fanfare": return RenderFanfare();
                case "chime": return RenderChime(_chime);
                case "error": return RenderError();
                case "whoosh": return RenderWhoosh();
                case "toast": return RenderToast();
                default: return null;
            }
        }

        static void Store(string name, float[] data)
        {
            if (data == null || data.Length == 0) return;
            var clip = AudioClip.Create("synth_" + name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            if (_clips.TryGetValue(name, out var old) && old != null) UnityEngine.Object.Destroy(old);
            _clips[name] = clip;
        }

        // ------------------------------------------------------------------ music bed

        static void StartMusic()
        {
            var go = new GameObject("Synth.Music");
            UnityEngine.Object.DontDestroyOnLoad(go);
            _music = go.AddComponent<AudioSource>();
            _music.playOnAwake = false;
            _music.loop = true;
            _music.volume = 0f;
            _music.spatialBlend = 0f;
            _music.priority = 200;
            go.AddComponent<SynthMusicDriver>();

            // The scene is built from code and has no listener: without one nothing is audible.
            if (UnityEngine.Object.FindAnyObjectByType<AudioListener>() == null)
            {
                var cam = Camera.main;
                (cam != null ? cam.gameObject : go).AddComponent<AudioListener>();
            }

            _workerChimeVersion = _chimeVersion;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                foreach (var n in Deferred)
                {
                    try { _ready.Enqueue(new KeyValuePair<string, float[]>(n, RenderSamples(n))); }
                    catch (Exception e) { _padError = n + ": " + e.Message; }
                }
                try { _padData = RenderPadSamples(); }
                catch (Exception e) { _padError = "pad: " + e.Message; }
            });
        }

        /// <summary>
        /// Runs on the music GameObject (main thread): stores clips the worker finished, creates the pad clip
        /// when it is ready, fades it in, and follows the volumes.
        /// </summary>
        internal static void DriveMusic(ref float fade, ref float vol, float dt)
        {
            while (_ready.TryDequeue(out var kv))
            {
                if (kv.Key == "chime" && _workerChimeVersion != _chimeVersion) continue; // SetChime got there first
                try { Store(kv.Key, kv.Value); }
                catch (Exception e) { Debug.LogWarning("Synth: could not store '" + kv.Key + "': " + e.Message); }
            }
            if (_music == null) return;
            if (_music.clip == null)
            {
                var d = _padData;
                if (d != null)
                {
                    _padData = null;
                    var clip = AudioClip.Create("synth_pad", d.Length, 1, Rate, false);
                    clip.SetData(d, 0);
                    _music.clip = clip;
                    _music.volume = 0f;
                    _music.Play();
                }
                else if (_padError != null)
                {
                    Debug.LogWarning("Synth: ambient pad failed: " + _padError);
                    _padError = null;
                }
                return;
            }
            fade = Mathf.Min(1f, fade + dt / 4f);
            float target = MusicBase * _musicLevel * Mathf.Clamp01(Sfx.Volume);
            vol += (target - vol) * (1f - Mathf.Exp(-dt * 6f));
            float f = fade * fade * (3f - 2f * fade);
            _music.volume = vol * f;
        }

        // ------------------------------------------------------------------ primitives

        const float Dt = 1f / Rate;
        const float TwoPi = 6.28318530718f;
        const int TableSize = 4096;
        static readonly float[] SinT = BuildSin();

        static float[] BuildSin()
        {
            var t = new float[TableSize + 1];
            for (int i = 0; i <= TableSize; i++) t[i] = (float)Math.Sin(2.0 * Math.PI * i / TableSize);
            return t;
        }

        /// <summary>sin(2 pi c) for c in [0, 1) (table, linear interpolation).</summary>
        static float SnU(float c)
        {
            float x = c * TableSize;
            int i = (int)x;
            float f = x - i;
            i &= TableSize - 1;
            return SinT[i] + (SinT[i + 1] - SinT[i]) * f;
        }

        /// <summary>sin(2 pi c) for any c.</summary>
        static float Sn(float c)
        {
            int k = (int)c;
            if (c < k) k--;
            return SnU(c - k);
        }

        static void Wrap(ref float ph, float inc)
        {
            ph += inc;
            if (ph >= 1f) ph -= 1f;
        }

        static float Tri(float ph) => ph < 0.5f ? 4f * ph - 1f : 3f - 4f * ph;

        static float Blep(float t, float dt)
        {
            if (t < dt) { t /= dt; return t + t - t * t - 1f; }
            if (t > 1f - dt) { t = (t - 1f) / dt; return t * t + t + t + 1f; }
            return 0f;
        }

        /// <summary>Band-limited (PolyBLEP) saw.</summary>
        static float Saw(float ph, float dt) => 2f * ph - 1f - Blep(ph, dt);

        /// <summary>Band-limited (PolyBLEP) square.</summary>
        static float Square(float ph, float dt)
        {
            float v = ph < 0.5f ? 1f : -1f;
            v += Blep(ph, dt);
            float p2 = ph + 0.5f;
            if (p2 >= 1f) p2 -= 1f;
            v -= Blep(p2, dt);
            return v;
        }

        static float Smooth(float x)
        {
            x = x < 0f ? 0f : x > 1f ? 1f : x;
            return x * x * (3f - 2f * x);
        }

        static float Flush(float z) => z > -1e-20f && z < 1e-20f ? 0f : z;

        /// <summary>Raised-cosine attack: 0 at t=0, 1 at t=a, smooth both ends (no clicks).</summary>
        static float Att(float t, float a) => t <= 0f ? 0f : t >= a ? 1f : 0.5f - 0.5f * (float)Math.Cos(Math.PI * t / a);

        static float Dec(float t, float tau) => t <= 0f ? 1f : (float)Math.Exp(-t / tau);

        /// <summary>A percussive hit starting at t=0: smooth attack, exponential decay.</summary>
        static float Hit(float t, float a, float tau) => t <= 0f ? 0f : Att(t, a) * Dec(t, tau);

        /// <summary>ADSR level at t for a note held until 'gate' (continuous at the release point).</summary>
        static float Adsr(float t, float a, float d, float s, float gate, float r)
        {
            if (t <= 0f) return 0f;
            float u = t < gate ? t : gate;
            float lvl = u < a ? Att(u, a) : s + (1f - s) * (float)Math.Exp(-(u - a) / d);
            if (t > gate) lvl *= (float)Math.Exp(-(t - gate) / r);
            return lvl;
        }

        static float Coef(float hz)
        {
            if (hz > Rate * 0.45f) hz = Rate * 0.45f;
            return 1f - (float)Math.Exp(-TwoPi * hz / Rate);
        }

        static float[] Buf(float seconds) => new float[(int)(seconds * Rate)];

        /// <summary>xorshift32 noise, seeded per sound so every run renders the same clips.</summary>
        struct Rng
        {
            uint _s;
            public Rng(uint seed) { _s = seed * 2654435761u + 0x9E3779B9u; if (_s == 0) _s = 1; }
            public float Next()
            {
                _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5;
                return (_s >> 8) * (1f / 8388608f) - 1f;
            }
            public float U() => (Next() + 1f) * 0.5f;
        }

        /// <summary>One-pole low-pass. High-pass is x - Run(x).</summary>
        struct Lp
        {
            public float Z;
            public float Run(float x, float a)
            {
                Z += a * (x - Z);
                Z = Flush(Z);
                return Z;
            }
        }

        /// <summary>A short feedback-delay reverb: 4 damped combs into 2 allpasses.</summary>
        sealed class Verb
        {
            static readonly int[] CombLen = { 1051, 1213, 1361, 1489 };
            static readonly int[] ApLen = { 347, 113 };
            readonly float[][] _c = new float[4][];
            readonly int[] _ci = new int[4];
            readonly float[] _cz = new float[4];
            readonly float[][] _a = new float[2][];
            readonly int[] _ai = new int[2];
            readonly float _fb, _damp;

            public Verb(float room, float fb, float damp)
            {
                _fb = fb; _damp = damp;
                for (int k = 0; k < 4; k++) _c[k] = new float[Math.Max(16, (int)(CombLen[k] * room))];
                for (int k = 0; k < 2; k++) _a[k] = new float[Math.Max(8, (int)(ApLen[k] * room))];
            }

            public float Run(float x)
            {
                float input = x * 0.25f, sum = 0f;
                for (int k = 0; k < 4; k++)
                {
                    var buf = _c[k];
                    int i = _ci[k];
                    float o = buf[i];
                    float z = Flush(o * (1f - _damp) + _cz[k] * _damp);
                    _cz[k] = z;
                    buf[i] = Flush(input + z * _fb);
                    if (++i >= buf.Length) i = 0;
                    _ci[k] = i;
                    sum += o;
                }
                for (int k = 0; k < 2; k++)
                {
                    var buf = _a[k];
                    int i = _ai[k];
                    float bo = buf[i];
                    buf[i] = Flush(sum + bo * 0.5f);
                    sum = bo - sum;
                    if (++i >= buf.Length) i = 0;
                    _ai[k] = i;
                }
                return sum;
            }
        }

        /// <summary>Adds a reverb send to the buffer in place (the dry signal is kept).</summary>
        static void AddVerb(float[] b, float mix, float room, float fb, float damp)
        {
            var v = new Verb(room, fb, damp);
            for (int i = 0; i < b.Length; i++) b[i] += mix * v.Run(b[i]);
        }

        static void LowPass(float[] b, float hz)
        {
            var lp = new Lp();
            float a = Coef(hz);
            for (int i = 0; i < b.Length; i++) b[i] = lp.Run(b[i], a);
        }

        /// <summary>DC block (20 Hz), a 1.5 ms fade-in, a fade-out to exact zero, then peak-normalise.</summary>
        static float[] Finish(float[] b, float peak, float fadeOutMs)
        {
            float x1 = 0f, y1 = 0f;
            for (int i = 0; i < b.Length; i++)
            {
                float x = b[i];
                if (float.IsNaN(x) || float.IsInfinity(x)) x = 0f;
                float y = Flush(x - x1 + 0.9972f * y1);
                x1 = x; y1 = y;
                b[i] = y;
            }
            int fin = Math.Min(b.Length, (int)(0.0015f * Rate));
            for (int i = 0; i < fin; i++) b[i] *= Att(i, fin);
            int fout = Math.Min(b.Length, (int)(fadeOutMs * 0.001f * Rate));
            for (int i = 0; i < fout; i++) b[b.Length - 1 - i] *= Att(i, fout);
            Normalise(b, peak);
            return b;
        }

        static void Normalise(float[] b, float peak)
        {
            float m = 0f;
            for (int i = 0; i < b.Length; i++) { float v = b[i] < 0f ? -b[i] : b[i]; if (v > m) m = v; }
            if (m < 1e-9f) return;
            float g = peak / m;
            for (int i = 0; i < b.Length; i++) b[i] *= g;
        }

        // ------------------------------------------------------------------ voices

        /// <summary>A two-operator FM tone (bells, mallets): sin(carrier + I(t) sin(ratio carrier)) plus one inharmonic partial.</summary>
        static void Fm(float[] b, float f, float start, float vel, float tau, float ratio, float index, float indexTau,
                       float partialRatio, float partialAmp, float attack)
        {
            int s0 = (int)(start * Rate);
            if (s0 >= b.Length) return;
            int len = Math.Min(b.Length - s0, (int)(tau * 6f * Rate));
            float pc = 0f, pm = 0f, pp = 0f;
            float amp = 1f, idx = index / TwoPi, part = partialAmp;
            float dA = (float)Math.Exp(-Dt / tau), dI = (float)Math.Exp(-Dt / indexTau), dP = (float)Math.Exp(-Dt / (tau * 0.3f));
            float iC = f * Dt, iM = f * ratio * Dt, iP = f * partialRatio * Dt;
            for (int j = 0; j < len; j++)
            {
                float t = j * Dt;
                Wrap(ref pc, iC); Wrap(ref pm, iM); Wrap(ref pp, iP);
                float y = Sn(pc + idx * SnU(pm)) * amp + SnU(pp) * part;
                b[s0 + j] += y * Att(t, attack) * vel;
                amp *= dA; idx = Flush(idx * dI); part = Flush(part * dP);
            }
        }

        /// <summary>A brass-ish note: two detuned PolyBLEP saws through a 2-pole low-pass that swells open on the attack.</summary>
        static void Brass(float[] b, float f, float start, float gate, float vel, bool vibrato)
        {
            int s0 = (int)(start * Rate);
            if (s0 >= b.Length) return;
            int len = Math.Min(b.Length - s0, (int)((gate + 0.8f) * Rate));
            float p1 = 0f, p2 = 0.37f, ps = 0.11f;
            var la = new Lp(); var lb = new Lp();
            float a = 0f;
            for (int j = 0; j < len; j++)
            {
                float t = j * Dt;
                float fr = f;
                if (vibrato) fr *= 1f + 0.0045f * Att(t - 0.22f, 0.3f) * Sn(t * 5.3f);
                float d1 = fr * 1.0023f * Dt, d2 = fr * 0.9977f * Dt;
                Wrap(ref p1, d1); Wrap(ref p2, d2); Wrap(ref ps, fr * 0.5f * Dt);
                float osc = 0.5f * (Saw(p1, d1) + Saw(p2, d2));
                float env = Adsr(t, 0.022f, 0.09f, 0.78f, gate, 0.12f);
                if ((j & 7) == 0)
                {
                    // The filter swell runs at control rate (every 8 samples): it is slow and costs two exps.
                    float swell = Adsr(t, 0.035f, 0.16f, 0.45f, gate, 0.1f);
                    float fc = fr * (1.2f + 5.5f * swell * vel);
                    a = Coef(fc > 12000f ? 12000f : fc);
                }
                float y = lb.Run(la.Run(osc, a), a) + 0.22f * Tri(ps);
                b[s0 + j] += y * env * vel;
            }
        }

        /// <summary>A soft buzz: PolyBLEP square, darkened, with a sine underneath and a slow rattle.</summary>
        static void Buzz(float[] b, float start, float dur, float f)
        {
            int s0 = (int)(start * Rate);
            if (s0 >= b.Length) return;
            int len = Math.Min(b.Length - s0, (int)((dur + 0.08f) * Rate));
            float p = 0f, d = f * Dt;
            var la = new Lp(); var lb = new Lp();
            float c = Coef(900f);
            for (int j = 0; j < len; j++)
            {
                float t = j * Dt;
                Wrap(ref p, d);
                float y = lb.Run(la.Run(Square(p, d), c), c) * 0.8f + 0.45f * SnU(p);
                float env = Adsr(t, 0.006f, 0.05f, 0.7f, dur, 0.018f) * (0.82f + 0.18f * Sn(t * 32f));
                b[s0 + j] += y * env;
            }
        }

        // ------------------------------------------------------------------ the sounds

        /// <summary>click: a soft, rounded UI tick (a quick falling sine blip over a faint noise tap).</summary>
        static float[] RenderClick()
        {
            var b = Buf(0.06f);
            var r = new Rng(1);
            var lp = new Lp();
            float a = Coef(4500f), ph = 0f, pb = 0f;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i * Dt;
                Wrap(ref ph, (1450f + 650f * Dec(t, 0.004f)) * Dt);
                Wrap(ref pb, 480f * Dt);
                float tone = SnU(ph) * Hit(t, 0.0006f, 0.0055f);
                float body = SnU(pb) * Hit(t, 0.001f, 0.012f) * 0.35f;
                float n = lp.Run(r.Next(), a) * Hit(t, 0.0002f, 0.0012f) * 0.9f;
                b[i] = tone * 0.7f + body + n;
            }
            return Finish(b, 0.4f, 8f);
        }

        /// <summary>tick: a relay/detent click, two contacts 6.5 ms apart with a small metallic ping.</summary>
        static float[] RenderTick()
        {
            var b = Buf(0.07f);
            var r = new Rng(2);
            var hp = new Lp(); var lp = new Lp();
            float aH = Coef(1400f), aL = Coef(7000f), pr = 0f, pb = 0f;
            const float bounce = 0.0065f;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i * Dt;
                float n = r.Next();
                float bn = lp.Run(n - hp.Run(n, aH), aL);
                float e = Hit(t, 0.00015f, 0.0011f) + 0.55f * Hit(t - bounce, 0.00015f, 0.0009f);
                Wrap(ref pr, 3300f * Dt); Wrap(ref pb, 210f * Dt);
                float ping = SnU(pr) * (Hit(t, 0.0003f, 0.0035f) + 0.5f * Hit(t - bounce, 0.0003f, 0.0025f)) * 0.45f;
                float body = SnU(pb) * Hit(t, 0.0008f, 0.009f) * 0.35f;
                b[i] = bn * e * 1.2f + ping + body;
            }
            return Finish(b, 0.4f, 8f);
        }

        /// <summary>solder: a short brightening hiss ("tsss") with sparse crackle that thins as it fades.</summary>
        static float[] RenderSolder()
        {
            var b = Buf(0.55f);
            var r = new Rng(3);
            var hp = new Lp(); var l1 = new Lp(); var l2 = new Lp();
            float aH = Coef(2200f), crack = 0f, crackLp = 0f, aL = 0f;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i * Dt;
                float n = r.Next();
                float h = n - hp.Run(n, aH);
                if ((i & 7) == 0) aL = Coef(5200f + 3200f * Math.Min(1f, t / 0.25f));
                float s = l2.Run(l1.Run(h, aL), aL);
                float env = Att(t, 0.018f) * (t < 0.07f ? 1f : Dec(t - 0.07f, 0.13f));
                env *= 0.85f + 0.15f * Sn(t * 23f + 0.3f * Sn(t * 7f));
                if (r.U() < 0.0035f * env) crack += (r.U() < 0.5f ? -1f : 1f) * (0.35f + 0.65f * r.U()) * env;
                crack = Flush(crack * 0.72f);
                crackLp = Flush(crackLp + 0.2f * (crack - crackLp));
                b[i] = s * env * 1.4f + (crack - crackLp) * 0.5f;
            }
            return Finish(b, 0.33f, 30f);
        }

        /// <summary>stamp: a rubber stamp landing on paper: a soft low thud and knock, then a brief paper rustle.</summary>
        static float[] RenderStamp()
        {
            var b = Buf(0.5f);
            var r = new Rng(4);
            var li = new Lp(); var rh = new Lp(); var rl = new Lp();
            float aI = Coef(1100f), aRH = Coef(1800f), aRL = Coef(6500f);
            float pi = 0f, pk = 0f, grain = 0f, grainT = 0f;
            int nextGrain = 0;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i * Dt;
                Wrap(ref pi, (62f + 95f * Dec(t, 0.025f)) * Dt);
                Wrap(ref pk, 410f * Dt);
                float thud = SnU(pi) * Hit(t, 0.0012f, 0.07f);
                float knock = SnU(pk) * Hit(t, 0.0008f, 0.018f) * 0.3f;
                float imp = li.Run(r.Next(), aI) * Hit(t, 0.0005f, 0.012f) * 1.6f;
                if (i >= nextGrain)
                {
                    grainT = r.U(); grainT *= grainT;
                    nextGrain = i + (int)(Rate * (0.004f + 0.008f * r.U()));
                }
                grain += (grainT - grain) * 0.01f;
                float n = r.Next();
                float rn = rl.Run(n - rh.Run(n, aRH), aRL);
                float rustle = rn * grain * Hit(t - 0.012f, 0.008f, 0.09f) * 0.9f;
                b[i] = thud + knock + imp + rustle;
            }
            AddVerb(b, 0.12f, 0.5f, 0.6f, 0.45f);
            return Finish(b, 0.5f, 20f);
        }

        /// <summary>thump: a deep, warm deal thump (a falling sine kick, gently saturated, small room).</summary>
        static float[] RenderThump()
        {
            var b = Buf(0.8f);
            var r = new Rng(5);
            var lb = new Lp();
            float aB = Coef(500f), p = 0f;
            const float drive = 1.5f;
            float norm = 1f / (float)Math.Tanh(drive);
            for (int i = 0; i < b.Length; i++)
            {
                float t = i * Dt;
                Wrap(ref p, (46f + 52f * Dec(t, 0.045f)) * Dt);
                float s = SnU(p) + 0.18f * Sn(2f * p);
                float beat = lb.Run(r.Next(), aB) * Hit(t, 0.0005f, 0.012f) * 2.2f;
                float y = s * Hit(t, 0.002f, 0.17f) + beat;
                b[i] = (float)Math.Tanh(drive * y) * norm;
            }
            AddVerb(b, 0.10f, 0.8f, 0.7f, 0.6f);
            return Finish(b, 0.55f, 40f);
        }

        /// <summary>coin: a bright coin roll, eight metallic pings that climb a little and get louder.</summary>
        static float[] RenderCoin()
        {
            var b = Buf(1.0f);
            var r = new Rng(6);
            const int count = 8;
            for (int k = 0; k < count; k++)
            {
                bool last = k == count - 1;
                float start = k * 0.052f + (k > 0 ? (r.U() - 0.5f) * 0.008f : 0f);
                float f = 1900f * (float)Math.Pow(2.0, k / 24.0);
                float amp = last ? 1.05f : 0.45f + 0.55f * k / (count - 1f);
                float tau = last ? 0.16f : 0.085f;
                int s0 = (int)(start * Rate);
                int len = Math.Min(b.Length - s0, (int)(tau * 6f * Rate));
                float p1 = r.U(), p2 = r.U(), p3 = r.U();
                float d1 = 1f, d2 = 1f, d3 = 1f;
                float m1 = (float)Math.Exp(-Dt / tau), m2 = (float)Math.Exp(-Dt / (tau * 0.5f)), m3 = (float)Math.Exp(-Dt / (tau * 0.25f));
                for (int j = 0; j < len; j++)
                {
                    float t = j * Dt;
                    Wrap(ref p1, f * Dt); Wrap(ref p2, f * 2.76f * Dt); Wrap(ref p3, f * 5.4f * Dt);
                    b[s0 + j] += amp * Att(t, 0.0004f) * (SnU(p1) * d1 + 0.4f * SnU(p2) * d2 + 0.15f * SnU(p3) * d3);
                    d1 *= m1; d2 = Flush(d2 * m2); d3 = Flush(d3 * m3);
                }
            }
            LowPass(b, 9000f);
            AddVerb(b, 0.18f, 0.6f, 0.72f, 0.4f);
            return Finish(b, 0.45f, 40f);
        }

        /// <summary>fanfare: a short 4-note brass flourish, G-C-E rising to a held G with a touch of vibrato.</summary>
        static float[] RenderFanfare()
        {
            var b = Buf(2.0f);
            float[] hz = { 392.00f, 523.25f, 659.26f, 783.99f };
            float[] at = { 0f, 0.11f, 0.22f, 0.36f };
            float[] gate = { 0.085f, 0.085f, 0.11f, 0.78f };
            float[] vel = { 0.8f, 0.82f, 0.86f, 1f };
            for (int n = 0; n < 4; n++) Brass(b, hz[n], at[n], gate[n], vel[n], n == 3);
            LowPass(b, 7500f);
            AddVerb(b, 0.28f, 0.95f, 0.8f, 0.5f);
            return Finish(b, 0.5f, 60f);
        }

        /// <summary>chime: the company's 4-note FM bell chime (steps index the 8-note major pentatonic).</summary>
        static float[] RenderChime(int[] steps)
        {
            var b = Buf(2.8f);
            float[] vel = { 0.8f, 0.74f, 0.8f, 1f };
            for (int n = 0; n < 4; n++)
            {
                int s = steps != null && n < steps.Length ? Math.Max(0, Math.Min(ChimeNoteCount - 1, steps[n])) : DefaultChime[n];
                Fm(b, ChimeHz[s], n * 0.15f, vel[n], n == 3 ? 0.6f : 0.45f, 3.5f, 2.4f, 0.16f, 2.756f, 0.14f, 0.0015f);
            }
            AddVerb(b, 0.26f, 1f, 0.8f, 0.45f);
            return Finish(b, 0.5f, 200f);
        }

        /// <summary>One chime note on its own, the same bell.</summary>
        static float[] RenderNote(int step)
        {
            var b = Buf(1.3f);
            Fm(b, ChimeHz[step], 0f, 0.9f, 0.45f, 3.5f, 2.4f, 0.16f, 2.756f, 0.14f, 0.0015f);
            AddVerb(b, 0.2f, 0.8f, 0.8f, 0.45f);
            return Finish(b, 0.45f, 150f);
        }

        /// <summary>error: a low double buzz, the second a semitone lower.</summary>
        static float[] RenderError()
        {
            var b = Buf(0.40f);
            Buzz(b, 0f, 0.105f, 146.83f);
            Buzz(b, 0.15f, 0.12f, 138.59f);
            return Finish(b, 0.36f, 15f); // dense (low crest), so a lower peak to match the others in loudness
        }

        /// <summary>whoosh: noise through a band-pass that sweeps up and settles back, with a soft swell.</summary>
        static float[] RenderWhoosh()
        {
            const float T = 0.5f;
            var b = Buf(T);
            var r = new Rng(9);
            float low = 0f, band = 0f;
            const float q = 1.1f;
            for (int i = 0; i < b.Length; i++)
            {
                float u = i * Dt / T;
                float sweep = u < 0.55f ? Smooth(u / 0.55f) : 1f - 0.45f * Smooth((u - 0.55f) / 0.45f);
                float fc = 280f * (float)Math.Pow(11.0, sweep);
                float F = 2f * (float)Math.Sin(Math.PI * fc / Rate);
                low = Flush(low + F * band);
                float high = r.Next() - low - q * band;
                band = Flush(band + F * high);
                float e = u < 0.42f ? (float)Math.Sin(Math.PI * 0.5 * u / 0.42f) : (float)Math.Cos(Math.PI * 0.5 * (u - 0.42f) / 0.58f);
                b[i] = (band * 0.9f + low * 0.25f) * e * e;
            }
            return Finish(b, 0.3f, 10f);
        }

        /// <summary>toast: a gentle two-note notification, a soft mallet rising a fourth (E to A).</summary>
        static float[] RenderToast()
        {
            var b = Buf(1.3f);
            Fm(b, 659.26f, 0f, 0.7f, 0.24f, 2f, 0.9f, 0.04f, 3f, 0.05f, 0.003f);
            Fm(b, 880.00f, 0.12f, 1f, 0.30f, 2f, 0.9f, 0.04f, 3f, 0.05f, 0.003f);
            AddVerb(b, 0.2f, 0.7f, 0.74f, 0.5f);
            return Finish(b, 0.42f, 60f);
        }

        // ------------------------------------------------------------------ the ambient pad

        /// <summary>
        /// A 10 s warm pad that loops without a seam: every partial, detune and LFO completes a whole number of
        /// cycles over the loop, and the filter, reverb and DC block run circularly (two passes, keep the second).
        /// It breathes slowly between Dmaj9 and Gmaj9 voicings that share D, A and F#.
        /// </summary>
        public static float[] RenderPadSamples()
        {
            const int sec = 10;
            const int N = Rate * sec;
            const float invN = 1f / N;
            var dry = new float[N];

            // Chord weight: 1 = the D voicing, 0 = the G voicing; smoothstep twice for longer plateaus.
            var wA = new float[N];
            for (int i = 0; i < N; i++)
            {
                float x = 0.5f + 0.5f * SnU(((i + N / 4) % N) * invN);
                wA[i] = Smooth(Smooth(x));
            }

            // (Hz, chord: 0 both / 1 D / 2 G, gain, swell cycles per loop, swell phase)
            float[] hz = { 73.42f, 98.00f, 146.83f, 220.00f, 185.00f, 277.18f, 246.94f, 329.63f, 369.99f };
            int[] chord = { 1, 2, 0, 0, 2, 1, 2, 1, 1 };
            float[] gain = { 0.55f, 0.55f, 0.5f, 0.42f, 0.36f, 0.32f, 0.34f, 0.26f, 0.24f };
            int[] swellCyc = { 1, 1, 2, 3, 2, 3, 1, 2, 3 };
            for (int n = 0; n < hz.Length; n++)
            {
                int k = (int)Math.Round(hz[n] * sec);
                int det = (n & 1) == 0 ? 1 : 2;               // 0.1-0.2 Hz slow beating
                int k2 = k + det, k3 = 2 * k;
                int a1 = 0, a2 = (N / 3), a3 = 0, aL = (int)((long)N * n / hz.Length);
                int lc = swellCyc[n];
                float g = gain[n];
                int c = chord[n];
                for (int i = 0; i < N; i++)
                {
                    float s = SnU(a1 * invN) + SnU(a2 * invN) + 0.12f * SnU(a3 * invN);
                    float sw = 0.78f + 0.22f * SnU(aL * invN);
                    float w = c == 0 ? 1f : c == 1 ? wA[i] : 1f - wA[i];
                    dry[i] += g * w * sw * s;
                    a1 += k; if (a1 >= N) a1 -= N;
                    a2 += k2; if (a2 >= N) a2 -= N;
                    a3 += k3; if (a3 >= N) a3 -= N;
                    aL += lc; if (aL >= N) aL -= N;
                }
            }

            var outp = new float[N];
            var l1 = new Lp(); var l2 = new Lp();
            var v = new Verb(1f, 0.85f, 0.5f);
            float x1 = 0f, y1 = 0f, a = Coef(1150f);
            for (int kk = 0; kk < 2 * N; kk++)
            {
                int i = kk < N ? kk : kk - N;
                if ((i & 63) == 0) a = Coef(1150f + 450f * SnU(i * invN));
                float y = l2.Run(l1.Run(dry[i], a), a);
                float w = y + 0.42f * v.Run(y);
                float hp = Flush(w - x1 + 0.9972f * y1);
                x1 = w; y1 = hp;
                if (kk >= N) outp[i] = hp;
            }
            Normalise(outp, 0.5f);
            return outp;
        }
    }

    /// <summary>Lives on the Synth.Music GameObject: starts the pad when it is rendered and keeps its volume in step.</summary>
    internal sealed class SynthMusicDriver : MonoBehaviour
    {
        float _fade, _vol;
        void Update() { Synth.DriveMusic(ref _fade, ref _vol, Time.unscaledDeltaTime); }
    }
}
