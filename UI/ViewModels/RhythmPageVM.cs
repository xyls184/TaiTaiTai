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
                SummaryText = Core.Librarys.L10n.Format("{0} 轮 · {1}", "{0} rounds · {1}", p.RoundTrips, FocusFormatHelper.FormatShortDuration(p.TotalSeconds))
            }).ToList();

            UpdateDetailStrip();
        }

        private void UpdateDetailStrip()
        {
            if (_lastReport == null || !_lastReport.HasData)
            {
                HasSelectedSlot = false;
                DetailScopeTitle = Core.Librarys.L10n.T("全天", "All Day");
                RangeHeaderText = "--";
                FragBuckets = new List<FocusFragBucketModel>();
                return;
            }

            var slot = SelectedSlot;
            if (slot != null)
            {
                HasSelectedSlot = true;
                var slotEvents = (_lastReport.RhythmEvents ?? new List<FocusRhythmEvent>())
                    .Where(e =>
                    {
                        int m = e.StartTime.Hour * 60 + e.StartTime.Minute;
                        return m >= slot.StartMinute && m < slot.EndMinute;
                    })
                    .ToList();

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
                if (slotEvents.Count > 0)
                {
                    string minStr = FocusFormatHelper.FormatShortDuration(minSec);
                    string maxStr = FocusFormatHelper.FormatShortDuration(maxSec);
                    RangeHeaderText = minSec == maxSec ? minStr : $"{minStr} – {maxStr}";
                }
                else
                {
                    RangeHeaderText = "--";
                }

                FragBuckets = BuildBuckets(u30, s30To3m, m3To25m, o25m);
            }
            else
            {
                HasSelectedSlot = false;
                DetailScopeTitle = Core.Librarys.L10n.T("全天", "All Day");
                string minStr = FocusFormatHelper.FormatShortDuration(_lastReport.MinSessionSeconds);
                string maxStr = FocusFormatHelper.FormatShortDuration(_lastReport.MaxStreakSeconds);
                RangeHeaderText = $"{minStr} – {maxStr}";

                FragBuckets = BuildBuckets(
                    _lastReport.FragUnder30sCount,
                    _lastReport.Frag30sTo3mCount,
                    _lastReport.Frag3mTo25mCount,
                    _lastReport.FragOver25mCount);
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
