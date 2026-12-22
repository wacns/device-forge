using System;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    /// <summary>What an option does, one line per icon chip.</summary>
    public enum EffectKind { Cash, Awareness, Loyalty, Morale, Skill, Research, UnitCost, Price, Time, Reputation, Nothing, Pay, Leaves }

    /// <summary>One consequence of an option. Amount is in the game's own units (dollars, shares 0..1, weeks, research points).</summary>
    public sealed class CardEffect
    {
        public EffectKind Kind;
        public double Amount;
        public double Odds = 1;          // under 1: it may happen. All the maybes of one option happen together or not at all
        public string Text = "";         // the number to print beside the icon: "+4%", "-$25k", "+2 wk"
        public bool Good;
    }

    /// <summary>The fixed facts of a card type.</summary>
    public sealed class CardDef
    {
        public DilemmaType Type;
        public string Title, From, Picture;
        public int FirstYear, LastYear;  // the years of the story it belongs to; after the story any card may come back
        public bool Once;                // comes at most once, and only in its years
        public double Weight;            // how likely it is against the other cards that fit this week
    }

    /// <summary>A choice the player made, kept in the save so that later cards and pages can name it.</summary>
    [Serializable]
    public sealed class CardRecord
    {
        public int Type;                 // DilemmaType
        public int Option = -1;          // -1: not known (cards from saves before version 4)
        public int Week;
        public int ProductId = -1;
        public bool Good;
        public string Text = "";
        public int FollowWeek;           // the week it comes back (0: it does not)
    }

    /// <summary>What just happened after a choice (not saved; the record in S.CardLog is).</summary>
    public sealed class CardOutcome
    {
        public DilemmaType Type;
        public int Option;
        public int ProductId = -1;
        public int Week;
        public string Text = "";
        public bool Good, Neutral;
        public List<CardEffect> Effects = new List<CardEffect>();   // what really happened
    }

    public static class Cards
    {
        public static readonly CardDef[] All =
        {
            C(DilemmaType.DefectStory, "Bad news", "The press", 2000, 2099, 4),
            C(DilemmaType.CrunchRequest, "Work the weekend?", "Your team", 2000, 2099, 1.5),
            C(DilemmaType.ExamPromo, "Exam season", "The shops", 2000, 2099, 3),
            // 2000: a garage nobody has heard of
            C(DilemmaType.RadioJingle, "On the air", "Night radio", 2000, 2000, 1),
            C(DilemmaType.LostPhone, "Lost and found", "A bus driver", 2000, 2000, 1),
            C(DilemmaType.CellSale, "Battery bargain", "A trader", 2000, 2000, 1),
            C(DilemmaType.PocketGame, "The secret game", "Your team", 2000, 2000, 1),
            // 2001: people know the name
            C(DilemmaType.OlderHands, "Bigger keys, please", "A corner shop", 2001, 2001, 1),
            C(DilemmaType.FilmCrew, "Lights, camera", "A film crew", 2001, 2001, 1),
            C(DilemmaType.JobOffer, "A golden envelope", "A rival", 2001, 2001, 1),
            C(DilemmaType.TuneCraze, "Everybody hums", "The street", 2001, 2001, 1),
            C(DilemmaType.PartsJam, "Stuck at the port", "The shipper", 2001, 2001, 1.5),
            // 2002: a real company, and the world is about to change
            C(DilemmaType.ColdTest, "The ice test", "A magazine", 2002, 2002, 1),
            Once(DilemmaType.ColourTalk, "Will it be in colour?", "The press", 2002, 2002, 1.5),
            Once(DilemmaType.MuseumShelf, "A place in history", "The museum", 2002, 2003, 1),
            C(DilemmaType.TakeBack, "Old phones pile up", "The town", 2002, 2002, 1),
            C(DilemmaType.BadChargers, "Smoke!", "Angry owners", 2002, 2002, 1),
            // one a year at most for the later chapters; each has two years to come
            Once(DilemmaType.PictureCraze, "Look at this!", "A phone network", 2004, 2005, 4),
            Once(DilemmaType.QuietTrain, "Shh!", "Train travellers", 2006, 2007, 4),
            Once(DilemmaType.AppKid, "Made in a bedroom", "A schoolgirl", 2010, 2011, 4),
            Once(DilemmaType.FlatBattery, "One socket for all", "A festival", 2012, 2013, 4),
            Once(DilemmaType.BentPhone, "It bends", "A video", 2015, 2016, 4),
            Once(DilemmaType.OldSlow, "Slower every year?", "Old customers", 2017, 2018, 4),
            Once(DilemmaType.HomeYear, "The empty lab", "Your team", 2020, 2021, 4),
            Once(DilemmaType.RepairDay, "Can it be fixed?", "A repair club", 2023, 2024, 4),
        };

        private static CardDef C(DilemmaType t, string title, string from, int first, int last, double w)
        {
            return new CardDef { Type = t, Title = title, From = from, Picture = "card_" + t.ToString().ToLowerInvariant(), FirstYear = first, LastYear = last, Weight = w };
        }

        private static CardDef Once(DilemmaType t, string title, string from, int first, int last, double w)
        {
            var c = C(t, title, from, first, last, w);
            c.Once = true;
            return c;
        }

        public static CardDef Of(DilemmaType t)
        {
            foreach (var c in All) if (c.Type == t) return c;
            return All[0];
        }

        /// <summary>Whether a card belongs to a year: its own part of the story, or any year after 2002 unless it comes only once.</summary>
        public static bool Fits(CardDef c, int year) { return year >= c.FirstYear && (year <= c.LastYear || !c.Once && year > Game.FirstEraEnd); }
    }
}
