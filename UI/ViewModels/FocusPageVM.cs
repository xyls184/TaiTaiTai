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
using UI.Controls.Focus;
using UI.Models;
using UI.Servicers;

namespace UI.ViewModels
{
    public class FocusPageVM : FocusPageModel
    {
        private readonly IFocusData _focusData;
        private readonly IAppConfig _appConfig;
        private readonly IInputServicer _inputServicer;
        private bool _disposed;

        public Command RefreshCommand { get; set; }
        public Command TogglePinCommand { get; set; }
        public Command ToggleIgnoreCommand { get; set; }
        public Command OpenItemDetailCommand { get; set; }
        public Command CloseItemDetailCommand { get; set; }

        public FocusPageVM(IFocusData focusData, IAppConfig appConfig, IInputServicer inputServicer)
        {
            _focusData = focusData;
            _appConfig = appConfig;
            _inputServicer = inputServicer;

            RefreshCommand = new Command(new Action<object>(_ =>
            {
                _focusData.InvalidateCache();
                LoadData();
            }));
            TogglePinCommand = new Command(new Action<object>(OnTogglePin));
            ToggleIgnoreCommand = new Command(new Action<object>(OnToggleIgnore));
            OpenItemDetailCommand = new Command(new Action<object>(OnOpenItemDetail));
            CloseItemDetailCommand = new Command(new Action<object>(_ =>
            {
                IsDetailModalOpen = false;
                SelectedItemDetail = null;
            }));

            PropertyChanged += FocusPageVM_PropertyChanged;
            _inputServicer.OnKeyUpInput += InputServicer_OnKeyUpInput;

            LoadData();
        }

        public override void Dispose()
        {
            _disposed = true;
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

        private void FocusPageVM_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(Date))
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

