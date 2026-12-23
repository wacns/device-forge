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
    /// The five shapes of a phone (docs/DEPTH.md 5.1): three keypads, touch and fold, as pictures on the Body page (on low
    /// phones behind one button). Going from keys to glass the keypad leaves the phone in one move, and its room becomes cells.
    /// </summary>
    public sealed partial class BenchScreen
    {
        private static readonly string[] ShapeLines = { "All the keys", "Small keys, more room", "The keys slide away", "The screen is the phone", "Folds in half. Two batteries" };

        private sealed class ShapeTile { public VisualElement Root; public Picture Pic; public Label Word; }

        private VisualElement _shapeRow;
        private readonly List<ShapeTile> _shapes = new List<ShapeTile>();

        /// <summary>Five tiles side by side, named shape-0 to shape-4.</summary>
        private VisualElement BuildShapes(float pic, bool _)
        {
            var row = new VisualElement { name = "bench-shapes" };
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexShrink = 0;
            for (int i = 0; i < BenchModel.InputPic.Length; i++)
            {
                int idx = i;
                var t = new ShapeTile { Root = new VisualElement { name = "shape-" + i } };
                t.Root.style.flexGrow = 1; t.Root.style.flexBasis = 0; t.Root.style.minWidth = 44;
                t.Root.style.height = pic + 18;
                t.Root.style.alignItems = Align.Center;
                t.Root.style.justifyContent = Justify.Center;
                if (i > 0) t.Root.style.marginLeft = 4;
                t.Root.style.backgroundColor = Theme.Raised2;
                Kit.Radius(t.Root, Theme.T.RadiusCtl);
                t.Pic = Kit.Pic(BenchModel.InputPic[i], pic - 4);
                t.Root.Add(t.Pic);
                t.Word = Kit.Display(BenchModel.InputName[i], Theme.FsTiny, Theme.Text);
                t.Word.pickingMode = PickingMode.Ignore;
                t.Word.style.whiteSpace = WhiteSpace.NoWrap;
                t.Root.Add(t.Word);
                Kit.Click(t.Root, () => PickShape(idx, true));
                _shapes.Add(t);
                row.Add(t.Root);
            }
            return row;
        }

        private LineId? ShapeNeeds(int i)
        {
            if (G.BestGen(LineId.Body) < Design.BodyFor(i)) return LineId.Body;
            if (G.BestGen(LineId.Screen) < Bench.ScreenFor(i)) return LineId.Screen;
            return null;
        }

        private static string NeedName(int i, LineId line) { return Lines.Gen(line, line == LineId.Body ? Design.BodyFor(i) : Bench.ScreenFor(i)).Name; }

        private void RefreshShapes()
        {
            if (_shapeRow == null) return;
            int now = BenchModel.Shape(_d);
            if (_shapes.Count == 0) { var p = _shapeRow.Q<Picture>(); if (p != null) p.Key = BenchModel.InputPic[now]; return; }
            for (int i = 0; i < _shapes.Count; i++)
            {
                var t = _shapes[i];
                bool open = i == now || ShapeNeeds(i) == null;
                Kit.Border(t.Root, i == now ? Theme.Amber : Theme.Raised2, 3);
                t.Pic.style.opacity = open ? 1f : 0.45f;
                t.Word.style.color = open ? Theme.Text : Theme.TextDim;
                Kit.BenchCorner(t.Root, "lock", open ? null : "icons/state_lock", 18, false);
            }
        }

        /// <summary>The shapes as large cards, with what each one is and what it still needs.</summary>
        private void OpenShapes()
        {
            if (_d == null || _peeking) return;
            var row = Wrapped();
            row.name = "shape-sheet";
            row.style.justifyContent = Justify.Center;
            row.style.alignItems = Align.Stretch;
            VisualElement card = null;
            for (int i = 0; i < BenchModel.InputPic.Length; i++)
            {
                int idx = i;
                var need = ShapeNeeds(i);
                var c = new Kit.PicCard(BenchModel.InputPic[i], BenchModel.InputName[i], need == null ? ShapeLines[i] : null, () => { Shell.CloseModal(card); PickShape(idx, true); }, false, Theme.T.CardPic);
                c.name = "shape-" + i;
                c.style.width = Layout.Compact ? 132 : 170;
                c.style.marginRight = 8; c.style.marginBottom = 8;
                c.Selected = i == BenchModel.Shape(_d);
                if (need != null && !c.Selected) c.SetLock(BenchArt.LineKey(need.Value, need == LineId.Body ? Design.BodyFor(i) : Bench.ScreenFor(i)), NeedName(i, need.Value));
                row.Add(c);
            }
            card = Shell.OpenSheet("Its shape", row, 760, true);
        }

        private bool PickShape(int i, bool say)
        {
            if (_d == null || _peeking || i < 0 || i >= BenchModel.InputPic.Length) return false;
            if (_locked) { Sfx.Error(); return false; }
            if (_d.Input == i) return true;
            var need = ShapeNeeds(i);
            if (need != null)
            {
                Sfx.Error();
                var line = need.Value;
                if (say) Shell.Toast(BenchModel.InputName[i] + " needs " + NeedName(i, line), Theme.Warn, BenchArt.LineKey(line, line == LineId.Body ? Design.BodyFor(i) : Bench.ScreenFor(i)), () => OpenDrawer(line));
                return false;
            }
            var before = _d.Clone();
            string error;
            if (!G.SetShape(_d, (InputKind)i, out error))
            {
                BenchHistory.Restore(before, _d);
                Sfx.Error();
                if (say) Shell.Toast(Words.Short(error ?? "Not possible", 7), Theme.Warn, "icons/state_warn");
                return false;
            }
            BenchModel.ClampIntoBoard(_d);
            _board.Selection = -1;
            _board.Disarm();
            Finish(before, "shape");
            Sfx.Place();
            Kit.Haptic();
            if (Bench.Glass(i) && !Bench.Glass(before.Input))
            {
                SelectTab(TabBody);   // the phone is there: watch the keys go
                var pv = GameApp.I != null ? GameApp.I.Preview : null;
                if (pv != null) pv.KeypadLeaves(before, _d.Clone(), Theme.Shells[Mathf.Clamp(_d.ShellColor, 0, Theme.Shells.Length - 1)]);
            }
            Reward.Pop(_board, BenchModel.InputPic[i], _s.B.Cols * _s.B.Rows + " cells", Theme.Lime);
            Intro.Show(i == (int)InputKind.Fold ? "i_fold" : i == (int)InputKind.Touch ? "i_touch" : "");
            return true;
        }
    }
}
