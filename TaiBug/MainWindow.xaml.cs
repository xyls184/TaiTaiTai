using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace TaiBug
{
    /// <summary>
    /// MainWindow.xaml 的交互逻辑
    /// </summary>
    public partial class MainWindow : Window
    {
        private readonly bool _isEnglish;

        public MainWindow()
        {
            InitializeComponent();
            _isEnglish = ResolveIsEnglish();
            ApplyLocalization();
        }

        private static bool ResolveIsEnglish()
        {
            try
            {
                string path = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "AppConfig.json");
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    var m = System.Text.RegularExpressions.Regex.Match(json, @"""Language""\s*:\s*(\d+)");
                    if (m.Success && int.TryParse(m.Groups[1].Value, out int lang))
                    {
                        if (lang == 1) return false;
                        if (lang == 2) return true;
                    }
                }
            }
            catch
            {
            }
            string uiName = System.Globalization.CultureInfo.CurrentUICulture?.Name ?? "zh-CN";
            return !uiName.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
        }

        private void ApplyLocalization()
        {
            if (!_isEnglish) return;
            Title = "Tai Crash Reporter";
            CrashTitleText.Text = "Tai encountered an unexpected error!";
            CrashDescPrefix.Text = "Sorry for the inconvenience. The crash ";
            LogLinkText.Text = "log file";
            LogLink.ToolTip = "Reveal the log file in File Explorer";
            CrashDescSuffix.Text = " has been saved. Please send it to the developer if possible.";
            SubmitHeadingText.Text = "How to submit the crash log:";
            Via1Prefix.Text = "1. Via";
            IssuesLink.ToolTip = "Open in browser";
            Via2Prefix.Text = "2. Via email";
            EmailLink.ToolTip = "Click to copy developer email";
            RestartBtn.Content = "Restart Tai";
        }

        private void LogHyperlinkClick(object sender, RoutedEventArgs e)
        {
            string loggerName = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                         "Log", DateTime.Now.ToString("yyyy-MM-dd") + ".log");
            if (File.Exists(loggerName))
            {
                System.Diagnostics.Process.Start("explorer.exe", "/select, " + loggerName);
            }
        }
        private void IssuesHyperlinkClick(object sender, RoutedEventArgs e)
        {
            Process.Start(new ProcessStartInfo("https://github.com/xyls184/TaiTaiTai/issues/new"));
        }
        private void EmailHyperlinkClick(object sender, RoutedEventArgs e)
        {
            Clipboard.SetText("heis@thelittlepandaisbehind.com");
            MessageBox.Show(_isEnglish ? "Email address copied" : "邮箱已复制");
        }
        private void Restart(object sender, RoutedEventArgs e)
        {
            string taiPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                "Tai.exe");
            if (File.Exists(taiPath))
            {
                Process.Start(taiPath);
            }
            else
            {
                MessageBox.Show(
                    _isEnglish ? "Tai.exe appears to have been deleted." : "Tai.exe 似乎已被删除",
                    _isEnglish ? "Restart Failed" : "重启失败提示",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                Process.Start(new ProcessStartInfo("https://github.com/xyls184/TaiTaiTai"));
            }
            Close();
        }
    }
}
