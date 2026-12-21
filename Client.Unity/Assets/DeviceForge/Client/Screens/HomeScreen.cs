using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// Home: the lab (GAME_DESIGN §13.2). Left: the lab view (LabView draws it). Right: what needs
    /// you now (next steps, dilemmas, Expo), products on sale, research bays, open offers.
    /// </summary>
    public sealed class HomeScreen : Instrument
    {
        public override string Title { get { return "Lab"; } }
        private VisualElement _right;
        private VisualElement _labHost;

        public override void Build(VisualElement root)
        {
            root.style.flexDirection = FlexDirection.Row;
            _labHost = new VisualElement();
            _labHost.style.flexGrow = 1;
            _labHost.style.marginRight = Theme.Gap;
            Kit.Radius(_labHost, Theme.Radius);
            _labHost.style.overflow = Overflow.Hidden;
            _labHost.style.backgroundColor = Theme.Panel;
            var lab = LabHook.Create != null ? LabHook.Create() : null;
            if (lab != null) { lab.style.flexGrow = 1; _labHost.Add(lab); }
            root.Add(_labHost);
            var scroll = Kit.Scroll();
            scroll.style.width = 560;
            scroll.style.flexGrow = 0;
            _right = scroll.contentContainer;
            root.Add(scroll);
        }

        public override void Refresh()
        {
            if (G == null) return;
            _right.Clear();
            HomeCards.Build(_right, G, Shell);
        }
    }

    /// <summary>Hooks so the lab illustration and the home cards can live in their own files.</summary>
    public static class LabHook
    {
        public static System.Func<VisualElement> Create;
    }

    public static partial class HomeCards
    {
        public static void Build(VisualElement host, Game g, Shell shell)
        {
            var next = Kit.Card();
            next.Add(Kit.Caps("What now", Theme.Amber));
            foreach (var line in NextSteps(g))
            {
                var r = new VisualElement();
                r.AddToClassList("df-row");
                r.Add(Kit.Dot(Theme.Amber, 8));
                var l = Kit.Text(line.Key, Theme.Fs);
                l.style.marginLeft = 10; l.style.flexShrink = 1;
                r.Add(l);
                var target = line.Value;
                r.RegisterCallback<ClickEvent>(_ => shell.Show(target));
                next.Add(r);
            }
            host.Add(next);
        }

        public static List<KeyValuePair<string, ScreenId>> NextSteps(Game g)
        {
            var list = new List<KeyValuePair<string, ScreenId>>();
            bool anyProduct = false;
            foreach (var p in g.S.Products) if (p.Owner < 0) { anyProduct = true; break; }
            if (!anyProduct) list.Add(new KeyValuePair<string, ScreenId>("Open the Bench and finish the Pip 1, then start its prototype.", ScreenId.Bench));
            bool idleBay = false;
            foreach (var b in g.S.Bays) if (b.Track < 0) idleBay = true;
            if (idleBay) list.Add(new KeyValuePair<string, ScreenId>("A research bay is idle: research points are being lost.", ScreenId.Research));
            foreach (var p in g.S.Products)
            {
                if (p.Owner >= 0) continue;
                if (p.Stage == (int)ProductStage.Ready && !p.LaunchCommitted) list.Add(new KeyValuePair<string, ScreenId>("The " + p.Name + " prototype is ready: set its price and launch it.", ScreenId.Products));
                if ((p.Stage == (int)ProductStage.Prototyping || p.Stage == (int)ProductStage.Ready) && p.Batches.Count == 0 && p.Stock == 0) list.Add(new KeyValuePair<string, ScreenId>("Order a first batch of the " + p.Name + ": it only goes on sale when stock arrives.", ScreenId.Products));
            }
            if (g.OpenOffers() > 0) list.Add(new KeyValuePair<string, ScreenId>(g.OpenOffers() + " offer(s) waiting on the deal desk.", ScreenId.Offers));
            if (list.Count == 0) list.Add(new KeyValuePair<string, ScreenId>("All quiet. Press 2 or 3 to let time run.", ScreenId.Home));
            return list;
        }
    }
}
