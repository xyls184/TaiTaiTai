using Core.Librarys;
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

namespace UI.Controls.Focus
{
    /// <summary>
    /// 类 Apple 睡眠图的多泳道专注时间轴控件（支持顶部总览条、底部双端缩放条与 Ctrl+滚轮缩放）
    /// </summary>
    public class FocusSwimlaneChart : FrameworkElement
    {
        private const double LeftLabelWidth = 148;
        private const double RightPadding = 16;
        private const double TopPadding = 6;
        private const double CategoryRowHeight = 8;
        private const double CategoryStripPadY = 2;
        private const double CategoryBarHeight = 7;
        private const double OverviewGap = 8;
        private const double BottomAxisHeight = 24;
        private const double ScrollbarGap = 6;
        private const double ScrollbarHeight = 20;
        private const double BottomPadding = 4;
        private const double RowHeight = 44;
        private const double BarHeight = 24;
        private const double HandleHitWidth = 9;

        private enum DragMode
        {
            None,
            PanThumb,
            ResizeLeft,
            ResizeRight
        }

        private readonly List<Tuple<Rect, FocusTimelineSegment>> _hitSegments = new List<Tuple<Rect, FocusTimelineSegment>>();
        private readonly List<Tuple<Rect, FocusLaneInfo>> _hitLanes = new List<Tuple<Rect, FocusLaneInfo>>();
        private readonly Dictionary<string, SolidColorBrush> _brushCache = new Dictionary<string, SolidColorBrush>(StringComparer.OrdinalIgnoreCase);

        private readonly Popup _hoverPopup;
        private readonly TextBlock _hoverText;
        private readonly Border _hoverBorder;
        private FocusTimelineSegment _lastHoveredSegment;

        private double _viewStartFrac = 0.0;
        private double _viewEndFrac = 1.0;

        private DragMode _dragMode = DragMode.None;
        private double _dragStartX;
        private double _dragOrigStartFrac;
        private double _dragOrigEndFrac;

