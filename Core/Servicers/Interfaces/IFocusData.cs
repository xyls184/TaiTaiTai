using Core.Models.Data;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Core.Servicers.Interfaces
{
    public interface IFocusData
    {
        /// <summary>
        /// 记录一次桌面应用连续停留会话（不存储窗口标题）
        /// </summary>
        void RecordAppSession(int appId, DateTime startTime, DateTime endTime, int duration, FocusEndReason reason);

        /// <summary>
        /// 记录一次网页域名连续停留会话（仅提取域名存储，不存储完整 URL）
        /// </summary>
        void RecordWebSession(string url, int duration, DateTime startTime);

        /// <summary>
        /// 重置连续切换链路（例如进入睡眠后）
        /// </summary>
        void ResetActiveChain();

        /// <summary>
        /// 清理超过保留天数的明细流水
        /// </summary>
        void PruneOldSessions(int retentionDays);

        /// <summary>
        /// 分析指定日期的专注行为与类 Apple 睡眠多泳道时间轴
        /// </summary>
        FocusDayReport AnalyzeDay(DateTime date, FocusQueryOptions options);

        /// <summary>
        /// 失效分析报告缓存（例如分类变更或手动刷新后）
        /// </summary>
        void InvalidateCache();
    }
}
