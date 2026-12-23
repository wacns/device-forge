using System;
using System.Collections.Generic;
using DeviceForge.Core;
using UnityEngine;

namespace DeviceForge.Client.UI
{
    /// <summary>
    /// Which picture shows which thing (docs/VISUAL.md §2). Screens ask here instead of writing tier, person or event keys
    /// by hand; a tier above the last drawn one uses the last one.
    /// </summary>
    public static partial class ArtKeys
    {
        // category colours for tiles (§1.2, one step darker than the objects so that the picture stands out)
        public static readonly Color Silicon = Theme.Hex(0xE08A12), Process = Theme.Hex(0xB9693A), RadioC = Theme.Hex(0xE0523A), DisplayC = Theme.Hex(0x1C9C91),
            CellsC = Theme.Hex(0x3A7FDB), Assembly = Theme.Hex(0x7F58DB), Extras = Theme.Hex(0x6FA82C), Money = Theme.Hex(0xD49A1C), Research = Theme.Hex(0x7A4DDB),
            Stock = Theme.Hex(0xB9783F), Person = Theme.Hex(0x3C7F86), Scene = Theme.Hex(0x4A4590), Rival = Theme.Hex(0x8C3A5E);

        private struct Rule
        {
            public Color C;
            public string[] Words;
            public Rule(Color c, string words) { C = c; Words = words.Split(' '); }
        }

        // first match wins
        private static readonly Rule[] Rules =
        {
            new Rule(Silicon, "soc silicon perf clock board_socket pip nav_home"),
            new Rule(Process, "process"),
            new Rule(Stock, "stock batch product delivery soldout empty"),
            new Rule(Money, "cash money price cost loan profit star trophy band overdraft goal calendar wait"),
            new Rule(RadioC, "radio antenna deals warn bad heat hotspot appeal news"),
            new Rule(DisplayC, "display screen nav_bench size_ compare copy undo"),
            new Rule(CellsC, "cell battery stamina market venue reach share sales sound save"),
            new Rule(Assembly, "assembly shell build input audio preset phone settings lock"),
            new Rule(Extras, "features vibration company skill morale state_ok facility ir morale"),
            new Rule(DisplayC, "camera line_camera skill_craft"),
            new Rule(Stock, "storage extra_card"),
            new Rule(Extras, "memory software extra_ skill_code line_"),
            new Rule(Assembly, "body_ job_ tal_ step_ energy sign pin"),
            new Rule(Silicon, "skill_circuit"),
            new Rule(Research, "research rp lab_ bay_ focus future"),
        };

        /// <summary>The tile colour of a picture, from its name (missing-picture tiles, and PicTile without a colour).</summary>
        public static Color ColorOf(string key)
        {
            if (string.IsNullOrEmpty(key)) return Scene;
            int s = key.IndexOf('/');
            string g = s > 0 ? key.Substring(0, s) : "", n = s > 0 ? key.Substring(s + 1) : key;
            if (g == "scenes") return Scene;
            if (g == "people" && !n.StartsWith("pip", StringComparison.Ordinal)) return n.StartsWith("boss", StringComparison.Ordinal) || n.StartsWith("emblem", StringComparison.Ordinal) ? Rival : Person;
            foreach (var r in Rules) foreach (var w in r.Words) if (n.IndexOf(w, StringComparison.Ordinal) >= 0) return r.C;
            return g == "research" ? Research : Scene;
        }

        private static string T(string stem, int tier, int max) { return stem + Mathf.Clamp(tier, 1, max); }
        private static string Pick(string stem, string[] names, int i) { return stem + names[Mathf.Clamp(i, 0, names.Length - 1)]; }

        // ---------------------------------------------------------------- parts and research

        /// <summary>The picture of one generation of a line, from Core's table; numbers past either end give the first or last one.</summary>
        public static string Gen(LineId line, int gen)
        {
            var g = Lines.Gen(line, Mathf.Clamp(gen, 1, Lines.Line(line).Gens));
            return g != null ? g.Picture : "parts/part_unknown";
        }
        public static string Soc(int gen) { return Gen(LineId.Chip, gen); }
        public static string Radio(int gen) { return Gen(LineId.Network, gen); }
        public static string Display(int gen) { return Gen(LineId.Screen, gen); }
        public static string Cells(int gen) { return Gen(LineId.Battery, gen); }
        /// <summary>The small sign of a line ("icons/line_memory").</summary>
        public static string LineIcon(LineId line) { return Lines.Line(line).Icon; }

