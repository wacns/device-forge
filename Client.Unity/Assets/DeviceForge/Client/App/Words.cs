using System;
using DeviceForge.Client.UI;
using DeviceForge.Core;

namespace DeviceForge.Client.App
{
    /// <summary>
    /// Short lines for small places (docs/VISUAL.md §1.4): a toast or the news strip holds a picture and about seven words.
    /// Core's full text stays on the News sheet and on the screen it is about.
    /// </summary>
    public static class Words
    {
        /// <summary>
        /// The text in at most `max` words: its first sentence, cut at a natural break before the limit when it is longer.
        /// Never ends in dots or in a dangling little word.
        /// </summary>
        public static string Short(string text, int max = 7)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string s = text.Trim();
            // the first sentence ("$1.5M" and "5.9" have no space after the dot); a remark in brackets is detail
            int end = s.IndexOf(". ", StringComparison.Ordinal);
            if (end > 0) s = s.Substring(0, end);
            int br = s.IndexOf(" (", StringComparison.Ordinal);
            if (br > 0) s = s.Substring(0, br);
            s = s.TrimEnd('.', ' ');
            var w = s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (w.Length <= max) return s;
            int n = max;
            for (int i = max; i >= 3; i--)
            {
                char last = w[i - 1][w[i - 1].Length - 1];
                if (last == ',' || last == ';' || last == ':') { n = i; break; }
            }
            while (n > 2 && Array.IndexOf(Dangling, w[n - 1].ToLowerInvariant()) >= 0) n--;
            return string.Join(" ", w, 0, n).TrimEnd(',', ';', ':');
        }

        private static readonly string[] Dangling = { "a", "an", "the", "of", "to", "at", "in", "on", "by", "for", "from", "with", "and", "or", "your", "its", "is", "has", "after", "about", "more", "than", "under", "one", "another" };

        /// <summary>Short, and also at most `chars` characters long (fewer words until it fits). Empty when not even two words fit.</summary>
        public static string Fit(string text, int chars, int max = 7)
        {
            for (int n = max; n >= 2; n--)
            {
                string s = Short(text, n);
                if (s.Length <= chars) return s;
            }
            return "";
        }

        /// <summary>An event in a few words, from its kind and what it is about. Null: nothing worth a toast.</summary>
        public static string Event(Game g, GameEvent e)
        {
            var p = g != null && e.ProductId >= 0 ? g.ProductById(e.ProductId) : null;
            string name = p != null ? p.Name : "Your phone";
            string rival = e.Rival >= 0 && e.Rival < Defs.Rivals.Length ? Defs.Rivals[e.Rival].Name : "A rival";
            switch (e.Kind)
            {
                case EventKind.PrototypeReady: return name + " is ready!";
                case EventKind.BatchDelivered: return "New boxes: " + name;
                case EventKind.Launched: return name + " is on sale!";
                case EventKind.RivalLaunched: return rival + ": new phone, " + name;
                case EventKind.RivalClone: return rival + " copied your phone";
                case EventKind.OfferNew: return "Someone wants to buy phones";
                case EventKind.DilemmaNew: return "Something needs your answer";
                case EventKind.LowStock: return name + ": boxes running low";
                case EventKind.SoldOut: return name + " is sold out!";
                case EventKind.OverdraftWarning: return "Money is getting low";
                case EventKind.Insolvency: return "Out of money! Borrow or sell";
                case EventKind.FacilityUnlocked: return "You can move house!";
                case EventKind.CandidatesRefreshed: return "New people want to join";
                case EventKind.YearEnd: return "The year is over";
                case EventKind.ExpoInvite: return "You are invited to the Expo";
                case EventKind.ExpoAwards: return "The Expo has its winners";
                case EventKind.ResearchDone:
                    var gen = e.Id >= 0 && e.Id / 16 < Lines.Count ? Lines.Gen((LineId)(e.Id / 16), e.Id % 16) : null;
                    return gen != null ? "Invented: " + gen.Name : Short(e.Text);
                case EventKind.DoorKnock: return "New people want to join";
                case EventKind.RivalEnters: return rival + " enters the market";
                case EventKind.PhoneDropped: return e.Id > 0 ? "Shops want to drop " + name : "Shops dropped " + name;
                default: return string.IsNullOrEmpty(e.Text) ? null : Short(e.Text);
            }
        }

        /// <summary>The picture of a news item: the rival's boss, or what the line starts with (see Core's Ticker calls).</summary>
        public static string TickerPicture(TickerItem item)
        {
            if (item == null) return "icons/news";
            string s = item.Text ?? "";
            Func<string, bool> starts = x => s.StartsWith(x, StringComparison.Ordinal);
            // a picture for what the line is about: a person's face, else the kind of news
            var g = Session.G;
            if (g != null && item.Rival < 0)
                foreach (var p in g.S.People.All) if (!string.IsNullOrEmpty(p.Name) && (starts(Game.FirstName(p) + " ") || starts(Game.FirstName(p) + ":") || starts(p.Name + " "))) return p.Face;
            if (item.Rival >= 0) return ArtKeys.Boss(item.Rival, s.IndexOf("price war", StringComparison.OrdinalIgnoreCase) >= 0 || starts("Kobbel cuts"));
            if (starts("Offer:") || starts("Deal:")) return "icons/nav_deals";
            if (starts("Delivered:") || starts("Late delivery:")) return "icons/stat_delivery";
            if (starts("Ordered ")) return "icons/stat_stock";
            if (starts("Research ") || starts("Miniaturised:") || starts("Invented:") || starts("Started:") || starts("Stopped:") || starts("New idea:")) return "icons/nav_research";
            if (starts("Chapter ")) return "icons/calendar";
            if (starts("Prototype ")) return "icons/nav_bench";
            if (starts("LAUNCH:")) return "icons/nav_products";
            if (starts("SOLD OUT:") || s.EndsWith("is sold out and retired", StringComparison.Ordinal)) return "icons/state_soldout";
            if (starts("Loan:") || starts("Back above")) return "icons/nav_money";
            if (starts("TROPHY:")) return "icons/trophy_device";
            if (starts("Moved into") || starts("Restructuring:")) return "research/facility_2";
            return item.Kind == 2 ? "icons/state_ok" : item.Kind == 3 ? "icons/state_warn" : "icons/news";
        }
    }
}
