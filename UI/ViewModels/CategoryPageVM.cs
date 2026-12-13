using Core.Librarys;
using Core.Servicers.Instances;
using Core.Servicers.Interfaces;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using UI.Controls;
using UI.Controls.Select;
using UI.Models;
using UI.Models.Category;
using UI.Servicers;
using UI.Views;

namespace UI.ViewModels
{
    public class CategoryPageVM : CategoryPageModel
    {
        private readonly ICategorys categorys;
        private readonly MainViewModel mainVM;
        private readonly IAppData appData;
        private readonly IWebData _webData;
        private readonly IUIServicer _uiServicer;
        private readonly IFocusData _focusData;

        public Command GotoListCommand { get; set; }
        /// <summary>
        /// 打开编辑命令
        /// </summary>
        public Command EditCommand { get; set; }
        /// <summary>
        /// 完成编辑命令
        /// </summary>
        public Command EditDoneCommand { get; set; }
        /// <summary>
        /// 取消编辑
        /// </summary>
        public Command EditCloseCommand { get; set; }
        /// <summary>
        /// 删除分类
        /// </summary>
        public Command DelCommand { get; set; }
        /// <summary>
        /// 刷新
        /// </summary>
        public Command RefreshCommand { get; set; }
        /// <summary>
        /// 添加目录
        /// </summary>
        public Command AddDirectoryCommand { get; set; }
        /// <summary>
        /// 目录菜单命令
        /// </summary>
        public Command DirectoriesCommand { get; set; }
        /// <summary>
        /// 复制 AI 分类提示词命令
        /// </summary>
        public Command CopyAiPromptCommand { get; set; }


        public CategoryPageVM(ICategorys categorys, MainViewModel mainVM, IAppData appData, IWebData webData_, IUIServicer uIServicer_, IFocusData focusData)
        {
            this.categorys = categorys;
            this.mainVM = mainVM;
            this.appData = appData;
            _webData = webData_;
            _uiServicer = uIServicer_;
            _focusData = focusData;

            GotoListCommand = new Command(new Action<object>(OnGotoList));
            EditCommand = new Command(new Action<object>(OnEdit));
            EditDoneCommand = new Command(new Action<object>(OnEditDone));
            EditCloseCommand = new Command(new Action<object>(OnEditClose));
            DelCommand = new Command(new Action<object>(OnDel));
            RefreshCommand = new Command(new Action<object>(OnRefresh));
            AddDirectoryCommand = new Command(OnAddDirectory);
            DirectoriesCommand = new Command(OnDirectoriesCommand);
            CopyAiPromptCommand = new Command(OnCopyAiPrompt);

            LoadData();

            PropertyChanged += CategoryPageVM_PropertyChanged;
        }

        private void OnRefresh(object obj)
        {
            LoadData();
        }

