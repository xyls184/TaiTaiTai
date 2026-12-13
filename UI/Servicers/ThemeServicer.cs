using Core.Librarys;
using Core.Servicers.Interfaces;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using UI.ViewModels;

namespace UI.Servicers
{
    public class ThemeServicer : IThemeServicer
    {
        /// <summary>
        /// 当前主题名称
        /// </summary>
        private string themeName;
        private string currentLanguage;
        private MainWindow mainWindow;
        private Collection<ResourceDictionary> MergedDictionaries;
        private readonly string[] themeOptions = { "Light", "Dark", "System" };
        private readonly IAppConfig appConfig;
        private bool _systemEventsSubscribed;
        private DispatcherTimer _saveBoundsTimer;

        public bool IsDarkTheme => string.Equals(themeName, "Dark", StringComparison.OrdinalIgnoreCase);

        public event EventHandler OnThemeChanged;

        public ThemeServicer(IAppConfig appConfig)
        {
            this.appConfig = appConfig;

            appConfig.ConfigChanged += AppConfig_ConfigChanged;

            MergedDictionaries = Application.Current.Resources.MergedDictionaries;
        }

        private void AppConfig_ConfigChanged(Core.Models.Config.ConfigModel oldConfig, Core.Models.Config.ConfigModel newConfig)
        {
            if (oldConfig.General.Theme != newConfig.General.Theme)
            {
                LoadTheme(ResolveThemeName(newConfig.General.Theme));
                OnThemeChanged?.Invoke(this, EventArgs.Empty);
            }

            if (oldConfig.General.ThemeColor != newConfig.General.ThemeColor)
            {
                LoadTheme(ResolveThemeName(newConfig.General.Theme), true);
                OnThemeChanged?.Invoke(this, EventArgs.Empty);
            }

            if (oldConfig.General.IsSaveWindowSize != newConfig.General.IsSaveWindowSize)
            {
                HandleWindowSizeChangedEvent();
            }

            if (oldConfig.General.Language != newConfig.General.Language)
            {
                LoadLanguage(newConfig.General.Language);
            }

        }
        public void Init()
        {
            LoadLanguage(appConfig.GetConfig().General.Language, notifyChange: true);
            LoadTheme(ResolveThemeName(appConfig.GetConfig().General.Theme));
            if (!_systemEventsSubscribed)
            {
                _systemEventsSubscribed = true;
                SystemEvents.UserPreferenceChanged += SystemEvents_UserPreferenceChanged;
                if (Application.Current != null)
                {
                    Application.Current.Exit += (s, e) => SystemEvents.UserPreferenceChanged -= SystemEvents_UserPreferenceChanged;
                }
            }
        }

        private string ResolveThemeName(int themeSetting)
        {
            if (themeSetting == 1)
            {
                return "Dark";
            }
            if (themeSetting == 2)
            {
                return IsSystemDarkTheme() ? "Dark" : "Light";
            }
            return "Light";
        }

