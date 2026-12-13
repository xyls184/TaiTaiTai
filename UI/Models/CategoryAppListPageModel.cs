using Core.Models;
using Core.Models.Db;
using System.Collections.Generic;
using System.Windows;
using UI.Controls.Select;
using UI.Models.CategoryAppList;

namespace UI.Models
{
    public class CategoryDetailNavParam
    {
        public string CategoryName { get; set; }
        public int InitialTab { get; set; }
        public UI.Models.Category.CategoryModel AppCategory { get; set; }
        public WebSiteCategoryModel WebCategory { get; set; }
    }

    public class CategoryDetailItemModel
    {
        public int Id { get; set; }
        public bool IsWeb { get; set; }
        public string DisplayName { get; set; }
        public string SubText { get; set; }
        public string IconFile { get; set; }
        public bool HasValidIcon { get; set; }
        public int TotalSeconds { get; set; }
        public string DurationText { get; set; }
        public string InitialLetter { get; set; }
        public object RawModel { get; set; }
    }

    public class CategoryAppListPageModel : ModelBase
    {
        private UI.Models.Category.CategoryModel Category_;
        public UI.Models.Category.CategoryModel Category { get { return Category_; } set { Category_ = value; OnPropertyChanged(); } }

        private string CategoryName_ = string.Empty;
        public string CategoryName { get { return CategoryName_; } set { CategoryName_ = value; OnPropertyChanged(); } }

        private string CategoryColor_ = "#0EA5E9";
        public string CategoryColor { get { return CategoryColor_; } set { CategoryColor_ = value; OnPropertyChanged(); } }

        private string CategoryIconFile_;
        public string CategoryIconFile { get { return CategoryIconFile_; } set { CategoryIconFile_ = value; OnPropertyChanged(); } }

        private int ActiveTabIndex_;
        public int ActiveTabIndex { get { return ActiveTabIndex_; } set { ActiveTabIndex_ = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsAppTabActive)); OnPropertyChanged(nameof(IsWebTabActive)); OnPropertyChanged(nameof(ChooseModalTitle)); } }

        public bool IsAppTabActive => ActiveTabIndex == 0;
        public bool IsWebTabActive => ActiveTabIndex == 1;
        public string ChooseModalTitle => ActiveTabIndex == 0
            ? Core.Librarys.L10n.T("管理分类应用", "Manage Category Apps")
            : Core.Librarys.L10n.T("管理分类网页", "Manage Category Sites");

        private int AppCount_;
        public int AppCount { get { return AppCount_; } set { AppCount_ = value; OnPropertyChanged(); } }

        private int WebCount_;
        public int WebCount { get { return WebCount_; } set { WebCount_ = value; OnPropertyChanged(); } }

        private string ListSearchText_ = string.Empty;
        public string ListSearchText { get { return ListSearchText_; } set { ListSearchText_ = value; OnPropertyChanged(); } }

        private List<SelectItemModel> SortOptions_ = new List<SelectItemModel>();
        public List<SelectItemModel> SortOptions { get { return SortOptions_; } set { SortOptions_ = value; OnPropertyChanged(); } }

        private SelectItemModel SelectedSortOption_;
        public SelectItemModel SelectedSortOption { get { return SelectedSortOption_; } set { SelectedSortOption_ = value; OnPropertyChanged(); } }

        private List<CategoryDetailItemModel> DisplayItems_ = new List<CategoryDetailItemModel>();
        public List<CategoryDetailItemModel> DisplayItems { get { return DisplayItems_; } set { DisplayItems_ = value; OnPropertyChanged(); } }

        private CategoryDetailItemModel SelectedDisplayItem_;
        public CategoryDetailItemModel SelectedDisplayItem { get { return SelectedDisplayItem_; } set { SelectedDisplayItem_ = value; OnPropertyChanged(); } }

        private List<AppModel> Data_;
        public List<AppModel> Data { get { return Data_; } set { Data_ = value; OnPropertyChanged(); } }

        private List<ChooseAppModel> AppList_;
        public List<ChooseAppModel> AppList { get { return AppList_; } set { AppList_ = value; OnPropertyChanged(); } }

        private List<CategoryWebSiteListPageModel.OptionModel> WebSiteOptionList_;
        public List<CategoryWebSiteListPageModel.OptionModel> WebSiteOptionList { get { return WebSiteOptionList_; } set { WebSiteOptionList_ = value; OnPropertyChanged(); } }

        private Visibility ChooseVisibility_ = Visibility.Hidden;
        public Visibility ChooseVisibility { get { return ChooseVisibility_; } set { ChooseVisibility_ = value; OnPropertyChanged(); } }

        private AppModel SelectedItem_;
        public AppModel SelectedItem { get { return SelectedItem_; } set { SelectedItem_ = value; OnPropertyChanged(); } }

        private string SearchInput_;
        public string SearchInput { get { return SearchInput_; } set { SearchInput_ = value; OnPropertyChanged(); } }
    }
}