        // in LineId order
        private static readonly Color[] LineColors = { Silicon, Theme.Hex(0x2F9E6E), Theme.Hex(0xB9783F), DisplayC, Theme.Hex(0xC24C8A), CellsC, RadioC, Theme.Hex(0x6FA82C), Assembly };
        /// <summary>The tile colour of a line; the tracks of before keep theirs.</summary>
        public static Color LineColor(LineId line) { return LineColors[Mathf.Clamp((int)line, 0, LineColors.Length - 1)]; }

        // in TrackId order
        private static readonly string[] TrackNames = { "silicon", "process", "radio", "display", "cells", "assembly" };
        private static readonly Color[] TrackColors = { Silicon, Process, RadioC, DisplayC, CellsC, Assembly };

        private static int Tr(int track) { return Mathf.Clamp(track, 0, TrackNames.Length - 1); }

        /// <summary>A generation by its old track number (Core keeps those numbers as a read-only copy).</summary>
        public static string Tier(int track, int tier)
        {
            switch ((TrackId)Tr(track))
            {
                case TrackId.Silicon: return Soc(tier);
                case TrackId.Radio: return Radio(tier);
                case TrackId.Display: return Display(tier);
                case TrackId.Cells: return Cells(tier);
                case TrackId.Assembly: return Gen(LineId.Body, tier);
                default: return T("research/process_t", tier, 4);
            }
        }
        public static string Tier(TrackId track, int tier) { return Tier((int)track, tier); }
        public static string Track(int track) { return "research/track_" + TrackNames[Tr(track)]; }
        public static string Track(TrackId track) { return Track((int)track); }
        public static string Future(int track) { return "research/future_" + TrackNames[Tr(track)]; }
        public static Color TrackColor(int track) { return TrackColors[Tr(track)]; }
        public static Color TrackColor(TrackId track) { return TrackColor((int)track); }

        public static string Part(PartKind kind, int tier = 1)
        {
            switch (kind)
            {
                case PartKind.Soc: return Soc(tier);
                case PartKind.Radio: return Radio(tier);
                case PartKind.Audio: return "parts/audio";
                case PartKind.Vibration: return "parts/vibration";
                case PartKind.IrPort: return "parts/ir";
                case PartKind.Memory: return Gen(LineId.Memory, tier);
                case PartKind.Storage: return Gen(LineId.Storage, tier);
                case PartKind.Camera: return Gen(LineId.Camera, tier);
                default: var x = Lines.ExtraOf(kind); return x != null ? x.Picture : "parts/part_unknown";
            }
        }

        private static readonly string[] AxisNames = { "perf", "screen", "stamina", "build", "features" };
        /// <summary>The five axes in Core's order: speed, screen, battery, build, features.</summary>
        public static string Axis(int axis) { return Pick("icons/axis_", AxisNames, axis); }

        // ---------------------------------------------------------------- picture keys from Core

        /// <summary>Core's picture keys have no group: card_* are scenes, choice_* are parts. A key with a group stays as it is.</summary>
        public static string Choice(string key)
        {
            if (string.IsNullOrEmpty(key) || key.IndexOf('/') >= 0) return key;
            if (key.StartsWith("card_", StringComparison.Ordinal)) return "scenes/" + key;
            if (key.StartsWith("choice_", StringComparison.Ordinal)) return "parts/" + key;
            return "icons/" + key;
        }

        // ---------------------------------------------------------------- people

        private static readonly string[] RivalNames = { "kobbel", "vantine", "echoline", "corvane", "zhurav" };
        public static string Boss(int rival, bool angry = false) { return Pick("people/boss_", RivalNames, rival) + (angry ? "_angry" : ""); }
        public static string Emblem(int rival) { return Pick("people/emblem_", RivalNames, rival); }
        public static string RivalPhone(int rival) { return Pick("parts/phone_", RivalNames, rival); }

        private static readonly string[] PersonaNames = { "benchmark", "pocket", "field" };
        /// <summary>A reviewer's face for a score: 7 and up happy, under 5 cross, else (or without a score) calm.</summary>
        public static string Persona(int i, double score = -1)
        {
            return Pick("people/rev_", PersonaNames, i) + (score < 0 ? "" : score >= 7 ? "_happy" : score < 5 ? "_cross" : "");
        }

