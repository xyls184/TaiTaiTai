using Core.Librarys;
using Core.Models;
using Core.Models.Config;
using Core.Servicers.Instances;
using Core.Servicers.Interfaces;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using UI.Controls;
using UI.Controls.Charts.Model;
using UI.Controls.Select;
using UI.Models;
using UI.Servicers;

namespace UI.ViewModels
{
    public class DetailPageVM : DetailPageModel
    {
        private readonly IData data;
        private readonly MainViewModel main;
        private readonly IAppConfig appConfig;
        private readonly ICategorys categories;
        private readonly IAppData appData;
        private readonly IInputServicer inputServicer;
        private readonly IUIServicer _uIServicer;

        private ConfigModel config;
        public Command BlockActionCommand { get; set; }
        public Command ClearSelectMonthDataCommand { get; set; }
        public Command RefreshCommand { get; set; }
        private MenuItem _setCategoryMenuItem;
        private MenuItem _whiteListMenuItem;
        public DetailPageVM(
            IData data,
            MainViewModel main,
            IAppConfig appConfig,
            ICategorys categories,
            IAppData appData,
            IInputServicer inputServicer,
            IUIServicer uIServicer_)
        {
            this.data = data;
            this.main = main;
            this.appConfig = appConfig;
            this.categories = categories;
            this.appData = appData;
            this.inputServicer = inputServicer;
            _uIServicer = uIServicer_;

            BlockActionCommand = new Command(new Action<object>(OnBlockActionCommand));
            ClearSelectMonthDataCommand = new Command(new Action<object>(OnClearSelectMonthDataCommand));
            RefreshCommand = new Command(new Action<object>(OnRefreshCommand));

            Init();
        }



        private async void Init()
        {
            App = main.Data as AppModel;

            Date = DateTime.Now;

            TabbarData = new System.Collections.ObjectModel.ObservableCollection<string>()
            {
                L10n.T("按天", "Day"),
                L10n.T("按周", "Week"),
                L10n.T("按月", "Month"),
                L10n.T("按年", "Year")
            };

            var weekOptions = new List<SelectItemModel>();
            weekOptions.Add(new SelectItemModel()
            {
                Id = 0,
                Name = L10n.T("本周", "This Week")
            });
            weekOptions.Add(new SelectItemModel()
            {
                Id = 1,
                Name = L10n.T("上周", "Last Week")
            });

            WeekOptions = weekOptions;

            SelectedWeek = weekOptions[0];

            MonthDate = DateTime.Now;

            TabbarSelectedIndex = 0;

            Date = DateTime.Now;

            YearDate = DateTime.Now;

            ChartDate = DateTime.Now;

            PropertyChanged += DetailPageVM_PropertyChanged;

            config = appConfig.GetConfig();

            await LoadData();

            await LoadInfo();

            LoadDayData();

            inputServicer.OnKeyUpInput += InputServicer_OnKeyUpInput;

            //  判断正则忽略
            var regexList = config.Behavior.IgnoreProcessList.Where(m => Regex.IsMatch(m, @"[\.|\*|\?|\{|\\|\[|\^|\|]"));
            foreach (string reg in regexList)
            {
                if (RegexHelper.IsMatch(App.Name, reg) || RegexHelper.IsMatch(App.File, reg))
                {
                    IsRegexIgnore = true;
                    break;
                }
            }

            CreateContextMenu();
        }

