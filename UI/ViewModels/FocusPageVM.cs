using Core.Librarys;
using Core.Models.Config;
using Core.Models.Data;
using Core.Servicers.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using UI.Controls;
using UI.Controls.Charts.Model;
using UI.Controls.Select;
using UI.Models;
using UI.Servicers;

namespace UI.ViewModels
{
    public class FocusPageVM : FocusPageModel
    {
        private readonly IFocusData _focusData;
        private readonly IAppConfig _appConfig;
        private readonly IInputServicer _inputServicer;

        private bool _isInitializing = true;
        private List<FocusSelectableItem> _allAvailableItems = new List<FocusSelectableItem>();

        public Command RefreshCommand { get; set; }
        public Command ToggleFilterPanelCommand { get; set; }
        public Command TogglePinCommand { get; set; }
        public Command ToggleIgnoreCommand { get; set; }
        public Command ClearIgnoredCommand { get; set; }

        public List<SelectItemModel> TopXOptions { get; } = new List<SelectItemModel>
        {
            new SelectItemModel { Id = 2, Name = "前 2 项 + 其他" },
            new SelectItemModel { Id = 3, Name = "前 3 项 + 其他" },
            new SelectItemModel { Id = 4, Name = "前 4 项 + 其他" },
            new SelectItemModel { Id = 5, Name = "前 5 项 + 其他" },
            new SelectItemModel { Id = 6, Name = "前 6 项 + 其他" },
            new SelectItemModel { Id = 8, Name = "前 8 项 + 其他" }
        };

        public List<SelectItemModel> RankModeOptions { get; } = new List<SelectItemModel>
        {
            new SelectItemModel { Id = 0, Name = "按累计时长" },
            new SelectItemModel { Id = 1, Name = "按单次最长" }
        };

        public List<SelectItemModel> TimeRangeModeOptions { get; } = new List<SelectItemModel>
        {
            new SelectItemModel { Id = 1, Name = "仅活跃时段" },
            new SelectItemModel { Id = 0, Name = "全天 24 小时" }
        };

        public List<SelectItemModel> HyperfocusOptions { get; } = new List<SelectItemModel>
        {
            new SelectItemModel { Id = 45, Name = "超聚焦 ≥ 45 分钟" },
            new SelectItemModel { Id = 60, Name = "超聚焦 ≥ 60 分钟" },
            new SelectItemModel { Id = 90, Name = "超聚焦 ≥ 90 分钟" },
            new SelectItemModel { Id = 120, Name = "超聚焦 ≥ 120 分钟" }
        };

        public FocusPageVM(IFocusData focusData, IAppConfig appConfig, IInputServicer inputServicer)
        {
            _focusData = focusData;
            _appConfig = appConfig;
            _inputServicer = inputServicer;

            RefreshCommand = new Command(new Action<object>(_ => LoadData()));
            ToggleFilterPanelCommand = new Command(new Action<object>(_ => IsFilterPanelOpen = !IsFilterPanelOpen));
            TogglePinCommand = new Command(new Action<object>(OnTogglePin));
            ToggleIgnoreCommand = new Command(new Action<object>(OnToggleIgnore));
            ClearIgnoredCommand = new Command(new Action<object>(OnClearIgnored));

            InitFromConfig();
            PropertyChanged += FocusPageVM_PropertyChanged;
            _inputServicer.OnKeyUpInput += InputServicer_OnKeyUpInput;

            LoadData();
        }

        public override void Dispose()
        {
            PropertyChanged -= FocusPageVM_PropertyChanged;
            _inputServicer.OnKeyUpInput -= InputServicer_OnKeyUpInput;
            base.Dispose();
        }

