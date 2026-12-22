using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Core;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// "Start a successor", shared by the Home line, the Reviews view and the clone card. Call Start only from a
    /// player's tap: it may add the design, and it never adds a second one. Close your own sheet first.
    /// </summary>
    public static class SuccessorFlow
    {
        /// <summary>The unlocked design that already follows this phone, or null.</summary>
        public static Design Draft(Game g, Product p)
        {
            return g != null && p != null && p.Design != null ? g.SuccessorOnBench(p.Design.Id) : null;
        }

        /// <summary>
        /// Opens the phone's successor on the bench: a new copy with <paramref name="fix"/> applied, or the draft that is
        /// already there, unchanged with the fix only marked. Returns the design, or null when there is no such phone.
        /// </summary>
        public static Design Start(int productId, ReviewFacts.Counterfactual fix = null)
        {
            var g = Session.G;
            var p = g != null ? g.ProductById(productId) : null;
            if (p == null || p.Owner >= 0 || p.Design == null) return null;
            bool existed;
            return fix != null && fix.Apply != null
                ? BenchScreen.TryOnBench(p, fix.Apply, fix.Label, out existed)
                : BenchScreen.OpenSuccessor(p, out existed);
        }

        /// <summary>
        /// What the player would get from Start, scored on today's shelf (a pure query: nothing is created): a new copy at the
        /// phone's launch price with the fix on it, or the player's own draft at its own price with the fix added.
        /// </summary>
        public static SuccessorEstimate Estimate(Game g, Product p, ReviewFacts.Counterfactual fix, out BenchScreen.DraftFix fit)
        {
            fit = BenchScreen.DraftFix.Marked;
            var draft = Draft(g, p);
            if (draft == null) return g.EstimateSuccessor(p, fix != null ? fix.Apply : null);
            var d = fix != null && fix.Apply != null ? BenchScreen.OnDraft(g, p.Design, fix.Apply, draft, new List<BenchControl>(), out fit) : draft;
            return g.EstimateLaunch(d, d.PlannedPrice);
        }

        /// <summary>"Aug 2000": the month of a week, for sentences.</summary>
        public static string Month(int week)
        {
            string s = Game.DateString(week);
            int dot = s.LastIndexOf('·');
            return dot >= 0 ? s.Substring(dot + 1).Trim() : s;
        }
    }
}
