using Core.Librarys;
using Core.Models.Data;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace UI.Controls.Focus
{
    /// <summary>
    /// 类 Apple 睡眠图的多泳道专注时间轴控件（Top X + 其他）
    /// </summary>
    public class FocusSwimlaneChart : FrameworkElement
    {
        private const double LeftLabelWidth = 148;
        private const double RightPadding = 16;
        private const double TopPadding = 8;
        private const double BottomAxisHeight = 28;
        private const double RowHeight = 44;
        private const double BarHeight = 24;

        private readonly List<Tuple<Rect, FocusTimelineSegment>> _hitSegments = new List<Tuple<Rect, FocusTimelineSegment>>();
        private readonly List<Tuple<Rect, FocusLaneInfo>> _hitLanes = new List<Tuple<Rect, FocusLaneInfo>>();
        private readonly Dictionary<string, SolidColorBrush> _brushCache = new Dictionary<string, SolidColorBrush>(StringComparer.OrdinalIgnoreCase);

        private readonly ToolTip _toolTip;
        private FocusTimelineSegment _lastHoveredSegment;

        public IList<FocusLaneInfo> Lanes
        {
            get { return (IList<FocusLaneInfo>)GetValue(LanesProperty); }
            set { SetValue(LanesProperty, value); }
        }
        public static readonly DependencyProperty LanesProperty =
            DependencyProperty.Register("Lanes", typeof(IList<FocusLaneInfo>), typeof(FocusSwimlaneChart),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

        public IList<FocusTimelineSegment> Segments
        {
            get { return (IList<FocusTimelineSegment>)GetValue(SegmentsProperty); }
            set { SetValue(SegmentsProperty, value); }
        }
        public static readonly DependencyProperty SegmentsProperty =
            DependencyProperty.Register("Segments", typeof(IList<FocusTimelineSegment>), typeof(FocusSwimlaneChart),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public DateTime WindowStart
        {
            get { return (DateTime)GetValue(WindowStartProperty); }
            set { SetValue(WindowStartProperty, value); }
        }
        public static readonly DependencyProperty WindowStartProperty =
            DependencyProperty.Register("WindowStart", typeof(DateTime), typeof(FocusSwimlaneChart),
                new FrameworkPropertyMetadata(DateTime.Today, FrameworkPropertyMetadataOptions.AffectsRender));

        public DateTime WindowEnd
        {
            get { return (DateTime)GetValue(WindowEndProperty); }
            set { SetValue(WindowEndProperty, value); }
        }
        public static readonly DependencyProperty WindowEndProperty =
            DependencyProperty.Register("WindowEnd", typeof(DateTime), typeof(FocusSwimlaneChart),
                new FrameworkPropertyMetadata(DateTime.Today.AddDays(1), FrameworkPropertyMetadataOptions.AffectsRender));

        public bool ShowActiveRangeOnly
        {
            get { return (bool)GetValue(ShowActiveRangeOnlyProperty); }
            set { SetValue(ShowActiveRangeOnlyProperty, value); }
        }
        public static readonly DependencyProperty ShowActiveRangeOnlyProperty =
            DependencyProperty.Register("ShowActiveRangeOnly", typeof(bool), typeof(FocusSwimlaneChart),
                new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

        public Brush TextBrush
        {
            get { return (Brush)GetValue(TextBrushProperty); }
            set { SetValue(TextBrushProperty, value); }
        }
        public static readonly DependencyProperty TextBrushProperty =
            DependencyProperty.Register("TextBrush", typeof(Brush), typeof(FocusSwimlaneChart),
                new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

        public Brush SubTextBrush
        {
            get { return (Brush)GetValue(SubTextBrushProperty); }
            set { SetValue(SubTextBrushProperty, value); }
        }
        public static readonly DependencyProperty SubTextBrushProperty =
            DependencyProperty.Register("SubTextBrush", typeof(Brush), typeof(FocusSwimlaneChart),
                new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

        public Brush GridLineBrush
        {
            get { return (Brush)GetValue(GridLineBrushProperty); }
            set { SetValue(GridLineBrushProperty, value); }
        }
        public static readonly DependencyProperty GridLineBrushProperty =
            DependencyProperty.Register("GridLineBrush", typeof(Brush), typeof(FocusSwimlaneChart),
                new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromArgb(30, 128, 128, 128)), FrameworkPropertyMetadataOptions.AffectsRender));

        public ICommand PinCommand
        {
            get { return (ICommand)GetValue(PinCommandProperty); }
            set { SetValue(PinCommandProperty, value); }
        }
        public static readonly DependencyProperty PinCommandProperty =
            DependencyProperty.Register("PinCommand", typeof(ICommand), typeof(FocusSwimlaneChart));

        public ICommand IgnoreCommand
        {
            get { return (ICommand)GetValue(IgnoreCommandProperty); }
            set { SetValue(IgnoreCommandProperty, value); }
        }
        public static readonly DependencyProperty IgnoreCommandProperty =
            DependencyProperty.Register("IgnoreCommand", typeof(ICommand), typeof(FocusSwimlaneChart));

        public FocusSwimlaneChart()
        {
            _toolTip = new ToolTip();
            ToolTip = _toolTip;
            ToolTipService.SetInitialShowDelay(this, 80);
            ToolTipService.SetShowDuration(this, 10000);
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            int count = Lanes != null && Lanes.Count > 0 ? Lanes.Count : 4;
            double desiredHeight = TopPadding + count * RowHeight + BottomAxisHeight;
            double desiredWidth = double.IsInfinity(availableSize.Width) ? 680 : availableSize.Width;
            return new Size(desiredWidth, desiredHeight);
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            _hitSegments.Clear();
            _hitLanes.Clear();

            double width = ActualWidth;
            double height = ActualHeight;
            if (width <= LeftLabelWidth + RightPadding + 40 || Lanes == null || Lanes.Count == 0)
            {
                return;
            }

            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, width, height));

            double plotLeft = LeftLabelWidth;
            double plotWidth = width - LeftLabelWidth - RightPadding;
            double plotTop = TopPadding;
            double plotBottom = plotTop + Lanes.Count * RowHeight;

            Brush textBrush = TextBrush ?? Brushes.Black;
            Brush subBrush = SubTextBrush ?? Brushes.Gray;
            Brush gridBrush = GridLineBrush ?? new SolidColorBrush(Color.FromArgb(30, 128, 128, 128));
            Pen gridPen = new Pen(gridBrush, 1);
            Pen altPen = new Pen(new SolidColorBrush(Color.FromArgb(16, 128, 128, 128)), 1);
            Brush altStripeBrush = new SolidColorBrush(Color.FromArgb(10, 128, 128, 128));

            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

            // 1. 泳道背景与左侧标签
            for (int i = 0; i < Lanes.Count; i++)
            {
                var lane = Lanes[i];
                double rowTop = plotTop + i * RowHeight;

                if (i % 2 == 1)
                {
                    dc.DrawRectangle(altStripeBrush, null, new Rect(0, rowTop, width - RightPadding, RowHeight));
                }

                dc.DrawLine(altPen, new Point(0, rowTop), new Point(width - RightPadding, rowTop));

                Brush laneBrush = GetFrozenBrush(lane.ColorHex);
                dc.DrawEllipse(laneBrush, null, new Point(12, rowTop + RowHeight / 2 - 6), 4.5, 4.5);

                string labelText = lane.IsPinned ? "📌 " + lane.DisplayName : lane.DisplayName;
                var titleFt = new FormattedText(
                    labelText,
                    CultureInfo.CurrentUICulture,
                    FlowDirection.LeftToRight,
                    new Typeface(new FontFamily("Microsoft YaHei UI"), FontStyles.Normal,
                        lane.IsPinned ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal),
                    12.5,
                    textBrush,
                    dpi);
                titleFt.MaxTextWidth = LeftLabelWidth - 28;
                titleFt.MaxLineCount = 1;
                titleFt.Trimming = TextTrimming.CharacterEllipsis;
                dc.DrawText(titleFt, new Point(22, rowTop + 6));

                string subText = Time.ToString(lane.TotalSeconds);
                if (lane.MaxStreakSeconds > 0 && !lane.IsOther)
                {
                    subText += " · 最长 " + Time.ToString(lane.MaxStreakSeconds);
                }
                var subFt = new FormattedText(
                    subText,
                    CultureInfo.CurrentUICulture,
                    FlowDirection.LeftToRight,
                    new Typeface("Microsoft YaHei UI"),
                    10.5,
                    subBrush,
                    dpi);
                subFt.MaxTextWidth = LeftLabelWidth - 28;
                subFt.MaxLineCount = 1;
                subFt.Trimming = TextTrimming.CharacterEllipsis;
                dc.DrawText(subFt, new Point(22, rowTop + 23));

                _hitLanes.Add(Tuple.Create(new Rect(0, rowTop, LeftLabelWidth, RowHeight), lane));
            }
            dc.DrawLine(gridPen, new Point(0, plotBottom), new Point(width - RightPadding, plotBottom));

            // 2. 时间轴范围计算
            DateTime axisStart = WindowStart.Date;
            DateTime axisEnd = axisStart.AddDays(1);
            if (ShowActiveRangeOnly && WindowEnd > WindowStart)
            {
                DateTime paddedStart = new DateTime(WindowStart.Year, WindowStart.Month, WindowStart.Day, WindowStart.Hour, 0, 0);
                DateTime paddedEnd = WindowEnd.Minute > 0 || WindowEnd.Second > 0
                    ? new DateTime(WindowEnd.Year, WindowEnd.Month, WindowEnd.Day, WindowEnd.Hour, 0, 0).AddHours(1)
                    : new DateTime(WindowEnd.Year, WindowEnd.Month, WindowEnd.Day, WindowEnd.Hour, 0, 0);
                if (paddedEnd <= paddedStart)
                {
                    paddedEnd = paddedStart.AddHours(1);
                }
                if ((paddedEnd - paddedStart).TotalHours < 2)
                {
                    paddedEnd = paddedStart.AddHours(2);
                    if (paddedEnd > axisStart.AddDays(1)) paddedEnd = axisStart.AddDays(1);
                }
                axisStart = paddedStart;
                axisEnd = paddedEnd;
            }

            double totalSeconds = Math.Max(60, (axisEnd - axisStart).TotalSeconds);

            // 3. 纵向网格与小时刻度
            int totalHours = Math.Max(1, (int)Math.Ceiling((axisEnd - axisStart).TotalHours));
            int stepHours = totalHours <= 6 ? 1 : (totalHours <= 12 ? 2 : 3);
            for (int h = 0; h <= totalHours; h += stepHours)
            {
                DateTime tickTime = axisStart.AddHours(h);
                if (tickTime > axisEnd) break;
                double ratio = (tickTime - axisStart).TotalSeconds / totalSeconds;
                double x = plotLeft + ratio * plotWidth;
                dc.DrawLine(gridPen, new Point(x, plotTop), new Point(x, plotBottom + 4));

                string label = tickTime == axisStart.Date.AddDays(1) ? "24:00" : tickTime.ToString("HH:mm");
                var tickFt = new FormattedText(
                    label,
                    CultureInfo.CurrentUICulture,
                    FlowDirection.LeftToRight,
                    new Typeface("Microsoft YaHei UI"),
                    10.5,
                    subBrush,
                    dpi);
                double labelX = Math.Min(width - RightPadding - tickFt.Width, Math.Max(plotLeft, x - tickFt.Width / 2));
                dc.DrawText(tickFt, new Point(labelX, plotBottom + 6));
            }

            if (Segments == null || Segments.Count == 0)
            {
                return;
            }

            // 4. 绘制连续切换连接线（类似睡眠阶段切换线，淡色垂直过渡）
            Pen transitionPen = new Pen(new SolidColorBrush(Color.FromArgb(45, 130, 130, 150)), 1);
            Pen hyperfocusPen = new Pen(GetFrozenBrush("#F59E0B"), 1.6);

            Point? prevCenter = null;
            DateTime prevEnd = DateTime.MinValue;
            int prevLane = -1;

            foreach (var seg in Segments)
            {
                if (seg.LaneIndex < 0 || seg.LaneIndex >= Lanes.Count)
                {
                    continue;
                }

                double startRatio = Math.Max(0, Math.Min(1, (seg.StartTime - axisStart).TotalSeconds / totalSeconds));
                double endRatio = Math.Max(0, Math.Min(1, (seg.EndTime - axisStart).TotalSeconds / totalSeconds));
                double x1 = plotLeft + startRatio * plotWidth;
                double x2 = plotLeft + endRatio * plotWidth;
                double barWidth = Math.Max(2.5, x2 - x1);
                double barTop = plotTop + seg.LaneIndex * RowHeight + (RowHeight - BarHeight) / 2.0;

                if (prevCenter.HasValue && prevLane != seg.LaneIndex && (seg.StartTime - prevEnd).TotalSeconds <= 120)
                {
                    double connX = x1;
                    double y1 = prevCenter.Value.Y;
                    double y2 = barTop + BarHeight / 2.0;
                    dc.DrawLine(transitionPen, new Point(connX, y1), new Point(connX, y2));
                }

                var rect = new Rect(x1, barTop, barWidth, BarHeight);
                Brush segBrush = GetFrozenBrush(seg.ColorHex);
                dc.DrawRoundedRectangle(segBrush, seg.IsHyperfocus ? hyperfocusPen : null, rect, 4, 4);

                _hitSegments.Add(Tuple.Create(new Rect(x1 - 2, barTop - 4, barWidth + 4, BarHeight + 8), seg));

                prevCenter = new Point(x1 + barWidth, barTop + BarHeight / 2.0);
                prevEnd = seg.EndTime;
                prevLane = seg.LaneIndex;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Point pt = e.GetPosition(this);

            FocusTimelineSegment hit = null;
            for (int i = _hitSegments.Count - 1; i >= 0; i--)
            {
                if (_hitSegments[i].Item1.Contains(pt))
                {
                    hit = _hitSegments[i].Item2;
                    break;
                }
            }

            if (hit != _lastHoveredSegment)
            {
                _lastHoveredSegment = hit;
                if (hit == null)
                {
                    _toolTip.IsOpen = false;
                    ToolTip = null;
                }
                else
                {
                    string kind = hit.IsWeb ? "网页域名" : "桌面应用";
                    string hf = hit.IsHyperfocus ? "\n⚡ 超聚焦连续时段" : string.Empty;
                    _toolTip.Content = $"{hit.DisplayName}（{kind}）\n{hit.StartTime:HH:mm:ss} - {hit.EndTime:HH:mm:ss}\n停留：{Time.ToString(hit.DurationSeconds)}{hf}";
                    ToolTip = _toolTip;
                    _toolTip.IsOpen = true;
                }
            }
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            base.OnMouseLeave(e);
            _lastHoveredSegment = null;
            _toolTip.IsOpen = false;
        }

        protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseRightButtonUp(e);
            Point pt = e.GetPosition(this);
            var hitLane = _hitLanes.FirstOrDefault(l => l.Item1.Contains(pt))?.Item2;
            if (hitLane == null || hitLane.IsOther)
            {
                return;
            }

            var menu = new ContextMenu();
            var pinItem = new MenuItem
            {
                Header = hitLane.IsPinned ? $"取消置顶「{hitLane.DisplayName}」" : $"置顶到主泳道「{hitLane.DisplayName}」"
            };
            pinItem.Click += (s, args) =>
            {
                if (PinCommand != null && PinCommand.CanExecute(hitLane.ItemKey))
                {
                    PinCommand.Execute(hitLane.ItemKey);
                }
            };
            menu.Items.Add(pinItem);

            var ignoreItem = new MenuItem
            {
                Header = $"屏蔽「{hitLane.DisplayName}」（不参与计算）"
            };
            ignoreItem.Click += (s, args) =>
            {
                if (IgnoreCommand != null && IgnoreCommand.CanExecute(hitLane.ItemKey))
                {
                    IgnoreCommand.Execute(hitLane.ItemKey);
                }
            };
            menu.Items.Add(ignoreItem);

            menu.PlacementTarget = this;
            menu.IsOpen = true;
        }

        private SolidColorBrush GetFrozenBrush(string hex)
        {
            if (string.IsNullOrWhiteSpace(hex))
            {
                hex = "#5B50F0";
            }
            if (_brushCache.TryGetValue(hex, out SolidColorBrush cached))
            {
                return cached;
            }

            try
            {
                var color = (Color)ColorConverter.ConvertFromString(hex);
                var brush = new SolidColorBrush(color);
                brush.Freeze();
                _brushCache[hex] = brush;
                return brush;
            }
            catch
            {
                return Brushes.SteelBlue;
            }
        }
    }
}
