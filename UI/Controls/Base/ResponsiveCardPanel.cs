using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace UI.Controls.Base
{
    /// <summary>
    /// 响应式自动填满列宽的卡片网格面板：根据可用宽度自动计算列数并等宽拉伸，使左右边缘始终与上下容器对齐。
    /// </summary>
    public class ResponsiveCardPanel : Panel
    {
        public static readonly DependencyProperty MinItemWidthProperty = DependencyProperty.Register(
            nameof(MinItemWidth),
            typeof(double),
            typeof(ResponsiveCardPanel),
            new FrameworkPropertyMetadata(142.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

        public double MinItemWidth
        {
            get { return (double)GetValue(MinItemWidthProperty); }
            set { SetValue(MinItemWidthProperty, value); }
        }

        public static readonly DependencyProperty ColumnSpacingProperty = DependencyProperty.Register(
            nameof(ColumnSpacing),
            typeof(double),
            typeof(ResponsiveCardPanel),
            new FrameworkPropertyMetadata(10.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

        public double ColumnSpacing
        {
            get { return (double)GetValue(ColumnSpacingProperty); }
            set { SetValue(ColumnSpacingProperty, value); }
        }

        public static readonly DependencyProperty RowSpacingProperty = DependencyProperty.Register(
            nameof(RowSpacing),
            typeof(double),
            typeof(ResponsiveCardPanel),
            new FrameworkPropertyMetadata(10.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

        public double RowSpacing
        {
            get { return (double)GetValue(RowSpacingProperty); }
            set { SetValue(RowSpacingProperty, value); }
        }

        private List<UIElement> GetVisibleChildren()
        {
            var list = new List<UIElement>(InternalChildren.Count);
            foreach (UIElement child in InternalChildren)
            {
                if (child != null && child.Visibility != Visibility.Collapsed)
                {
                    list.Add(child);
                }
            }
            return list;
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            var visible = GetVisibleChildren();
            if (visible.Count == 0)
            {
                return new Size(0, 0);
            }

            if (visible.Count == 1 && visible[0] is EmptyData)
            {
                visible[0].Measure(availableSize);
                return visible[0].DesiredSize;
            }

            double minW = Math.Max(1.0, MinItemWidth);
            double colGap = Math.Max(0.0, ColumnSpacing);
            double rowGap = Math.Max(0.0, RowSpacing);
            double availW = double.IsInfinity(availableSize.Width) || availableSize.Width <= 0
                ? minW
                : availableSize.Width;

            int cols = Math.Max(1, (int)Math.Floor((availW + colGap) / (minW + colGap)));
            double itemW = Math.Max(1.0, (availW - (cols - 1) * colGap) / cols);

            double totalHeight = 0;
            double rowHeight = 0;
            int col = 0;
            int rows = 1;

            foreach (UIElement child in visible)
            {
                child.Measure(new Size(itemW, double.PositiveInfinity));
                if (col >= cols)
                {
                    totalHeight += rowHeight + rowGap;
                    rowHeight = 0;
                    col = 0;
                    rows++;
                }
                if (child.DesiredSize.Height > rowHeight)
                {
                    rowHeight = child.DesiredSize.Height;
                }
                col++;
            }

            totalHeight += rowHeight;
            return new Size(availW, totalHeight);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            var visible = GetVisibleChildren();
            if (visible.Count == 0)
            {
                return finalSize;
            }

            if (visible.Count == 1 && visible[0] is EmptyData)
            {
                double h = Math.Max(visible[0].DesiredSize.Height, finalSize.Height);
                visible[0].Arrange(new Rect(0, 0, finalSize.Width, h));
                return finalSize;
            }

            double minW = Math.Max(1.0, MinItemWidth);
            double colGap = Math.Max(0.0, ColumnSpacing);
            double rowGap = Math.Max(0.0, RowSpacing);
            double availW = Math.Max(1.0, finalSize.Width);

            int cols = Math.Max(1, (int)Math.Floor((availW + colGap) / (minW + colGap)));
            double itemW = Math.Max(1.0, (availW - (cols - 1) * colGap) / cols);

            double y = 0;
            int index = 0;
            while (index < visible.Count)
            {
                int rowCount = Math.Min(cols, visible.Count - index);
                double rowHeight = 0;
                for (int c = 0; c < rowCount; c++)
                {
                    double h = visible[index + c].DesiredSize.Height;
                    if (h > rowHeight)
                    {
                        rowHeight = h;
                    }
                }

                for (int c = 0; c < rowCount; c++)
                {
                    double x = Math.Round(c * (itemW + colGap));
                    double nextRight = c == cols - 1
                        ? availW
                        : Math.Round((c + 1) * (itemW + colGap) - colGap);
                    double w = Math.Max(0.0, nextRight - x);
                    visible[index + c].Arrange(new Rect(x, y, w, rowHeight));
                }

                y += rowHeight + rowGap;
                index += rowCount;
            }

            return finalSize;
        }
    }
}
