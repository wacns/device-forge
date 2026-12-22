using System;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    public enum EraEndState { NotYet = 0, Due = 1, KeptPlaying = 2, Closed = 3 }

    /// <summary>The kindest or the harshest single verdict of the years.</summary>
    public sealed class ReviewPick
    {
        public Product Product;
        public int Persona;      // index into Defs.Personas
        public double Score;     // as the reviewer's card shows it, 1 to 10
    }

    [Serializable]
    public sealed class RivalTally
    {
        public int Rival;
        public string Name;
        public long Units;       // sold in the bands and weeks the player was selling in
        public double Share;     // of everything sold there
    }

    [Serializable]
    public sealed class EraMark
    {
        public string Key, Title, Detail;
        public bool Done;
    }

    /// <summary>
    /// The verdict on the garage years as it stood the week they ended. Kept in the save, so nothing that happens later
    /// changes it. An empty grade means there is none yet (Unity's serializer has no null).
    /// </summary>
    [Serializable]
    public sealed class EraRecord
    {
        public int Points;
        public string Grade = "", Headline = "";
        public bool Bankrupt;
        public double Cash, NetWorth;
        public List<EraMark> Marks = new List<EraMark>();
        public List<RivalTally> Rivals = new List<RivalTally>();   // strongest first
    }

    /// <summary>The story years on one page (see <see cref="Game.Summary"/>).</summary>
    public sealed class EraSummary
    {
        public int FromYear, EndYear;
        public bool Finished;                // the last year is over
        public bool Bankrupt;
        public List<Product> Phones = new List<Product>();   // launched in these years, oldest first
        public Product First, Best, Worst, BestSeller;       // null when nothing was launched
        public ReviewPick BestReview, WorstReview;
        public RivalTally Toughest;                          // null when no rival sold where the player did
        public List<RivalTally> Rivals = new List<RivalTally>();   // strongest first
        public List<AwardRecord> Awards = new List<AwardRecord>(); // won by the player
        public int Launches;
        public long Units;
        public double Revenue, Profit, Cash, NetWorth, AverageRating;
        public List<EraMark> Marks = new List<EraMark>();
        public int Points;                   // 0 to 100
        public string Grade = "D", Headline = "";
    }

    public sealed partial class Game
    {
        /// <summary>The story's last year: the garage years, 2000 to 2002.</summary>
        public const int FirstEraEnd = 2002;

        /// <summary>The ending is waiting for its answer.</summary>
        public bool EraEndDue { get { return S.EraEnd == EraEndState.Due; } }

        /// <summary>
        /// Answers the ending: keep the company and play on, or close the book. A closed company stands still (Tick does
        /// nothing) and can still be opened again with AnswerEraEnd(true).
        /// </summary>
        public void AnswerEraEnd(bool keepPlaying)
        {
            if (S.EraEnd == EraEndState.NotYet) return;
            S.EraEnd = keepPlaying ? EraEndState.KeptPlaying : EraEndState.Closed;
        }

        private bool HasEraRecord { get { return S.EraResult != null && !string.IsNullOrEmpty(S.EraResult.Grade); } }

        /// <summary>Keeps the verdict of the garage years once they are over; does nothing before that, or a second time.</summary>
        private void KeepEraResult()
        {
            if (S.EraEnd == EraEndState.NotYet || HasEraRecord) return;
            var e = Summary(FirstEraEnd);
            S.EraResult = new EraRecord { Points = e.Points, Grade = e.Grade, Headline = e.Headline, Bankrupt = e.Bankrupt, Cash = e.Cash, NetWorth = e.NetWorth, Marks = e.Marks, Rivals = e.Rivals };
        }

        /// <summary>
        /// The company's years up to and including a year, on one page. Works at any time: before the year is over it shows
        /// how things stand. A pure query.
        /// </summary>
        public EraSummary Summary(int endYear = FirstEraEnd)
        {
            int endWeek = (endYear + 1 - Defs.StartYear) * Defs.WeeksPerYear;   // first week after it
            var e = new EraSummary { FromYear = Defs.StartYear, EndYear = endYear, Finished = S.Week >= endWeek, Bankrupt = S.Bankrupt && S.Week <= endWeek /* a later one is not theirs */, Cash = S.Cash, NetWorth = NetWorth() };

            // ---- phones
            double ratings = 0;
            var unitsIn = new Dictionary<int, long>();
            foreach (var p in S.Products)
            {
                if (p.Owner >= 0 || p.LaunchWeek < 0 || p.LaunchWeek >= endWeek || p.Review == null) continue;
                e.Phones.Add(p);
                ratings += p.Review.R;
                long units = p.Units;
                if (S.Week > endWeek)   // sold after these years: not theirs
                    for (int i = Math.Max(0, endWeek - p.LaunchWeek); i < p.Weekly.Count; i++) units -= p.Weekly[i];
                unitsIn[p.Id] = Math.Max(0, units);
                e.Units += unitsIn[p.Id];
                if (e.First == null) e.First = p;
                if (e.Best == null || p.Review.R > e.Best.Review.R) e.Best = p;
                if (e.Worst == null || p.Review.R < e.Worst.Review.R) e.Worst = p;
                if (e.BestSeller == null || unitsIn[p.Id] > unitsIn[e.BestSeller.Id]) e.BestSeller = p;
                for (int k = 0; k < p.Review.Persona.Length; k++)
                {
                    double score = Rating.Clamp(p.Review.Persona[k], 1, 10);
                    if (e.BestReview == null || score > e.BestReview.Score) e.BestReview = new ReviewPick { Product = p, Persona = k, Score = score };
                    if (e.WorstReview == null || score < e.WorstReview.Score) e.WorstReview = new ReviewPick { Product = p, Persona = k, Score = score };
                }
            }
            e.Launches = e.Phones.Count;
            e.AverageRating = e.Launches > 0 ? ratings / e.Launches : 0;

            // ---- rivals: what they sold where and while the player was selling, and the years the player beat one
            var rival = new long[S.Rivals.Count];
            long all = 0;
            var year = new Dictionary<int, long>();   // (year, band, owner) -> units
            foreach (var w in S.ShareWeeks)
            {
                if (w.Week >= endWeek) continue;
                for (int b = 0; b < 3; b++)
                {
                    int mine = w.Units[b * w.Owners];
                    for (int o = 0; o < w.Owners; o++)
                    {
                        int u = w.Units[b * w.Owners + o];
                        if (mine > 0) { all += u; if (o > 0 && o - 1 < rival.Length) rival[o - 1] += u; }
                        int key = (Market.YearOf(w.Week) * 3 + b) * 16 + o;
                        long sum; year.TryGetValue(key, out sum); year[key] = sum + u;
                    }
                }
            }
            for (int i = 0; i < rival.Length; i++)
                if (rival[i] > 0) e.Rivals.Add(new RivalTally { Rival = i, Name = Defs.Rivals[i].Name, Units = rival[i], Share = all > 0 ? rival[i] / (double)all : 0 });
            e.Rivals.Sort((x, y) => x.Units != y.Units ? y.Units.CompareTo(x.Units) : x.Rival.CompareTo(y.Rival));
            if (e.Rivals.Count > 0) e.Toughest = e.Rivals[0];
            string beaten = null; long margin = 0;
            for (int y = Defs.StartYear; y <= endYear; y++)
                for (int b = 0; b < 3; b++)
                {
                    long mine; if (!year.TryGetValue((y * 3 + b) * 16, out mine) || mine <= 0) continue;
                    for (int i = 0; i < rival.Length; i++)
                    {
                        long his; year.TryGetValue((y * 3 + b) * 16 + i + 1, out his);
                        if (his > 0 && mine > his && mine - his > margin) { margin = mine - his; beaten = Defs.Rivals[i].Name + " in " + y; }
                    }
                }

            // ---- awards and money
            foreach (var a in S.AwardLog)
            {
                if (a.Year > endYear) continue;
                var w = ProductById(a.WinnerId);
                if (w != null && w.Owner < 0) e.Awards.Add(a);
            }
            YearReport last = null;
            foreach (var y in S.Years)
            {
                if (y.Year > endYear) continue;
                e.Revenue += y.Revenue; e.Profit += y.Profit;
                if (y.Year == endYear) { last = y; e.Cash = y.CashEnd; }
            }
            double lastProfit = last != null ? last.Profit : 0;
            if (!e.Finished)   // the running year counts as it stands
            {
                var n = S.Year0;
                double soFar = n.Revenue - n.Cogs - n.Payroll - n.Research - n.Marketing - n.Facilities - n.Tooling - n.Interest - n.Other;
                e.Revenue += n.Revenue; e.Profit += soFar;
                if (Year == endYear) lastProfit = soFar;
            }

            if (endYear == FirstEraEnd && S.EraEnd != EraEndState.NotYet && HasEraRecord)
            {
                // judged already: the page keeps saying what it said that week
                var r = S.EraResult;
                e.Points = r.Points; e.Grade = r.Grade; e.Headline = r.Headline; e.Bankrupt = r.Bankrupt; e.Cash = r.Cash; e.NetWorth = r.NetWorth;
                e.Marks = new List<EraMark>(r.Marks);
                e.Rivals = new List<RivalTally>(r.Rivals);
                e.Toughest = e.Rivals.Count > 0 ? e.Rivals[0] : null;
                return e;
            }

            // ---- marks and grade
            double top = e.Best != null ? e.Best.Review.R : 0;
            bool loved = top >= 7, inBlack = lastProfit > 0 && !e.Bankrupt;
            e.Marks.Add(new EraMark { Key = "loved", Title = "Loved", Done = loved, Detail = e.Best == null ? "No phone yet" : e.Best.Name + " scored " + top.ToString("0.0") + (loved ? "" : ". 7.0 would do it") });
            e.Marks.Add(new EraMark { Key = "profit", Title = "In the black", Done = inBlack, Detail = (lastProfit >= 0 ? "Earned " : "Lost ") + Money(Math.Abs(lastProfit)) + " in " + endYear });
            e.Marks.Add(new EraMark { Key = "outsold", Title = "Giant slayer", Done = beaten != null, Detail = beaten != null ? "Outsold " + beaten : "No rival outsold in a year" });
            double pts = 35 * Rating.Clamp((top - 4.5) / 4, 0, 1) + 15 * Rating.Clamp((e.AverageRating - 4.5) / 3, 0, 1)
                + (inBlack ? 15 : 0) + (beaten != null ? 15 : 0) + 10 * Rating.Clamp(e.NetWorth / 35_000_000, 0, 1) + Math.Min(10, 2.5 * e.Awards.Count);
            if (e.Bankrupt) pts = Math.Min(pts, 30);
            e.Points = (int)Math.Round(pts);
            e.Grade = e.Points >= 88 ? "A+" : e.Points >= 75 ? "A" : e.Points >= 58 ? "B" : e.Points >= 40 ? "C" : "D";
            e.Headline = e.Bankrupt ? "It ended too soon" : e.Launches == 0 ? "The garage that dreamed" : e.Points >= 88 ? "The garage that changed phones"
                : e.Points >= 75 ? "Everybody knows your name" : e.Points >= 58 ? "A real phone company" : e.Points >= 40 ? "Still standing" : "A brave little garage";
            return e;
        }

        /// <summary>This company's best phone, ready for the shelf that outlives companies; null when none was launched.</summary>
        public ShelfEntry ShelfEntry()
        {
            int endYear = Math.Max(FirstEraEnd, Year);
            if (S.EraEnd == EraEndState.Due || S.EraEnd == EraEndState.Closed) endYear = FirstEraEnd;
            var e = Summary(endYear);
            if (e.Best == null) return null;
            var d = e.Best.Design.Clone();
            d.ShellColor = e.Best.Design.ShellColor;
            return new ShelfEntry
            {
                Key = S.RunId.Length > 0 ? S.RunId : "seed-" + S.Seed.ToString("x"), Company = S.CompanyName, Color = S.CompanyColor,
                FromYear = Defs.StartYear, ToYear = Math.Min(endYear, Market.YearOf(Math.Max(0, S.Week - 1))), Phone = e.Best.Name, Design = d, Rating = e.Best.Review.R, Price = e.Best.Price, Units = e.Best.Units,
                Grade = Summary(FirstEraEnd).Grade, Trophies = S.Trophies.Count, NetWorth = e.NetWorth,
                Ending = (int)(S.Bankrupt ? ShelfEnding.Bankrupt : S.EraEnd == EraEndState.Closed ? ShelfEnding.Closed : S.EraEnd == EraEndState.KeptPlaying ? ShelfEnding.Kept : ShelfEnding.Playing),
            };
        }
    }
}
