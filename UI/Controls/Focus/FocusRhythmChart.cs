using Core.Models.Data;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using UI.Models;

namespace UI.Controls.Focus
{
    /// <summary>
    /// 类 Apple 健康心率图的 24 小时专注节律图表：
    /// 右轴为自适应分段非线性单次停留范围（聚类分段胶囊，不强行上下拉连），
    /// 左轴为切屏次数折线图（0 次不连线），横轴随窗口宽度防抖自适应 24/48/96 槽位。
    /// </summary>
    public class FocusRhythmChart : FrameworkElement
    {
        private const double LeftAxisWidth = 42;
        private const double RightAxisWidth = 46;
        private const double TopPadding = 10;
        private const double BottomAxisHeight = 26;
        private const double InnerTopPad = 12;
        private const double InnerBottomPad = 0;
        private const double BottomGapPx = 20.0;

        private class BucketData
        {
            public int Index;
            public int StartMinute;
            public int EndMinute;
            public List<int> Durations = new List<int>();
            public int Switches;
        }

        private readonly List<Tuple<Rect, int>> _hitBuckets = new List<Tuple<Rect, int>>();
        private readonly Popup _hoverPopup;
        private readonly TextBlock _hoverText;
        private readonly Border _hoverBorder;

        private DispatcherTimer _resizeDebounceTimer;
        private int _pendingBucketCount;
        private int _currentBucketCount = 24;
        private BucketData[] _buckets;
        private int _dayMaxSeconds = 1800;
        private int _hoveredBucketIndex = -1;

        public IList<FocusRhythmEvent> RhythmEvents
        {
            get { return (IList<FocusRhythmEvent>)GetValue(RhythmEventsProperty); }
            set { SetValue(RhythmEventsProperty, value); }
        }
        public static readonly DependencyProperty RhythmEventsProperty =
            DependencyProperty.Register("RhythmEvents", typeof(IList<FocusRhythmEvent>), typeof(FocusRhythmChart),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnDataChanged));

