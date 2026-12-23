using DeviceForge.Client.App;
using DeviceForge.Client.Tutorial;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.SetPieces
{
    /// <summary>
    /// The first times of a company: the first sale (Pip jumps up, coins fly to the counter, paper falls), and later the first
    /// colour screen, camera, touch phone and fold that goes on sale. It lies on the effects layer for two seconds, takes no
    /// taps and never stops the clock. Once per company (noted in the save).
    /// </summary>
    public static class Firsts
    {
        private const string Mark = "first.sale";
        private static Shell _shell;
        private static bool _due;

        private sealed class First { public string Id, Words, Picture; public System.Func<Design, bool> Is; }
        private static readonly First[] Eras =
        {
            new First { Id = "first.colour", Words = "First colour phone!", Picture = "parts/display_t3", Is = d => d.DisplayTier >= 3 },
            new First { Id = "first.camera", Words = "First camera phone!", Picture = "parts/camera_t1", Is = TestPhoto.HasCamera },
            new First { Id = "first.touch", Words = "First touch phone!", Picture = "parts/input_touch", Is = d => d.Input >= (int)InputKind.Touch },
            new First { Id = "first.fold", Words = "First fold!", Picture = "parts/input_fold", Is = d => d.Input == (int)InputKind.Fold },
        };
        private static First _era;

        /// <summary>A phone that has just gone on sale and is the first of its kind here. Older ones are noted without a party.</summary>
        private static void LookForEra(Game g)
        {
            foreach (var f in Eras)
            {
                if (g.S.Seen.Contains(f.Id)) continue;
                Product first = null;
                foreach (var p in g.S.Products) if (p.Owner < 0 && p.LaunchWeek >= 0 && p.Design != null && f.Is(p.Design) && (first == null || p.LaunchWeek < first.LaunchWeek)) first = p;
                if (first == null) continue;
                g.S.Seen.Add(f.Id);
                // a company that starts with such a phone on sale has nothing to celebrate
                if (g.S.Week - first.LaunchWeek <= 2 && first.LaunchWeek > (g.S.StartYear - Defs.StartYear) * Defs.WeeksPerYear) { _era = f; _for = g; }
            }
        }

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
            if (g == null || g.S.Seen == null) return;
            LookForEra(g);
            if (g.S.Seen.Contains(Mark)) return;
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
            if (!_due && _era == null) return;
            var g = Session.G;
            if (g != _for || g == null) { _due = false; _era = null; return; }
            // after the launch show; in the lesson only once the clock runs for the player
            if (_shell.ModalOpen || SetPiece.IsOpen || (Lesson.Active && Lesson.StepId != "first_sales")) return;
            if (!_due) { var f = _era; _era = null; Show(_shell, f.Words, f.Picture, false); return; }
            _due = false;
            if (!g.S.Seen.Contains(Mark)) g.S.Seen.Add(Mark);
            Show(_shell);
        }

        /// <summary>The moment itself (the smoke run calls it too).</summary>
        public static void Show(Shell shell) { Show(shell, "First sale!", "people/pip_cheer", true); }

        private static void Show(Shell shell, string words, string picture, bool coins)
        {
            var layer = Reward.Layer;
            if (layer == null || layer.panel == null) return;
            var box = new VisualElement { name = "first-sale", pickingMode = PickingMode.Ignore };
            box.style.position = Position.Absolute;
            box.style.left = box.style.right = box.style.top = box.style.bottom = 0;
            box.style.alignItems = Align.Center;
            box.style.justifyContent = Justify.Center;
            var pip = Kit.Pic(picture, Theme.T.Hero);
            box.Add(pip);
            var ribbon = StageKit.Ribbon(words, Layout.Compact ? 34 : 56);
            ribbon.style.marginTop = -Theme.T.Hero * 0.12f;
            box.Add(ribbon);
            layer.Add(Reward.Through(box));   // the game goes on under it
            Tween.PopIn(pip, 0.35f);
            Tween.PopIn(ribbon, 0.35f, 0.15f);
            Sfx.Fanfare();
            Kit.Haptic(HapticKind.Stamp);
            Reward.Confetti(70, 2f);
            if (coins) box.schedule.Execute(() => Reward.Fly("icons/cash", pip, shell.CashTarget, 10, 30)).StartingIn(500);
            box.schedule.Execute(() => Tween.To(0.3f, k => box.style.opacity = 1 - k, Tween.Linear, box.RemoveFromHierarchy, 0, box)).StartingIn(2100);
        }
    }
}
