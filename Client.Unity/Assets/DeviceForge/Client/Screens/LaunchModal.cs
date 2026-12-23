using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.Tutorial;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// LAUNCH (GAME_DESIGN §7.3, §7.4, §8.5; docs/VISUAL.md §3.5): the phone on its stage with a price tag, the crowd that
    /// would buy it at that price, and three picture tiles for the stage, the ads and the test group. The first launch shows
    /// the price only, the rest is under "More". In the lesson it is two smaller sheets: three price tags, then the button.
    /// The phone goes on sale the week its first boxes land. Entry point: Flows.OpenLaunch(shell, productId).
    /// </summary>
    public static class LaunchModal
    {
        private static float SheetWidth { get { return SellUi.CardW(960); } }
        private static readonly double[] TestWidths = { 1.5, 1.0, 0.6, 0.3 };

        [AppInit(10)]
        private static void Install(Shell shell)
        {
            Flows.OpenLaunch = Open;
        }

        public static void Open(Shell shell, int productId)
        {
            var g = Session.G;
            var p = g?.ProductById(productId);
            if (p == null || p.Owner >= 0) return;
            if (p.LaunchCommitted || p.LaunchWeek >= 0 || (p.Stage != (int)ProductStage.Ready && p.Stage != (int)ProductStage.Prototyping))
            {
                Flows.OpenProduct?.Invoke(shell, productId);
                return;
            }
            using (Theme.Use(World.Products)) new LaunchView(shell, g, p).Show();
        }

        private sealed class LaunchView
        {
            private const int Samples = 72;
            private readonly Shell _shell;
            private readonly Game _g;
            private readonly Product _p;
            private readonly BenchResult _bench;
            private VisualElement _card, _tiles, _stage, _miss;
            private bool _moreOpen;
            private string _missSig;
            private double _price;
            private int _venue;
            private double _mkt;
            private readonly double _pMin, _pMax;
            private double _offset;   // the test group's error at the anchor price (§8.5 noise)
            private double[] _first;

            private SellPriceBoard _board;
            private Label _tag;
            private Kit.PicCard _tStage, _tAds, _tTest;
            private Kit.StatPill _guess;
            private Button _launch;

            public LaunchView(Shell shell, Game g, Product p)
            {
                _shell = shell; _g = g; _p = p;
                _bench = g.Evaluate(p.Design);
                _price = Math.Round(p.Price > 0 ? p.Price : p.Design.PlannedPrice);
                _venue = UsualVenue();
                _pMin = Math.Max(19, Math.Floor(Market.Ref(Band.Value, g.Year) * 0.45 / 10) * 10);
                _pMax = Math.Ceiling(Market.Ref(Band.Flagship, g.Year) * 1.45 / 50) * 50;
                _price = Math.Max(_pMin, Math.Min(_pMax, _price));
                _mkt = p.Marketing > 0 ? p.Marketing : SellAds.Cost(1, CurBand, g.S.Week);
                _offset = ProductsMath.FocusOffset(g, p.Design, ProductsMath.Anchor(p), ProductsMath.Focus(g, p.Id));
            }

            /// <summary>The best stage this company can use for a small part of its cash: a garage demo in 2000, a keynote hall for a big house.</summary>
            private int UsualVenue()
            {
                for (int i = Defs.Venues.Length - 1; i > 1; i--)
                    if (Defs.Venues[i].MinFacility <= _g.S.Facility && Defs.Venues[i].Cost <= 0.05 * _g.S.Cash) return i;
                return Defs.Venues.Length > 1 && _g.CanSpend(Defs.Venues[1].Cost) ? 1 : 0;
            }

            private int CurBand { get { return (int)Market.BandOf(_price, _g.Year); } }
            private int Level { get { return ProductsMath.Focus(_g, _p.Id); } }

            // room of the sheet's body
            private float BodyW { get { return SellUi.BodyWidth(_shell, SheetWidth); } }
            private float BodyH { get { return Layout.Compact ? Layout.Safe.height - Theme.T.SheetHeader - 2 * Theme.T.Pad : Mathf.Min(380, Layout.Safe.height - 230); } }

            public void Show()
            {
                if (Lesson.Active && Lesson.StepId == "set_price") { ShowPriceTags(); return; }
                if (Lesson.Active && Lesson.StepId == "launch") { ShowReady(); return; }

                var body = SellUi.Flex(true, Align.Stretch);
                Fill(body);
                var go = new SheetAction("LAUNCH", Commit, Kit.BtnKind.Primary);
                _card = _shell.OpenSheet("Launch", body, SheetWidth, true, go);
                _launch = go.Button;
                SellUi.Name(go, "launch-commit");
                _shell.OnResize(_card, () => { Fill(body); Recompute(); UpdateAll(true); });
                Recompute();
                UpdateAll(true);
            }

            /// <summary>The stage and the price board. Filled again when the screen changes its size; the choices stay.</summary>
            private void Fill(VisualElement body)
            {
                body.Clear();
                bool brief = _g.S.Launches == 0 && !_moreOpen;
                float stageW = Mathf.Clamp(BodyW * 0.32f, 170, 320);
                body.Add(Stage(stageW, Mathf.Max(200, BodyH)));
                var right = new VisualElement();
                right.style.flexGrow = 1; right.style.flexShrink = 1; right.style.flexBasis = 0; right.style.minWidth = 0;
                right.style.marginLeft = Theme.T.Gap;
                body.Add(right);

                _board = new SellPriceBoard(_price, _pMin, _pMax, _bench.UnitCost, BodyW - stageW - Theme.T.Gap, -1, null, CurveTip);
                _board.Curve.BandLo = new[] { 0.0, Market.Lo(Band.Mainstream, _g.Year), Market.Lo(Band.Flagship, _g.Year) };
                foreach (var rp in _g.S.Products)
                    if (rp.Owner >= 0 && _g.OnSale(rp)) _board.Curve.Pins.Add(new ProductPriceCurve.Pin { Price = rp.Price, Color = SellUi.OwnerColor(rp.Owner, 0), Name = rp.Name });
                _board.OnPrice = v => { _price = v; UpdateAll(false); };
                _board.style.flexGrow = 1;
                right.Add(_board);

                _tiles = SellUi.Flex(true, Align.Stretch);
                _tiles.style.marginTop = Theme.T.Gap;
                _tStage = Tile("launch-stage", "Stage", OpenStages);
                _tAds = Tile("launch-ads", "Ads", OpenAds);
                _tTest = Tile("launch-test", "Test", OpenTests);
                right.Add(_tiles);
                if (brief)
                {
                    _tiles.style.display = DisplayStyle.None;
                    Button more = null;
                    more = Kit.ActionButton("More", "research/venue_garage", () => { _moreOpen = true; more.RemoveFromHierarchy(); _tiles.style.display = DisplayStyle.Flex; Tween.FadeIn(_tiles, 0.2f); });
                    more.name = "launch-more";
                    more.style.alignSelf = Align.FlexStart;
                    more.style.marginTop = Theme.T.Gap;
                    right.Add(more);
                }
                else Intro.Show("i_stage");
            }

            private Kit.PicCard Tile(string name, string title, Action open)
            {
                float room = (BodyW * 0.66f - 2 * Theme.T.Gap) / 3;   // beside the picture when the words still fit there
                var c = new Kit.PicCard("icons/state_new", title, "", open, room >= Theme.T.TilePic + 100, Mathf.Min(Theme.T.TilePic, Layout.Compact ? 48 : 96));
                c.name = name;
                c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.minWidth = 0;
                if (_tiles.childCount > 0) c.style.marginLeft = Theme.T.Gap;
                _tiles.Add(c);
                return c;
            }

            // ---------------------------------------------------------------- the lesson's two sheets

            /// <summary>Three tags and the crowd, nothing else.</summary>
            private void ShowPriceTags()
            {
                var tags = Lesson.PriceTags(_g, _p.Id);
                _price = Lesson.ChosenPrice > 0 && Array.IndexOf(tags, Lesson.ChosenPrice) >= 0 ? Lesson.ChosenPrice : tags[1];
                var body = SellUi.Flex(true, Layout.Compact ? Align.FlexStart : Align.Stretch);   // on a phone Pip stands under the crowd
                FillTags(body, tags);
                var ok = new SheetAction("OK", () =>
                {
                    Lesson.ChosenPrice = _price;
                    // say it before the sheet goes: a finger's ClickEvent comes after this action, and never reaches a
                    // button that has left the panel, so the lesson would open this sheet again and again
                    Lesson.Complete("set_price");
                    _shell.CloseModal(_card);
                }, Kit.BtnKind.Primary);
                _card = _shell.OpenSheet("Your price", body, SheetWidth, true, ok);
                SellUi.Name(ok, "price-ok");
                _shell.OnResize(_card, () => { FillTags(body, tags); Recompute(); UpdateAll(true); });
                Recompute();
                UpdateAll(true);
            }

            private void FillTags(VisualElement body, double[] tags)
            {
                body.Clear();
                float stageW = Mathf.Clamp(BodyW * 0.28f, 150, 280);
                body.Add(Stage(stageW, Mathf.Max(200, BodyH)));
                _board = new SellPriceBoard(_price, Math.Min(_pMin, tags[0]), Math.Max(_pMax, tags[2]), _bench.UnitCost, BodyW - stageW - Theme.T.Gap, -1, tags);
                _board.style.flexGrow = 1; _board.style.flexShrink = 1; _board.style.flexBasis = 0; _board.style.minWidth = 0; _board.style.marginLeft = Theme.T.Gap;
                _board.OnPrice = v => { _price = v; Lesson.ChosenPrice = v; UpdateAll(false); };
                if (Lesson.ChosenPrice > 0) _board.MarkTag(_price);
                body.Add(_board);
            }

            /// <summary>The stage is set: one button.</summary>
            private void ShowReady()
            {
                var a = _g.FirstLaunchAdvice(_p.Id);
                _price = Lesson.ChosenPrice > 0 ? Lesson.ChosenPrice : a.Price;
                _venue = a.Venue; _mkt = a.Marketing;
                var body = SellUi.Flex(false);
                FillReady(body);
                _card = _shell.OpenSheet("Launch", body, SheetWidth, true);
                _shell.OnResize(_card, () => { FillReady(body); UpdateAll(true); });
                UpdateAll(true);
            }

            private void FillReady(VisualElement body)
            {
                body.Clear();
                body.Add(Stage(BodyW, Mathf.Max(140, BodyH - 60 - Theme.T.Gap)));
                double cost = Defs.Venues[_venue].Cost;
                var go = Kit.ActionButton("LAUNCH", "icons/nav_products", CommitLesson, Kit.BtnKind.Primary, cost > 0 ? Game.Money(cost) : null);
                go.name = "launch-commit";
                go.style.marginTop = Theme.T.Gap;
                go.style.minWidth = 260;
                go.style.height = 52;
                _launch = go;
                body.Add(go);
            }

            private void CommitLesson()
            {
                string err;
                if (!_g.CanSpend(Defs.Venues[_venue].Cost)) _venue = 0;
                int seen = _g.Events.Count;
                if (_g.CommitLaunch(_p.Id, _price, _venue, _mkt, out err)) AfterCommit(seen); else Refuse(err);
            }

            // ---------------------------------------------------------------- the stage

            /// <summary>The booked stage with the phone standing on it and the price tag beside it.</summary>
            private VisualElement Stage(float w, float h)
            {
                _stage = Kit.SceneHeader(ArtKeys.VenueStage(_venue), null, h);
                _stage.name = "launch-scene";
                _stage.style.width = w;
                float ph = h * 0.62f;
                var phone = SellUi.Phone(_p.Design, ph);
                phone.style.position = Position.Absolute;
                phone.style.bottom = h * 0.12f;
                phone.style.left = w / 2 - ph * 0.3f;
                _stage.Add(phone);
                var tag = SellUi.Flex();
                tag.pickingMode = PickingMode.Ignore;
                tag.style.position = Position.Absolute;
                tag.style.right = 8; tag.style.top = 8;
                tag.style.backgroundColor = Theme.Amber;
                Kit.Radius(tag, 12);
                tag.style.paddingLeft = 6; tag.style.paddingRight = 10; tag.style.paddingTop = tag.style.paddingBottom = 3;
                tag.Add(Kit.Pic("icons/stat_price", Theme.T.StatPic));
                _tag = Kit.Display("", Theme.FsBig, Theme.OnAmber, true);
                _tag.style.marginLeft = 4;
                tag.Add(_tag);
                _stage.Add(tag);
                _miss = SellUi.Flex(false, Align.FlexStart);
                _miss.name = "launch-miss";
                _missSig = null;
                _miss.style.position = Position.Absolute;
                _miss.style.left = 8; _miss.style.top = 8;
                _stage.Add(_miss);
                _guess = new Kit.StatPill("icons/star", "", GuessTip, true);
                _guess.style.position = Position.Absolute;
                _guess.style.left = 8; _guess.style.bottom = 8;
                _stage.Add(_guess);
                return _stage;
            }

            // ---------------------------------------------------------------- numbers

            private double LaunchA(int band) { return Math.Max(_p.A, 0.5 * _g.S.Brand[band]); }

            /// <summary>
            /// Samples the demand: the rating at each price as the test group would say it (never the hidden truth), then the
            /// units a week once buyers know the phone (week 13) and in its first week.
            /// </summary>
            private void Recompute()
            {
                if (_board == null) return;
                var prices = new double[Samples]; var first = new double[Samples]; var known = new double[Samples];
                for (int i = 0; i < Samples; i++)
                {
                    double pr = _pMin + (_pMax - _pMin) * i / (Samples - 1);
                    int band = (int)Market.BandOf(pr, _g.Year);
                    var rv = Rating.Compute(_g.RatingInputFor(_p.Design, _bench, pr, _p.Id, -1));
                    double shelf = ProductsMath.ShelfFromRating(_g, Rating.Clamp(rv.R + _offset, 1, 10), band);
                    var wk = ProductsMath.Weekly(_g, _p.Design, _bench, pr, LaunchA(band), shelf, _venue, _mkt, 0, _g.S.Week, 13);
                    prices[i] = pr; first[i] = wk[0]; known[i] = wk[12];
                }
                _first = first;
                _board.SetDemand(prices, known, first);
            }

            private KeyValuePair<double, double> Estimate()
            {
                double mid = Rating.Clamp(_g.RateNow(_p.Design, _price).R + _offset, 1, 10);
                return new KeyValuePair<double, double>(mid, TestWidths[Mathf.Clamp(Level, 0, 3)]);
            }

            private void UpdateAll(bool first)
            {
                _tag.text = Game.Money(_price);
                if (!first) Tween.Pulse(_tag, 0.12f, 0.2f);
                var est = Estimate();
                _guess.Set(SellUi.Range(est.Key, est.Value));
                _guess.SetColor(Theme.RatingColor(est.Key));
                if (!Lesson.Active) ShowMissing();
                var v = Defs.Venues[_venue];
                if (_tStage != null)
                {
                    _tStage.Pic.Key = ArtKeys.Venue(_venue);
                    _tStage.SetLine(v.Cost > 0 ? Game.Money(v.Cost) : "Free");
                    _tAds.Pic.Key = SellAdsBoard.Pic(_mkt, CurBand, _g.S.Week);
                    _tAds.SetLine(_mkt > 0 ? Game.Money(_mkt) + "/wk" : "None");
                    _tTest.Pic.Key = ArtKeys.Focus(Level);
                    _tTest.SetLine(SellUi.Range(est.Key, est.Value));
                }
                var scene = _stage.Q<Picture>();   // the first picture is the scene
                if (scene != null) scene.Key = ArtKeys.VenueStage(_venue);
                if (_launch != null && _board != null)
                {
                    _launch.text = v.Cost > 0 ? "LAUNCH · " + Game.Money(v.Cost) : "LAUNCH";
                    _launch.SetEnabled(_g.CanSpend(v.Cost));
                }
            }

            /// <summary>What the shops of this price expect and the phone does not have: seen before the launch, not in the review.</summary>
            private void ShowMissing()
            {
                var names = new List<string>();
                Rating.MissingMustHaves(_p.Design, _bench, (Band)CurBand, _g.Year, names);
                string sig = string.Join(",", names);
                if (_miss == null || sig == _missSig) return;
                _missSig = sig;
                _miss.Clear();
                for (int i = 0; i < names.Count && i < 3; i++)
                {
                    string n = names[i];
                    var chip = SellMust.Chip(SellMust.Find(n), true);
                    chip.style.marginBottom = 4;
                    Kit.Tip(chip, () => "Shops expect " + SellMust.Say(n, true) + " at this price. Without it the score is 0.6 lower.");
                    _miss.Add(chip);
                }
            }

            private string GuessTip()
            {
                var est = Estimate();
                return "The score people expect at " + Game.Money(_price) + ": " + SellUi.Range(est.Key, est.Value) + ". It is a guess, give or take " + est.Value.ToString("0.0") + ". A bigger test group guesses better. A rival launch before yours can still move it." + RivalsDue();
            }

            private string CurveTip()
            {
                string s = "Buyers a week once the phone is known (about 13 weeks in), against today's rivals. The first week is smaller";
                if (_first != null && _board != null) s += ": about " + Game.Units(_board.Curve.Interp(_first, _price));
                s += ". You get 75% of the price, the shop keeps 25%. The phone costs " + Game.Money(_bench.UnitCost) + " to make. "
                    + "At this price it stands with the " + Defs.BandNames[CurBand] + " phones.";
                if (_board != null)
                {
                    double here = _board.UnitsAt(_price), down = _board.UnitsAt(_price * 0.9);
                    if (here > 0) s += " 10% cheaper would bring about " + ProductsMath.Signed((down / here - 1) * 100, "0") + "% buyers.";
                }
                return s;
            }

            private string RivalsDue()
            {
                var parts = new List<string>();
                for (int i = 0; i < _g.S.Rivals.Count; i++)
                {
                    var rs = _g.S.Rivals[i];
                    if (rs.Bankrupt || !_g.RivalHere(i)) continue;
                    int inW = rs.NextRelease - _g.S.Week;
                    if (inW >= -2 && inW <= 16) parts.Add(Defs.Rivals[rs.Def].Name + " in about " + Math.Max(1, inW) + " weeks (give or take 8)");
                }
                return parts.Count == 0 ? "" : " Expected: " + string.Join(", ", parts) + ".";
            }

            // ---------------------------------------------------------------- stage, ads and test: a sheet of pictures each

            private static VisualElement CardRow()
            {
                var r = SellUi.Flex(true, Align.Stretch);
                r.style.flexWrap = Wrap.Wrap;
                return r;
            }

            private static Kit.PicCard Choice(VisualElement row, int count, string key, string title, string line, Action tap)
            {
                var c = new Kit.PicCard(key, title, line, tap);
                c.style.width = Length.Percent(100f / count - 1.2f);
                c.style.marginRight = Length.Percent(1.2f);
                c.style.marginBottom = Theme.T.Gap;
                row.Add(c);
                return c;
            }

            private static VisualElement Foot(string words, string why)
            {
                var foot = SellUi.Flex();
                foot.Add(Kit.Dim(words, Theme.FsSmall));
                foot.Add(Kit.Why(why));
                return foot;
            }

            private void OpenStages()
            {
                VisualElement sheet = null;
                using (Theme.Use(World.Products))
                {
                    var row = CardRow();
                    for (int i = 0; i < Defs.Venues.Length; i++)
                    {
                        int idx = i;
                        var v = Defs.Venues[i];
                        bool locked = v.MinFacility > _g.S.Facility, afford = _g.CanSpend(v.Cost);
                        string need = locked ? "Needs the " + FacilityName(v.MinFacility) : !afford ? "Not enough money for this stage" : null;
                        var c = Choice(row, Defs.Venues.Length, ArtKeys.Venue(i), v.Name, v.Cost > 0 ? Game.Money(v.Cost) : "Free", () =>
                        {
                            if (need != null) { Sfx.Error(); _shell.Toast(need, Theme.Warn, "icons/state_lock"); return; }
                            _venue = idx;
                            _shell.CloseModal(sheet);
                            Recompute();
                            UpdateAll(false);
                        });
                        c.name = "stage-" + i;
                        c.Selected = i == _venue;
                        var reach = Kit.Chip("icons/stat_reach", v.P > 0 ? "+" + ProductsMath.Pct(v.P, "0") : "0");
                        reach.style.marginTop = 4;
                        c.Body.Add(reach);
                        if (locked) c.SetLock(ArtKeys.Facility(v.MinFacility), "Move");
                        else if (!afford) c.SetLock("icons/cash");
                    }
                    var col = new VisualElement();
                    col.Add(row);
                    col.Add(Foot("New people each week, for 4 weeks", "A bigger stage adds more new people to the ones who know the phone, each week for the first 4 weeks, on top of ads. It is paid when you press LAUNCH."));
                    sheet = _shell.OpenSheet("Stage", col, SellUi.CardW(900), true);
                }
            }

            private static string FacilityName(int tier)
            {
                return tier >= 1 && tier <= Defs.Facilities.Length ? Defs.Facilities[tier - 1].Name : "next building";
            }

            private void OpenAds()
            {
                VisualElement sheet = null;
                using (Theme.Use(World.Products))
                {
                    var board = new SellAdsBoard(_mkt, CurBand, _g.S.Week, v => { _mkt = v; UpdateAll(false); });
                    sheet = _shell.OpenSheet("Ads", board, 760, true, new SheetAction("Done", () => _shell.CloseModal(sheet), Kit.BtnKind.Primary));
                }
                sheet.RegisterCallback<DetachFromPanelEvent>(_ => _board.schedule.Execute(Recompute));   // the crowd follows, however it was closed
            }

            private void OpenTests()
            {
                VisualElement sheet = null;
                string[] names = { "Two friends", "Panel", "Study", "Full trial" };
                using (Theme.Use(World.Products))
                {
                    var row = CardRow();
                    var est = Estimate();
                    int level = Level;
                    for (int i = 0; i < Game.FocusGroupCost.Length; i++)
                    {
                        int lv = i;
                        double cost = Game.FocusGroupCost[i];
                        bool have = i <= level, afford = _g.CanSpend(cost);
                        var c = Choice(row, Game.FocusGroupCost.Length, ArtKeys.Focus(i), names[Mathf.Min(i, 3)], cost > 0 ? Game.Money(cost) : "Free", () =>
                        {
                            if (!have && BuyFocus(lv)) _shell.CloseModal(sheet);
                        });
                        c.name = "test-" + i;
                        c.Selected = i == level;
                        c.SetTick(have);
                        var g = Kit.Chip("icons/star", i == level ? SellUi.Range(est.Key, est.Value) : "±" + TestWidths[Mathf.Min(i, 3)].ToString("0.0"));
                        g.style.marginTop = 4;
                        c.Body.Add(g);
                        if (!have && !afford) c.SetLock("icons/cash");
                    }
                    var col = new VisualElement();
                    col.Add(row);
                    col.Add(Foot("More people, better guess", "They say what score the phone may get. ± is how far off they can be. You pay now, whatever you decide. The real review comes in launch week."));
                    sheet = _shell.OpenSheet("Test", col, SellUi.CardW(760), true);
                }
                Intro.Show("i_test");
            }

            private bool BuyFocus(int level)
            {
                string err;
                if (!_g.BuyFocusGroup(_p.Id, level, out err)) { Sfx.Error(); _shell.Toast(err ?? "Not enough money", Theme.Red, "icons/state_bad"); return false; }
                _offset = ProductsMath.FocusOffset(_g, _p.Design, ProductsMath.Anchor(_p), level);
                Sfx.Coin();
                Session.Changed();
                Recompute();
                UpdateAll(false);
                return true;
            }

            // ---------------------------------------------------------------- commit

            private void Refuse(string err)
            {
                Sfx.Error();
                _shell.Toast(err ?? "Not possible right now", Theme.Red, "icons/state_bad");
                if (_launch != null) Tween.Shake(_launch);
            }

            private void Commit()
            {
                string err;
                var shown = Estimate();
                int seen = _g.Events.Count;   // events from the last tick were already handled
                if (!_g.CommitLaunch(_p.Id, _price, _venue, _mkt, out err)) { Refuse(err); return; }
                // Core stores a free (±1.5) estimate drawn at the commit price; keep the range the player saw
                // and paid for, so the card, the order sheet and the review reveal all quote the same one
                if (_p.Review == null) { _p.EstMid = shown.Key; _p.EstWidth = shown.Value; }
                AfterCommit(seen);
            }

            private void AfterCommit(int seen)
            {
                Sfx.Thump();
                Session.Changed();
                _shell.CloseModal(_card);
                if (_p.LaunchWeek >= 0)
                {
                    // boxes were already waiting, so it went on sale at once: hand its launch events to the usual
                    // handlers now (Tick would clear them unread)
                    var evs = _g.Events.GetRange(seen, _g.Events.Count - seen);
                    _g.Events.RemoveRange(seen, evs.Count);
                    Flows.HandleEvents(_shell, evs);
                    return;
                }
                if (_p.Batches.Count == 0 && _p.Stock == 0)
                {
                    // nothing to sell yet: the next question is how many to make
                    _shell.Toast("Show booked! Now make some boxes", Theme.Lime, "icons/state_ok");
                    Flows.OpenOrder?.Invoke(_shell, _p.Id);
                    return;
                }
                int arrive = int.MaxValue;
                foreach (var b in _p.Batches) arrive = Math.Min(arrive, b.ArrivalWeek);
                int inW = Math.Max(1, Math.Max(arrive == int.MaxValue ? 0 : arrive, _p.ReadyWeek) - _g.S.Week);
                _shell.Toast(_p.Name + ": launch in " + SellUi.Weeks(inW), Theme.Lime, "icons/nav_products", () => Flows.OpenProduct?.Invoke(_shell, _p.Id));
            }
        }
    }
}
