using System.Collections;
using System.Collections.Generic;
using DeviceForge.Client.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client
{
    /// <summary>Test finger, every + and − and every switch on the screen: a touch must change the value once, and the right way.</summary>
    public sealed partial class TouchDriver
    {
        /// <summary>Only what the top sheet holds; without a sheet, the whole screen.</summary>
        private List<T> OnTop<T>() where T : VisualElement
        {
            var all = new List<T>();
            var root = GameApp.I.Shell.ModalOpen ? GameApp.I.Shell.TopModal : GameApp.I.Shell.Root;
            root.Query<T>().ForEach(e => { if (Laid(e) && e.enabledInHierarchy) all.Add(e); });
            return all;
        }

        /// <summary>Brings it into view (by code: this is about the control, the swipes have their own test). False: covered or off.</summary>
        private IEnumerator Bring(VisualElement e)
        {
            _ok = false;
            var list = ScrollOf(e.hierarchy.parent);
            if (list != null) { list.ScrollTo(e); yield return Wait(0.35f); }
            if (e.panel == null) yield break;
            var r = Visible(e);
            _ok = r.width > 6 && r.height > 6 && Same(e, Panel.Pick(r.center));
        }

        private IEnumerator Steppers()
        {
            int done = 0, off = 0;
            foreach (var s in OnTop<Kit.Stepper>())
            {
                string name = LayoutAudit.Path(s);
                foreach (string sign in new[] { "+", "\u2212" })
                {
                    if (s.panel == null) break;   // the screen was built again: its new steppers come in the next call
                    VisualElement b = null;
                    foreach (var c in s.Children()) { var l = c.Q<Label>(); if (l != null && l.text == sign) b = c; }
                    if (b == null) continue;
                    yield return Bring(b);
                    if (!_ok) { off++; continue; }
                    float was = s.Value;
                    bool end = sign == "+" ? was >= s.Max - 1e-4f : was <= s.Min + 1e-4f;
                    yield return Tap(Visible(b).center);
                    yield return Wait(0.15f);
                    if (s.panel == null) break;
                    float d = s.Value - was;
                    bool right = end ? Mathf.Abs(d) < 1e-4f : sign == "+" ? d > 0 : d < 0;
                    Check(right, "stepper " + name + " " + sign + ": " + was + " to " + s.Value);
                    done++;
                }
            }
            Log("steppers: " + done + " touched, " + off + " covered");
        }

        private IEnumerator Switches()
        {
            int done = 0, off = 0;
            foreach (var s in OnTop<Kit.Switch>())
            {
                string name = LayoutAudit.Path(s);
                // once on the switch itself and once on its row: each must turn it exactly once
                for (int i = 0; i < 2 && s.panel != null; i++)
                {
                    VisualElement at = i == 1 && s.parent != null && s.parent.ClassListContains("df-row") ? s.parent : s;
                    yield return Bring(at);
                    if (!_ok) { off++; continue; }
                    bool was = s.Value;
                    var r = Visible(at);
                    yield return Tap(at == s ? r.center : new Vector2(r.xMin + r.width * 0.25f, r.center.y));
                    yield return Wait(0.3f);
                    if (s.panel == null) break;
                    Check(s.Value != was, "switch " + name + (i == 1 ? " (its row)" : "") + ": " + was + " to " + s.Value);
                    done++;
                }
            }
            Log("switches: " + done + " touched, " + off + " covered");
        }
    }
}