        private static bool IsSystemDarkTheme()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    object val = key?.GetValue("AppsUseLightTheme");
                    if (val is int i)
                    {
                        return i == 0;
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        private void SystemEvents_UserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category != UserPreferenceCategory.General)
            {
                return;
            }
            var cfg = appConfig.GetConfig();
            if (cfg?.General == null || cfg.General.Theme != 2)
            {
                return;
            }

            Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
            {
                string nextTheme = ResolveThemeName(2);
                if (!string.Equals(nextTheme, this.themeName, StringComparison.OrdinalIgnoreCase))
                {
                    LoadTheme(nextTheme);
                    OnThemeChanged?.Invoke(this, EventArgs.Empty);
                }
            }));
        }
        public void LoadLanguage(int languageSetting, bool notifyChange = true)
        {
            L10n.ApplyLanguage(languageSetting);
            string targetLang = L10n.CurrentLanguage;

            Action applyDict = () =>
            {
                if (MergedDictionaries == null)
                {
                    return;
                }
                var langDict = GetResourceDictionary($"pack://application:,,,/Tai;component/Resources/Lang/{targetLang}.xaml");
                if (langDict == null)
                {
                    return;
                }
                var oldLangs = MergedDictionaries
                    .Where(m => m.Source != null && m.Source.OriginalString.IndexOf("/Resources/Lang/", StringComparison.OrdinalIgnoreCase) >= 0)
                    .ToList();
                foreach (var oldLang in oldLangs)
                {
                    MergedDictionaries.Remove(oldLang);
                }
                MergedDictionaries.Insert(0, langDict);
                currentLanguage = targetLang;
                if (notifyChange)
                {
                    L10n.NotifyLanguageChanged();
                }
            };

            if (Application.Current?.Dispatcher != null && !Application.Current.Dispatcher.CheckAccess())
            {
                Application.Current.Dispatcher.Invoke(applyDict);
            }
            else
            {
                applyDict();
            }
        }

        public void LoadTheme(string themeName, bool isRefresh = false)
        {
            if (string.IsNullOrEmpty(themeName))
            {
                //  设置默认主题
                themeName = themeOptions[0];
            }

            if (themeName == this.themeName && !isRefresh)
            {
                return;
            }

            var themeDict = GetResourceDictionary($"pack://application:,,,/Tai;component/Resources/Themes/{themeName}.xaml");
            var controlDict = GetResourceDictionary($"pack://application:,,,/Tai;component/Themes/Generic.xaml");
            if (themeDict == null || controlDict == null)
            {
                return;
            }

            //Collection<ResourceDictionary> resourceDictionaries = Application.Current.Resources.MergedDictionaries;
            //for (int i = 0; i < resourceDictionaries.Count; i++)
            //{
            //    ResourceDictionary resourceDictionary = resourceDictionaries[i];
            //    //if (resourceDictionary.FindName(""))
            //    //{
            //    if (resourceDictionary.Contains("ThemeName"))
            //    {
            //        foreach(var key in resourceDictionary.Keys)
            //        {
            //            resourceDictionary[key] = themeDict[key];
            //        }
            //        //resourceDictionary["ThemeColor"] = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#ff0000");
            //    }
            //    //}
            //}
            //清除旧主题
            if (this.themeName != null)
            {
                var oldStyles = MergedDictionaries.Where(m => m.Source != null && (m.Source.OriginalString.Contains(this.themeName) || m.Source.OriginalString.Contains("Generic"))).ToList();
                if (oldStyles != null)
                {
                    foreach (var oldStyle in oldStyles)
                    {
                        MergedDictionaries.Remove(oldStyle);
                    }
                }
            }

            MergedDictionaries.Add(themeDict);
            MergedDictionaries.Add(controlDict);

            //if (configDict != null)
            //{
            //    //MergedDictionaries.Add(configDict);
            //}
            //if (controlDict != null)
            //{
            //    MergedDictionaries.Add(controlDict);
            //}
            this.themeName = themeName;

            UpdateWindowStyle();
            UpdateThemeColor();

            Debug.WriteLine("已加载主题：" + themeName);
        }

        /// <summary>
        /// 刷新主题颜色
        /// </summary>
        private void UpdateThemeColor()
        {

            var config = appConfig.GetConfig();
            if (string.IsNullOrEmpty(config.General.ThemeColor))
            {
                StateData.ThemeColor = ((System.Windows.Media.Color)Application.Current.Resources["ThemeColor"]).ToString();
                return;
            }

            StateData.ThemeColor = config.General.ThemeColor;
            Application.Current.Resources["ThemeColor"] = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(config.General.ThemeColor);
            Application.Current.Resources["ThemeBrush"] = UI.Base.Color.Colors.GetFromString(config.General.ThemeColor);
        }

        public void SetMainWindow(MainWindow mainWindow)
        {
            this.mainWindow = mainWindow;
            HandleWindowSizeChangedEvent();
        }

        private void HandleWindowSizeChangedEvent()
        {
            if (mainWindow == null || mainWindow.IsWindowClosed) return;

            mainWindow.SizeChanged -= MainWindow_SizeChanged;
            mainWindow.LocationChanged -= MainWindow_BoundsChanged;
            mainWindow.StateChanged -= MainWindow_BoundsChanged;
            mainWindow.Closing -= MainWindow_Closing;

            if (_saveBoundsTimer != null)
            {
                _saveBoundsTimer.Stop();
            }

            var config = appConfig.GetConfig();
            if (config.General.IsSaveWindowSize)
            {
                // 记忆窗口大小、位置和最大化状态
                mainWindow.SizeChanged += MainWindow_SizeChanged;
                mainWindow.LocationChanged += MainWindow_BoundsChanged;
                mainWindow.StateChanged += MainWindow_BoundsChanged;
                mainWindow.Closing += MainWindow_Closing;
            }
        }

        private void MainWindow_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            ScheduleSaveWindowBounds();
        }

        private void MainWindow_BoundsChanged(object sender, EventArgs e)
        {
            ScheduleSaveWindowBounds();
        }

        private void MainWindow_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (_saveBoundsTimer != null)
            {
                _saveBoundsTimer.Stop();
            }
            SaveWindowBounds();
        }

        private void ScheduleSaveWindowBounds()
        {
            if (_saveBoundsTimer == null)
            {
                _saveBoundsTimer = new DispatcherTimer
                {
                    Interval = TimeSpan.FromMilliseconds(350)
                };
                _saveBoundsTimer.Tick += (s, e) =>
                {
                    _saveBoundsTimer.Stop();
                    SaveWindowBounds();
                };
            }
            _saveBoundsTimer.Stop();
            _saveBoundsTimer.Start();
        }

        private void SaveWindowBounds()
        {
            if (mainWindow == null || mainWindow.IsWindowClosed || !mainWindow.IsLoaded) return;
            var config = appConfig.GetConfig();
            if (config?.General == null || !config.General.IsSaveWindowSize) return;
            if (mainWindow.WindowState == WindowState.Minimized) return;

            double minW = Math.Max(814, mainWindow.MinWidth);
            double minH = Math.Max(585, mainWindow.MinHeight);

            if (mainWindow.WindowState == WindowState.Maximized)
            {
                config.General.IsWindowMaximized = true;
                Rect rb = mainWindow.RestoreBounds;
                if (!rb.IsEmpty && !double.IsNaN(rb.Width) && !double.IsNaN(rb.Height) && rb.Width >= minW && rb.Height >= minH)
                {
                    config.General.WindowWidth = rb.Width;
                    config.General.WindowHeight = rb.Height;
                    config.General.WindowLeft = rb.Left;
                    config.General.WindowTop = rb.Top;
                }
            }
            else
            {
                config.General.IsWindowMaximized = false;
                if (!double.IsNaN(mainWindow.ActualWidth) && !double.IsNaN(mainWindow.ActualHeight)
                    && mainWindow.ActualWidth >= minW && mainWindow.ActualHeight >= minH)
                {
                    config.General.WindowWidth = mainWindow.ActualWidth;
                    config.General.WindowHeight = mainWindow.ActualHeight;
                }
                if (!double.IsNaN(mainWindow.Left) && !double.IsInfinity(mainWindow.Left)
                    && !double.IsNaN(mainWindow.Top) && !double.IsInfinity(mainWindow.Top))
                {
                    config.General.WindowLeft = mainWindow.Left;
                    config.General.WindowTop = mainWindow.Top;
                }
            }

            appConfig.Save();
        }

        public void UpdateWindowStyle()
        {
            if (mainWindow != null)
            {
                var themeStyle = Application.Current.Resources["WindowStyle"] as Style;
                if (themeStyle != null)
                {
                    mainWindow.Style = themeStyle;
                }
            }
        }

        private ResourceDictionary GetResourceDictionary(string uri)
        {
            try
            {
                return new ResourceDictionary { Source = new Uri(uri, UriKind.RelativeOrAbsolute) };
            }
            catch (Exception e)
            {
                Logger.Error(e.ToString());
                return null;
            }
        }
    }
}
