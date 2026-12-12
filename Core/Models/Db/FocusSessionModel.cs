using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Core.Models.Db
{
    /// <summary>
    /// 桌面应用单次连续停留明细（不存储窗口标题）
    /// </summary>
    public class FocusSessionModel
    {
        [Key]
        public int ID { get; set; }
        /// <summary>
        /// 当前应用 ID
        /// </summary>
        public int AppModelID { get; set; }
        /// <summary>
        /// 上一个活跃应用 ID（用于切换路径分析，0 表示无前序）
        /// </summary>
        public int PrevAppModelID { get; set; }
        /// <summary>
        /// 会话开始时间
        /// </summary>
        public DateTime StartTime { get; set; }
        /// <summary>
        /// 会话结束时间
        /// </summary>
        public DateTime EndTime { get; set; }
        /// <summary>
        /// 持续时长（秒）
        /// </summary>
        public int Duration { get; set; }
        /// <summary>
        /// 结束原因（0: Switch, 1: Sleep, 2: Exit）
        /// </summary>
        public int EndReason { get; set; }
    }
}
