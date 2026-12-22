using DeviceForge.Client.App;
using DeviceForge.Client.Tutorial;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.SetPieces
{
    /// <summary>
    /// The first sale of a company: Pip jumps up with "First sale!", coins fly to the counter and paper falls. It lies on the
    /// effects layer for two seconds, takes no taps and never stops the clock. Once per company (noted in the save).
    /// </summary>
    public static class Firsts
    {
        private const string Mark = "first.sale";
        private static Shell _shell;
        private static bool _due;
        private static Game _for;

        [AppInit(92)]
        private static void Init(Shell shell)
        {
            _shell = shell;
            Session.OnWeek += _ => Look();
            shell.Root.schedule.Execute(Pump).Every(120);
        }

        private static void Look()
        {
            var g = Session.G;
            if (g == null || g.S.Seen == null || g.S.Seen.Contains(Mark)) return;
            Product one = null;
            foreach (var p in g.S.Products)
            {
                if (p.Owner >= 0 || p.LaunchWeek < 0) continue;
                if (one != null) { g.S.Seen.Add(Mark); return; }   // an older company, long past it
                one = p;
            }
            if (one == null || one.Units <= 0) return;
            if (one.Weekly.Count > 12) { g.S.Seen.Add(Mark); return; }
            _due = true; _for = g;
        }

        private static void Pump()
        {
            if (!_due) return;
            var g = Session.G;
            if (g != _for || g == null) { _due = false; return; }
            // after the launch show; in the lesson only once the clock runs for the player
            if (_shell.ModalOpen || SetPiece.IsOpen || (Lesson.Active && Lesson.StepId != "first_sales")) return;
            _due = false;
            if (!g.S.Seen.Contains(Mark)) g.S.Seen.Add(Mark);
            Show(_shell);
        }

        /// <summary>The moment itself (the smoke run calls it too).</summary>
        public static void Show(Shell shell)
        {
            var layer = Reward.Layer;
            if (layer == null || layer.panel == null) return;
            var box = new VisualElement { name = "first-sale", pickingMode = PickingMode.Ignore };
            box.style.position = Position.Absolute;
            box.style.left = box.style.right = box.style.top = box.style.bottom = 0;
            box.style.alignItems = Align.Center;
            box.style.justifyContent = Justify.Center;
            var pip = Kit.Pic("people/pip_cheer", Theme.T.Hero);
            box.Add(pip);
            var ribbon = StageKit.Ribbon("First sale!", Layout.Compact ? 34 : 56);
            ribbon.style.marginTop = -Theme.T.Hero * 0.12f;
            box.Add(ribbon);
            layer.Add(box);
            Tween.PopIn(pip, 0.35f);
            Tween.PopIn(ribbon, 0.35f, 0.15f);
            Sfx.Fanfare();
            Kit.Haptic(HapticKind.Stamp);
            Reward.Confetti(70, 2f);
            box.schedule.Execute(() => Reward.Fly("icons/cash", pip, shell.CashTarget, 10, 30)).StartingIn(500);
            box.schedule.Execute(() => Tween.To(0.3f, k => box.style.opacity = 1 - k, Tween.Linear, box.RemoveFromHierarchy, 0, box)).StartingIn(2100);
        }
    }
}