        private void CreateContextMenu()
        {
            AppContextMenu = new System.Windows.Controls.ContextMenu();
            AppContextMenu.Opened += AppContextMenu_Opened;
            MenuItem open = new MenuItem();
            open.Header = L10n.T("启动应用", "Launch App");
            open.Click += (e, c) =>
            {
                OnInfoMenuActionCommand("open exe");
            };

            MenuItem copyProcessName = new MenuItem();
            copyProcessName.Header = L10n.T("复制应用进程名称", "Copy Process Name");
            copyProcessName.Click += (e, c) =>
            {
                OnInfoMenuActionCommand("copy processname");
            };

            MenuItem copyProcessFile = new MenuItem();
            copyProcessFile.Header = L10n.T("复制应用文件路径", "Copy Executable Path");
            copyProcessFile.Click += (e, c) =>
            {
                OnInfoMenuActionCommand("copy process file");
            };

            MenuItem openDir = new MenuItem();
            openDir.Header = L10n.T("打开应用所在目录", "Open App Folder");
            openDir.Click += (e, c) =>
            {
                OnInfoMenuActionCommand("open dir");
            };

            MenuItem reLoadData = new MenuItem();
            reLoadData.Header = L10n.T("刷新", "Refresh");
            reLoadData.Click += async (e, c) =>
            {
                LoadChartData();
                await LoadData();
            };

            MenuItem clear = new MenuItem();
            clear.Header = L10n.T("清空统计", "Clear Stats");
            clear.Click += ClearAppData_Click;

            _setCategoryMenuItem = new MenuItem();
            _setCategoryMenuItem.Header = L10n.T("设置分类", "Set Category");
            MenuItem editAlias = new MenuItem();
            editAlias.Header = L10n.T("编辑别名", "Edit Alias");
            editAlias.Click += EditAlias_ClickAsync;

            _whiteListMenuItem = new MenuItem();
            _whiteListMenuItem.Click += (e, c) =>
            {
                if (config.Behavior.ProcessWhiteList.Contains(App.Name))
                {
                    config.Behavior.ProcessWhiteList.Remove(App.Name);
                    main.Toast(L10n.Format("已从白名单移除此应用 {0}", "Removed {0} from whitelist", App.Description), Controls.Window.ToastType.Success);
                }
                else
                {
                    config.Behavior.ProcessWhiteList.Add(App.Name);
                    main.Toast(L10n.Format("已添加至白名单 {0}", "Added {0} to whitelist", App.Description), Controls.Window.ToastType.Success);
                }
            };

            AppContextMenu.Items.Add(open);
            AppContextMenu.Items.Add(new Separator());
            AppContextMenu.Items.Add(reLoadData);
            AppContextMenu.Items.Add(new Separator());
            AppContextMenu.Items.Add(_setCategoryMenuItem);
            AppContextMenu.Items.Add(editAlias);
            AppContextMenu.Items.Add(new Separator());
            AppContextMenu.Items.Add(copyProcessName);
            AppContextMenu.Items.Add(copyProcessFile);
            AppContextMenu.Items.Add(openDir);
            AppContextMenu.Items.Add(new Separator());
            AppContextMenu.Items.Add(clear);
            AppContextMenu.Items.Add(_whiteListMenuItem);
        }

        private async void EditAlias_ClickAsync(object sender, RoutedEventArgs e)
        {
            var app = appData.GetApp(App.ID);
            try
            {
                string input = await _uIServicer.ShowInputModalAsync(L10n.T("修改别名", "Edit Alias"), L10n.T("请输入别名", "Enter alias"), app.Alias, (val) =>
                {
                    if (val.Length > 15)
                    {
                        main.Error(L10n.T("别名最大长度为15位字符", "Alias cannot exceed 15 characters"));
                        return false;
                    }
                    return true;
                });

                //  开始更新别名
                app.Alias = input;
                appData.UpdateApp(app);
                App = app;

                main.Success(L10n.T("别名已更新", "Alias updated"));
            }
            catch
            {
                //  输入取消，无需处理异常
            }
        }


        private async void ClearAppData_Click(object sender, RoutedEventArgs e)
        {
            bool isConfirm = await _uIServicer.ShowConfirmDialogAsync(L10n.T("清空确认", "Confirm Clear"), L10n.T("是否确定清空此应用的所有统计数据？", "Clear all usage statistics for this app?"));
            if (isConfirm)
            {
                data.Clear(App.ID);
                LoadChartData();
                await LoadData();
                main.Toast(L10n.T("操作已执行", "Done"), Controls.Window.ToastType.Success, Controls.Base.IconTypes.Accept);
            }
        }