        private void OnCopyAiPrompt(object obj)
        {
            try
            {
                string dbPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "data.db");
                var appCategories = categorys.GetCategories() ?? new List<Core.Models.CategoryModel>();
                var webCategories = _webData.GetWebSiteCategories() ?? new List<Core.Models.Db.WebSiteCategoryModel>();
                int unclassifiedApps = (appData.GetAllApps() ?? new List<Core.Models.AppModel>()).Count(a => a.CategoryID == 0);
                int unclassifiedSites = (_webData.GetUnSetCategoryWebSites() ?? new List<Core.Models.Db.WebSiteModel>()).Count;

                var sb = new StringBuilder();
                sb.AppendLine("You are helping classify desktop applications and websites in my Tai SQLite database.");
                sb.AppendLine();
                sb.AppendLine($"Database path: {dbPath}");
                sb.AppendLine("Schema:");
                sb.AppendLine("- AppModels(ID, Name, Alias, Description, File, CategoryID, TotalTime)");
                sb.AppendLine("- CategoryModels(ID, Name, Color)");
                sb.AppendLine("- WebSiteModels(ID, Title, Domain, Alias, CategoryID, Duration)");
                sb.AppendLine("- WebSiteCategoryModels(ID, Name, Color)");
                sb.AppendLine();
                sb.AppendLine($"Current unclassified counts: {unclassifiedApps} apps, {unclassifiedSites} websites (CategoryID = 0).");
                sb.AppendLine("Existing App Categories:");
                if (appCategories.Count == 0)
                {
                    sb.AppendLine("- (none yet)");
                }
                else
                {
                    foreach (var c in appCategories.OrderBy(c => c.ID))
                    {
                        sb.AppendLine($"- ID={c.ID}, Name=\"{c.Name}\", Color={c.Color}");
                    }
                }
                sb.AppendLine("Existing Website Categories:");
                if (webCategories.Count == 0)
                {
                    sb.AppendLine("- (none yet)");
                }
                else
                {
                    foreach (var c in webCategories.OrderBy(c => c.ID))
                    {
                        sb.AppendLine($"- ID={c.ID}, Name=\"{c.Name}\", Color={c.Color}");
                    }
                }
                sb.AppendLine();
                sb.AppendLine("Instructions:");
                sb.AppendLine("1. Back up data.db with a timestamp before writing anything. Note that Tai uses SQLite WAL mode; if the database is locked by a running Tai.exe process, warn me before modifying.");
                sb.AppendLine("2. Query only unclassified rows (CategoryID = 0) unless I explicitly ask to reclassify existing items.");
                sb.AppendLine("3. Keep web browsers (firefox, chrome, msedge, brave, opera, vivaldi, zen, waterfox, librewolf, 360chrome, qqbrowser) and OS/system background processes at CategoryID = 0 so website domain categories color the Focus timeline cleanly.");
                sb.AppendLine("4. Present a grouped preview table of proposed classifications (and proposed categories if none exist yet) and ask for my confirmation before executing UPDATE statements.");
                sb.AppendLine("5. After confirmation, apply updates inside a single SQLite transaction, verify integrity, and report the final category counts.");

                string prompt = sb.ToString();
                try
                {
                    System.Windows.Clipboard.SetText(prompt);
                }
                catch (COMException)
                {
                    System.Windows.Clipboard.SetDataObject(prompt, true);
                }

                mainVM.Toast(L10n.T("已复制 AI 分类提示词", "AI classification prompt copied"), Controls.Window.ToastType.Success);
            }
            catch (Exception ex)
            {
                Logger.Error(ex.ToString());
                mainVM.Toast(L10n.T("复制提示词失败，请重试", "Failed to copy prompt, please try again"), Controls.Window.ToastType.Error);
            }
        }


        private void OnDel(object obj)
        {
            if (ShowType.Id == 0)
            {
                DelAppCategory();
            }
            else if (ShowType.Id == 1)
            {
                DelWebSiteCategory();
            }

        }
        private void OnEditClose(object obj)
        {
            EditVisibility = System.Windows.Visibility.Collapsed;
        }
        private void OnEditDone(object obj)
        {
            if (ShowType.Id == 0)
            {
                EditAppCategoryAction();
            }
            else if (ShowType.Id == 1)
            {
                EditWebSiteCategoryAction();
            }
        }

        private void OnAddDirectory(object obj)
        {
            try
            {
                FolderBrowserDialog dialog = new FolderBrowserDialog();
                dialog.Description = L10n.T("选择匹配目录", "Select Directory to Match");
                if (dialog.ShowDialog() == DialogResult.OK)
                {
                    string path = dialog.SelectedPath;
                    if (path.Last() != '\\')
                    {
                        path += "\\";
                    }
                    if (EditDirectories.Contains(path))
                    {
                        mainVM.Toast(L10n.T("目录已存在", "Directory already exists"), Controls.Window.ToastType.Error);
                        return;
                    }
                    EditDirectories.Add(path);
                    mainVM.Toast(L10n.T("已添加", "Added"), Controls.Window.ToastType.Success);
                }
            }
            catch (Exception ec)
            {
                Logger.Error(ec.ToString());
                mainVM.Toast(L10n.T("添加失败，请重试", "Failed to add directory, please try again"), Controls.Window.ToastType.Error);
            }
        }

