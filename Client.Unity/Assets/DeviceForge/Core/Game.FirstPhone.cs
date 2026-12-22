using System;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    /// <summary>What a new game starts with. The defaults are a first launch: no form, the lesson on.</summary>
    public sealed class NewGameOptions
    {
        public ulong Seed;
        public string CompanyName = "Pip & Co.";
        public int Color;
        /// <summary>The first design misses its radio, and nothing bad happens before the first sales.</summary>
        public bool Tutorial = true;
        /// <summary>Any text that is different for every new company, so the shelf can tell two of them apart. Empty: the seed is used.</summary>
        public string RunId = "";
        /// <summary>2000, 2007 or 2016 (Game.Starts); any other year is 2000. The later ones have no lesson.</summary>
        public int StartYear = 2000;
    }

    /// <summary>One side of the first real decision: two finished versions of the first phone that score about the same.</summary>
    public sealed class FirstPhoneChoice
    {
        public int Index;
        public string Title, Line, Picture;
        public double Diagonal, T;             // what it sets on the design
        public double Hours, Rating, UnitCost, Bulk;
        public Design Design;                  // a preview copy: not in the game
        public BenchResult Bench;
        public Review Review;
    }

    /// <summary>A sound plan for the first launch: a price, a batch the company can pay for, and what to expect.</summary>
    public sealed class LaunchAdvice
    {
        public double Price;
        public int Batch;
        public int Venue;
        public double Marketing;
        public double ExpectedWeekly;          // units a week once buyers know it
        public int BreakEvenUnits;             // sales that pay for the batch and the launch event
    }

    public sealed partial class Game
    {
        // ---------------------------------------------------------------- the company's name and colour, any time

        public const int CompanyNameMax = 24;

        private static string CleanName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            name = name.Trim();
            return name.Length > CompanyNameMax ? name.Substring(0, CompanyNameMax).TrimEnd() : name;
        }

        /// <summary>Renames the company. A blank name changes nothing.</summary>
        public void RenameCompany(string name) { S.CompanyName = CleanName(name) ?? S.CompanyName; }

        public void SetCompanyColor(int index) { if (index >= 0 && index < Defs.CompanyColors.Length) S.CompanyColor = index; }

        // ---------------------------------------------------------------- the missing part

        private static bool Has(Design d, PartKind k)
        {
            foreach (var p in d.Parts) if (p.Kind == (int)k) return true;
            return false;
        }

        /// <summary>
        /// Puts the missing radio on the board: into its socket, or the first free spot on the top or bottom edge if the
        /// player has already moved things. False when nothing is missing or there is no room.
        /// </summary>
        public bool PlaceFirstPart(int designId)
        {
            var d = DesignById(designId);
            return d != null && !d.Locked && AddRadio(d);
        }

        private bool AddRadio(Design d)
        {
            if (Has(d, PartKind.Radio)) return false;
            var tc = Tech();
            int cols = Bench.Cols(d), rows = Bench.Rows(d), w, h;
            Bench.Footprint(PartKind.Radio, tc.MiniPicks, out w, out h);
            var spots = new List<Placement> { Bench.FirstSocket };
            foreach (int y in new[] { 0, rows - h })
                for (int x = 0; x + w <= cols; x++) spots.Add(new Placement { Kind = (int)PartKind.Radio, X = x, Y = y, W = w, H = h });
            foreach (var s in spots)
            {
                if (s.X + s.W > cols || s.Y + s.H > rows || s.Y < 0) continue;
                bool free = true;
                foreach (var p in d.Parts) if (p.X < s.X + s.W && s.X < p.X + p.W && p.Y < s.Y + s.H && s.Y < p.Y + p.H) free = false;
                if (!free) continue;
                d.Parts.Insert(0, s);   // first in the list, as on the finished starter
                return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- big screen or long talk

        private static readonly double[] ChoiceDiagonal = { 2.0, 1.8 }, ChoiceThickness = { 18, 22 };

        /// <summary>
        /// The first real decision, always two: a bigger screen, or a thicker body that talks longer. They score within 0.1
        /// of each other, so there is no wrong answer. A pure query: the designs are copies.
        /// </summary>
        public List<FirstPhoneChoice> FirstPhoneChoices(int designId)
        {
            var list = new List<FirstPhoneChoice>();
            var src = DesignById(designId);
            if (src == null) return list;
            for (int i = 0; i < 2; i++)
            {
                var d = src.Clone();
                AddRadio(d);
                SetChoice(d, i);
                var b = Evaluate(d);
                var rv = RateNow(d, d.PlannedPrice);
                list.Add(new FirstPhoneChoice
                {
                    Index = i, Title = i == 0 ? "Big screen" : "Long talk", Picture = i == 0 ? "choice_screen" : "choice_battery",
                    Line = i == 0 ? "Easy to read. Slim in the pocket." : b.Hours.ToString("0") + " hours of battery. A little thicker.",
                    Diagonal = d.Diagonal, T = d.T, Hours = b.Hours, Rating = rv.R, UnitCost = b.UnitCost, Bulk = rv.Bulk, Design = d, Bench = b, Review = rv,
                });
            }
            return list;
        }

        private static void SetChoice(Design d, int index)
        {
            d.T = ChoiceThickness[index];
            d.Diagonal = Math.Min(ChoiceDiagonal[index], Math.Floor(Bench.MaxDiagonal(d, d.DisplayTier) * 10 + 1e-6) / 10);
        }

        /// <summary>Builds the choice into the design (and the radio, if it is still missing).</summary>
        public bool ChooseFirstPhone(int designId, int index)
        {
            var d = DesignById(designId);
            if (d == null || d.Locked || index < 0 || index > 1) return false;
            AddRadio(d);
            SetChoice(d, index);
            MarkTutorial(TutorialStep.PickBody);
            return true;
        }

        // ---------------------------------------------------------------- the first launch

        /// <summary>
        /// A sound plan for a phone about to launch: the price ending in 9 with the best weekly profit and a good review, a first batch of
        /// about five weeks of full sales that cash can cover, the garage demo and $4k a week of ads.
        /// </summary>
        public LaunchAdvice FirstLaunchAdvice(int productId)
        {
            var p = ProductById(productId);
            if (p == null) return null;
            var b = Evaluate(p.Design);
            var a = new LaunchAdvice { Price = 149, Marketing = 4000 };
            double best = double.MinValue;
            for (int price = 59; price <= 349; price += 10)
            {
                double r = RateNow(p.Design, price, p.Id).R, units = ForecastUnits(p.Design, b, price, 0.35, r);
                double profit = units * (price * (1 - Defs.ChannelCut) - b.UnitCost);
                // earnings are flat around the best price, so a price that also gets a good review goes first
                double worth = profit > 0 ? profit * (r >= 5.8 ? 1.25 : 1) : profit;
                if (worth > best) { best = worth; a.Price = price; a.ExpectedWeekly = units; }
            }
            a.Venue = CanSpend(Defs.Venues[1].Cost) ? 1 : 0;
            double spare = S.Cash - Defs.Venues[a.Venue].Cost - 100_000;
            int batch = (int)Math.Round(Math.Max(2, Math.Min(12, a.ExpectedWeekly * 4.7 / 1000))) * 1000;
            while (batch > Defs.MinBatch && BatchCost(batch, b.UnitCost, false) > spare) batch -= 1000;
            a.Batch = batch;
            a.BreakEvenUnits = (int)Math.Ceiling((BatchCost(batch, b.UnitCost, false) + Defs.Venues[a.Venue].Cost) / (a.Price * (1 - Defs.ChannelCut)));
            return a;
        }

        /// <summary>Weeks the shop next door keeps the first phone of a lesson game in its window, and the phones it sells there at a fair price.</summary>
        public const int WindowWeeks = 8, WindowSales = 700;

        private void OpenWindow(Product p)
        {
            if (!TutorialOn || S.Launches != 1) return;
            p.WindowUntil = S.Week + WindowWeeks;
            Ticker("The shop next door puts the " + p.Name + " in its window", 2);
        }

        /// <summary>
        /// The least a phone in the shop window sells a week (0 when it is in none). It shrinks as the price rises, so a
        /// lesson price still matters, and it never sells more than there is in stock.
        /// </summary>
        public int WindowUnits(Product p)
        {
            if (p == null || p.WindowUntil <= S.Week || p.Stage != (int)ProductStage.OnSale) return 0;
            double fair = Market.Ref(Band.Mainstream, Year) / Math.Max(1, p.Price);
            return (int)Math.Round(WindowSales * Rating.Clamp(fair * fair, 0.2, 1.2));
        }
    }
}
