using System;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;

namespace DeviceForge.Client
{
    /// <summary>
    /// What the turntable does by itself since 0.3.0 (docs/DEPTH.md §10): a fold sits half folded and a slider
    /// stands open while it is being shown off, and both close or flatten when the phone faces you, powers on or
    /// goes into x-ray. Smooth Glass screens swipe between two pages, Living Glass falls asleep to a dim clock.
    /// Also here: the day the keypad leaves, rival finishes, and the gallery of sample phones.
    /// </summary>
    public sealed partial class DevicePreview
    {
        private const float HeroFold = 70f, ThumbFold = 28f;      // degrees bent; 0 = flat
        private bool _facing;                                     // the last turn was to face the camera squarely
        private float _pose;                                      // 0 = flat and closed, 1 = shown off
        private float? _foldAsked;
        private bool _sample;

        /// <summary>Fold angle of a folding phone, 0 (flat) to 150 degrees. null lets the turntable choose.</summary>
        public float? FoldAngle { get { return _foldAsked; } set { _foldAsked = value; } }

        private float PoseTarget { get { return _powerStart >= 0 || XRay || _leaving || (_facing && !Spin) ? 0f : 1f; } }

        private void UpdatePose(float dt)
        {
            if (_live.Layout == null || !(_live.Layout.Fold || _live.Layout.Slider)) return;
            if (Spin) _facing = false;
            _pose = Mathf.MoveTowards(_pose, PoseTarget, dt / (Tween.ReduceMotion ? 0.05f : 0.7f));
            ApplyPose(false);
        }

        private void ApplyPose(bool jump)
        {
            if (jump) _pose = PoseTarget;
            float k = _pose * _pose * (3f - 2f * _pose);
            _live.SetSlide(k);
            if (!_live.Layout.Fold) return;
            float want = _foldAsked ?? HeroFold * k;
            _live.SetFold(jump || Tween.ReduceMotion ? want : Mathf.MoveTowards(_live.FoldAngle, want, Time.unscaledDeltaTime * 220f));
        }

        // ------------------------------------------------------------------ the idle screen

        private Texture2D _home, _sleep;
        private bool _asleep;
        private int _pages = 1;

        /// <summary>Panels from Sun Glass on are a little brighter than white paper.</summary>
        private static float Gain(PanelSpec p) { return p.Slab && p.Screen >= 11 ? 1.12f : 1f; }

        /// <summary>The keypad's backlight; dimmer beside a colour screen, so the printed legends stay readable.</summary>
        private static Color KeyLight(PanelSpec p, Color company) { return DeviceScreen.Backlight(p.Screen, company) * (p.Screen >= 4 ? 0.4f : 1f); }

        private void ShowHome()
        {
            _pages = _panel.Slab && _panel.Screen >= 10 && !Tween.ReduceMotion ? 2 : 1;
            _home = DeviceScreen.Home(_panel, _company, _brand, _date, _pages);
            _asleep = false;
            _live.SetScreen(_home);
            _live.SetScreenPage(0, _pages);
        }

        private void UpdateIdleScreen(float now)
        {
            if (_powerStart >= 0 || _leaving) return;
            if (_home == null) { ApplyIdleScreen(); return; }      // the screen cache let go of it
            if (_pages < 2 || _screenPower < 1f) return;
            // 14 s round: home, swipe to the apps, swipe back; Living Glass then rests on its clock.
            float t = Mathf.Repeat(now, 14f);
            bool sleep = _panel.Screen >= 12 && t >= 10f;
            if (sleep != _asleep)
            {
                _asleep = sleep;
                if (sleep) _sleep = DeviceScreen.AlwaysOn(_panel, _company, _date);
                _live.SetScreen(sleep ? _sleep : _home);
                _live.SetScreenPage(0, sleep ? 1 : _pages);
            }
            if (sleep)
            {
                if (_sleep == null) _asleep = false;
                _live.SetScreenPower(Mathf.Clamp01((t - 10f) / 0.4f) * Mathf.Clamp01((14f - t) / 0.3f), 0);
                return;
            }
            float page = Swipe((t - 4f) / 0.45f) - Swipe((t - 7f) / 0.45f);
            _live.SetScreenPage(page, _pages);
            if (_panel.Screen >= 12) _live.SetScreenPower(Mathf.Clamp01(t / 0.3f), 0);
        }

        /// <summary>A flick: fast at first, then settling.</summary>
        private static float Swipe(float k) { k = 1f - Mathf.Clamp01(k); return 1f - k * k * k; }

        // ------------------------------------------------------------------ the day the keypad leaves