        private void OnDirectoriesCommand(object obj)
        {
            string action = obj.ToString();
            switch (action)
            {
                case "remove":
                    if (string.IsNullOrEmpty(EditSelectedDirectory)) return;

                    EditDirectories.Remove(EditSelectedDirectory);
                    break;
            }
        }

        #region 编辑校验
        /// <summary>
        /// 编辑校验
        /// </summary>
        private bool IsEditVerify()
        {
            if (string.IsNullOrEmpty(EditName))
            {
                IsEditError = true;
                EditErrorText = L10n.T("分类名称不能为空", "Category name cannot be empty");
                return false;
            }
            if (string.IsNullOrEmpty(EditIconFile))
            {
                mainVM.Toast(L10n.T("请选择一个分类图标", "Please select a category icon"), Controls.Window.ToastType.Error, Controls.Base.IconTypes.ImportantBadge12);
                return false;
            }
            if (string.IsNullOrEmpty(EditColor))
            {
                mainVM.Toast(L10n.T("请设置一个分类颜色", "Please choose a category color"), Controls.Window.ToastType.Error, Controls.Base.IconTypes.ImportantBadge12);
                return false;
            }
            if (EditIconFile.IndexOf("pack://") == -1 && new FileInfo(EditIconFile).Length > 1000000)
            {
                mainVM.Toast(L10n.T("图标文件不能超过1MB", "Icon file must be smaller than 1 MB"), Controls.Window.ToastType.Error, Controls.Base.IconTypes.ImportantBadge12);
                return false;
            }
            return true;
        }
        #endregion

        #region 应用分类操作
        #region 编辑应用分类
        private void EditAppCategoryAction()
        {
            try
            {
                if (!IsEditVerify()) return;

                string directoriesStr = JsonConvert.SerializeObject(EditDirectories.ToList());

                if (IsCreate)
                {
                    //  创建分类

                    //  判断重复分类名称
                    if (Data.Where(m => m.Data.Name == EditName).Any())
                    {
                        mainVM.Toast(L10n.T("分类名称已存在", "Category name already exists"), Controls.Window.ToastType.Error, Controls.Base.IconTypes.ImportantBadge12);
                        return;
                    }
                    //if (Data.Where(m => m.Data.Color == EditColor).Any())
                    //{
                    //    mainVM.Toast("颜色已存在，请重新选择", Controls.Window.ToastType.Error, Controls.Base.IconTypes.ImportantBadge12);
                    //    return;
                    //}
                    mainVM.Toast(L10n.T("创建完成", "Created"), Controls.Window.ToastType.Success);

                    EditVisibility = System.Windows.Visibility.Collapsed;

                    var res = categorys.Create(new Core.Models.CategoryModel()
                    {
                        Name = EditName,
                        IconFile = EditIconFile,
                        Color = EditColor,
                        IsDirectoryMath = EditIsDirectoryMath,
                        Directories = directoriesStr,
                    });
                    _focusData?.InvalidateCache();

                    var item = new CategoryModel()
                    {
                        Data = res,
                        Count = 0
                    };
                    if (Data.Count == 0)
                    {
                        //Data=new System.Collections.ObjectModel.ObservableCollection<CategoryModel>()
                        var list = new System.Collections.ObjectModel.ObservableCollection<CategoryModel>();
                        list.Add(item);
                        Data = list;
                    }
                    else
                    {
                        Data.Add(item);
                    }

                }
                else
                {
                    //  编辑分类

                    //  判断重复分类名称
                    if (Data.Where(m => m.Data.Name == EditName && m.Data.ID != SelectedAppCategoryItem.Data.ID).Any())
                    {
                        mainVM.Toast(L10n.T("分类名称已存在", "Category name already exists"), Controls.Window.ToastType.Error, Controls.Base.IconTypes.ImportantBadge12);
                        return;
                    }
                    //if (Data.Where(m => m.Data.Color == EditColor && m.Data.ID != SelectedAppCategoryItem.Data.ID).Any())
                    //{
                    //    mainVM.Toast("颜色已存在，请重新选择", Controls.Window.ToastType.Error, Controls.Base.IconTypes.ImportantBadge12);
                    //    return;
                    //}
                    //if (EditName == SelectedAppCategoryItem.Data.Name && EditIconFile == SelectedAppCategoryItem.Data.IconFile && EditColor == SelectedAppCategoryItem.Data.Color)
                    //{
                    //    mainVM.Toast("没有修改");
                    //    EditVisibility = System.Windows.Visibility.Collapsed;
                    //    return;
                    //}
                    mainVM.Toast(L10n.T("已更新", "Updated"), Controls.Window.ToastType.Success);
                    var category = categorys.GetCategory(SelectedAppCategoryItem.Data.ID);
                    if (category != null)
                    {
                        category.Name = EditName;
                        category.IconFile = EditIconFile;
                        category.Color = EditColor;
                        category.IsDirectoryMath = EditIsDirectoryMath;
                        category.Directories = directoriesStr;

                        categorys.Update(category);
                        _focusData?.InvalidateCache();
                    }

                    var item = Data.Where(m => m.Data.ID == SelectedAppCategoryItem.Data.ID).FirstOrDefault();

                    var changedItem = new CategoryModel()
                    {
                        Count = item.Count,
                        Data = new Core.Models.CategoryModel()
                        {
                            ID = item.Data.ID,
                            Name = EditName,
                            IconFile = EditIconFile,
                            Color = EditColor,
                            IsDirectoryMath = EditIsDirectoryMath,
                            Directories = directoriesStr
                        }
                    };

                    int editItemIndex = Data.IndexOf(item);
                    if (editItemIndex != -1)
                    {
                        Data[editItemIndex] = changedItem;
                    }

                    EditVisibility = System.Windows.Visibility.Collapsed;
                }
            }
            catch (Exception ec)
            {
                Logger.Error(ec.ToString());
                mainVM.Toast(L10n.T("操作失败，请重试", "Operation failed, please try again"), Controls.Window.ToastType.Error);
            }
        }
        #endregion