        private static readonly string[] Callers = { "brightway", "metro", "pocketmart", "cellar", "clearline", "lastcall", "northgate" };
        private static string Caller(string name)
        {
            string n = (name ?? "").ToLowerInvariant();
            foreach (var c in Callers) if (n.Contains(c)) return c;
            return null;
        }
        /// <summary>The caller's face, from the name Core gives ("Metro Mobile").</summary>
        public static string Counterparty(string name) { var c = Caller(name); return c == null ? "icons/stat_buyers" : "people/deal_" + c; }
        public static string CounterpartyEmblem(string name) { var c = Caller(name); return c == null ? "icons/nav_deals" : "people/emblem_" + c; }

        private static readonly Dictionary<string, int> LeadFaces = new Dictionary<string, int>
        {
            { "Ada", 1 }, { "Nia", 1 }, { "Ravi", 2 }, { "Omar", 2 }, { "Mina", 3 }, { "Yuki", 3 }, { "Tomas", 4 }, { "Pavel", 4 }, { "Lena", 5 }, { "Freya", 5 },
            { "Kofi", 6 }, { "Iris", 7 }, { "Sana", 8 }, { "Leila", 8 }, { "Ezra", 9 }, { "Hugo", 9 }, { "Asha", 10 }, { "Bruno", 11 }, { "Dario", 11 }, { "Mei", 12 },
        };
        private static readonly int[] GroupA = { 1, 3, 5, 7, 8, 10, 12 }, GroupB = { 2, 4, 6, 9, 11 };

        private static string LeadKey(int n) { return "people/lead_" + n.ToString("00"); }

        /// <summary>
        /// A lead's face from the name (first or full). Pass one `taken` set while building a list (add hired leads first): when
        /// two names share a face, the second gets the next free one of the same group.
        /// </summary>
        public static string Lead(string name, HashSet<string> taken = null)
        {
            string first = (name ?? "").Split(' ')[0];
            int f;
            if (!LeadFaces.TryGetValue(first, out f)) { int h = 0; foreach (char c in first) h = (h * 31 + c) & 0xFFFF; f = 1 + h % 12; }
            if (taken == null || taken.Add(LeadKey(f))) return LeadKey(f);
            var group = Array.IndexOf(GroupA, f) >= 0 ? GroupA : GroupB;
            int at = Array.IndexOf(group, f);
            for (int i = 1; i < group.Length; i++)
            {
                string k = LeadKey(group[(at + i) % group.Length]);
                if (taken.Add(k)) return k;
            }
            return LeadKey(f);
        }

        // ---------------------------------------------------------------- places and choices

        public static string Facility(int tier) { return T("research/facility_", tier, 5); }
        private static readonly string[] Rooms = { "garage", "workshop", "studio", "tech", "campus" };
        public static string Room(int tier) { return Pick("scenes/room_", Rooms, tier - 1); }
        /// <summary>Lab levels above 6 repeat the six pictures, on a gold tile (<see cref="LabLevelGold"/>).</summary>
        public static string LabLevel(int level) { return "research/lab_level_" + ((Mathf.Max(1, level) - 1) % 6 + 1); }
        public static bool LabLevelGold(int level) { return level > 6; }

        private static readonly string[] VenueNames = { "none", "garage", "booth", "hall", "arena" }, FocusNames = { "free", "panel", "study", "trial" },
            Sizes = { "small", "medium", "large" }, BandNames = { "value", "main", "flagship" }, ExpoNames = { "none", "small", "large" };
        public static string Venue(int i) { return Pick("research/venue_", VenueNames, i); }
        /// <summary>The wide stage picture behind a launch at this venue.</summary>
        public static string VenueStage(int i) { return i <= 1 ? "scenes/set_stage_garage" : i == 2 ? "scenes/set_stage_booth" : "scenes/set_stage_hall"; }
        public static string Focus(int i) { return Pick("research/focus_", FocusNames, i); }
        public static string Loan(int i) { return Pick("research/loan_", Sizes, i); }
        public static string Batch(int i) { return Pick("research/batch_", Sizes, i); }
        public static string Band(int i) { return Pick("parts/band_", BandNames, i); }
        public static string Expo(int i) { return Pick("research/expo_", ExpoNames, i); }
        public static string Ads(double perWeek) { return "research/market_" + (perWeek <= 0 ? "none" : perWeek <= 5000 ? "flyers" : perWeek <= 20000 ? "posters" : "billboards"); }

        // ---------------------------------------------------------------- events and old glyphs

