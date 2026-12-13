using Core.Librarys;
using Core.Models.Config;
using Core.Models.Data;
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
    public class SettingPageModel : ModelBase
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
        public int FocusTopX { get { return FocusTopX_; } set { FocusTopX_ = value; OnPropertyChanged(); OnPropertyChanged(nameof(FocusTopXText)); } }
        public string FocusTopXText => L10n.Format("{0} 项", "{0}", FocusTopX);

        private bool FocusShowOverviewBar_;
        public bool FocusShowOverviewBar { get { return FocusShowOverviewBar_; } set { FocusShowOverviewBar_ = value; OnPropertyChanged(); } }

        private bool FocusIgnoreCategoryColor_;
        public bool FocusIgnoreCategoryColor { get { return FocusIgnoreCategoryColor_; } set { FocusIgnoreCategoryColor_ = value; OnPropertyChanged(); } }

        private int FocusHyperfocusMinutes_ = 90;
        public int FocusHyperfocusMinutes { get { return FocusHyperfocusMinutes_; } set { FocusHyperfocusMinutes_ = value; OnPropertyChanged(); OnPropertyChanged(nameof(FocusHyperfocusMinutesText)); } }
        public string FocusHyperfocusMinutesText => L10n.Format("{0} 分", "{0}m", FocusHyperfocusMinutes);

        private SelectItemModel FocusRankMode_;
        public SelectItemModel FocusRankMode { get { return FocusRankMode_; } set { FocusRankMode_ = value; OnPropertyChanged(); } }

        private List<SelectItemModel> FocusRankModeOptions_ = new List<SelectItemModel>();
        public List<SelectItemModel> FocusRankModeOptions { get { return FocusRankModeOptions_; } set { FocusRankModeOptions_ = value; OnPropertyChanged(); } }

        private bool FocusFilterInternalPages_ = true;
        public bool FocusFilterInternalPages { get { return FocusFilterInternalPages_; } set { FocusFilterInternalPages_ = value; OnPropertyChanged(); } }

        // 数据库维护配置
        private bool IsAutoBackupDb_;
        public bool IsAutoBackupDb { get { return IsAutoBackupDb_; } set { IsAutoBackupDb_ = value; OnPropertyChanged(); } }

        private string DbStatusText_ = L10n.T("检测中...", "Checking...");
        public string DbStatusText { get { return DbStatusText_; } set { DbStatusText_ = value; OnPropertyChanged(); } }

        private bool IsDbMaintaining_;
        public bool IsDbMaintaining { get { return IsDbMaintaining_; } set { IsDbMaintaining_ = value; OnPropertyChanged(); } }

        // 旧版数据库导入
        private ObservableCollection<LegacyDbCandidate> LegacyCandidates_ = new ObservableCollection<LegacyDbCandidate>();
        public ObservableCollection<LegacyDbCandidate> LegacyCandidates { get { return LegacyCandidates_; } set { LegacyCandidates_ = value; OnPropertyChanged(); } }

        private bool IsShowingLegacyCandidates_;
        public bool IsShowingLegacyCandidates { get { return IsShowingLegacyCandidates_; } set { IsShowingLegacyCandidates_ = value; OnPropertyChanged(); } }

        private string LegacyImportHintText_ = L10n.T(
            "原版 Tai 数据库位于旧软件解压目录下的 Data\\data.db，导入时同步迁入配置与图标",
            "Legacy Tai stores its database at <LegacyDir>\\Data\\data.db; config and missing icons will also be migrated");
        public string LegacyImportHintText { get { return LegacyImportHintText_; } set { LegacyImportHintText_ = value; OnPropertyChanged(); } }
    }
}
