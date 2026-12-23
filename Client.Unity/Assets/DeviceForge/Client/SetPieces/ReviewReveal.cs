using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.Screens;
using DeviceForge.Client.Tutorial;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.SetPieces
{
    /// <summary>
    /// Moment 3, Review reveal (docs/VISUAL.md §3.10): three cards lie face down and the player turns them, in any order. A
    /// critic's face, the score counting up, his mood, and two pictures for what he liked and what he did not. Then the ring
    /// fills with the score and one picture tip says what would have helped most. After three viewings the cards turn by
    /// themselves. It replays the review the simulation already computed; nothing here changes the game.
    /// </summary>
    public static class ReviewReveal
    {
        /// <summary>Plays the reveal on its own (without the launch show) for a launched product.</summary>
        public static bool Play(Shell shell, int productId)
        {
            var g = Session.G;
            var p = g != null ? g.ProductById(productId) : null;
            if (p == null || p.Review == null) return false;
            return SetPiece.Run(shell, st =>
            {
                st.OnClosed = SetPiece.RestorePreview;
                Begin(st, g, p);
            });
        }

        /// <summary>The card of that critic is face up on the stage that is open now (the lesson lights the next one).</summary>
        public static bool IsTurned(int card) { return SetPiece.IsOpen && _turned != null && _turned.Contains(card); }
        private static HashSet<int> _turned;

        // the rating's terms (Q V F M I C Hy) as pictures and as words
        private static readonly string[] TermPics = { "icons/stat_score", "icons/stat_price", "icons/state_bad", "icons/state_lock", "icons/state_new", "icons/calendar", "icons/news" };

        /// <summary>One critic's card. The whole card is the button.</summary>
        private sealed class CriticCard : VisualElement
        {
            public readonly double Value;
            public bool Up;
            private readonly VisualElement _inner, _face, _back, _scoreBox;
            private readonly Label _score;
            private readonly Picture _mood;
            private readonly int _persona;
            private readonly ReviewLines.Lines _lines;

            public CriticCard(ReviewFacts f, int persona, float w, float h)
            {
                _persona = persona;
                _lines = ReviewLines.For(f, persona);
                Value = Math.Max(1, Math.Min(10, _lines.Score));
                name = "review-card-" + persona;
                style.width = w; style.height = h;
                _inner = new VisualElement { pickingMode = PickingMode.Ignore };
                _inner.style.flexGrow = 1;
                Add(_inner);

                var tint = new[] { ArtKeys.CellsC, ArtKeys.Silicon, ArtKeys.Extras }[persona % 3];
                float pic = Mathf.Min(w * 0.46f, h * 0.52f);

                _face = Side(Color.Lerp(tint, Color.black, 0.25f), Color.Lerp(tint, Color.black, 0.55f));
                _face.style.alignItems = Align.Center;
                _face.style.justifyContent = Justify.SpaceBetween;
                var top = new VisualElement { pickingMode = PickingMode.Ignore };
                top.style.flexDirection = FlexDirection.Row;
                top.style.alignItems = Align.Center;
                var portrait = Kit.Portrait(ArtKeys.Persona(persona), pic, Theme.Text, null, tint);
                _mood = portrait.Q<Picture>();
                top.Add(portrait);
                _scoreBox = Kit.Well(4);
                _scoreBox.pickingMode = PickingMode.Ignore;
                _scoreBox.style.marginLeft = 8;
                _scoreBox.style.minWidth = pic * 0.82f;
                _scoreBox.style.alignItems = Align.Center;
                _score = Kit.Display(Value.ToString("0.0"), Theme.FsHuge, Theme.RatingColor(Value), true);
                _score.style.fontSize = Mathf.Clamp(pic * 0.42f, 26, 64);
                _score.style.whiteSpace = WhiteSpace.NoWrap;
                _score.pickingMode = PickingMode.Ignore;
                _scoreBox.Add(_score);
                top.Add(_scoreBox);
                _face.Add(top);
                var outlet = Kit.Display(Defs.Personas[persona].Name, h < 200 ? Theme.FsSmall : Theme.FsBig, Theme.Text, true);
                outlet.style.whiteSpace = WhiteSpace.NoWrap;
                outlet.pickingMode = PickingMode.Ignore;
                _face.Add(outlet);
                if (h >= 260)
                {
                    var quote = Kit.Text("\u201C" + _lines.Headline + "\u201D", Theme.Fs, Theme.Text);
                    quote.style.unityTextAlign = TextAnchor.MiddleCenter;
                    quote.pickingMode = PickingMode.Ignore;
                    _face.Add(quote);
                }
                // what moved him most: a tick with the best term, a cross with the worst
                var why = new VisualElement { pickingMode = PickingMode.Ignore };
                why.style.flexDirection = FlexDirection.Row;
                int best = -1, worst = -1; double hi = 0.05, lo = -0.05;
                for (int t = 0; t < ReviewFacts.Terms.Length; t++)
                {
                    double v = f.Term(t) * ReviewFacts.Weight(persona, t);
                    if (v > hi) { hi = v; best = t; }
                    if (v < lo) { lo = v; worst = t; }
                }
                if (best >= 0) why.Add(Reason(f, best, true, h));
                if (worst >= 0) why.Add(Reason(f, worst, false, h));
                _face.Add(why);
                _inner.Add(_face);

                _back = Side(tint, Color.Lerp(tint, Color.black, 0.35f));
                _back.style.position = Position.Absolute;
                _back.style.left = _back.style.right = _back.style.top = _back.style.bottom = 0;
                _back.style.alignItems = Align.Center;
                _back.style.justifyContent = Justify.Center;
                var star = Kit.Pic("icons/star", pic);
                _back.Add(star);
                Kit.Bob(star, 3);
                _inner.Add(_back);
                _face.style.opacity = 0;

                Kit.Tip(this, () => Up
                    ? Defs.Personas[persona].Name + " (" + Defs.Personas[persona].Voice.ToLowerInvariant() + "):\n\u201C" + _lines.Headline + "\u201D\n" + _lines.But + "\n" + _lines.Closer
                    : "Tap to turn the card");
            }

            private static VisualElement Side(Color a, Color b)
            {
                var e = new VisualElement { pickingMode = PickingMode.Ignore };
                e.style.flexGrow = 1;
                Kit.PaintGradient(e, a, b);
                Kit.Radius(e, 18);
                Kit.Border(e, new Color(1f, 0.97f, 0.92f, 0.85f), 3);
                Kit.Pad(e, 8);
                return e;
            }

            private static VisualElement Reason(ReviewFacts f, int term, bool good, float h)
            {
                float s = h < 200 ? 24 : 34;
                var e = new VisualElement { pickingMode = PickingMode.Ignore };
                e.style.flexDirection = FlexDirection.Row;
                e.style.alignItems = Align.Center;
                e.style.marginLeft = e.style.marginRight = 6;
                e.Add(Kit.Pic(good ? "icons/state_ok" : "icons/state_bad", s * 0.8f));
                // quality is about the parts: show the axis that did it
                int k = good ? f.BestK : f.WorstK;
                var p = Kit.Pic(term == 0 && k >= 0 ? ArtKeys.Axis(k) : TermPics[term], s);
                p.style.marginLeft = 2;
                e.Add(p);
                return e;
            }

            /// <summary>Turns the card over: squeeze to the edge, swap sides, open with an overshoot; then the score counts and the face changes.</summary>
            public void Flip(Action done)
            {
                if (Up) return;
                Up = true;
                Sfx.Whoosh();
                Kit.Haptic(HapticKind.Snap);
                if (Tween.ReduceMotion) { Show(); Tween.FadeIn(_face, 0.12f); Sfx.Stamp(); done?.Invoke(); return; }
                Tween.To(0.12f, k => Squeeze(1 - k), Tween.Linear, () =>
                {
                    _back.style.display = DisplayStyle.None;
                    _face.style.opacity = 1;
                    _score.text = "0.0";
                    Tween.To(0.32f, k => Squeeze(k), Tween.OutBack, () => Squeeze(1), 0, _inner);
                    Tween.To(0.7f, k => _score.text = (Value * k).ToString("0.0"), Tween.OutCubic, () =>
                    {
                        Show();
                        Reward.Stamp(_scoreBox);
                        Tween.Pulse(_mood, 0.14f, 0.35f);
                        done?.Invoke();
                    }, 0.1f, _score);
                }, 0, _inner);
            }

            private void Squeeze(float k) { _inner.style.scale = new Scale(new Vector3(Mathf.Max(0.01f, k), 1, 1)); }

            /// <summary>The turned card at rest.</summary>
            public void Show()
            {
                Up = true;
                Tween.Cancel(_inner); Tween.Cancel(_score);
                Squeeze(1);
                _back.style.display = DisplayStyle.None;
                _face.style.opacity = 1;
                _score.text = Value.ToString("0.0");
                _mood.Key = ArtKeys.Persona(_persona, Value);
            }
        }

        /// <summary>Runs the reveal as the next phase of an open stage (the launch show calls this).</summary>
        public static void Begin(SetPieceStage st, Game g, Product p)
        {
            Begin(st, g, p, new HashSet<int>());
        }

        private static void Begin(SetPieceStage st, Game g, Product p, HashSet<int> turned)
        {
            bool relay = st.Relaying, lesson = Lesson.Active;
            st.BeginPhase("review", 3);
            _turned = turned;
            var f = ReviewFacts.For(g, p);
            st.Clear();
            if (f == null) { st.Done(); st.Close(); return; }
            st.Relayout = () => Begin(st, g, p, turned);
            var rv = f.Rv;
            var root = st.Root;
            var safe = st.Safe;
            float W = st.W, H = st.H;
            bool compact = st.Compact || H < 560;

            st.Back.Add(Kit.Backdrop(World.Stage, "scenes/bg_market", 0.35f));

            // ---- the phone's name on top
            float headH = compact ? 34 : 64;
            var head = new VisualElement { pickingMode = PickingMode.Ignore };
            head.style.flexDirection = FlexDirection.Row;
            head.style.alignItems = Align.Center;
            head.Add(Kit.Pic("icons/news", compact ? 30 : 48));
            var title = Kit.Display(p.Name, compact ? Theme.FsBig : Theme.FsHuge, Theme.Text, true);
            title.style.marginLeft = 8;
            title.style.whiteSpace = WhiteSpace.NoWrap;
            head.Add(title);
            safe.Add(SetPiece.Centered(head, 0, st.SkipReserve));

            // ---- the three cards
            int n = Defs.Personas.Length;
            float gap = compact ? 12 : 24;
            float bottomH = compact ? 108 : 190;
            float cardTop = compact ? 48 : headH + 24;   // under the Skip button
            float cardH = Mathf.Min(H - cardTop - bottomH - (compact ? 10 : 28), 400);
            float cardW = Mathf.Min((W - (n - 1) * gap) / n, Mathf.Max(200, cardH * 1.25f));
            float total = n * cardW + (n - 1) * gap, x0 = W / 2 - total / 2;
            if (!compact) cardTop += Mathf.Max(0, (H - cardTop - bottomH - cardH) * 0.35f);
            var cards = new List<CriticCard>();
            for (int i = 0; i < n; i++)
            {
                var c = new CriticCard(f, i, cardW, cardH);
                StageKit.Put(c, x0 + i * (cardW + gap), cardTop);
                if (turned.Contains(i)) c.Show();
                safe.Add(c);
                cards.Add(c);
            }

            Picture hand = null;
            if (!lesson && !st.Short && !relay)
            {
                hand = Kit.Pic("people/hand_tap", 84);
                StageKit.Put(hand, x0 + cardW * 0.5f, cardTop + cardH * 0.52f);
                Kit.Bob(hand, 5);
                safe.Add(hand);
            }

            // ---- below: the ring, one tip, the way on
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.style.position = Position.Absolute;
            row.style.left = 0; row.style.right = 0; row.style.bottom = 0; row.style.height = bottomH;
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.justifyContent = Justify.Center;
            safe.Add(row);
            float ringSize = compact ? 100 : 170;
            var ringBox = new VisualElement { name = "review-ring" };
            ringBox.style.width = ringBox.style.height = ringSize;
            ringBox.style.alignItems = Align.Center; ringBox.style.justifyContent = Justify.Center;
            ringBox.style.flexShrink = 0;
            ringBox.style.backgroundColor = Theme.Well;
            Kit.Radius(ringBox, ringSize / 2);
            var ring = new Ring { Width = ringSize * 0.1f, Track = new Color(1, 1, 1, 0.12f) };
            ring.pickingMode = PickingMode.Ignore;
            ring.style.position = Position.Absolute;
            ring.style.left = ring.style.right = ring.style.top = ring.style.bottom = 0;
            ringBox.Add(ring);
            var number = Kit.Display("", Theme.FsHuge, Theme.Text, true);
            number.style.fontSize = ringSize * 0.36f;
            number.pickingMode = PickingMode.Ignore;
            ringBox.Add(number);
            Kit.Tip(ringBox, () => "The review score, from 1 to 10: the middle of the three critics. Every phone starts at 5.5; its parts, price and timing move it. See why shows every step.");
            row.Add(ringBox);
            var pip = Kit.Pic(rv.R >= 7 ? "people/pip_cheer" : rv.R >= 5 ? "people/pip_happy" : "people/pip_sad", compact ? 88 : 150);
            pip.style.marginLeft = 4;
            row.Add(pip);
            var tip = TipCard(f, lesson, compact);
            if (tip != null) { tip.style.marginLeft = compact ? 8 : 24; row.Add(tip); }
            var actions = new VisualElement { pickingMode = PickingMode.Ignore };
            actions.style.marginLeft = compact ? 12 : 28;
            actions.style.flexShrink = 0;
            if (lesson)
            {
                var next = Kit.Button("Next", () => { st.Done(); st.Close(); }, Kit.BtnKind.Primary);
                next.name = "review-next";
                next.style.minWidth = 120;
                actions.Add(next);
            }
            else
            {
                var full = Kit.ActionButton("See why", "people/pip_think", () =>
                {
                    var shell = st.Shell;
                    int id = p.Id;
                    st.Done();
                    st.Close();
                    if (Flows.OpenReview != null) Flows.OpenReview(shell, id);
                }, Kit.BtnKind.Primary);
                full.name = "review-why";
                actions.Add(full);
            }
            row.Add(actions);
            ringBox.style.opacity = pip.style.opacity = actions.style.opacity = 0;
            if (tip != null) tip.style.opacity = 0;
            actions.style.display = DisplayStyle.None;

            var hint = st.SkipControl();
            var close = StageKit.CloseX(st);
            close.style.display = DisplayStyle.None;
            safe.Add(close);
            if (lesson) hint.style.display = DisplayStyle.None;   // the lesson has its own Skip

            // ---- what happens
            Action showEnd = () =>
            {
                actions.style.display = DisplayStyle.Flex;
                actions.style.opacity = 1;
                hint.style.display = DisplayStyle.None;
                if (!lesson) close.style.display = DisplayStyle.Flex;
                st.Done();
                if (lesson) g.MarkTutorial(TutorialStep.ReadReview);
            };
            Action<double> setRing = v =>
            {
                ring.Value = (float)(v / 10); ring.Color = Theme.RatingColor(v); ring.Redraw();
                number.text = v.ToString("0.0");
            };
            Action endState = () =>
            {
                if (hand != null) hand.style.display = DisplayStyle.None;
                for (int i = 0; i < n; i++) { cards[i].Show(); turned.Add(i); }
                Tween.Cancel(ring);
                setRing(rv.R);
                ring.GoldRim = rv.R >= 8.5;
                ringBox.style.opacity = pip.style.opacity = 1;
                if (tip != null) tip.style.opacity = 1;
                showEnd();
            };
            st.OnSkip = endState;

            Action result = () =>
            {
                Tween.PopIn(ringBox, 0.3f);
                Tween.To(st.Short ? 0.7f : 1.1f, k => setRing(rv.R * k), Tween.InOutCubic, st.Guard(() =>
                {
                    ring.GoldRim = rv.R >= 8.5; ring.Redraw();
                    Reward.Stamp(number);
                    Tween.PopIn(pip, 0.35f);
                    if (rv.R >= 7) { Reward.Confetti(rv.R >= 8.5 ? 90 : 50, rv.R >= 8.5 ? 2.4f : 1.5f); Sfx.Fanfare(); }
                }), 0, ring);
                float t = st.Short ? 1.1f : 1.7f;
                if (tip != null) st.At(t, () => { Tween.SlideIn(tip, 40, 0.3f); Sfx.Place(); });
                st.At(t + 0.4f, () => { showEnd(); Tween.PopIn(actions, 0.25f); });
            };

            float lastTap = -10;
            Action<int> flip = i =>
            {
                if (cards[i].Up) { Kit.OpenTip(cards[i]); return; }
                lastTap = Time.unscaledTime;
                if (hand != null) hand.style.display = DisplayStyle.None;
                turned.Add(i);
                bool last = turned.Count == n;
                cards[i].Flip(last && !st.Finished ? st.Guard(result) : null);
                if (last && st.Finished) endState();   // turned after a resize
            };
            for (int i = 0; i < n; i++) { int at = i; Kit.Click(cards[i], () => flip(at)); }
            // a tap beside the cards points at the next one; it never throws the moment away
            st.TapFirst = () =>
            {
                if (turned.Count == n) return Time.unscaledTime - lastTap < 0.4f;
                if (Time.unscaledTime - lastTap > 0.4f)
                    for (int i = 0; i < n; i++) if (!cards[i].Up) { Tween.Pulse(cards[i], 0.06f, 0.3f); break; }
                return true;
            };

            if (relay) { if (turned.Count == n) endState(); return; }
            if (st.Reduced) Tween.FadeIn(root, 0.12f);
            else
                for (int i = 0; i < n; i++)
                {
                    var c = cards[i];
                    float rest = cardTop, drop = compact ? 160 : 260;
                    c.style.opacity = 0;
                    Tween.To(0.4f, k => { c.style.opacity = Mathf.Clamp01(k * 2); c.style.top = rest + drop * (1 - k); }, Tween.OutBack, null, 0.1f * i, "review-deal-" + i);
                }
            st.At(0.1f, () => Sfx.Whoosh());
            if (st.Short && !lesson)
                for (int i = 0; i < n; i++) { int at = i; st.At(0.6f + 0.35f * i, () => flip(at)); }
        }

        /// <summary>The one thing that would have helped most: a picture, two words, and the score it would have had.</summary>
        private static VisualElement TipCard(ReviewFacts f, bool lesson, bool compact)
        {
            string pic, words, more; string score = null; double better = 0;
            if (lesson)
            {
                pic = ArtKeys.Cells(2); words = "Next: battery";
                more = "The new battery you are inventing will lift the next phone.";
            }
            else
            {
                var cfs = f.Counterfactuals(1);
                if (cfs.Count == 0) return null;
                var c = cfs[0];
                pic = string.IsNullOrEmpty(c.Picture) ? StageKit.FixPicture(c.Label) : c.Picture; words = string.IsNullOrEmpty(c.Short) ? StageKit.FixWords(c.Label) : c.Short;
                score = c.NewR.ToString("0.0"); better = c.NewR;
                more = c.Label + ": " + c.Detail + ".\n" + c.Why;
            }
            var e = StageKit.Panel(compact ? 8 : 16);
            e.name = "review-tip";
            e.style.flexDirection = FlexDirection.Row;
            e.style.alignItems = Align.Center;
            e.style.flexShrink = 1;
            e.Add(Kit.PicTile(pic, compact ? 56 : 84));
            var col = new VisualElement { pickingMode = PickingMode.Ignore };
            col.style.marginLeft = 10; col.style.marginRight = 6; col.style.flexShrink = 1;
            col.Add(Kit.Strong(words, Theme.Fs));
            if (score != null)
            {
                var up = new Kit.StatPill("icons/star", score, null, false, compact ? 24 : 32, Theme.FsBig);
                up.SetColor(Theme.RatingColor(better));
                up.pickingMode = PickingMode.Ignore;
                col.Add(up);
            }
            e.Add(col);
            Kit.Tip(e, () => more);
            return e;
        }
    }
}
