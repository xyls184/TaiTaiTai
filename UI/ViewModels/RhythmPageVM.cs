using Core.Librarys;
using Core.Models.Config;
using Core.Models.Data;
using Core.Servicers.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using UI.Controls;
using UI.Controls.Focus;
using UI.Models;
using UI.Servicers;

namespace UI.ViewModels
{
    public class RhythmPageVM : RhythmPageModel
    {
        private readonly IFocusData _focusData;
        private readonly IAppConfig _appConfig;
        private readonly IInputServicer _inputServicer;
        private readonly IThemeServicer _themeServicer;
        private FocusDayReport _lastReport;
        private bool _disposed;

        public Command RefreshCommand { get; set; }
        public Command ClearSlotSelectionCommand { get; set; }

        public RhythmPageVM(IFocusData focusData, IAppConfig appConfig, IInputServicer inputServicer, IThemeServicer themeServicer)
        {
            _focusData = focusData;
            _appConfig = appConfig;
            _inputServicer = inputServicer;
            _themeServicer = themeServicer;

            RefreshCommand = new Command(new Action<object>(_ => LoadData()));
            ClearSlotSelectionCommand = new Command(new Action<object>(_ => SelectedSlot = null));

            UpdateAdaptiveSwitchBrush();

            PropertyChanged += RhythmPageVM_PropertyChanged;
            _inputServicer.OnKeyUpInput += InputServicer_OnKeyUpInput;
            _themeServicer.OnThemeChanged += ThemeServicer_OnThemeChanged;

            LoadData();
        }

        public override void Dispose()
        {
            _disposed = true;
            PropertyChanged -= RhythmPageVM_PropertyChanged;
            _inputServicer.OnKeyUpInput -= InputServicer_OnKeyUpInput;
            _themeServicer.OnThemeChanged -= ThemeServicer_OnThemeChanged;
            base.Dispose();
        }

