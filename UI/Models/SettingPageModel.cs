using Core.Models.Config;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using UI.Controls.Select;

namespace UI.Models
{
    public class SettingPageModel : UINotifyPropertyChanged
    {
        private object data;
        public object Data { get { return data; } set { data = value; OnPropertyChanged(); } }

        private ObservableCollection<string> TabbarData_;
        /// <summary>
        /// tabbar data
        /// </summary>
        public ObservableCollection<string> TabbarData { get { return TabbarData_; } set { TabbarData_ = value; OnPropertyChanged(); } }

        private int TabbarSelectedIndex_;
        /// <summary>
        /// tabbar selected item index
        /// </summary>
        public int TabbarSelectedIndex { get { return TabbarSelectedIndex_; } set { TabbarSelectedIndex_ = value; OnPropertyChanged(); } }

        private string version;
        /// <summary>
        /// 软件版本号
        /// </summary>
        public string Version { get { return version; } set { version = value; OnPropertyChanged(); } }

        private Visibility CheckUpdateBtnVisibility_ = Visibility.Visible;
        public Visibility CheckUpdateBtnVisibility { get { return CheckUpdateBtnVisibility_; } set { CheckUpdateBtnVisibility_ = value; OnPropertyChanged(); } }


        private DateTime DelDataStartMonthDate_;
        public DateTime DelDataStartMonthDate { get { return DelDataStartMonthDate_; } set { DelDataStartMonthDate_ = value; OnPropertyChanged(); } }

        private DateTime DelDataEndMonthDate_;
        public DateTime DelDataEndMonthDate { get { return DelDataEndMonthDate_; } set { DelDataEndMonthDate_ = value; OnPropertyChanged(); } }

        private DateTime ExportDataStartMonthDate_;
        public DateTime ExportDataStartMonthDate { get { return ExportDataStartMonthDate_; } set { ExportDataStartMonthDate_ = value; OnPropertyChanged(); } }

        private DateTime ExportDataEndMonthDate_;
        public DateTime ExportDataEndMonthDate { get { return ExportDataEndMonthDate_; } set { ExportDataEndMonthDate_ = value; OnPropertyChanged(); } }

        // 专注页配置
        private int FocusTopX_ = 3;
        public int FocusTopX { get { return FocusTopX_; } set { FocusTopX_ = value; OnPropertyChanged(); } }

        private bool FocusShowOverviewBar_;
        public bool FocusShowOverviewBar { get { return FocusShowOverviewBar_; } set { FocusShowOverviewBar_ = value; OnPropertyChanged(); } }

        private bool FocusIgnoreCategoryColor_;
        public bool FocusIgnoreCategoryColor { get { return FocusIgnoreCategoryColor_; } set { FocusIgnoreCategoryColor_ = value; OnPropertyChanged(); } }

        private int FocusHyperfocusMinutes_ = 90;
        public int FocusHyperfocusMinutes { get { return FocusHyperfocusMinutes_; } set { FocusHyperfocusMinutes_ = value; OnPropertyChanged(); } }

        private SelectItemModel FocusRankMode_;
        public SelectItemModel FocusRankMode { get { return FocusRankMode_; } set { FocusRankMode_ = value; OnPropertyChanged(); } }

        private List<SelectItemModel> FocusRankModeOptions_ = new List<SelectItemModel>();
        public List<SelectItemModel> FocusRankModeOptions { get { return FocusRankModeOptions_; } set { FocusRankModeOptions_ = value; OnPropertyChanged(); } }

        private bool FocusFilterInternalPages_ = true;
        public bool FocusFilterInternalPages { get { return FocusFilterInternalPages_; } set { FocusFilterInternalPages_ = value; OnPropertyChanged(); } }
    }
}
