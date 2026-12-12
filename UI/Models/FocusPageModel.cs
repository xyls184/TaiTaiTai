using Core.Models.Data;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UI.Controls.Charts.Model;
using UI.Controls.Select;

namespace UI.Models
{
    public class FocusItemRowModel
    {
        public string ItemKey { get; set; }
        public string DisplayName { get; set; }
        public string SubLabel { get; set; }
        public string TypeLabel { get; set; }
        public bool IsWeb { get; set; }
        public string IconFile { get; set; }
        public string TotalText { get; set; }
        public string MaxStreakText { get; set; }
        public string MedianText { get; set; }
        public int SessionCount { get; set; }
        public bool IsPinned { get; set; }
        public bool IsIgnored { get; set; }
        public string PinActionText { get { return IsPinned ? "取消置顶" : "置顶"; } }
        public string IgnoreActionText { get { return IsIgnored ? "取消屏蔽" : "屏蔽"; } }
    }

    public class FocusPingPongRowModel
    {
        public string PairText { get; set; }
        public string DetailText { get; set; }
    }

    public class FocusHourlySwitchBarModel
    {
        public string HourLabel { get; set; }
        public int Switches { get; set; }
        public double BarHeight { get; set; }
        public string ToolTipText { get; set; }
    }

    public class FocusPageModel : UINotifyPropertyChanged
    {
        private DateTime Date_ = DateTime.Now.Date;
        public DateTime Date { get { return Date_; } set { Date_ = value; OnPropertyChanged(); } }

        private bool IsLoading_;
        public bool IsLoading { get { return IsLoading_; } set { IsLoading_ = value; OnPropertyChanged(); } }

        private bool HasData_;
        public bool HasData { get { return HasData_; } set { HasData_ = value; OnPropertyChanged(); } }

        private bool IsFilterPanelOpen_;
        public bool IsFilterPanelOpen { get { return IsFilterPanelOpen_; } set { IsFilterPanelOpen_ = value; OnPropertyChanged(); } }

        private SelectItemModel SelectedTopX_;
        public SelectItemModel SelectedTopX { get { return SelectedTopX_; } set { SelectedTopX_ = value; OnPropertyChanged(); } }

        private SelectItemModel SelectedRankMode_;
        public SelectItemModel SelectedRankMode { get { return SelectedRankMode_; } set { SelectedRankMode_ = value; OnPropertyChanged(); } }

        private SelectItemModel SelectedTimeRangeMode_;
        public SelectItemModel SelectedTimeRangeMode { get { return SelectedTimeRangeMode_; } set { SelectedTimeRangeMode_ = value; OnPropertyChanged(); } }

        private SelectItemModel SelectedHyperfocusThreshold_;
        public SelectItemModel SelectedHyperfocusThreshold { get { return SelectedHyperfocusThreshold_; } set { SelectedHyperfocusThreshold_ = value; OnPropertyChanged(); } }

        private bool FilterInternalPages_ = true;
        public bool FilterInternalPages { get { return FilterInternalPages_; } set { FilterInternalPages_ = value; OnPropertyChanged(); } }

        private bool ShowActiveRangeOnly_ = true;
        public bool ShowActiveRangeOnly { get { return ShowActiveRangeOnly_; } set { ShowActiveRangeOnly_ = value; OnPropertyChanged(); } }

        private string FilterSearchText_ = string.Empty;
        public string FilterSearchText { get { return FilterSearchText_; } set { FilterSearchText_ = value; OnPropertyChanged(); } }

        private DateTime WindowStart_ = DateTime.Today;
        public DateTime WindowStart { get { return WindowStart_; } set { WindowStart_ = value; OnPropertyChanged(); } }

        private DateTime WindowEnd_ = DateTime.Today.AddDays(1);
        public DateTime WindowEnd { get { return WindowEnd_; } set { WindowEnd_ = value; OnPropertyChanged(); } }

        private List<FocusLaneInfo> Lanes_ = new List<FocusLaneInfo>();
        public List<FocusLaneInfo> Lanes { get { return Lanes_; } set { Lanes_ = value; OnPropertyChanged(); } }

        private List<FocusTimelineSegment> Segments_ = new List<FocusTimelineSegment>();
        public List<FocusTimelineSegment> Segments { get { return Segments_; } set { Segments_ = value; OnPropertyChanged(); } }

