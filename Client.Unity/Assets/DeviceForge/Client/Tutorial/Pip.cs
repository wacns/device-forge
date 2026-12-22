using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Tutorial
{
    /// <summary>Pip, small, for headers and rows.</summary>
    public sealed class PipFace : VisualElement
    {
        private readonly Picture _pic;

        public PipFace(float height = 42, string pose = "pip_happy")
        {
            pickingMode = PickingMode.Ignore;
            style.flexShrink = 0;
            _pic = Kit.Pic("people/" + pose, height);
            Add(_pic);
        }

        public string Pose { set { _pic.Key = "people/" + value; } }
    }

    /// <summary>
    /// One line from Pip next to the thing it means, outside the lesson: <see cref="Say"/>. A dismissed line stays dismissed
    /// for that company, and "Pip's tips" off (remembered on this device) silences all of them. Teaching is not done here:
    /// see <see cref="Lesson"/> (the first year, hand in hand), <see cref="Intro"/> (first-time cards), <see cref="Goals"/>.
    /// </summary>
    public static class Pip
    {
        private const string PrefOn = "df.pip.on";
        private const float Life = 14f;

        /// <summary>Pip's tips and first-time cards on or off (PlayerPrefs).</summary>
        public static bool Enabled
        {
            get { return PlayerPrefs.GetInt(PrefOn, 1) == 1; }
            set
            {
                PlayerPrefs.SetInt(PrefOn, value ? 1 : 0);
                PlayerPrefs.Save();
                if (!value) Put(false);
            }
        }

        private static Shell _shell;
        private static VisualElement _layer, _box, _ring;
        private static Label _label;
        private static VisualElement _target;
        private static string _text;
        private static float _seen, _last;
        private static bool _on;
        private static int _generation = -1;

        [AppInit(90)]
        private static void Init(Shell shell)
        {
            _shell = shell;
            Build();
            shell.Root.schedule.Execute(Frame).Every(40);
            Layout.Changed += () => { if (_generation != Layout.Generation) { _layer.RemoveFromHierarchy(); _on = false; Build(); } };
        }

        /// <summary>
        /// Shows one line (at most 12 words) beside <paramref name="target"/>. Safe to call every refresh. Held back while the
        /// lesson runs or a sheet covers the target.
        /// </summary>
        public static void Say(VisualElement target, string text)
        {
            if (_shell == null || target == null || string.IsNullOrEmpty(text) || !Enabled || LessonStore.Has(Key(text))) return;
            _target = target;
            if (_text == text) return;
            _text = text;
            _seen = 0;
            Put(false);
        }

        /// <summary>Takes back a line shown by <see cref="Say"/> (any line when text is null) without marking it seen.</summary>
        public static void Hide(string text = null)
        {
            if (text != null && text != _text) return;
            _text = null; _target = null;
            Put(false);
        }

        private static string Key(string text)
        {
            uint h = 2166136261;
            foreach (char c in text) { h ^= c; h *= 16777619; }
            return "say" + h.ToString("x8");
        }

        private static void Build()
        {
            _generation = Layout.Generation;
            _layer = new VisualElement { name = "pip-layer", pickingMode = PickingMode.Ignore };
            _layer.style.position = Position.Absolute;
            _layer.style.left = 0; _layer.style.top = 0; _layer.style.right = 0; _layer.style.bottom = 0;
            _ring = new VisualElement { pickingMode = PickingMode.Ignore };
            _ring.style.position = Position.Absolute;
            Kit.Border(_ring, Theme.Amber, 3);
            Kit.Radius(_ring, 14);
            _layer.Add(_ring);
            _box = new VisualElement { name = "pip-bubble" };
            _box.style.position = Position.Absolute;
            _box.style.flexDirection = FlexDirection.Row;
            _box.style.alignItems = Align.FlexEnd;
            _box.Add(new PipFace(Layout.Compact ? 64 : 80, "pip_point"));
            var b = new VisualElement { pickingMode = PickingMode.Ignore };
            b.style.backgroundColor = Theme.Hex(0xFFF8EC);
            b.style.paddingLeft = b.style.paddingRight = 12; b.style.paddingTop = b.style.paddingBottom = 8;
            b.style.maxWidth = 260; b.style.marginBottom = 18;
            Kit.Radius(b, 14);
            _label = Kit.Strong("", Theme.Fs, Theme.OnAmber);
            _label.pickingMode = PickingMode.Ignore;
            b.Add(_label);
            _box.Add(b);
            Kit.Click(_box, () => { if (_text != null) LessonStore.Mark(Key(_text)); Hide(); });
            _layer.Add(_box);
            _shell.Root.Add(_layer);
            _on = true;
            Put(false);
        }

        private static void Put(bool on)
        {
            if (_layer == null || on == _on) return;
            _on = on;
            _layer.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (!on) return;
            _label.text = _text;
            Tween.PopIn(_box, 0.3f);
            Sfx.Tick(1.6f);
        }

        private static void Frame()
        {
            float now = Time.unscaledTime, dt = Mathf.Clamp(now - _last, 0, 0.2f);
            _last = now;
            if (_text == null) return;
            if (Session.G == null || Lesson.Active || !LessonTargets.Usable(_target) || !LessonTargets.OnTop(_shell, _target)) { Put(false); return; }
            Put(true);
            _seen += dt;
            if (_seen > Life) { LessonStore.Mark(Key(_text)); Hide(); return; }

            var r = _layer.WorldToLocal(_target.worldBound);
            _ring.style.left = r.x - 4; _ring.style.top = r.y - 4; _ring.style.width = r.width + 8; _ring.style.height = r.height + 8;
            var safe = Layout.Safe;
            float w = _box.layout.width, h = _box.layout.height;
            if (float.IsNaN(w) || w < 10) { w = 320; h = 80; }
            float x, y;
            if (r.xMax + 10 + w < safe.xMax) { x = r.xMax + 10; y = r.center.y - h / 2; }
            else if (r.yMax + 10 + h < safe.yMax) { x = r.center.x - w / 2; y = r.yMax + 10; }
            else if (r.yMin - 10 - h > safe.yMin) { x = r.center.x - w / 2; y = r.yMin - 10 - h; }
            else { x = r.xMin - 10 - w; y = r.center.y - h / 2; }
            _box.style.left = Mathf.Clamp(x, safe.xMin + 4, Mathf.Max(safe.xMin + 4, safe.xMax - w - 4));
            _box.style.top = Mathf.Clamp(y, safe.yMin + 4, Mathf.Max(safe.yMin + 4, safe.yMax - h - 4));
        }
    }
}
