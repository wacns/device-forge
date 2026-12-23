using System;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.SetPieces
{
    /// <summary>
    /// Moving day (docs/VISUAL.md §3.10; about 5 s, short 2 s): the van with Pip on its roof shakes off, a white flash, and
    /// the new room fills the screen with its name and what is new as pictures with a number.
    /// </summary>
    public static class TierUp
    {
        /// <summary>
        /// Plays the move from one facility tier to another (call after G.UpgradeFacility). done runs when
        /// the piece closes, or at once when set pieces are off (smoke runs), in which case a toast shows.
        /// </summary>
        public static void Play(Shell shell, int fromTier, int toTier, Action done)
        {
            var g = Session.G;
            if (g == null || toTier < 1 || toTier > Defs.Facilities.Length) { done?.Invoke(); return; }
            var from = Defs.Facilities[Mathf.Clamp(fromTier, 1, Defs.Facilities.Length) - 1];
            var to = Defs.Facilities[toTier - 1];
            if (SetPiece.Run(shell, stage => Build(stage, from, to, done))) return;
            shell.Toast("Welcome to the " + to.Name + "!", Theme.Lime, ArtKeys.Facility(to.Tier));
            done?.Invoke();
        }

        private static void Build(SetPieceStage stage, FacilityDef from, FacilityDef to, Action done)
        {
            bool relay = stage.Relaying;
            stage.BeginPhase("tierup", 3);
            stage.OnClosed = () => { Art.Release("scenes/ev_moving"); done?.Invoke(); };
            stage.Relayout = () => Build(stage, from, to, done);
            stage.OnAdvance = stage.Close;
            var safe = stage.Safe;
            bool compact = stage.Compact || stage.H < 560;

            var room = new SceneArt(stage, ArtKeys.Room(to.Tier), 1280, 576);
            stage.Back.Add(room);
            stage.Back.Add(StageKit.Shade(false, stage.Screen.y * 0.62f, 0.85f));
            var van = new SceneArt(stage, "scenes/ev_moving", 640, 360, 0.5f, 0.05f);   // the top survives the crop: Pip stands there
            stage.Back.Add(van);
            var white = SetPiece.Fill();
            white.style.backgroundColor = Theme.Hex(0xFFF8EC);
            white.style.opacity = 0;
            stage.Back.Add(white);

            var movingBox = SetPiece.Centered(StageKit.Ribbon("Moving day!", compact ? 32 : 60, -3), stage.H * 0.76f);
            safe.Add(movingBox);

            // the room's name and what is new, along the bottom
            var foot = new VisualElement { pickingMode = PickingMode.Ignore };
            foot.style.position = Position.Absolute;
            foot.style.left = foot.style.right = foot.style.bottom = 0;
            foot.style.alignItems = Align.Center;
            var name = Kit.Display(to.Name, compact ? Theme.FsHuge : Theme.FsGiant, Theme.Text, true);
            name.style.unityTextAlign = TextAnchor.MiddleCenter;
            foot.Add(name);
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.Center;
            row.style.marginTop = compact ? 4 : 16;
            foot.Add(row);
            float pic = compact ? 56 : 96;
            Action<string, string, string, Color?> add = (key, value, tip, tile) =>
            {
                var c = StageKit.Panel(compact ? 6 : 14);
                c.style.alignItems = Align.Center;
                c.style.marginLeft = c.style.marginRight = compact ? 4 : 8;
                c.style.minWidth = compact ? 84 : 140;
                c.Add(tile.HasValue ? Kit.PicTile(key, pic, tile) : (VisualElement)Kit.Pic(key, pic));
                var v = Kit.Display(value, Theme.FsBig, Theme.Text, true);
                v.style.whiteSpace = WhiteSpace.NoWrap;
                c.Add(v);
                Kit.Tip(c, () => tip);
                row.Add(c);
            };
            add("icons/nav_company", to.People.ToString(), "Desks for " + to.People + " people beside you. It was " + from.People + ".", null);
            if (to.Projects != from.Projects) add("icons/job_big", to.Projects.ToString(), to.Projects + " breakthroughs at the same time. It was " + from.Projects + ".", null);
            if (to.Phones != from.Phones) add("icons/job_phone", to.Phones.ToString(), to.Phones + " phones being built at the same time. It was " + from.Phones + ".", null);
            if (to.PointsX > from.PointsX) add("icons/rp", "+" + Math.Round((to.PointsX - 1) * 100) + "%", "Everybody's ideas give " + Math.Round((to.PointsX - 1) * 100) + "% more points than in a garage. It was " + Math.Round((from.PointsX - 1) * 100) + "%.", null);
            add(ArtKeys.LabLevel(2 * to.Tier + 2), "Lab " + (2 * to.Tier + 2), "The lab can grow to level " + (2 * to.Tier + 2) + ". It was " + (2 * from.Tier + 2) + ".", null);
            for (int i = 0; i < Defs.Venues.Length; i++)
            {
                var v = Defs.Venues[i];
                if (v.MinFacility == to.Tier) add(ArtKeys.Venue(i), "New show", v.Name + " launches: +" + (v.P * 100).ToString("0") + "% of buyers hear of a new phone every week for 4 weeks, for " + Game.Money(v.Cost) + ".", null);
            }
            add("icons/cash", Game.Money(to.WeeklyCost), "Upkeep " + Game.Money(to.WeeklyCost) + " a week. It was " + Game.Money(from.WeeklyCost) + ".", null);
            var go = Kit.ActionButton("Move in", "icons/nav_home", () => stage.Close(), Kit.BtnKind.Primary);
            go.name = "tierup-done";
            go.style.marginTop = compact ? 8 : 20;
            go.style.minWidth = 180;
            foot.Add(go);
            safe.Add(foot);
            var hint = stage.SkipControl();

            bool ended = false;
            Action end = () =>
            {
                if (ended) return;
                ended = true;
                Tween.Cancel(van); Tween.Cancel(white);
                van.style.display = movingBox.style.display = DisplayStyle.None;
                white.style.opacity = 0;
                foot.style.display = DisplayStyle.Flex;
                foot.style.opacity = 1;
                foreach (var c in row.Children()) { Tween.Cancel(c); c.style.opacity = 1; c.style.scale = new Scale(Vector3.one); }
                hint.style.display = DisplayStyle.None;
                stage.Done();
            };
            stage.OnSkip = end;
            foot.style.display = DisplayStyle.None;
            if (relay) { end(); return; }

            Action arrive = () =>
            {
                van.style.display = movingBox.style.display = DisplayStyle.None;
                foot.style.display = DisplayStyle.Flex;
                Tween.PopIn(name, 0.4f);
                int i = 0;
                foreach (var c in row.Children()) Tween.PopIn(c, 0.3f, 0.35f + 0.15f * i++);
                Tween.PopIn(go, 0.3f, 0.4f + 0.15f * i);
                Reward.Confetti(60, 1.8f);
                Sfx.Fanfare();
            };
            if (stage.Reduced) { SetPiece.Fade(stage.Root, 0, 1, 1f); stage.At(1.4f, () => { arrive(); end(); }); return; }
            float t = stage.Short ? 0.6f : 1.9f;
            Sfx.Whoosh();
            Tween.PopIn(movingBox, 0.35f);
            if (!stage.Short)
                Tween.To(t, k => van.style.translate = new Translate(3 * Mathf.Sin(k * 60), 2 * Mathf.Abs(Mathf.Sin(k * 34))), Tween.Linear, null, 0, van);
            stage.At(t, () => Tween.To(0.22f, k => white.style.opacity = k, Tween.OutCubic, stage.Guard(() =>
            {
                arrive();
                Tween.To(0.5f, k => white.style.opacity = 1 - k, Tween.OutCubic, null, 0, white);
            }), 0, white));
            stage.At(t + 1.6f, end);
        }
    }
}
