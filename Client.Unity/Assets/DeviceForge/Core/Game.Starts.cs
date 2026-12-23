using System;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    /// <summary>A company that opens later in the story (docs/DEPTH.md 5.5).</summary>
    public sealed class StartDef
    {
        public int Year, Facility, LabLevel, BestSkill;
        public int[] Cast;               // rows of Defs.Cast, beside the founder
        public double Cash, Rp;
    }

    public sealed partial class Game
    {
        /// <summary>The later doors of "New company", oldest first; 2000 is the garage and has no row.</summary>
        public static readonly StartDef[] Starts =
        {
            new StartDef { Year = 2007, Facility = 3, LabLevel = 3, BestSkill = 6, Cash = 12_000_000, Rp = 260, Cast = new[] { 0, 1, 14, 16, 17, 18 } },
            new StartDef { Year = 2016, Facility = 4, LabLevel = 7, BestSkill = 8, Cash = 120_000_000, Rp = 600, Cast = new[] { 0, 1, 20, 21, 22, 23, 26, 27, 29 } },
        };

        public static StartDef StartOf(int year)
        {
            foreach (var s in Starts) if (s.Year == year) return s;
            return null;
        }

        /// <summary>Weeks before the start whose technology the company has.</summary>
        private const int StartLag = Defs.WeeksPerYear;

        /// <summary>The company as it stands in January of a later year: building, team, money and technology. Rolls no dice.</summary>
        private void SetupLaterStart(StartDef o)
        {
            S.Facility = S.BuildingTold = o.Facility;
            S.LabLevel = o.LabLevel;
            S.Cash = o.Cash;
            S.Life.Revenue = Facility.OpensAt;
            S.ChaptersEnded = ChapterOf(o.Year) - 1;
            S.ChapterShown = S.ChaptersEnded;               // its chapter opens with the first week
            S.People.Rp = o.Rp;
            S.People.RestAsked = true;                      // no first question: tired people rest by themselves
            while (S.Bays.Count < Facility.Bays) S.Bays.Add(new Bay());

            // the team: everybody has worked for years, the best at the skill of the start, the others a little below
            var founder = S.People.All[0];
            for (int k = 0; k < SkillCount; k++) founder.Skill[k] = o.BestSkill - 1;
            founder.Talent = Defs.TalentIndex("Showman");
            for (int i = 0; i < o.Cast.Length; i++)
            {
                Person p = null;
                foreach (var q in S.People.All) if (q.Cast == o.Cast[i]) p = q;
                if (p == null) p = FromCast(o.Cast[i]);
                int best = (int)BestSkill(p), top = Math.Max(BestValue(p), o.BestSkill - i % 2);
                p.Skill[best] = Math.Min(o.BestSkill, top);
                p.Practice = new double[SkillCount];
                p.Practice[best] = Defs.PracticeWeeks * p.Skill[best] * (0.2 + 0.7 * i / o.Cast.Length);
                p.Here = true; p.HiredWeek = S.Week; p.Energy = 100 - 6 * i;
            }
            // the seniors have long picked their second talent; one choice is left for the player
            var due = TalentsWaiting();
            for (int i = 1; i < due.Count; i++) due[i].Talent2 = TalentChoices(due[i].Id)[0];
            S.People.NextDoor = S.CandidatesRefresh = S.Week + 4;
            S.LastDilemmaWeek = S.Week;                     // time to look round before the first event card

            // what shops had a year ago, each with one Stronger
            int then = S.Week - StartLag;
            for (int i = 0; i < Lines.Count; i++)
            {
                var line = (LineId)i;
                int g = Lines.Frontier(line, then);
                S.Tech.Gen[i] = g;
                if (g > 0) S.Tech.Strong[TechKey(line, g)] = 1;
                var track = TrackOf(line);
                if (track.HasValue) S.Tiers[(int)track.Value] = g;
                // the world has seen everything up to today, and this company has made some of it
                for (int k = 1; k <= Lines.Frontier(line, S.Week - 1); k++)
                {
                    if (!S.Tech.Shipped.Contains(TechKey(line, k))) S.Tech.Shipped.Add(TechKey(line, k));
                    if (track.HasValue && !S.WorldShipped.Contains((int)track.Value * 16 + k)) S.WorldShipped.Add((int)track.Value * 16 + k);
                }
                if (g > 0) S.Tech.Units[TechKey(line, g)] = 20_000;
                if (g > 0 && track.HasValue) S.TierUnits[(int)track.Value * 16 + g] = 20_000;
            }
            foreach (var x in Lines.Extras) if (x.Week <= then) S.Tech.Extras.Add(x.Id);

            for (int b = 0; b < 3; b++) S.Brand[b] = b == (int)Band.Mainstream ? 0.25 : 0.10;
            MirrorTeam();
        }

        /// <summary>The phone this company already sells: the usual middle phone of the year. Runs last, when the rivals are there.</summary>
        private void SetupStartPhone()
        {
            var d = TypicalPhone(Band.Mainstream);
            if (d == null) return;
            d = d.Clone();
            d.Id = S.NextId++; d.Name = "Pip 1"; d.Owner = -1; d.PredecessorId = -1; d.Locked = false;
            for (int i = 0; i < Lines.Count; i++) { int g = d.Gen((LineId)i); string err; if (g > S.Tech.Gen[i]) SetGen(d, (LineId)i, S.Tech.Gen[i], out err); }
            Refresh(d);
            var b = Evaluate(d);
            if (!b.Legal) { d = Bench.Pip1(); d.Id = S.NextId++; Refresh(d); b = Evaluate(d); }
            d.PlannedPrice = Math.Round(Market.Ref(Band.Mainstream, Year) / 10) * 10 - 1;
            d.Locked = true;
            S.Designs.Add(d);
            foreach (var who in Team()) d.Signed.Add(who.Id);
            var p = new Product
            {
                Id = S.NextId++, Owner = -1, Name = d.Name, Design = d.Clone(), Price = d.PlannedPrice, UnitCost = b.UnitCost, Stage = (int)ProductStage.Ready,
                CreatedWeek = S.Week - 5, ReadyWeek = S.Week, DefectRate = DefectRate(d, b), Band = (int)Band.Mainstream, LaunchCommitted = true, Marketing = 20_000, Stock = 40_000, A = 0.25,
            };
            S.Products.Add(p);
            GoOnSale(p);
            // the next phone, ready to be made better
            var next = d.Clone();
            next.Id = S.NextId++; next.Locked = false; next.PredecessorId = d.Id; next.Signed.Clear(); next.Name = "Pip 2";
            S.Designs.Add(next);
            // the launch is history: no news, no drops, the points of the start
            Events.Clear(); Drops.Clear();
            S.Ticker.Clear();
            S.RpPool = 0;
            S.People.Rp = StartOf(S.StartYear).Rp; S.People.RpEarned = 0;
        }
    }
}