        // KPI 卡片字段
        private string MaxStreakText_ = "--";
        public string MaxStreakText { get { return MaxStreakText_; } set { MaxStreakText_ = value; OnPropertyChanged(); } }

        private string MaxStreakSubText_ = "暂无数据";
        public string MaxStreakSubText { get { return MaxStreakSubText_; } set { MaxStreakSubText_ = value; OnPropertyChanged(); } }

        private string MedianSessionText_ = "--";
        public string MedianSessionText { get { return MedianSessionText_; } set { MedianSessionText_ = value; OnPropertyChanged(); } }

        private string FragmentSubText_ = "--";
        public string FragmentSubText { get { return FragmentSubText_; } set { FragmentSubText_ = value; OnPropertyChanged(); } }

        private string SwitchCountText_ = "0";
        public string SwitchCountText { get { return SwitchCountText_; } set { SwitchCountText_ = value; OnPropertyChanged(); } }

        private string SwitchSubText_ = "每活跃小时 0 次";
        public string SwitchSubText { get { return SwitchSubText_; } set { SwitchSubText_ = value; OnPropertyChanged(); } }

        private string HyperfocusCountText_ = "0";
        public string HyperfocusCountText { get { return HyperfocusCountText_; } set { HyperfocusCountText_ = value; OnPropertyChanged(); } }

        private string LateNightSubText_ = "深夜无活跃";
        public string LateNightSubText { get { return LateNightSubText_; } set { LateNightSubText_ = value; OnPropertyChanged(); } }

        private string SwimlaneSummaryText_ = string.Empty;
        public string SwimlaneSummaryText { get { return SwimlaneSummaryText_; } set { SwimlaneSummaryText_ = value; OnPropertyChanged(); } }

        private string FilterBadgeText_ = "已置顶 0 · 已屏蔽 0";
        public string FilterBadgeText { get { return FilterBadgeText_; } set { FilterBadgeText_ = value; OnPropertyChanged(); } }

        // 碎片比例条
        private string FragBarSummaryText_ = "--";
        public string FragBarSummaryText { get { return FragBarSummaryText_; } set { FragBarSummaryText_ = value; OnPropertyChanged(); } }

        private string WebRabbitHoleText_ = "网页兔子洞：今日未触发高频跨站漫游";
        public string WebRabbitHoleText { get { return WebRabbitHoleText_; } set { WebRabbitHoleText_ = value; OnPropertyChanged(); } }

        private List<FocusItemRowModel> ItemStats_ = new List<FocusItemRowModel>();
        public List<FocusItemRowModel> ItemStats { get { return ItemStats_; } set { ItemStats_ = value; OnPropertyChanged(); } }

        private List<FocusPingPongRowModel> PingPongList_ = new List<FocusPingPongRowModel>();
        public List<FocusPingPongRowModel> PingPongList { get { return PingPongList_; } set { PingPongList_ = value; OnPropertyChanged(); } }

        private List<FocusHourlySwitchBarModel> HourlySwitchBars_ = new List<FocusHourlySwitchBarModel>();
        public List<FocusHourlySwitchBarModel> HourlySwitchBars { get { return HourlySwitchBars_; } set { HourlySwitchBars_ = value; OnPropertyChanged(); } }

        private List<ChartsDataModel> HourlyFocusDurationChart_ = new List<ChartsDataModel>();
        public List<ChartsDataModel> HourlyFocusDurationChart { get { return HourlyFocusDurationChart_; } set { HourlyFocusDurationChart_ = value; OnPropertyChanged(); } }

        private List<FocusItemRowModel> PinnedChips_ = new List<FocusItemRowModel>();
        public List<FocusItemRowModel> PinnedChips { get { return PinnedChips_; } set { PinnedChips_ = value; OnPropertyChanged(); } }

        private List<FocusItemRowModel> IgnoredChips_ = new List<FocusItemRowModel>();
        public List<FocusItemRowModel> IgnoredChips { get { return IgnoredChips_; } set { IgnoredChips_ = value; OnPropertyChanged(); } }

        private List<FocusItemRowModel> PickerItems_ = new List<FocusItemRowModel>();
        public List<FocusItemRowModel> PickerItems { get { return PickerItems_; } set { PickerItems_ = value; OnPropertyChanged(); } }

        public virtual void Dispose() { }
    }
}
