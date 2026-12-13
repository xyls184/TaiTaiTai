using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Core.Models.Data
{
    public enum FocusEndReason
    {
        Switch = 0,
        Sleep = 1,
        Exit = 2
    }

    public class FocusQueryOptions
    {
        public int TopX { get; set; } = 3;
        public int RankMode { get; set; } = 0; // 0 = TotalDuration, 1 = MaxStreak
        public int HyperfocusMinutes { get; set; } = 90;
        public int MergeGapSeconds { get; set; } = 5;
        public bool FilterInternalPages { get; set; } = true;
        public bool IgnoreCategoryColor { get; set; } = false;
        public List<string> PinnedKeys { get; set; } = new List<string>();
        public List<string> IgnoredKeys { get; set; } = new List<string>();
    }

    public class FocusSelectableItem
    {
        public string ItemKey { get; set; }
        public string DisplayName { get; set; }
        public string SubLabel { get; set; }
        public bool IsWeb { get; set; }
        public string IconFile { get; set; }
        public bool IsPinned { get; set; }
        public bool IsIgnored { get; set; }
        public int DaySeconds { get; set; }
        public int HistorySeconds { get; set; }
    }

    public class FocusCategoryLegendItem
    {
        public string Name { get; set; }
        public string ColorHex { get; set; }
    }

    public class FocusLaneInfo
    {
        public int LaneIndex { get; set; }
        public string ItemKey { get; set; }
        public string DisplayName { get; set; }
        public string CategoryName { get; set; }
        public bool IsOther { get; set; }
        public bool IsWeb { get; set; }
        public bool IsPinned { get; set; }
        public string ColorHex { get; set; }
        public int TotalSeconds { get; set; }
        public int MaxStreakSeconds { get; set; }
        public int SessionCount { get; set; }
    }

    public class FocusTimelineSegment
    {
        public string ItemKey { get; set; }
        public string DisplayName { get; set; }
        public string CategoryName { get; set; }
        public string CategoryColorHex { get; set; }
        public bool IsWeb { get; set; }
        public int LaneIndex { get; set; }
        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }
        public int DurationSeconds { get; set; }
        public bool IsHyperfocus { get; set; }
        public string ColorHex { get; set; }
    }

    public class FocusItemStat
    {
        public string ItemKey { get; set; }
        public string DisplayName { get; set; }
        public string SubLabel { get; set; }
        public bool IsWeb { get; set; }
        public string IconFile { get; set; }
        public int TotalSeconds { get; set; }
        public int MaxStreakSeconds { get; set; }
        public int MedianSeconds { get; set; }
        public int SessionCount { get; set; }
        public double EffectiveFocusRate { get; set; }
        public bool IsPinned { get; set; }
        public bool IsIgnored { get; set; }
    }

    public class FocusPingPongStat
    {
        public string ItemAKey { get; set; }
        public string ItemAName { get; set; }
        public string ItemAIconFile { get; set; }
        public bool ItemAIsWeb { get; set; }
        public string ItemBKey { get; set; }
        public string ItemBName { get; set; }
        public string ItemBIconFile { get; set; }
        public bool ItemBIsWeb { get; set; }
        public int RoundTrips { get; set; }
        public int TotalSwitches { get; set; }
        public int TotalSeconds { get; set; }
    }

    public class FocusRhythmEvent
    {
        public DateTime StartTime { get; set; }
        public int DurationSeconds { get; set; }
    }

    public class FocusWebVisitPoint
    {
        public DateTime StartTime { get; set; }
        public int SiteId { get; set; }
    }

    public class FocusHourlyStat
    {
        public int Hour { get; set; }
        public bool HasData { get; set; }
        public int SessionCount { get; set; }
        public int MinSeconds { get; set; }
        public int MaxSeconds { get; set; }
        public int MedianSeconds { get; set; }
        public double AvgSeconds { get; set; }
        public int TotalSeconds { get; set; }
        public int Switches { get; set; }
        public int FragUnder30s { get; set; }
        public int Frag30sTo3m { get; set; }
        public int Frag3mTo25m { get; set; }
        public int FragOver25m { get; set; }
        public int WebDistinctDomains { get; set; }
        public int WebMaxDistinctIn15Min { get; set; }
        public int WebRabbitHoleCount { get; set; }
    }

    public class FocusHyperfocusEvent
    {
        public string ItemKey { get; set; }
        public string DisplayName { get; set; }
        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }
        public int DurationSeconds { get; set; }
    }

    public class FocusDayReport
    {
        public DateTime Date { get; set; }
        public bool HasData { get; set; }
        public DateTime WindowStart { get; set; }
        public DateTime WindowEnd { get; set; }

        public List<FocusLaneInfo> Lanes { get; set; } = new List<FocusLaneInfo>();
        public List<FocusTimelineSegment> Segments { get; set; } = new List<FocusTimelineSegment>();
        public List<FocusCategoryLegendItem> CategoryLegends { get; set; } = new List<FocusCategoryLegendItem>();

        public int TotalActiveSeconds { get; set; }
        public int MaxStreakSeconds { get; set; }
        public string MaxStreakItemName { get; set; } = "--";
        public string MaxStreakRangeText { get; set; } = "--";

        public int MinSessionSeconds { get; set; }
        public int MedianSessionSeconds { get; set; }
        public int P90SessionSeconds { get; set; }
        public int TotalSessionCount { get; set; }

        public int FragUnder30sCount { get; set; }
        public int FragUnder30sSeconds { get; set; }
        public int Frag30sTo3mCount { get; set; }
        public int Frag3mTo25mCount { get; set; }
        public int FragOver25mCount { get; set; }
        public int EffectiveFocusSeconds { get; set; }

        public int TotalSwitches { get; set; }
        public double AvgSwitchesPerActiveHour { get; set; }
        public int[] HourlySwitches { get; set; } = new int[24];
        public double[] HourlyAvgSessionSeconds { get; set; } = new double[24];
        public FocusHourlyStat[] HourlyStats { get; set; } = CreateEmptyHourlyStats();
        public List<FocusRhythmEvent> RhythmEvents { get; set; } = new List<FocusRhythmEvent>();
        public List<DateTime> SwitchTimestamps { get; set; } = new List<DateTime>();
        public List<FocusWebVisitPoint> WebVisitPoints { get; set; } = new List<FocusWebVisitPoint>();

        public List<FocusHyperfocusEvent> HyperfocusEvents { get; set; } = new List<FocusHyperfocusEvent>();
        public List<FocusPingPongStat> PingPongStats { get; set; } = new List<FocusPingPongStat>();
        public List<FocusItemStat> ItemStats { get; set; } = new List<FocusItemStat>();
        public List<FocusItemStat> IgnoredItemStats { get; set; } = new List<FocusItemStat>();
        public List<FocusSelectableItem> AvailableItems { get; set; } = new List<FocusSelectableItem>();

        public int LateNightActiveSeconds { get; set; }
        public int LateNightMaxStreakSeconds { get; set; }

        public int WebRabbitHoleCount { get; set; }
        public int WebMaxDistinctDomainsIn15Min { get; set; }

        public static FocusHourlyStat[] CreateEmptyHourlyStats()
        {
            var stats = new FocusHourlyStat[24];
            for (int h = 0; h < 24; h++)
            {
                stats[h] = new FocusHourlyStat { Hour = h };
            }
            return stats;
        }
    }
}