        public IList<DateTime> SwitchTimestamps
        {
            get { return (IList<DateTime>)GetValue(SwitchTimestampsProperty); }
            set { SetValue(SwitchTimestampsProperty, value); }
        }
        public static readonly DependencyProperty SwitchTimestampsProperty =
            DependencyProperty.Register("SwitchTimestamps", typeof(IList<DateTime>), typeof(FocusRhythmChart),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnDataChanged));

        public FocusTimeSlot SelectedSlot
        {
            get { return (FocusTimeSlot)GetValue(SelectedSlotProperty); }
            set { SetValue(SelectedSlotProperty, value); }
        }
        public static readonly DependencyProperty SelectedSlotProperty =
            DependencyProperty.Register("SelectedSlot", typeof(FocusTimeSlot), typeof(FocusRhythmChart),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault | FrameworkPropertyMetadataOptions.AffectsRender));

        public Brush AccentBrush
        {
            get { return (Brush)GetValue(AccentBrushProperty); }
            set { SetValue(AccentBrushProperty, value); }
        }
        public static readonly DependencyProperty AccentBrushProperty =
            DependencyProperty.Register("AccentBrush", typeof(Brush), typeof(FocusRhythmChart),
                new FrameworkPropertyMetadata(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F34971")), FrameworkPropertyMetadataOptions.AffectsRender));

        public Brush SwitchLineBrush
        {
            get { return (Brush)GetValue(SwitchLineBrushProperty); }
            set { SetValue(SwitchLineBrushProperty, value); }
        }
        public static readonly DependencyProperty SwitchLineBrushProperty =
            DependencyProperty.Register("SwitchLineBrush", typeof(Brush), typeof(FocusRhythmChart),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public Brush TextBrush
        {
            get { return (Brush)GetValue(TextBrushProperty); }
            set { SetValue(TextBrushProperty, value); }
        }
        public static readonly DependencyProperty TextBrushProperty =
            DependencyProperty.Register("TextBrush", typeof(Brush), typeof(FocusRhythmChart),
                new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

        public Brush SubTextBrush
        {
            get { return (Brush)GetValue(SubTextBrushProperty); }
            set { SetValue(SubTextBrushProperty, value); }
        }
        public static readonly DependencyProperty SubTextBrushProperty =
            DependencyProperty.Register("SubTextBrush", typeof(Brush), typeof(FocusRhythmChart),
                new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

        public Brush GridLineBrush
        {
            get { return (Brush)GetValue(GridLineBrushProperty); }
            set { SetValue(GridLineBrushProperty, value); }
        }
        public static readonly DependencyProperty GridLineBrushProperty =
            DependencyProperty.Register("GridLineBrush", typeof(Brush), typeof(FocusRhythmChart),
                new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromArgb(30, 128, 128, 128)), FrameworkPropertyMetadataOptions.AffectsRender));

        public FocusRhythmChart()
        {
            _hoverText = new TextBlock
            {
                FontSize = 11.5,
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                LineHeight = 18
            };
            _hoverText.SetResourceReference(TextBlock.ForegroundProperty, "DefaultTextBrush");

            _hoverBorder = new Border
            {
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 7, 10, 7),
                IsHitTestVisible = false,
                Child = _hoverText
            };
            _hoverBorder.SetResourceReference(Border.BackgroundProperty, "PopupBackgroundBrush");
            _hoverBorder.SetResourceReference(Border.BorderBrushProperty, "PopupBorderBrush");

            _hoverPopup = new Popup
            {
                AllowsTransparency = true,
                IsHitTestVisible = false,
                Placement = PlacementMode.Relative,
                PlacementTarget = this,
                StaysOpen = true,
                Child = _hoverBorder
            };

            SizeChanged += FocusRhythmChart_SizeChanged;
            Unloaded += FocusRhythmChart_Unloaded;
            IsVisibleChanged += FocusRhythmChart_IsVisibleChanged;
        }

        private static void OnDataChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var chart = d as FocusRhythmChart;
            if (chart != null)
            {
                chart._buckets = null;
                chart.InvalidateVisual();
            }
        }

        private void FocusRhythmChart_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            double plotWidth = e.NewSize.Width - LeftAxisWidth - RightAxisWidth;
            if (plotWidth <= 60) return;

            int desired = GetDesiredBucketCount(plotWidth);
            if (desired == _currentBucketCount && _buckets != null)
            {
                return;
            }

            _pendingBucketCount = desired;
            if (_resizeDebounceTimer == null)
            {
                _resizeDebounceTimer = new DispatcherTimer
                {
                    Interval = TimeSpan.FromMilliseconds(120)
                };
                _resizeDebounceTimer.Tick += ResizeDebounceTimer_Tick;
            }
            _resizeDebounceTimer.Stop();
            _resizeDebounceTimer.Start();
        }

        private void ResizeDebounceTimer_Tick(object sender, EventArgs e)
        {
            _resizeDebounceTimer?.Stop();
            if (_pendingBucketCount != _currentBucketCount || _buckets == null)
            {
                int prevCount = _currentBucketCount;
                _currentBucketCount = _pendingBucketCount;
                RebuildBuckets(_currentBucketCount);
                if (prevCount != _currentBucketCount && SelectedSlot != null)
                {
                    SelectedSlot = null;
                }
                InvalidateVisual();
            }
        }

        private void FocusRhythmChart_Unloaded(object sender, RoutedEventArgs e)
        {
            CloseHoverPopup();
            if (_resizeDebounceTimer != null)
            {
                _resizeDebounceTimer.Stop();
                _resizeDebounceTimer.Tick -= ResizeDebounceTimer_Tick;
                _resizeDebounceTimer = null;
            }
        }

        private void FocusRhythmChart_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (!IsVisible)
            {
                CloseHoverPopup();
            }
        }

        private void CloseHoverPopup()
        {
            if (_hoveredBucketIndex != -1)
            {
                _hoveredBucketIndex = -1;
                InvalidateVisual();
            }
            if (_hoverPopup != null && _hoverPopup.IsOpen)
            {
                _hoverPopup.IsOpen = false;
            }
        }

        private static int GetDesiredBucketCount(double plotWidth)
        {
            if (plotWidth >= 1100) return 96;
            if (plotWidth >= 700) return 48;
            return 24;
        }

        private void EnsureBuckets(double plotWidth)
        {
            if (_buckets == null)
            {
                if (_resizeDebounceTimer == null || !_resizeDebounceTimer.IsEnabled)
                {
                    _currentBucketCount = GetDesiredBucketCount(plotWidth);
                }
                RebuildBuckets(_currentBucketCount);
            }
        }

        private void RebuildBuckets(int bucketCount)
        {
            bucketCount = Math.Max(24, bucketCount);
            int slotMinutes = 1440 / bucketCount;
            var buckets = new BucketData[bucketCount];
            for (int i = 0; i < bucketCount; i++)
            {
                buckets[i] = new BucketData
                {
                    Index = i,
                    StartMinute = i * slotMinutes,
                    EndMinute = (i + 1) * slotMinutes
                };
            }

            int dayMax = 0;
            if (RhythmEvents != null)
            {
                foreach (var ev in RhythmEvents)
                {
                    if (ev == null || ev.DurationSeconds <= 0) continue;
                    int minOfDay = ev.StartTime.Hour * 60 + ev.StartTime.Minute;
                    int idx = Math.Max(0, Math.Min(bucketCount - 1, minOfDay / slotMinutes));
                    buckets[idx].Durations.Add(ev.DurationSeconds);
                    if (ev.DurationSeconds > dayMax)
                    {
                        dayMax = ev.DurationSeconds;
                    }
                }
            }

            if (SwitchTimestamps != null)
            {
                foreach (var ts in SwitchTimestamps)
                {
                    int minOfDay = ts.Hour * 60 + ts.Minute;
                    int idx = Math.Max(0, Math.Min(bucketCount - 1, minOfDay / slotMinutes));
                    buckets[idx].Switches++;
                }
            }

            _dayMaxSeconds = dayMax > 0 ? dayMax : 1800;
            _buckets = buckets;
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            double w = double.IsInfinity(availableSize.Width) ? 680 : availableSize.Width;
            double h = double.IsInfinity(availableSize.Height) ? 320 : availableSize.Height;
            return new Size(w, h);
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            _hitBuckets.Clear();

            double width = ActualWidth;
            double height = ActualHeight;
            if (width <= LeftAxisWidth + RightAxisWidth + 60 || height <= TopPadding + BottomAxisHeight + InnerTopPad + InnerBottomPad + 20)
            {
                return;
            }

            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, width, height));

            double plotLeft = LeftAxisWidth;
            double plotTop = TopPadding;
            double plotWidth = width - LeftAxisWidth - RightAxisWidth;
            double plotHeight = height - TopPadding - BottomAxisHeight;
            double plotBottom = plotTop + plotHeight;

            EnsureBuckets(plotWidth);
            int bucketCount = _buckets.Length;

            double dataTop = plotTop + InnerTopPad;
            double dataBottom = plotBottom - InnerBottomPad;
            double dataHeight = Math.Max(10, dataBottom - dataTop);

            List<int> breakpoints = BuildDynamicBreakpoints(_dayMaxSeconds);
            int maxObservedSwitches = _buckets.Max(b => b.Switches);
            int maxSwitchAxis = Math.Max(10, (int)Math.Ceiling(maxObservedSwitches / 5.0) * 5);

            Brush subBrush = SubTextBrush ?? Brushes.Gray;
            Brush gridBrush = GridLineBrush ?? new SolidColorBrush(Color.FromArgb(30, 128, 128, 128));
            Pen gridDashPen = new Pen(gridBrush, 1) { DashStyle = new DashStyle(new double[] { 3, 3 }, 0) };
            Pen axisBasePen = new Pen(new SolidColorBrush(Color.FromArgb(48, 128, 128, 128)), 1);
            Pen hourTickPen = new Pen(new SolidColorBrush(Color.FromArgb(65, 128, 128, 128)), 1);
            Brush oddHourShadeBrush = new SolidColorBrush(Color.FromArgb(9, 128, 128, 128));
            Brush hoverBandBrush = new SolidColorBrush(Color.FromArgb(14, 128, 128, 128));

            Brush accentBrush = AccentBrush ?? Brushes.Crimson;
            Color accentColor = (accentBrush as SolidColorBrush)?.Color ?? Color.FromRgb(243, 73, 113);
            Brush dimmedAccentBrush = new SolidColorBrush(Color.FromArgb(85, accentColor.R, accentColor.G, accentColor.B));
            Brush selectBgBrush = new SolidColorBrush(Color.FromArgb(26, accentColor.R, accentColor.G, accentColor.B));

            bool isDarkTheme = false;
            if (TextBrush is SolidColorBrush tb)
            {
                Color tc = tb.Color;
                double luma = (0.2126 * tc.R + 0.7152 * tc.G + 0.0722 * tc.B) / 255.0;
                isDarkTheme = luma > 0.5;
            }
            Brush switchBrush = SwitchLineBrush ?? FocusFormatHelper.CreateAdaptiveSwitchBrush(accentColor, isDarkTheme);

            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            double hourWidth = plotWidth / 24.0;
            double colWidth = plotWidth / bucketCount;

            // 1. 交替小时底纹 + 小时底部小刻度（增强小时区块辨识度）
            for (int h = 0; h < 24; h++)
            {
                double hx = plotLeft + h * hourWidth;
                if (h % 2 == 1)
                {
                    dc.DrawRectangle(oddHourShadeBrush, null, new Rect(hx, plotTop, hourWidth, plotHeight));
                }
                dc.DrawLine(hourTickPen, new Point(hx, plotBottom), new Point(hx, plotBottom + 3));
            }
            dc.DrawLine(hourTickPen, new Point(plotLeft + plotWidth, plotBottom), new Point(plotLeft + plotWidth, plotBottom + 3));

            // 2. 横向虚线网格（底部基线 + 动态分段时长刻度）
            dc.DrawLine(axisBasePen, new Point(plotLeft, plotBottom), new Point(plotLeft + plotWidth, plotBottom));

            int bands = breakpoints.Count - 1;
            for (int i = 0; i < breakpoints.Count; i++)
            {
                double frac = (double)i / bands;
                double y = dataBottom - frac * dataHeight;
                if (i > 0)
                {
                    dc.DrawLine(gridDashPen, new Point(plotLeft, y), new Point(plotLeft + plotWidth, y));
                }

                string durLabel = breakpoints[i] == 0 ? "0" : FocusFormatHelper.FormatShortDuration(breakpoints[i]);
                var rightFt = new FormattedText(durLabel, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                    new Typeface("Microsoft YaHei UI"), 10.5, subBrush, dpi);
                dc.DrawText(rightFt, new Point(plotLeft + plotWidth + 7, y - rightFt.Height / 2.0));
            }

            // 左侧切屏次数标签（0 落在基线，其余落在 dataBottom..dataTop 区间）
            int[] leftTicks = new int[] { 0, maxSwitchAxis / 2, maxSwitchAxis };
            foreach (int sw in leftTicks)
            {
                double y = dataBottom - ((double)sw / maxSwitchAxis) * dataHeight;
                var leftFt = new FormattedText(sw.ToString(), CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                    new Typeface("Microsoft YaHei UI"), 10.5, switchBrush, dpi);
                dc.DrawText(leftFt, new Point(Math.Max(2, plotLeft - leftFt.Width - 7), y - leftFt.Height / 2.0));
            }

            // 3. 纵向主虚线 & 自适应 X 轴小时标签
            int labelStepHours = bucketCount >= 96 ? 2 : (bucketCount >= 48 ? 3 : 6);
            for (int h = 0; h <= 24; h += labelStepHours)
            {
                double x = plotLeft + h * hourWidth;
                dc.DrawLine(gridDashPen, new Point(x, plotTop), new Point(x, plotBottom));

                if (h < 24)
                {
                    string hLabel = Core.Librarys.L10n.IsEnglish ? $"{h:D2}:00" : $"{h}时";
                    var xFt = new FormattedText(hLabel, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                        new Typeface("Microsoft YaHei UI"), 10.5, subBrush, dpi);
                    dc.DrawText(xFt, new Point(x + 2, plotBottom + 6));
                }
            }

            // 4. 槽位点击热区、Hover 亮带与选中高亮
            int selectedIdx = FindSelectedBucketIndex();
            for (int i = 0; i < bucketCount; i++)
            {
                var colRect = new Rect(plotLeft + i * colWidth, plotTop, colWidth, plotHeight);
                _hitBuckets.Add(Tuple.Create(colRect, i));

                if (i == selectedIdx)
                {
                    dc.DrawRoundedRectangle(selectBgBrush, null, new Rect(colRect.Left + 1, plotTop, Math.Max(3, colWidth - 2), plotHeight), 4, 4);
                }
                else if (i == _hoveredBucketIndex)
                {
                    dc.DrawRoundedRectangle(hoverBandBrush, null, new Rect(colRect.Left + 1, plotTop, Math.Max(3, colWidth - 2), plotHeight), 4, 4);
                }
            }

            // 5. 先绘制底层：Apple 心率风格分段聚类胶囊（Y 间距超过阈值则断开）
            double capsuleWidth = Math.Min(10.0, Math.Max(5.5, colWidth * 0.45));
            double capsuleRadius = capsuleWidth / 2.0;
            double clusterGap = Math.Max(14.0, capsuleWidth * 1.65);

            for (int i = 0; i < bucketCount; i++)
            {
                var durs = _buckets[i].Durations;
                if (durs == null || durs.Count == 0) continue;

                var ys = new List<double>(durs.Count);
                foreach (int d in durs)
                {
                    ys.Add(MapDurationToY(d, breakpoints, dataTop, dataBottom, plotBottom));
                }
                ys.Sort(); // 从小到大（即屏幕从上到下）

                double cx = plotLeft + (i + 0.5) * colWidth;
                bool isDimmed = selectedIdx >= 0 && selectedIdx != i;
                Brush barBrush = isDimmed ? dimmedAccentBrush : accentBrush;

                double clusterTop = ys[0];
                double clusterBottom = ys[0];

                for (int k = 1; k < ys.Count; k++)
                {
                    if (ys[k] - clusterBottom <= clusterGap)
                    {
                        clusterBottom = ys[k];
                    }
                    else
                    {
                        DrawClusterCapsule(dc, barBrush, cx, clusterTop, clusterBottom, capsuleWidth, capsuleRadius, plotTop, plotBottom);
                        clusterTop = ys[k];
                        clusterBottom = ys[k];
                    }
                }
                DrawClusterCapsule(dc, barBrush, cx, clusterTop, clusterBottom, capsuleWidth, capsuleRadius, plotTop, plotBottom);
            }

            // 6. 上层绘制：切屏次数折线与数据点（Switches <= 0 时彻底断开；带轻微描边确保叠在胶囊上依然清晰）
            Color haloColor = isDarkTheme ? Color.FromArgb(145, 34, 34, 34) : Color.FromArgb(170, 255, 255, 255);
            Brush haloBrush = new SolidColorBrush(haloColor);
            haloBrush.Freeze();

            Pen switchHaloPen = new Pen(haloBrush, 3.6)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round
            };
            Pen switchLinePen = new Pen(switchBrush, 2.0)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round
            };
            Pen dotHaloPen = new Pen(haloBrush, 1.2);

            var switchRuns = new List<List<Tuple<int, Point>>>();
            List<Tuple<int, Point>> currentRun = null;

            for (int i = 0; i < bucketCount; i++)
            {
                int sw = _buckets[i].Switches;
                if (sw <= 0)
                {
                    currentRun = null;
                    continue;
                }

                double cx = plotLeft + (i + 0.5) * colWidth;
                double cy = dataBottom - Math.Min(1.0, (double)sw / maxSwitchAxis) * dataHeight;
                var item = Tuple.Create(i, new Point(cx, cy));
                if (currentRun == null)
                {
                    currentRun = new List<Tuple<int, Point>>();
                    switchRuns.Add(currentRun);
                }
                currentRun.Add(item);
            }

            foreach (var run in switchRuns)
            {
                for (int k = 1; k < run.Count; k++)
                {
                    dc.DrawLine(switchHaloPen, run[k - 1].Item2, run[k].Item2);
                }
            }

            foreach (var run in switchRuns)
            {
                for (int k = 1; k < run.Count; k++)
                {
                    dc.DrawLine(switchLinePen, run[k - 1].Item2, run[k].Item2);
                }
            }

            foreach (var run in switchRuns)
            {
                foreach (var node in run)
                {
                    double dotR = node.Item1 == selectedIdx ? 4.0 : 2.8;
                    dc.DrawEllipse(switchBrush, dotHaloPen, node.Item2, dotR, dotR);
                }
            }
        }

        private static void DrawClusterCapsule(
            DrawingContext dc,
            Brush brush,
            double centerX,
            double clusterTop,
            double clusterBottom,
            double capsuleWidth,
            double capsuleRadius,
            double plotTop,
            double plotBottom)
        {
            double maxAllowedBottom = plotBottom - 16.0;
            double span = clusterBottom - clusterTop;
            double yTop;
            double h;
            if (span < capsuleWidth)
            {
                double mid = (clusterTop + clusterBottom) / 2.0;
                yTop = Math.Max(plotTop + 2, Math.Min(maxAllowedBottom - capsuleWidth, mid - capsuleRadius));
                h = capsuleWidth;
            }
            else
            {
                yTop = Math.Max(plotTop + 2, clusterTop - capsuleRadius * 0.35);
                double yBot = Math.Min(maxAllowedBottom, clusterBottom + capsuleRadius * 0.35);
                if (yBot - yTop < capsuleWidth)
                {
                    yTop = Math.Max(plotTop + 2, yBot - capsuleWidth);
                    h = capsuleWidth;
                }
                else
                {
                    h = yBot - yTop;
                }
            }

            dc.DrawRoundedRectangle(brush, null, new Rect(centerX - capsuleRadius, yTop, capsuleWidth, h), capsuleRadius, capsuleRadius);
        }

        private static List<int> BuildDynamicBreakpoints(int dayMaxSeconds)
        {
            if (dayMaxSeconds <= 300) return new List<int> { 0, 30, 60, 180, 300 };
            if (dayMaxSeconds <= 900) return new List<int> { 0, 30, 180, 900 };
            if (dayMaxSeconds <= 1800) return new List<int> { 0, 30, 180, 900, 1800 };
            if (dayMaxSeconds <= 3600) return new List<int> { 0, 30, 180, 900, 3600 };

            int topHour = (int)Math.Ceiling(dayMaxSeconds / 3600.0) * 3600;
            return new List<int> { 0, 30, 180, 900, 3600, Math.Max(7200, topHour) };
        }

        private static double MapDurationToY(int seconds, List<int> breakpoints, double dataTop, double dataBottom, double plotBottom)
        {
            double dataHeight = Math.Max(10, dataBottom - dataTop);
            int bands = breakpoints.Count - 1;
            int band1Max = Math.Max(1, breakpoints[1]);
            if (seconds <= band1Max)
            {
                // 第一段 (0..band1Max] 映射到 [plotBottom - BottomGapPx, yBand1]，保留清晰底部留白
                double yBand1 = dataBottom - (1.0 / bands) * dataHeight;
                double yFloor = Math.Max(yBand1 + 4, plotBottom - BottomGapPx);
                double localFrac = Math.Max(0.0, Math.Min(1.0, (double)seconds / band1Max));
                return yFloor - localFrac * (yFloor - yBand1);
            }

            for (int i = 1; i < bands; i++)
            {
                int low = breakpoints[i];
                int high = breakpoints[i + 1];
                if (seconds <= high || i == bands - 1)
                {
                    double localFrac = high > low ? Math.Min(1.0, Math.Max(0.0, (double)(seconds - low) / (high - low))) : 1.0;
                    double globalFrac = (i + localFrac) / bands;
                    return dataBottom - globalFrac * dataHeight;
                }
            }
            return dataTop;
        }

        private int FindSelectedBucketIndex()
        {
            if (SelectedSlot == null || _buckets == null) return -1;
            for (int i = 0; i < _buckets.Length; i++)
            {
                if (_buckets[i].StartMinute == SelectedSlot.StartMinute
                    && _buckets[i].EndMinute == SelectedSlot.EndMinute)
                {
                    return i;
                }
            }
            return -1;
        }

        private static string FormatSlotLabel(int startMin, int endMin)
        {
            int sh = startMin / 60;
            int sm = startMin % 60;
            int endDispMin = Math.Max(startMin, endMin - 1);
            int eh = endDispMin / 60;
            int em = endDispMin % 60;
            return $"{sh:00}:{sm:00} - {eh:00}:{em:00}";
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            if (_buckets == null) return;

            Point pt = e.GetPosition(this);
            var hit = _hitBuckets.FirstOrDefault(c => c.Item1.Contains(pt));
            if (hit != null)
            {
                var b = _buckets[hit.Item2];
                if (SelectedSlot != null && SelectedSlot.StartMinute == b.StartMinute && SelectedSlot.EndMinute == b.EndMinute)
                {
                    SelectedSlot = null;
                }
                else
                {
                    SelectedSlot = new FocusTimeSlot
                    {
                        StartMinute = b.StartMinute,
                        EndMinute = b.EndMinute,
                        Label = FormatSlotLabel(b.StartMinute, b.EndMinute)
                    };
                }
                e.Handled = true;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!IsLoaded || !IsVisible || _buckets == null)
            {
                CloseHoverPopup();
                return;
            }

            Point pt = e.GetPosition(this);
            var hit = _hitBuckets.FirstOrDefault(c => c.Item1.Contains(pt));
            if (hit == null)
            {
                Cursor = Cursors.Arrow;
                CloseHoverPopup();
                return;
            }

            Cursor = Cursors.Hand;
            int idx = hit.Item2;
            var b = _buckets[idx];

            if (idx != _hoveredBucketIndex)
            {
                _hoveredBucketIndex = idx;
                string label = FormatSlotLabel(b.StartMinute, b.EndMinute);
                if (b.Durations.Count > 0)
                {
                    int minSec = b.Durations.Min();
                    int maxSec = b.Durations.Max();
                    string range = minSec == maxSec
                        ? FocusFormatHelper.FormatShortDuration(minSec)
                        : $"{FocusFormatHelper.FormatShortDuration(minSec)} – {FocusFormatHelper.FormatShortDuration(maxSec)}";
                    _hoverText.Text = Core.Librarys.L10n.Format(
                        "{0}\n停留范围：{1}（{2} 次）\n切屏次数：{3} 次",
                        "{0}\nSession range: {1} ({2} sessions)\nSwitches: {3}",
                        label, range, b.Durations.Count, b.Switches);
                }
                else
                {
                    _hoverText.Text = Core.Librarys.L10n.Format(
                        "{0}\n暂无专注记录 · 切屏 {1} 次",
                        "{0}\nNo sessions · {1} switches",
                        label, b.Switches);
                }
                InvalidateVisual();
            }

            _hoverPopup.HorizontalOffset = pt.X + 12;
            _hoverPopup.VerticalOffset = pt.Y + 14;
            if (!_hoverPopup.IsOpen)
            {
                _hoverPopup.IsOpen = true;
            }
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            base.OnMouseLeave(e);
            Cursor = Cursors.Arrow;
            CloseHoverPopup();
        }
    }
}