        #region 删除分类
        private async void DelAppCategory()
        {
            if (SelectedAppCategoryItem == null)
            {
                return;
            }
            bool isConfirm = await _uiServicer.ShowConfirmDialogAsync(L10n.T("删除分类", "Delete Category"), L10n.T("是否确认删除该分类？", "Are you sure you want to delete this category?"));
            if (isConfirm)
            {
                var category = categorys.GetCategory(SelectedAppCategoryItem.Data.ID);
                if (category != null)
                {
                    categorys.Delete(category);
                    var apps = appData.GetAppsByCategoryID(category.ID);
                    foreach (var app in apps)
                    {
                        app.CategoryID = 0;
                        app.Category = null;
                        appData.UpdateApp(app);
                    }
                    _focusData?.InvalidateCache();

                    //  从界面移除

                    Data.Remove(SelectedAppCategoryItem);
                    if (Data.Count == 0)
                    {
                        Data = new System.Collections.ObjectModel.ObservableCollection<CategoryModel>();
                    }
                    mainVM.Toast(L10n.T("分类已删除", "Category deleted"), Controls.Window.ToastType.Success);

                }
            }
        }
        #endregion

        #endregion

        #region 网站分类操作
        #region 编辑网站分类
        private void EditWebSiteCategoryAction()
        {
            if (!IsEditVerify()) return;

            if (IsCreate)
            {
                //  创建分类

                //  判断重复分类名称
                if (WebCategoryData.Where(m => m.Data.Name == EditName).Any())
                {
                    mainVM.Toast(L10n.T("分类名称已存在", "Category name already exists"), Controls.Window.ToastType.Error, Controls.Base.IconTypes.ImportantBadge12);
                    return;
                }
                if (WebCategoryData.Where(m => m.Data.Color == EditColor).Any())
                {
                    mainVM.Toast(L10n.T("颜色已存在，请重新选择", "Color already exists, please choose another"), Controls.Window.ToastType.Error, Controls.Base.IconTypes.ImportantBadge12);
                    return;
                }

                var category = _webData.CreateWebSiteCategory(new Core.Models.Db.WebSiteCategoryModel()
                {
                    Color = EditColor,
                    IconFile = EditIconFile,
                    Name = EditName,
                });

                if (category != null)
                {
                    _focusData?.InvalidateCache();
                    mainVM.Toast(L10n.T("创建完成", "Created"), Controls.Window.ToastType.Success);
                    EditVisibility = System.Windows.Visibility.Collapsed;

                    var webCategory = new WebCategoryModel()
                    {
                        Count = 0,
                        Data = category,
                    };
                    if (WebCategoryData.Count == 0)
                    {
                        WebCategoryData = new System.Collections.ObjectModel.ObservableCollection<WebCategoryModel>()
                        {
                            webCategory
                        };
                    }
                    else
                    {
                        WebCategoryData.Add(webCategory);
                    }

                }
                else
                {
                    mainVM.Toast(L10n.T("创建失败", "Failed to create category"), Controls.Window.ToastType.Error, Controls.Base.IconTypes.ImportantBadge12);
                }



            }
            else
            {
                //  编辑分类

                //  判断重复分类名称
                if (WebCategoryData.Where(m => m.Data.Name == EditName && m.Data.ID != SelectedWebCategoryItem.Data.ID).Any())
                {
                    mainVM.Toast(L10n.T("分类名称已存在", "Category name already exists"), Controls.Window.ToastType.Error, Controls.Base.IconTypes.ImportantBadge12);
                    return;
                }
                if (WebCategoryData.Where(m => m.Data.Color == EditColor && m.Data.ID != SelectedWebCategoryItem.Data.ID).Any())
                {
                    mainVM.Toast(L10n.T("颜色已存在，请重新选择", "Color already exists, please choose another"), Controls.Window.ToastType.Error, Controls.Base.IconTypes.ImportantBadge12);
                    return;
                }
                if (EditName == SelectedWebCategoryItem.Data.Name && EditIconFile == SelectedWebCategoryItem.Data.IconFile && EditColor == SelectedWebCategoryItem.Data.Color)
                {
                    mainVM.Toast(L10n.T("没有修改", "No changes"));
                    EditVisibility = System.Windows.Visibility.Collapsed;
                    return;
                }
                mainVM.Toast(L10n.T("已更新", "Updated"), Controls.Window.ToastType.Success);

                var category = SelectedWebCategoryItem.Data;
                category.Name = EditName;
                category.IconFile = EditIconFile;
                category.Color = EditColor;

                _webData.UpdateWebSiteCategory(category);
                _focusData?.InvalidateCache();

                var item = WebCategoryData.Where(m => m.Data.ID == category.ID).FirstOrDefault();
                var index = WebCategoryData.IndexOf(item);
                WebCategoryData[index] = new WebCategoryModel()
                {
                    Count = SelectedWebCategoryItem.Count,
                    Data = category
                };
                EditVisibility = System.Windows.Visibility.Collapsed;
            }
        }
        #endregion

