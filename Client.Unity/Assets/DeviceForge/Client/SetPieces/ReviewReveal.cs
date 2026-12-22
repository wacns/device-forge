using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.Screens;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.SetPieces
{
    /// <summary>
    /// Moment 3, Review reveal (GAME_DESIGN §13.3; 6–8 s, short 2.5 s). The three outlets' cards slide in
    /// face down, fanned; each flips in 350 ms (ease-out back), the most extreme last; its score counts up,
    /// the stamp lands and the pull quote types in. The ring fills red → amber → green to R and pulses (gold
    /// rim at 8.5+, grey and a dry line from Pip under 4). Then the waterfall builds term by term with a
    /// tick per bar, and the top counterfactual slides in. Ends on "See the full breakdown".
    /// It replays the review the simulation already computed; nothing here changes the game.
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

        private enum Frame { Full, Regular, Compact }

        /// <summary>Runs the reveal as the next phase of an open stage (the launch show calls this).</summary>
        public static void Begin(SetPieceStage st, Game g, Product p)
        {
            bool relay = st.Relaying;
            st.BeginPhase("review", 3);
            var f = ReviewFacts.For(g, p);
            st.Clear();
            if (f == null) { st.Done(); st.Close(); return; }
            st.Relayout = () => Begin(st, g, p);
            var rv = f.Rv;
            var root = st.Root;
            var safe = st.Safe;
            root.style.backgroundColor = Theme.Hex(0x111214);

            // ---- frame (LAYOUT §4.10): today's 1920 x 1080 layout when it fits; the Regular layout (cards 340 x 300,
            // ring 140, waterfall 880 x 260) from about 1060 x 840; else Compact: 3 paper cards over a 120 u row with the
            // ring, the top counterfactual and the actions. The waterfall is cut on Compact ("Full breakdown" has it).
            float W = st.W, H = st.H;
            var frame = st.Wide && W >= 1900 && H >= 1040 ? Frame.Full : (!st.Compact && W >= 1060 && H >= 840 ? Frame.Regular : Frame.Compact);
            bool compact = frame == Frame.Compact;
            float reserve = st.SkipReserve;
            var o = frame == Frame.Full ? new Vector2((W - 1920) / 2, (H - 1080) / 2) : Vector2.zero;

            // a warm desk light from the top (bleeds)
            var scr = st.Screen;
            float gs = scr.x / 1920f;
            var glow = new SetPiece.Glow { Color = Theme.Hex(0xFFE3B0), Strength = 0.35f };
            var glowBox = SetPiece.Abs(scr.x / 2 - 900 * gs, -700 * gs, 1800 * gs, 1500 * gs);
            glowBox.Add(glow);
            glow.style.flexGrow = 1;
            st.Back.Add(glowBox);

            // ---- the header
            var kicker = Kit.Caps("The reviews are in · " + g.DateLabel, Theme.Amber);
            var title = SetPiece.Headline(p.Name.ToUpperInvariant(), SetPiece.Fs(40, Theme.FsTitle), Theme.Text);
            if (compact)
            {
                // one line: caps on the left, the name beside it
                var head = Kit.Row(16);
                head.style.position = Position.Absolute;
                head.style.left = 0; head.style.top = 0; head.style.right = reserve;
                head.style.minHeight = 28;
                head.pickingMode = PickingMode.Ignore;
                head.Add(kicker);
                title.style.unityTextAlign = TextAnchor.MiddleLeft;
                title.style.flexShrink = 1;
                head.Add(title);
                safe.Add(head);
            }
            else if (frame == Frame.Full)
            {
                safe.Add(SetPiece.Centered(kicker, o.y + 40, reserve));
                safe.Add(SetPiece.Centered(title, o.y + 62, reserve));
            }
            else
            {
                safe.Add(SetPiece.Centered(kicker, 4, reserve));
                safe.Add(SetPiece.Centered(title, 24, reserve));
            }

            // ---- the three cards, fanned (±4° today, ±3° on Compact so the text stays inside the safe area)
            int n = Defs.Personas.Length;
            float cardW, cardH, gap, cardTop, fanStep;
            if (frame == Frame.Full) { cardW = 380; cardH = 330; gap = 36; cardTop = o.y + 130; fanStep = 4; }
            else if (frame == Frame.Regular) { cardW = 340; cardH = 300; gap = 24; cardTop = 78; fanStep = 4; }
            else
            {
                gap = 12;
                cardW = Mathf.Min(250, (W - 2 * gap - 8) / n);
                cardTop = 40;
                cardH = Mathf.Clamp(H - 120 - cardTop - 16, 150, 220);
                fanStep = 3;
            }
            var holders = new List<VisualElement>();
            var cards = new List<ReviewPersonaCard>();
            float total = n * cardW + (n - 1) * gap, x0 = W / 2 - total / 2;
            for (int i = 0; i < n; i++)
            {
                var holder = SetPiece.Abs(x0 + i * (cardW + gap), cardTop, cardW, cardH);
                float fan = (i - (n - 1) / 2f) * fanStep;
                holder.style.rotate = new Rotate(new Angle(fan));
                holder.style.translate = new Translate(0, Mathf.Abs(fan) * (compact ? 1.5f : 2.5f));
                var c = new ReviewPersonaCard(f, i, cardW, false);
                c.style.height = cardH;
                c.style.minHeight = cardH;
                if (!st.Wide || compact) FitCard(c, compact, cardW, cardH);
                if (fan != 0)   // a rotated card's label boxes overlap only as bounding boxes: tell the layout audit
                    c.Query<Label>().ForEach(l => l.AddToClassList("df-overlap-ok"));
                holder.Add(c);
                safe.Add(holder);
                holders.Add(holder);
                cards.Add(c);
            }
            // flip order: closest to the headline first, the most extreme last
            var order = new List<int>();
            for (int i = 0; i < n; i++) order.Add(i);
            order.Sort((a, b) => Math.Abs(cards[a].Value - rv.R).CompareTo(Math.Abs(cards[b].Value - rv.R)));

            // ---- the ring, the waterfall, the top counterfactual and the actions
            float ringSize = frame == Frame.Full ? 240 : frame == Frame.Regular ? 140 : 104;
            var ringBox = new VisualElement();
            ringBox.style.alignItems = Align.Center;
            ringBox.style.flexShrink = 0;
            var ring = new ReviewRing(ringSize, "REVIEW");
            ring.Ring.Value = 0; ring.Number.text = "";
            ringBox.Add(ring);
            var ringNote = Kit.Dim("The mean of the three outlets, 5.5 plus the terms.", Theme.FsSmall);
            ringNote.style.marginTop = Theme.Sp(12); ringNote.style.unityTextAlign = TextAnchor.MiddleCenter;
            ringNote.style.maxWidth = frame == Frame.Full ? 300 : 200;
            if (!compact) ringBox.Add(ringNote);
            var pip = Kit.Text("", Theme.FsSmall, Theme.TextDim);
            pip.style.marginTop = Theme.Sp(10); pip.style.unityTextAlign = compact ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            pip.style.maxWidth = frame == Frame.Full ? 300 : 360;
            ringBox.style.opacity = 0;

            VisualElement wfBox = null;
            ReviewWaterfall wf = null;
            if (!compact)
            {
                wfBox = new VisualElement();
                wfBox.pickingMode = PickingMode.Position;
                var wfPanel = ReviewKit.Panel("Why " + rv.R.ToString("0.0") + ": the rating from 5.5, term by term");
                wf = new ReviewWaterfall(f, frame == Frame.Full ? 290 : 260);
                wf.Reveal(0, false);
                wfPanel.Add(wf);
                wfBox.Add(wfPanel);
                wfBox.style.opacity = 0;
            }

            var cfs = f.Counterfactuals(1);
            VisualElement cfRow = null;
            if (cfs.Count > 0)
            {
                cfRow = Kit.Card(10);
                cfRow.style.backgroundColor = Theme.Hex(0x161A20);
                cfRow.style.borderLeftWidth = 3; cfRow.style.borderLeftColor = Theme.Teal;
                var cap = Kit.Caps("What would have moved it", Theme.Teal);
                cap.style.marginLeft = Theme.Sp(12); cap.style.marginTop = 4;
                cfRow.Add(cap);
                cfRow.Add(ReviewKit.CounterfactualRow(cfs[0]));
                cfRow.style.opacity = 0;
            }

            var actions = compact ? Kit.Col(8) : Kit.Row(12);
            actions.style.flexShrink = 0;
            var backBtn = Kit.Button("Back to the lab", () => { st.Done(); st.Close(); }, Kit.BtnKind.Ghost);
            var full = Kit.Button(compact ? "Full breakdown" : "See the full breakdown", () =>
            {
                var shell = st.Shell;
                int id = p.Id;
                st.Done();
                st.Close();
                if (Flows.OpenReview != null) Flows.OpenReview(shell, id);
            }, Kit.BtnKind.Primary);
            if (frame == Frame.Full) full.style.minWidth = 260;
            if (compact) { actions.Add(full); actions.Add(backBtn); actions.style.alignItems = Align.Stretch; }
            else { actions.Add(backBtn); actions.Add(full); }
            actions.style.opacity = 0;
            actions.style.display = DisplayStyle.None;

            if (frame == Frame.Full)
            {
                // today's absolute layout, centred in the safe area
                ringBox.style.position = Position.Absolute; ringBox.style.left = o.x + 150; ringBox.style.top = o.y + 530; ringBox.style.width = 300;
                ringBox.Add(pip);
                safe.Add(ringBox);
                wfBox.style.position = Position.Absolute; wfBox.style.left = o.x + 520; wfBox.style.top = o.y + 520; wfBox.style.width = 1250;
                safe.Add(wfBox);
                if (cfRow != null)
                {
                    cfRow.style.position = Position.Absolute;
                    cfRow.style.left = o.x + 520; cfRow.style.top = o.y + 940; cfRow.style.width = 700;
                    safe.Add(cfRow);
                }
                actions.style.position = Position.Absolute;
                actions.style.right = W - (o.x + 1770); actions.style.top = o.y + 975;
                safe.Add(actions);
            }
            else if (frame == Frame.Regular)
            {
                // under the cards: ring | waterfall, then counterfactual | actions (flex, so it fits 1060 x 800 and up)
                var lower = new VisualElement();
                lower.style.position = Position.Absolute;
                lower.style.left = x0; lower.style.right = W - (x0 + total);
                lower.style.top = cardTop + cardH + 40; lower.style.bottom = 0;
                lower.pickingMode = PickingMode.Ignore;
                var top = Kit.Row(24, Align.FlexStart);
                top.pickingMode = PickingMode.Ignore;
                ringBox.style.width = 200;
                ringBox.Add(pip);
                top.Add(ringBox);
                wfBox.style.flexGrow = 1; wfBox.style.flexShrink = 1;
                top.Add(wfBox);
                lower.Add(top);
                lower.Add(Kit.Spacer());
                var bottom = Kit.Row(16, Align.FlexEnd);
                bottom.pickingMode = PickingMode.Ignore;
                if (cfRow != null) { cfRow.style.flexGrow = 1; cfRow.style.flexShrink = 1; cfRow.style.maxWidth = 640; bottom.Add(cfRow); }
                bottom.Add(Kit.Spacer());
                bottom.Add(actions);
                lower.Add(bottom);
                safe.Add(lower);
            }
            else
            {
                // Compact: a 120 u row at the bottom: ring 104 | (Pip line) counterfactual | Full breakdown / Back
                var rowB = Kit.Row(12, Align.Center);
                rowB.style.position = Position.Absolute;
                rowB.style.left = 0; rowB.style.right = 0; rowB.style.bottom = 0; rowB.style.height = 120;
                rowB.pickingMode = PickingMode.Ignore;
                rowB.Add(ringBox);
                var mid = Kit.Col(4);
                mid.style.flexGrow = 1; mid.style.flexShrink = 1;
                mid.pickingMode = PickingMode.Ignore;
                pip.style.display = DisplayStyle.None;
                mid.Add(pip);
                if (cfRow != null) { cfRow.style.maxWidth = 620; mid.Add(cfRow); }
                rowB.Add(mid);
                rowB.Add(actions);
                safe.Add(rowB);
            }
            var hint = st.SkipControl();

            // ---- beats
            Action greyPip = () =>
            {
                ring.Grey();
                pip.text = "Pip: \u201C" + PipLine(p) + "\u201D";
                pip.style.display = DisplayStyle.Flex;
                if (compact && cfRow != null) cfRow.style.display = DisplayStyle.None;   // one line of room: Pip has it
            };
            Action ringEnd = () =>
            {
                if (rv.R >= 8.5) { Sfx.Fanfare(); Tween.Pulse(ring, 0.08f, 0.45f); }
                else if (rv.R < 4) { greyPip(); Tween.FadeIn(pip, 0.3f); }
            };
            Action fillRing = () =>
            {
                ringBox.style.opacity = 1;
                Tween.FadeIn(ringBox, 0.25f);
                ring.Fill(rv.R, st.Short ? 0.8f : 1.2f, st.Guard(ringEnd));
            };
            Action showCf = () =>
            {
                if (cfRow != null) { cfRow.style.opacity = 1; Tween.SlideIn(cfRow, 60 * (compact ? 0.5f : 1f), 0.32f); Sfx.Whoosh(); }
            };
            Action showActions = () =>
            {
                actions.style.display = DisplayStyle.Flex;
                actions.style.opacity = 1;
                Tween.FadeIn(actions, 0.3f);
                hint.style.display = DisplayStyle.None;
                st.Done();
            };
            Action endState = () =>
            {
                for (int i = 0; i < n; i++)
                {
                    Tween.Cancel(holders[i]); Tween.Cancel(cards[i]); Tween.Cancel(cards[i].Stamp); Tween.Cancel(cards[i].Score);
                    holders[i].style.opacity = 1;
                    cards[i].style.scale = new Scale(Vector3.one);
                    cards[i].SetFace(true);
                    cards[i].Score.text = cards[i].Value.ToString("0.0");
                    cards[i].Stamp.style.opacity = 1; cards[i].Stamp.style.scale = new Scale(Vector3.one);
                    cards[i].Quote.text = "\u201C" + cards[i].Lines.Headline + "\u201D";
                    cards[i].ButLine.style.opacity = 1; cards[i].Closer.style.opacity = 1;
                }
                Tween.Cancel(ring.Ring);
                ringBox.style.opacity = 1;
                ring.Set(rv.R);
                if (rv.R < 4) greyPip();
                if (wfBox != null) { wfBox.style.opacity = 1; wf.Reveal(wf.Count, false); }
                if (cfRow != null) cfRow.style.opacity = 1;
                showActions();
            };
            st.OnSkip = endState;

            if (relay) { endState(); return; }

            if (st.Reduced)
            {
                endState();
                SetPiece.Fade(root, 0, 1, 1f);
                Sfx.Stamp();
                return;
            }

            if (st.Short)
            {
                // 2.5 s: all cards flip together, the ring fills, the waterfall appears whole
                for (int i = 0; i < n; i++)
                {
                    var c = cards[i];
                    c.ButLine.style.opacity = 0; c.Closer.style.opacity = 0;
                    st.At(0.15f, () => c.Flip(() => { c.Quote.text = "\u201C" + c.Lines.Headline + "\u201D"; Tween.FadeIn(c.ButLine, 0.25f, 0.2f); Tween.FadeIn(c.Closer, 0.25f, 0.3f); }));
                }
                st.At(0.5f, () => Sfx.Stamp());
                st.At(0.6f, fillRing);
                if (wfBox != null) st.At(1.5f, () => { wfBox.style.opacity = 1; Tween.FadeIn(wfBox, 0.3f); wf.Reveal(wf.Count, true); Sfx.Tick(); });
                st.At(compact ? 1.4f : 1.9f, showCf);
                st.At(compact ? 1.9f : 2.4f, showActions);
                return;
            }

            // full: about 7.5 s (about 5.5 s on Compact, which has no waterfall)
            for (int i = 0; i < n; i++)
            {
                var h = holders[i];
                var c = cards[i];
                c.ButLine.style.opacity = 0; c.Closer.style.opacity = 0;
                var rest = h.style.translate.value;
                float restY = rest.y.value;
                float drop = compact ? 120 : 220;
                h.style.opacity = 0;
                Tween.To(0.45f, k => { h.style.opacity = Mathf.Clamp01(k * 2); h.style.translate = new Translate(0, restY + drop * (1 - k)); }, Tween.OutQuint, null, 0.08f * i, h);
            }
            st.At(0.15f, () => Sfx.Whoosh());
            float t = 0.8f;
            for (int j = 0; j < order.Count; j++)
            {
                var c = cards[order[j]];
                st.At(t, () =>
                {
                    c.Flip(() =>
                    {
                        c.Score.text = "0.0";
                        Tween.Count(c.Score, 0, c.Value, v => v.ToString("0.0"), c.Score);
                        c.Quote.text = "";
                        SetPiece.Type(c.Quote, "\u201C" + c.Lines.Headline + "\u201D", 70);
                        Tween.FadeIn(c.ButLine, 0.3f, 0.6f);
                        Tween.FadeIn(c.Closer, 0.3f, 0.8f);
                    });
                    Sfx.Whoosh();
                });
                st.At(t + 0.45f, () => { Sfx.Stamp(); Kit.Haptic(HapticKind.Stamp); Tween.PopIn(c.Stamp, 0.25f); });
                t += 1.0f;
            }
            float tr = t + 0.1f;                    // ~3.9 s
            st.At(tr, fillRing);
            float tc;
            if (wfBox != null)
            {
                float tw = tr + 1.4f;               // ~5.3 s
                st.At(tw, () => { wfBox.style.opacity = 1; Tween.FadeIn(wfBox, 0.25f); });
                int bars = wf.Count;
                for (int i = 1; i <= bars; i++)
                {
                    int k = i;
                    st.At(tw + 0.15f + 0.14f * i, () => { wf.Reveal(k); Sfx.Tick(0.85f + 0.06f * k); });
                }
                tc = tw + 0.3f + 0.14f * bars;      // ~6.9 s
            }
            else tc = tr + 1.4f;
            st.At(tc, showCf);
            st.At(tc + 0.5f, showActions);
        }

        /// <summary>
        /// Fits a persona card (Screens/ReviewWidgets.cs builds it for the 1920 x 1080 layout) to a smaller card:
        /// tighter padding, a 48 u stamp; on Compact the outlet, the score, the pull quote (4 lines at 14)
        /// and, when the card is tall enough, the outlet's one-line verdict.
        /// </summary>
        private static void FitCard(ReviewPersonaCard c, bool compact, float cardW, float cardH)
        {
            Kit.Pad(c.Face, compact ? 10 : 16);
            // no overflow clip on the face: a rounded clip on a rotated card leaves pinholes at its corners
            float stamp = compact ? 48 : 60;
            c.Stamp.style.width = stamp; c.Stamp.style.height = stamp;
            Kit.Radius(c.Stamp, stamp / 2);
            if (!compact) return;
            c.ButLine.style.display = DisplayStyle.None;
            if (cardW < 230)
            {
                // the outlet's one-line description would wrap to three lines here and push the quote out
                var names = c.Face.childCount > 0 && c.Face[0].childCount > 0 ? c.Face[0][0] : null;
                if (names != null && names.childCount > 1) names[1].style.display = DisplayStyle.None;
            }
            if (cardH < 200) c.Closer.style.display = DisplayStyle.None;
            else { c.Closer.style.marginTop = 6; c.Closer.style.maxHeight = 2 * Theme.T.FsSmall * 1.4f; c.Closer.style.overflow = Overflow.Hidden; }
            c.Quote.style.maxHeight = 4 * 14 * 1.4f;
            c.Quote.style.overflow = Overflow.Hidden;
        }

        /// <summary>Pip's one dry line when the ring greys under 4 (§13.3).</summary>
        private static string PipLine(Product p)
        {
            string[] lines =
            {
                "Well. The box is very nice.",
                "I measured it twice. It did not help.",
                "Every great company has a drawer of these.",
                "Let's call it a learning device.",
            };
            return lines[Math.Abs(p.Id) % lines.Length];
        }
    }
}
