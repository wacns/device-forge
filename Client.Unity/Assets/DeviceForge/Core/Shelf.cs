using System;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    public enum ShelfEnding { Playing = 0, Kept = 1, Closed = 2, Bankrupt = 3 }

    /// <summary>One phone on the shelf: the best of one company, with enough to draw it again.</summary>
    [Serializable]
    public sealed class ShelfEntry
    {
        public string Key = "";          // one per company
        public string Company = "";
        public int Color;
        public int FromYear, ToYear;
        public string Phone = "";
        public Design Design;
        public double Rating, Price;
        public long Units;
        public string Grade = "";
        public int Ending;               // ShelfEnding
        public int Trophies;
        public double NetWorth;
    }

    /// <summary>
    /// The best phones of every company the player has run. It lives outside the saves (the client keeps the file), so it
    /// outlasts a deleted or bankrupt company. Plain fields only, like the save.
    /// </summary>
    [Serializable]
    public sealed class CompanyShelf
    {
        public const int MaxEntries = 40;

        public int Version = 1;
        public List<ShelfEntry> Entries = new List<ShelfEntry>();

        /// <summary>
        /// Puts a company's phone on the shelf, in place of the one it had. The oldest make room when it is full, but the
        /// best one never leaves. False for a null or empty entry.
        /// </summary>
        public bool Put(ShelfEntry e)
        {
            if (e == null || e.Design == null || string.IsNullOrEmpty(e.Key)) return false;
            Repair();
            int at = Entries.FindIndex(x => x.Key == e.Key);
            if (at >= 0) { Entries[at] = e; return true; }
            Entries.Add(e);
            while (Entries.Count > MaxEntries) Entries.RemoveAt(Entries[0] == Best() ? 1 : 0);
            return true;
        }

        /// <summary>The highest rated phone, or null.</summary>
        public ShelfEntry Best()
        {
            ShelfEntry best = null;
            foreach (var e in Entries) if (best == null || e.Rating > best.Rating) best = e;
            return best;
        }

        /// <summary>Drops what cannot be drawn; call it after reading the file.</summary>
        public void Repair()
        {
            if (Entries == null) Entries = new List<ShelfEntry>();
            Entries.RemoveAll(e => e == null || e.Design == null || e.Design.Parts == null || string.IsNullOrEmpty(e.Key));
            foreach (var e in Entries) e.Design.Repair();
        }
    }
}
