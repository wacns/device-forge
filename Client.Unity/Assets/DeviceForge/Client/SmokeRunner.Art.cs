using System;
using System.Collections.Generic;
using DeviceForge.Client.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client
{
    /// <summary>
    /// The scripted run's picture and word checks (docs/VISUAL.md §1.4, §1.5): every picture of the asset list is in the build, no
    /// screen asked for one that is not, and no phone screen shows more words than its limit (a warning, not a failure).
    /// </summary>
    public sealed partial class SmokeRunner
    {
        // docs/VISUAL.md §2, by group
        private static readonly Dictionary<string, string> ArtList = new Dictionary<string, string>
        {
            { "icons", "act_ask act_auto act_compare act_copy act_remove act_restock act_rotate act_save act_settings act_sound act_undo axis_build axis_features axis_perf "
                + "axis_screen axis_stamina calendar cash fx_loyalty fx_morale fx_nothing fx_reputation fx_skill goal nav_bench nav_company nav_deals nav_home nav_market "
                + "nav_money nav_products nav_research news rp star stat_appeal stat_buyers stat_cost stat_delivery stat_heat stat_price stat_profit stat_reach "
                + "stat_sales stat_score stat_share stat_space stat_stock stat_time stat_weight state_bad state_lock state_new state_ok state_soldout state_warn "
                + "trophy_device trophy_innovator trophy_value wait" },
            { "parts", "audio band_flagship band_main band_value board_antenna board_base board_hotspot board_keys board_socket board_waste cell_tile cells_t1 cells_t2 "
                + "cells_t3 cells_t4 choice_battery choice_screen clock_fast clock_slow display_t1 display_t2 display_t3 display_t4 display_t5 input_compact input_full "
                + "input_slider ir part_unknown phone_back phone_echoline phone_exploded phone_kobbel phone_unfinished phone_vantine preset_brick preset_everyday "
                + "preset_slim radio_t1 radio_t2 radio_t3 radio_t4 radio_t5 shell_shine shell_tint size_height size_screen size_thick size_width soc_t1 soc_t2 soc_t3 "
                + "soc_t4 soc_t5 soc_t6 vibration" },
            { "people", "boss_echoline boss_echoline_angry boss_kobbel boss_kobbel_angry boss_vantine boss_vantine_angry deal_brightway deal_cellar deal_clearline "
                + "deal_lastcall deal_metro deal_northgate deal_pocketmart emblem_brightway emblem_cellar emblem_clearline emblem_echoline emblem_kobbel emblem_lastcall "
                + "emblem_metro emblem_northgate emblem_pocketmart emblem_vantine engineer_1 engineer_2 founder hand_drag hand_tap lead_01 lead_02 lead_03 lead_04 "
                + "lead_05 lead_06 lead_07 lead_08 lead_09 lead_10 lead_11 lead_12 pip_cheer pip_happy pip_point pip_sad pip_sleep pip_think pip_wave pip_work "
                + "pip_worried pip_wow rev_benchmark rev_benchmark_cross rev_benchmark_happy rev_field rev_field_cross rev_field_happy rev_pocket rev_pocket_cross "
                + "rev_pocket_happy seat_empty" },
            { "research", "assembly_t1 assembly_t2 assembly_t3 assembly_t4 assembly_t5 batch_large batch_medium batch_small bay_busy bay_done bay_idle expo_large expo_none "
                + "expo_small facility_1 facility_2 facility_3 facility_4 facility_5 focus_free focus_panel focus_study focus_trial future_assembly future_cells "
                + "future_display future_process future_radio future_silicon lab_level_1 lab_level_2 lab_level_3 lab_level_4 lab_level_5 lab_level_6 ledger loan_investor "
                + "loan_large loan_medium loan_small market_billboards market_flyers market_none market_posters overdraft process_t1 process_t2 process_t3 process_t4 "
                + "surcharge track_assembly track_cells track_display track_process track_radio track_silicon venue_arena venue_booth venue_garage venue_hall venue_none" },
            { "scenes", "bg_bench bg_company bg_deals bg_market bg_money bg_products bg_research bg_sheet card_badchargers card_cellsale card_coldtest card_colourtalk "
                + "card_crunchrequest card_defectstory card_exampromo card_filmcrew card_joboffer card_lostphone card_museumshelf card_olderhands card_partsjam "
                + "card_pocketgame card_radiojingle card_takeback card_tunecraze empty_deals empty_products empty_sales empty_saves end_great end_quiet ev_bankrupt "
                + "ev_clone ev_delivery ev_expo ev_holiday ev_moneylow ev_moving ev_offer ev_pricewar ev_prototype ev_research ev_soldout room_campus room_garage "
                + "room_studio room_tech room_workshop set_awards set_curtain set_envelope set_plinth set_stage_booth set_stage_garage set_stage_hall title year_end" },
        };

        /// <summary>Loads every picture of the list once. What is not there also ends up in Art.Missing.</summary>
        private void CheckArt()
        {
            int n = 0, gone = 0;
            foreach (var kv in ArtList)
                foreach (var name in kv.Value.Split(' '))
                {
                    n++;
                    if (Art.Tex(kv.Key + "/" + name) == null) gone++;
                }
            Check(gone == 0, "art: " + (n - gone) + " of " + n + " pictures are in the build");
        }

        private sealed class WordCount { public string Shot; public int Words, Limit; }
        private readonly List<WordCount> _words = new List<WordCount>();

        /// <summary>Counts the words of what is on screen on a phone at 100%. Numbers and their units do not count.</summary>
        private void CountWords(string shot, List<VisualElement> scopes, bool sheet)
        {
            if (!Layout.Compact || Layout.UserScale != 100) return;
            int words = 0;
            foreach (var s in scopes) if (s != null && s.panel != null) Words(s, new Rect(0, 0, Layout.Canvas.x, Layout.Canvas.y), ref words);
            int limit = sheet ? 60 : shot.IndexOf("home", StringComparison.Ordinal) >= 0 ? 25 : 40;
            _words.Add(new WordCount { Shot = shot, Words = words, Limit = limit });
        }

        private static void Words(VisualElement e, Rect clip, ref int words)
        {
            var rs = e.resolvedStyle;
            if (rs.display == DisplayStyle.None || rs.visibility == Visibility.Hidden || rs.opacity < 0.05f || e.name == "rail") return;   // the rail is always there: not counted
            var wb = e.worldBound;
            var t = e as TextElement;
            if (t != null && !string.IsNullOrEmpty(t.text) && wb.Overlaps(clip) && clip.Contains(wb.center))
                foreach (var w in t.text.Split(' ', '\n'))
                {
                    int letters = 0; bool digit = false;
                    foreach (char c in w) { if (char.IsLetter(c)) letters++; digit |= char.IsDigit(c); }
                    if (letters > 1 && !digit) words++;
                }
            if (rs.overflow == Overflow.Hidden) clip = Rect.MinMaxRect(Mathf.Max(clip.xMin, wb.xMin), Mathf.Max(clip.yMin, wb.yMin), Mathf.Min(clip.xMax, wb.xMax), Mathf.Min(clip.yMax, wb.yMax));
            if (clip.width <= 0 || clip.height <= 0) return;
            for (int i = 0; i < e.hierarchy.childCount; i++) Words(e.hierarchy[i], clip, ref words);
        }

        private string WordsJson()
        {
            var sb = new System.Text.StringBuilder();
            _words.Sort((a, b) => (b.Words - b.Limit).CompareTo(a.Words - a.Limit));
            foreach (var w in _words)
                if (w.Words > w.Limit) sb.Append(sb.Length > 0 ? ",\n    " : "\n    ").Append("{\"shot\": ").Append(LayoutAudit.Json(w.Shot)).Append(", \"words\": ").Append(w.Words).Append(", \"limit\": ").Append(w.Limit).Append("}");
            return sb.ToString();
        }

        private static string MissingJson()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var k in Art.Missing) sb.Append(sb.Length > 0 ? ", " : "").Append(LayoutAudit.Json(k));
            return sb.ToString();
        }
    }
}
