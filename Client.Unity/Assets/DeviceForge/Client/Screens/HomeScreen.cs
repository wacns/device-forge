using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// Home: the lab (GAME_DESIGN §13.2, docs/LAYOUT.md §4.1). Left: the lab illustration (Lab/LabView.cs) with the
    /// facility plate and the timer chips over it. Right: the card column (what needs you now, decisions, the Expo,
    /// products on sale, research bays, the deal desk and a company snapshot).
    /// Frames: Wide = today (column 560); Regular (area of 1000 x 600 or more) = column 380 with the timer chips in a
    /// 44 u row under the lab; Compact (and small Regular areas) = Stage+Panel, column 42% of the width (276..333),
    /// a one-line plate and at most 3 timer chips over the lab.
    /// </summary>
    public sealed class HomeScreen : Instrument
    {
        public override string Title { get { return "Lab"; } }
        private enum Frame { Compact, Regular, Wide }

        private VisualElement _labHost, _lab;
        private HomeCardsView _cards;
        private Label _facName, _facSub;
        private VisualElement _plate;
        private TimerChips _chips;
        private ScrollView _column;
        private Frame _frame;

        private Frame PickFrame()
        {
            if (Layout.Wide) return Frame.Wide;
            return Layout.UseCompactFrame(Shell.ContentSize) ? Frame.Compact : Frame.Regular;
        }

        /// <summary>Width of the card column for the current frame (LAYOUT §4.1).</summary>
        private float ColumnWidth()
        {
            switch (_frame)
            {
                case Frame.Wide: return 560;
                case Frame.Regular: return 380;
                default: return Mathf.Clamp(Shell.ContentSize.x * 0.42f, 276, 333);
            }
        }

        public override void Build(VisualElement root)
        {
            _frame = PickFrame();
            root.RegisterCallback<GeometryChangedEvent>(OnRootGeometry);   // the same method registers once
            root.style.flexDirection = FlexDirection.Row;

            var left = new VisualElement();
            left.name = "home-left";
            left.style.flexGrow = 1;
            left.style.flexShrink = 1;
            left.style.minWidth = 0;
            left.style.marginRight = Theme.T.Gap;
            left.style.flexDirection = FlexDirection.Column;
            root.Add(left);

            _labHost = new VisualElement();
            _labHost.name = "home-lab";
            _labHost.style.flexGrow = 1;
            _labHost.style.minHeight = 0;
            Kit.Radius(_labHost, Theme.Radius);
            Kit.Border(_labHost, Theme.Hairline);
            _labHost.style.overflow = Overflow.Hidden;
            _labHost.style.backgroundColor = Theme.Hex(0x0B0D11);
            _lab = LabHook.Create != null ? LabHook.Create() : null;
            if (_lab != null)
            {
                _lab.style.position = Position.Absolute;
                _lab.style.left = 0; _lab.style.top = 0; _lab.style.right = 0; _lab.style.bottom = 0;
                _labHost.Add(_lab);
            }
            _labHost.Add(BuildPlate());
            var lv = _lab as Lab.LabView;
            if (lv != null) _plate.RegisterCallback<GeometryChangedEvent>(e => lv.KeepClear = e.newRect);
            left.Add(_labHost);

            _chips = new TimerChips(Shell, _frame != Frame.Compact ? 12 : Layout.Canvas.x < 700 ? 2 : 3, _frame == Frame.Compact);
            _chips.HideWhenEmpty = _frame != Frame.Wide;   // no timers: the lab takes the row
            if (_frame != Frame.Wide)
            {
                // Regular and Compact: the chips sit in their own 44 u row under the lab, so they never cover the art
                // or the lab's hotspots (touch targets must not overlap, LAYOUT R6)
                _chips.Root.style.marginTop = Theme.T.GapS;
                _chips.Root.style.flexShrink = 0;
                _chips.Root.style.minHeight = Theme.T.MinTarget;
                left.Add(_chips.Root);
            }
            else
            {
                _chips.Root.style.position = Position.Absolute;
                _chips.Root.style.left = Theme.Sp(18); _chips.Root.style.right = Theme.Sp(18); _chips.Root.style.bottom = Theme.Sp(16);
                _labHost.Add(_chips.Root);
            }

            _column = Kit.Scroll();
            _column.name = "home-cards";
            _column.style.width = ColumnWidth();
            _column.style.flexGrow = 0;
            _column.style.flexShrink = 0;
            root.Add(_column);
            _cards = new HomeCardsView(Shell);
            _cards.Mount(_column.contentContainer);
        }

        /// <summary>
        /// Shell.ContentSize still holds the previous layout while Layout.Changed fires, so the frame is checked again
        /// once the new size has really been laid out (a window resize, an iPad split view, a rotation).
        /// </summary>
        private void OnRootGeometry(GeometryChangedEvent e)
        {
            if (Root != null && e.oldRect.size != e.newRect.size) Root.schedule.Execute(() => { if (Root != null && Root.panel != null) OnLayout(); });
        }

        public override void OnLayout()
        {
            if (Root == null) return;
            if (PickFrame() != _frame)
            {
                // crossing the 1000 x 600 frame line inside Regular: build the other frame
                Root.Clear();
                Build(Root);
                OnShow();
                Refresh();
                return;
            }
            if (_column != null) _column.style.width = ColumnWidth();
        }

        private VisualElement BuildPlate()
        {
            bool compact = _frame == Frame.Compact;
            _plate = new VisualElement();
            _plate.name = "home-plate";
            _plate.style.position = Position.Absolute;
            _plate.style.left = Theme.Sp(18); _plate.style.top = Theme.Sp(16);
            _plate.style.paddingLeft = Theme.Sp(14); _plate.style.paddingRight = Theme.Sp(16);
            _plate.style.paddingTop = compact ? 6 : Theme.Sp(10); _plate.style.paddingBottom = compact ? 6 : Theme.Sp(11);
            _plate.style.backgroundColor = new Color(0.05f, 0.06f, 0.08f, 0.78f);
            Kit.Border(_plate, new Color(1, 1, 1, 0.07f));
            Kit.Radius(_plate, compact ? 8 : 10);
            if (compact)
            {
                // one line: THE LAB · Garage (the staff line is in the tip and on the Company screen)
                _plate.style.flexDirection = FlexDirection.Row;
                _plate.style.alignItems = Align.Center;
                _plate.Add(Kit.Caps("The lab ·", Theme.Amber));
                _facName = Kit.Display("", Theme.Fs, Theme.Text, true);
                _facName.style.marginLeft = 6;
                _facName.style.whiteSpace = WhiteSpace.NoWrap;
                _plate.Add(_facName);
                _facSub = null;
            }
            else
            {
                var cap = Kit.Caps("The lab", Theme.Amber);
                _plate.Add(cap);
                _facName = Kit.Display("", 26, Theme.Text, true);
                _facName.style.marginTop = 1;
                _plate.Add(_facName);
                _facSub = Kit.Text("", Theme.FsTiny, Theme.TextDim);
                _plate.Add(_facSub);
            }
            Kit.Tip(_plate, () =>
            {
                var g = G;
                if (g == null) return "";
                var f = g.Facility;
                string t = "The " + f.Name + ": room for " + f.StaffCap + " engineers, " + HomeCards.Plural(f.Bays, "research bay") + ", upkeep " + Game.Money(f.WeeklyCost) + " a week.";
                if (_facSub == null) t += " " + StaffLine(g) + ".";
                if (g.S.Facility < Defs.Facilities.Length)
                {
                    var n = Defs.Facilities[g.S.Facility];
                    string why;
                    t += g.CanUpgradeFacility(out why) ? " The " + n.Name + " is open to you (" + Game.Money(n.Cost) + ")." : " Next: the " + n.Name + ". " + why + ".";
                }
                return t + (Layout.Touch ? " Tap a prop in the room to open its screen." : " Click a prop in the room to open its screen.");
            });
            return _plate;
        }

        private static string StaffLine(Game g)
        {
            int busy = 0;
            foreach (var b in g.S.Bays) if (b.Track >= 0) busy++;
            return "Founder and " + HomeCards.Plural(g.S.Engineers, "engineer") + "  ·  " + busy + "/" + g.S.Bays.Count + (g.S.Bays.Count == 1 ? " bay busy" : " bays busy");
        }

        public override void OnShow()
        {
            _cards?.Replay();
        }

        public override void Refresh()
        {
            var g = G;
            if (g == null || _facName == null) return;
            var f = g.Facility;
            _facName.text = f.Name;
            if (_facSub != null) _facSub.text = StaffLine(g);
            (_lab as Lab.LabView)?.Sync();
            _chips.Refresh(g);
            _cards.Refresh(g);
        }
    }

    /// <summary>Hooks so the lab illustration and the home cards can live in their own files.</summary>
    public static class LabHook
    {
        public static Func<VisualElement> Create;
    }

    /// <summary>
    /// The timers along the bottom of the lab (§13.2 sketch): "[Pip 1 batch · 2 wks] [Li-ion · 60%]".
    /// Each chip has a thin progress line, a tip with the numbers behind it, and opens its screen.
    /// </summary>
    internal sealed class TimerChips
    {
        public readonly VisualElement Root;
        private readonly Shell _shell;
        private readonly Dictionary<string, Chip> _chips = new Dictionary<string, Chip>();
        private string _keys = "";
        private readonly int _max;
        private readonly bool _compact;
        /// <summary>Take no space while nothing is running.</summary>
        public bool HideWhenEmpty;

        private sealed class Chip
        {
            public VisualElement Root;
            public Label Text, Time;   // Time: Compact only, the second line
            public Kit.Bar Bar;
            public Func<string> Tip;
        }

        private struct Item
        {
            public string Key, Text, Tip;
            public IconKind Icon;
            public Color Color;
            public float Progress;   // 0..1, or -1 for none
            public Action<Shell> Open;
        }

        /// <param name="max">Most chips shown (3 on Compact: LAYOUT §4.1); the rest are in the Home cards.</param>
        /// <param name="compact">One row that never wraps; two-line chips (name, time left) that shrink and ellipsize the name.</param>
        public TimerChips(Shell shell, int max = 12, bool compact = false)
        {
            _shell = shell;
            _max = Math.Max(1, max);
            _compact = compact;
            Root = new VisualElement();
            Root.name = "home-timers";
            Root.pickingMode = PickingMode.Ignore;
            Root.style.flexDirection = FlexDirection.Row;
            Root.style.flexWrap = compact ? Wrap.NoWrap : Wrap.Wrap;
            Root.style.alignItems = Align.FlexEnd;
            if (compact) Root.style.overflow = Overflow.Hidden;
        }

        private static List<Item> Items(Game g)
        {
            var list = new List<Item>();
            var s = g.S;
            foreach (var p in s.Products)
            {
                if (p.Owner >= 0) continue;
                int pid = p.Id;
                if (p.Stage == (int)ProductStage.Prototyping)
                {
                    int total = Math.Max(1, p.ReadyWeek - p.CreatedWeek), left = Math.Max(0, p.ReadyWeek - s.Week);
                    list.Add(new Item { Key = "proto" + p.Id, Icon = IconKind.Bench, Color = Theme.Amber, Text = p.Name + " prototype · " + HomeCards.Weeks(left),
                        Progress = 1 - (float)left / total, Tip = "The " + p.Name + " prototype powers on " + Game.DateString(p.ReadyWeek) + ".",
                        Open = sh => { Session.SelectedProductId = pid; sh.Show(ScreenId.Products); } });
                }
                foreach (var b in p.Batches)
                {
                    int total = Math.Max(1, b.ArrivalWeek - b.OrderWeek), left = Math.Max(0, b.ArrivalWeek - s.Week);
                    var batch = b;
                    list.Add(new Item { Key = "batch" + p.Id + "_" + b.OrderWeek + "_" + b.Units, Icon = IconKind.Products, Color = Theme.Lime,
                        Text = p.Name + " batch · " + (left == 0 ? "lands now" : HomeCards.Weeks(left)), Progress = 1 - (float)left / total,
                        Tip = Game.Units(batch.Units) + " " + p.Name + " units arrive " + Game.DateString(batch.ArrivalWeek) + (batch.Rush ? " (rushed)" : "") + ". " + Game.Money(batch.Remaining) + " is due on delivery.",
                        Open = sh => { Session.SelectedProductId = pid; sh.Show(ScreenId.Products); } });
                }
                if (p.Stage == (int)ProductStage.Ready && p.LaunchCommitted && p.Stock <= 0)
                    list.Add(new Item { Key = "launch" + p.Id, Icon = IconKind.Play, Color = Theme.Lime, Text = p.Name + " launch · waits for stock", Progress = -1,
                        Tip = "The launch is set: the " + p.Name + " goes on sale the week its first batch lands.", Open = sh => sh.Show(ScreenId.Products) });
            }
            foreach (var b in s.Bays)
            {
                if (b.Track < 0) continue;
                var td = Defs.Tier((TrackId)b.Track, b.Tier);
                if (td == null || td.Rp <= 0) continue;
                float v = Mathf.Clamp01((float)(b.RpDone / td.Rp));
                var bay = b;
                list.Add(new Item { Key = "rs" + b.Track + "_" + b.Tier, Icon = IconKind.Flask, Color = Theme.Teal, Text = td.Name + " · " + (v * 100).ToString("0") + "%", Progress = v,
                    Tip = Defs.Track((TrackId)b.Track).Name + " " + td.Name + ": " + bay.RpDone.ToString("0") + " of " + td.Rp + " RP, about " + HomeCards.Weeks(ResearchCard.Eta(g, bay)) + " to go. " + td.Effect + ".",
                    Open = sh => sh.Show(ScreenId.Research) });
            }
            foreach (var o in s.Offers)
            {
                if (o.Accepted) continue;
                int total = Math.Max(1, o.Deadline - o.CreatedWeek), left = Math.Max(0, o.Deadline - s.Week);
                list.Add(new Item { Key = "of" + o.Id, Icon = IconKind.Offers, Color = left <= 1 ? Theme.Red : Theme.Amber, Text = o.Counterparty + " · " + (left == 0 ? "today" : HomeCards.Weeks(left)),
                    Progress = (float)left / total, Tip = "An offer from " + o.Counterparty + " expires " + Game.DateString(o.Deadline) + ".", Open = sh => sh.Show(ScreenId.Offers) });
            }
            foreach (var d in s.Dilemmas)
            {
                int total = Math.Max(1, d.Deadline - d.CreatedWeek), left = Math.Max(0, d.Deadline - s.Week);
                int id = d.Id;
                list.Add(new Item { Key = "dl" + d.Id, Icon = IconKind.Warn, Color = Theme.Warn, Text = "Decision · " + (left == 0 ? "today" : HomeCards.Weeks(left)), Progress = (float)left / total,
                    Tip = "A decision is waiting. If you let it lapse, the last option is chosen for you.", Open = sh => DilemmaCard.OpenDilemma(sh, id) });
            }
            if (s.ExpoInviteOpen)
            {
                int left = Math.Max(0, 39 - g.WeekOfYear);
                list.Add(new Item { Key = "expo", Icon = IconKind.Trophy, Color = Theme.Amber, Text = "Expo stand · " + (left == 0 ? "today" : HomeCards.Weeks(left)), Progress = left / 3f,
                    Tip = "The Pocket Expo invitation closes in week 39. The answer is on the Home column.", Open = sh => sh.Show(ScreenId.Home) });
            }
            return list;
        }

        public void Refresh(Game g)
        {
            var items = Items(g);
            if (items.Count > _max) items.RemoveRange(_max, items.Count - _max);
            if (HideWhenEmpty) Root.style.display = items.Count == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            var keys = new List<string>();
            foreach (var it in items) keys.Add(it.Key);
            string joined = string.Join("|", keys.ToArray());
            if (joined != _keys)
            {
                _keys = joined;
                var old = new Dictionary<string, Chip>(_chips);
                _chips.Clear();
                Root.Clear();
                int n = 0;
                foreach (var it in items)
                {
                    Chip c;
                    bool isNew = !old.TryGetValue(it.Key, out c);
                    if (isNew) c = Make(it);
                    _chips[it.Key] = c;
                    Root.Add(c.Root);
                    if (isNew) Tween.PopIn(c.Root, 0.3f, 0.04f * n++);
                }
            }
            foreach (var it in items)
            {
                Chip c;
                if (!_chips.TryGetValue(it.Key, out c)) continue;
                SetText(c, it.Text);
                string tip = it.Tip;
                c.Tip = () => tip;
                if (it.Progress >= 0) { c.Bar.style.display = DisplayStyle.Flex; c.Bar.SetValue(it.Progress); c.Bar.SetColor(it.Color); }
                else c.Bar.style.display = DisplayStyle.None;
            }
        }

        /// <summary>"Pip 1 batch · 2 wks" on one line, or split at the last dot into the chip's two Compact lines.</summary>
        private static void SetText(Chip c, string text)
        {
            int cut = c.Time != null ? text.LastIndexOf(" · ", StringComparison.Ordinal) : -1;
            c.Text.text = cut > 0 ? text.Substring(0, cut) : text;
            if (c.Time == null) return;
            c.Time.text = cut > 0 ? text.Substring(cut + 3) : "";
            c.Time.style.display = cut > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private Chip Make(Item it)
        {
            var c = new Chip();
            var t = Theme.T;
            bool big = !Layout.Wide || Layout.Touch;   // touch-sized chips: a 44 u hit (LAYOUT §2.3 chip, tappable)
            var e = new VisualElement();
            e.pickingMode = PickingMode.Position;
            e.style.flexDirection = FlexDirection.Column;
            e.style.justifyContent = Justify.Center;
            e.style.marginRight = Theme.Sp(8); e.style.marginTop = Theme.Sp(8);
            if (big) e.style.minHeight = t.MinTarget;
            if (_compact) { e.style.flexShrink = 1; e.style.minWidth = 88; }
            else e.style.flexShrink = 0;
            e.style.backgroundColor = new Color(0.05f, 0.06f, 0.08f, 0.86f);
            Kit.Border(e, new Color(it.Color.r, it.Color.g, it.Color.b, 0.35f));
            Kit.Radius(e, big ? t.RadiusCtl : 9);
            e.style.overflow = Overflow.Hidden;
            e.AddToClassList("df-card--hover");
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.flexGrow = 1;
            row.style.paddingLeft = 9; row.style.paddingRight = 11; row.style.paddingTop = _compact ? 2 : big ? 4 : 6; row.style.paddingBottom = _compact ? 1 : big ? 3 : 5;
            var ic = new Icon(it.Icon, 16, it.Color);
            ic.style.flexShrink = 0;
            row.Add(ic);
            c.Text = Kit.Display(it.Text, Theme.FsTiny, Theme.Text);
            c.Text.style.marginLeft = 7;
            c.Text.style.whiteSpace = WhiteSpace.NoWrap;
            if (_compact)
            {
                c.Text.style.flexShrink = 1;
                c.Text.style.overflow = Overflow.Hidden;
                c.Text.style.textOverflow = TextOverflow.Ellipsis;
                c.Text.AddToClassList("df-ellipsis");
            }
            if (_compact)
            {
                // two short lines: a long name is cut, the weeks left never are
                var lines = new VisualElement();
                lines.style.flexShrink = 1; lines.style.flexGrow = 1; lines.style.minWidth = 0;
                lines.style.marginLeft = 7;
                c.Text.style.marginLeft = 0;
                c.Time = Kit.Display("", Theme.FsTiny, it.Color, true);
                c.Time.style.whiteSpace = WhiteSpace.NoWrap;
                lines.Add(c.Text);
                lines.Add(c.Time);
                row.Add(lines);
                SetText(c, it.Text);
            }
            else row.Add(c.Text);
            e.Add(row);
            c.Bar = new Kit.Bar(it.Color, 2, new Color(1, 1, 1, 0.06f));
            Kit.Radius(c.Bar, 0);
            e.Add(c.Bar);
            var open = it.Open;
            Kit.Click(e, () => open?.Invoke(_shell));
            Kit.Tip(e, () => c.Tip != null ? c.Tip() : "");
            c.Root = e;
            return c;
        }
    }
}
