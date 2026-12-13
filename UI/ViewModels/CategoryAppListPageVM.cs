using Core.Models;
using Core.Models.Db;
using Core.Servicers.Interfaces;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using UI.Controls;
using UI.Controls.Focus;
using UI.Controls.Select;
using UI.Models;
using UI.Models.CategoryAppList;
using UI.Views;

namespace UI.ViewModels
{
    public class CategoryAppListPageVM : CategoryAppListPageModel
    {
        private readonly IAppData appData;
        private readonly IWebData _webData;
        private readonly ICategorys _categorys;
        private readonly MainViewModel mainVM;
        private readonly IFocusData _focusData;

        private Core.Models.CategoryModel _appCategory;
        private WebSiteCategoryModel _webCategory;
        private List<AppModel> _allCategoryApps = new List<AppModel>();
        private List<WebSiteModel> _allCategoryWebSites = new List<WebSiteModel>();
        private List<ChooseAppModel> _allAppOptions = new List<ChooseAppModel>();
        private List<CategoryWebSiteListPageModel.OptionModel> _allWebOptions = new List<CategoryWebSiteListPageModel.OptionModel>();
        private bool _disposed;

        private static readonly Encoding Gb18030Encoding = InitializeGb18030();
        private static readonly CultureInfo ZhCulture = CultureInfo.GetCultureInfo("zh-CN");
        private static readonly int[] GbFirstLetterBounds =
        {
            0xB0A1, 0xB0C5, 0xB2C1, 0xB4EE, 0xB6EA, 0xB7A2, 0xB8C1, 0xB9FE,
            0xBBF7, 0xBFA6, 0xC0AC, 0xC2E8, 0xC4C3, 0xC5B6, 0xC5BE, 0xC6DA,
            0xC8BB, 0xC8F6, 0xCBFA, 0xCDDA, 0xCEF4, 0xD1B9, 0xD4D1
        };
        private static readonly string[] GbFirstLetters =
        {
            "A", "B", "C", "D", "E", "F", "G", "H",
            "J", "K", "L", "M", "N", "O", "P", "Q",
            "R", "S", "T", "W", "X", "Y", "Z"
        };

        public Command GoBackCommand { get; set; }
        public Command SwitchTabCommand { get; set; }
        public Command ShowChooseCommand { get; set; }
        public Command ChoosedCommand { get; set; }
        public Command GotoDetailCommand { get; set; }
        public Command SearchCommand { get; set; }
        public Command ChooseCloseCommand { get; set; }
        public Command DelCommand { get; set; }

        public CategoryAppListPageVM(IAppData appData, IWebData webData, ICategorys categorys, MainViewModel mainVM, IFocusData focusData)
        {
            this.appData = appData;
            _webData = webData;
            _categorys = categorys;
            this.mainVM = mainVM;
            _focusData = focusData;

            SortOptions = new List<SelectItemModel>
            {
                new SelectItemModel { Id = 0, Name = Core.Librarys.L10n.T("按首字母", "Name A–Z") },
                new SelectItemModel { Id = 1, Name = Core.Librarys.L10n.T("按时长", "Duration") }
            };
            SelectedSortOption = SortOptions[0];

            GoBackCommand = new Command(new Action<object>(_ => mainVM.PageContainer?.Back()));
            SwitchTabCommand = new Command(new Action<object>(OnSwitchTab));
            ShowChooseCommand = new Command(new Action<object>(OnShowChoose));
            ChoosedCommand = new Command(new Action<object>(OnChoosed));
            GotoDetailCommand = new Command(new Action<object>(OnGotoDetail));
            SearchCommand = new Command(new Action<object>(OnSearch));
            ChooseCloseCommand = new Command(new Action<object>(OnChooseClose));
            DelCommand = new Command(new Action<object>(OnDel));

            PropertyChanged += CategoryAppListPageVM_PropertyChanged;
            LoadData();
        }

        private static Encoding InitializeGb18030()
        {
            try
            {
                return Encoding.GetEncoding("GB18030");
            }
            catch
            {
                return null;
            }
        }

        public override void Dispose()
        {
            _disposed = true;
            PropertyChanged -= CategoryAppListPageVM_PropertyChanged;
            base.Dispose();
            Data = null;
            AppList = null;
            WebSiteOptionList = null;
            DisplayItems = null;
        }