        private void AppContextMenu_Opened(object sender, RoutedEventArgs e)
        {
            _setCategoryMenuItem.Items.Clear();

            foreach (var category in categories.GetCategories())
            {
                var categoryMenu = new MenuItem();
                categoryMenu.Header = category.Name;
                categoryMenu.IsChecked = App.CategoryID == category.ID;
                categoryMenu.Click += (s, ea) =>
                {
                    UpdateCategory(category);
                };
                _setCategoryMenuItem.Items.Add(categoryMenu);
            }

            _setCategoryMenuItem.IsEnabled = _setCategoryMenuItem.Items.Count > 0;

            if (config.Behavior.ProcessWhiteList.Contains(App.Name))
            {
                _whiteListMenuItem.Header = L10n.T("从白名单移除", "Remove from Whitelist");
            }
            else
            {
                _whiteListMenuItem.Header = L10n.T("添加到白名单", "Add to Whitelist");
            }
        }

        /// <summary>
        /// 更新分类
        /// </summary>
        private void UpdateCategory(CategoryModel category_)
        {
            Task.Run(() =>
            {
                var app = appData.GetApp(App.ID);
                app.CategoryID = category_.ID;
                app.Category = category_;
                appData.UpdateApp(app);

                if (Category == null || category_.ID != Category.Id)
                {
                    Category = Categorys.Where(m => m.Id == category_.ID).FirstOrDefault();
                }
            });
        }

        private async void InputServicer_OnKeyUpInput(object sender, System.Windows.Forms.Keys key)
        {
            if (key == System.Windows.Forms.Keys.F5)
            {
                //  刷新
                LoadChartData();
                await LoadData();
            }
        }

        private async void OnRefreshCommand(object obj)
        {
            //  刷新
            LoadChartData();
            await LoadData();
        }

        private void OnInfoMenuActionCommand(string action_)
        {
            switch (action_)
            {
                case "copy processname":
                    Clipboard.SetText(App.Name);

                    break;
                case "copy process file":
                    Clipboard.SetText(App.File);
                    break;
                case "open dir":
                    if (File.Exists(App.File))
                    {
                        System.Diagnostics.Process.Start("explorer.exe", "/select, " + App.File);
                    }
                    else
                    {
                        main.Toast(L10n.T("应用文件似乎不存在", "Application file does not exist"), Controls.Window.ToastType.Error, Controls.Base.IconTypes.IncidentTriangle);
                    }
                    break;
                case "open exe":
                    if (File.Exists(App.File))
                    {
                        System.Diagnostics.Process.Start(App.File);
                    }
                    else
                    {
                        main.Toast(L10n.T("应用似乎不存在", "Application does not exist"), Controls.Window.ToastType.Error, Controls.Base.IconTypes.IncidentTriangle);
                    }
                    break;
                    //case "geticon":
                    //    string iconFile = Iconer.ExtractFromFile(App.File, App.Name, App.Description, false);
                    //    if (string.IsNullOrEmpty(iconFile))
                    //    {
                    //        main.Toast("图标获取失败", Controls.Window.ToastType.Error, Controls.Base.IconTypes.Blocked);
                    //        return;
                    //    }
                    //    var app = appData.GetApp(App.ID);
                    //    if (app != null)
                    //    {
                    //        app.IconFile = iconFile;
                    //        appData.UpdateApp(app);
                    //        main.Toast("图标已更新", Controls.Window.ToastType.Success, Controls.Base.IconTypes.Accept);
                    //    }

                    //    break;
            }
        }

        private async void OnClearSelectMonthDataCommand(object obj)
        {
            bool isConfirm = await _uIServicer.ShowConfirmDialogAsync(
                L10n.T("清空确认", "Confirm Clear"),
                L10n.Format("是否确定清空此应用 {0}年{1}月 的数据？", "Clear all data for this app in {0}-{1:D2}?", Date.Year, Date.Month));
            if (isConfirm)
            {
                await Clear();
            }
        }

        private void OnBlockActionCommand(object obj)
        {
            if (obj.ToString() == "block")
            {
                config.Behavior.IgnoreProcessList.Add(App.Name);
                IsIgnore = true;
                main.Toast(L10n.T("应用已忽略", "App ignored"), Controls.Window.ToastType.Success);
            }
            else
            {
                config.Behavior.IgnoreProcessList.Remove(App.Name);
                IsIgnore = false;
                main.Toast(L10n.T("已取消忽略", "Unignored"), Controls.Window.ToastType.Success);
            }

            appConfig.Save();
        }

