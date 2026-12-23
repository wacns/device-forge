using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.Lab;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// What happens to the people and in the shops (docs/DEPTH.md 1 and 6): who is tired, who learned something, who knocks,
    /// what shops will ask for, which phone they stop selling, and a new rival. Small news is a line with a face that leads to
    /// the right place; a talent, the first tired head, a dropped phone and a new rival are cards. A card that had to wait
    /// looks again whether it is still true.
    /// </summary>
    public static class HomeNews
    {
        [AppInit]
        private static void Init(Shell shell)
        {
            if (Flows.OpenPerson == null) Flows.OpenPerson = PersonCard.Open;
            if (Flows.OpenTalent == null) Flows.OpenTalent = TeamTalent.Open;
            if (Flows.OpenRest == null) Flows.OpenRest = TeamRest.Open;

            Flows.Handlers[EventKind.PersonTired] = (sh, e) =>
            {
                var p = Who(e.Id);
                if (p == null) return;
                if (Session.G.RestQuestion != null) { Flows.WhenClear(sh, () => { if (Session.G != null && Session.G.RestQuestion != null) LabLinks.Rest(sh); }); return; }
                Say(sh, Game.FirstName(p) + " is tired", Theme.Warn, Desk.FaceOf(p) + "_tired", () => LabLinks.Person(sh, p.Id));
            };
            Flows.Handlers[EventKind.TalentDue] = (sh, e) =>
            {
                int id = e.Id;
                Flows.WhenClear(sh, () => { if (Session.G != null && Session.G.TalentChoices(id).Length > 0) LabLinks.Talent(sh, id); });
            };
            Flows.Handlers[EventKind.PersonLevelUp] = (sh, e) =>
            {
                var p = Who(e.Id);
                if (p == null || sh.Current == ScreenId.Home && !sh.ModalOpen) return;   // the Lab says it over the desk
                Say(sh, e.Text, Theme.Lime, Desk.FaceOf(p) + "_happy", () => LabLinks.Person(sh, p.Id));
            };
            Flows.Handlers[EventKind.DoorKnock] = (sh, e) =>
            {
                var p = Who(e.Id);
                Say(sh, e.Text, Theme.Amber, p != null ? p.Face : "icons/nav_company", () => LabLinks.Door(sh));
            };
            Flows.Handlers[EventKind.PersonLeft] = (sh, e) =>
            {
                var p = Who(e.Id);
                Say(sh, string.IsNullOrEmpty(e.Text) ? "Somebody said goodbye" : Words.Short(e.Text), Theme.TextDim, p != null ? p.Face : "people/seat_empty", () => LabLinks.Team(sh));
            };
            Flows.Handlers[EventKind.MustHaveSoon] = (sh, e) => Expect(sh, e.Id);
            Flows.Handlers[EventKind.RivalEnters] = (sh, e) =>
            {
                int rival = e.Rival;
                Flows.WhenClear(sh, () => { if (Session.G != null && rival >= 0 && rival < Defs.Rivals.Length) Arrival(sh, rival); });
            };
            Flows.Handlers[EventKind.PhoneDropped] = (sh, e) =>
            {
                int id = e.ProductId;
                if (e.Id <= 0) { Say(sh, Words.Short(e.Text), Theme.Warn, "icons/state_soldout", () => OpenProduct(sh, id)); return; }
                Flows.WhenClear(sh, () => { if (Session.G != null && Session.G.DropWeek(id) >= 0) Dropped(sh, id); });
            };
        }

        private static Person Who(int id) { return Session.G != null ? Session.G.PersonById(id) : null; }

        private static void Say(Shell sh, string words, Color color, string picture, Action open)
        {
            if (!Art.Has(picture) && picture != null && picture.LastIndexOf('_') > 0) picture = picture.Substring(0, picture.LastIndexOf('_'));
            sh.Toast(words, color, picture, open);
        }

        private static void OpenProduct(Shell sh, int id)
        {
            Session.SelectedProductId = id;
            if (Flows.OpenProduct != null) Flows.OpenProduct(sh, id); else sh.Show(ScreenId.Products);
        }

        // ---------------------------------------------------------------- what shops will ask for

        /// <summary>A year ahead: one line with the picture of the thing. Tapped, it opens the line that brings it.</summary>
        private static void Expect(Shell sh, int index)
        {
            if (index < 0 || index >= Rating.MustHaves.Length) return;
            var m = Rating.MustHaves[index];
            string picture = "icons/nav_market";
            if (m.Extra >= 0) { var x = Lines.Extra(m.Extra); if (x != null) picture = x.Picture; }
            else if (m.Line.HasValue) { var gen = Lines.Gen(m.Line.Value, Mathf.Max(1, m.Gen)); picture = gen != null ? gen.Picture : Lines.Line(m.Line.Value).Icon; }
            sh.Toast(m.Year + ": shops want " + m.Name.ToLowerInvariant(), Theme.Warn, picture, () => { if (m.Line.HasValue) LabLinks.Line(sh, m.Line.Value); else LabLinks.Extras(sh); });
        }

        // ---------------------------------------------------------------- the big ones

        private static void Dropped(Shell shell, int productId)
        {
            var g = Session.G;
            var p = g.ProductById(productId);
            if (p == null) return;
            int left = Math.Max(0, g.DropWeek(productId) - g.S.Week);
            Show(shell, "Shops give up", "scenes/ev_dropped", "Nobody asks for the " + p.Name + " any more.", (right, close) =>
            {
                float s = Layout.Compact ? 110 : 170;
                right.Add(ProductThumb.Make(p.Design, s, s));
                var time = new Kit.StatPill("icons/stat_time", HomeCards.Weeks(left), null, true, -1, Theme.FsBig);
                time.SetColor(Theme.Red);
                right.Add(time);
                Buttons(right, "Next phone", "icons/nav_bench", () => { close(); SuccessorFlow.Start(productId); }, close);
            });
            Sfx.Whoosh();
        }

        private static readonly string[] Bosses = { "kobbel", "vantine", "echoline", "corvane", "zhurav" };

        private static void Arrival(Shell shell, int rival)
        {
            var def = Defs.Rivals[rival];
            string who = Bosses[Mathf.Clamp(rival, 0, Bosses.Length - 1)];
            string scene = Defs.Chapters[Mathf.Clamp(Session.G.Chapter - 1, 0, Defs.Chapters.Length - 1)].Picture;
            Show(shell, "A new rival: " + def.Name, scene, "\u201C" + def.Personality + ".\u201D", (right, close) =>
            {
                var face = Kit.Portrait("people/boss_" + who, Layout.Compact ? 128 : 200, Theme.Amber, "people/emblem_" + who);
                right.Add(face);
                Tween.PopIn(face, 0.4f);
                var phone = Kit.Pic("parts/phone_" + who, Layout.Compact ? 64 : 96);
                phone.style.marginTop = 6;
                right.Add(phone);
                Buttons(right, "Market", "icons/nav_market", () => { close(); shell.Show(ScreenId.Market); }, close);
            });
            Sfx.Fanfare();
        }

        /// <summary>Opens a page as a sheet; more fills the column beside the scene and gets the action that closes it.</summary>
        private static void Show(Shell shell, string title, string scene, string line, Action<VisualElement, Action> more)
        {
            VisualElement card = null;
            var body = new VisualElement();
            Action fill = () =>
            {
                body.Clear();
                VisualElement right;
                body.Add(Page(scene, line, out right));
                more(right, () => shell.CloseModal(card));
            };
            using (Theme.Use(World.Deals))
            {
                fill();
                card = shell.OpenSheet(title, body, 860);
            }
            shell.OnResize(card, fill);
        }

        /// <summary>A scene with one line on it, and a column beside it for the rest.</summary>
        private static VisualElement Page(string scene, string line, out VisualElement right)
        {
            var two = Kit.Row(0, Align.Stretch);
            two.name = "news-card";
            float room = Layout.Safe.height - Theme.T.SheetHeader - 2 * Theme.T.Pad;
            var art = Kit.SceneHeader(scene, line, Layout.Compact ? Mathf.Clamp(room, 200, 320) : 340);
            art.style.flexGrow = 1.3f; art.style.flexShrink = 1; art.style.flexBasis = 0; art.style.minWidth = 0;
            ((Label)art.Q("strip")[0]).style.whiteSpace = WhiteSpace.Normal;
            two.Add(art);
            right = new VisualElement();
            right.style.flexGrow = 1; right.style.flexShrink = 1; right.style.flexBasis = 0; right.style.minWidth = 0;
            right.style.marginLeft = Theme.T.Gap;
            right.style.alignItems = Align.Center; right.style.justifyContent = Justify.Center;
            two.Add(right);
            return two;
        }

        private static void Buttons(VisualElement host, string go, string picture, Action onGo, Action onOk)
        {
            var row = Kit.Row(0);
            row.style.marginTop = Theme.T.Gap; row.style.flexWrap = Wrap.Wrap; row.style.justifyContent = Justify.Center;
            var a = Kit.ActionButton(go, picture, onGo, Kit.BtnKind.Primary);
            a.name = "news-go";
            var b = Kit.Button("OK", onOk);
            b.name = "news-ok";
            b.style.marginLeft = 8;
            row.Add(a); row.Add(b);
            host.Add(row);
        }
    }
}
