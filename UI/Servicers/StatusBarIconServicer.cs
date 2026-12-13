using Core;
using Core.Librarys;
using Core.Servicers.Interfaces;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using UI.ViewModels;

namespace UI.Servicers
{
    public class StatusBarIconServicer : IStatusBarIconServicer
    {
        //  状态栏图标
        private System.Windows.Forms.NotifyIcon _statusBarIcon;
        //  状态栏图标菜单
        private ContextMenu _contextMenu;
        private MenuItem _mainWindowMenuItem;
        private MenuItem _exitMenuItem;

        /// <summary>
        /// 图标类型
        /// </summary>
        public enum IconType
        {
            /// <summary>
            /// 正常
            /// </summary>
            Normal,
            /// <summary>
            /// 繁忙中
            /// </summary>
            Busy
        }

        private readonly IAppObserver _appObserver;
        private readonly IThemeServicer _themeServicer;
        private readonly MainViewModel _mainVM;
        private readonly IAppConfig _appConfig;
        private readonly IUIServicer _uIServicer;
        private MainWindow _mainWindow;
        public StatusBarIconServicer(
            IAppObserver appObserver_,
            IThemeServicer themeServicer_,
            IAppConfig appConfig_,
            MainViewModel mainVM_,
            IUIServicer uIServicer_
            )
        {
            _appObserver = appObserver_;
            _themeServicer = themeServicer_;
            _appConfig = appConfig_;
            _mainVM = mainVM_;
            _uIServicer = uIServicer_;
        }
        public void Init()
        {
            InitMenu();

            _statusBarIcon = new System.Windows.Forms.NotifyIcon();
            _statusBarIcon.Visible = true;
            _statusBarIcon.MouseClick += _statusBarIcon_MouseClick;
            _statusBarIcon.MouseDoubleClick += _statusBarIcon_MouseDoubleClick;

            SetIcon(IconType.Busy);

            WatchStateAsync();

            _appObserver.OnAppActiveChanged += _appObserver_OnAppActiveChanged; ;
            _themeServicer.OnThemeChanged += _themeServicer_OnThemeChanged;
            L10n.LanguageChanged += OnLanguageChanged;
            Application.Current.DispatcherUnhandledException += Current_DispatcherUnhandledException;
        }