        #region 删除分类
        private async void DelWebSiteCategory()
        {
            if (SelectedWebCategoryItem == null)
            {
                return;
            }
            bool isConfirm = await _uiServicer.ShowConfirmDialogAsync(L10n.T("删除分类", "Delete Category"), L10n.T("是否确认删除该分类？", "Are you sure you want to delete this category?"));
            if (isConfirm)
            {
                _webData.DeleteWebSiteCategory(SelectedWebCategoryItem.Data);
                _focusData?.InvalidateCache();

                //  从界面移除
                WebCategoryData.Remove(SelectedWebCategoryItem);
                if (WebCategoryData.Count == 0)
                {
                    WebCategoryData = new System.Collections.ObjectModel.ObservableCollection<WebCategoryModel>();
                }
                mainVM.Toast(L10n.T("分类已删除", "Category deleted"), Controls.Window.ToastType.Success);
            }
        }
        #endregion
        #endregion

        private void OnEdit(object obj)
        {
            EditVisibility = System.Windows.Visibility.Visible;
            IsCreate = obj == null;

            if (obj != null)
            {
                var appCategory = obj as CategoryModel;
                var webCategory = obj as WebCategoryModel;

                EditName = appCategory == null ? webCategory.Data.Name : appCategory.Data.Name;
                EditIconFile = appCategory == null ? webCategory.Data.IconFile : appCategory.Data.IconFile;
                EditColor = string.IsNullOrEmpty(appCategory == null ? webCategory.Data.Color : appCategory.Data.Color) ? "#00FFAB" : appCategory == null ? webCategory.Data.Color : appCategory.Data.Color;
                if (ShowType.Id == 0)
                {
                    EditIsDirectoryMath = appCategory.Data.IsDirectoryMath;
                    if (appCategory.Data.Directories != null)
                    {
                        EditDirectories = new System.Collections.ObjectModel.ObservableCollection<string>(appCategory.Data.DirectoryList);
                    }
                    else
                    {
                        EditDirectories = new System.Collections.ObjectModel.ObservableCollection<string>();
                    }
                }
            }
            else
            {
                EditName = "";
                EditIconFile = "pack://application:,,,/Tai;component/Resources/Emoji/(1).png";
                EditColor = "#00FFAB";
                EditIsDirectoryMath = false;
                EditDirectories = new System.Collections.ObjectModel.ObservableCollection<string>();
            }
        }