        private void InputServicer_OnKeyUpInput(object sender, System.Windows.Forms.Keys key)
        {
            if (key == System.Windows.Forms.Keys.F5)
            {
                LoadData();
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

        private void InitFromConfig()
        {
            _isInitializing = true;
            var fc = EnsureFocusConfig();

            SelectedTopX = TopXOptions.FirstOrDefault(o => o.Id == fc.TopX) ?? TopXOptions[1];
            SelectedRankMode = RankModeOptions.FirstOrDefault(o => o.Id == fc.RankMode) ?? RankModeOptions[0];
            SelectedTimeRangeMode = TimeRangeModeOptions.FirstOrDefault(o => o.Id == (fc.ShowActiveRangeOnly ? 1 : 0)) ?? TimeRangeModeOptions[0];
            SelectedHyperfocusThreshold = HyperfocusOptions.FirstOrDefault(o => o.Id == fc.HyperfocusMinutes) ?? HyperfocusOptions[2];
            FilterInternalPages = fc.FilterInternalPages;
            ShowActiveRangeOnly = fc.ShowActiveRangeOnly;
            _isInitializing = false;
        }

        private void FocusPageVM_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (_isInitializing) return;

            if (e.PropertyName == nameof(FilterSearchText))
            {
                RefreshPickerList();
                return;
            }

            if (e.PropertyName == nameof(Date))
            {
                LoadData();
                return;
            }

            if (e.PropertyName == nameof(SelectedTopX)
                || e.PropertyName == nameof(SelectedRankMode)
                || e.PropertyName == nameof(SelectedTimeRangeMode)
                || e.PropertyName == nameof(SelectedHyperfocusThreshold)
                || e.PropertyName == nameof(FilterInternalPages))
            {
                SaveControlsToConfig();
                LoadData();
            }
        }

        private void SaveControlsToConfig()
        {
            var fc = EnsureFocusConfig();
            if (SelectedTopX != null) fc.TopX = SelectedTopX.Id;
            if (SelectedRankMode != null) fc.RankMode = SelectedRankMode.Id;
            if (SelectedTimeRangeMode != null)
            {
                fc.ShowActiveRangeOnly = SelectedTimeRangeMode.Id == 1;
                ShowActiveRangeOnly = fc.ShowActiveRangeOnly;
            }
            if (SelectedHyperfocusThreshold != null) fc.HyperfocusMinutes = SelectedHyperfocusThreshold.Id;
            fc.FilterInternalPages = FilterInternalPages;
            _appConfig.Save();
        }

        private void OnTogglePin(object obj)
        {
            string key = obj as string;
            if (string.IsNullOrWhiteSpace(key)) return;

            var fc = EnsureFocusConfig();
            int existing = fc.PinnedKeys.FindIndex(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
            if (existing >= 0)
            {
                fc.PinnedKeys.RemoveAt(existing);
            }
            else
            {
                fc.IgnoredKeys.RemoveAll(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
                fc.PinnedKeys.Add(key);
            }
            _appConfig.Save();
            LoadData();
        }

        private void OnToggleIgnore(object obj)
        {
            string key = obj as string;
            if (string.IsNullOrWhiteSpace(key)) return;

            var fc = EnsureFocusConfig();
            int existing = fc.IgnoredKeys.FindIndex(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
            if (existing >= 0)
            {
                fc.IgnoredKeys.RemoveAt(existing);
            }
            else
            {
                fc.PinnedKeys.RemoveAll(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
                fc.IgnoredKeys.Add(key);
            }
            _appConfig.Save();
            LoadData();
        }

        private void OnClearIgnored(object obj)
        {
            var fc = EnsureFocusConfig();
            if (fc.IgnoredKeys.Count == 0) return;
            fc.IgnoredKeys.Clear();
            _appConfig.Save();
            LoadData();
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
                    Logger.Error($"FocusPageVM AnalyzeDay error: {ex}");
                }

                Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
                {
                    ApplyReport(report, options);
                    IsLoading = false;
                }));
            });
        }

        private void ApplyReport(FocusDayReport report, FocusQueryOptions options)
        {
            if (report == null)
            {
                HasData = false;
                Lanes = new List<FocusLaneInfo>();
                Segments = new List<FocusTimelineSegment>();
                return;
            }

            _allAvailableItems = report.AvailableItems ?? new List<FocusSelectableItem>();
            int pinnedCount = options.PinnedKeys.Count;
            int ignoredCount = options.IgnoredKeys.Count;
            FilterBadgeText = $"已置顶 {pinnedCount} · 已屏蔽 {ignoredCount}";

            PinnedChips = _allAvailableItems.Where(i => i.IsPinned).Select(ToRowModel).ToList();
            IgnoredChips = _allAvailableItems.Where(i => i.IsIgnored).Select(ToRowModel).ToList();
            RefreshPickerList();

            HasData = report.HasData;
            WindowStart = report.WindowStart;
            WindowEnd = report.WindowEnd;
            Lanes = report.Lanes;
            Segments = report.Segments;

            if (!report.HasData)
            {
                MaxStreakText = "--";
                MaxStreakSubText = "当日暂无足够流水记录（新安装的记录将从此开始累积）";
                MedianSessionText = "--";
                FragmentSubText = "--";
                SwitchCountText = "0";
                SwitchSubText = "每活跃小时 0 次";
                HyperfocusCountText = "0";
                LateNightSubText = "深夜无活跃";
                SwimlaneSummaryText = "";
                FragBarSummaryText = "--";
                WebRabbitHoleText = "网页兔子洞：当日暂无记录";
                ItemStats = new List<FocusItemRowModel>();
                PingPongList = new List<FocusPingPongRowModel>();
                HourlySwitchBars = BuildHourlyBars(new int[24]);
                HourlyFocusDurationChart = BuildHourlyDurationChart(new double[24]);
                return;
            }

            MaxStreakText = Time.ToString(report.MaxStreakSeconds);
            MaxStreakSubText = $"{report.MaxStreakItemName}（{report.MaxStreakRangeText}）";
            MedianSessionText = Time.ToString(report.MedianSessionSeconds);

            int totalSegs = Math.Max(1, report.TotalSessionCount);
            int fragPct = (int)Math.Round(report.FragUnder30sCount * 100.0 / totalSegs);
            FragmentSubText = $"<30秒碎片 {report.FragUnder30sCount} 次 ({fragPct}%)";

            SwitchCountText = report.TotalSwitches.ToString();
            SwitchSubText = $"活跃小时均值 {report.AvgSwitchesPerActiveHour} 次/时";

            HyperfocusCountText = $"{report.HyperfocusEvents.Count} 次";
            LateNightSubText = report.LateNightActiveSeconds > 0
                ? $"深夜 23~04点活跃 {Time.ToString(report.LateNightActiveSeconds)}"
                : "深夜时段无活跃";

            SwimlaneSummaryText = $"有效总计 {Time.ToString(report.TotalActiveSeconds)} · 共 {report.TotalSessionCount} 段专注 · P90 {Time.ToString(report.P90SessionSeconds)}";
            FragBarSummaryText = $"<30s: {report.FragUnder30sCount} 次  |  30s~3m: {report.Frag30sTo3mCount} 次  |  3m~25m: {report.Frag3mTo25mCount} 次  |  >25m: {report.FragOver25mCount} 次";

            WebRabbitHoleText = report.WebMaxDistinctDomainsIn15Min > 0
                ? $"15分钟内最多跨 {report.WebMaxDistinctDomainsIn15Min} 个不同域名 · 高频漫游(≥5域/15m) {report.WebRabbitHoleCount} 次"
                : "网页兔子洞：当日未触发高频跨站漫游";

            ItemStats = report.ItemStats.Select(s => new FocusItemRowModel
            {
                ItemKey = s.ItemKey,
                DisplayName = s.DisplayName,
                SubLabel = s.SubLabel,
                TypeLabel = s.IsWeb ? "域名" : "软件",
                IsWeb = s.IsWeb,
                IconFile = s.IconFile,
                TotalText = Time.ToString(s.TotalSeconds),
                MaxStreakText = Time.ToString(s.MaxStreakSeconds),
                MedianText = Time.ToString(s.MedianSeconds),
                SessionCount = s.SessionCount,
                IsPinned = s.IsPinned,
                IsIgnored = false
            }).ToList();

            PingPongList = report.PingPongStats.Select(p => new FocusPingPongRowModel
            {
                PairText = $"{p.ItemAName} ↔ {p.ItemBName}",
                DetailText = $"往返 {p.RoundTrips} 轮（切换 {p.TotalSwitches} 次 · 累计 {Time.ToString(p.TotalSeconds)}）"
            }).ToList();

            HourlySwitchBars = BuildHourlyBars(report.HourlySwitches);
            HourlyFocusDurationChart = BuildHourlyDurationChart(report.HourlyAvgSessionSeconds);
        }

