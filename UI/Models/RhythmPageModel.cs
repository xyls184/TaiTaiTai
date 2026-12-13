using Core.Models.Data;
using System;
using System.Collections.Generic;
using System.Windows.Media;

namespace UI.Models
{
    public class FocusTimeSlot
    {
        public int StartMinute { get; set; }
        public int EndMinute { get; set; }
        public string Label { get; set; }
    }

    public class FocusFragBucketModel
    {
        public string Label { get; set; }
        public int Count { get; set; }
        public string PercentNumber { get; set; }
        public string PercentText { get; set; }
        public double BarRatio { get; set; }
    }

    public class FocusPingPongCardModel
    {
        public string ItemAName { get; set; }
        public string ItemAIconFile { get; set; }
        public bool ItemAHasValidIcon { get; set; }
        public bool ItemAIsWeb { get; set; }
        public string ItemBName { get; set; }
        public string ItemBIconFile { get; set; }
        public bool ItemBHasValidIcon { get; set; }
        public bool ItemBIsWeb { get; set; }
        public int RoundTrips { get; set; }
        public double BarRatio { get; set; }
        public string SummaryText { get; set; }
    }

    public class RhythmPageModel : UINotifyPropertyChanged
    {
        private DateTime Date_ = DateTime.Now.Date;
        public DateTime Date { get { return Date_; } set { Date_ = value; OnPropertyChanged(); } }

        private bool IsLoading_;
        public bool IsLoading { get { return IsLoading_; } set { IsLoading_ = value; OnPropertyChanged(); } }

        private bool HasData_;
        public bool HasData { get { return HasData_; } set { HasData_ = value; OnPropertyChanged(); } }

        private List<FocusRhythmEvent> RhythmEvents_ = new List<FocusRhythmEvent>();
        public List<FocusRhythmEvent> RhythmEvents { get { return RhythmEvents_; } set { RhythmEvents_ = value; OnPropertyChanged(); } }

        private List<DateTime> SwitchTimestamps_ = new List<DateTime>();
        public List<DateTime> SwitchTimestamps { get { return SwitchTimestamps_; } set { SwitchTimestamps_ = value; OnPropertyChanged(); } }

        private FocusTimeSlot SelectedSlot_;
        public FocusTimeSlot SelectedSlot { get { return SelectedSlot_; } set { SelectedSlot_ = value; OnPropertyChanged(); } }

        private string RangeHeaderText_ = "--";
        public string RangeHeaderText { get { return RangeHeaderText_; } set { RangeHeaderText_ = value; OnPropertyChanged(); } }

        private string DetailScopeTitle_ = "全天";
        public string DetailScopeTitle { get { return DetailScopeTitle_; } set { DetailScopeTitle_ = value; OnPropertyChanged(); } }

        private string DetailMetaText_ = "--";
        public string DetailMetaText { get { return DetailMetaText_; } set { DetailMetaText_ = value; OnPropertyChanged(); } }

        private string DetailRangeText_ = "--";
        public string DetailRangeText { get { return DetailRangeText_; } set { DetailRangeText_ = value; OnPropertyChanged(); } }

        private List<FocusFragBucketModel> FragBuckets_ = new List<FocusFragBucketModel>();
        public List<FocusFragBucketModel> FragBuckets { get { return FragBuckets_; } set { FragBuckets_ = value; OnPropertyChanged(); } }

        private string WebRoamingText_ = "--";
        public string WebRoamingText { get { return WebRoamingText_; } set { WebRoamingText_ = value; OnPropertyChanged(); } }

        private List<FocusPingPongCardModel> PingPongList_ = new List<FocusPingPongCardModel>();
        public List<FocusPingPongCardModel> PingPongList { get { return PingPongList_; } set { PingPongList_ = value; OnPropertyChanged(); } }

        private Brush AdaptiveSwitchBrush_ = new SolidColorBrush(Color.FromRgb(91, 141, 239));
        public Brush AdaptiveSwitchBrush { get { return AdaptiveSwitchBrush_; } set { AdaptiveSwitchBrush_ = value; OnPropertyChanged(); } }

        public virtual void Dispose() { }
    }
}