        private void CategoryPageVM_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(SelectedAppCategoryItem))
            {
                //GotoAppList();
            }
        }

        private void OnGotoList(object obj)
        {
            GotoList();
        }

        private void LoadData()
        {
            Task.Run(() =>
            {
                Data = new System.Collections.ObjectModel.ObservableCollection<CategoryModel>();
                foreach (var item in categorys.GetCategories())
                {
                    Data.Add(new CategoryModel()
                    {
                        Count = appData.GetAppsByCategoryID(item.ID).Count,
                        Data = item
                    });
                }

                var webCategories = _webData.GetWebSiteCategories();
                var webCategoryData = new List<WebCategoryModel>();

                foreach (var item in webCategories)
                {
                    webCategoryData.Add(new WebCategoryModel()
                    {
                        Data = item,
                        Count = _webData.GetWebSitesCount(item.ID)
                    });
                }
                WebCategoryData = new System.Collections.ObjectModel.ObservableCollection<WebCategoryModel>(webCategoryData);
            });
        }

        private void GotoList()
        {
            if (ShowType.Id == 0 && SelectedAppCategoryItem != null)
            {
                var catName = SelectedAppCategoryItem.Data?.Name;
                var matchingWeb = WebCategoryData?.FirstOrDefault(w => string.Equals(w.Data?.Name, catName, StringComparison.OrdinalIgnoreCase))?.Data;
                mainVM.Data = new CategoryDetailNavParam
                {
                    CategoryName = catName,
                    InitialTab = 0,
                    AppCategory = SelectedAppCategoryItem,
                    WebCategory = matchingWeb
                };
                mainVM.Uri = nameof(CategoryAppListPage);
                SelectedAppCategoryItem = null;
            }
            else if (ShowType.Id == 1 && SelectedWebCategoryItem != null)
            {
                var catName = SelectedWebCategoryItem.Data?.Name;
                var matchingApp = Data?.FirstOrDefault(a => string.Equals(a.Data?.Name, catName, StringComparison.OrdinalIgnoreCase));
                mainVM.Data = new CategoryDetailNavParam
                {
                    CategoryName = catName,
                    InitialTab = 1,
                    AppCategory = matchingApp,
                    WebCategory = SelectedWebCategoryItem.Data
                };
                mainVM.Uri = nameof(CategoryAppListPage);
                SelectedWebCategoryItem = null;
            }
        }

        public override void Dispose()
        {
            base.Dispose();
            PropertyChanged -= CategoryPageVM_PropertyChanged;
            Data = null;
        }
    }
}