        private void RefreshPickerList()
        {
            string q = (FilterSearchText ?? string.Empty).Trim();
            IEnumerable<FocusSelectableItem> query = _allAvailableItems;
            if (!string.IsNullOrEmpty(q))
            {
                query = query.Where(i =>
                    (!string.IsNullOrEmpty(i.DisplayName) && i.DisplayName.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
                    || (!string.IsNullOrEmpty(i.SubLabel) && i.SubLabel.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0));
            }
            PickerItems = query.Take(24).Select(ToRowModel).ToList();
        }

        private static FocusItemRowModel ToRowModel(FocusSelectableItem item)
        {
            return new FocusItemRowModel
            {
                ItemKey = item.ItemKey,
                DisplayName = item.DisplayName,
                SubLabel = item.SubLabel,
                TypeLabel = item.IsWeb ? "域名" : "软件",
                IsWeb = item.IsWeb,
                IconFile = item.IconFile,
                TotalText = Time.ToString(item.DaySeconds > 0 ? item.DaySeconds : item.HistorySeconds),
                IsPinned = item.IsPinned,
                IsIgnored = item.IsIgnored
            };
        }

        private static List<FocusHourlySwitchBarModel> BuildHourlyBars(int[] hourlySwitches)
        {
            int maxVal = hourlySwitches != null && hourlySwitches.Length == 24 ? Math.Max(1, hourlySwitches.Max()) : 1;
            var list = new List<FocusHourlySwitchBarModel>(24);
            for (int h = 0; h < 24; h++)
            {
                int count = hourlySwitches != null && h < hourlySwitches.Length ? hourlySwitches[h] : 0;
                double barHeight = count == 0 ? 3 : Math.Max(6, (double)count / maxVal * 72.0);
                list.Add(new FocusHourlySwitchBarModel
                {
                    HourLabel = h % 3 == 0 ? h.ToString("00") : string.Empty,
                    Switches = count,
                    BarHeight = barHeight,
                    ToolTipText = $"{h:00}:00 - {h:00}:59  切换 {count} 次"
                });
            }
            return list;
        }

        private static List<ChartsDataModel> BuildHourlyDurationChart(double[] hourlyAvgSec)
        {
            string[] names = new string[24];
            for (int i = 0; i < 24; i++)
            {
                names[i] = i.ToString();
            }
            return new List<ChartsDataModel>
            {
                new ChartsDataModel
                {
                    Name = "平均单次停留",
                    Values = hourlyAvgSec ?? new double[24],
                    ColumnNames = names,
                    Color = StateData.ThemeColor
                }
            };
        }
    }
}
