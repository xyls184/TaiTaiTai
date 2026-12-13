using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Core.Models.Config
{
    /// <summary>
    /// 行为
    /// </summary>
    public class BehaviorModel
    {
        private static readonly int[] SleepIdleMinuteOptions = { 3, 5, 10, 15, 30 };
        private static readonly int[] SleepCheckIntervalMinuteOptions = { 1, 3, 5, 10 };

        [Config(Name = "睡眠监测", Description = "离开电脑或锁屏时自动停止统计（一般情况不建议关闭）", Group = "偏好")]
        /// <summary>
        /// 睡眠监测
        /// </summary>
        public bool IsSleepWatch { get; set; } = true;

        [Config(Options = "3 分钟|5 分钟|10 分钟|15 分钟|30 分钟", Name = "无操作休眠阈值", Description = "键鼠连续无操作达到该时长后判定为离开，并自动扣除这段空闲时间", Group = "偏好")]
        /// <summary>
        /// 无操作休眠阈值索引（0=3分, 1=5分, 2=10分, 3=15分, 4=30分）
        /// </summary>
        public int SleepIdleMinutesIndex { get; set; } = 1;

        [Config(Options = "1 分钟|3 分钟|5 分钟|10 分钟", Name = "离开检测间隔", Description = "后台检测键鼠状态的周期，间隔越长越省电（默认 5 分钟）", Group = "偏好")]
        /// <summary>
        /// 离开检测间隔索引（0=1分, 1=3分, 2=5分, 3=10分）
        /// </summary>
        public int SleepCheckIntervalIndex { get; set; } = 2;

        [Config(Options = "仅全屏播放声音时|播放声音时|关闭", Name = "声音防休眠策略", Description = "无操作时检测到系统播放声音是否保持统计；默认仅全屏看视频时生效，避免后台音乐误判", Group = "偏好")]
        /// <summary>
        /// 声音防休眠策略（0=仅全屏播放声音时, 1=播放声音时, 2=关闭）
        /// </summary>
        public int SleepAudioMode { get; set; } = 0;

        public int GetSleepIdleMinutes()
        {
            int idx = Math.Max(0, Math.Min(SleepIdleMinuteOptions.Length - 1, SleepIdleMinutesIndex));
            return SleepIdleMinuteOptions[idx];
        }

        public int GetSleepCheckMinutes()
        {
            int idx = Math.Max(0, Math.Min(SleepCheckIntervalMinuteOptions.Length - 1, SleepCheckIntervalIndex));
            return SleepCheckIntervalMinuteOptions[idx];
        }
        [Config(IsCanImportExport = true, Name = "忽略应用", Description = "可以通过进程名称或者正则表达式进行匹配。当使用正则表达式时可以匹配程序路径", Group = "忽略应用", Placeholder = "进程名称，不需要输入.exe。支持正则表达式")]
        /// <summary>
        /// 忽略的进程列表
        /// </summary>
        public List<string> IgnoreProcessList { get; set; } = new List<string>();

        [Config(IsCanImportExport = true, Name = "忽略URL", Description = "过滤不需要统计的网站或链接", Group = "忽略URL", Placeholder = "URL 支持正则表达式")]
        /// <summary>
        /// 忽略的进程列表
        /// </summary>
        public List<string> IgnoreURLList { get; set; } = new List<string>();

        [Config(Name = "应用白名单", Description = "仅统计白名单内的应用", Group = "应用白名单")]
        /// <summary>
        /// 睡眠监测
        /// </summary>
        public bool IsWhiteList { get; set; } = false;
        [Config(IsCanImportExport = true, Name = "应用白名单", Description = "可以通过进程名称或者正则表达式进行匹配，当使用正则表达式时可以匹配程序路径", Group = "应用白名单", Placeholder = "进程名称，不需要输入.exe。支持正则表达式")]
        /// <summary>
        /// 应用白名单
        /// </summary>
        public List<string> ProcessWhiteList { get; set; } = new List<string>();
    }
}
