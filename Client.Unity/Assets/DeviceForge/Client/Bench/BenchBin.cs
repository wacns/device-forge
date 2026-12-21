using System;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;
using Axis = DeviceForge.Core.Axis;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// The parts bin (§13.2). Each entry shows what the part adds to this design (cost, heat, draw, points, stamina
    /// lost) and its placement rule; drag it onto the board, or tap it to arm it and then tap the board. The last
    /// entry is the battery tool.
    ///
    /// Two looks: drawers (Wide with a mouse, today's column beside the board) and rows (Compact, Regular and any
    /// touch run: 56 u rows with an ⓘ button, docs/LAYOUT.md §4.2). Rows tell a drag from a scroll (§5.3): after 8 u of
    /// movement a mostly horizontal move toward the board is a drag, a mostly vertical one scrolls; a 300 ms press
    /// starts a drag whatever the direction; a tap arms the part.
    /// </summary>
    public sealed class BenchBin : VisualElement
    {
        /// <summary>kind, pointer id, world position, touch, moved (the finger already travelled).</summary>
        public Action<PartKind, int, Vector2, bool, bool> BeginDrag;
        /// <summary>A tap on an unplaced part (touch path): arm it.</summary>
        public Action<PartKind> Arm;
        /// <summary>A tap on a part already on the board: select it there.</summary>
        public Action<PartKind> PlacedTap;
        public Action BatteryTool;
        /// <summary>+1 when the board is to the right of the bin, −1 when it is to the left (Compact panel).</summary>
        public int TowardBoard = 1;

        public readonly bool Rows;
        private readonly Entry[] _entries = new Entry[5];
        private VisualElement _battery;
        private Label _batteryLine, _batteryState, _batteryAction;
        private bool _readOnly;
        private bool _narrow;              // rows under 300 u: no room for the model name and the heat figure (they are in the ⓘ tip)
        private Action _reset;
        private readonly ScrollView _scroll;
        private static readonly string[] RuleBadge = { "ANYWHERE", "TOP/BOTTOM", "ANY EDGE", "ANYWHERE", "ANY EDGE" };

        // drag-vs-scroll for a pressed row
        private int _pending = -1, _pendingId = -1;
        private Vector2 _p0, _pLast;
        private IVisualElementScheduledItem _longPress;

        private sealed class Entry
        {
            public VisualElement Root;
            public Label Name, Tier, Foot, Cost, Heat, Draw, State;
            public Label[] Pts = new Label[3];
            public bool Placed;
            public string Figures;
        }

        public BenchBin(bool rows)
        {
            Rows = rows;
            style.flexShrink = 0;
            style.minHeight = 0;
            if (!rows)
            {
                style.width = 224;
                var head = Kit.Row(8);
                head.Add(Kit.Caps("Parts bin"));
                head.Add(Kit.Spacer());
                var hint = Kit.Text("drag onto the board", Theme.FsTiny, Theme.TextFaint);
                head.Add(hint);
                head.style.marginBottom = 8;
                Add(head);
            }
            else style.flexGrow = 1;
            _scroll = Kit.Scroll();
            Add(_scroll);
            for (int k = 0; k < 5; k++)
            {
                _entries[k] = rows ? BuildRow((PartKind)k) : BuildDrawer((PartKind)k);
                _scroll.Add(_entries[k].Root);
            }
            _scroll.Add(rows ? BuildBatteryRow() : BuildBattery());

            if (rows) RegisterCallback<GeometryChangedEvent>(e =>
            {
                bool n = e.newRect.width > 0 && e.newRect.width < 300;
                if (n == _narrow) return;
                _narrow = n;
                _reset?.Invoke();
            });

            // drag-vs-scroll: watch the press from above the scroll view, which may capture the pointer to scroll
            RegisterCallback<PointerMoveEvent>(OnPendingMove, TrickleDown.TrickleDown);
            RegisterCallback<PointerUpEvent>(OnPendingUp, TrickleDown.TrickleDown);
            RegisterCallback<PointerCancelEvent>(_ => ClearPending(), TrickleDown.TrickleDown);
        }

        // ---------------------------------------------------------------- press handling (both looks)

        private void OnPress(PointerDownEvent e, PartKind k, Entry d)
        {
            if (e.button != 0) return;
            if (FromInfo(e.target as VisualElement)) return;
            bool touch = Layout.Touch || e.pointerType != UnityEngine.UIElements.PointerType.mouse;
            if (_readOnly && !touch) { if (d.Placed) PlacedTap?.Invoke(k); else Sfx.Error(); return; }
            if (!touch)
            {
                if (d.Placed) { Sfx.Error(); Tween.Shake(d.Root, 3, 0.25f); PlacedTap?.Invoke(k); return; }
                // mouse: the board takes the pointer now; a release without moving arms the part
                BeginDrag?.Invoke(k, e.pointerId, e.position, false, false);
                e.StopPropagation();
                return;
            }
            _pending = (int)k;
            _pendingId = e.pointerId;
            _p0 = _pLast = e.position;
            _longPress?.Pause();
            if (!d.Placed && !_readOnly)
                _longPress = schedule.Execute(() =>
                {
                    if (_pending != (int)k || _pendingId < 0) return;
                    int id = _pendingId;
                    ClearPending();
                    BeginDrag?.Invoke(k, id, _pLast, true, true);
                }).StartingIn(300);
        }

        private void OnPendingMove(PointerMoveEvent e)
        {
            if (_pending < 0 || e.pointerId != _pendingId) return;
            _pLast = e.position;
            var d = (Vector2)e.position - _p0;
            if (d.sqrMagnitude < 64) return;
            var k = (PartKind)_pending;
            int id = _pendingId;
            bool placed = _entries[_pending].Placed;
            ClearPending();
            if (!placed && !_readOnly && Mathf.Abs(d.x) > Mathf.Abs(d.y) && Mathf.Sign(d.x) == Mathf.Sign(TowardBoard))
            {
                BeginDrag?.Invoke(k, id, e.position, true, true);
                e.StopPropagation();
            }
            // otherwise the scroll view scrolls
        }

        private void OnPendingUp(PointerUpEvent e)
        {
            if (_pending < 0 || e.pointerId != _pendingId) return;
            var k = (PartKind)_pending;
            bool placed = _entries[_pending].Placed;
            ClearPending();
            if (FromInfo(e.target as VisualElement)) return;
            if (placed) { Sfx.Click(); PlacedTap?.Invoke(k); return; }
            if (_readOnly) { Sfx.Error(); return; }
            Arm?.Invoke(k);
        }

        private void ClearPending()
        {
            _pending = -1;
            _pendingId = -1;
            _longPress?.Pause();
        }

        private static bool FromInfo(VisualElement t)
        {
            for (var e = t; e != null; e = e.parent) if (e.ClassListContains("bench-info")) return true;
            return false;
        }

        // ---------------------------------------------------------------- rows (Compact, Regular, touch)

        private Entry BuildRow(PartKind k)
        {
            var d = new Entry();
            var root = new VisualElement();
            root.style.flexDirection = FlexDirection.Row;
            root.style.alignItems = Align.Center;
            root.style.minHeight = Theme.T.RowH2;
            root.style.backgroundColor = Theme.Raised;
            Kit.Radius(root, 8);
            Kit.Border(root, Theme.Hairline);
            root.style.borderLeftWidth = 3;
            root.style.borderLeftColor = BenchArt.PartAccent(k);
            root.style.paddingLeft = 8; root.style.paddingRight = 0;
            root.style.marginBottom = 6;
            Kit.Hit(root);

            var iconBox = new VisualElement();
            iconBox.pickingMode = PickingMode.Ignore;
            iconBox.style.width = 32; iconBox.style.height = 32; iconBox.style.flexShrink = 0;
            iconBox.style.backgroundColor = BenchArt.Package;
            Kit.Radius(iconBox, 7);
            iconBox.style.alignItems = Align.Center; iconBox.style.justifyContent = Justify.Center;
            iconBox.Add(new BenchArt.PartIcon(k, 22, BenchArt.PartAccent(k)));
            root.Add(iconBox);

            var mid = new VisualElement();
            mid.pickingMode = PickingMode.Ignore;
            mid.style.flexGrow = 1; mid.style.flexShrink = 1; mid.style.minWidth = 0;
            mid.style.marginLeft = 8;
            var l1 = Kit.Row(6);
            l1.pickingMode = PickingMode.Ignore;
            d.Name = Kit.Display(Defs.Part(k).Name, Theme.FsSmall, Theme.Text, true);
            d.Name.style.flexShrink = 0;
            d.Tier = Kit.Display("", Theme.FsTiny, Theme.TextDim);
            Ellipsis(d.Tier);
            l1.Add(d.Name); l1.Add(d.Tier);
            mid.Add(l1);
            var l2 = Kit.Row(6);
            l2.pickingMode = PickingMode.Ignore;
            l2.style.marginTop = 2;
            d.Pts[0] = Kit.Display("", Theme.FsTiny, Theme.TextDim);
            d.Heat = Kit.Display("", Theme.FsTiny, Theme.TextDim);
            d.Pts[2] = Kit.Display("", Theme.FsTiny, Theme.Blue);
            d.Pts[1] = Kit.Display("", Theme.FsTiny, Theme.TextDim);
            d.Draw = Kit.Display("", Theme.FsTiny, Theme.TextDim);
            d.Pts[1].style.display = DisplayStyle.None;
            d.Draw.style.display = DisplayStyle.None;
            foreach (var x in new[] { d.Pts[0], d.Heat, d.Pts[2] }) { x.style.flexShrink = 0; x.style.whiteSpace = WhiteSpace.NoWrap; }
            Ellipsis(d.Heat);
            Ellipsis(d.Pts[2]);
            // a narrow column (Regular's 240 u bin) must clip the figures line, not run it under the cost column
            mid.style.overflow = Overflow.Hidden;
            l2.style.overflow = Overflow.Hidden;
            l2.Add(d.Pts[0]); l2.Add(d.Heat); l2.Add(d.Pts[2]);
            mid.Add(l2);
            mid.Add(d.Pts[1]); mid.Add(d.Draw);
            root.Add(mid);

            var right = new VisualElement();
            right.pickingMode = PickingMode.Ignore;
            right.style.alignItems = Align.FlexEnd;
            right.style.flexShrink = 0;
            right.style.marginLeft = 6;
            d.Cost = Kit.Display("", Theme.FsSmall, Theme.Text, true);
            d.State = Kit.Display("", Theme.FsTiny, Theme.TextFaint);
            d.Foot = Kit.Display("", Theme.FsTiny, Theme.TextDim);
            d.Foot.style.display = DisplayStyle.None;
            right.Add(d.Cost); right.Add(d.State); right.Add(d.Foot);
            root.Add(right);

            var info = Kit.BenchToolButton(Kit.BenchGlyph.Info, "", () => { }, Kit.BtnKind.Ghost, true, Theme.TextDim);
            info.AddToClassList("bench-info");
            info.style.marginLeft = 2;
            Kit.Tip(info, () => Explain(k, d));
            info.clicked += () => Kit.OpenTip(info);
            root.Add(info);

            root.RegisterCallback<PointerDownEvent>(e => OnPress(e, k, d));
            d.Root = root;
            return d;
        }

        private static void Ellipsis(Label l)
        {
            l.style.flexShrink = 1;
            l.style.minWidth = 0;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.overflow = Overflow.Hidden;
            l.style.textOverflow = TextOverflow.Ellipsis;
            l.AddToClassList("df-ellipsis");
        }

        private VisualElement BuildBatteryRow()
        {
            var root = new VisualElement();
            root.style.flexDirection = FlexDirection.Row;
            root.style.alignItems = Align.Center;
            root.style.minHeight = Theme.T.RowH2;
            root.style.backgroundColor = Theme.Raised;
            Kit.Radius(root, 8);
            Kit.Border(root, Theme.Hairline);
            root.style.borderLeftWidth = 3;
            root.style.borderLeftColor = Theme.Blue;
            root.style.paddingLeft = 8; root.style.paddingRight = 8;
            var iconBox = new VisualElement();
            iconBox.pickingMode = PickingMode.Ignore;
            iconBox.style.width = 32; iconBox.style.height = 32; iconBox.style.flexShrink = 0;
            iconBox.style.backgroundColor = Theme.Hex(0x14243A);
            Kit.Radius(iconBox, 7);
            iconBox.style.alignItems = Align.Center; iconBox.style.justifyContent = Justify.Center;
            iconBox.Add(new Icon(IconKind.Battery, 20, Theme.Blue));
            root.Add(iconBox);
            var mid = new VisualElement();
            mid.pickingMode = PickingMode.Ignore;
            mid.style.flexGrow = 1; mid.style.flexShrink = 1; mid.style.minWidth = 0;
            mid.style.marginLeft = 8;
            var name = Kit.Display("Battery tool", Theme.FsSmall, Theme.Text, true);
            mid.Add(name);
            _batteryState = Kit.Display("", Theme.FsTiny, Theme.Blue);
            Ellipsis(_batteryState);
            mid.Add(_batteryState);
            _batteryLine = Kit.Display("", Theme.FsTiny, Theme.TextDim);
            _batteryLine.style.display = DisplayStyle.None;
            mid.Add(_batteryLine);
            root.Add(mid);
            _batteryAction = Kit.Display("PLACE", Theme.FsTiny, Theme.Amber, true);
            _batteryAction.pickingMode = PickingMode.Ignore;
            _batteryAction.style.height = 32;
            _batteryAction.style.paddingLeft = _batteryAction.style.paddingRight = 12;
            _batteryAction.style.unityTextAlign = TextAnchor.MiddleCenter;
            _batteryAction.style.flexShrink = 0;
            Kit.Radius(_batteryAction, 8);
            Kit.Border(_batteryAction, Theme.AmberDeep);
            root.Add(_batteryAction);
            Kit.Click(root, () => { if (_readOnly) { Sfx.Error(); return; } BatteryTool?.Invoke(); });
            Kit.Tip(root, BatteryWhy);
            _battery = root;
            return root;
        }

        // ---------------------------------------------------------------- drawers (Wide, mouse)

        private Entry BuildDrawer(PartKind k)
        {
            var d = new Entry();
            var root = new VisualElement();
            root.style.backgroundColor = Theme.Raised;
            Kit.Radius(root, 10);
            Kit.Border(root, Theme.Hairline);
            Kit.Pad(root, 8);
            root.style.paddingLeft = 10;
            root.style.marginBottom = 7;
            root.style.borderLeftWidth = 3;
            root.style.borderLeftColor = BenchArt.PartAccent(k);
            Kit.Hit(root);

            var top = Kit.Row(8);
            var iconBox = new VisualElement();
            iconBox.style.width = 34; iconBox.style.height = 34;
            iconBox.style.backgroundColor = BenchArt.Package;
            Kit.Radius(iconBox, 7);
            iconBox.style.alignItems = Align.Center; iconBox.style.justifyContent = Justify.Center;
            iconBox.Add(new BenchArt.PartIcon(k, 24, BenchArt.PartAccent(k)));
            top.Add(iconBox);
            var names = new VisualElement();
            names.style.flexGrow = 1;
            d.Name = Kit.Display(Defs.Part(k).Name, Theme.FsSmall, Theme.Text, true);
            d.Tier = Kit.Display("", 12, Theme.TextDim);
            names.Add(d.Name); names.Add(d.Tier);
            top.Add(names);
            var right = new VisualElement();
            right.style.alignItems = Align.FlexEnd;
            d.Foot = Kit.Display("", 12, Theme.TextDim);
            d.Foot.style.paddingLeft = d.Foot.style.paddingRight = 6;
            d.Foot.style.height = 18;
            d.Foot.style.unityTextAlign = TextAnchor.MiddleCenter;
            Kit.Radius(d.Foot, 5);
            Kit.Border(d.Foot, Theme.Hairline);
            right.Add(d.Foot);
            d.State = Kit.Display("", 12, Theme.TextFaint);
            d.State.style.marginTop = 2;
            right.Add(d.State);
            top.Add(right);
            root.Add(top);

            var nums = Kit.Row(8);
            nums.style.marginTop = 8;
            d.Cost = Kit.Display("", Theme.FsTiny, Theme.Text, true);
            d.Heat = Kit.Display("", Theme.FsTiny, Theme.TextDim);
            d.Draw = Kit.Display("", Theme.FsTiny, Theme.TextDim);
            nums.Add(d.Cost); nums.Add(d.Heat); nums.Add(d.Draw);
            root.Add(nums);

            var pts = Kit.Row(8);
            pts.style.marginTop = 3;
            for (int i = 0; i < 3; i++) { d.Pts[i] = Kit.Display("", Theme.FsTiny, Theme.TextDim); pts.Add(d.Pts[i]); }
            root.Add(pts);

            root.RegisterCallback<PointerEnterEvent>(_ => { if (!d.Placed && !_readOnly) { root.style.backgroundColor = Theme.Raised2; root.style.translate = new Translate(2, 0); } });
            root.RegisterCallback<PointerLeaveEvent>(_ => { root.style.backgroundColor = d.Root.userData is bool armed && armed ? Theme.Hex(0x342C1E) : Theme.Raised; root.style.translate = new Translate(0, 0); });
            root.RegisterCallback<PointerDownEvent>(e => OnPress(e, k, d));
            Kit.BenchTip(root, () => Explain(k, d));
            d.Root = root;
            return d;
        }

        private VisualElement BuildBattery()
        {
            var root = new VisualElement();
            root.style.backgroundColor = Theme.Raised;
            Kit.Radius(root, 10);
            Kit.Border(root, Theme.Hairline);
            Kit.Pad(root, 8);
            root.style.paddingLeft = 10;
            root.style.borderLeftWidth = 3;
            root.style.borderLeftColor = Theme.Blue;
            var top = Kit.Row(8);
            var iconBox = new VisualElement();
            iconBox.style.width = 34; iconBox.style.height = 34;
            iconBox.style.backgroundColor = Theme.Hex(0x14243A);
            Kit.Radius(iconBox, 7);
            iconBox.style.alignItems = Align.Center; iconBox.style.justifyContent = Justify.Center;
            iconBox.Add(new Icon(IconKind.Battery, 22, Theme.Blue));
            top.Add(iconBox);
            var names = new VisualElement();
            names.style.flexGrow = 1;
            names.Add(Kit.Display("Battery", Theme.FsSmall, Theme.Text, true));
            _batteryLine = Kit.Display("", 12, Theme.TextDim);
            names.Add(_batteryLine);
            top.Add(names);
            var key = Kit.Display("B", 12, Theme.TextDim);
            key.style.width = 20; key.style.height = 20; key.style.unityTextAlign = TextAnchor.MiddleCenter;
            Kit.Radius(key, 5); Kit.Border(key, Theme.Hairline);
            top.Add(key);
            root.Add(top);
            _batteryState = Kit.Display("", 12, Theme.Blue);
            _batteryState.style.marginTop = 4;
            root.Add(_batteryState);
            root.RegisterCallback<PointerEnterEvent>(_ => { if (!_readOnly) root.style.backgroundColor = Theme.Raised2; });
            root.RegisterCallback<PointerLeaveEvent>(_ => root.style.backgroundColor = Theme.Raised);
            Kit.Click(root, () => { if (_readOnly) { Sfx.Error(); return; } BatteryTool?.Invoke(); });
            Kit.BenchTip(root, BatteryWhy);
            _battery = root;
            return root;
        }

        // ---------------------------------------------------------------- words

        private string Explain(PartKind k, Entry d)
        {
            bool touch = Layout.Touch;
            return (d.Figures != null ? d.Figures + "\n\n" : "") + BenchModel.PartBlurb[(int)k] + "\nPlacement: " + BenchModel.PartRule[(int)k] + "." +
                   (d.Placed
                       ? (touch ? "\n\nAlready on the board: drag it there to move it, or tap it and use Remove." : "\n\nAlready on the board: drag it there to move it, or select it and press Del to take it off.")
                       : (touch ? "\n\nDrag it sideways onto the board, press and hold to pick it up, or tap it and then tap the board. The figures are what it adds to this design."
                                : "\n\nDrag it onto the board, or click it and then click the board. The figures are what this part adds to the current design."));
        }

        private string BatteryWhy()
        {
            bool touch = Layout.Touch;
            return (touch ? "Tap here, then tap a free cell on the board" : "Click (or press B), then click a free cell on the board") +
                   ": the battery fills the largest free rectangle around it. You can also drag the battery on the board.\n\n" +
                   "Every cell a part takes is a cell the battery loses. The battery is one rectangle of at least " + Defs.MinBatteryCells + " cells; free cells outside it are dead space.";
        }

        // ---------------------------------------------------------------- data in

        public void Set(BenchSnap s, bool readOnly, bool batteryTool, int armed)
        {
            _readOnly = readOnly;
            _reset = () => Set(s, readOnly, batteryTool, armed);
            for (int k = 0; k < 5; k++)
            {
                var d = _entries[k];
                var bp = s.Parts[k];
                d.Placed = bp.Placed;
                bool isArmed = armed == k;
                d.Root.userData = isArmed;
                string tier = bp.TierName + (BenchModel.TrackOf((PartKind)k).HasValue ? "  ·  t" + bp.Tier : "");
                d.Foot.text = bp.W + "×" + bp.H;
                d.Cost.text = "+" + Kit.BenchMoney(bp.Cost);
                d.Heat.text = bp.Heat.ToString("0.00") + " W heat";
                d.Draw.text = bp.Draw.ToString("0.00") + " W";
                // the two biggest axis gains, then the stamina it costs
                int a = -1, b2 = -1;
                for (int i = 0; i < 5; i++)
                {
                    if (i == (int)Axis.Stamina || bp.Axis[i] < 0.05) continue;
                    if (a < 0 || bp.Axis[i] > bp.Axis[a]) { b2 = a; a = i; }
                    else if (b2 < 0 || bp.Axis[i] > bp.Axis[b2]) b2 = i;
                }
                SetPts(d.Pts[0], a, bp);
                SetPts(d.Pts[1], b2, bp);
                d.Pts[2].text = bp.Hours < -0.05 ? "−" + (-bp.Hours).ToString("0.0") + " h" : "";
                d.Pts[2].style.color = Theme.Blue;
                d.State.text = isArmed ? "PLACING" : bp.Placed ? "ON BOARD" : RuleBadge[k];
                d.State.style.color = isArmed ? Theme.Amber : bp.Placed ? Theme.Lime : Theme.TextDim;
                if (Rows)
                {
                    d.Tier.text = (_narrow ? "" : tier + "  ·  ") + bp.W + "×" + bp.H;
                    d.Heat.style.display = _narrow ? DisplayStyle.None : DisplayStyle.Flex;
                    d.Figures = bp.TierName + "  ·  +" + Kit.BenchMoney(bp.Cost) + "  ·  " + d.Heat.text + "  ·  " + bp.Draw.ToString("0.00") + " W draw";
                    d.Root.style.backgroundColor = isArmed ? Theme.Hex(0x342C1E) : Theme.Raised;
                    Kit.Border(d.Root, isArmed ? Theme.Amber : Theme.Hairline);
                    d.Root.style.borderLeftWidth = 3;
                    d.Root.style.borderLeftColor = BenchArt.PartAccent((PartKind)k);
                }
                else
                {
                    d.Tier.text = tier;
                    d.Root.style.backgroundColor = isArmed ? Theme.Hex(0x342C1E) : Theme.Raised;
                    Kit.Border(d.Root, isArmed ? Theme.Amber : Theme.Hairline);
                    d.Root.style.borderLeftWidth = 3;
                    d.Root.style.borderLeftColor = BenchArt.PartAccent((PartKind)k);
                }
                d.Root.style.opacity = readOnly ? 0.7f : bp.Placed ? 0.82f : 1f;
            }
            var b = s.B;
            _batteryLine.text = Defs.ChemistryName(s.D.CellsTier) + "  ·  " + Kit.BenchMoney(Defs.CellCostPerWh(s.D.CellsTier)) + "/Wh";
            string state = b.BatW > 0 ? b.BatW + " × " + b.BatH + " = " + b.BatteryCells + " cells  ·  " + b.Wh.ToString("0.0") + " Wh" : "NO BATTERY YET";
            if (Rows)
            {
                _batteryState.text = _narrow ? (batteryTool ? "Tap a free cell" : b.BatW > 0 ? b.BatteryCells + " cells · " + b.Wh.ToString("0.0") + " Wh" : "NO BATTERY YET")
                    : batteryTool ? "Tap a free cell on the board" : state + "  ·  " + Defs.ChemistryName(s.D.CellsTier);
                _batteryAction.text = batteryTool ? "CANCEL" : "PLACE";
            }
            else _batteryState.text = batteryTool ? "PICK A FREE CELL…" : state;
            _batteryState.style.color = batteryTool ? Theme.Amber : b.BatW > 0 ? Theme.Blue : Theme.Red;
            Kit.Border(_battery, batteryTool ? Theme.Amber : Theme.Hairline);
            _battery.style.borderLeftWidth = 3;
            _battery.style.borderLeftColor = Theme.Blue;
            _battery.style.opacity = readOnly ? 0.7f : 1f;
        }

        private static void SetPts(Label l, int axis, BenchPart bp)
        {
            if (axis < 0) { l.text = ""; return; }
            string[] shortNames = { "PERF", "SCRN", "STAM", "BUILD", "FEAT" };
            l.text = "+" + bp.Axis[axis].ToString("0.0") + " " + shortNames[axis];
            l.style.color = Theme.Axis[axis];
        }
    }
}
