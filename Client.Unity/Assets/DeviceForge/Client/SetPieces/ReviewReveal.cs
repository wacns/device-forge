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

        private const float CardW = 380;

        /// <summary>Runs the reveal as the next phase of an open stage (the launch show calls this).</summary>
        public static void Begin(SetPieceStage st, Game g, Product p)
        {
            st.BeginPhase("review", 3);
            var f = ReviewFacts.For(g, p);
            var root = st.Root;
            root.Clear();
            if (f == null) { st.Done(); st.Close(); return; }
            var rv = f.Rv;
            root.style.backgroundColor = Theme.Hex(0x111214);

            // a warm desk light from the top
            var glow = new SetPiece.Glow { Color = Theme.Hex(0xFFE3B0), Strength = 0.35f };
            var glowBox = SetPiece.Abs(960 - 900, -700, 1800, 1500);
            glowBox.Add(glow);
            glow.style.flexGrow = 1;
            root.Add(glowBox);

            var kicker = Kit.Caps("The reviews are in · " + g.DateLabel, Theme.Amber);
            kicker.style.position = Position.Absolute; kicker.style.left = 0; kicker.style.right = 0; kicker.style.top = 40;
            kicker.style.unityTextAlign = TextAnchor.MiddleCenter;
            root.Add(kicker);
            var title = SetPiece.Headline(p.Name.ToUpperInvariant(), 40, Theme.Text);
            title.style.position = Position.Absolute; title.style.left = 0; title.style.right = 0; title.style.top = 62;
            root.Add(title);

            // ---- the three cards, fanned
            int n = Defs.Personas.Length;
            var holders = new List<VisualElement>();
            var cards = new List<ReviewPersonaCard>();
            float gap = 36, total = n * CardW + (n - 1) * gap, x0 = 960 - total / 2;
            for (int i = 0; i < n; i++)
            {
                var holder = SetPiece.Abs(x0 + i * (CardW + gap), 130, CardW, 330);
                float fan = (i - (n - 1) / 2f) * 4f;
                holder.style.rotate = new Rotate(new Angle(fan));
                holder.style.translate = new Translate(0, Mathf.Abs(fan) * 2.5f);
                var c = new ReviewPersonaCard(f, i, CardW, false);
                c.style.height = 330;
                holder.Add(c);
                root.Add(holder);
                holders.Add(holder);
                cards.Add(c);
            }
            // flip order: closest to the headline first, the most extreme last
            var order = new List<int>();
            for (int i = 0; i < n; i++) order.Add(i);
            order.Sort((a, b) => Math.Abs(cards[a].Value - rv.R).CompareTo(Math.Abs(cards[b].Value - rv.R)));

            // ---- the ring and the pull quote (bottom left)
            var ringBox = SetPiece.Abs(150, 530, 300, -1);
            ringBox.style.alignItems = Align.Center;
            var ring = new ReviewRing(240, "REVIEW");
            ring.Ring.Value = 0; ring.Number.text = "";
            ringBox.Add(ring);
            var ringNote = Kit.Dim("The mean of the three outlets, 5.5 plus the terms.", Theme.FsTiny);
            ringNote.style.marginTop = 12; ringNote.style.unityTextAlign = TextAnchor.MiddleCenter;
            ringBox.Add(ringNote);
            var pip = Kit.Text("", Theme.FsSmall, Theme.TextDim);
            pip.style.marginTop = 10; pip.style.unityTextAlign = TextAnchor.MiddleCenter;
            ringBox.Add(pip);
            ringBox.style.opacity = 0;
            root.Add(ringBox);

            // ---- the waterfall (bottom right)
            var wfBox = SetPiece.Abs(520, 520, 1250, -1);
            wfBox.pickingMode = PickingMode.Position;
            var wfPanel = ReviewKit.Panel("Why " + rv.R.ToString("0.0") + ": the rating from 5.5, term by term");
            var wf = new ReviewWaterfall(f, 290);
            wf.Reveal(0, false);
            wfPanel.Add(wf);
            wfBox.Add(wfPanel);
            wfBox.style.opacity = 0;
            root.Add(wfBox);

            // ---- the top counterfactual and the actions
            var cfs = f.Counterfactuals(1);
            VisualElement cfRow = null;
            if (cfs.Count > 0)
            {
                cfRow = Kit.Card(10);
                cfRow.style.backgroundColor = Theme.Hex(0x161A20);
                cfRow.style.borderLeftWidth = 3; cfRow.style.borderLeftColor = Theme.Teal;
                var cap = Kit.Caps("What would have moved it most", Theme.Teal);
                cap.style.marginLeft = 12; cap.style.marginTop = 4;
                cfRow.Add(cap);
                cfRow.Add(ReviewKit.CounterfactualRow(cfs[0]));
                cfRow.style.position = Position.Absolute;
                cfRow.style.left = 520; cfRow.style.top = 940; cfRow.style.width = 700;
                cfRow.style.opacity = 0;
                root.Add(cfRow);
            }
            var actions = Kit.Row(12);
            actions.style.position = Position.Absolute;
            actions.style.right = 150; actions.style.top = 975;
            actions.Add(Kit.Button("Back to the lab", () => { st.Done(); st.Close(); }, Kit.BtnKind.Ghost));
            var full = Kit.Button("See the full breakdown", () =>
            {
                var shell = st.Shell;
                int id = p.Id;
                st.Done();
                st.Close();
                if (Flows.OpenReview != null) Flows.OpenReview(shell, id);
            }, Kit.BtnKind.Primary);
            full.style.minWidth = 260;
            actions.Add(full);
            actions.style.opacity = 0;
            actions.style.display = DisplayStyle.None;
            root.Add(actions);
            var hint = SetPiece.SkipHint();
            root.Add(hint);

            // ---- beats
            Action ringEnd = () =>
            {
                if (rv.R >= 8.5) { Sfx.Fanfare(); Tween.Pulse(ring, 0.08f, 0.45f); }
                else if (rv.R < 4) { ring.Grey(); pip.text = "Pip: \u201C" + PipLine(p) + "\u201D"; Tween.FadeIn(pip, 0.3f); }
            };
            Action fillRing = () =>
            {
                ringBox.style.opacity = 1;
                Tween.FadeIn(ringBox, 0.25f);
                ring.Fill(rv.R, st.Short ? 0.8f : 1.2f, st.Guard(ringEnd));
            };
            Action showCf = () =>
            {
                if (cfRow != null) { cfRow.style.opacity = 1; Tween.SlideIn(cfRow, 60, 0.32f); Sfx.Whoosh(); }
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
                if (rv.R < 4) { ring.Grey(); pip.text = "Pip: \u201C" + PipLine(p) + "\u201D"; }
                wfBox.style.opacity = 1;
                wf.Reveal(wf.Count, false);
                if (cfRow != null) cfRow.style.opacity = 1;
                showActions();
            };
            st.OnSkip = endState;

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
                st.At(1.5f, () => { wfBox.style.opacity = 1; Tween.FadeIn(wfBox, 0.3f); wf.Reveal(wf.Count, true); Sfx.Tick(); });
                st.At(1.9f, showCf);
                st.At(2.4f, showActions);
                return;
            }

            // full: about 7.5 s
            for (int i = 0; i < n; i++)
            {
                var h = holders[i];
                var c = cards[i];
                c.ButLine.style.opacity = 0; c.Closer.style.opacity = 0;
                var rest = h.style.translate.value;
                float restY = rest.y.value;
                h.style.opacity = 0;
                Tween.To(0.45f, k => { h.style.opacity = Mathf.Clamp01(k * 2); h.style.translate = new Translate(0, restY + 220 * (1 - k)); }, Tween.OutQuint, null, 0.08f * i, h);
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
                st.At(t + 0.45f, () => { Sfx.Stamp(); Tween.PopIn(c.Stamp, 0.25f); });
                t += 1.0f;
            }
            float tr = t + 0.1f;                    // ~3.9 s
            st.At(tr, fillRing);
            float tw = tr + 1.4f;                   // ~5.3 s
            st.At(tw, () => { wfBox.style.opacity = 1; Tween.FadeIn(wfBox, 0.25f); });
            int bars = wf.Count;
            for (int i = 1; i <= bars; i++)
            {
                int k = i;
                st.At(tw + 0.15f + 0.14f * i, () => { wf.Reveal(k); Sfx.Tick(0.85f + 0.06f * k); });
            }
            float tc = tw + 0.3f + 0.14f * bars;    // ~6.9 s
            st.At(tc, showCf);
            st.At(tc + 0.5f, showActions);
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
