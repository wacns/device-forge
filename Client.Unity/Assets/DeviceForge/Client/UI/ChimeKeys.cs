using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.UI
{
    /// <summary>The keys tapped so far. Kept outside the element, so a layout change in the middle does not lose them.</summary>
    public sealed class ChimeDraft
    {
        public bool Open;
        public readonly List<int> Steps = new List<int>();
    }

    /// <summary>
    /// The boot chime on eight keys (GAME_DESIGN §11): any four taps play their notes, then all four play back and
    /// "Keep" or "Again" appear at once. A tap on a note in the row takes it out again. The keys light in the rhythm of the tune, so it also reads with the sound off.
    /// All eight notes belong to one scale: nothing sounds wrong. The tune only changes on Keep.
    /// </summary>
    public sealed class ChimeKeys : VisualElement
    {
        public const int Length = 4;
        private const long NoteMs = 150, LitMs = 260;      // the pace of the chime itself (Synth.RenderChime)

        private readonly ChimeDraft _draft;
        private readonly Action<int[]> _keep;
        private readonly VisualElement[] _keys = new VisualElement[Synth.ChimeNoteCount];
        private readonly bool[] _lit = new bool[Synth.ChimeNoteCount];
        private readonly int[] _litGen = new int[Synth.ChimeNoteCount];
        private readonly VisualElement[] _slots = new VisualElement[Length];
        private readonly Label[] _slotText = new Label[Length];
        private readonly Label _line;
        private readonly VisualElement _done;
        private readonly bool _editing;      // opened on a finished tune (Settings): Play and Standard tune
        private int _play;

        /// <summary>keep gets the four notes; leave (optional) adds a button that goes back without changing anything; without it (a sheet with its own ✕) Play and Standard tune take its place.</summary>
        public ChimeKeys(ChimeDraft draft, Action<int[]> keep, Action leave)
        {
            _draft = draft;
            _keep = keep;
            _editing = leave == null;
            name = "chime-keys";
            style.flexDirection = FlexDirection.Column;
            float gap = Layout.Wide ? 10 : 8;

            _line = Kit.Text("", Theme.FsSmall, Theme.Text);
            Add(_line);

            var slots = Kit.Row(gap);
            slots.style.marginTop = gap;
            for (int i = 0; i < Length; i++)
            {
                int at = i;
                var s = new VisualElement();
                s.name = "chime-slot-" + i;
                s.style.flexGrow = 1; s.style.flexBasis = 0;
                s.style.height = Mathf.Max(32, Theme.T.MinTarget);
                Kit.Click(s, () => TakeOut(at));
                s.style.justifyContent = Justify.Center;
                Kit.Radius(s, 6);
                _slotText[i] = Kit.Display("", Theme.FsSmall, Theme.Text, true);
                _slotText[i].pickingMode = PickingMode.Ignore;
                _slotText[i].style.unityTextAlign = TextAnchor.MiddleCenter;
                s.Add(_slotText[i]);
                _slots[i] = s;
                slots.Add(s);
            }
            Add(slots);

            for (int r = 0; r < 2; r++)
            {
                var row = Kit.Row(gap);
                row.style.marginTop = gap;
                for (int c = 0; c < 4; c++)
                {
                    int step = r * 4 + c;
                    var k = new VisualElement();
                    k.name = "chime-key-" + step;
                    k.style.flexGrow = 1; k.style.flexBasis = 0;
                    k.style.height = Layout.Wide ? 56 : 48;
                    k.style.minWidth = Theme.T.MinTarget;
                    k.style.alignItems = Align.Center; k.style.justifyContent = Justify.Center;
                    Kit.Radius(k, 14);
                    var l = Kit.Display(Synth.ChimeNoteNames[step], Theme.FsBig, Theme.Text, true);
                    l.pickingMode = PickingMode.Ignore;
                    k.Add(l);
                    Kit.Hit(k);
                    // on the way down: a key that waits for the finger to lift feels late
                    k.RegisterCallback<PointerDownEvent>(e => { if (e.button == 0) Tap(step); });
                    k.RegisterCallback<ClickEvent>(e => e.StopPropagation());
                    _keys[step] = k;
                    row.Add(k);
                    Light(step, false);
                }
                Add(row);
            }

            var foot = Kit.Row(10);
            foot.style.marginTop = gap + 4;
            foot.style.minHeight = Theme.T.MinTarget;
            _done = Kit.Row(10);
            var keepBtn = Kit.Button("Keep", () => { _play++; if (_draft.Steps.Count == Length) _keep(_draft.Steps.ToArray()); }, Kit.BtnKind.Primary);
            keepBtn.name = "chime-keep";
            _done.Add(keepBtn);
            var again = Kit.Button("Again", () => { _play++; _draft.Steps.Clear(); Dark(); Paint(); });
            again.name = "chime-again";
            _done.Add(again);
            if (_editing)
            {
                var play = Kit.Button("Play", PlayBack);
                play.name = "chime-play";
                _done.Add(play);
            }
            foot.Add(_done);
            foot.Add(Kit.Spacer());
            if (_editing)
            {
                var std = Kit.Button("Standard tune", () =>
                {
                    _draft.Steps.Clear();
                    _draft.Steps.AddRange(Synth.DefaultChime);
                    Dark(); Paint(); PlayBack();
                }, Kit.BtnKind.Ghost);
                std.name = "chime-standard";
                foot.Add(std);
            }
            if (leave != null) foot.Add(Kit.Button("Leave it", () => { _play++; leave(); }, Kit.BtnKind.Ghost));
            Add(foot);
            Paint();

            // render the notes one a frame, so the first tap is not late
            int warm = 0;
            schedule.Execute(() => { if (warm < Synth.ChimeNoteCount) Synth.Note(warm++); }).Every(16).Until(() => warm >= Synth.ChimeNoteCount);
        }

        /// <summary>The notes of a tune as text: "C · E · G · C'".</summary>
        public static string Names(int[] steps)
        {
            if (steps == null || steps.Length != Length) steps = Synth.DefaultChime;
            var s = new string[Length];
            for (int i = 0; i < Length; i++) s[i] = Synth.ChimeNoteNames[Mathf.Clamp(steps[i], 0, Synth.ChimeNoteCount - 1)];
            return string.Join(" \u00b7 ", s);
        }

        public static bool IsStandard(int[] steps)
        {
            for (int i = 0; i < Length; i++) if (steps == null || i >= steps.Length || steps[i] != Synth.DefaultChime[i]) return false;
            return true;
        }

        /// <summary>A tap on a filled box: that note goes, the ones after it move up.</summary>
        public void TakeOut(int at)
        {
            if (at < 0 || at >= _draft.Steps.Count) return;
            _play++;
            _draft.Steps.RemoveAt(at);
            Sfx.Tick(0.8f);
            Dark();
            Paint();
        }

        /// <summary>One key pressed. With four notes in, the keys are dim and a tap does nothing until one is taken out.</summary>
        public void Tap(int step)
        {
            if (_draft.Steps.Count >= Length) return;
            _play++;
            _draft.Steps.Add(step);
            Sfx.Note(step);
            Kit.Haptic();
            Flash(step);
            Paint();
            if (_draft.Steps.Count != Length) return;
            int gen = _play;
            schedule.Execute(() => { if (gen == _play) PlayBack(); }).StartingIn(500);
        }

        private void PlayBack()
        {
            if (panel == null || _draft.Steps.Count != Length) return;
            int gen = ++_play;
            for (int i = 0; i < Length; i++)
            {
                int step = _draft.Steps[i];
                schedule.Execute(() => { if (gen != _play || panel == null) return; Sfx.Note(step); Flash(step); }).StartingIn(i * NoteMs);
            }
        }

        private void Flash(int step)
        {
            int gen = ++_litGen[step];
            Light(step, true);
            schedule.Execute(() => { if (gen == _litGen[step]) Light(step, false); }).StartingIn(LitMs);
        }

        private void Dark() { for (int i = 0; i < _keys.Length; i++) { _litGen[i]++; Light(i, false); } }

        // a light going on and off, not a movement: the same with Reduce motion
        private void Light(int step, bool on)
        {
            _lit[step] = on;
            var k = _keys[step];
            bool full = _draft.Steps.Count == Length;
            k.style.backgroundColor = on ? Theme.Amber : Theme.Raised;
            Kit.Border(k, on ? Theme.Amber : new Color(Theme.Amber.r, Theme.Amber.g, Theme.Amber.b, full ? 0.15f : 0.45f), 2);
            ((Label)k[0]).style.color = on ? Theme.Ink : full ? Theme.TextFaint : Theme.Text;
        }

        private void Paint()
        {
            int n = _draft.Steps.Count;
            _line.text = n == 0 ? "Tap any four keys. They all go together." : n < Length ? (Length - n) + (Length - n == 1 ? " more note." : " more notes.") : _editing ? "This is your tune. Tap a note above the keys to change it." : "Keep this tune? Tap a note to change it.";
            for (int i = 0; i < _keys.Length; i++) if (!_lit[i]) Light(i, false);   // dim with four notes in
            for (int i = 0; i < Length; i++)
            {
                _slotText[i].text = i < n ? Synth.ChimeNoteNames[_draft.Steps[i]] : "";
                _slots[i].style.backgroundColor = i < n ? new Color(Theme.Amber.r, Theme.Amber.g, Theme.Amber.b, 0.18f) : Theme.Ink;
                Kit.Border(_slots[i], i < n ? Theme.Amber : Theme.Hairline);
            }
            _done.style.visibility = n == Length ? Visibility.Visible : Visibility.Hidden;   // the row keeps its height
        }
    }
}
