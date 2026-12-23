using System;
using System.Collections.Generic;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.App
{
    /// <summary>The shell's side of the research points: the tile in the top bar, what flies in and out of it, and where a tap on it leads.</summary>
    public sealed partial class Shell
    {
        private PointsTile _points;
        private bool _newWeek;

        /// <summary>The points tile (null for a moment while the frame is rebuilt).</summary>
        public VisualElement RpTile { get { return _points; } }

        private VisualElement PointsBox()
        {
            _points = new PointsTile(GoGoal);
            RpTarget = _points.Drop;
            return _points;
        }

        /// <summary>True when drops may fly from the desks this week: the Lab is in view, the clock does not race, motion is on.</summary>
        public bool DropsFly { get { return Current == ScreenId.Home && !ModalOpen && Session.Speed != 4 && !Tween.ReduceMotion; } }

        private List<RpDrop> _drops = new List<RpDrop>();

        /// <summary>This week's points, one entry a head. Empty when they were already taken.</summary>
        public List<RpDrop> TakeDrops() { var d = _drops; _drops = new List<RpDrop>(); return d; }

        private void SyncPoints()
        {
            if (_points == null || G == null) return;
            _points.Sync(G, _newWeek && DropsFly ? 0.22f + Reward.FlySeconds : 0, _newWeek);
            _newWeek = false;
        }

        /// <summary>
        /// The price of something just bought flies out of the tile into `to`. Call it right after the purchase; the number in
        /// the tile rolls down by itself on Session.Changed().
        /// </summary>
        public void SpendRp(VisualElement to, double points)
        {
            if (to == null || to.panel == null || points <= 0) return;
            Reward.Fly("icons/rp", RpTarget, to, Mathf.Clamp(2 + Mathf.RoundToInt((float)Math.Log10(points) * 2), 3, 9));
        }

        /// <summary>A tap on the points: the drawer that sells the next goal (the pinned one, else the cheapest).</summary>
        public void GoGoal()
        {
            var g = G;
            if (g == null) return;
            var goal = g.NextGoal();
            if (Current != ScreenId.Research) Show(ScreenId.Research);
            if (goal == null || Flows.IsQuiet) return;   // in the lesson the step says what to tap next
            if (goal.Extra >= 0) { if (Flows.OpenExtras != null) Flows.OpenExtras(this); }
            else if (Flows.OpenLine != null) Flows.OpenLine(this, goal.Line);
        }
    }
}
