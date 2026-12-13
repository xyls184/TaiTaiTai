using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Core.Models.Config
{
    /// <summary>
    /// 常规
    /// </summary>
    public class GeneralModel
    {
        /// <summary>
        /// 界面显示语言（0=跟随系统，1=简体中文，2=English）
        /// </summary>
        [Config(Options = "跟随系统|简体中文|English", Name = "语言", Description = "设置界面显示语言（跟随系统、简体中文或 English）", Group = "基础")]
        public int Language { get; set; } = 0;

        [Config(Name = "开机自启动", Description = "在电脑启动时自动运行 Tai", Group = "基础")]
        /// <summary>
        /// 是否启用开机自启动
        /// </summary>
        public bool IsStartatboot { get; set; }

        /// <summary>
        /// 主题模式
        /// </summary>
        [Config(Options = "浅色|深色|跟随系统", Name = "主题模式", Description = "设置以浅色、深色或跟随 Windows 系统主题显示", Group = "外观")]
        public int Theme { get; set; } = 0;
        /// <summary>
        /// 主题颜色
        /// </summary>
        [Config(Name = "主题颜色", Description = "", Group = "外观")]
        public string ThemeColor { get; set; } = "#2b20d9";
        /// <summary>
        /// 是否保留界面大小和位置
        /// </summary>
        [Config(Name = "保留窗口大小和位置", Description = "保留上次拖拽的窗口尺寸、位置与最大化状态", Group = "外观")]
        public bool IsSaveWindowSize { get; set; } = true;
        /// <summary>
        /// 窗口宽度
        /// </summary>
        public double WindowWidth { get; set; } = 815;
        /// <summary>
        /// 窗口高度
        /// </summary>
        public double WindowHeight { get; set; } = 585;
        /// <summary>
        /// 窗口左上角 X
        /// </summary>
        public double WindowLeft { get; set; } = double.NaN;
        /// <summary>
        /// 窗口左上角 Y
        /// </summary>
        public double WindowTop { get; set; } = double.NaN;
        /// <summary>
        /// 窗口是否最大化
        /// </summary>
        public bool IsWindowMaximized { get; set; } = false;

        /// <summary>
        /// 启动页选择
        /// </summary>
        [Config(Options = "概览|统计|详细|分类|专注|节律", Name = "启动页", Description = "设置打开主界面时显示的页面", Group = "基础")]
        public int StartPage { get; set; } = 0;
        [Config(Name = "启动软件时显示主界面", Description = "在开机自启动时此选项无效", Group = "基础")]
        /// <summary>
        /// 启动软件时显示主界面
        /// </summary>
        public bool IsStartupShowMainWindow { get; set; } = true;
        /// <summary>
        /// 概览页最为频繁显示条数
        /// </summary>
        [Config(Options = "1|2|3|4|5|6|7|8|9|10", Name = "最为频繁显示条数", Description = "", Group = "概览页")]
        public int IndexPageFrequentUseNum { get; set; } = 2;
        /// <summary>
        /// 概览页最为频繁显示条数
        /// </summary>
        [Config(Options = "1|2|3|4|5|6|7|8|9|10|11|12|13|14|15|16|17|18|19|20", Name = "更多显示条数", Description = "", Group = "概览页")]
        public int IndexPageMoreNum { get; set; } = 11;

        /// <summary>
        /// 是否启用网站记录功能
        /// </summary>
        [Config(Name = "网站浏览统计", Description = "统计浏览器的网站访问数据，支持：Google Chrome、MSEdge或任何能够安装Chrome拓展的浏览器。请点击 “关于 > 浏览器统计插件” 了解如何安装和使用此功能。", Group = "功能")]
        public bool IsWebEnabled { get; set; } = false;

        /// <summary>
        /// 是否定期自动备份数据库（每周一次，默认关闭）
        /// </summary>
        public bool IsAutoBackupDb { get; set; } = false;
    }
}