using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.SetPieces
{
    /// <summary>
    /// A scene picture that covers the whole stage (cropped where the screen has another shape) and knows where a point of
    /// the uncropped picture ends up: <see cref="At"/> takes fractions of the picture and gives a point in Root coordinates.
    /// </summary>
    public sealed class SceneArt : VisualElement
    {
        private readonly Rect _r;

        /// <summary>w, h: the picture's own size. ax, ay: which part survives the crop (0 left / top, 0.5 middle, 1 right / bottom).</summary>
        public SceneArt(SetPieceStage st, string key, float w, float h, float ax = 0.5f, float ay = 1f, float opacity = 1)
        {
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = style.right = style.top = style.bottom = 0;
            style.overflow = Overflow.Hidden;
            var c = st.Screen;
            float k = Mathf.Max(c.x / w, c.y / h);
            _r = new Rect((c.x - w * k) * ax, (c.y - h * k) * ay, w * k, h * k);
            var p = new Picture(key, _r.width, _r.height, PictureFit.Cover);
            p.style.position = Position.Absolute;
            p.style.left = _r.x; p.style.top = _r.y;
            p.style.opacity = opacity;
            Add(p);
        }

        public Vector2 At(float x, float y) { return new Vector2(_r.x + x * _r.width, _r.y + y * _r.height); }
        public float Width { get { return _r.width; } }
    }

    /// <summary>The audience: a row of heads along the bottom edge of the screen. Hop() makes them jump one after another.</summary>
    public sealed class Crowd : VisualElement
    {
        private static readonly string[] Faces =
        {
            "lead_05", "lead_11", "lead_02", "lead_08", "engineer_1", "lead_10", "lead_04", "lead_07", "lead_12", "engineer_2", "lead_09", "lead_01", "lead_06", "lead_03",
        };
        private readonly List<Picture> _heads = new List<Picture>();

        public Crowd(float width, float head, int count, int seed)
        {
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0; style.bottom = 0; style.width = width; style.height = head;
            count = Mathf.Clamp(count, 1, Faces.Length);
            float step = width / count;
            for (int i = 0; i < count; i++)
            {
                var p = Kit.Pic("people/" + Faces[(i + Mathf.Abs(seed)) % Faces.Length], head);
                p.Anchor(BackgroundPositionKeyword.Center, BackgroundPositionKeyword.Bottom);
                p.style.position = Position.Absolute;
                p.style.left = step * (i + 0.5f) - head / 2;
                p.style.bottom = -head * (0.22f + 0.1f * ((i * 7 + seed) % 3));   // shorter and taller people
                _heads.Add(p);
                Add(p);
            }
        }

        public void Hop(int times = 2)
        {
            if (Tween.ReduceMotion) return;
            for (int i = 0; i < _heads.Count; i++)
            {
                var h = _heads[i];
                float up = 10 + 5 * (i % 3);
                Tween.To(0.36f * times, k => h.style.translate = new Translate(0, -up * Mathf.Abs(Mathf.Sin(k * Mathf.PI * times))), Tween.Linear, null, 0.05f * (i % 5), h);
            }
        }
    }

    /// <summary>Two red curtain halves over the whole screen. Open 0 = closed, 1 = gone to the sides.</summary>
    public sealed class Curtain : VisualElement
    {
        private readonly VisualElement _l, _r;
        private readonly float _w;

        public Curtain(Vector2 screen)
        {
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = style.right = style.top = style.bottom = 0;
            style.overflow = Overflow.Hidden;
            _w = screen.x * 0.54f;   // the gold edges overlap a little in the middle
            _l = Half(screen.y, false);
            _r = Half(screen.y, true);
        }

        private VisualElement Half(float h, bool right)
        {
            var host = new VisualElement { pickingMode = PickingMode.Ignore };
            host.style.position = Position.Absolute;
            host.style.top = 0; host.style.width = _w; host.style.height = h;
            if (right) host.style.right = 0; else host.style.left = 0;
            var p = new Picture("scenes/set_curtain", _w, h, PictureFit.Cover);
            p.Anchor(BackgroundPositionKeyword.Right, BackgroundPositionKeyword.Bottom);
            if (right) p.Mirror();
            host.Add(p);
            Add(host);
            return host;
        }

        public void Open(float k)
        {
            _l.style.translate = new Translate(-_w * k, 0);
            _r.style.translate = new Translate(_w * k, 0);
            style.visibility = k >= 0.999f ? Visibility.Hidden : Visibility.Visible;
        }
    }

    /// <summary>A round amber power button with a breathing ring (it stands still with Reduce motion).</summary>
    internal sealed class PowerKeyMark : Drawn
    {
        public bool Pressed;

        public PowerKeyMark()
        {
            pickingMode = PickingMode.Ignore;
            style.flexGrow = 1;
            schedule.Execute(MarkDirtyRepaint).Every(33);
        }

        protected override void Draw(Painter2D p, Rect r)
        {
            var c = r.center;
            float rad = Mathf.Min(r.width, r.height) * 0.5f;
            float beat = Tween.ReduceMotion ? 0.4f : Mathf.Repeat(Time.unscaledTime / 1.3f, 1f);
            if (!Pressed)
            {
                p.strokeColor = new Color(Theme.Amber.r, Theme.Amber.g, Theme.Amber.b, 0.9f * (1 - beat));
                p.lineWidth = 4;
                p.BeginPath(); p.Arc(c, rad * Mathf.Lerp(0.6f, 0.94f, beat), 0, 360); p.Stroke();
            }
            float disc = rad * (Pressed ? 0.5f : 0.58f);
            Disc(p, c + new Vector2(0, Pressed ? 0 : 3), disc, Theme.AmberDeep);
            Disc(p, c, disc, Theme.Amber);
            p.strokeColor = Theme.OnAmber; p.lineWidth = Mathf.Max(3, disc * 0.17f); p.lineCap = LineCap.Round;
            p.BeginPath(); p.Arc(c, disc * 0.5f, -50, 230); p.Stroke();
            p.BeginPath(); p.MoveTo(c + new Vector2(0, -disc * 0.66f)); p.LineTo(c + new Vector2(0, -disc * 0.1f)); p.Stroke();
        }

        private static void Disc(Painter2D p, Vector2 c, float r, Color col)
        {
            p.fillColor = col;
            p.BeginPath(); p.Arc(c, r, 0, 360); p.ClosePath(); p.Fill();
        }
    }

    public static partial class StageKit
    {
        /// <summary>Puts an element at an absolute place.</summary>
        public static T Put<T>(T e, float left, float top) where T : VisualElement
        {
            e.style.position = Position.Absolute;
            e.style.left = left; e.style.top = top;
            return e;
        }

        /// <summary>A studio still of a phone in a square of the given size (a drawn front when there is no 3D).</summary>
        public static VisualElement Still(Design d, float size)
        {
            var tex = SetPiece.Preview != null && d != null ? SetPiece.Preview.Thumbnail(d, SetPiece.ShellColor(d), size > 170 ? 512 : 256) : null;
            VisualElement e;
            if (tex != null)
            {
                e = new VisualElement();
                e.style.backgroundImage = new StyleBackground(tex);
                e.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            }
            else e = new SetPieceDeviceFront { Design = d };
            e.style.width = size; e.style.height = size;
            e.style.flexShrink = 0;
            e.pickingMode = PickingMode.Ignore;
            return e;
        }

        /// <summary>How far down its square a still's foot is (0..1).</summary>
        public static float Foot(Design d) { return SetPiece.Preview != null ? SetPiece.BaseFraction(d) : SetPiece.BodyRect(d, 1).yMax; }

        /// <summary>A phone standing with its foot on a point.</summary>
        public static VisualElement StandingStill(Design d, float size, Vector2 foot)
        {
            return Put(Still(d, size), foot.x - size / 2, foot.y - size * Foot(d));
        }

        /// <summary>A darker top or bottom, so that words over a scene can be read.</summary>
        public static VisualElement Shade(bool top, float height, float strength = 0.75f)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.style.position = Position.Absolute;
            e.style.left = e.style.right = 0; e.style.height = height;
            if (top) e.style.top = 0; else e.style.bottom = 0;
            var c = World.Stage.Bottom;
            var dark = new Color(c.r, c.g, c.b, strength); var clear = new Color(c.r, c.g, c.b, 0);
            Kit.PaintGradient(e, top ? dark : clear, top ? clear : dark);
            return e;
        }

        /// <summary>An amber ribbon with one or two words ("On sale!").</summary>
        public static VisualElement Ribbon(string text, float fontSize, float turn = -4, Color? color = null)
        {
            var c = color ?? Theme.Amber;
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.style.backgroundColor = c;
            e.style.paddingLeft = e.style.paddingRight = fontSize * 0.6f;
            e.style.paddingTop = fontSize * 0.12f; e.style.paddingBottom = fontSize * 0.16f;
            e.style.borderBottomWidth = 3; e.style.borderBottomColor = Color.Lerp(c, Color.black, 0.3f);
            e.style.flexShrink = 0;
            Kit.Radius(e, fontSize * 0.4f);
            e.style.rotate = new Rotate(new Angle(turn));
            var l = Kit.Display(text, Theme.Fs, Theme.OnAmber, true);
            l.style.fontSize = fontSize;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.AddToClassList("df-overlap-ok");   // tilted: only its bounding box reaches a neighbour
            e.Add(l);
            return e;
        }

        /// <summary>The dark see-through panel that numbers over a scene sit on.</summary>
        public static VisualElement Panel(float pad)
        {
            var e = new VisualElement();
            e.style.backgroundColor = new Color(Theme.Well.r, Theme.Well.g, Theme.Well.b, 0.86f);
            Kit.Radius(e, Theme.T.Radius);
            Kit.Pad(e, pad);
            return e;
        }

        /// <summary>The ✕ at the top right that leaves a piece.</summary>
        public static VisualElement CloseX(SetPieceStage st, Action onClose = null)
        {
            var x = Kit.IconButton(IconKind.Close, () => { st.Done(); if (onClose != null) onClose(); else st.Close(); }, null, Theme.Text);
            x.name = "piece-close";
            x.style.position = Position.Absolute;
            x.style.right = 0; x.style.top = 0;
            x.style.backgroundColor = new Color(Theme.Frame.r, Theme.Frame.g, Theme.Frame.b, 0.72f);
            return x;
        }

        /// <summary>Glides an element (absolute) to another place.</summary>
        public static void Glide(VisualElement e, Vector2 from, Vector2 to, float seconds, Action done = null)
        {
            Tween.To(seconds, k =>
            {
                var p = Vector2.LerpUnclamped(from, to, k);
                e.style.left = p.x; e.style.top = p.y;
            }, Tween.InOutCubic, done, 0, e);
        }

        /// <summary>The picture that goes with a "what would have moved it" line.</summary>
        public static string FixPicture(string label)
        {
            string s = (label ?? "").ToLowerInvariant();
            if (s.StartsWith("at $", StringComparison.Ordinal)) return "icons/stat_price";
            if (s.Contains("battery") || s.Contains("thick")) return "icons/axis_stamina";
            if (s.Contains("display") || s.Contains("screen")) return "icons/axis_screen";
            if (s.Contains("chip") || s.Contains("clock")) return "icons/axis_perf";
            if (s.Contains("radio")) return "icons/axis_features";
            if (s.Contains("wide")) return "parts/size_width";
            if (s.Contains("later")) return "icons/stat_time";
            return "icons/goal";
        }

        /// <summary>The same line in a word or two.</summary>
        public static string FixWords(string label)
        {
            string s = (label ?? "").ToLowerInvariant();
            if (s.StartsWith("at $", StringComparison.Ordinal)) return "Price " + label.Substring(3);
            if (s.Contains("screen ") && s.Contains("thick")) return "Bigger body";
            if (s.Contains("battery") || s.Contains("thick")) return "Bigger battery";
            if (s.Contains("display") || s.Contains("screen")) return s.Contains("display") ? "Better screen" : "Bigger screen";
            if (s.Contains("chip") || s.Contains("clock")) return "Faster chip";
            if (s.Contains("radio")) return "Better radio";
            if (s.Contains("wide")) return "Wider body";
            if (s.Contains("later")) return "Wait longer";
            return label;
        }
    }
}
