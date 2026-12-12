using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Core.Models.Db
{
    /// <summary>
    /// 网页域名单次连续停留明细（仅存储域名 SiteId，不存储完整 URL）
    /// </summary>
    public class WebFocusSessionModel
    {
        [Key]
        public int ID { get; set; }
        /// <summary>
        /// 网站域名 ID（对应 WebSiteModel.ID）
        /// </summary>
        public int SiteId { get; set; }
        /// <summary>
        /// 上一个网站域名 ID（0 表示无前序）
        /// </summary>
        public int PrevSiteId { get; set; }
        /// <summary>
        /// 会话开始时间
        /// </summary>
        public DateTime StartTime { get; set; }
        /// <summary>
        /// 会话结束时间
        /// </summary>
        public DateTime EndTime { get; set; }
        /// <summary>
        /// 持续时长（秒，允许为 0 以保留快速切换信号）
        /// </summary>
        public int Duration { get; set; }
    }
}
