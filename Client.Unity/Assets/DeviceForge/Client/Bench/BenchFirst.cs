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
    /// The first phone (docs/VISUAL.md §4.2, steps 1 and 2): it lies on the bench without its radio. A tap on the radio's tile
    /// flies it in; a drag snaps from far away. Then two big cards ask the first real question: big screen, or long talk.
    /// Everything is read from the game, so it works with or without the lesson on top.
    /// </summary>
    public sealed partial class BenchScreen
    {
        /// <summary>The two-way choice, over the whole bench while it is asked.</summary>
        private VisualElement _choice;
        private BenchArt.ShellPic _choiceShell;
        private readonly List<Kit.BenchSwatch> _choiceDots = new List<Kit.BenchSwatch>();
        private static readonly int[] FirstColours = { 9, 10, 3, 6, 7, 5, 8 };   // blue, orange, red, violet, green, gold, cream

        // ================================================================ the missing part

        /// <summary>The first phone still misses its radio.</summary>
        private bool FirstMissing
        {
            get { return _d != null && G != null && !_d.Locked && G.TutorialOn && !G.TutorialStepDone(TutorialStep.FillSocket) && _d.Parts.TrueForAll(p => p.Kind != (int)PartKind.Radio); }
        }

        /// <summary>Puts the missing radio into its socket and lets its picture fly there. False when nothing is missing.</summary>
        private bool PlaceMissing()
        {
            if (!FirstMissing || _peeking) return false;
            var before = _d.Clone();
            if (!G.PlaceFirstPart(_d.Id)) return false;
            BenchModel.KeepBattery(_d);
            _board.Disarm();
            Finish(before, "Radio put in");
            FlyIn(PartKind.Radio);
            return true;
        }

        private void FlyIn(PartKind k)
        {
            var layer = Reward.Layer;
            var to = _board.PartCentre(k);
            var from = _bin.TileOf((int)k);
            if (Tween.ReduceMotion || layer == null || layer.panel == null || !to.HasValue || from.panel == null || from.worldBound.width < 1) { Sfx.Place(); return; }
            const float time = 0.35f, size = 72;
            _board.HideUntilLanded(k, time);
            var p = Kit.Pic(PartKey((int)k), size);
            p.style.position = Position.Absolute;
            layer.Add(p);
            Vector2 a = layer.WorldToLocal(from.worldBound.center), b = layer.WorldToLocal(to.Value), mid = (a + b) / 2 + new Vector2(0, -60);
            Tween.To(time, t =>
            {
                float u = 1 - t;
                var at = u * u * a + 2 * u * t * mid + t * t * b;
                p.style.left = at.x - size / 2; p.style.top = at.y - size / 2;
            }, Tween.InOutCubic, () => { p.RemoveFromHierarchy(); Sfx.Place(); Kit.Haptic(); }, 0, p);
        }

        private string _lessonStep = "";

        /// <summary>Per frame: when the lesson comes to a step on the bench, the page with its control is open.</summary>
        private void FollowLesson()
        {
            string step = Lesson.StepId;
            if (step == _lessonStep) return;
            _lessonStep = step;
            if (_d == null || _compactTabs == null) return;
            if (step == "place_radio") SelectTab(TabParts);
            else if (step == "improve_it") SelectTab(G.S.Tiers[(int)TrackId.Cells] >= 2 ? TabParts : TabBody);
        }

        // ================================================================ big screen or long talk

        private bool WantsChoice()
        {
            if (_d == null || G == null || _d.Locked || !G.TutorialOn) return false;
            var t = G.Tutorial();
            return t.Step == TutorialStep.PickBody && t.DesignId == _d.Id;
        }

        private void ShowChoice(bool on)
        {
            if (on == (_choice != null) || Root == null) return;
            if (!on)
            {
                _choice.RemoveFromHierarchy();
                _choice = null;
                _page.style.display = DisplayStyle.Flex;
                Tween.FadeIn(_page, 0.18f);
                return;
            }
            _board.CancelDrag();
            _board.Disarm();
            _choice = BuildChoice();
            _page.style.display = DisplayStyle.None;   // hidden, not covered: only the cards can be touched
            Root.Add(_choice);
        }

        private VisualElement BuildChoice()
        {
            var cs = Shell.ContentSize;
            var host = new VisualElement { name = "first-choice" };
            host.style.flexGrow = 1;
            host.style.justifyContent = Justify.Center;
            host.style.alignItems = Align.Center;

            var row = Line(Align.Stretch);
            var list = G.FirstPhoneChoices(_d.Id);
            // what is left for the pictures after the words, the figures and the colours
            float pic = Mathf.Clamp(cs.y - 44 - (Layout.Compact ? 128 : 200), 84, 280);
            float w = Mathf.Clamp((cs.x - 56) / 2, 200, 400);
            for (int i = 0; i < list.Count; i++)
            {
                var c = list[i];
                var other = list[1 - i];
                var card = new Kit.PicCard(ArtKeys.Choice(c.Picture), c.Title, null, () => PickFirst(c), false, pic) { name = "choice-" + c.Index };
                card.Title.style.fontSize = Theme.T.FsTitle;
                card.style.width = w;
                if (i > 0) card.style.marginLeft = Theme.T.Gap + 4;
                var facts = Line();
                facts.pickingMode = PickingMode.Ignore;
                facts.style.marginTop = 4;
                Fact(facts, "parts/size_screen", c.Diagonal.ToString("0.0") + "\"", c.Diagonal > other.Diagonal);
                Fact(facts, "icons/axis_stamina", c.Hours.ToString("0") + " h", c.Hours > other.Hours);
                if (w >= 240) Fact(facts, "parts/size_thick", c.T.ToString("0") + " mm", c.T < other.T);
                card.Body.Add(facts);
                row.Add(card);
                Tween.PopIn(card, 0.25f, 0.08f * i);
            }
            host.Add(row);

            // the colour, just for fun
            var paint = Line();
            paint.name = "choice-colors";
            paint.style.marginTop = 6;
            _choiceShell = new BenchArt.ShellPic(44, Theme.Shells[Mathf.Clamp(_d.ShellColor, 0, Theme.Shells.Length - 1)]);
            paint.Add(_choiceShell);
            var dots = BuildColours(FirstColours, 30);
            dots.style.flexWrap = Wrap.NoWrap;
            _choiceDots.Clear();
            foreach (var d in dots.Children())
            {
                var s = (Kit.BenchSwatch)d;
                _choiceDots.Add(s);
                s.RegisterCallback<ClickEvent>(_ => PaintChoice());
            }
            paint.Add(dots);
            host.Add(paint);
            PaintChoice();
            return host;
        }

        /// <summary>A figure on a card; green where this card is the better one.</summary>
        private static void Fact(VisualElement host, string key, string value, bool better)
        {
            var p = new Kit.StatPill(key, value, null, true);
            p.pickingMode = PickingMode.Ignore;
            p.SetColor(better ? Theme.Lime : Theme.Text);
            p.style.marginLeft = p.style.marginRight = 3;
            host.Add(p);
        }

        private void PaintChoice()
        {
            if (_d == null || _choiceShell == null) return;
            _choiceShell.SetColor(Theme.Shells[Mathf.Clamp(_d.ShellColor, 0, Theme.Shells.Length - 1)]);
            foreach (var s in _choiceDots) s.SetSelected(s.userData is int && (int)s.userData == _d.ShellColor);
        }

        private void PickFirst(FirstPhoneChoice c)
        {
            if (_choice == null || _d == null || !G.ChooseFirstPhone(_d.Id, c.Index)) return;
            BenchModel.ClampIntoBoard(_d);
            _hist.Clear();   // the lesson moves on from here
            Sfx.Place();
            Kit.Haptic();
            if (_compactTabs != null) SelectTab(TabBody);   // see what it became
            Session.Changed();
            ShowChoice(false);
            Root.schedule.Execute(() => { if (_btnBuild != null && _btnBuild.panel != null) Reward.Pop(_btnBuild, ArtKeys.Choice(c.Picture), null, Theme.Lime); }).StartingIn(120);   // once the bench is laid out again
        }
    }
}
