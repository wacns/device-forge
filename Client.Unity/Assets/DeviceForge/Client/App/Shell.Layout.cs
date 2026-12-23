using System;
using System.Collections.Generic;
using DeviceForge.Client.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.App
{
    /// <summary>What the shell does when the space changes while something is open: another window size, a notch that changes sides, the phone's keyboard.</summary>
    public sealed partial class Shell
    {
        // ---------------------------------------------------------------- open sheets

        private readonly Dictionary<VisualElement, Action> _resize = new Dictionary<VisualElement, Action>();
        private readonly Dictionary<VisualElement, float> _wanted = new Dictionary<VisualElement, float>();   // cards: the width asked for

        /// <summary>
        /// For a sheet that takes sizes from Layout when it is built: rebuild runs when the screen, the safe area or the scale
        /// changes while it is open (after the panel was laid out anew). It should fill the same body again, not open a new sheet.
        /// </summary>
        public void OnResize(VisualElement card, Action rebuild) { if (card != null && rebuild != null) _resize[card] = rebuild; }

        private void ResizeSheets()
        {
            foreach (var kv in _wanted) if (_modals.Contains(kv.Key)) kv.Key.style.width = CardWidth(kv.Value);
            if (_resize.Count == 0) return;
            foreach (var card in new List<VisualElement>(_modals))
            {
                Action a;
                if (!_resize.TryGetValue(card, out a)) continue;
                var c = card;
                World w;
                if (!_modalWorld.TryGetValue(card, out w)) w = Theme.W;
                SafeRoot.schedule.Execute(() =>
                {
                    if (!_modals.Contains(c)) return;
                    try { using (Theme.Use(w)) a(); }
                    catch (Exception e) { Debug.LogException(e); }
                });
            }
        }

        private static float CardWidth(float wanted) { return Mathf.Min(wanted, Layout.Safe.width - (Layout.Wide ? 48 : 32)); }

        /// <summary>Closes every sheet, card and set piece and forgets the toasts that waited for them: another company is about to be on screen.</summary>
        public void CloseAll()
        {
            _waiting.Clear();
            SetPieces.SetPiece.DropPending();   // shows of the company before must not open in the next one
            for (int i = 0; i < 24 && ModalOpen; i++) CloseTopModal();
            _waiting.Clear();
        }

        // ---------------------------------------------------------------- the phone's keyboard

        private float _lift;
        private static float _fakeKeys = -1;   // -softkeys 50: half the screen counts as covered while a field has the focus (to try it without a phone)

        /// <summary>
        /// In landscape a phone's keyboard, with the line it types into, covers about the lower half. While a text field has
        /// the focus the whole page moves up just as far as the field needs to stay in view, and back afterwards.
        /// </summary>
        private void FollowKeyboard()
        {
            if (_fakeKeys < 0)
            {
                float v;
                _fakeKeys = float.TryParse(GameApp.Arg("-softkeys") ?? "", System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) ? v : 0;
            }
            float want = 0;
            float covered = _fakeKeys > 0 ? Layout.Canvas.y * _fakeKeys / 100f : KeyboardHeight();
            if (covered > 0)
            {
                var f = Root.panel != null && Root.panel.focusController != null ? Root.panel.focusController.focusedElement as VisualElement : null;
                while (f != null && !(f is TextField)) f = f.hierarchy.parent;
                if (f != null)
                {
                    float bottom = f.worldBound.yMax + _lift, top = f.worldBound.yMin + _lift;
                    want = Mathf.Clamp(bottom + 10 - (Layout.Canvas.y - covered), 0, Mathf.Max(0, top - 6));
                }
            }
            if (Mathf.Abs(want - _lift) < 0.5f) return;
            _lift = want;
            Root.style.translate = new Translate(0, -want);
        }

        private static float KeyboardHeight()
        {
            if (!TouchScreenKeyboard.isSupported || !TouchScreenKeyboard.visible) return 0;
            float h = TouchScreenKeyboard.area.height / Layout.Scale;
            if (h < 40) h = Layout.Canvas.y * 0.5f;                           // Android does not say
            return Mathf.Min(h + 44, Layout.Canvas.y * 0.75f);                // plus the line above the keys where the text appears
        }
    }
}
