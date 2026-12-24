using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using DeviceForge.Client.App;
using DeviceForge.Client.SetPieces;
using DeviceForge.Client.Tutorial;
using DeviceForge.Client.UI;
using UnityEngine;
using UnityEngine.UIElements;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace DeviceForge.Client
{
    /// <summary>Test finger: the flaws found while 0.3.1 was tested, each played as a player would meet it (tools/touch/flaws.txt).</summary>
    public sealed partial class TouchDriver
    {
        /// <summary>Late in a slow week the speed goes up: the week ends, but not several at once.</summary>
        private IEnumerator SpeedUp()
        {
            yield return ClearStage(12);
            bool phone = Look("speed-cycle", false) != null;
            int tried = 0;
            for (int i = 0; i < 8 && tried < 3; i++)
            {
                Session.SetSpeed(0);
                yield return ClearStage(12);
                Session.Resumed();   // the running week starts now
                int week = Session.G.S.Week;
                Session.SetSpeed(1);
                yield return Wait(Session.SecondsPerWeek[1] * 0.9f);
                if (GameApp.I.Shell.ModalOpen) { Log("speedup: a card came up, once more"); continue; }
                tried++;
                Check(Session.G.S.Week == week, "speedup: the slow week still runs, " + (Session.G.S.Week - week) + " weeks gone");
                if (phone) { yield return PressIt("speed-cycle"); yield return PressIt("speed-cycle"); }
                else yield return PressIt("speed-3");
                Check(Session.Speed == 3 || Session.G.S.Week > week, "speedup: speed " + Session.Speed);
                yield return Wait(0.3f);
                int gone = Session.G.S.Week - week;
                Check(gone <= 1, "speedup: " + gone + " weeks within a moment of going faster");
                Session.SetSpeed(0);
            }
            Check(tried == 3, "speedup: tried " + tried + " times");
        }

        /// <summary>A skip on a slow phone (four frames a second) stops at an event: nothing of it is left for the next press of play.</summary>
        private IEnumerator SkipStop()
        {
            var acc = typeof(Session).GetField("_acc", BindingFlags.Static | BindingFlags.NonPublic);
            int stops = 0; float left = 0;
            for (int i = 0; i < 6; i++)
            {
                Session.SetSpeed(0);
                yield return ClearStage(12);
                Session.Resumed();
                Session.SetSpeed(4);
                for (int f = 0; f < 80 && Session.Speed == 4; f++) Session.Update(0.25f);
                if (Session.Speed != 0) { Session.SetSpeed(0); continue; }
                stops++;
                left = Mathf.Max(left, (float)acc.GetValue(null));
            }
            Check(stops >= 3, "skipstop: " + stops + " skips stopped at an event");
            Check(left < 0.01f, "skipstop: at most " + left.ToString("0.00") + " weeks left over");
            yield return ClearStage(12);
        }

        /// <summary>What flies by: the week's points and the pill over a button. No part of them takes a touch.</summary>
        private IEnumerator Flying()
        {
            Session.SetSpeed(0);
            yield return ClearStage(12);
            var from = Look("speed-play"); var to = Look("rp-tile");
            if (from == null || to == null) yield break;
            bool still = Tween.ReduceMotion;
            Tween.ReduceMotion = false;
            Reward.Drops(new List<KeyValuePair<VisualElement, double>> { new KeyValuePair<VisualElement, double>(from, 1.5) }, to);
            Reward.Pop(from, "icons/rp", "+5");
            int parts = 0, stopped = 0;
            for (float t = Time.unscaledTime; Time.unscaledTime - t < 0.45f;)
            {
                yield return null;
                Reward.Layer.Query<VisualElement>(className: "df-reward").ForEach(r => r.Query<Label>().ForEach(l =>
                {
                    if (l.worldBound.width < 2) return;
                    parts++;
                    for (var x = Panel.Pick(l.worldBound.center); x != null; x = x.hierarchy.parent) if (x == r) { stopped++; break; }
                }));
            }
            Tween.ReduceMotion = still;
            Check(parts > 0, "flying: looked at its words " + parts + " times");
            Check(stopped == 0, "flying: they took the touch " + stopped + " times");
            yield return Wait(1.5f);
        }

        /// <summary>The cheer over the screen: a finger reaches what lies under every part of it.</summary>
        private IEnumerator Banner()
        {
            Session.SetSpeed(0);
            yield return ClearStage(12);
            Firsts.Show(GameApp.I.Shell);
            yield return Wait(0.9f);
            yield return Shot("banner");
            var box = Panel.visualTree.Q("first-sale");
            Check(box != null, "banner: it is on the screen");
            if (box == null) yield break;
            Label words = box.Q<Label>();
            yield return Tap(words.worldBound.center);
            Seen s;
            Check(Find("down", out s) && s.Target != null && !LayoutAudit.Path(s.Target).Contains("fx-layer"), "banner: a touch on its words goes to " + (s.Target != null ? LayoutAudit.Path(s.Target) : "nothing"));
            int stopped = 0;
            box.Query<VisualElement>().ForEach(e => { var at = Panel.Pick(e.worldBound.center); for (var x = at; x != null; x = x.hierarchy.parent) if (x == box) { stopped++; break; } });
            Check(stopped == 0, "banner: " + stopped + " of its parts take touches");
            yield return Wait(2);
            yield return ClearStage(12);
        }

        /// <summary>A switch shows what is stored.</summary>
        private void SwitchIs(string row, bool on)
        {
            var e = Look(row);
            Kit.Switch sw = null;
            for (var x = e; x != null && sw == null; x = x.hierarchy.parent) sw = x.Q<Kit.Switch>();
            Check(sw != null && sw.Value == on && Pip.Enabled == on, "switch " + row + " shows " + (sw != null ? sw.Value.ToString() : "nothing") + ", stored " + Pip.Enabled + ", expected " + on);
        }

        private const int ThumbId = 9001;

        /// <summary>A thumb that rests where nothing is, long enough that the clock no longer waits for it.</summary>
        private IEnumerator RestThumb()
        {
            yield return ClearStage(12);
            var size = Panel.visualTree.worldBound;
            Vector2 free = Vector2.zero;
            for (float y = size.height - 12; y > size.height * 0.3f && free == Vector2.zero; y -= 14)
                for (float x = size.width - 12; x > size.width * 0.15f; x -= 14)
                {
                    var there = Panel.Pick(new Vector2(x, y));
                    bool hit = there == null;   // where nothing at all is, the game hears no touch
                    for (var e = there; e != null; e = e.hierarchy.parent) hit |= LayoutAudit.IsHit(e);
                    if (!hit) { free = new Vector2(x, y); break; }
                }
            Check(free != Vector2.zero, "thumb: a free place at " + free);
            Touch(ThumbId, TouchPhase.Began, free);
            yield return null; yield return null;
            Check(Finger.IsDown, "thumb: it is down");
            int week = Session.G.S.Week;
            Session.SetSpeed(3);
            yield return Wait(4);
            Session.SetSpeed(0);
            Check(Session.G.S.Week > week, "thumb: the weeks go on under it, " + (Session.G.S.Week - week) + " in 4 s");
        }

        private void LiftThumb() { if (_at.ContainsKey(ThumbId)) Touch(ThumbId, TouchPhase.Canceled, Vector2.zero); }
    }
}
