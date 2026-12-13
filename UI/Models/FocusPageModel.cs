using Core.Models.Data;
using System;
using System.Collections.Generic;

namespace UI.Models
{
    public class FocusSegmentRowModel
    {
        public string TimeRangeText { get; set; }
        public string DurationShortText { get; set; }
        public bool IsHyperfocus { get; set; }
    }

    public class FocusItemCardModel
    {
        public string ItemKey { get; set; }
        public string DisplayName { get; set; }
        public string SubLabel { get; set; }
        public string TypeLabel { get; set; }
        public bool IsWeb { get; set; }
        public string IconFile { get; set; }
        public bool HasValidIcon { get; set; }
        public int TotalSeconds { get; set; }
        public string TotalShortText { get; set; }
        public string MaxStreakShortText { get; set; }
        public int MedianSeconds { get; set; }
        public string MedianShortText { get; set; }
        public int SessionCount { get; set; }
        public string SessionCountBadgeText => SessionCount > 0 ? Core.Librarys.L10n.Format("{0} 次", "{0}×", SessionCount) : "--";
        public double EffectiveFocusRate { get; set; }
        public string EffectiveFocusRateText { get; set; }
        public double GlowSize { get; set; }
        public double GlowBlurRadius { get; set; }
        public bool IsPinned { get; set; }
        public bool IsIgnored { get; set; }
        public string PinActionText { get { return IsPinned ? Core.Librarys.L10n.T("取消置顶", "Unpin") : Core.Librarys.L10n.T("置顶", "Pin"); } }
        public string IgnoreActionText { get { return IsIgnored ? Core.Librarys.L10n.T("取消屏蔽", "Unignore") : Core.Librarys.L10n.T("屏蔽", "Ignore"); } }
        public List<FocusSegmentRowModel> Segments { get; set; } = new List<FocusSegmentRowModel>();
    }

    public class FocusPageModel : UINotifyPropertyChanged
    {
        private DateTime Date_ = DateTime.Now.Date;
        public DateTime Date { get { return Date_; } set { Date_ = value; OnPropertyChanged(); } }

        private bool IsLoading_;
        public bool IsLoading { get { return IsLoading_; } set { IsLoading_ = value; OnPropertyChanged(); } }

        private bool HasData_;
        public bool HasData { get { return HasData_; } set { HasData_ = value; OnPropertyChanged(); } }

        private bool ShowActiveRangeOnly_ = true;
        public bool ShowActiveRangeOnly { get { return ShowActiveRangeOnly_; } set { ShowActiveRangeOnly_ = value; OnPropertyChanged(); } }

        private bool ShowOverviewBar_;
        public bool ShowOverviewBar { get { return ShowOverviewBar_; } set { ShowOverviewBar_ = value; OnPropertyChanged(); } }

        private DateTime WindowStart_ = DateTime.Today;
        public DateTime WindowStart { get { return WindowStart_; } set { WindowStart_ = value; OnPropertyChanged(); } }

        private DateTime WindowEnd_ = DateTime.Today.AddDays(1);
        public DateTime WindowEnd { get { return WindowEnd_; } set { WindowEnd_ = value; OnPropertyChanged(); } }

        private List<FocusLaneInfo> Lanes_ = new List<FocusLaneInfo>();
        public List<FocusLaneInfo> Lanes { get { return Lanes_; } set { Lanes_ = value; OnPropertyChanged(); } }

        private List<FocusTimelineSegment> Segments_ = new List<FocusTimelineSegment>();
        public List<FocusTimelineSegment> Segments { get { return Segments_; } set { Segments_ = value; OnPropertyChanged(); } }

        private List<FocusCategoryLegendItem> CategoryLegends_ = new List<FocusCategoryLegendItem>();
        public List<FocusCategoryLegendItem> CategoryLegends { get { return CategoryLegends_; } set { CategoryLegends_ = value; OnPropertyChanged(); } }

        private string FragmentPercentText_ = "0";
        public string FragmentPercentText { get { return FragmentPercentText_; } set { FragmentPercentText_ = value; OnPropertyChanged(); } }

        private string FragmentDurationText_ = "--";
        public string FragmentDurationText { get { return FragmentDurationText_; } set { FragmentDurationText_ = value; OnPropertyChanged(); } }

        private string SwitchCountText_ = "0";
        public string SwitchCountText { get { return SwitchCountText_; } set { SwitchCountText_ = value; OnPropertyChanged(); } }

        private string SwitchSubText_ = "--";
        public string SwitchSubText { get { return SwitchSubText_; } set { SwitchSubText_ = value; OnPropertyChanged(); } }

        private string EffectiveFocusPercentText_ = "0";
        public string EffectiveFocusPercentText { get { return EffectiveFocusPercentText_; } set { EffectiveFocusPercentText_ = value; OnPropertyChanged(); } }

        private string EffectiveFocusDurationText_ = "--";
        public string EffectiveFocusDurationText { get { return EffectiveFocusDurationText_; } set { EffectiveFocusDurationText_ = value; OnPropertyChanged(); } }

        private List<FocusItemCardModel> ItemCards_ = new List<FocusItemCardModel>();
        public List<FocusItemCardModel> ItemCards { get { return ItemCards_; } set { ItemCards_ = value; OnPropertyChanged(); } }

        private bool IsDetailModalOpen_;
        public bool IsDetailModalOpen { get { return IsDetailModalOpen_; } set { IsDetailModalOpen_ = value; OnPropertyChanged(); } }

        private FocusItemCardModel SelectedItemDetail_;
        public FocusItemCardModel SelectedItemDetail { get { return SelectedItemDetail_; } set { SelectedItemDetail_ = value; OnPropertyChanged(); } }

        public virtual void Dispose() { }
    }
}