        private bool _leaving;
        private float _leaveStart;
        private const float LeaveSeconds = 1.2f;
        private Design _leaveTo;
        private Color _leaveShell;
        private Action _leaveDone;

        /// <summary>
        /// Plays the move from a keypad or slider phone to a touch phone (DEPTH §5.1): the keys sink into the body
        /// and a sheet of glass runs down over the face. 1.2 s; at once under reduce motion. The touch phone is on
        /// the turntable, facing you, when done runs. Calling ShowDesign meanwhile ends the move early.
        /// </summary>
        public void KeypadLeaves(Design from, Design to, Color shell, Action done = null)
        {
            if (_live == null || from == null || to == null) { done?.Invoke(); return; }
            if (_powerStart >= 0) FinishPower();
            if (_leaving) EndLeave(false);
            if (Tween.ReduceMotion || from.Input >= DeviceSpec.Touch || to.Input < DeviceSpec.Touch) { ShowDesign(to, shell); done?.Invoke(); return; }
            ShowDesign(from, shell);
            FaceFront(0.3f);
            XRay = false;
            _leaveTo = to; _leaveShell = shell; _leaveDone = done;
            _live.SetSlide(0);
            _pose = 0;
            _live.BeginLeave(DeviceSpec.From(to));
            _camDistTarget = Mathf.Max(_camDistTarget, FitDistance(((float)to.H + 7f) * DeviceRig.S, (float)to.W * DeviceRig.S));
            _leaving = true;
            _leaveStart = Time.unscaledTime;
        }

        /// <summary>True while the keypad-leaves move plays.</summary>
        public bool Leaving { get { return _leaving; } }

        private void UpdateLeave(float now)
        {
            if (!_leaving) return;
            float k = (now - _leaveStart) / LeaveSeconds;
            _live.SetLeave(k);
            _live.SetScreenPower(1f - Mathf.Clamp01((k - 0.25f) / 0.15f), 0);
            _live.SetBacklight(KeyLight(_panel, _company), BacklightLevel * (1f - Mathf.Clamp01(k / 0.25f)));
            if (k >= 1f) EndLeave(true);
        }

        private void EndLeave(bool show)
        {
            _leaving = false;
            _sig = 0;                                              // the rig was bent out of shape: build again
            float dist = _camDist;
            var to = _leaveTo; var done = _leaveDone;
            _leaveTo = null; _leaveDone = null;
            if (show && to != null) { ShowDesign(to, _leaveShell); _camDist = dist; }
            done?.Invoke();
        }

        // ------------------------------------------------------------------ rivals and makers

        /// <summary>House finishes of the rivals that have one: Corvane midnight blue, Zhurav bright green, Vantine folds in brass.</summary>
        private static Color RivalShell(Design d, Color shell)
        {
            if (d == null || d.Owner < 0 || d.Owner >= Defs.Rivals.Length) return shell;
            string name = Defs.Rivals[d.Owner].Name ?? "";
            if (name.StartsWith("Corvane")) return new Color(0.07f, 0.13f, 0.33f);
            if (name.StartsWith("Zhurav")) return new Color(0.24f, 0.80f, 0.32f);
            if (name.StartsWith("Vantine") && d.Input == DeviceSpec.Fold) return new Color(0.80f, 0.62f, 0.30f);
            return shell;
        }

        private static Texture2D Portrait(int person)
        {
            var p = Session.G != null ? Session.G.PersonById(person) : null;
            return p == null || string.IsNullOrEmpty(p.Face) ? null : Art.Tex(p.Face);
        }

        // ------------------------------------------------------------------ gallery (checks by eye)

        /// <summary>
        /// Shows sample i of <see cref="DeviceGallery"/> in its own pose, standing still, without a game. For the smoke
        /// runner and the integrator's check; the next ShowDesign returns to normal.
        /// </summary>
        public void ShowSample(int i)
        {
            if (_live == null) return;
            var g = DeviceGallery.All[Mathf.Clamp(i, 0, DeviceGallery.All.Length - 1)];
            if (_powerStart >= 0) FinishPower();
            _sample = true;
            _explicitCompany = true; _tierOverride = false;
            _brand = "Solderline";
            Spin = false;
            _faceStart = -1;
            _facing = !g.Open;
            _yaw = g.Yaw;
            XRay = g.XRay;
            _foldAsked = g.Fold >= 0 ? g.Fold : (float?)null;
            ShowSpec(g.Spec, g.Shell, g.Company, () => DeviceGallery.Board(g.Spec));
            ApplyPose(true);
            _camDist = _camDistTarget;
        }
    }
}