        private void ThemeServicer_OnThemeChanged(object sender, EventArgs e)
        {
            Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_disposed) return;
                UpdateAdaptiveSwitchBrush();
            }));
        }

        private void UpdateAdaptiveSwitchBrush()
        {
            var cfg = _appConfig.GetConfig();
            bool isDark = _themeServicer != null ? _themeServicer.IsDarkTheme : (cfg?.General != null && cfg.General.Theme == 1);
            Color themeColor = Color.FromRgb(43, 32, 217);

            if (!string.IsNullOrWhiteSpace(cfg?.General?.ThemeColor))
            {
                try
                {
                    themeColor = (Color)ColorConverter.ConvertFromString(cfg.General.ThemeColor);
                }
                catch { }
            }

            if (Application.Current != null)
            {
                if (Application.Current.TryFindResource("ThemeName") is string tName)
                {
                    isDark = string.Equals(tName, "Dark", StringComparison.OrdinalIgnoreCase);
                }
                if (Application.Current.TryFindResource("ThemeColor") is Color resColor)
                {
                    themeColor = resColor;
                }
            }

            AdaptiveSwitchBrush = FocusFormatHelper.CreateAdaptiveSwitchBrush(themeColor, isDark);
        }

        private void InputServicer_OnKeyUpInput(object sender, System.Windows.Forms.Keys key)
        {
            if (key == System.Windows.Forms.Keys.F5)
            {
                LoadData();
            }
        }

        private void RhythmPageVM_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(Date))
            {
                SelectedSlot = null;
                LoadData();
            }
            else if (e.PropertyName == nameof(SelectedSlot))
            {
                UpdateDetailStrip();
            }
        }

        private FocusConfigModel EnsureFocusConfig()
        {
            var cfg = _appConfig.GetConfig();
            if (cfg.Focus == null)
            {
                cfg.Focus = new FocusConfigModel();
            }
            if (cfg.Focus.PinnedKeys == null)
            {
                cfg.Focus.PinnedKeys = new List<string>();
            }
            if (cfg.Focus.IgnoredKeys == null)
            {
                cfg.Focus.IgnoredKeys = new List<string>();
            }
            return cfg.Focus;
        }

        private void LoadData()
        {
            var fc = EnsureFocusConfig();
            var options = new FocusQueryOptions
            {
                TopX = fc.TopX,
                RankMode = fc.RankMode,
                HyperfocusMinutes = fc.HyperfocusMinutes,
                MergeGapSeconds = fc.MergeGapSeconds,
                FilterInternalPages = fc.FilterInternalPages,
                PinnedKeys = new List<string>(fc.PinnedKeys),
                IgnoredKeys = new List<string>(fc.IgnoredKeys)
            };

            DateTime targetDate = Date;
            IsLoading = true;

            Task.Run(() =>
            {
                FocusDayReport report = null;
                try
                {
                    report = _focusData.AnalyzeDay(targetDate, options);
                }
                catch (Exception ex)
                {
                    Logger.Error($"RhythmPageVM AnalyzeDay error: {ex}");
                }

                Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (_disposed) return;
                    ApplyReport(report);
                    IsLoading = false;
                }));
            });
        }

        private void ApplyReport(FocusDayReport report)
        {
            _lastReport = report;
            if (report == null || !report.HasData)
            {
                HasData = false;
                RhythmEvents = new List<FocusRhythmEvent>();
                SwitchTimestamps = new List<DateTime>();
                RangeHeaderText = "--";
                FragBuckets = new List<FocusFragBucketModel>();
                PingPongList = new List<FocusPingPongCardModel>();
                UpdateDetailStrip();
                return;
            }

            HasData = true;
            RhythmEvents = report.RhythmEvents ?? new List<FocusRhythmEvent>();
            SwitchTimestamps = report.SwitchTimestamps ?? new List<DateTime>();

            string minStr = FocusFormatHelper.FormatShortDuration(report.MinSessionSeconds);
            string maxStr = FocusFormatHelper.FormatShortDuration(report.MaxStreakSeconds);
            RangeHeaderText = $"{minStr} – {maxStr}";

            var ppList = report.PingPongStats ?? new List<FocusPingPongStat>();
            int maxRounds = ppList.Count > 0 ? Math.Max(1, ppList.Max(p => p.RoundTrips)) : 1;
            PingPongList = ppList.Select(p => new FocusPingPongCardModel
            {
                ItemAName = p.ItemAName,
                ItemAIconFile = p.ItemAIconFile,
                ItemAHasValidIcon = FocusFormatHelper.HasValidIconFile(p.ItemAIconFile),
                ItemAIsWeb = p.ItemAIsWeb,
                ItemBName = p.ItemBName,
                ItemBIconFile = p.ItemBIconFile,
                ItemBHasValidIcon = FocusFormatHelper.HasValidIconFile(p.ItemBIconFile),
                ItemBIsWeb = p.ItemBIsWeb,
                RoundTrips = p.RoundTrips,
                BarRatio = Math.Max(0.08, (double)p.RoundTrips / maxRounds),
                SummaryText = $"{p.RoundTrips} 轮 · {FocusFormatHelper.FormatShortDuration(p.TotalSeconds)}"
            }).ToList();

            UpdateDetailStrip();
        }

        private void UpdateDetailStrip()
        {
            if (_lastReport == null || !_lastReport.HasData)
            {
                DetailScopeTitle = "全天";
                DetailMetaText = "0 次专注 · 0 次切屏";
                DetailRangeText = "--";
                FragBuckets = new List<FocusFragBucketModel>();
                WebRoamingText = "跨站漫游 0 次";
                return;
            }

            var slot = SelectedSlot;
            if (slot != null)
            {
                var slotEvents = (_lastReport.RhythmEvents ?? new List<FocusRhythmEvent>())
                    .Where(e =>
                    {
                        int m = e.StartTime.Hour * 60 + e.StartTime.Minute;
                        return m >= slot.StartMinute && m < slot.EndMinute;
                    })
                    .ToList();

                int slotSwitches = (_lastReport.SwitchTimestamps ?? new List<DateTime>())
                    .Count(ts =>
                    {
                        int m = ts.Hour * 60 + ts.Minute;
                        return m >= slot.StartMinute && m < slot.EndMinute;
                    });

                int u30 = 0, s30To3m = 0, m3To25m = 0, o25m = 0;
                int minSec = int.MaxValue;
                int maxSec = 0;
                foreach (var ev in slotEvents)
                {
                    int d = ev.DurationSeconds;
                    if (d < minSec) minSec = d;
                    if (d > maxSec) maxSec = d;

                    if (d < 30) u30++;
                    else if (d < 180) s30To3m++;
                    else if (d < 1500) m3To25m++;
                    else o25m++;
                }

                DetailScopeTitle = slot.Label;
                DetailMetaText = $"{slotEvents.Count} 次专注 · {slotSwitches} 次切屏";
                DetailRangeText = slotEvents.Count > 0
                    ? $"最短 {FocusFormatHelper.FormatShortDuration(minSec)} · 最长 {FocusFormatHelper.FormatShortDuration(maxSec)}"
                    : "该时段无专注记录";

                FragBuckets = BuildBuckets(u30, s30To3m, m3To25m, o25m);

                var slotWebs = (_lastReport.WebVisitPoints ?? new List<FocusWebVisitPoint>())
                    .Where(w =>
                    {
                        int m = w.StartTime.Hour * 60 + w.StartTime.Minute;
                        return m >= slot.StartMinute && m < slot.EndMinute;
                    })
                    .OrderBy(w => w.StartTime)
                    .ToList();

                ComputeSlotWebStats(slotWebs, out int distinctDomains, out int max15m, out int rabbitHoles);
                WebRoamingText = max15m > 0
                    ? $"独立域名 {distinctDomains} 个 · 15m峰值 {max15m} 域 · 漫游 {rabbitHoles} 次"
                    : "该时段暂无跨站漫游";
            }
            else
            {
                DetailScopeTitle = "全天";
                DetailMetaText = $"{_lastReport.TotalSessionCount} 次专注 · {_lastReport.TotalSwitches} 次切屏";
                DetailRangeText = $"最短 {FocusFormatHelper.FormatShortDuration(_lastReport.MinSessionSeconds)} · 最长 {FocusFormatHelper.FormatShortDuration(_lastReport.MaxStreakSeconds)}";

                FragBuckets = BuildBuckets(
                    _lastReport.FragUnder30sCount,
                    _lastReport.Frag30sTo3mCount,
                    _lastReport.Frag3mTo25mCount,
                    _lastReport.FragOver25mCount);

                WebRoamingText = _lastReport.WebMaxDistinctDomainsIn15Min > 0
                    ? $"15m峰值 {_lastReport.WebMaxDistinctDomainsIn15Min} 域 · 高频漫游 {_lastReport.WebRabbitHoleCount} 次"
                    : "当日未触发高频跨站漫游";
            }
        }

        private static void ComputeSlotWebStats(List<FocusWebVisitPoint> seq, out int distinctDomains, out int maxDistinctIn15Min, out int rabbitHoles)
        {
            distinctDomains = 0;
            maxDistinctIn15Min = 0;
            rabbitHoles = 0;
            if (seq == null || seq.Count == 0) return;

            distinctDomains = seq.Select(x => x.SiteId).Distinct().Count();
            var counts = new Dictionary<int, int>();
            int left = 0;
            DateTime lastEnd = DateTime.MinValue;

            for (int right = 0; right < seq.Count; right++)
            {
                int sid = seq[right].SiteId;
                counts[sid] = counts.TryGetValue(sid, out int c) ? c + 1 : 1;

                while ((seq[right].StartTime - seq[left].StartTime).TotalMinutes > 15)
                {
                    int lid = seq[left].SiteId;
                    if (counts[lid] <= 1) counts.Remove(lid);
                    else counts[lid]--;
                    left++;
                }

                if (counts.Count > maxDistinctIn15Min)
                {
                    maxDistinctIn15Min = counts.Count;
                }
                if (counts.Count >= 5 && seq[left].StartTime >= lastEnd)
                {
                    rabbitHoles++;
                    lastEnd = seq[right].StartTime;
                }
            }
        }

        private static List<FocusFragBucketModel> BuildBuckets(int u30, int s30To3m, int m3To25m, int o25m)
        {
            int total = u30 + s30To3m + m3To25m + o25m;
            int denom = Math.Max(1, total);
            return new List<FocusFragBucketModel>
            {
                CreateBucket("< 30s", u30, denom, total),
                CreateBucket("30s – 3m", s30To3m, denom, total),
                CreateBucket("3m – 25m", m3To25m, denom, total),
                CreateBucket("> 25m", o25m, denom, total)
            };
        }

        private static FocusFragBucketModel CreateBucket(string label, int count, int denom, int total)
        {
            double ratio = total > 0 ? (double)count / denom : 0;
            int pct = total > 0 ? (int)Math.Round(ratio * 100.0) : 0;
            return new FocusFragBucketModel
            {
                Label = label,
                Count = count,
                PercentNumber = pct.ToString(),
                PercentText = $"{pct}%",
                BarRatio = count > 0 ? Math.Max(0.05, ratio) : 0
            };
        }
    }
}