        private async void DetailPageVM_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(Date))
            {
                await LoadData();
            }

            if (e.PropertyName == nameof(Category))
            {
                if (App.Category == null && Category != null || Category != null && App.Category.Name != Category.Name)
                {
                    App.Category = Category.Data as CategoryModel;

                    var app = appData.GetApp(App.ID);
                    if (app != null)
                    {
                        app.CategoryID = App.Category.ID;
                        appData.UpdateApp(app);
                    }
                }

            }

            //  处理图表数据加载
            if (e.PropertyName == nameof(ChartDate))
            {
                LoadDayData();
            }
            if (e.PropertyName == nameof(TabbarSelectedIndex))
            {
                LoadChartData();

            }
            if (e.PropertyName == nameof(SelectedWeek))
            {
                LoadWeekData();
            }
            if (e.PropertyName == nameof(MonthDate))
            {
                LoadMonthlyData();
            }
            if (e.PropertyName == nameof(YearDate))
            {
                LoadYearData();
            }
        }

        /// <summary>
        /// 加载柱状图图表数据
        /// </summary>
        private void LoadChartData()
        {
            if (TabbarSelectedIndex == 0)
            {
                NameIndexStart = 0;

                LoadDayData();
            }
            else if (TabbarSelectedIndex == 1)
            {
                LoadWeekData();
            }
            else if (TabbarSelectedIndex == 2)
            {
                NameIndexStart = 1;

                LoadMonthlyData();
            }
            else if (TabbarSelectedIndex == 3)
            {
                LoadYearData();
            }
        }

        private void LoadCategorys(string categoryName)
        {
            var list = new List<SelectItemModel>();
            foreach (var item in categories.GetCategories())
            {
                var option = new SelectItemModel()
                {
                    Id = item.ID,
                    Data = item,
                    Img = item.IconFile,
                    Name = item.Name,
                };
                list.Add(option);
                if (categoryName == option.Name)
                {
                    Category = option;
                }
            }

            Categorys = list;

        }

        private async Task LoadInfo()
        {
            await Task.Run(() =>
            {
                if (App != null)
                {

                    //  判断是否是忽略的进程
                    IsIgnore = config.Behavior.IgnoreProcessList.Contains(App.Name);

                    LoadCategorys(App.Category?.Name);

                    //  读取关联应用数据
                    var link = config.Links.Where(m => m.ProcessList.Contains(App.Name)).FirstOrDefault();
                    if (link != null)
                    {
                        LinkApps = appData.GetAllApps().Where(m => link.ProcessList.Contains(m.Name) && m.Name != App.Name).ToList();
                    }
                }
            }
            );
        }

        private async Task LoadData()
        {
            await Task.Run(() =>
            {
                if (App != null)
                {

                    var monthData = data.GetProcessMonthLogList(App.ID, Date);
                    int monthTotal = monthData.Sum(m => m.Time);
                    Total = Time.ToString(monthTotal);

                    DateTime start = new DateTime(Date.Year, Date.Month, 1);
                    DateTime end = new DateTime(Date.Year, Date.Month, DateTime.DaysInMonth(Date.Year, Date.Month));
                    var monthAllData = data.GetDateRangelogList(start, end);

                    LongDay = L10n.T("暂无数据", "No data");
                    if (monthData.Count > 0)
                    {
                        var longDayData = monthData.OrderByDescending(m => m.Time).FirstOrDefault();
                        LongDay = L10n.Format("最长一天是在 {0} 号，使用了 {1}", "Peak day: day {0}, {1}", longDayData.Date.Day.ToString("D2"), Time.ToString(longDayData.Time));

                    }


                    int monthAllTotal = monthAllData.Sum(m => m.Time);
                    if (monthAllTotal > 0)
                    {
                        Ratio = (((double)monthTotal / (double)monthAllTotal)).ToString("P");
                    }
                    else
                    {
                        Ratio = L10n.T("暂无数据", "No data");
                    }
                    Data = MapToChartsData(monthData);
                    if (Data.Count == 0)
                    {
                        Data.Add(new ChartsDataModel()
                        {
                            DateTime = Date,
                        });
                    }
                }
            });
        }

        private async Task Clear()
        {
            await Task.Run(async () =>
            {
                if (App != null)
                {
                    main.Toast(L10n.T("正在处理", "Processing..."));
                    data.Clear(App.ID, Date);

                    await LoadData();
                    await LoadInfo();
                    main.Toast(L10n.T("已清空", "Cleared"));
                }
            }
            );
        }


        private List<ChartsDataModel> MapToChartsData(List<Core.Models.DailyLogModel> list)
        {
            var resData = new List<ChartsDataModel>();

            foreach (var item in list)
            {
                var bindModel = new ChartsDataModel();
                bindModel.Data = item;
                bindModel.Name = !string.IsNullOrEmpty(item.AppModel?.Alias) ? item.AppModel.Alias : string.IsNullOrEmpty(item.AppModel?.Description) ? item.AppModel.Name : item.AppModel.Description;
                bindModel.Value = item.Time;
                bindModel.Tag = Time.ToString(item.Time);
                bindModel.PopupText = item.AppModel.File;
                bindModel.Icon = item.AppModel.IconFile;
                bindModel.DateTime = item.Date;
                resData.Add(bindModel);
            }

            return resData;
        }

        #region 柱状图图表数据加载
        /// <summary>
        /// 加载天数据
        /// </summary>
        private void LoadDayData()
        {
            DataMaximum = 3600;
            Task.Run(() =>
            {
                var list = data.GetAppDayData(App.ID, ChartDate);

                var chartData = new List<ChartsDataModel>();

                foreach (var item in list)
                {

                    chartData.Add(new ChartsDataModel()
                    {
                        Name = App.Description,
                        Icon = App.IconFile,
                        Values = item.Values,
                    });
                }

                ChartData = chartData;
            });
        }

        /// <summary>
        /// 加载周数据
        /// </summary>
        private void LoadWeekData()
        {
            DataMaximum = 0;
            Task.Run(() =>
            {
                var weekDateArr = SelectedWeek?.Id == 0 ? Time.GetThisWeekDate() : Time.GetLastWeekDate();

                WeekDateStr = L10n.FormatWeekRange(weekDateArr[0], weekDateArr[1]);

                var list = data.GetAppRangeData(App.ID, weekDateArr[0], weekDateArr[1]);

                var chartData = new List<ChartsDataModel>();

                string[] weekNames = L10n.GetWeekdayNames();
                foreach (var item in list)
                {

                    chartData.Add(new ChartsDataModel()
                    {

                        Name = App.Description,
                        Icon = App.IconFile,
                        Values = item.Values,
                        ColumnNames = weekNames
                    });
                }

                ChartData = chartData;
            });
        }

        /// <summary>
        /// 加载月数据
        /// </summary>
        private void LoadMonthlyData()
        {
            DataMaximum = 0;
            Task.Run(() =>
            {
                var dateArr = Time.GetMonthDate(MonthDate);

                var list = data.GetAppRangeData(App.ID, dateArr[0], dateArr[1]);

                var chartData = new List<ChartsDataModel>();

                foreach (var item in list)
                {

                    chartData.Add(new ChartsDataModel()
                    {

                        Name = App.Description,
                        Icon = App.IconFile,
                        Values = item.Values,
                    });
                }

                ChartData = chartData;

            });

        }

        /// <summary>
        /// 加载年份数据
        /// </summary>
        private void LoadYearData()
        {
            DataMaximum = 0;
            Task.Run(() =>
            {
                var list = data.GetAppYearData(App.ID, YearDate);

                var chartData = new List<ChartsDataModel>();

                string[] names = L10n.GetMonthNames();

                foreach (var item in list)
                {

                    chartData.Add(new ChartsDataModel()
                    {
                        Name = App.Description,
                        Icon = App.IconFile,
                        Values = item.Values,
                        ColumnNames = names
                    });
                }

                ChartData = chartData;

            });
        }
        #endregion

        public override void Dispose()
        {
            PropertyChanged -= DetailPageVM_PropertyChanged;
            if (inputServicer != null)
            {
                inputServicer.OnKeyUpInput -= InputServicer_OnKeyUpInput;
            }
            base.Dispose();
        }
    }
}
