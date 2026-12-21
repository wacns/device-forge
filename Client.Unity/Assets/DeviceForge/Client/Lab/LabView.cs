using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.Screens;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Lab
{
    /// <summary>Maps the scene pen onto Painter2D: scene units to element pixels.</summary>
    public sealed class PainterPen : ILabPen
    {
        public Painter2D P;
        public float S = 1, Ox, Oy;
        private bool _open;

        private Vector2 T(float x, float y) { return new Vector2(Ox + x * S, Oy + y * S); }
        public void Begin() { P.BeginPath(); _open = false; }
        public void MoveTo(float x, float y) { P.MoveTo(T(x, y)); _open = true; }
        public void LineTo(float x, float y) { if (!_open) { MoveTo(x, y); return; } P.LineTo(T(x, y)); }
        public void CurveTo(float c1x, float c1y, float c2x, float c2y, float x, float y) { P.BezierCurveTo(T(c1x, c1y), T(c2x, c2y), T(x, y)); }
        public void QuadTo(float cx, float cy, float x, float y) { P.QuadraticCurveTo(T(cx, cy), T(x, y)); }
        public void Close() { P.ClosePath(); }

        public void Fill(Color c, bool evenOdd = false)
        {
            if (!_open || c.a <= 0.002f) return;
            P.fillColor = c;
            P.Fill(evenOdd ? FillRule.OddEven : FillRule.NonZero);
        }

        public void Stroke(Color c, float width, bool round = true)
        {
            if (!_open || c.a <= 0.002f) return;
            P.strokeColor = c;
            P.lineWidth = Mathf.Max(0.5f, width * S);
            P.lineCap = round ? LineCap.Round : LineCap.Butt;
            P.lineJoin = LineJoin.Round;
            P.Stroke();
        }
    }

    /// <summary>One painted layer of the lab: the scene mapped "cover" into the element, bottom-weighted.</summary>
    internal sealed class SceneCanvas : Drawn
    {
        public Action<ILabPen> Paint;
        private readonly PainterPen _pen = new PainterPen();
        private bool _warned;

        public SceneCanvas(Action<ILabPen> paint)
        {
            Paint = paint;
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0; style.top = 0; style.right = 0; style.bottom = 0;
        }

        protected override void Draw(Painter2D p, Rect r)
        {
            if (Paint == null) return;
            LabView.Map(r.width - 2 * LabView.Over, r.height - 2 * LabView.Over, out _pen.S, out _pen.Ox, out _pen.Oy);
            _pen.Ox += LabView.Over; _pen.Oy += LabView.Over;
            _pen.P = p;
            try { Paint(_pen); }
            catch (Exception e)
            {
                if (!_warned) { _warned = true; Debug.LogWarning("Lab layer failed to draw: " + e.Message); }
            }
        }
    }

    /// <summary>The soft amber outline a hotspot shows on hover.</summary>
    internal sealed class HotGlow : Drawn
    {
        public HotGlow()
        {
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = -10; style.top = -10; style.right = -10; style.bottom = -10;
        }

        protected override void Draw(Painter2D p, Rect r)
        {
            var a = Theme.Amber;
            for (int i = 0; i < 6; i++)
            {
                float inset = 10 - i * 1.6f;
                var rr = new Rect(r.x + inset, r.y + inset, r.width - 2 * inset, r.height - 2 * inset);
                StrokeRoundRect(p, rr, 14, new Color(a.r, a.g, a.b, 0.32f * (1 - i / 6f) * (1 - i / 6f)), 2.2f);
            }
            StrokeRoundRect(p, new Rect(r.x + 10, r.y + 10, r.width - 20, r.height - 20), 12, new Color(a.r, a.g, a.b, 0.75f), 1.2f);
            // corner ticks, like registration marks
            float t = 12, x0 = r.x + 10, y0 = r.y + 10, x1 = r.xMax - 10, y1 = r.yMax - 10;
            var c = new Color(1f, 0.85f, 0.55f, 0.95f);
            Line(p, new Vector2(x0 - 4, y0 + t), new Vector2(x0 - 4, y0 - 4), c, 2); Line(p, new Vector2(x0 - 4, y0 - 4), new Vector2(x0 + t, y0 - 4), c, 2);
            Line(p, new Vector2(x1 + 4, y0 + t), new Vector2(x1 + 4, y0 - 4), c, 2); Line(p, new Vector2(x1 + 4, y0 - 4), new Vector2(x1 - t, y0 - 4), c, 2);
            Line(p, new Vector2(x0 - 4, y1 - t), new Vector2(x0 - 4, y1 + 4), c, 2); Line(p, new Vector2(x0 - 4, y1 + 4), new Vector2(x0 + t, y1 + 4), c, 2);
            Line(p, new Vector2(x1 + 4, y1 - t), new Vector2(x1 + 4, y1 + 4), c, 2); Line(p, new Vector2(x1 + 4, y1 + 4), new Vector2(x1 - t, y1 + 4), c, 2);
        }
    }

    /// <summary>
    /// The lab on Home (GAME_DESIGN §11.2, §14.4): the layered illustration with its slow 2 px
    /// parallax, the lamp's flicker, the live particle layer, and the clickable props (bench, research,
    /// deal desk, device shelf). It reads the game itself every half second, so it needs no wiring.
    /// </summary>
    public sealed class LabView : VisualElement
    {
        public const float Over = 6;   // layers overhang the view so parallax never shows an edge

        [AppInit(10)]
        private static void Init(Shell shell)
        {
            LabHook.Create = () => new LabView(shell);
        }

        /// <summary>The scene-to-element mapping: cover, centred across, weighted to keep the floor.</summary>
        public static void Map(float w, float h, out float s, out float ox, out float oy)
        {
            s = Mathf.Max(0.05f, Mathf.Max(w / LabScene.W, h / LabScene.H));
            ox = (w - LabScene.W * s) * 0.5f;
            oy = (h - LabScene.H * s) * 0.62f;
        }

        private Rect _keepClear;
        /// <summary>The part of the view another element covers (the facility plate): hotspot rings move out from under it.</summary>
        public Rect KeepClear
        {
            get { return _keepClear; }
            set { if (_keepClear == value) return; _keepClear = value; Relayout(); }
        }

        private readonly Shell _shell;
        private readonly LabModel _m = new LabModel();
        private readonly VisualElement _roomL, _propsL, _lightL, _fxL, _vigL, _hotL;
        private readonly SceneCanvas _room, _live, _props, _light, _fx;
        private readonly List<KeyValuePair<LabText, Label>> _texts = new List<KeyValuePair<LabText, Label>>();
        private readonly List<HotSpotEl> _hots = new List<HotSpotEl>();
        private string _sig, _roomSig, _propsSig;
        private int _hotFacility = -1;
        private Vector2 _parTarget, _par;
        private float _last, _syncAcc = 99, _time;

        private sealed class HotSpotEl
        {
            public LabHot Hot;
            public VisualElement Area, Tag, Marker;
            public HotGlow Glow;
            public Label Title, Hint;
            public bool Over;
        }

        public LabView(Shell shell)
        {
            _shell = shell;
            name = "lab-view";
            style.flexGrow = 1;
            style.overflow = Overflow.Hidden;
            style.backgroundColor = Theme.Hex(0x0B0D11);
            _roomL = Layer(); _propsL = Layer(); _lightL = Layer(); _fxL = Layer(); _vigL = Layer(); _hotL = Layer();
            _room = new SceneCanvas(pen => LabScene.Room(pen, _m));
            _live = new SceneCanvas(pen => LabScene.RoomLive(pen, _m));
            _props = new SceneCanvas(pen => LabScene.Props(pen, _m));
            _light = new SceneCanvas(pen => LabScene.Light(pen, _m));
            _fx = new SceneCanvas(pen => LabScene.Fx(pen, _m, _time));
            _roomL.Add(_room); _roomL.Add(_live); _propsL.Add(_props); _lightL.Add(_light); _fxL.Add(_fx);
            _vigL.Add(new SceneCanvas(LabScene.Vignette));
            Add(_roomL); Add(_propsL); Add(_lightL); Add(_fxL); Add(_vigL); Add(_hotL);

            RegisterCallback<GeometryChangedEvent>(_ => Relayout());
            RegisterCallback<PointerMoveEvent>(e =>
            {
                // no parallax on phones or under a finger (LAYOUT §4.1: the 2 px parallax is cut on Compact)
                if (Layout.Compact || Layout.Touch || e.pointerType != UnityEngine.UIElements.PointerType.mouse) { _parTarget = Vector2.zero; return; }
                var lp = this.WorldToLocal(e.position);
                var r = contentRect;
                if (r.width < 1 || r.height < 1) return;
                _parTarget = new Vector2(Mathf.Clamp(lp.x / r.width * 2 - 1, -1, 1), Mathf.Clamp(lp.y / r.height * 2 - 1, -1, 1));
            });
            RegisterCallback<PointerLeaveEvent>(_ => _parTarget = Vector2.zero);
            RegisterCallback<AttachToPanelEvent>(_ => { _syncAcc = 99; _last = Time.unscaledTime; });
            schedule.Execute(Tick).Every(33);
        }

        private static VisualElement Layer()
        {
            var e = new VisualElement();
            e.usageHints = UsageHints.DynamicTransform;   // translated every frame by the parallax
            e.pickingMode = PickingMode.Ignore;
            e.style.position = Position.Absolute;
            e.style.left = -Over; e.style.top = -Over; e.style.right = -Over; e.style.bottom = -Over;
            return e;
        }

        private static Game G { get { return Session.G; } }

        // ---------------------------------------------------------------- the clock

        private void Tick()
        {
            float now = Time.unscaledTime;
            float dt = Mathf.Clamp(now - _last, 0, 0.25f);
            _last = now;
            _syncAcc += dt;
            if (_syncAcc > 0.5f) { _syncAcc = 0; Sync(); }

            bool calm = Tween.ReduceMotion;
            if (!calm) _time += dt;
            // parallax: the room moves 1 px, everything in front of it 2 px, easing slowly
            _par = calm ? Vector2.zero : Vector2.Lerp(_par, _parTarget, 1 - Mathf.Exp(-dt * 2.2f));
            _roomL.style.translate = new Translate(-_par.x * 1f, -_par.y * 1f);
            var front = new Translate(-_par.x * 2f, -_par.y * 2f);
            _propsL.style.translate = front; _lightL.style.translate = front; _fxL.style.translate = front; _hotL.style.translate = front;

            // tungsten flicker: a slow breath with the odd dip
            float flick = 1f;
            if (!calm)
            {
                float n = Mathf.PerlinNoise(_time * 1.7f, 0.31f);
                float dip = Mathf.PerlinNoise(_time * 9f, 4.2f) > 0.82f ? 0.06f : 0f;
                flick = 0.93f + 0.07f * n - dip;
            }
            _lightL.style.opacity = flick;
            _fx.Redraw();

            // the hotspot markers breathe
            float breathe = calm ? 0.6f : 0.45f + 0.25f * (0.5f + 0.5f * Mathf.Sin(_time * 1.6f));
            foreach (var h in _hots) if (!h.Over && h.Marker != null) h.Marker.style.opacity = breathe;
        }

        // ---------------------------------------------------------------- reading the game

        /// <summary>Re-reads the game and repaints the layers whose picture changed.</summary>
        public void Sync()
        {
            Fill(_m, G);
            string sig = _m.Signature();
            if (sig != _sig)
            {
                _sig = sig;
                string rs = _m.RoomSignature(), ps = _m.PropsSignature();
                if (rs != _roomSig) { _roomSig = rs; _room.Redraw(); _light.Redraw(); }
                if (ps != _propsSig) { _propsSig = ps; _props.Redraw(); }
                _live.Redraw();
                RebuildTexts();
                if (_hotFacility != (_m.Workshop ? 2 : 1)) RebuildHots();
                Relayout();
            }
            UpdateHints();
        }

        private static void Fill(LabModel m, Game g)
        {
            m.Shelf.Clear();
            for (int i = 0; i < 6; i++) { m.Progress[i] = -1; m.Tiers[i] = 1; }
            if (g == null) { m.Facility = 1; m.Era = 1; m.Trophies = 0; m.OffersOpen = 0; m.Cartons = 0; m.Prototyping = false; m.ExpoInvite = false; m.DilemmaOpen = false; m.ShelfMore = 0; return; }
            var s = g.S;
            m.Facility = Mathf.Max(1, s.Facility);
            m.Era = Defs.EraOfYear(g.Year);
            m.Year = g.Year;
            int w = g.WeekOfYear;
            float perMonth = 52f / 12f;
            m.Month = Mathf.Clamp((int)((w - 1) / perMonth), 0, 11);
            m.WeekOfMonth = Mathf.Clamp((int)((w - 1) - m.Month * perMonth), 0, 4);
            m.Company = Theme.Company(s.CompanyColor);
            m.Trophies = s.Trophies.Count;
            m.OffersOpen = g.OpenOffers();
            m.ExpoInvite = s.ExpoInviteOpen;
            m.DilemmaOpen = s.Dilemmas.Count > 0;
            m.Prototyping = false;
            long stock = 0;
            var shipped = new List<Product>();
            foreach (var p in s.Products)
            {
                if (p.Owner >= 0) continue;
                if (p.LaunchWeek >= 0) shipped.Add(p);
                if (p.Stage == (int)ProductStage.Prototyping)
                {
                    m.Prototyping = true;
                    m.ProtoShell = Theme.Shells[Mathf.Clamp(p.Design != null ? p.Design.ShellColor : 0, 0, Theme.Shells.Length - 1)];
                }
                if (p.Stage != (int)ProductStage.Discontinued) stock += Math.Max(0, p.Stock);
            }
            m.Cartons = stock <= 0 ? 0 : Mathf.Clamp((int)Math.Ceiling(stock / 2500.0), 1, 6);
            shipped.Sort((a, b) => a.LaunchWeek.CompareTo(b.LaunchWeek));
            int cap = LabScene.ShelfCapacity(m);
            int start = Math.Max(0, shipped.Count - cap);
            m.ShelfMore = start;
            for (int i = start; i < shipped.Count; i++)
            {
                var p = shipped[i];
                var d = p.Design;
                m.Shelf.Add(new ShelfDevice
                {
                    Shell = Theme.Shells[Mathf.Clamp(d != null ? d.ShellColor : 0, 0, Theme.Shells.Length - 1)],
                    Aspect = d != null && d.W > 1 ? (float)(d.H / d.W) : 2.3f,
                    OnSale = g.OnSale(p),
                });
            }
            for (int t = 0; t < 6 && t < s.Tiers.Length; t++)
            {
                m.Tiers[t] = s.Tiers[t];
                m.MaxTiers[t] = Defs.Tracks[t].Tiers;
                m.TrackShort[t] = Defs.Tracks[t].Short;
            }
            foreach (var b in s.Bays)
            {
                if (b.Track < 0 || b.Track >= 6) continue;
                var td = Defs.Tier((TrackId)b.Track, b.Tier);
                if (td == null || td.Rp <= 0) continue;
                m.Progress[b.Track] = Mathf.Clamp01((float)(b.RpDone / td.Rp));
            }
        }

        // ---------------------------------------------------------------- layout

        private void Relayout()
        {
            var r = contentRect;
            if (r.width < 2 || r.height < 2) return;
            float s, ox, oy;
            Map(r.width, r.height, out s, out ox, out oy);
            ox += Over; oy += Over;
            foreach (var kv in _texts)
            {
                var t = kv.Key; var l = kv.Value;
                l.style.left = ox + t.X * s;
                l.style.top = oy + t.Y * s;
                // No text under 12 u (LAYOUT §1.5). The prop labels are decoration (the date is in the top bar): small
                // views hide them rather than blow them up over the art. The "+N more" count on the shelf always shows.
                float fs = t.Size * s;
                bool keep = fs >= 9.5f || t.Text.StartsWith("+");
                l.style.display = keep ? DisplayStyle.Flex : DisplayStyle.None;
                l.style.fontSize = Mathf.Max(12, fs);
            }
            float min = Theme.T.MinTarget;
            foreach (var h in _hots)
            {
                // the scaled prop rect, grown about its centre to at least a 44 u hit on touch classes
                var a = h.Hot.Area;
                float w = Mathf.Max(min, a.width * s), hh = Mathf.Max(min, a.height * s);
                float cx = ox + (a.x + a.width / 2) * s, cy = oy + (a.y + a.height / 2) * s;
                h.Area.style.left = cx - w / 2; h.Area.style.top = cy - hh / 2;
                h.Area.style.width = w; h.Area.style.height = hh;
                // the ring stays whole: inside the view when the picture is cropped, and clear of the plate
                float ring = Layout.Touch ? 20 : 14, half = ring / 2 + 6;
                float mx = Mathf.Clamp(cx - Over, half, Mathf.Max(half, r.width - half));
                float ay = cy - hh / 2 - Over, my = Layout.Touch ? 4 : -ring / 2;
                var k = _keepClear;
                if (k.width > 1 && mx + ring / 2 > k.xMin - 4 && mx - ring / 2 < k.xMax + 4 && ay + my < k.yMax + 4 && ay + my + ring > k.yMin)
                    my = Mathf.Min(k.yMax + 4 - ay, hh - ring);
                h.Marker.style.left = mx + Over - (cx - w / 2);
                h.Marker.style.top = my;
            }
        }

        private void RebuildTexts()
        {
            foreach (var kv in _texts) kv.Value.RemoveFromHierarchy();
            _texts.Clear();
            foreach (var t in LabScene.Texts(_m))
            {
                var l = t.Bold ? Kit.Display(t.Text, 12, t.Color, true) : Kit.Text(t.Text, 12, t.Color);
                l.pickingMode = PickingMode.Ignore;
                l.style.position = Position.Absolute;
                l.style.whiteSpace = WhiteSpace.NoWrap;
                if (Mathf.Abs(t.Rotate) > 0.01f) { l.style.transformOrigin = new TransformOrigin(0, 0); l.style.rotate = new Rotate(new Angle(t.Rotate, AngleUnit.Degree)); }
                (t.Layer == 0 ? _roomL : _propsL).Add(l);
                _texts.Add(new KeyValuePair<LabText, Label>(t, l));
            }
        }

        private void RebuildHots()
        {
            foreach (var h in _hots) h.Area.RemoveFromHierarchy();
            _hots.Clear();
            _hotFacility = _m.Workshop ? 2 : 1;
            foreach (var hot in LabScene.Hotspots(_m))
            {
                var h = new HotSpotEl { Hot = hot };
                var area = new VisualElement();
                area.name = "lab-" + hot.Spot.ToString().ToLowerInvariant();
                area.style.position = Position.Absolute;
                area.pickingMode = PickingMode.Position;
                h.Area = area;

                h.Glow = new HotGlow();
                h.Glow.style.opacity = 0;
                area.Add(h.Glow);

                // a small ring marks every prop you can click; it opens into a label on hover
                // touch: a 20 u ring (LAYOUT §4.1), mouse: today's 14 px
                float ring = Layout.Touch ? 20 : 14;
                var marker = new VisualElement();
                marker.pickingMode = PickingMode.Ignore;
                marker.style.position = Position.Absolute;
                marker.style.left = Length.Percent(50); marker.style.top = Layout.Touch ? 4 : -ring / 2;
                marker.style.width = ring; marker.style.height = ring; marker.style.marginLeft = -ring / 2;
                Kit.Radius(marker, ring / 2);
                Kit.Border(marker, Theme.Amber, 2);
                var dot = Kit.Dot(Theme.Amber, Layout.Touch ? 6 : 4);
                dot.style.position = Position.Absolute; dot.style.left = (ring - 4 - (Layout.Touch ? 6 : 4)) / 2; dot.style.top = (ring - 4 - (Layout.Touch ? 6 : 4)) / 2;
                marker.Add(dot);
                area.Add(marker);
                h.Marker = marker;

                var tag = new VisualElement();
                tag.pickingMode = PickingMode.Ignore;
                tag.style.position = Position.Absolute;
                tag.style.bottom = Length.Percent(100);
                tag.style.left = Length.Percent(50);
                tag.style.marginBottom = 14;
                tag.style.flexDirection = FlexDirection.Row;
                tag.style.alignItems = Align.Center;
                tag.style.backgroundColor = new Color(0.07f, 0.08f, 0.10f, 0.92f);
                Kit.Border(tag, new Color(1f, 0.69f, 0.18f, 0.55f));
                Kit.Radius(tag, 10);
                tag.style.paddingLeft = 10; tag.style.paddingRight = 12; tag.style.paddingTop = 6; tag.style.paddingBottom = 6;
                tag.style.opacity = 0;
                tag.Add(new Icon(SpotIcon(hot.Spot), 18, Theme.Amber));
                var col = Kit.Col(1);
                col.style.marginLeft = 8;
                h.Title = Kit.Caps(SpotTitle(hot.Spot), Theme.Amber);
                h.Hint = Kit.Text("", Theme.FsTiny, Theme.Text);
                h.Hint.style.whiteSpace = WhiteSpace.NoWrap;
                col.Add(h.Title); col.Add(h.Hint);
                tag.Add(col);
                area.Add(tag);
                h.Tag = tag;
                tag.RegisterCallback<GeometryChangedEvent>(_ => tag.style.marginLeft = -tag.resolvedStyle.width / 2);

                var hh = h;
                area.RegisterCallback<PointerEnterEvent>(_ => Hover(hh, true));
                area.RegisterCallback<PointerLeaveEvent>(_ => Hover(hh, false));
                Kit.Click(area, () =>
                {
                    Tween.Pulse(hh.Tag, 0.05f, 0.25f);
                    _shell?.Show(SpotScreen(hh.Hot.Spot));
                });
                Kit.Tip(area, () => SpotTip(hh.Hot.Spot));
                _hotL.Add(area);
                _hots.Add(h);
            }
            UpdateHints();
        }

        private static void Hover(HotSpotEl h, bool on)
        {
            h.Over = on;
            if (on) Sfx.Tick(1.3f);
            float from = h.Glow.resolvedStyle.opacity;
            Tween.To(on ? 0.16f : 0.22f, k =>
            {
                float v = Mathf.Lerp(from, on ? 1 : 0, k);
                h.Glow.style.opacity = v;
                h.Tag.style.opacity = v;
                h.Tag.style.translate = new Translate(0, (1 - v) * 6);
                h.Marker.style.opacity = on ? 1 - v : Mathf.Max(0.45f, 1 - v);
            }, Tween.OutCubic, null, 0, h.Glow);
        }

        private static IconKind SpotIcon(LabSpot s)
        {
            switch (s)
            {
                case LabSpot.Bench: return IconKind.Bench;
                case LabSpot.Research: return IconKind.Research;
                case LabSpot.Offers: return IconKind.Offers;
                default: return IconKind.Products;
            }
        }

        private string SpotTitle(LabSpot s)
        {
            switch (s)
            {
                case LabSpot.Bench: return "Bench";
                case LabSpot.Research: return _m.Workshop ? "Research board" : "Research shelf";
                case LabSpot.Offers: return "Deal desk";
                default: return "Device shelf";
            }
        }

        private static ScreenId SpotScreen(LabSpot s)
        {
            switch (s)
            {
                case LabSpot.Bench: return ScreenId.Bench;
                case LabSpot.Research: return ScreenId.Research;
                case LabSpot.Offers: return ScreenId.Offers;
                default: return ScreenId.Products;
            }
        }

        private void UpdateHints()
        {
            foreach (var h in _hots) h.Hint.text = SpotHint(h.Hot.Spot);
        }

        private static string SpotHint(LabSpot s)
        {
            var g = G;
            if (g == null) return "";
            switch (s)
            {
                case LabSpot.Bench:
                {
                    foreach (var p in g.S.Products)
                        if (p.Owner < 0 && p.Stage == (int)ProductStage.Prototyping)
                            return p.Name + " prototype: " + Plural(Math.Max(0, p.ReadyWeek - g.S.Week), "week") + " left";
                    return "Design and prototype devices";
                }
                case LabSpot.Research:
                {
                    int busy = 0;
                    foreach (var b in g.S.Bays) if (b.Track >= 0) busy++;
                    return busy + " of " + g.S.Bays.Count + " bays busy · " + g.RpPerWeek().ToString("0.0") + " RP a week";
                }
                case LabSpot.Offers:
                {
                    int n = g.OpenOffers();
                    return n == 0 ? "No offers on the desk" : Plural(n, "offer") + " waiting";
                }
                default:
                {
                    int onSale = 0, shipped = 0;
                    foreach (var p in g.S.Products) if (p.Owner < 0) { if (p.LaunchWeek >= 0) shipped++; if (g.OnSale(p)) onSale++; }
                    if (shipped == 0) return "Nothing shipped yet";
                    return onSale + " on sale · " + Plural(g.S.Trophies.Count, "trophy", "trophies");
                }
            }
        }

        private static string SpotTip(LabSpot s)
        {
            var g = G;
            if (g == null) return "";
            switch (s)
            {
                case LabSpot.Bench:
                {
                    int designs = 0;
                    foreach (var d in g.S.Designs) if (d.Owner < 0) designs++;
                    return "Open the Bench" + Key("F3") + ". " + Plural(designs, "design") + " on file. Prototypes cost tooling up front and take a few weeks to power on.";
                }
                case LabSpot.Research:
                {
                    var parts = new List<string>();
                    foreach (var b in g.S.Bays)
                    {
                        if (b.Track < 0) { parts.Add("one bay idle"); continue; }
                        var td = Defs.Tier((TrackId)b.Track, b.Tier);
                        if (td != null) parts.Add(td.Name + " " + b.RpDone.ToString("0") + "/" + td.Rp + " RP");
                    }
                    return "Open Research" + Key("F4") + ". " + string.Join(", ", parts.ToArray()) + ". You make " + g.RpPerWeek().ToString("0.0") + " RP a week; with no active bay it is lost.";
                }
                case LabSpot.Offers:
                {
                    int n = g.OpenOffers();
                    if (n == 0) return "Open the deal desk" + Key("F7") + ". Retailers, liquidators and investors write in when you have something they want.";
                    int soonest = int.MaxValue; string who = "";
                    foreach (var o in g.S.Offers) if (!o.Accepted && o.Deadline - g.S.Week < soonest) { soonest = o.Deadline - g.S.Week; who = o.Counterparty; }
                    return "Open the deal desk" + Key("F7") + ". " + Plural(n, "offer") + " waiting; " + who + "'s expires in " + Plural(Math.Max(0, soonest), "week") + ".";
                }
                default:
                {
                    long units = 0; int shipped = 0;
                    foreach (var p in g.S.Products) if (p.Owner < 0 && p.LaunchWeek >= 0) { shipped++; units += p.Units; }
                    string t = "Open Products" + Key("F6") + ". " + Plural(shipped, "device") + " shipped, " + Game.Units(units) + " units sold in all.";
                    if (g.S.Trophies.Count > 0) t += " Trophies: " + string.Join("; ", g.S.Trophies.ToArray()) + ".";
                    return t;
                }
            }
        }

        /// <summary>" (F3)" with a mouse and keyboard; nothing on touch (no keys there).</summary>
        private static string Key(string k) { return Layout.Touch ? "" : " (" + k + ")"; }

        private static string Plural(int n, string one, string many = null) { return n + " " + (n == 1 ? one : (many ?? one + "s")); }
    }
}