        private Rect _overviewRect = Rect.Empty;
        private Rect _scrollbarTrackRect = Rect.Empty;
        private Rect _scrollbarThumbRect = Rect.Empty;
        private Rect _leftHandleRect = Rect.Empty;
        private Rect _rightHandleRect = Rect.Empty;
        private Rect _plotRect = Rect.Empty;
        private double _lastFullTotalSeconds = 86400;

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
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnTimeScopeChanged));

        public IList<FocusCategoryLegendItem> CategoryLegends
        {
            get { return (IList<FocusCategoryLegendItem>)GetValue(CategoryLegendsProperty); }
            set { SetValue(CategoryLegendsProperty, value); }
        }
        public static readonly DependencyProperty CategoryLegendsProperty =
            DependencyProperty.Register("CategoryLegends", typeof(IList<FocusCategoryLegendItem>), typeof(FocusSwimlaneChart),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

        public DateTime WindowStart
        {
            get { return (DateTime)GetValue(WindowStartProperty); }
            set { SetValue(WindowStartProperty, value); }
        }
        public static readonly DependencyProperty WindowStartProperty =
            DependencyProperty.Register("WindowStart", typeof(DateTime), typeof(FocusSwimlaneChart),
                new FrameworkPropertyMetadata(DateTime.Today, FrameworkPropertyMetadataOptions.AffectsRender, OnTimeScopeChanged));

        public DateTime WindowEnd
        {
            get { return (DateTime)GetValue(WindowEndProperty); }
            set { SetValue(WindowEndProperty, value); }
        }
        public static readonly DependencyProperty WindowEndProperty =
            DependencyProperty.Register("WindowEnd", typeof(DateTime), typeof(FocusSwimlaneChart),
                new FrameworkPropertyMetadata(DateTime.Today.AddDays(1), FrameworkPropertyMetadataOptions.AffectsRender, OnTimeScopeChanged));

        public bool ShowActiveRangeOnly
        {
            get { return (bool)GetValue(ShowActiveRangeOnlyProperty); }
            set { SetValue(ShowActiveRangeOnlyProperty, value); }
        }
        public static readonly DependencyProperty ShowActiveRangeOnlyProperty =
            DependencyProperty.Register("ShowActiveRangeOnly", typeof(bool), typeof(FocusSwimlaneChart),
                new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender, OnTimeScopeChanged));

        public bool ShowOverviewBar
        {
            get { return (bool)GetValue(ShowOverviewBarProperty); }
            set { SetValue(ShowOverviewBarProperty, value); }
        }
        public static readonly DependencyProperty ShowOverviewBarProperty =
            DependencyProperty.Register("ShowOverviewBar", typeof(bool), typeof(FocusSwimlaneChart),
                new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

        public Brush AccentBrush
        {
            get { return (Brush)GetValue(AccentBrushProperty); }
            set { SetValue(AccentBrushProperty, value); }
        }
        public static readonly DependencyProperty AccentBrushProperty =
            DependencyProperty.Register("AccentBrush", typeof(Brush), typeof(FocusSwimlaneChart),
                new FrameworkPropertyMetadata(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#5B50F0")), FrameworkPropertyMetadataOptions.AffectsRender));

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

            Unloaded += FocusSwimlaneChart_Unloaded;
            IsVisibleChanged += FocusSwimlaneChart_IsVisibleChanged;
        }

        private static void OnTimeScopeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var chart = d as FocusSwimlaneChart;
            chart?.ResetViewportToDefault();
        }

        private void FocusSwimlaneChart_Unloaded(object sender, RoutedEventArgs e)
        {
            CloseHoverPopup();
            EndDrag();
        }

        private void FocusSwimlaneChart_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (!IsVisible)
            {
                CloseHoverPopup();
                EndDrag();
            }
        }

        private void CloseHoverPopup()
        {
            _lastHoveredSegment = null;
            if (_hoverPopup != null && _hoverPopup.IsOpen)
            {
                _hoverPopup.IsOpen = false;
            }
        }

        private void GetFullTimeRange(out DateTime fullStart, out DateTime fullEnd)
        {
            DateTime dayBase = WindowStart != DateTime.MinValue ? WindowStart.Date : DateTime.Today;
            fullStart = dayBase;
            fullEnd = dayBase.AddDays(1);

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
                    if (paddedEnd > dayBase.AddDays(1))
                    {
                        paddedEnd = dayBase.AddDays(1);
                    }
                }
                fullStart = paddedStart;
                fullEnd = paddedEnd;
            }
        }

        private void ResetViewportToDefault()
        {
            GetFullTimeRange(out DateTime fullStart, out DateTime fullEnd);
            double fullHours = Math.Max(1.0, (fullEnd - fullStart).TotalHours);
            if (fullHours > 3.0)
            {
                _viewEndFrac = 1.0;
                _viewStartFrac = Math.Max(0.0, 1.0 - 3.0 / fullHours);
            }
            else
            {
                _viewStartFrac = 0.0;
                _viewEndFrac = 1.0;
            }
            InvalidateVisual();
        }

        private IList<FocusCategoryLegendItem> GetCategoryRows()
        {
            if (CategoryLegends != null && CategoryLegends.Count > 0)
            {
                return CategoryLegends;
            }
            return new List<FocusCategoryLegendItem>
            {
                new FocusCategoryLegendItem { Name = Core.Librarys.L10n.T("活跃", "Active"), ColorHex = "#8E929B" }
            };
        }

        private double GetOverviewHeight()
        {
            return GetCategoryRows().Count * CategoryRowHeight + CategoryStripPadY * 2;
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            int count = Lanes != null && Lanes.Count > 0 ? Lanes.Count : 4;
            double overviewExtra = ShowOverviewBar ? (GetOverviewHeight() + OverviewGap) : 0;
            double desiredHeight = TopPadding + overviewExtra + count * RowHeight + BottomAxisHeight + ScrollbarGap + ScrollbarHeight + BottomPadding;
            double desiredWidth = double.IsInfinity(availableSize.Width) ? 680 : availableSize.Width;
            return new Size(desiredWidth, desiredHeight);
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            _hitSegments.Clear();
            _hitLanes.Clear();
            _overviewRect = Rect.Empty;
            _scrollbarTrackRect = Rect.Empty;
            _scrollbarThumbRect = Rect.Empty;
            _leftHandleRect = Rect.Empty;
            _rightHandleRect = Rect.Empty;
            _plotRect = Rect.Empty;

            double width = ActualWidth;
            double height = ActualHeight;
            if (width <= LeftLabelWidth + RightPadding + 40 || Lanes == null || Lanes.Count == 0)
            {
                return;
            }

            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, width, height));

            double plotLeft = LeftLabelWidth;
            double plotWidth = width - LeftLabelWidth - RightPadding;
            double overviewTop = TopPadding;
            double overviewHeight = ShowOverviewBar ? GetOverviewHeight() : 0;
            double plotTop = TopPadding + (ShowOverviewBar ? overviewHeight + OverviewGap : 0);
            double plotHeight = Lanes.Count * RowHeight;
            double plotBottom = plotTop + plotHeight;
            _plotRect = new Rect(plotLeft, plotTop, plotWidth, plotHeight);

            Brush textBrush = TextBrush ?? Brushes.Black;
            Brush subBrush = SubTextBrush ?? Brushes.Gray;
            Brush gridBrush = GridLineBrush ?? new SolidColorBrush(Color.FromArgb(30, 128, 128, 128));
            Pen gridPen = new Pen(gridBrush, 1);
            Pen altPen = new Pen(new SolidColorBrush(Color.FromArgb(16, 128, 128, 128)), 1);
            Brush altStripeBrush = new SolidColorBrush(Color.FromArgb(10, 128, 128, 128));
            Brush accentBrush = AccentBrush ?? GetFrozenBrush("#5B50F0");

            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

            GetFullTimeRange(out DateTime fullStart, out DateTime fullEnd);
            double fullTotalSeconds = Math.Max(60, (fullEnd - fullStart).TotalSeconds);
            _lastFullTotalSeconds = fullTotalSeconds;

            double minFrac = Math.Min(1.0, 300.0 / fullTotalSeconds);
            if (_viewEndFrac - _viewStartFrac < minFrac)
            {
                _viewStartFrac = Math.Max(0, _viewEndFrac - minFrac);
                if (_viewEndFrac - _viewStartFrac < minFrac)
                {
                    _viewEndFrac = Math.Min(1.0, _viewStartFrac + minFrac);
                }
            }
            _viewStartFrac = Math.Max(0, Math.Min(1.0 - minFrac, _viewStartFrac));
            _viewEndFrac = Math.Max(_viewStartFrac + minFrac, Math.Min(1.0, _viewEndFrac));

            DateTime viewStart = fullStart.AddSeconds(_viewStartFrac * fullTotalSeconds);
            DateTime viewEnd = fullStart.AddSeconds(_viewEndFrac * fullTotalSeconds);
            double viewTotalSeconds = Math.Max(60, (viewEnd - viewStart).TotalSeconds);

            // 0. 顶部分类汇总条（紧凑无左侧文字，与下方泳道保持 1:1 同步视口与倍率）
            if (ShowOverviewBar)
            {
                var catRows = GetCategoryRows();
                _overviewRect = new Rect(plotLeft, overviewTop, plotWidth, overviewHeight);
                Brush ovBg = new SolidColorBrush(Color.FromArgb(24, 128, 128, 128));
                dc.DrawRoundedRectangle(ovBg, altPen, _overviewRect, 6, 6);

                var catIndexByName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                for (int c = 0; c < catRows.Count; c++)
                {
                    var cat = catRows[c];
                    if (!string.IsNullOrWhiteSpace(cat.Name) && !catIndexByName.ContainsKey(cat.Name))
                    {
                        catIndexByName[cat.Name] = c;
                    }
                }

                if (Segments != null && Segments.Count > 0)
                {
                    dc.PushClip(new RectangleGeometry(_overviewRect, 6, 6));
                    foreach (var seg in Segments)
                    {
                        if (seg.EndTime <= viewStart || seg.StartTime >= viewEnd)
                        {
                            continue;
                        }

                        string uncat = Core.Librarys.L10n.T("未分类", "Uncategorized");
                        string catKey = string.IsNullOrWhiteSpace(seg.CategoryName) ? uncat : seg.CategoryName;
                        if (!catIndexByName.TryGetValue(catKey, out int catIdx))
                        {
                            if (!catIndexByName.TryGetValue(uncat, out catIdx))
                            {
                                catIdx = 0;
                            }
                        }

                        double startRatio = (seg.StartTime - viewStart).TotalSeconds / viewTotalSeconds;
                        double endRatio = (seg.EndTime - viewStart).TotalSeconds / viewTotalSeconds;
                        double x1 = Math.Max(plotLeft, plotLeft + startRatio * plotWidth);
                        double x2 = Math.Min(plotLeft + plotWidth, plotLeft + endRatio * plotWidth);
                        double barW = Math.Max(2.0, x2 - x1);
                        double barY = overviewTop + CategoryStripPadY + catIdx * CategoryRowHeight + (CategoryRowHeight - CategoryBarHeight) / 2.0;

                        string barColorHex = !string.IsNullOrWhiteSpace(seg.CategoryColorHex) ? seg.CategoryColorHex : seg.ColorHex;
                        var rect = new Rect(x1, barY, barW, CategoryBarHeight);
                        dc.DrawRectangle(GetFrozenBrush(barColorHex), null, rect);
                        _hitSegments.Add(Tuple.Create(new Rect(x1 - 2, barY - 2, barW + 4, CategoryBarHeight + 4), seg));
                    }
                    dc.Pop();
                }
            }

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
                dc.DrawEllipse(laneBrush, null, new Point(12, rowTop + RowHeight / 2.0 - 6), 4.5, 4.5);
                if (lane.IsPinned)
                {
                    dc.DrawEllipse(null, new Pen(accentBrush, 1.4), new Point(12, rowTop + RowHeight / 2.0 - 6), 7.2, 7.2);
                }

                var titleFt = new FormattedText(
                    lane.DisplayName ?? string.Empty,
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
                dc.DrawText(titleFt, new Point(23, rowTop + 6));

                string subText = FocusFormatHelper.FormatLaneSubtitle(lane.TotalSeconds, lane.MaxStreakSeconds, lane.IsOther);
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
                dc.DrawText(subFt, new Point(23, rowTop + 23));

                _hitLanes.Add(Tuple.Create(new Rect(0, rowTop, LeftLabelWidth, RowHeight), lane));
            }
            dc.DrawLine(gridPen, new Point(0, plotBottom), new Point(width - RightPadding, plotBottom));

            // 2. 自适应纵向网格与时间刻度
            DrawAdaptiveTimeTicks(dc, viewStart, viewEnd, viewTotalSeconds, plotLeft, plotWidth, plotTop, plotBottom, width, gridPen, subBrush, dpi);

            // 3. 裁剪并绘制可见区间内的时间块
            if (Segments != null && Segments.Count > 0)
            {
                dc.PushClip(new RectangleGeometry(new Rect(plotLeft, plotTop, plotWidth, plotHeight)));

                Pen transitionPen = new Pen(new SolidColorBrush(Color.FromArgb(36, 130, 130, 150)), 1);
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
                    if (seg.EndTime <= viewStart || seg.StartTime >= viewEnd)
                    {
                        continue;
                    }

                    double startRatio = (seg.StartTime - viewStart).TotalSeconds / viewTotalSeconds;
                    double endRatio = (seg.EndTime - viewStart).TotalSeconds / viewTotalSeconds;
                    double x1 = Math.Max(plotLeft, plotLeft + startRatio * plotWidth);
                    double x2 = Math.Min(plotLeft + plotWidth, plotLeft + endRatio * plotWidth);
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

                dc.Pop();
            }

            // 4. 底部 Adobe 风格范围缩放滚动条
            double sbTop = plotBottom + BottomAxisHeight + ScrollbarGap;
            _scrollbarTrackRect = new Rect(plotLeft, sbTop, plotWidth, ScrollbarHeight);

            Brush trackBg = new SolidColorBrush(Color.FromArgb(20, 128, 128, 128));
            Pen trackBorder = new Pen(new SolidColorBrush(Color.FromArgb(35, 128, 128, 128)), 1);
            dc.DrawRoundedRectangle(trackBg, trackBorder, _scrollbarTrackRect, 6, 6);

            // 在轨道上绘制极淡的活跃密度指示
            if (Segments != null && Segments.Count > 0)
            {
                dc.PushClip(new RectangleGeometry(_scrollbarTrackRect, 6, 6));
                foreach (var seg in Segments)
                {
                    double sr = Math.Max(0, Math.Min(1, (seg.StartTime - fullStart).TotalSeconds / fullTotalSeconds));
                    double er = Math.Max(0, Math.Min(1, (seg.EndTime - fullStart).TotalSeconds / fullTotalSeconds));
                    double sx = plotLeft + sr * plotWidth;
                    double sw = Math.Max(1.5, (er - sr) * plotWidth);
                    Brush tickBrush = new SolidColorBrush(Color.FromArgb(55, 130, 130, 150));
                    dc.DrawRectangle(tickBrush, null, new Rect(sx, sbTop + 5, sw, ScrollbarHeight - 10));
                }
                dc.Pop();
            }

            double thumbLeft = plotLeft + _viewStartFrac * plotWidth;
            double thumbWidth = Math.Max(22, (_viewEndFrac - _viewStartFrac) * plotWidth);
            if (thumbLeft + thumbWidth > plotLeft + plotWidth)
            {
                thumbLeft = plotLeft + plotWidth - thumbWidth;
            }
            _scrollbarThumbRect = new Rect(thumbLeft, sbTop + 1, thumbWidth, ScrollbarHeight - 2);
            _leftHandleRect = new Rect(thumbLeft - 2, sbTop, HandleHitWidth + 2, ScrollbarHeight);
            _rightHandleRect = new Rect(thumbLeft + thumbWidth - HandleHitWidth, sbTop, HandleHitWidth + 2, ScrollbarHeight);

            Color ac = (accentBrush as SolidColorBrush)?.Color ?? Color.FromRgb(91, 80, 240);
            Brush thumbFill = new SolidColorBrush(Color.FromArgb(52, ac.R, ac.G, ac.B));
            Pen thumbPen = new Pen(new SolidColorBrush(Color.FromArgb(165, ac.R, ac.G, ac.B)), 1.2);
            dc.DrawRoundedRectangle(thumbFill, thumbPen, _scrollbarThumbRect, 5, 5);

            // 左右拖拽手柄竖线
            Pen gripPen = new Pen(new SolidColorBrush(Color.FromArgb(200, ac.R, ac.G, ac.B)), 1.6)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };
            double gripTop = sbTop + 5;
            double gripBottom = sbTop + ScrollbarHeight - 5;
            dc.DrawLine(gripPen, new Point(thumbLeft + 5, gripTop), new Point(thumbLeft + 5, gripBottom));
            dc.DrawLine(gripPen, new Point(thumbLeft + thumbWidth - 5, gripTop), new Point(thumbLeft + thumbWidth - 5, gripBottom));
        }

        private void DrawAdaptiveTimeTicks(
            DrawingContext dc,
            DateTime viewStart,
            DateTime viewEnd,
            double viewTotalSeconds,
            double plotLeft,
            double plotWidth,
            double plotTop,
            double plotBottom,
            double totalWidth,
            Pen gridPen,
            Brush subBrush,
            double dpi)
        {
            double viewMinutes = viewTotalSeconds / 60.0;
            int stepMinutes;
            if (viewMinutes <= 20) stepMinutes = 2;
            else if (viewMinutes <= 45) stepMinutes = 5;
            else if (viewMinutes <= 90) stepMinutes = 10;
            else if (viewMinutes <= 180) stepMinutes = 30;
            else if (viewMinutes <= 480) stepMinutes = 60;
            else if (viewMinutes <= 840) stepMinutes = 120;
            else stepMinutes = 180;

            long stepTicks = TimeSpan.FromMinutes(stepMinutes).Ticks;
            long firstTick = ((viewStart.Ticks + stepTicks - 1) / stepTicks) * stepTicks;
            DateTime tickTime = new DateTime(firstTick, viewStart.Kind);

            double lastLabelRight = -100;
            while (tickTime <= viewEnd.AddSeconds(1))
            {
                double ratio = (tickTime - viewStart).TotalSeconds / viewTotalSeconds;
                if (ratio >= -0.001 && ratio <= 1.001)
                {
                    double x = plotLeft + Math.Max(0, Math.Min(1, ratio)) * plotWidth;
                    dc.DrawLine(gridPen, new Point(x, plotTop), new Point(x, plotBottom + 4));

                    string label = tickTime == viewStart.Date.AddDays(1) ? "24:00" : tickTime.ToString("HH:mm");
                    var tickFt = new FormattedText(
                        label,
                        CultureInfo.CurrentUICulture,
                        FlowDirection.LeftToRight,
                        new Typeface("Microsoft YaHei UI"),
                        10.5,
                        subBrush,
                        dpi);
                    double labelX = Math.Min(totalWidth - RightPadding - tickFt.Width, Math.Max(plotLeft, x - tickFt.Width / 2));
                    if (labelX > lastLabelRight + 8)
                    {
                        dc.DrawText(tickFt, new Point(labelX, plotBottom + 5));
                        lastLabelRight = labelX + tickFt.Width;
                    }
                }
                tickTime = tickTime.AddMinutes(stepMinutes);
            }
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            Point pt = e.GetPosition(this);

            if (e.ClickCount == 2 && _scrollbarTrackRect.Contains(pt))
            {
                _viewStartFrac = 0.0;
                _viewEndFrac = 1.0;
                InvalidateVisual();
                e.Handled = true;
                return;
            }

            if (_leftHandleRect.Contains(pt))
            {
                CloseHoverPopup();
                _dragMode = DragMode.ResizeLeft;
                _dragStartX = pt.X;
                _dragOrigStartFrac = _viewStartFrac;
                _dragOrigEndFrac = _viewEndFrac;
                CaptureMouse();
                e.Handled = true;
                return;
            }

            if (_rightHandleRect.Contains(pt))
            {
                CloseHoverPopup();
                _dragMode = DragMode.ResizeRight;
                _dragStartX = pt.X;
                _dragOrigStartFrac = _viewStartFrac;
                _dragOrigEndFrac = _viewEndFrac;
                CaptureMouse();
                e.Handled = true;
                return;
            }

            if (_scrollbarThumbRect.Contains(pt))
            {
                CloseHoverPopup();
                _dragMode = DragMode.PanThumb;
                _dragStartX = pt.X;
                _dragOrigStartFrac = _viewStartFrac;
                _dragOrigEndFrac = _viewEndFrac;
                CaptureMouse();
                e.Handled = true;
                return;
            }

            if (_scrollbarTrackRect.Contains(pt))
            {
                CloseHoverPopup();
                PanToTrackRatio((pt.X - _scrollbarTrackRect.Left) / Math.Max(1, _scrollbarTrackRect.Width));
                _dragMode = DragMode.PanThumb;
                _dragStartX = pt.X;
                _dragOrigStartFrac = _viewStartFrac;
                _dragOrigEndFrac = _viewEndFrac;
                CaptureMouse();
                e.Handled = true;
            }
        }

        private void PanToTrackRatio(double centerRatio)
        {
            double span = _viewEndFrac - _viewStartFrac;
            double newStart = Math.Max(0.0, Math.Min(1.0 - span, centerRatio - span / 2.0));
            _viewStartFrac = newStart;
            _viewEndFrac = newStart + span;
            InvalidateVisual();
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            if (_dragMode != DragMode.None)
            {
                EndDrag();
                e.Handled = true;
            }
        }

        protected override void OnLostMouseCapture(MouseEventArgs e)
        {
            base.OnLostMouseCapture(e);
            _dragMode = DragMode.None;
        }

        private void EndDrag()
        {
            _dragMode = DragMode.None;
            if (IsMouseCaptured)
            {
                ReleaseMouseCapture();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!IsLoaded || !IsVisible)
            {
                CloseHoverPopup();
                return;
            }

            Point pt = e.GetPosition(this);

            if (_dragMode != DragMode.None && _scrollbarTrackRect.Width > 1)
            {
                double trackWidth = _scrollbarTrackRect.Width;
                double deltaFrac = (pt.X - _dragStartX) / trackWidth;
                double minFrac = Math.Min(1.0, 300.0 / Math.Max(60, _lastFullTotalSeconds));

                if (_dragMode == DragMode.PanThumb)
                {
                    double span = _dragOrigEndFrac - _dragOrigStartFrac;
                    double nextStart = Math.Max(0.0, Math.Min(1.0 - span, _dragOrigStartFrac + deltaFrac));
                    _viewStartFrac = nextStart;
                    _viewEndFrac = nextStart + span;
                }
                else if (_dragMode == DragMode.ResizeLeft)
                {
                    double nextStart = Math.Max(0.0, Math.Min(_dragOrigEndFrac - minFrac, _dragOrigStartFrac + deltaFrac));
                    _viewStartFrac = nextStart;
                }
                else if (_dragMode == DragMode.ResizeRight)
                {
                    double nextEnd = Math.Min(1.0, Math.Max(_dragOrigStartFrac + minFrac, _dragOrigEndFrac + deltaFrac));
                    _viewEndFrac = nextEnd;
                }

                InvalidateVisual();
                return;
            }

            if (_leftHandleRect.Contains(pt) || _rightHandleRect.Contains(pt))
            {
                Cursor = Cursors.SizeWE;
                CloseHoverPopup();
                return;
            }
            if (_scrollbarThumbRect.Contains(pt))
            {
                Cursor = Cursors.Hand;
                CloseHoverPopup();
                return;
            }
            Cursor = Cursors.Arrow;

            FocusTimelineSegment hit = null;
            for (int i = _hitSegments.Count - 1; i >= 0; i--)
            {
                if (_hitSegments[i].Item1.Contains(pt))
                {
                    hit = _hitSegments[i].Item2;
                    break;
                }
            }

            if (hit == null)
            {
                CloseHoverPopup();
                return;
            }

            if (hit != _lastHoveredSegment)
            {
                _lastHoveredSegment = hit;
                string kind = hit.IsWeb ? Core.Librarys.L10n.T("网页域名", "Web Domain") : Core.Librarys.L10n.T("桌面应用", "Desktop App");
                string catPart = !string.IsNullOrWhiteSpace(hit.CategoryName) ? $" · {hit.CategoryName}" : string.Empty;
                string hf = hit.IsHyperfocus ? Core.Librarys.L10n.T("\n超聚焦连续时段", "\nHyperfocus session") : string.Empty;
                _hoverText.Text = Core.Librarys.L10n.Format(
                    "{0}（{1}{2}）\n{3:HH:mm:ss} - {4:HH:mm:ss}\n停留：{5}{6}",
                    "{0} ({1}{2})\n{3:HH:mm:ss} - {4:HH:mm:ss}\nDuration: {5}{6}",
                    hit.DisplayName, kind, catPart, hit.StartTime, hit.EndTime, FocusFormatHelper.FormatShortDuration(hit.DurationSeconds), hf);
            }

            _hoverPopup.HorizontalOffset = pt.X + 12;
            _hoverPopup.VerticalOffset = pt.Y + 14;
            if (!_hoverPopup.IsOpen)
            {
                _hoverPopup.IsOpen = true;
            }
        }

        protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
        {
            base.OnPreviewMouseWheel(e);
            HandleWheel(e);
        }

        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            base.OnMouseWheel(e);
            if (!e.Handled)
            {
                HandleWheel(e);
            }
        }

        private void HandleWheel(MouseWheelEventArgs e)
        {
            if (Keyboard.Modifiers == ModifierKeys.Control && _plotRect.Width > 1)
            {
                double minFrac = Math.Min(1.0, 300.0 / Math.Max(60, _lastFullTotalSeconds));
                double currentSpan = _viewEndFrac - _viewStartFrac;
                double factor = e.Delta > 0 ? 0.78 : 1.28;
                double nextSpan = Math.Max(minFrac, Math.Min(1.0, currentSpan * factor));

                Point pt = e.GetPosition(this);
                double anchorPlotRatio = Math.Max(0.0, Math.Min(1.0, (pt.X - _plotRect.Left) / _plotRect.Width));
                double anchorGlobal = _viewStartFrac + anchorPlotRatio * currentSpan;

                double nextStart = anchorGlobal - anchorPlotRatio * nextSpan;
                nextStart = Math.Max(0.0, Math.Min(1.0 - nextSpan, nextStart));
                _viewStartFrac = nextStart;
                _viewEndFrac = nextStart + nextSpan;

                CloseHoverPopup();
                InvalidateVisual();
                e.Handled = true;
            }
            else if (Keyboard.Modifiers == ModifierKeys.Shift)
            {
                double span = _viewEndFrac - _viewStartFrac;
                if (span < 0.999)
                {
                    double step = span * 0.2 * (e.Delta > 0 ? -1 : 1);
                    double nextStart = Math.Max(0.0, Math.Min(1.0 - span, _viewStartFrac + step));
                    _viewStartFrac = nextStart;
                    _viewEndFrac = nextStart + span;

                    CloseHoverPopup();
                    InvalidateVisual();
                }
                e.Handled = true;
            }
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            base.OnMouseLeave(e);
            Cursor = Cursors.Arrow;
            CloseHoverPopup();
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
                Header = hitLane.IsPinned
                    ? Core.Librarys.L10n.Format("取消置顶「{0}」", "Unpin \"{0}\"", hitLane.DisplayName)
                    : Core.Librarys.L10n.Format("置顶「{0}」", "Pin \"{0}\"", hitLane.DisplayName)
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
                Header = Core.Librarys.L10n.Format("屏蔽「{0}」", "Ignore \"{0}\"", hitLane.DisplayName)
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
