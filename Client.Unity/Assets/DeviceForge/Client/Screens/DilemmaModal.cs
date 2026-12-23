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
    /// An event card (docs/VISUAL.md §3.6): the scene with the story on its lower edge, and beside it up to three choices, each
    /// a picture, a few words and its effects as chips. The first tap explains a choice, the button in it decides. Then the
    /// scene stays, the effects pop in and Pip reacts. Also shows a past choice that comes back.
    /// </summary>
    public static class DilemmaModal
    {
        private const float Width = 940;

        [AppInit]
        private static void Init(Shell shell)
        {
            Flows.OpenDilemma = Open;
            Flows.Handlers[EventKind.DilemmaNew] = (sh, e) =>
            {
                int id = e.Id;
                Flows.WhenClear(sh, () => { if (Find(Session.G, id) != null) Open(sh, id); });
            };
            Flows.Handlers[EventKind.CardFollowUp] = (sh, e) =>
            {
                var type = (DilemmaType)e.Id;
                string text = e.Text;
                Flows.WhenClear(sh, () => OpenFollowUp(sh, type, text));
            };
        }

        /// <summary>What happens when nobody answers, in the words of that choice.</summary>
        public static string Unanswered(Game g, Dilemma d)
        {
            var options = g != null ? g.DilemmaOptions(d) : null;
            int i = options != null && options.Count > 0 ? g.DefaultOption(d) : -1;
            return i >= 0 && i < options.Count ? "\u201C" + options[i].Short + "\u201D" : "nothing";
        }

        public static string TitleOf(Dilemma d) { return Cards.Of((DilemmaType)d.Type).Title; }

        private static Dilemma Find(Game g, int id)
        {
            if (g == null) return null;
            foreach (var d in g.S.Dilemmas) if (d.Id == id) return d;
            return null;
        }

        // ---------------------------------------------------------------- pictures of the choices

        private static readonly Dictionary<string, string> Pictures = new Dictionary<string, string>
        {
            { "recall", "icons/act_restock" }, { "repair", "icons/nav_bench" }, { "deny", "icons/state_bad" }, { "crunch", "icons/stat_time" }, { "rest", "people/pip_sleep" },
            { "discount", "icons/stat_price" }, { "school", "icons/stat_buyers" }, { "quiet", "icons/act_sound" }, { "skip", "icons/fx_nothing" },
            { "gift", "icons/fx_loyalty" }, { "sell", "icons/cash" }, { "newspaper", "icons/news" }, { "buy", "research/batch_large" }, { "test", "icons/nav_research" },
            { "game", "icons/stat_reach" }, { "polish", "icons/star" }, { "work", "icons/rp" }, { "bigkeys", "parts/input_full" }, { "lesson", "icons/fx_skill" },
            { "open", "icons/stat_reach" }, { "script", "icons/calendar" }, { "raise", "icons/cash" }, { "teach", "icons/fx_skill" }, { "handshake", "research/loan_investor" },
            { "free", "icons/fx_loyalty" }, { "plane", "icons/stat_time" }, { "truck", "icons/stat_delivery" }, { "wait", "icons/wait" }, { "ice", "icons/axis_stamina" },
            { "coat", "icons/fx_loyalty" }, { "promise", "parts/display_t4" }, { "lab", "icons/nav_research" }, { "grey", "parts/display_t1" }, { "museum", "icons/trophy_device" },
            { "reissue", "icons/stat_sales" }, { "recycle", "icons/act_restock" }, { "reuse", "icons/nav_bench" }, { "swap", "icons/act_restock" }, { "warn", "icons/state_warn" },
        };

        // the same word means another thing on these cards
        private static readonly Dictionary<string, string> Special = new Dictionary<string, string>
        {
            { "OldSlow:promise", "parts/software_t5" }, { "OldSlow:recycle", "parts/cells_t4" }, { "FlatBattery:gift", "icons/axis_stamina" }, { "RepairDay:gift", "icons/stat_delivery" },
            { "QuietTrain:warn", "research/market_posters" }, { "PictureCraze:newspaper", "research/market_billboards" }, { "AppKid:game", "parts/software_t4" }, { "BentPhone:open", "icons/nav_research" },
            { "HomeYear:truck", "scenes/desk_empty" }, { "HomeYear:skip", "icons/nav_home" }, { "JobOffer:raise", "icons/cash" }, { "JobOffer:teach", "icons/job_course" }, { "JobOffer:handshake", "people/seat_empty" },
        };

        /// <summary>The picture of an effect.</summary>
        private static string EffectPic(EffectKind k) { return k == EffectKind.Pay ? "icons/stat_cost" : k == EffectKind.Leaves ? "people/seat_empty" : ArtKeys.Effect(k); }

        /// <summary>The picture of a choice; one that is not in the list shows its first effect.</summary>
        private static string PictureOf(DilemmaType type, Game.DilemmaOption o)
        {
            string key = o.Picture ?? "", p;
            if (key.StartsWith("opt_", StringComparison.Ordinal)) key = key.Substring(4);
            if (Special.TryGetValue(type + ":" + key, out p)) return p;
            return Pictures.TryGetValue(key, out p) ? p : ArtKeys.Option(o);
        }

        // ---------------------------------------------------------------- the card

        /// <summary>The two halves: the scene with a text strip, and a column for the rest.</summary>
        private static VisualElement Halves(string scene, string story, out VisualElement right, out VisualElement art)
        {
            var two = Kit.Row(0, Align.FlexStart);
            float w = Mathf.Min(Width - 56, Layout.Safe.width - 2 * Theme.T.Pad) * (Layout.Compact ? 0.52f : 0.55f);
            w = Mathf.Round(w);   // a broken width can hide the last line of a wrapped text
            float h = w * 9 / 16f;
            if (Layout.Compact) h = Mathf.Clamp(Layout.Safe.height - Theme.T.SheetHeader - 2 * Theme.T.Pad, 200, Mathf.Max(h, 290));   // all the height there is
            art = Kit.SceneHeader(scene, "", h);
            art.name = "card-scene";
            art.style.width = w;
            art.style.flexShrink = 0;
            var strip = art.Q("strip");
            strip.Clear();
            strip.style.flexShrink = 0;
            var text = Kit.Text(story, Theme.Fs, Theme.Text);
            text.name = "story";
            text.style.flexShrink = 0;
            strip.Add(text);
            two.Add(art);
            right = new VisualElement();
            right.style.flexGrow = 1; right.style.flexShrink = 1; right.style.flexBasis = 0; right.style.minWidth = 0;
            right.style.marginLeft = Theme.T.Gap + 4;
            two.Add(right);
            return two;
        }

        public static void Open(Shell shell, int dilemmaId)
        {
            var g = Session.G;
            var d = Find(g, dilemmaId);
            if (d == null) { shell.Toast("Already settled", Theme.TextDim, "icons/state_ok"); return; }
            var def = Cards.Of((DilemmaType)d.Type);
            var options = g.DilemmaOptions(d);
            var body = new VisualElement();
            VisualElement card = null;
            CardOutcome came = null;             // what the choice led to, once it is made
            Action fill = () =>
            {
                body.Clear();
                VisualElement right, art;
                body.Add(Halves(ArtKeys.Choice(def.Picture), d.Text, out right, out art));
                if (came != null) ShowOutcome(shell, card, right, came.Text, PoseOf(came), came.Effects);
                else
                {
                    var fuse = new FusePill(Layout.Compact ? 80 : 120, () => "Answer by " + Game.DateString(d.Deadline) + ". No answer means " + Unanswered(Session.G, d) + ".");
                    fuse.Set(d.CreatedWeek, d.Deadline, g.S.Week);
                    fuse.style.position = Position.Absolute;
                    fuse.style.left = 8; fuse.style.top = 8;
                    fuse.name = "card-fuse";
                    art.Add(fuse);
                    var p = g.ProductById(d.ProductId);
                    string more = Context(g, d, p);
                    if (more.Length > 0)
                    {
                        var why = Kit.Why(() => more);
                        why.name = "card-why";
                        why.style.position = Position.Absolute;
                        why.style.right = 4; why.style.top = 6;
                        art.Add(why);
                    }

                    // whom a job offer is about: the face of the person, large, over the scene
                    var wanted = d.Type == (int)DilemmaType.JobOffer ? g.OfferedTo(d) : null;
                    if (wanted != null)
                    {
                        var face = Kit.Portrait(Lab.Desk.FaceOf(wanted), Layout.Compact ? 84 : 128, Theme.Amber, "icons/skill_" + Game.BestSkill(wanted).ToString().ToLowerInvariant());
                        face.name = "card-person";
                        face.style.position = Position.Absolute;
                        face.style.left = 10; face.style.top = 50;
                        art.Add(face);
                    }

                    var tiles = new List<Choice>();
                    for (int i = 0; i < options.Count; i++)
                    {
                        int idx = i;
                        var tile = new Choice((DilemmaType)d.Type, options[i], i);
                        tile.Decide = () => { if (Choose(shell, card, right, dilemmaId, idx)) came = g.LastCardOutcome; };
                        tile.Tapped = () => { foreach (var o in tiles) o.Select(o == tile); };
                        tiles.Add(tile);
                        right.Add(tile);
                        Tween.SlideIn(tile, 24, 0.3f, 0.12f + 0.06f * i);
                    }
                }
            };
            using (Theme.Use(World.Deals))
            {
                fill();
                card = shell.OpenSheet(def.Title, body, Width);
            }
            shell.OnResize(card, fill);
            Sfx.Whoosh();
        }

        /// <summary>One choice: picture, short words, effect chips. Selected it also shows its sentence and the button.</summary>
        private sealed class Choice : VisualElement
        {
            public Action Decide, Tapped;
            private readonly Game.DilemmaOption _o;
            private readonly VisualElement _more;

            public Choice(DilemmaType type, Game.DilemmaOption o, int index)
            {
                _o = o;
                name = "card-choice-" + index;
                AddToClassList("df-card");
                AddToClassList("df-card--hover");
                Kit.Pad(this, Layout.Compact ? 6 : 10);
                Kit.Radius(this, Theme.T.Radius);
                style.marginBottom = Layout.Compact ? 6 : 10;
                style.flexShrink = 0;
                var row = Kit.Row(0);
                row.pickingMode = PickingMode.Ignore;
                var tile = Kit.PicTile(PictureOf(type, o), Theme.T.TilePic);
                row.Add(tile);
                var col = new VisualElement { pickingMode = PickingMode.Ignore };
                col.style.flexGrow = 1; col.style.flexShrink = 1; col.style.minWidth = 0; col.style.marginLeft = 10;
                var t = Kit.Display(o.Short, Layout.Compact ? Theme.Fs : Theme.FsBig, Theme.Text, true);
                t.pickingMode = PickingMode.Ignore;
                col.Add(t);
                if (Nothing(o.Effects))
                {
                    var same = Kit.Text("No change", Theme.FsSmall, Theme.TextDim);
                    same.pickingMode = PickingMode.Ignore;
                    same.style.marginTop = 4;
                    col.Add(same);
                }
                else
                {
                    var chips = Kit.EffectChips(o.Effects);
                    for (int i = 0; i < chips.childCount && i < o.Effects.Count; i++) { var pic = chips[i].Q<Picture>(); if (pic != null) pic.Key = EffectPic(o.Effects[i].Kind); }
                    // the whole choice is one place to tap: a chip in its middle must not answer with a tip instead
                    chips.Query<VisualElement>().ForEach(x => x.pickingMode = PickingMode.Ignore);
                    chips.pickingMode = PickingMode.Ignore;
                    col.Add(chips);
                }
                row.Add(col);
                Add(row);
                if (!o.Available) Kit.Locked(tile, true);

                _more = new VisualElement();
                _more.style.display = DisplayStyle.None;
                _more.style.flexDirection = FlexDirection.Row;
                _more.style.alignItems = Align.Center;
                _more.style.marginTop = 6;
                var detail = Kit.Text(o.Available ? o.Detail : string.IsNullOrEmpty(o.WhyNot) ? "You cannot pay for this now." : o.WhyNot, Theme.FsSmall, o.Available ? Theme.TextDim : Theme.Warn);
                detail.pickingMode = PickingMode.Ignore;
                detail.style.flexGrow = 1; detail.style.flexShrink = 1;
                _more.Add(detail);
                if (o.Available)
                {
                    var b = Kit.Button("Do it", () => Decide?.Invoke(), Kit.BtnKind.Primary);
                    b.name = "card-decide";
                    b.style.marginLeft = 10; b.style.flexShrink = 0;
                    b.RegisterCallback<ClickEvent>(e => e.StopPropagation());   // not a tap on the tile as well
                    _more.Add(b);
                }
                Add(_more);
                Kit.Click(this, () =>
                {
                    if (!_o.Available) { Sfx.Error(); Tween.Shake(this, 4, 0.25f); }
                    Tapped?.Invoke();
                });
            }

            public void Select(bool on)
            {
                EnableInClassList("df-card--selected", on);
                _more.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        /// <summary>No effect at all: words say that better than a cloud.</summary>
        private static bool Nothing(List<CardEffect> effects)
        {
            if (effects == null || effects.Count == 0) return true;
            foreach (var e in effects) if (e.Kind != EffectKind.Nothing) return false;
            return true;
        }

        /// <summary>The numbers behind the story, for the "?".</summary>
        private static string Context(Game g, Dilemma d, Product p)
        {
            if (p == null) return "";
            switch ((DilemmaType)d.Type)
            {
                case DilemmaType.DefectStory:
                    return Game.Units(p.Units) + " sold so far. A recall replaces a quarter of them, at " + DealText.UnitPrice(p.UnitCost) + " each. Repairs cost half of that.";
                case DilemmaType.CrunchRequest:
                    return "The phone is ready " + Game.DateString(p.ReadyWeek) + ". Working late makes that " + Game.DateString(Math.Max(g.S.Week + 1, p.ReadyWeek - 2)) + ".";
                case DilemmaType.ExamPromo:
                    return "The " + p.Name + " costs " + DealText.UnitPrice(p.Price) + ". The discount makes it " + DealText.UnitPrice(Math.Round(p.Price * 0.9) - 0.01) + " for 6 weeks, then the price goes back.";
                default:
                    return p.Name + ": " + Game.Units(p.Units) + " sold, " + Game.Units(p.Stock) + " boxes left, price " + DealText.UnitPrice(p.Price) + ".";
            }
        }

        // ---------------------------------------------------------------- what came of it

        private static bool Choose(Shell shell, VisualElement card, VisualElement right, int id, int option)
        {
            var g = Session.G;
            if (Find(g, id) == null) { shell.CloseModal(card); shell.Toast("Too late, it is settled", Theme.TextDim, "icons/stat_time"); return false; }
            if (!g.ChooseDilemma(id, option))
            {
                Sfx.Error();
                shell.Toast("Not enough money", Theme.Red, "icons/cash");
                return false;
            }
            Sfx.Stamp();
            var r = g.LastCardOutcome;
            // answered: no more time running
            card?.Q("card-fuse")?.RemoveFromHierarchy();
            card?.Q("card-why")?.RemoveFromHierarchy();
            using (Theme.Use(World.Deals)) ShowOutcome(shell, card, right, r.Text, PoseOf(r), r.Effects);
            if (r.Good && !r.Neutral) Reward.Confetti(24, 1f);
            Session.Changed();
            return true;
        }

        private static string PoseOf(CardOutcome r) { return r.Neutral ? "pip_think" : r.Good ? "pip_cheer" : "pip_worried"; }

        private static void ShowOutcome(Shell shell, VisualElement card, VisualElement right, string text, string pose, List<CardEffect> effects)
        {
            right.Clear();
            right.name = "card-outcome";
            right.style.alignItems = Align.Center;
            right.style.justifyContent = Justify.Center;
            right.style.alignSelf = Align.Stretch;
            right.style.backgroundColor = Theme.W.Card;   // words on a card, not on the backdrop
            Kit.Radius(right, Theme.T.Radius);
            Kit.Pad(right, Layout.Compact ? 10 : 18);
            var pip = Kit.Pic("people/" + pose, Layout.Compact ? 104 : 170);
            right.Add(pip);
            Tween.PopIn(pip, 0.35f);
            var l = Kit.Display(text, Layout.Compact ? Theme.Fs : Theme.FsBig, Theme.Text, true);
            l.name = "outcome-text";
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            l.style.marginTop = 4;
            right.Add(l);
            if (!Nothing(effects))
            {
                var row = Kit.Row(0);
                row.style.flexWrap = Wrap.Wrap;
                row.style.justifyContent = Justify.Center;
                row.style.marginTop = Theme.T.Gap;
                for (int i = 0; i < effects.Count; i++)
                {
                    var e = effects[i];
                    var chip = new Kit.StatPill(EffectPic(e.Kind), e.Text ?? "", null, true, Layout.Compact ? 34 : 44, Theme.FsBig);
                    chip.SetColor(e.Good ? Theme.Lime : Theme.Red);
                    chip.style.marginLeft = chip.style.marginRight = 4; chip.style.marginBottom = 6;
                    row.Add(chip);
                    Tween.PopIn(chip, 0.3f, 0.35f + 0.18f * i);
                }
                right.Add(row);
            }
            var ok = Kit.ActionButton("OK", null, () => shell.CloseModal(card), Kit.BtnKind.Primary);
            ok.name = "card-ok";
            ok.style.minWidth = 140;
            ok.style.marginTop = Theme.T.Gap;
            right.Add(ok);
        }

        /// <summary>A choice of long ago comes back: the same scene, what came of it, and Pip.</summary>
        private static void OpenFollowUp(Shell shell, DilemmaType type, string text)
        {
            var def = Cards.Of(type);
            var last = Session.G != null ? Session.G.LastCard(type) : null;
            using (Theme.Use(World.Deals))
            {
                VisualElement right, art, card = null;
                var body = Halves(ArtKeys.Choice(def.Picture), last != null && !string.IsNullOrEmpty(last.Text) ? last.Text : def.Title, out right, out art);
                card = shell.OpenSheet("Remember this?", body, Width);
                // Core's words are the only sign of how it went: a broken promise is the one bad ending
                bool good = type != DilemmaType.ColourTalk || Promised(Session.G);
                ShowOutcome(shell, card, right, text, good ? "pip_cheer" : "pip_worried", null);
            }
            Sfx.Chime();
        }

        private static bool Promised(Game g)
        {
            if (g != null) foreach (var q in g.S.Products) if (q.Owner < 0 && q.LaunchWeek >= 0 && q.Design != null && q.Design.DisplayTier >= 3) return true;
            return false;
        }
    }
}
