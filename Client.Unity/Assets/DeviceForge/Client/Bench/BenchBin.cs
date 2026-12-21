using System;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;
using Axis = DeviceForge.Core.Axis;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// The parts bin (§13.2): a drawer column beside the board. Each drawer shows what the part adds
    /// to this design (cost, heat, draw, points, stamina lost) and its placement rule; drag it onto
    /// the board. The last drawer is the battery tool.
    /// </summary>
    public sealed class BenchBin : VisualElement
    {
        public Action<PartKind, PointerDownEvent> BeginDrag;
        public Action BatteryTool;

        private readonly Drawer[] _drawers = new Drawer[5];
        private VisualElement _battery;
        private Label _batteryLine, _batteryState;
        private bool _readOnly;
        private static readonly string[] RuleBadge = { "ANYWHERE", "TOP/BOTTOM", "ANY EDGE", "ANYWHERE", "ANY EDGE" };

        private sealed class Drawer
        {
            public VisualElement Root;
            public Label Name, Tier, Foot, Cost, Heat, Draw, State;
            public Label[] Pts = new Label[3];
            public bool Placed;
        }

        public BenchBin()
        {
            style.width = 224;
            style.flexShrink = 0;
            var head = Kit.Row(8);
            head.Add(Kit.Caps("Parts bin"));
            head.Add(Kit.Spacer());
            var hint = Kit.Text("drag onto the board", 11, Theme.TextFaint);
            head.Add(hint);
            head.style.marginBottom = 8;
            Add(head);
            var scroll = Kit.Scroll();
            Add(scroll);
            for (int k = 0; k < 5; k++)
            {
                _drawers[k] = BuildDrawer((PartKind)k);
                scroll.Add(_drawers[k].Root);
            }
            scroll.Add(BuildBattery());
        }

        private Drawer BuildDrawer(PartKind k)
        {
            var d = new Drawer();
            var root = new VisualElement();
            root.style.backgroundColor = Theme.Raised;
            Kit.Radius(root, 10);
            Kit.Border(root, Theme.Hairline);
            Kit.Pad(root, 8);
            root.style.paddingLeft = 10;
            root.style.marginBottom = 7;
            root.style.borderLeftWidth = 3;
            root.style.borderLeftColor = BenchArt.PartAccent(k);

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
            d.Tier = Kit.Display("", 11, Theme.TextDim);
            names.Add(d.Name); names.Add(d.Tier);
            top.Add(names);
            var right = new VisualElement();
            right.style.alignItems = Align.FlexEnd;
            d.Foot = Kit.Display("", 11, Theme.TextDim);
            d.Foot.style.paddingLeft = d.Foot.style.paddingRight = 6;
            d.Foot.style.height = 18;
            d.Foot.style.unityTextAlign = TextAnchor.MiddleCenter;
            Kit.Radius(d.Foot, 5);
            Kit.Border(d.Foot, Theme.Hairline);
            right.Add(d.Foot);
            d.State = Kit.Display("", 10, Theme.TextFaint);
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
            root.RegisterCallback<PointerLeaveEvent>(_ => { root.style.backgroundColor = Theme.Raised; root.style.translate = new Translate(0, 0); });
            root.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0) return;
                if (_readOnly) { Sfx.Error(); return; }
                if (d.Placed) { Sfx.Error(); Tween.Shake(root, 3, 0.25f); return; }
                BeginDrag?.Invoke(k, e);
                e.StopPropagation();
            });
            Kit.BenchTip(root, () => BenchModel.PartBlurb[(int)k] + "\nPlacement: " + BenchModel.PartRule[(int)k] + "." + (d.Placed ? "\n\nAlready on the board: drag it there to move it, or select it and press Del to take it off." : "\n\nThe figures are what this part adds to the current design."));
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
            _batteryLine = Kit.Display("", 11, Theme.TextDim);
            names.Add(_batteryLine);
            top.Add(names);
            var key = Kit.Display("B", 11, Theme.TextDim);
            key.style.width = 20; key.style.height = 20; key.style.unityTextAlign = TextAnchor.MiddleCenter;
            Kit.Radius(key, 5); Kit.Border(key, Theme.Hairline);
            top.Add(key);
            root.Add(top);
            _batteryState = Kit.Display("", 11, Theme.Blue);
            _batteryState.style.marginTop = 4;
            root.Add(_batteryState);
            root.RegisterCallback<PointerEnterEvent>(_ => { if (!_readOnly) root.style.backgroundColor = Theme.Raised2; });
            root.RegisterCallback<PointerLeaveEvent>(_ => root.style.backgroundColor = Theme.Raised);
            root.RegisterCallback<ClickEvent>(_ => { if (_readOnly) { Sfx.Error(); return; } Sfx.Click(); BatteryTool?.Invoke(); });
            Kit.BenchTip(root, () => "Click (or press B), then click a free cell on the board: the battery fills the largest free rectangle around it. You can also drag the battery on the board.\n\nEvery cell a part takes is a cell the battery loses. The battery is one rectangle of at least " + Defs.MinBatteryCells + " cells; free cells outside it are dead space.");
            _battery = root;
            return root;
        }

        public void Set(BenchSnap s, bool readOnly, bool batteryTool)
        {
            _readOnly = readOnly;
            for (int k = 0; k < 5; k++)
            {
                var d = _drawers[k];
                var bp = s.Parts[k];
                d.Placed = bp.Placed;
                d.Tier.text = bp.TierName + (BenchModel.TrackOf((PartKind)k).HasValue ? "  ·  t" + bp.Tier : "");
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
                d.State.text = bp.Placed ? "ON BOARD" : RuleBadge[k];
                d.State.style.color = bp.Placed ? Theme.Lime : Theme.TextFaint;
                d.Root.style.opacity = readOnly ? 0.5f : bp.Placed ? 0.62f : 1f;
            }
            var b = s.B;
            _batteryLine.text = Defs.ChemistryName(s.D.CellsTier) + "  ·  " + Kit.BenchMoney(Defs.CellCostPerWh(s.D.CellsTier)) + "/Wh";
            _batteryState.text = batteryTool ? "PICK A FREE CELL…" : b.BatW > 0 ? b.BatW + " × " + b.BatH + " = " + b.BatteryCells + " cells  ·  " + b.Wh.ToString("0.0") + " Wh" : "NO BATTERY YET";
            _batteryState.style.color = batteryTool ? Theme.Amber : b.BatW > 0 ? Theme.Blue : Theme.Red;
            Kit.Border(_battery, batteryTool ? Theme.Amber : Theme.Hairline);
            _battery.style.borderLeftWidth = 3;
            _battery.style.borderLeftColor = Theme.Blue;
            _battery.style.opacity = readOnly ? 0.5f : 1f;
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
