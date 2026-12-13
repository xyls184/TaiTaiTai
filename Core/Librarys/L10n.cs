using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Core.Librarys
{
    /// <summary>
    /// 全局本地化辅助类（支持跟随系统 / 简体中文 / English，不修改系统线程区域设置以免影响数据库与日期解析）
    /// </summary>
    public static class L10n
    {
        public static string CurrentLanguage { get; private set; } = "zh-CN";
        public static bool IsEnglish { get; private set; } = false;

        public static event EventHandler LanguageChanged;

        private static readonly Dictionary<string, string> EnMap = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            // GeneralModel
            { "基础", "General" },
            { "外观", "Appearance" },
            { "概览页", "Overview Page" },
            { "功能", "Features" },

            { "语言", "Language" },
            { "设置界面显示语言（跟随系统、简体中文或 English）", "Set interface display language (Follow System, Simplified Chinese, or English)" },
            { "跟随系统", "Follow System" },
            { "简体中文", "简体中文" },
            { "English", "English" },

            { "开机自启动", "Launch at Startup" },
            { "在电脑启动时自动运行 Tai", "Automatically run Tai when Windows starts" },

            { "主题模式", "Theme Mode" },
            { "设置以浅色、深色或跟随 Windows 系统主题显示", "Set Light, Dark, or follow the Windows system theme" },
            { "浅色", "Light" },
            { "深色", "Dark" },

            { "主题颜色", "Accent Color" },
            { "保留窗口大小和位置", "Remember Window Size & Position" },
            { "保留上次拖拽的窗口尺寸、位置与最大化状态", "Remember the last window size, position, and maximized state" },

            { "启动页", "Startup Page" },
            { "设置打开主界面时显示的页面", "Set the initial page shown when opening the main window" },
            { "概览", "Overview" },
            { "统计", "Stats" },
            { "详细", "Details" },
            { "分类", "Categories" },
            { "专注", "Focus" },
            { "节律", "Rhythm" },

            { "启动软件时显示主界面", "Show Main Window on Launch" },
            { "在开机自启动时此选项无效", "Ignored when launched automatically at startup" },
            { "最为频繁显示条数", "Most Frequent Items" },
            { "更多显示条数", "More Items Count" },

            { "网站浏览统计", "Web Browsing Tracking" },
            { "统计浏览器的网站访问数据，支持：Google Chrome、MSEdge或任何能够安装Chrome拓展的浏览器。请点击 “关于 > 浏览器统计插件” 了解如何安装和使用此功能。", "Track browser website visits (supports Chrome, Edge, Firefox, or compatible extensions). See \"About > Browser Extension\" for setup instructions." },

            // BehaviorModel
            { "偏好", "Preferences" },
            { "睡眠监测", "Idle Detection" },
            { "离开电脑或锁屏时自动停止统计（一般情况不建议关闭）", "Pause tracking automatically when away or locked (recommended)" },
            { "无操作休眠阈值", "Idle Timeout" },
            { "键鼠连续无操作达到该时长后判定为离开，并自动扣除这段空闲时间", "Mark as away after inactivity and deduct the idle wait duration" },
            { "1 分钟", "1 min" },
            { "3 分钟", "3 min" },
            { "5 分钟", "5 min" },
            { "10 分钟", "10 min" },
            { "15 分钟", "15 min" },
            { "30 分钟", "30 min" },
            { "离开检测间隔", "Idle Check Interval" },
            { "后台检测键鼠状态的周期，间隔越长越省电（默认 5 分钟）", "Background polling interval for input state; longer intervals save more power (default 5 min)" },
            { "声音防休眠策略", "Audio Anti-Idle Policy" },
            { "无操作时检测到系统播放声音是否保持统计；默认仅全屏看视频时生效，避免后台音乐误判", "Keep tracking while audio plays during inactivity; defaults to fullscreen media only" },
            { "仅全屏播放声音时", "Fullscreen Audio Only" },
            { "播放声音时", "Any Audio Playing" },
            { "关闭", "Off" },

            { "忽略应用", "Ignored Apps" },
            { "可以通过进程名称或者正则表达式进行匹配。当使用正则表达式时可以匹配程序路径", "Match by process name or regular expression (regex matches full paths)" },
            { "进程名称，不需要输入.exe。支持正则表达式", "Process name without .exe, or regex pattern" },

            { "忽略URL", "Ignored URLs" },
            { "过滤不需要统计的网站或链接", "Filter out websites or URLs you do not want to track" },
            { "URL 支持正则表达式", "URL or regex pattern" },

            { "应用白名单", "App Whitelist" },
            { "仅统计白名单内的应用", "Only track apps included in the whitelist" },

            // LinkModel
            { "名称", "Name" },
            { "设置一个名称用于识别该关联", "Set a name to identify this link group" },
            { "新的关联", "New Link" },
            { "关联进程", "Linked Processes" },
            { "将需要关联的进程名称（不带.exe）添加到此，至少两个。", "Add process names (without .exe) to link together, at least two." }
        };

        public static string ResolveLanguage(int setting)
        {
            if (setting == 1)
            {
                return "zh-CN";
            }
            if (setting == 2)
            {
                return "en-US";
            }
            string uiName = CultureInfo.CurrentUICulture?.Name ?? "zh-CN";
            return uiName.StartsWith("zh", StringComparison.OrdinalIgnoreCase) ? "zh-CN" : "en-US";
        }

        public static void ApplyLanguage(int setting, bool raiseEvent = false)
        {
            string resolved = ResolveLanguage(setting);
            bool changed = !string.Equals(CurrentLanguage, resolved, StringComparison.OrdinalIgnoreCase);
            CurrentLanguage = resolved;
            IsEnglish = string.Equals(resolved, "en-US", StringComparison.OrdinalIgnoreCase);
            if (raiseEvent && changed)
            {
                NotifyLanguageChanged();
            }
        }

        public static void NotifyLanguageChanged()
        {
            LanguageChanged?.Invoke(null, EventArgs.Empty);
        }

        public static string T(string zh, string en)
        {
            return IsEnglish ? en : zh;
        }

        public static string Format(string zhFmt, string enFmt, params object[] args)
        {
            string fmt = IsEnglish ? enFmt : zhFmt;
            return args == null || args.Length == 0 ? fmt : string.Format(CultureInfo.InvariantCulture, fmt, args);
        }

        public static string Tr(string zhText)
        {
            if (!IsEnglish || string.IsNullOrEmpty(zhText))
            {
                return zhText;
            }
            return EnMap.TryGetValue(zhText, out string en) ? en : zhText;
        }

        public static string[] TrOptions(string pipeSeparatedOptions)
        {
            if (string.IsNullOrEmpty(pipeSeparatedOptions))
            {
                return Array.Empty<string>();
            }
            var parts = pipeSeparatedOptions.Split('|');
            if (!IsEnglish)
            {
                return parts;
            }
            return parts.Select(Tr).ToArray();
        }

        public static string FormatDate(DateTime dt)
        {
            return IsEnglish ? dt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : dt.ToString("yyyy年MM月dd日", CultureInfo.InvariantCulture);
        }

        public static string FormatYearMonth(DateTime dt)
        {
            return IsEnglish ? dt.ToString("yyyy-MM", CultureInfo.InvariantCulture) : dt.ToString("yyyy年MM月", CultureInfo.InvariantCulture);
        }

        public static string FormatYear(DateTime dt)
        {
            return IsEnglish ? dt.ToString("yyyy", CultureInfo.InvariantCulture) : dt.ToString("yyyy年", CultureInfo.InvariantCulture);
        }

        public static string FormatDateHour(DateTime dt)
        {
            return IsEnglish ? dt.ToString("yyyy-MM-dd HH:00", CultureInfo.InvariantCulture) : dt.ToString("yyyy年MM月dd日 HH点", CultureInfo.InvariantCulture);
        }

        public static string FormatWeekRange(DateTime start, DateTime end)
        {
            return IsEnglish
                ? $"{start:yyyy-MM-dd} – {end:yyyy-MM-dd}"
                : $"{start:yyyy年MM月dd日} 到 {end:yyyy年MM月dd日}";
        }

        public static string[] GetWeekdayNames()
        {
            return IsEnglish
                ? new[] { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" }
                : new[] { "周一", "周二", "周三", "周四", "周五", "周六", "周日" };
        }

        public static string[] GetShortWeekdayNames()
        {
            return IsEnglish
                ? new[] { "M", "T", "W", "T", "F", "S", "S" }
                : new[] { "一", "二", "三", "四", "五", "六", "日" };
        }

        public static string[] GetMonthNames()
        {
            return IsEnglish
                ? new[] { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" }
                : Enumerable.Range(1, 12).Select(m => m + "月").ToArray();
        }
    }
}
