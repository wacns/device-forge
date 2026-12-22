using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.SetPieces;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Tutorial
{
    /// <summary>
    /// First-time cards for everything the lesson leaves out (docs/VISUAL.md §4.5): a picture, one line from Pip, "Got it".
    /// Each shows once per company, at most one in 20 seconds, never on top of something else, and never in companies that
    /// began before the lesson existed (unless the player asks for them in Settings).
    /// </summary>
    public static class Intro
    {
        private sealed class Card
        {
            public string Id, Picture, Line;
            public Func<Game, bool> When;      // watched here; null: the owner calls Show
            public ScreenId? Screen;           // shown when this screen is opened
            public Func<Game, string> Better;  // a picture that fits this company more closely
        }

        private const float Pause = 20;
        private static readonly Card[] Cards =
        {
            new Card { Id = "i_low", Picture = "scenes/ev_moneylow", Line = "We are in the red. Sell stock or borrow.", When = g => g.S.Cash < 0 },
            new Card { Id = "i_card", Picture = "scenes/card_exampromo", Line = "Life happens. Pick one. The price is on it.", When = g => g.S.Dilemmas.Count > 0,
                Better = g => ArtKeys.Choice(Core.Cards.Of((DilemmaType)g.S.Dilemmas[0].Type).Picture) },
            new Card { Id = "i_soldout", Picture = "scenes/ev_soldout", Line = "Empty shelves sell nothing. Order a bit earlier.",
                When = g => { foreach (var p in g.S.Products) if (p.Owner < 0 && p.SoldOutOnce) return true; return false; } },
            new Card { Id = "i_clone", Picture = "scenes/ev_clone", Line = "They copied you. Cheaper, too. Make something better.",
                When = g => { foreach (var p in g.S.Products) if (p.Owner >= 0 && p.CloneOf > 0 && p.LaunchWeek >= 0) return true; return false; } },
            new Card { Id = "i_rival", Picture = "people/boss_kobbel", Line = "A rival! They watch your price and your sales.", When = g => LastRival(g) >= 0,
                Better = g => ArtKeys.Boss(LastRival(g), false) },
            new Card { Id = "i_expo", Picture = "scenes/ev_expo", Line = "Only phones on a stand can win trophies.", When = g => g.S.ExpoInviteOpen },
            new Card { Id = "i_mini", Picture = "research/assembly_t2", Line = "Shrink one part. It frees space for good.", When = g => g.MiniPickDue },
            new Card { Id = "i_move", Picture = "scenes/ev_moving", Line = "We have outgrown the garage. Time to move!", When = g => { string why; return g.S.Facility == 1 && g.CanUpgradeFacility(out why); } },
            new Card { Id = "i_ending", Picture = "scenes/end_quiet", Line = "Last garage year. Make them remember us.", When = g => g.Year == Game.FirstEraEnd && g.S.EraEnd == EraEndState.NotYet },
            new Card { Id = "i_market", Picture = "parts/band_main", Line = "Every phone on sale, by price. Yours is the big one.", Screen = ScreenId.Market },
            new Card { Id = "i_company", Picture = "research/facility_1", Line = "More people think faster. They also want paying every week.", Screen = ScreenId.Company },
            new Card { Id = "i_money", Picture = "icons/nav_money", Line = "Coins in, coins out. Never let Piggy go under.", Screen = ScreenId.Finance },
            new Card { Id = "i_heat", Picture = "parts/board_hotspot", Line = "Two hot parts touching? Move them apart.", When = HotBoard },
            new Card { Id = "i_map", Picture = "research/track_silicon", Line = "Six roads. Each step makes one part better." },
            new Card { Id = "i_why", Picture = "people/pip_think", Line = "Every number has a reason. Tap the question mark." },
            new Card { Id = "i_stage", Picture = "research/venue_booth", Line = "A bigger show means more people know you." },
            new Card { Id = "i_ads", Picture = "research/market_flyers", Line = "Ads work every week, until you stop paying." },
            new Card { Id = "i_test", Picture = "research/focus_panel", Line = "Ask people first. A bigger group guesses better." },
            new Card { Id = "i_lead", Picture = "people/lead_05", Line = "Leads bring a talent. Look at their badge." },
            new Card { Id = "i_loan", Picture = "research/loan_small", Line = "Money today, a little back every week." },
        };

        private static Shell _shell;
        private static VisualElement _open;
        private static string _wanted;
        private static float _nextAt, _clearSince, _heatAt;
        private static bool _hot;

        /// <summary>A first-time card is on screen.</summary>
        public static bool Open { get { return _open != null && _shell.TopModal == _open; } }

        /// <summary>
        /// The owner of a system calls this when it is used for the first time ("i_map", "i_ads", "i_test", "i_stage", "i_why",
        /// "i_lead", "i_loan"). Safe to call every time: it shows once, and waits until nothing covers the game.
        /// </summary>
        public static void Show(string id)
        {
            if (!Wanted() || Lesson.Active || Seen(id) || Find(id) == null) return;
            _wanted = id;
        }

        /// <summary>Settings, "Show Pip's cards again".</summary>
        public static void Reset()
        {
            foreach (var c in Cards) LessonStore.Forget("seen." + c.Id);
            LessonStore.Mark("cards");
            Pip.Enabled = true;
            _nextAt = 0;
        }

        private static Card Find(string id) { foreach (var c in Cards) if (c.Id == id) return c; return null; }
        private static bool Seen(string id) { return LessonStore.Has("seen." + id); }

        private static bool Wanted()
        {
            return Session.G != null && Pip.Enabled && (LessonStore.Has("lesson") || LessonStore.Has("cards"));
        }

        private static int LastRival(Game g)
        {
            int rival = -1, week = 0;
            foreach (var p in g.S.Products)
                if (p.Owner >= 0 && p.LaunchWeek > week && p.LaunchWeek > g.S.Week - 4) { rival = p.Owner; week = p.LaunchWeek; }
            return rival;
        }

        /// <summary>The board on the bench has a hot spot (looked at once a second, while the Bench is open).</summary>
        private static bool HotBoard(Game g)
        {
            if (_shell.Current != ScreenId.Bench) return false;
            if (Time.unscaledTime < _heatAt) return _hot;
            _heatAt = Time.unscaledTime + 1;
            var d = g.DesignById(Session.SelectedDesignId);
            _hot = d != null && !d.Locked && g.Evaluate(d).HotSpots > 0;
            return _hot;
        }

        [AppInit(86)]
        private static void Init(Shell shell)
        {
            _shell = shell;
            Flows.ResetIntros = Reset;
            shell.Root.schedule.Execute(Frame).Every(200);
        }

        private static void Frame()
        {
            if (_shell == null) return;
            float now = Time.unscaledTime;
            if (!Wanted() || Lesson.Active || Session.G.S.Bankrupt) { _wanted = null; _clearSince = now; return; }
            if (_shell.ModalOpen || SetPiece.IsOpen || Flows.CardsWaiting > 0) { _clearSince = now; return; }
            if (now < _nextAt || now - _clearSince < 0.5f) return;
            var g = Session.G;
            var card = _wanted != null ? Find(_wanted) : null;
            _wanted = null;
            if (card == null)
                foreach (var c in Cards)
                {
                    if (Seen(c.Id)) continue;
                    bool on = false;
                    try { on = c.Screen.HasValue ? _shell.Current == c.Screen.Value : c.When != null && c.When(g); }
                    catch (Exception e) { Debug.LogException(e); LessonStore.Mark("seen." + c.Id); }
                    if (on) { card = c; break; }
                }
            if (card != null) Put(card, g, now);
        }

        private static void Put(Card c, Game g, float now)
        {
            LessonStore.Mark("seen." + c.Id);
            _nextAt = now + Pause;
            string picture = c.Picture;
            if (c.Better != null) try { picture = c.Better(g) ?? picture; } catch (Exception) { picture = c.Picture; }

            var body = new VisualElement();
            body.style.alignItems = Align.Center;
            bool scene = picture.StartsWith("scenes/", StringComparison.Ordinal);
            float h = Layout.Compact ? 120 : 160;
            body.Add(scene ? Kit.Pic(picture, h * 16 / 9, h, PictureFit.Cover) : Kit.Pic(picture, h));
            var row = Kit.Row(10);
            row.style.marginTop = 8;
            row.Add(Kit.Pic("people/pip_point", 56));
            var line = Kit.Strong(c.Line, Theme.Fs);
            line.style.fontSize = Layout.Compact ? 16 : 18;
            line.style.flexShrink = 1;
            row.Add(line);
            body.Add(row);

            // the shell's small centred question, with a picture instead of a title and one button instead of two
            VisualElement card = null;
            card = _shell.Alert("", "", "Got it", () => { _open = null; }, "Cancel");
            card.name = "intro-card";
            Button ok = null;
            card.Query<Button>().ForEach(b => { if (b.text == "Got it") ok = b; });
            card.Clear();
            card.Add(body);
            if (ok == null) ok = Kit.Button("Got it", () => _shell.CloseModal(card), Kit.BtnKind.Primary);
            ok.name = "intro-ok";
            ok.style.marginTop = 12;
            ok.style.minWidth = 140;
            ok.style.alignSelf = Align.Center;
            card.Add(ok);
            _open = card;
            Sfx.Tick(1.6f);
        }
    }
}
