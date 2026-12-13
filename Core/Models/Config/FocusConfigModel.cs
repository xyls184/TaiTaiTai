using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Core.Models.Config
{
    /// <summary>
    /// 专注（ADHD行为分析）设置
    /// </summary>
    public class FocusConfigModel
    {
        /// <summary>
        /// 泳道显示前 X 个主要软件/域名（默认 3，范围 2~8）
        /// </summary>
        public int TopX { get; set; } = 3;

        /// <summary>
        /// 排行基准（0：按累计时长，1：按单次最长停留）
        /// </summary>
        public int RankMode { get; set; } = 0;

        /// <summary>
        /// 超聚焦阈值（分钟）
        /// </summary>
        public int HyperfocusMinutes { get; set; } = 90;

        /// <summary>
        /// 视觉合并微小间隙（秒）
        /// </summary>
        public int MergeGapSeconds { get; set; } = 5;

        /// <summary>
        /// 是否过滤浏览器内部页（about:* / chrome:* / edge:* / extension 等）
        /// </summary>
        public bool FilterInternalPages { get; set; } = true;

        /// <summary>
        /// 时间轴是否仅展开活跃时段
        /// </summary>
        public bool ShowActiveRangeOnly { get; set; } = true;

        /// <summary>
        /// 时间轴顶部是否显示分类汇总条
        /// </summary>
        public bool ShowOverviewBar { get; set; } = false;

        /// <summary>
        /// 时间轴泳道是否忽略分组染色（恢复按应用/域名独立配色）
        /// </summary>
        public bool IgnoreCategoryColor { get; set; } = false;

        /// <summary>
        /// 会话流水保留天数
        /// </summary>
        public int RetentionDays { get; set; } = 90;

        /// <summary>
        /// 置顶关注的对象Key（格式："app:进程名" 或 "web:域名"）
        /// </summary>
        public List<string> PinnedKeys { get; set; } = new List<string>();

        /// <summary>
        /// 屏蔽不参与计算的对象Key（格式："app:进程名" 或 "web:域名"）
        /// </summary>
        public List<string> IgnoredKeys { get; set; } = new List<string>();
    }
}
