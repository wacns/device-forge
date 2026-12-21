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
    /// Home: the lab (GAME_DESIGN §13.2). Left: the lab illustration (Lab/LabView.cs) with the
    /// facility plate and the timer chips over it. Right, 560 px: what needs you now, decisions,
    /// the Expo, products on sale, research bays, the deal desk and a company snapshot.
    /// </summary>
    public sealed class HomeScreen : Instrument
    {
        public override string Title { get { return "Lab"; } }
        private VisualElement _labHost, _lab;
        private HomeCardsView _cards;
        private Label _facName, _facSub;
        private VisualElement _plate;
        private TimerChips _chips;

        public override void Build(VisualElement root)
        {
            root.style.flexDirection = FlexDirection.Row;

            _labHost = new VisualElement();
            _labHost.name = "home-lab";
            _labHost.style.flexGrow = 1;
            _labHost.style.marginRight = Theme.Gap;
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
            _chips = new TimerChips(Shell);
            _chips.Root.style.position = Position.Absolute;
            _chips.Root.style.left = 18; _chips.Root.style.right = 18; _chips.Root.style.bottom = 16;
            _labHost.Add(_chips.Root);
            root.Add(_labHost);

            var scroll = Kit.Scroll();
            scroll.style.width = 560;
            scroll.style.flexGrow = 0;
            scroll.style.flexShrink = 0;
            root.Add(scroll);
            _cards = new HomeCardsView(Shell);
            _cards.Mount(scroll.contentContainer);
        }

        private VisualElement BuildPlate()
        {
            _plate = new VisualElement();
            _plate.style.position = Position.Absolute;
            _plate.style.left = 18; _plate.style.top = 16;
            _plate.style.paddingLeft = 14; _plate.style.paddingRight = 16; _plate.style.paddingTop = 10; _plate.style.paddingBottom = 11;
            _plate.style.backgroundColor = new Color(0.05f, 0.06f, 0.08f, 0.78f);
            Kit.Border(_plate, new Color(1, 1, 1, 0.07f));
            Kit.Radius(_plate, 10);
            var cap = Kit.Caps("The lab", Theme.Amber);
            _plate.Add(cap);
            _facName = Kit.Display("", 26, Theme.Text, true);
            _facName.style.marginTop = 1;
            _plate.Add(_facName);
            _facSub = Kit.Text("", Theme.FsTiny, Theme.TextDim);
            _plate.Add(_facSub);
            Kit.Tip(_plate, () =>
            {
                var g = G;
                if (g == null) return "";
                var f = g.Facility;
                string t = "The " + f.Name + ": room for " + f.StaffCap + " engineers, " + HomeCards.Plural(f.Bays, "research bay") + ", upkeep " + Game.Money(f.WeeklyCost) + " a week.";
                if (g.S.Facility < Defs.Facilities.Length)
                {
                    var n = Defs.Facilities[g.S.Facility];
                    string why;
                    t += g.CanUpgradeFacility(out why) ? " The " + n.Name + " is open to you (" + Game.Money(n.Cost) + ")." : " Next: the " + n.Name + ". " + why + ".";
                }
                return t + " Click a prop in the room to open its screen.";
            });
            return _plate;
        }

        public override void OnShow()
        {
            _cards?.Replay();
        }

        public override void Refresh()
        {
            var g = G;
            if (g == null) return;
            var f = g.Facility;
            _facName.text = f.Name;
            int busy = 0;
            foreach (var b in g.S.Bays) if (b.Track >= 0) busy++;
            _facSub.text = "Founder and " + HomeCards.Plural(g.S.Engineers, "engineer") + "  ·  " + busy + "/" + g.S.Bays.Count + (g.S.Bays.Count == 1 ? " bay busy" : " bays busy");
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
    /// The timers along the bottom of the lab (§13.2 sketch): "[Pip 1 batch · 2 wks] [Li-ion 60%]".
    /// Each chip has a thin progress line, a tip with the numbers behind it, and opens its screen.
    /// </summary>
    internal sealed class TimerChips
    {
        public readonly VisualElement Root;
        private readonly Shell _shell;
        private readonly Dictionary<string, Chip> _chips = new Dictionary<string, Chip>();
        private string _keys = "";

        private sealed class Chip
        {
            public VisualElement Root;
            public Label Text;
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

        public TimerChips(Shell shell)
        {
            _shell = shell;
            Root = new VisualElement();
            Root.pickingMode = PickingMode.Ignore;
            Root.style.flexDirection = FlexDirection.Row;
            Root.style.flexWrap = Wrap.Wrap;
            Root.style.alignItems = Align.FlexEnd;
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
                list.Add(new Item { Key = "rs" + b.Track + "_" + b.Tier, Icon = IconKind.Flask, Color = Theme.Teal, Text = td.Name + " " + (v * 100).ToString("0") + "%", Progress = v,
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
                c.Text.text = it.Text;
                string tip = it.Tip;
                c.Tip = () => tip;
                if (it.Progress >= 0) { c.Bar.style.display = DisplayStyle.Flex; c.Bar.SetValue(it.Progress); c.Bar.SetColor(it.Color); }
                else c.Bar.style.display = DisplayStyle.None;
            }
        }

        private Chip Make(Item it)
        {
            var c = new Chip();
            var e = new VisualElement();
            e.pickingMode = PickingMode.Position;
            e.style.flexDirection = FlexDirection.Column;
            e.style.marginRight = 8; e.style.marginTop = 8;
            e.style.backgroundColor = new Color(0.05f, 0.06f, 0.08f, 0.86f);
            Kit.Border(e, new Color(it.Color.r, it.Color.g, it.Color.b, 0.35f));
            Kit.Radius(e, 9);
            e.style.overflow = Overflow.Hidden;
            e.AddToClassList("df-card--hover");
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.paddingLeft = 9; row.style.paddingRight = 11; row.style.paddingTop = 6; row.style.paddingBottom = 5;
            row.Add(new Icon(it.Icon, 16, it.Color));
            c.Text = Kit.Display(it.Text, Theme.FsTiny, Theme.Text);
            c.Text.style.marginLeft = 7;
            c.Text.style.whiteSpace = WhiteSpace.NoWrap;
            row.Add(c.Text);
            e.Add(row);
            c.Bar = new Kit.Bar(it.Color, 2, new Color(1, 1, 1, 0.06f));
            Kit.Radius(c.Bar, 0);
            e.Add(c.Bar);
            var open = it.Open;
            e.RegisterCallback<ClickEvent>(_ => { Sfx.Click(); open?.Invoke(_shell); });
            Kit.Tip(e, () => c.Tip != null ? c.Tip() : "");
            c.Root = e;
            return c;
        }
    }
}
