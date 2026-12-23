using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.Lab;
using DeviceForge.Client.Tutorial;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// Home: the Lab (docs/VISUAL.md §3.1). The room of the company fills the screen up to the card column on the right; its
    /// places are the doors to the other screens, with a bubble where something needs the player (Lab/LabRoom.cs). The column
    /// holds the goal, what waits for an answer, and the phone that sells best (HomeCards.View.cs).
    /// </summary>
    public sealed class HomeScreen : Instrument
    {
        public override string Title { get { return "Lab"; } }

        private LabRoom _room;
        private LabView _drawn;          // the old vector room, only when the room picture is missing
        private HomeCardsView _cards;
        private VisualElement _panel;

        private VisualElement _host;

        /// <summary>
        /// On a tablet or a desktop the cards lie in a strip under the room, so that the whole room stays in view; beside it
        /// the room would lose a third of its width. On a phone they stand in a column on the right.
        /// </summary>
        internal static bool Strip { get; private set; }

        // the points of the weeks that passed too fast to show one by one
        private readonly Dictionary<int, double> _points = new Dictionary<int, double>();
        private int _weeks;
        private float _flown = -10;
        private Game _of;

        private bool WantsStrip()
        {
            var c = Shell.ContentSize;
            return !Layout.Compact && c.x >= 760 && c.y >= 560 && c.x < c.y * 2f;
        }

        private float StripHeight() { return Layout.Wide ? 272 : 236; }

        private float ColumnWidth()
        {
            float w = Shell.ContentSize.x;
            return Layout.Wide ? 420 : Layout.UseCompactFrame(Shell.ContentSize) ? Mathf.Clamp(w * 0.32f, 216, 264) : Mathf.Clamp(w * 0.34f, 280, 360);
        }

        public override void Build(VisualElement root)
        {
            // the room runs to the edges of the screen area
            root.style.paddingLeft = root.style.paddingRight = root.style.paddingTop = root.style.paddingBottom = 0;
            _host = root;
            Strip = WantsStrip();
            root.style.flexDirection = Strip ? FlexDirection.Column : FlexDirection.Row;
            root.RegisterCallback<GeometryChangedEvent>(OnRootGeometry);   // the same method registers once

            var left = new VisualElement { name = "home-lab" };
            left.style.flexGrow = 1; left.style.flexShrink = 1; left.style.flexBasis = 0;
            left.style.minWidth = 0;
            left.style.overflow = Overflow.Hidden;
            root.Add(left);
            _room = null; _drawn = null;
            VisualElement view;
            if (Art.Has(LabRoom.RoomKey(G != null ? G.S.Facility : 1))) view = _room = new LabRoom(Shell);
            else view = _drawn = new LabView(Shell);
            view.style.position = Position.Absolute;
            view.style.left = view.style.right = view.style.top = view.style.bottom = 0;
            left.Add(view);

            var t = Theme.T;
            _panel = new VisualElement { name = "home-panel" };
            _panel.style.flexShrink = 0;
            if (Strip) { _panel.style.height = StripHeight(); _panel.style.paddingLeft = _panel.style.paddingRight = t.Pad; }
            else { _panel.style.width = ColumnWidth(); _panel.style.paddingLeft = t.Gap; _panel.style.paddingRight = 4; }
            Kit.PaintGradient(_panel, Theme.W.Top, Theme.W.Bottom);
            ScrollView column;
            if (Strip)
            {
                _panel.style.borderTopWidth = 3; _panel.style.borderTopColor = Theme.W.Edge;
                column = new ScrollView(ScrollViewMode.Horizontal) { horizontalScrollerVisibility = ScrollerVisibility.Hidden, verticalScrollerVisibility = ScrollerVisibility.Hidden };
                var cc = column.contentContainer;
                cc.style.flexDirection = FlexDirection.Row;
                cc.style.alignItems = Align.Stretch;
                cc.style.minWidth = Length.Percent(100);
                cc.style.height = StripHeight() - 3;
                cc.style.paddingTop = cc.style.paddingBottom = t.Gap;
            }
            else
            {
                _panel.style.borderLeftWidth = 3; _panel.style.borderLeftColor = Theme.W.Edge;
                column = Kit.Scroll();
                column.contentContainer.style.paddingTop = t.Gap;
                column.contentContainer.style.paddingRight = 4;
            }
            column.name = "home-cards";
            column.style.flexGrow = 1;
            _panel.Add(column);
            root.Add(_panel);
            _cards = new HomeCardsView(Shell);
            _cards.Mount(column.contentContainer);
        }

        /// <summary>
        /// Shell.ContentSize still holds the previous layout while Layout.Changed fires, so the width is set again once the
        /// new size has really been laid out (a window resize, an iPad split view, a rotation).
        /// </summary>
        private void OnRootGeometry(GeometryChangedEvent e)
        {
            if (Root != null && e.oldRect.size != e.newRect.size) Root.schedule.Execute(() => { if (Root != null && Root.panel != null) OnLayout(); });
        }

        public override void OnLayout()
        {
            if (Root == null || _panel == null) return;
            if (WantsStrip() != Strip && _host != null)
            {
                _host.Clear();
                Build(_host);
                Refresh();
            }
            else if (!Strip) _panel.style.width = ColumnWidth();
        }

        public override void OnShow() { _cards?.Replay(); }

        public override void OnHide() { Art.Release("scenes/room_"); }

        public override void Refresh()
        {
            var g = G;
            if (g == null || _cards == null) return;
            if (_room != null)
            {
                _room.Sync(g);
                // the lesson points at one thing at a time
                _room.SetSteps(Lesson.Active ? new List<HomeStep>() : HomeCards.Steps(g));
            }
            _drawn?.Sync();
            _cards.Refresh(g);
        }

        /// <summary>
        /// Every week a violet drop with its number rises from each head that had ideas and flies to the total in the top bar
        /// (docs/DEPTH.md 2.3). At 3x speed four weeks go together, and weeks shorter than a flight are saved up.
        /// </summary>
        private void FlyPoints()
        {
            if (_weeks == 0 || _room == null || Root == null || Root.panel == null) return;
            if (_weeks < (Session.Speed == 3 ? 4 : 1) || Time.unscaledTime - _flown < 0.55f) return;
            _flown = Time.unscaledTime;
            if (Shell.DropsFly)
            {
                var drops = new List<KeyValuePair<VisualElement, double>>();
                foreach (var kv in _points)
                {
                    var head = kv.Key >= 0 ? _room.HeadOf(kv.Key) : _room.Board;   // from the company: a launch, a card, a refund
                    if (head != null && kv.Value >= 0.05) drops.Add(new KeyValuePair<VisualElement, double>(head, kv.Value));
                }
                Reward.Drops(drops, Shell.RpTarget);
            }
            _points.Clear();
            _weeks = 0;
        }

        public override void OnWeek(List<GameEvent> events)
        {
            var g = G;
            if (!ReferenceEquals(g, _of)) { _of = g; _points.Clear(); _weeks = 0; }
            if (g == null || _room == null || Root == null || Root.panel == null || Shell.Current != ScreenId.Home) return;
            foreach (var d in Shell.TakeDrops())
            {
                double have;
                _points.TryGetValue(d.Person, out have);
                _points[d.Person] = have + d.Amount;
            }
            _weeks++;
            if (Session.Speed == 4) { _points.Clear(); _weeks = 0; }   // skipped weeks are only counted
            FlyPoints();
            foreach (var e in events)
                if (e.Kind == EventKind.PrototypeReady || e.Kind == EventKind.Launched || e.Kind == EventKind.ResearchDone) { _room.Cheer(); break; }
            if (!Shell.ModalOpen && !Lesson.Active)
                foreach (var e in events)
                    if (e.Kind == EventKind.PersonLevelUp) { string t = e.Text; int at = t.IndexOf(": ", StringComparison.Ordinal); _room.LevelUp(g.PersonById(e.Id), at > 0 ? t.Substring(at + 2) : t); }
            // the week's sales fly from the shelf to the purse, at the speeds where one can see it
            double sold = 0;
            foreach (var p in g.S.Products) if (p.Owner < 0 && g.OnSale(p) && p.Weekly.Count > 0) sold += p.Weekly[p.Weekly.Count - 1];
            if (sold > 0 && Session.Speed <= 2 && !Shell.ModalOpen) Reward.Fly("icons/cash", _room.Shelf, Shell.CashTarget, sold < 1000 ? 2 : sold < 5000 ? 3 : 5, 22);
        }
    }

    /// <summary>The old hook of the vector room (kept so that its own file can register itself).</summary>
    public static class LabHook
    {
        public static Func<VisualElement> Create;
    }
}