        /// <summary>The picture of an event at toast size (toasts, news). rival: who did it, or -1. Full scenes: <see cref="EventScene"/>.</summary>
        public static string Event(EventKind kind, int rival = -1)
        {
            switch (kind)
            {
                case EventKind.PrototypeReady: return "people/pip_cheer";
                case EventKind.BatchDelivered: return "icons/stat_delivery";
                case EventKind.Launched: return "icons/nav_products";
                case EventKind.RivalLaunched: case EventKind.RivalClone: return rival >= 0 ? Boss(rival) : "icons/nav_market";
                case EventKind.RivalReaction: return rival >= 0 ? Boss(rival, true) : "icons/nav_market";
                case EventKind.OfferNew: case EventKind.OfferClosed: return "icons/nav_deals";
                case EventKind.DilemmaNew: return "icons/act_ask";
                case EventKind.ResearchDone: case EventKind.TierUnlocked: return "icons/nav_research";
                case EventKind.YearEnd: return "icons/calendar";
                case EventKind.ExpoInvite: case EventKind.ExpoAwards: return "icons/trophy_device";
                case EventKind.LowStock: return "icons/stat_stock";
                case EventKind.SoldOut: return "icons/state_soldout";
                case EventKind.OverdraftWarning: case EventKind.Insolvency: case EventKind.Bankrupt: return "research/overdraft";
                case EventKind.FacilityUnlocked: return Facility(2);
                case EventKind.CandidatesRefreshed: case EventKind.DoorKnock: return "icons/nav_company";
                case EventKind.PersonTired: return "icons/energy";
                case EventKind.PersonLevelUp: return "icons/fx_skill";
                case EventKind.TalentDue: return "icons/star";
                case EventKind.PersonLeft: return "people/seat_empty";
                case EventKind.ChapterOpens: case EventKind.EraEnd: return "icons/calendar";
                case EventKind.MustHaveSoon: return "icons/nav_market";
                case EventKind.RivalEnters: return rival >= 0 ? Boss(rival) : "icons/nav_market";
                case EventKind.PhoneDropped: return "icons/state_soldout";
                default: return "icons/news";
            }
        }

        /// <summary>The wide scene of an event, or null when it has none.</summary>
        public static string EventScene(EventKind kind)
        {
            switch (kind)
            {
                case EventKind.PrototypeReady: return "scenes/ev_prototype";
                case EventKind.BatchDelivered: return "scenes/ev_delivery";
                case EventKind.RivalReaction: return "scenes/ev_pricewar";
                case EventKind.RivalClone: return "scenes/ev_clone";
                case EventKind.OfferNew: return "scenes/ev_offer";
                case EventKind.ResearchDone: case EventKind.TierUnlocked: return "scenes/ev_research";
                case EventKind.YearEnd: return "scenes/year_end";
                case EventKind.ExpoInvite: return "scenes/ev_expo";
                case EventKind.ExpoAwards: return "scenes/set_awards";
                case EventKind.SoldOut: return "scenes/ev_soldout";
                case EventKind.OverdraftWarning: case EventKind.Insolvency: return "scenes/ev_moneylow";
                case EventKind.Bankrupt: return "scenes/ev_bankrupt";
                case EventKind.FacilityUnlocked: return "scenes/ev_moving";
                case EventKind.DoorKnock: return "scenes/hire_door";
                case EventKind.TalentDue: return "scenes/ev_talent";
                case EventKind.PhoneDropped: return "scenes/ev_dropped";
                default: return null;
            }
        }

        /// <summary>The picture for a thing that used to be a line icon; null for pure controls (close, back, play, ...), which stay glyphs.</summary>
        public static string Of(IconKind kind)
        {
            switch (kind)
            {
                case IconKind.Home: return "icons/nav_home";
                case IconKind.Bench: return "icons/nav_bench";
                case IconKind.Research: return "icons/nav_research";
                case IconKind.Flask: return "icons/rp";
                case IconKind.Market: return "icons/nav_market";
                case IconKind.Products: return "icons/nav_products";
                case IconKind.Offers: return "icons/nav_deals";
                case IconKind.Company: return "icons/nav_company";
                case IconKind.Finance: return "icons/nav_money";
                case IconKind.Cash: return "icons/cash";
                case IconKind.Bell: case IconKind.Wire: return "icons/news";
                case IconKind.Warn: return "icons/state_warn";
                case IconKind.Heat: return "icons/stat_heat";
                case IconKind.Battery: return "icons/axis_stamina";
                case IconKind.Gear: return "icons/act_settings";
                case IconKind.Save: return "icons/act_save";
                case IconKind.Trophy: return "icons/trophy_device";
                default: return null;
            }
        }
    }
}