        private void OnLanguageChanged(object sender, EventArgs e)
        {
            Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_mainWindowMenuItem != null)
                {
                    _mainWindowMenuItem.Header = L10n.T("主界面", "Open Tai");
                }
                if (_exitMenuItem != null)
                {
                    _exitMenuItem.Header = L10n.T("退出", "Exit");
                }
            }));
        }


        private void Current_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            _statusBarIcon.Visible = false;
            Logger.Save(true);
        }

        private void _themeServicer_OnThemeChanged(object sender, EventArgs e)
        {
            _contextMenu.UpdateDefaultStyle();
        }

        private void _appObserver_OnAppActiveChanged(object sender, Core.Event.AppActiveChangedEventArgs e)
        {
            Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                _contextMenu.IsOpen = false;
            }));
        }

        /// <summary>
        /// 初始化状态栏菜单
        /// </summary>
        private void InitMenu()
        {
            _contextMenu = new ContextMenu();
            App.Current.Deactivated += (e, c) =>
            {
                _contextMenu.IsOpen = false;
            };
            _mainWindowMenuItem = new MenuItem();
            _mainWindowMenuItem.Header = L10n.T("主界面", "Open Tai");
            _mainWindowMenuItem.Click += MainWindowMenuItem_Click; ;
            _exitMenuItem = new MenuItem();
            _exitMenuItem.Header = L10n.T("退出", "Exit");
            _exitMenuItem.Click += ExitMenuItem_Click;

            _contextMenu.Items.Add(_mainWindowMenuItem);
            _contextMenu.Items.Add(_exitMenuItem);

        }

        /// <summary>
        /// 等待程序加载
        /// </summary>
        private async void WatchStateAsync()
        {
            await Task.Run(() =>
            {
                while (AppState.IsLoading)
                {
                    _statusBarIcon.Text = $"[{AppState.ProcessValue}%] Tai [{AppState.ActionText}]";
                    System.Threading.Thread.Sleep(150);
                }
                _statusBarIcon.Text = "Tai!";
                SetIcon();
            });
        }

        /// <summary>
        /// 设置图标
        /// </summary>
        /// <param name="iconType_">图标样式</param>
        private void SetIcon(IconType iconType_ = IconType.Normal)
        {
            try
            {
                string iconName = "tai32";
                switch (iconType_)
                {
                    case IconType.Busy:
                        iconName = "taibusy";
                        break;
                    default:
                        iconName = "tai32";
                        break;
                }
                Stream iconStream = Application.GetResourceStream(new Uri($"pack://application:,,,/Tai;component/Resources/Icons/{iconName}.ico")).Stream;
                _statusBarIcon.Icon = new Icon(iconStream);
            }
            catch (Exception ex)
            {
                Logger.Error(ex.Message);
                Logger.Save(true);
            }
        }

        public void ShowMainWindow()
        {
            var config = _appConfig.GetConfig();
            if (config == null)
            {
                return;
            }

            if (_mainWindow == null || _mainWindow.IsWindowClosed)
            {
                _mainWindow = new MainWindow();
                _mainWindow.DataContext = _mainVM;
                _mainWindow.Loaded += _mainWindow_Loaded;
                _mainVM.LoadDefaultPage();

                ApplySavedWindowBounds(_mainWindow, config.General);
                _mainWindow.Show();
                _mainWindow.Activate();
                _uIServicer.InitWindow(_mainWindow);
                return;
            }

            if (_mainWindow.WindowState == WindowState.Minimized)
            {
                _mainWindow.WindowState = config.General.IsSaveWindowSize && config.General.IsWindowMaximized
                    ? WindowState.Maximized
                    : WindowState.Normal;
            }
            _mainWindow.Show();
            _mainWindow.Activate();
        }

        private static void ApplySavedWindowBounds(MainWindow window, Core.Models.Config.GeneralModel general)
        {
            if (window == null || general == null || !general.IsSaveWindowSize)
            {
                if (window != null)
                {
                    window.Width = 815;
                    window.Height = 585;
                    window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
                    window.WindowState = WindowState.Normal;
                }
                return;
            }

            double minW = Math.Max(814, window.MinWidth);
            double minH = Math.Max(585, window.MinHeight);
            double width = !double.IsNaN(general.WindowWidth) && !double.IsInfinity(general.WindowWidth) && general.WindowWidth >= minW
                ? general.WindowWidth
                : 815;
            double height = !double.IsNaN(general.WindowHeight) && !double.IsInfinity(general.WindowHeight) && general.WindowHeight >= minH
                ? general.WindowHeight
                : 585;

            double dpiScale = GetSystemDpiScale();
            var screens = System.Windows.Forms.Screen.AllScreens;
            bool hasValidPosition = !double.IsNaN(general.WindowLeft) && !double.IsInfinity(general.WindowLeft)
                && !double.IsNaN(general.WindowTop) && !double.IsInfinity(general.WindowTop);

            if (screens != null && screens.Length > 0)
            {
                System.Windows.Forms.Screen targetScreen = null;
                if (hasValidPosition)
                {
                    Rect titleStrip = new Rect(general.WindowLeft, general.WindowTop, width, 40);
                    double bestOverlapArea = 0;
                    foreach (var s in screens)
                    {
                        Rect workDip = new Rect(
                            s.WorkingArea.Left / dpiScale,
                            s.WorkingArea.Top / dpiScale,
                            s.WorkingArea.Width / dpiScale,
                            s.WorkingArea.Height / dpiScale);
                        Rect overlap = Rect.Intersect(titleStrip, workDip);
                        if (!overlap.IsEmpty && overlap.Width >= 120 && overlap.Height >= 24)
                        {
                            double area = overlap.Width * overlap.Height;
                            if (area > bestOverlapArea)
                            {
                                bestOverlapArea = area;
                                targetScreen = s;
                            }
                        }
                    }
                }

                if (targetScreen != null)
                {
                    double workW = targetScreen.WorkingArea.Width / dpiScale;
                    double workH = targetScreen.WorkingArea.Height / dpiScale;
                    width = Math.Min(width, Math.Max(minW, workW));
                    height = Math.Min(height, Math.Max(minH, workH));

                    window.WindowStartupLocation = WindowStartupLocation.Manual;
                    window.Left = general.WindowLeft;
                    window.Top = general.WindowTop;
                    window.Width = width;
                    window.Height = height;
                }
                else
                {
                    var primary = System.Windows.Forms.Screen.PrimaryScreen ?? screens[0];
                    double workW = primary.WorkingArea.Width / dpiScale;
                    double workH = primary.WorkingArea.Height / dpiScale;
                    window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
                    window.Width = Math.Min(width, Math.Max(minW, workW));
                    window.Height = Math.Min(height, Math.Max(minH, workH));
                }
            }
            else
            {
                window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
                window.Width = width;
                window.Height = height;
            }

            window.WindowState = general.IsWindowMaximized ? WindowState.Maximized : WindowState.Normal;
        }

        private static double GetSystemDpiScale()
        {
            try
            {
                using (var g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    double scale = g.DpiX / 96.0;
                    return scale > 0.25 ? scale : 1.0;
                }
            }
            catch
            {
                return 1.0;
            }
        }

        private void _mainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            var window = sender as MainWindow;

            _themeServicer.SetMainWindow(window);
            _themeServicer.UpdateWindowStyle();
        }

        private void ExitApp()
        {
            _statusBarIcon.Visible = false;

            Logger.Save(true);
            Application.Current.Shutdown();
        }
        private void ExitMenuItem_Click(object sender, RoutedEventArgs e)
        {
            ExitApp();
        }

        private void MainWindowMenuItem_Click(object sender, RoutedEventArgs e)
        {
            ShowMainWindow();
        }

        private void _statusBarIcon_MouseDoubleClick(object sender, System.Windows.Forms.MouseEventArgs e)
        {
            if (e.Button == System.Windows.Forms.MouseButtons.Left && !AppState.IsLoading)
            {
                //双击托盘图标显示主窗口
                ShowMainWindow();
            }
        }

        private void _statusBarIcon_MouseClick(object sender, System.Windows.Forms.MouseEventArgs e)
        {
            if (e.Button == System.Windows.Forms.MouseButtons.Right && !AppState.IsLoading)
            {
                //右键单击弹出托盘菜单
                _contextMenu.IsOpen = true;
            }
        }
    }
}
