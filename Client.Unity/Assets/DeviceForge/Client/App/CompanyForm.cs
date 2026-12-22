using System.Collections.Generic;
using DeviceForge.Client.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.App
{
    /// <summary>
    /// A company's name and colour: a garage with the name on its sign, and twelve swatches that paint its door. Used for a
    /// new company and for renaming the running one. Extra rows go into <see cref="Side"/>, under the swatches.
    /// </summary>
    public sealed class CompanyForm : VisualElement
    {
        public const string Fallback = "Pip & Co.";
        private static readonly string[] Names =
        {
            "Tin Robin", "Blue Fuse", "Paper Moth", "Moss & Volt", "Little Relay", "Warm Circuit", "Pocket Owl", "Tiny Thunder", "Marble Antenna",
            "Sunday Signal", "Fern & Wire", "Copper Kite", "Plum Static", "Hello Hedgehog", "Quiet Comet", "Button Moon",
        };

        private readonly TextField _field;
        private readonly Label _sign;
        private readonly VisualElement _door;
        private readonly List<VisualElement> _slats = new List<VisualElement>();
        private readonly List<VisualElement> _dots = new List<VisualElement>();

        public int Color { get; private set; }
        public string CompanyName { get { return string.IsNullOrWhiteSpace(_field.value) ? Fallback : _field.value.Trim(); } }
        /// <summary>The column with the name and the swatches.</summary>
        public readonly VisualElement Side;

        public static string RandomName() { return Names[Random.Range(0, Names.Length)]; }

        public CompanyForm(string name, int color)
        {
            var t = Theme.T;
            bool compact = Layout.Compact;
            this.name = "company-form";
            style.flexDirection = FlexDirection.Row;
            style.alignItems = Align.FlexStart;

            // the garage
            float w = compact ? Mathf.Min(300, Layout.Safe.width * 0.38f) : 320, h = compact ? 216 : 270;
            var house = new VisualElement();
            house.pickingMode = PickingMode.Ignore;
            house.style.width = w; house.style.height = h;
            house.style.flexShrink = 0;
            house.style.marginRight = t.Pad + 4;
            house.style.alignItems = Align.Center;
            house.style.justifyContent = Justify.FlexEnd;
            house.style.paddingTop = 10; house.style.paddingLeft = house.style.paddingRight = 18;
            house.style.overflow = Overflow.Hidden;
            Kit.Radius(house, 18);
            Kit.PaintGradient(house, Theme.Hex(0xB9745A), Theme.Hex(0x7A4640));
            var board = new VisualElement();
            board.style.alignSelf = Align.Stretch;
            board.style.height = 44;
            board.style.flexDirection = FlexDirection.Row;
            board.style.alignItems = Align.Center;
            board.style.justifyContent = Justify.Center;
            board.style.backgroundColor = Theme.Well;
            board.style.paddingLeft = board.style.paddingRight = 10;
            Kit.Radius(board, 10);
            _sign = Kit.Display("", Theme.FsBig, Theme.Text, true);
            _sign.style.whiteSpace = WhiteSpace.NoWrap;
            _sign.style.overflow = Overflow.Hidden;
            _sign.style.textOverflow = TextOverflow.Ellipsis;
            _sign.style.flexShrink = 1;
            _sign.AddToClassList("df-ellipsis");
            board.Add(_sign);
            house.Add(board);
            _door = new VisualElement();
            _door.style.alignSelf = Align.Stretch;
            _door.style.flexGrow = 1;
            _door.style.marginTop = 10;
            _door.style.paddingTop = 6;
            _door.style.borderTopLeftRadius = _door.style.borderTopRightRadius = 14;
            _door.style.overflow = Overflow.Hidden;
            for (int i = 0; i < 4; i++)
            {
                var s = new VisualElement();
                s.style.flexGrow = 1;
                s.style.borderBottomWidth = 4;
                s.style.marginLeft = s.style.marginRight = 8;
                s.style.marginBottom = 4;
                Kit.Radius(s, 5);
                _slats.Add(s);
                _door.Add(s);
            }
            var pip = Kit.Pic("people/pip_wave", compact ? 84 : 110);
            pip.style.position = Position.Absolute;
            pip.style.right = 10; pip.style.bottom = -2;
            house.Add(_door);
            house.Add(pip);
            Add(house);

            // name and colour
            Side = new VisualElement();
            Side.style.flexGrow = 1; Side.style.flexShrink = 1; Side.style.flexBasis = 0; Side.style.minWidth = 0;
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            _field = new TextField { value = name, maxLength = 20 };
            _field.name = "company-name";
            _field.AddToClassList("df-field");
            _field.style.marginLeft = _field.style.marginRight = 0;
            _field.style.flexGrow = 1; _field.style.flexShrink = 1;
            Fonts.ApplyBody(_field);
            _field.RegisterValueChangedCallback(_ => _sign.text = CompanyName);
            row.Add(_field);
            var dice = Kit.IconButton(IconKind.Dice, () => _field.value = RandomName(), () => "Another name", Theme.Text);
            dice.name = "name-dice";
            dice.style.marginLeft = 4;
            row.Add(dice);
            Side.Add(row);

            var sw = new VisualElement();
            sw.style.flexDirection = FlexDirection.Row;
            sw.style.flexWrap = Wrap.Wrap;
            sw.style.marginTop = 8; sw.style.marginBottom = 4;
            sw.style.width = 6 * 50 + 4;   // two even rows of six
            for (int i = 0; i < Theme.CompanyHex.Length; i++)
            {
                int idx = i;
                var cell = new VisualElement();
                cell.name = "swatch-" + i;
                cell.style.width = 46; cell.style.height = 46;
                cell.style.marginRight = 4; cell.style.marginBottom = 4;
                cell.style.alignItems = Align.Center; cell.style.justifyContent = Justify.Center;
                var dot = Kit.Dot(Theme.Company(i), 40);
                dot.pickingMode = PickingMode.Ignore;
                cell.Add(dot);
                _dots.Add(dot);
                Kit.Click(cell, () => { Paint(idx); if (!Tween.ReduceMotion) Tween.Pulse(_door, 0.03f, 0.25f); });
                sw.Add(cell);
            }
            Side.Add(sw);
            Add(Side);
            _sign.text = CompanyName;
            Paint(Mathf.Clamp(color, 0, Theme.CompanyHex.Length - 1));
        }

        private void Paint(int color)
        {
            Color = color;
            var c = Theme.Company(color);
            _door.style.backgroundColor = UnityEngine.Color.Lerp(c, UnityEngine.Color.black, 0.45f);
            foreach (var s in _slats)
            {
                s.style.backgroundColor = UnityEngine.Color.Lerp(c, UnityEngine.Color.black, 0.1f);
                s.style.borderBottomColor = UnityEngine.Color.Lerp(c, UnityEngine.Color.black, 0.32f);
            }
            for (int i = 0; i < _dots.Count; i++) Kit.Border(_dots[i], i == color ? Theme.Text : UnityEngine.Color.clear, 4);
        }
    }
}