        private void CategoryAppListPageVM_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ListSearchText)
                || e.PropertyName == nameof(ActiveTabIndex)
                || e.PropertyName == nameof(SelectedSortOption))
            {
                RebuildDisplayItems();
            }
            else if (e.PropertyName == nameof(SearchInput))
            {
                Search(SearchInput);
            }
        }

        private void OnSwitchTab(object obj)
        {
            if (obj == null) return;
            if (int.TryParse(obj.ToString(), out int tabIndex) && (tabIndex == 0 || tabIndex == 1))
            {
                ActiveTabIndex = tabIndex;
            }
        }

        private void OnDel(object obj)
        {
            var item = (obj as CategoryDetailItemModel) ?? SelectedDisplayItem;
            if (item == null) return;

            if (item.IsWeb)
            {
                _webData.UpdateWebSitesCategory(new int[] { item.Id }, 0);
                _allCategoryWebSites.RemoveAll(s => s.ID == item.Id);
                WebCount = _allCategoryWebSites.Count;
            }
            else
            {
                var app = appData.GetApp(item.Id);
                if (app != null)
                {
                    app.CategoryID = 0;
                    app.Category = null;
                    appData.UpdateApp(app);
                }
                _allCategoryApps.RemoveAll(a => a.ID == item.Id);
                Data = _allCategoryApps.ToList();
                AppCount = _allCategoryApps.Count;
            }

            _focusData?.InvalidateCache();
            RebuildDisplayItems();
        }

        private void OnChooseClose(object obj)
        {
            ChooseVisibility = Visibility.Collapsed;
            SearchInput = string.Empty;
        }

        private void OnSearch(object obj)
        {
            Search(obj?.ToString() ?? SearchInput);
        }

        private void OnGotoDetail(object obj)
        {
            var item = (obj as CategoryDetailItemModel) ?? SelectedDisplayItem;
            if (item == null || item.RawModel == null) return;

            if (item.IsWeb)
            {
                mainVM.Data = item.RawModel;
                mainVM.Uri = nameof(WebSiteDetailPage);
            }
            else
            {
                mainVM.Data = item.RawModel;
                mainVM.Uri = nameof(DetailPage);
            }
        }

        private void OnChoosed(object obj)
        {
            ChooseVisibility = Visibility.Collapsed;
            SearchInput = string.Empty;

            if (ActiveTabIndex == 0)
            {
                ApplyAppSelections();
            }
            else
            {
                ApplyWebSelections();
            }
        }

        private void ApplyAppSelections()
        {
            var source = _allAppOptions.Count > 0 ? _allAppOptions : (AppList ?? new List<ChooseAppModel>());
            var selected = source.Where(x => x.IsChoosed).ToList();

            if (_appCategory == null && selected.Count > 0)
            {
                _appCategory = _categorys.Create(new Core.Models.CategoryModel
                {
                    Name = CategoryName,
                    Color = string.IsNullOrWhiteSpace(CategoryColor) ? "#0EA5E9" : CategoryColor,
                    IconFile = string.IsNullOrWhiteSpace(CategoryIconFile)
                        ? "pack://application:,,,/Tai;component/Resources/Emoji/(10).png"
                        : CategoryIconFile,
                    IsDirectoryMath = false,
                    Directories = "[]"
                });
                Category = new UI.Models.Category.CategoryModel { Data = _appCategory, Count = selected.Count };
            }

            if (_appCategory == null)
            {
                return;
            }

            var existingIds = new HashSet<int>(_allCategoryApps.Select(a => a.ID));
            var nextApps = new List<AppModel>();

            foreach (var item in source)
            {
                var app = appData.GetApp(item.App.ID);
                if (app == null) continue;

                if (item.IsChoosed)
                {
                    if (app.CategoryID != _appCategory.ID)
                    {
                        app.CategoryID = _appCategory.ID;
                        app.Category = _appCategory;
                        appData.UpdateApp(app);
                    }
                    nextApps.Add(app);
                }
                else if (existingIds.Contains(app.ID))
                {
                    app.CategoryID = 0;
                    app.Category = null;
                    appData.UpdateApp(app);
                }
            }

            _allCategoryApps = nextApps;
            Data = _allCategoryApps.ToList();
            AppCount = _allCategoryApps.Count;
            _focusData?.InvalidateCache();
            RebuildDisplayItems();
        }

        private void ApplyWebSelections()
        {
            var source = _allWebOptions.Count > 0 ? _allWebOptions : (WebSiteOptionList ?? new List<CategoryWebSiteListPageModel.OptionModel>());
            var addSites = source.Where(m => m.IsChecked && !_allCategoryWebSites.Any(s => s.ID == m.WebSite.ID)).Select(m => m.WebSite).ToList();
            var removeIds = source.Where(m => !m.IsChecked && _allCategoryWebSites.Any(s => s.ID == m.WebSite.ID)).Select(m => m.WebSite.ID).ToList();

            if (_webCategory == null && addSites.Count > 0)
            {
                _webCategory = _webData.CreateWebSiteCategory(new WebSiteCategoryModel
                {
                    Name = CategoryName,
                    Color = string.IsNullOrWhiteSpace(CategoryColor) ? "#0EA5E9" : CategoryColor,
                    IconFile = string.IsNullOrWhiteSpace(CategoryIconFile)
                        ? "pack://application:,,,/Tai;component/Resources/Emoji/(10).png"
                        : CategoryIconFile
                });
            }

            if (_webCategory == null)
            {
                return;
            }

            if (removeIds.Count > 0)
            {
                _webData.UpdateWebSitesCategory(removeIds.ToArray(), 0);
                var removeSet = new HashSet<int>(removeIds);
                _allCategoryWebSites.RemoveAll(s => removeSet.Contains(s.ID));
            }
            if (addSites.Count > 0)
            {
                _webData.UpdateWebSitesCategory(addSites.Select(s => s.ID).ToArray(), _webCategory.ID);
                foreach (var s in addSites)
                {
                    s.CategoryID = _webCategory.ID;
                    _allCategoryWebSites.Add(s);
                }
            }

            WebCount = _allCategoryWebSites.Count;
            _focusData?.InvalidateCache();
            RebuildDisplayItems();
        }

        private void OnShowChoose(object obj)
        {
            SearchInput = string.Empty;
            ChooseVisibility = Visibility.Visible;
            if (ActiveTabIndex == 0)
            {
                LoadApps();
            }
            else
            {
                LoadWebSites();
            }
        }

        private void LoadData()
        {
            object navData = mainVM.Data;
            Task.Run(() =>
            {
                string catName = null;
                string catColor = "#0EA5E9";
                string catIcon = null;
                int initialTab = 0;
                UI.Models.Category.CategoryModel appCatVm = null;
                Core.Models.CategoryModel appCat = null;
                WebSiteCategoryModel webCat = null;

                if (navData is CategoryDetailNavParam navParam)
                {
                    catName = navParam.CategoryName;
                    initialTab = navParam.InitialTab;
                    appCatVm = navParam.AppCategory;
                    appCat = navParam.AppCategory?.Data;
                    webCat = navParam.WebCategory;
                }
                else if (navData is UI.Models.Category.CategoryModel vmCat)
                {
                    appCatVm = vmCat;
                    appCat = vmCat.Data;
                    catName = appCat?.Name;
                    initialTab = 0;
                }
                else if (navData is WebSiteCategoryModel wCat)
                {
                    webCat = wCat;
                    catName = wCat.Name;
                    initialTab = 1;
                }

                if (appCat == null && !string.IsNullOrWhiteSpace(catName))
                {
                    appCat = (_categorys.GetCategories() ?? new List<Core.Models.CategoryModel>())
                        .FirstOrDefault(c => string.Equals(c.Name, catName, StringComparison.OrdinalIgnoreCase));
                    if (appCat != null)
                    {
                        appCatVm = new UI.Models.Category.CategoryModel { Data = appCat };
                    }
                }
                if (webCat == null && !string.IsNullOrWhiteSpace(catName))
                {
                    webCat = (_webData.GetWebSiteCategories() ?? new List<WebSiteCategoryModel>())
                        .FirstOrDefault(c => string.Equals(c.Name, catName, StringComparison.OrdinalIgnoreCase));
                }

                if (appCat != null)
                {
                    if (!string.IsNullOrWhiteSpace(appCat.Color)) catColor = appCat.Color;
                    if (!string.IsNullOrWhiteSpace(appCat.IconFile)) catIcon = appCat.IconFile;
                }
                else if (webCat != null)
                {
                    if (!string.IsNullOrWhiteSpace(webCat.Color)) catColor = webCat.Color;
                    if (!string.IsNullOrWhiteSpace(webCat.IconFile)) catIcon = webCat.IconFile;
                }

                var apps = appCat != null
                    ? (appData.GetAppsByCategoryID(appCat.ID) ?? new List<AppModel>())
                    : new List<AppModel>();
                var sites = webCat != null
                    ? (_webData.GetWebSites(webCat.ID) ?? new List<WebSiteModel>())
                    : new List<WebSiteModel>();

                Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (_disposed) return;
                    _appCategory = appCat;
                    _webCategory = webCat;
                    Category = appCatVm;
                    CategoryName = catName ?? string.Empty;
                    CategoryColor = catColor;
                    CategoryIconFile = catIcon;
                    _allCategoryApps = apps;
                    _allCategoryWebSites = sites;
                    Data = apps.ToList();
                    AppCount = apps.Count;
                    WebCount = sites.Count;
                    ActiveTabIndex = initialTab;
                    RebuildDisplayItems();
                }));
            });
        }

        private void RebuildDisplayItems()
        {
            string query = (ListSearchText ?? string.Empty).Trim();
            bool sortByAlpha = SelectedSortOption == null || SelectedSortOption.Id == 0;

            IEnumerable<CategoryDetailItemModel> items;
            if (ActiveTabIndex == 0)
            {
                items = _allCategoryApps.Select(app =>
                {
                    string display = GetAppDisplayName(app);
                    return new CategoryDetailItemModel
                    {
                        Id = app.ID,
                        IsWeb = false,
                        DisplayName = display,
                        SubText = app.Name ?? string.Empty,
                        IconFile = app.IconFile,
                        HasValidIcon = FocusFormatHelper.HasValidIconFile(app.IconFile),
                        TotalSeconds = app.TotalTime,
                        DurationText = FocusFormatHelper.FormatShortDuration(app.TotalTime),
                        InitialLetter = GetInitialLetter(display),
                        RawModel = app
                    };
                });
            }
            else
            {
                items = _allCategoryWebSites.Select(site =>
                {
                    string display = GetSiteDisplayName(site);
                    return new CategoryDetailItemModel
                    {
                        Id = site.ID,
                        IsWeb = true,
                        DisplayName = display,
                        SubText = site.Domain ?? string.Empty,
                        IconFile = site.IconFile,
                        HasValidIcon = FocusFormatHelper.HasValidIconFile(site.IconFile),
                        TotalSeconds = site.Duration,
                        DurationText = FocusFormatHelper.FormatShortDuration(site.Duration),
                        InitialLetter = GetInitialLetter(display),
                        RawModel = site
                    };
                });
            }

            if (!string.IsNullOrEmpty(query))
            {
                string q = query.ToLowerInvariant();
                items = items.Where(it =>
                    (it.DisplayName != null && it.DisplayName.ToLowerInvariant().Contains(q))
                    || (it.SubText != null && it.SubText.ToLowerInvariant().Contains(q)));
            }

            if (sortByAlpha)
            {
                var cnComparer = StringComparer.Create(ZhCulture, true);
                items = items
                    .OrderBy(it => it.InitialLetter == "#" ? 1 : 0)
                    .ThenBy(it => it.InitialLetter, StringComparer.Ordinal)
                    .ThenBy(it => it.DisplayName, cnComparer);
            }
            else
            {
                items = items
                    .OrderByDescending(it => it.TotalSeconds)
                    .ThenBy(it => it.DisplayName, StringComparer.OrdinalIgnoreCase);
            }

            DisplayItems = items.ToList();
        }

        private void LoadApps()
        {
            int catId = _appCategory?.ID ?? -1;
            Task.Run(() =>
            {
                var list = new List<ChooseAppModel>();
                var cnComparer = StringComparer.Create(ZhCulture, true);
                foreach (var item in appData.GetAllApps() ?? new List<AppModel>())
                {
                    bool isChoosed = catId > 0 && item.CategoryID == catId;
                    if (!isChoosed && item.CategoryID != 0) continue;

                    string display = GetAppDisplayName(item);
                    list.Add(new ChooseAppModel
                    {
                        App = item,
                        IsChoosed = isChoosed,
                        Value = new SelectItemModel
                        {
                            Name = display,
                            Img = item.IconFile
                        }
                    });
                }

                list = list
                    .OrderByDescending(m => m.IsChoosed)
                    .ThenBy(m => GetInitialLetter(m.Value.Name) == "#" ? 1 : 0)
                    .ThenBy(m => GetInitialLetter(m.Value.Name), StringComparer.Ordinal)
                    .ThenBy(m => m.Value.Name, cnComparer)
                    .ToList();

                Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (_disposed) return;
                    _allAppOptions = list;
                    AppList = list;
                }));
            });
        }

        private void LoadWebSites()
        {
            int catId = _webCategory?.ID ?? -1;
            var currentSites = _allCategoryWebSites.ToList();
            Task.Run(() =>
            {
                var cnComparer = StringComparer.Create(ZhCulture, true);
                var unset = _webData.GetUnSetCategoryWebSites() ?? new List<WebSiteModel>();
                var combined = currentSites.Concat(unset)
                    .GroupBy(s => s.ID)
                    .Select(g => g.First())
                    .ToList();

                var list = combined.Select(site =>
                {
                    string display = GetSiteDisplayName(site);
                    return new CategoryWebSiteListPageModel.OptionModel
                    {
                        IsChecked = catId > 0 && site.CategoryID == catId,
                        OptionValue = new SelectItemModel
                        {
                            Name = string.IsNullOrWhiteSpace(site.Domain) ? display : $"{display} - {site.Domain}",
                            Img = site.IconFile
                        },
                        WebSite = site
                    };
                })
                .OrderByDescending(m => m.IsChecked)
                .ThenBy(m => GetInitialLetter(m.OptionValue.Name) == "#" ? 1 : 0)
                .ThenBy(m => GetInitialLetter(m.OptionValue.Name), StringComparer.Ordinal)
                .ThenBy(m => m.OptionValue.Name, cnComparer)
                .ToList();

                Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (_disposed) return;
                    _allWebOptions = list;
                    WebSiteOptionList = list;
                }));
            });
        }

        private void Search(string keyword)
        {
            string kw = (keyword ?? string.Empty).Trim().ToLowerInvariant();
            if (kw == "vscode") kw = "visual studio code";
            else if (kw == "ps") kw = "photoshop";

            if (ActiveTabIndex == 0)
            {
                if (_allAppOptions == null || _allAppOptions.Count == 0) return;
                foreach (var item in _allAppOptions)
                {
                    bool match = string.IsNullOrEmpty(kw)
                        || (item.App.Description != null && item.App.Description.ToLowerInvariant().Contains(kw))
                        || (item.App.Name != null && item.App.Name.ToLowerInvariant().Contains(kw))
                        || (item.App.Alias != null && item.App.Alias.ToLowerInvariant().Contains(kw));
                    item.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
                }
                AppList = _allAppOptions.ToList();
            }
            else
            {
                if (_allWebOptions == null) return;
                if (string.IsNullOrEmpty(kw))
                {
                    WebSiteOptionList = _allWebOptions.ToList();
                }
                else
                {
                    WebSiteOptionList = _allWebOptions.Where(m =>
                        (m.WebSite.Title != null && m.WebSite.Title.ToLowerInvariant().Contains(kw))
                        || (m.WebSite.Domain != null && m.WebSite.Domain.ToLowerInvariant().Contains(kw))
                        || (m.WebSite.Alias != null && m.WebSite.Alias.ToLowerInvariant().Contains(kw))).ToList();
                }
            }
        }

        private static string GetAppDisplayName(AppModel app)
        {
            if (!string.IsNullOrWhiteSpace(app.Alias)) return app.Alias;
            if (!string.IsNullOrWhiteSpace(app.Description)) return app.Description;
            return app.Name ?? string.Empty;
        }

        private static string GetSiteDisplayName(WebSiteModel site)
        {
            if (!string.IsNullOrWhiteSpace(site.Alias)) return site.Alias;
            if (!string.IsNullOrWhiteSpace(site.Title)) return site.Title;
            return site.Domain ?? string.Empty;
        }

        private static string GetInitialLetter(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "#";
            string trimmed = text.TrimStart();
            if (trimmed.Length == 0) return "#";

            char ch = trimmed[0];
            if ((ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z'))
            {
                return char.ToUpperInvariant(ch).ToString();
            }

            if (ch >= '\u4e00' && ch <= '\u9fff' && Gb18030Encoding != null)
            {
                byte[] bytes = Gb18030Encoding.GetBytes(new[] { ch });
                if (bytes.Length == 2)
                {
                    int code = (bytes[0] << 8) + bytes[1];
                    if (code >= GbFirstLetterBounds[0] && code <= 0xD7F9)
                    {
                        for (int i = GbFirstLetterBounds.Length - 1; i >= 0; i--)
                        {
                            if (code >= GbFirstLetterBounds[i])
                            {
                                return GbFirstLetters[i];
                            }
                        }
                    }
                }
            }

            return "#";
        }
    }
}