        private void OnOpenItemDetail(object obj)
        {
            if (obj is FocusItemCardModel card)
            {
                SelectedItemDetail = card;
                IsDetailModalOpen = true;
            }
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

        private void LoadData()
        {
            var fc = EnsureFocusConfig();
            ShowActiveRangeOnly = fc.ShowActiveRangeOnly;
            ShowOverviewBar = fc.ShowOverviewBar;

            var options = new FocusQueryOptions
            {
                TopX = fc.TopX,
                RankMode = fc.RankMode,
                HyperfocusMinutes = fc.HyperfocusMinutes,
                MergeGapSeconds = fc.MergeGapSeconds,
                FilterInternalPages = fc.FilterInternalPages,
                IgnoreCategoryColor = fc.IgnoreCategoryColor,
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
                    if (_disposed) return;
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
                CategoryLegends = new List<FocusCategoryLegendItem>();
                ItemCards = new List<FocusItemCardModel>();
                return;
            }

            HasData = report.HasData;
            WindowStart = report.WindowStart;
            WindowEnd = report.WindowEnd;
            Lanes = report.Lanes;
            Segments = report.Segments;
            CategoryLegends = (!options.IgnoreCategoryColor || ShowOverviewBar)
                ? (report.CategoryLegends ?? new List<FocusCategoryLegendItem>())
                : new List<FocusCategoryLegendItem>();

            if (!report.HasData)
            {
                MedianSessionText = "--";
                FragmentSubText = "--";
                SwitchCountText = "0";
                SwitchSubText = L10n.T("0 /时", "0 /hr");
                HyperfocusCountText = "0";
                HyperfocusSubText = $"≥ {options.HyperfocusMinutes}m";
            }
            else
            {
                MedianSessionText = FocusFormatHelper.FormatShortDuration(report.MedianSessionSeconds);
                int totalSegs = Math.Max(1, report.TotalSessionCount);
                int fragPct = (int)Math.Round(report.FragUnder30sCount * 100.0 / totalSegs);
                FragmentSubText = L10n.Format("<30s {0} 次 ({1}%)", "<30s: {0} ({1}%)", report.FragUnder30sCount, fragPct);

                SwitchCountText = report.TotalSwitches.ToString();
                SwitchSubText = L10n.Format("均值 {0} /时", "Avg {0} /hr", report.AvgSwitchesPerActiveHour);

                HyperfocusCountText = L10n.Format("{0} 次", "{0}", report.HyperfocusEvents.Count);
                HyperfocusSubText = report.LateNightActiveSeconds > 0
                    ? L10n.Format("≥ {0}m · 深夜 {1}", "≥ {0}m · Night {1}", options.HyperfocusMinutes, FocusFormatHelper.FormatShortDuration(report.LateNightActiveSeconds))
                    : $"≥ {options.HyperfocusMinutes}m";
            }

            var segsByKey = (report.Segments ?? new List<FocusTimelineSegment>())
                .GroupBy(s => s.ItemKey, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.DurationSeconds).ToList(), StringComparer.OrdinalIgnoreCase);

            var cards = new List<FocusItemCardModel>();
            if (report.ItemStats != null && report.ItemStats.Count > 0)
            {
                foreach (var stat in report.ItemStats)
                {
                    double rate = Math.Max(0.0, Math.Min(1.0, stat.EffectiveFocusRate));
                    double glowSize = rate <= 0.001 ? 0.0 : (54.0 + rate * 106.0);
                    double blurRadius = 0.0;

                    List<FocusSegmentRowModel> segRows = new List<FocusSegmentRowModel>();
                    if (segsByKey.TryGetValue(stat.ItemKey, out List<FocusTimelineSegment> itemSegs))
                    {
                        segRows = itemSegs.Select(sg => new FocusSegmentRowModel
                        {
                            TimeRangeText = $"{sg.StartTime:HH:mm:ss} - {sg.EndTime:HH:mm:ss}",
                            DurationShortText = FocusFormatHelper.FormatShortDuration(sg.DurationSeconds),
                            IsHyperfocus = sg.IsHyperfocus
                        }).ToList();
                    }

                    cards.Add(new FocusItemCardModel
                    {
                        ItemKey = stat.ItemKey,
                        DisplayName = stat.DisplayName,
                        SubLabel = stat.SubLabel,
                        TypeLabel = stat.IsWeb ? L10n.T("域名", "Domain") : L10n.T("应用", "App"),
                        IsWeb = stat.IsWeb,
                        IconFile = stat.IconFile,
                        HasValidIcon = FocusFormatHelper.HasValidIconFile(stat.IconFile),
                        TotalSeconds = stat.TotalSeconds,
                        TotalShortText = FocusFormatHelper.FormatShortDuration(stat.TotalSeconds),
                        MaxStreakShortText = FocusFormatHelper.FormatShortDuration(stat.MaxStreakSeconds),
                        MedianSeconds = stat.MedianSeconds,
                        MedianShortText = FocusFormatHelper.FormatShortDuration(stat.MedianSeconds),
                        SessionCount = stat.SessionCount,
                        EffectiveFocusRate = rate,
                        EffectiveFocusRateText = $"{(int)Math.Round(rate * 100)}%",
                        GlowSize = glowSize,
                        GlowBlurRadius = blurRadius,
                        IsPinned = stat.IsPinned,
                        IsIgnored = false,
                        Segments = segRows
                    });
                }
            }

            if (report.IgnoredItemStats != null)
            {
                foreach (var ign in report.IgnoredItemStats)
                {
                    cards.Add(new FocusItemCardModel
                    {
                        ItemKey = ign.ItemKey,
                        DisplayName = ign.DisplayName,
                        SubLabel = ign.SubLabel,
                        TypeLabel = ign.IsWeb ? L10n.T("域名", "Domain") : L10n.T("应用", "App"),
                        IsWeb = ign.IsWeb,
                        IconFile = ign.IconFile,
                        HasValidIcon = FocusFormatHelper.HasValidIconFile(ign.IconFile),
                        TotalSeconds = ign.TotalSeconds,
                        TotalShortText = FocusFormatHelper.FormatShortDuration(ign.TotalSeconds),
                        MaxStreakShortText = "--",
                        MedianSeconds = 0,
                        MedianShortText = "--",
                        SessionCount = 0,
                        EffectiveFocusRate = 0,
                        EffectiveFocusRateText = "--",
                        GlowSize = 0,
                        GlowBlurRadius = 0,
                        IsPinned = false,
                        IsIgnored = true,
                        Segments = new List<FocusSegmentRowModel>()
                    });
                }
            }

            ItemCards = cards;

            if (IsDetailModalOpen && SelectedItemDetail != null)
            {
                var updated = cards.FirstOrDefault(c => string.Equals(c.ItemKey, SelectedItemDetail.ItemKey, StringComparison.OrdinalIgnoreCase));
                if (updated != null)
                {
                    SelectedItemDetail = updated;
                }
                else
                {
                    IsDetailModalOpen = false;
                    SelectedItemDetail = null;
                }
            }
        }
    }
}
