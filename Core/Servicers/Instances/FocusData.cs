using Core.Librarys;
using Core.Librarys.Browser;
using Core.Models;
using Core.Models.Data;
using Core.Models.Db;
using Core.Servicers.Interfaces;
using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Core.Servicers.Instances
{
    public class FocusData : IFocusData
    {
        private static readonly HashSet<string> BrowserProcessNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "firefox",
            "msedge",
            "chrome",
            "brave",
            "opera",
            "vivaldi",
            "zen",
            "waterfox",
            "librewolf",
            "360chrome",
            "qqbrowser"
        };

        private static readonly string[] LanePalette = new string[]
        {
            "#5B50F0",
            "#00A896",
            "#F06A50",
            "#3B82F6",
            "#E69F00",
            "#C056B8",
            "#10B981",
            "#EC4899"
        };

        private const string OtherLaneColor = "#8E929B";

        private readonly IDatabase _database;
        private readonly IAppData _appData;
        private readonly object _recordLock = new object();
        private readonly object _reportCacheLock = new object();
        private FocusDayReport _cachedReport;
        private string _cachedReportKey;
        private DateTime _cachedReportUtc = DateTime.MinValue;
        private static readonly TimeSpan ReportCacheTtl = TimeSpan.FromSeconds(5);
        private int _lastAppId = 0;
        private int _lastSiteId = 0;

        public FocusData(IDatabase database, IAppData appData)
        {
            _database = database;
            _appData = appData;
        }

        public void ResetActiveChain()
        {
            lock (_recordLock)
            {
                _lastAppId = 0;
                _lastSiteId = 0;
            }
        }

        public void RecordAppSession(int appId, DateTime startTime, DateTime endTime, int duration, FocusEndReason reason)
        {
            if (appId <= 0 || duration <= 0 || startTime == DateTime.MinValue)
            {
                return;
            }

            if (endTime <= startTime)
            {
                endTime = startTime.AddSeconds(duration);
            }

            lock (_recordLock)
            {
                try
                {
                    using (var db = _database.GetWriterContext())
                    {
                        int prevAppId = _lastAppId == appId ? 0 : _lastAppId;
                        db.FocusSessions.Add(new FocusSessionModel
                        {
                            AppModelID = appId,
                            PrevAppModelID = prevAppId,
                            StartTime = startTime,
                            EndTime = endTime,
                            Duration = duration,
                            EndReason = (int)reason
                        });
                        db.SaveChanges();
                        _lastAppId = reason == FocusEndReason.Switch ? appId : 0;
                        InvalidateReportCache();
                    }
                }
                catch (Exception ex)
                {
                    Logger.Error($"RecordAppSession error: {ex.Message}");
                }
            }
        }

        public void RecordWebSession(string url, int duration, DateTime startTime)
        {
            if (string.IsNullOrWhiteSpace(url) || duration < 0 || startTime == DateTime.MinValue)
            {
                return;
            }

            string domain = UrlHelper.GetDomain(url);
            if (string.IsNullOrWhiteSpace(domain))
            {
                return;
            }

            DateTime endTime = startTime.AddSeconds(duration);

            lock (_recordLock)
            {
                try
                {
                    using (var db = _database.GetWriterContext())
                    {
                        var site = db.WebSites.FirstOrDefault(m => m.Domain == domain);
                        if (site == null)
                        {
                            site = db.WebSites.Add(new WebSiteModel
                            {
                                Title = UrlHelper.GetName(url),
                                Domain = domain
                            });
                            db.SaveChanges();
                        }

                        // 幂等去重：兼容 Firefox/Chrome 扩展断线重连后的 renotify 补发
                        bool duplicate = db.WebFocusSessions.Any(m =>
                            m.SiteId == site.ID &&
                            m.StartTime == startTime &&
                            m.Duration == duration);

                        if (duplicate)
                        {
                            return;
                        }

                        int prevSiteId = _lastSiteId == site.ID ? 0 : _lastSiteId;
                        db.WebFocusSessions.Add(new WebFocusSessionModel
                        {
                            SiteId = site.ID,
                            PrevSiteId = prevSiteId,
                            StartTime = startTime,
                            EndTime = endTime,
                            Duration = duration
                        });
                        db.SaveChanges();
                        _lastSiteId = site.ID;
                        InvalidateReportCache();
                    }
                }
                catch (Exception ex)
                {
                    Logger.Error($"RecordWebSession error ({domain}): {ex.Message}");
                }
            }
        }

        public void PruneOldSessions(int retentionDays)
        {
            if (retentionDays <= 0)
            {
                return;
            }

            DateTime cutoff = DateTime.Now.Date.AddDays(-retentionDays);
            string cutoffStr = cutoff.ToString("yyyy-MM-dd HH:mm:ss");
            try
            {
                using (var db = _database.GetWriterContext())
                {
                    db.Database.ExecuteSqlCommand("delete from FocusSessionModels where StartTime < {0}", cutoffStr);
                    db.Database.ExecuteSqlCommand("delete from WebFocusSessionModels where StartTime < {0}", cutoffStr);
                }
                InvalidateReportCache();
            }
            catch (Exception ex)
            {
                Logger.Error($"PruneOldSessions error: {ex.Message}");
            }
        }

        public void InvalidateCache() => InvalidateReportCache();

        private void InvalidateReportCache()
        {
            lock (_reportCacheLock)
            {
                _cachedReport = null;
                _cachedReportKey = null;
                _cachedReportUtc = DateTime.MinValue;
            }
        }

        private static string BuildReportCacheKey(DateTime dayStart, FocusQueryOptions options, int topX, List<string> pinnedList, HashSet<string> ignoredSet)
        {
            string pinned = string.Join(",", pinnedList);
            string ignored = string.Join(",", ignoredSet.OrderBy(s => s, StringComparer.OrdinalIgnoreCase));
            return $"{dayStart:yyyyMMdd}|{topX}|{options.RankMode}|{options.HyperfocusMinutes}|{options.MergeGapSeconds}|{options.FilterInternalPages}|{options.IgnoreCategoryColor}|{pinned}|{ignored}";
        }

        private class RawSegment
        {
            public string ItemKey { get; set; }
            public string DisplayName { get; set; }
            public string SubLabel { get; set; }
            public bool IsWeb { get; set; }
            public string IconFile { get; set; }
            public DateTime StartTime { get; set; }
            public DateTime EndTime { get; set; }
            public int DurationSeconds { get; set; }
        }

        public FocusDayReport AnalyzeDay(DateTime date, FocusQueryOptions options)
        {
            if (options == null)
            {
                options = new FocusQueryOptions();
            }

            int topX = Math.Max(2, Math.Min(8, options.TopX));
            int hyperfocusSeconds = Math.Max(5, options.HyperfocusMinutes) * 60;
            int mergeGapSeconds = Math.Max(0, options.MergeGapSeconds);

            var pinnedList = (options.PinnedKeys ?? new List<string>())
                .Where(k => !string.IsNullOrWhiteSpace(k))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            var ignoredSet = new HashSet<string>(
                (options.IgnoredKeys ?? new List<string>()).Where(k => !string.IsNullOrWhiteSpace(k)),
                StringComparer.OrdinalIgnoreCase);

            DateTime dayStart = date.Date;
            DateTime dayEnd = dayStart.AddDays(1);
            DateTime sessionWindowFloor = dayStart.AddDays(-3);
            string cacheKey = BuildReportCacheKey(dayStart, options, topX, pinnedList, ignoredSet);
            lock (_reportCacheLock)
            {
                if (_cachedReport != null
                    && string.Equals(_cachedReportKey, cacheKey, StringComparison.Ordinal)
                    && (DateTime.UtcNow - _cachedReportUtc) <= ReportCacheTtl)
                {
                    return _cachedReport;
                }
            }

            List<FocusSessionModel> rawAppSessions;
            List<WebFocusSessionModel> rawWebSessions;
            Dictionary<int, WebSiteModel> siteMap;
            Dictionary<int, CategoryModel> appCategories;
            Dictionary<int, WebSiteCategoryModel> webCategories;
            List<AppModel> allApps;
            Dictionary<int, AppModel> appMap;

            using (var db = _database.GetReaderContext())
            {
                rawAppSessions = db.FocusSessions
                    .AsNoTracking()
                    .Where(m => m.StartTime >= sessionWindowFloor && m.StartTime < dayEnd && m.EndTime > dayStart)
                    .OrderBy(m => m.StartTime)
                    .ToList();

                rawWebSessions = db.WebFocusSessions
                    .AsNoTracking()
                    .Where(m => m.StartTime >= sessionWindowFloor && m.StartTime < dayEnd && (m.EndTime > dayStart || (m.Duration == 0 && m.StartTime >= dayStart)))
                    .OrderBy(m => m.StartTime)
                    .ToList();

                siteMap = db.WebSites.AsNoTracking().ToList().ToDictionary(s => s.ID, s => s);
                appCategories = db.Categorys.AsNoTracking().ToList().ToDictionary(c => c.ID, c => c);
                webCategories = db.WebSiteCategories.AsNoTracking().ToList().ToDictionary(c => c.ID, c => c);

                allApps = db.App.AsNoTracking().ToList();
                if (allApps.Count == 0)
                {
                    allApps = _appData.GetAllApps() ?? new List<AppModel>();
                }
                appMap = allApps.ToDictionary(a => a.ID, a => a);
            }

            var report = new FocusDayReport
            {
                Date = dayStart,
                WindowStart = dayStart,
                WindowEnd = dayEnd,
                HourlyStats = FocusDayReport.CreateEmptyHourlyStats()
            };

            // 过滤网页会话（如内部协议页面），并分成用于时间轴的 (>=1s) 与全部（含0s快切）
            var validWebSessions = new List<WebFocusSessionModel>();
            foreach (var ws in rawWebSessions)
            {
                if (!siteMap.TryGetValue(ws.SiteId, out WebSiteModel site) || string.IsNullOrWhiteSpace(site.Domain))
                {
                    continue;
                }
                if (options.FilterInternalPages && IsInternalDomain(site.Domain))
                {
                    continue;
                }
                validWebSessions.Add(ws);
            }

            var daySecondsByKey = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var consumedWebIds = new HashSet<int>();
            var fusedSegments = new List<RawSegment>();

            // 1. 桌面应用与浏览器域名融合切片
            foreach (var appSes in rawAppSessions)
            {
                if (!appMap.TryGetValue(appSes.AppModelID, out AppModel app) || string.IsNullOrWhiteSpace(app.Name))
                {
                    continue;
                }

                DateTime aStart = appSes.StartTime < dayStart ? dayStart : appSes.StartTime;
                DateTime aEnd = appSes.EndTime > dayEnd ? dayEnd : appSes.EndTime;
                if ((aEnd - aStart).TotalSeconds < 1)
                {
                    continue;
                }

                string appKey = BuildAppKey(app.Name);
                string appDisplay = GetAppDisplayName(app);

                if (!BrowserProcessNames.Contains(app.Name))
                {
                    AddDaySeconds(daySecondsByKey, appKey, (int)Math.Round((aEnd - aStart).TotalSeconds));
                    if (!ignoredSet.Contains(appKey))
                    {
                        fusedSegments.Add(new RawSegment
                        {
                            ItemKey = appKey,
                            DisplayName = appDisplay,
                            SubLabel = app.Name,
                            IsWeb = false,
                            IconFile = app.IconFile,
                            StartTime = aStart,
                            EndTime = aEnd,
                            DurationSeconds = (int)Math.Round((aEnd - aStart).TotalSeconds)
                        });
                    }
                    continue;
                }

                // 浏览器进程：优先用同时间段的网页域名会话细分
                DateTime tolStart = aStart.AddSeconds(-2);
                DateTime tolEnd = aEnd.AddSeconds(2);
                var overlappingWeb = validWebSessions
                    .Where(w => w.Duration >= 1 && w.StartTime < tolEnd && w.EndTime > tolStart)
                    .OrderBy(w => w.StartTime)
                    .ToList();

                if (overlappingWeb.Count == 0)
                {
                    AddDaySeconds(daySecondsByKey, appKey, (int)Math.Round((aEnd - aStart).TotalSeconds));
                    if (!ignoredSet.Contains(appKey))
                    {
                        fusedSegments.Add(new RawSegment
                        {
                            ItemKey = appKey,
                            DisplayName = appDisplay,
                            SubLabel = app.Name,
                            IsWeb = false,
                            IconFile = app.IconFile,
                            StartTime = aStart,
                            EndTime = aEnd,
                            DurationSeconds = (int)Math.Round((aEnd - aStart).TotalSeconds)
                        });
                    }
                    continue;
                }

                DateTime cursor = aStart;
                foreach (var ws in overlappingWeb)
                {
                    consumedWebIds.Add(ws.ID);
                    DateTime wStart = ws.StartTime < aStart ? aStart : ws.StartTime;
                    DateTime wEnd = ws.EndTime > aEnd ? aEnd : ws.EndTime;
                    if (wEnd <= cursor)
                    {
                        continue;
                    }
                    if (wStart < cursor)
                    {
                        wStart = cursor;
                    }

                    // 浏览器未覆盖间隙 > 3 秒时回退归入浏览器本身
                    int gapSec = (int)Math.Round((wStart - cursor).TotalSeconds);
                    if (gapSec > 3)
                    {
                        AddDaySeconds(daySecondsByKey, appKey, gapSec);
                        if (!ignoredSet.Contains(appKey))
                        {
                            fusedSegments.Add(new RawSegment
                            {
                                ItemKey = appKey,
                                DisplayName = appDisplay,
                                SubLabel = app.Name,
                                IsWeb = false,
                                IconFile = app.IconFile,
                                StartTime = cursor,
                                EndTime = wStart,
                                DurationSeconds = gapSec
                            });
                        }
                    }

                    int webSec = (int)Math.Round((wEnd - wStart).TotalSeconds);
                    if (webSec >= 1)
                    {
                        var site = siteMap[ws.SiteId];
                        string webKey = BuildWebKey(site.Domain);
                        AddDaySeconds(daySecondsByKey, webKey, webSec);
                        if (!ignoredSet.Contains(webKey))
                        {
                            fusedSegments.Add(new RawSegment
                            {
                                ItemKey = webKey,
                                DisplayName = GetSiteDisplayName(site),
                                SubLabel = site.Domain,
                                IsWeb = true,
                                IconFile = site.IconFile,
                                StartTime = wStart,
                                EndTime = wEnd,
                                DurationSeconds = webSec
                            });
                        }
                    }

                    cursor = wEnd;
                }

                int tailSec = (int)Math.Round((aEnd - cursor).TotalSeconds);
                if (tailSec > 3)
                {
                    AddDaySeconds(daySecondsByKey, appKey, tailSec);
                    if (!ignoredSet.Contains(appKey))
                    {
                        fusedSegments.Add(new RawSegment
                        {
                            ItemKey = appKey,
                            DisplayName = appDisplay,
                            SubLabel = app.Name,
                            IsWeb = false,
                            IconFile = app.IconFile,
                            StartTime = cursor,
                            EndTime = aEnd,
                            DurationSeconds = tailSec
                        });
                    }
                }
            }

            // 2. 补充未被任何桌面浏览器会话覆盖的网页会话（例如尚未切出浏览器的补发记录）
            foreach (var ws in validWebSessions)
            {
                if (consumedWebIds.Contains(ws.ID) || ws.Duration < 1)
                {
                    continue;
                }

                DateTime wStart = ws.StartTime < dayStart ? dayStart : ws.StartTime;
                DateTime wEnd = ws.EndTime > dayEnd ? dayEnd : ws.EndTime;
                int webSec = (int)Math.Round((wEnd - wStart).TotalSeconds);
                if (webSec < 1)
                {
                    continue;
                }

                var site = siteMap[ws.SiteId];
                string webKey = BuildWebKey(site.Domain);
                AddDaySeconds(daySecondsByKey, webKey, webSec);
                if (!ignoredSet.Contains(webKey))
                {
                    fusedSegments.Add(new RawSegment
                    {
                        ItemKey = webKey,
                        DisplayName = GetSiteDisplayName(site),
                        SubLabel = site.Domain,
                        IsWeb = true,
                        IconFile = site.IconFile,
                        StartTime = wStart,
                        EndTime = wEnd,
                        DurationSeconds = webSec
                    });
                }
            }

            // 构建供用户置顶/屏蔽的可选对象清单（当日活跃 + 历史应用与域名）
            report.AvailableItems = BuildAvailableItems(allApps, siteMap.Values, daySecondsByKey, pinnedList, ignoredSet, options.FilterInternalPages);
            report.IgnoredItemStats = report.AvailableItems
                .Where(i => i.IsIgnored)
                .Select(i => new FocusItemStat
                {
                    ItemKey = i.ItemKey,
                    DisplayName = i.DisplayName,
                    SubLabel = i.SubLabel,
                    IsWeb = i.IsWeb,
                    IconFile = i.IconFile,
                    TotalSeconds = i.DaySeconds,
                    MaxStreakSeconds = 0,
                    MedianSeconds = 0,
                    SessionCount = 0,
                    EffectiveFocusRate = 0,
                    IsPinned = false,
                    IsIgnored = true
                })
                .OrderByDescending(i => i.TotalSeconds)
                .ThenBy(i => i.DisplayName)
                .ToList();

            // 3. 排序并消重重叠时间段，按 MergeGapSeconds 合并同对象相邻片段
            var orderedRaw = fusedSegments
                .OrderBy(s => s.StartTime)
                .ThenBy(s => s.EndTime)
                .ToList();

            var normalized = NormalizeSegments(orderedRaw);
            var coalesced = CoalesceSegments(normalized, mergeGapSeconds);

            // 统计网页兔子洞（基于未屏蔽且非内部域名的全量网页序列，含 Duration == 0）
            ComputeWebRabbitHole(validWebSessions, siteMap, ignoredSet, dayStart, dayEnd, report);

            if (coalesced.Count == 0)
            {
                report.HasData = false;
                lock (_reportCacheLock)
                {
                    _cachedReport = report;
                    _cachedReportKey = cacheKey;
                    _cachedReportUtc = DateTime.UtcNow;
                }
                return report;
            }

            report.HasData = true;
            report.WindowStart = coalesced.First().StartTime;
            report.WindowEnd = coalesced.Last().EndTime;

            // 4. 计算各项行为指标
            ComputeSummaryMetrics(coalesced, hyperfocusSeconds, pinnedList, report);
            ComputeSwitchesAndPingPong(coalesced, report);

            // 5. 构建可调 Top X + 「其他」泳道
            AssignLanes(coalesced, topX, options.RankMode, hyperfocusSeconds, options.IgnoreCategoryColor, pinnedList, ignoredSet, appMap, siteMap, appCategories, webCategories, report);

            lock (_reportCacheLock)
            {
                _cachedReport = report;
                _cachedReportKey = cacheKey;
                _cachedReportUtc = DateTime.UtcNow;
            }

            return report;
        }

        private List<FocusSelectableItem> BuildAvailableItems(
            IEnumerable<AppModel> apps,
            IEnumerable<WebSiteModel> sites,
            Dictionary<string, int> daySecondsByKey,
            List<string> pinnedList,
            HashSet<string> ignoredSet,
            bool filterInternalPages)
        {
            var dict = new Dictionary<string, FocusSelectableItem>(StringComparer.OrdinalIgnoreCase);
            var pinnedSet = new HashSet<string>(pinnedList, StringComparer.OrdinalIgnoreCase);

            foreach (var app in apps)
            {
                if (string.IsNullOrWhiteSpace(app.Name)) continue;
                string key = BuildAppKey(app.Name);
                daySecondsByKey.TryGetValue(key, out int daySec);
                dict[key] = new FocusSelectableItem
                {
                    ItemKey = key,
                    DisplayName = GetAppDisplayName(app),
                    SubLabel = app.Name,
                    IsWeb = false,
                    IconFile = app.IconFile,
                    IsPinned = pinnedSet.Contains(key),
                    IsIgnored = ignoredSet.Contains(key),
                    DaySeconds = daySec,
                    HistorySeconds = app.TotalTime
                };
            }

            foreach (var site in sites)
            {
                if (string.IsNullOrWhiteSpace(site.Domain)) continue;
                if (filterInternalPages && IsInternalDomain(site.Domain) && !ignoredSet.Contains(BuildWebKey(site.Domain)))
                {
                    continue;
                }
                string key = BuildWebKey(site.Domain);
                daySecondsByKey.TryGetValue(key, out int daySec);
                dict[key] = new FocusSelectableItem
                {
                    ItemKey = key,
                    DisplayName = GetSiteDisplayName(site),
                    SubLabel = site.Domain,
                    IsWeb = true,
                    IconFile = site.IconFile,
                    IsPinned = pinnedSet.Contains(key),
                    IsIgnored = ignoredSet.Contains(key),
                    DaySeconds = daySec,
                    HistorySeconds = site.Duration
                };
            }

            return dict.Values
                .OrderByDescending(i => i.IsPinned)
                .ThenByDescending(i => i.IsIgnored)
                .ThenByDescending(i => i.DaySeconds)
                .ThenByDescending(i => i.HistorySeconds)
                .ToList();
        }

        private List<RawSegment> NormalizeSegments(List<RawSegment> sorted)
        {
            var result = new List<RawSegment>();
            DateTime lastEnd = DateTime.MinValue;

            foreach (var seg in sorted)
            {
                DateTime s = seg.StartTime < lastEnd ? lastEnd : seg.StartTime;
                if (seg.EndTime <= s)
                {
                    continue;
                }
                int sec = (int)Math.Round((seg.EndTime - s).TotalSeconds);
                if (sec < 1)
                {
                    continue;
                }
                result.Add(new RawSegment
                {
                    ItemKey = seg.ItemKey,
                    DisplayName = seg.DisplayName,
                    SubLabel = seg.SubLabel,
                    IsWeb = seg.IsWeb,
                    IconFile = seg.IconFile,
                    StartTime = s,
                    EndTime = seg.EndTime,
                    DurationSeconds = sec
                });
                lastEnd = seg.EndTime;
            }
            return result;
        }

        private List<RawSegment> CoalesceSegments(List<RawSegment> normalized, int mergeGapSeconds)
        {
            if (normalized.Count == 0)
            {
                return normalized;
            }

            var merged = new List<RawSegment>();
            RawSegment current = normalized[0];

            for (int i = 1; i < normalized.Count; i++)
            {
                var next = normalized[i];
                double gap = (next.StartTime - current.EndTime).TotalSeconds;
                if (string.Equals(current.ItemKey, next.ItemKey, StringComparison.OrdinalIgnoreCase) && gap <= mergeGapSeconds)
                {
                    current = new RawSegment
                    {
                        ItemKey = current.ItemKey,
                        DisplayName = current.DisplayName,
                        SubLabel = current.SubLabel,
                        IsWeb = current.IsWeb,
                        IconFile = current.IconFile,
                        StartTime = current.StartTime,
                        EndTime = next.EndTime > current.EndTime ? next.EndTime : current.EndTime,
                        DurationSeconds = current.DurationSeconds + next.DurationSeconds
                    };
                }
                else
                {
                    merged.Add(current);
                    current = next;
                }
            }
            merged.Add(current);
            return merged;
        }

        private void ComputeSummaryMetrics(List<RawSegment> segments, int hyperfocusSeconds, List<string> pinnedList, FocusDayReport report)
        {
            var pinnedSet = new HashSet<string>(pinnedList, StringComparer.OrdinalIgnoreCase);
            var durations = new List<int>(segments.Count);
            var hourlyDurations = new List<int>[24];
            for (int h = 0; h < 24; h++)
            {
                hourlyDurations[h] = new List<int>();
            }

            RawSegment maxSeg = null;
            int totalActive = 0;
            int lateActive = 0;
            int lateMaxStreak = 0;

            var byItem = new Dictionary<string, List<RawSegment>>(StringComparer.OrdinalIgnoreCase);

            foreach (var seg in segments)
            {
                totalActive += seg.DurationSeconds;
                durations.Add(seg.DurationSeconds);
                hourlyDurations[seg.StartTime.Hour].Add(seg.DurationSeconds);
                report.RhythmEvents.Add(new FocusRhythmEvent
                {
                    StartTime = seg.StartTime,
                    DurationSeconds = seg.DurationSeconds
                });

                if (maxSeg == null || seg.DurationSeconds > maxSeg.DurationSeconds)
                {
                    maxSeg = seg;
                }

                if (seg.DurationSeconds < 30)
                {
                    report.FragUnder30sCount++;
                    report.FragUnder30sSeconds += seg.DurationSeconds;
                }
                else if (seg.DurationSeconds < 180)
                {
                    report.Frag30sTo3mCount++;
                }
                else if (seg.DurationSeconds < 1500)
                {
                    report.Frag3mTo25mCount++;
                    report.EffectiveFocusSeconds += seg.DurationSeconds;
                }
                else
                {
                    report.FragOver25mCount++;
                    report.EffectiveFocusSeconds += seg.DurationSeconds;
                }

                if (seg.DurationSeconds >= hyperfocusSeconds)
                {
                    report.HyperfocusEvents.Add(new FocusHyperfocusEvent
                    {
                        ItemKey = seg.ItemKey,
                        DisplayName = seg.DisplayName,
                        StartTime = seg.StartTime,
                        EndTime = seg.EndTime,
                        DurationSeconds = seg.DurationSeconds
                    });
                }

                if (seg.StartTime.Hour >= 23 || seg.StartTime.Hour < 4)
                {
                    lateActive += seg.DurationSeconds;
                    if (seg.DurationSeconds > lateMaxStreak)
                    {
                        lateMaxStreak = seg.DurationSeconds;
                    }
                }

                if (!byItem.TryGetValue(seg.ItemKey, out List<RawSegment> list))
                {
                    list = new List<RawSegment>();
                    byItem[seg.ItemKey] = list;
                }
                list.Add(seg);
            }

            durations.Sort();
            report.TotalActiveSeconds = totalActive;
            report.TotalSessionCount = segments.Count;
            report.MinSessionSeconds = durations.Count > 0 ? durations[0] : 0;
            report.MedianSessionSeconds = Percentile(durations, 0.50);
            report.P90SessionSeconds = Percentile(durations, 0.90);
            report.LateNightActiveSeconds = lateActive;
            report.LateNightMaxStreakSeconds = lateMaxStreak;

            if (maxSeg != null)
            {
                report.MaxStreakSeconds = maxSeg.DurationSeconds;
                report.MaxStreakItemName = maxSeg.DisplayName;
                report.MaxStreakRangeText = $"{maxSeg.StartTime:HH:mm} - {maxSeg.EndTime:HH:mm}";
            }

            for (int h = 0; h < 24; h++)
            {
                var hList = hourlyDurations[h];
                var hs = report.HourlyStats[h];
                hs.Hour = h;
                if (hList.Count > 0)
                {
                    hList.Sort();
                    hs.HasData = true;
                    hs.SessionCount = hList.Count;
                    hs.MinSeconds = hList[0];
                    hs.MaxSeconds = hList[hList.Count - 1];
                    hs.MedianSeconds = Percentile(hList, 0.50);
                    hs.AvgSeconds = Math.Round(hList.Average(), 1);
                    hs.TotalSeconds = hList.Sum();

                    foreach (int d in hList)
                    {
                        if (d < 30) hs.FragUnder30s++;
                        else if (d < 180) hs.Frag30sTo3m++;
                        else if (d < 1500) hs.Frag3mTo25m++;
                        else hs.FragOver25m++;
                    }

                    report.HourlyAvgSessionSeconds[h] = hs.AvgSeconds;
                }
            }

            report.ItemStats = byItem.Select(kv =>
            {
                var first = kv.Value[0];
                var durs = kv.Value.Select(s => s.DurationSeconds).OrderBy(d => d).ToList();
                int totalSec = durs.Sum();
                int effectiveSec = durs.Where(d => d >= 180).Sum();
                double effectiveRate = totalSec > 0 ? (double)effectiveSec / totalSec : 0.0;
                return new FocusItemStat
                {
                    ItemKey = kv.Key,
                    DisplayName = first.DisplayName,
                    SubLabel = first.SubLabel,
                    IsWeb = first.IsWeb,
                    IconFile = first.IconFile,
                    TotalSeconds = totalSec,
                    MaxStreakSeconds = durs.Max(),
                    MedianSeconds = Percentile(durs, 0.50),
                    SessionCount = durs.Count,
                    EffectiveFocusRate = effectiveRate,
                    IsPinned = pinnedSet.Contains(kv.Key),
                    IsIgnored = false
                };
            })
            .OrderByDescending(x => x.TotalSeconds)
            .ThenByDescending(x => x.MaxStreakSeconds)
            .ToList();
        }

        private void ComputeSwitchesAndPingPong(List<RawSegment> segments, FocusDayReport report)
        {
            if (segments.Count <= 1)
            {
                return;
            }

            var activeHours = new HashSet<int>();
            foreach (var seg in segments)
            {
                activeHours.Add(seg.StartTime.Hour);
            }

            int totalSwitches = 0;
            for (int i = 1; i < segments.Count; i++)
            {
                var prev = segments[i - 1];
                var curr = segments[i];
                double gapMinutes = (curr.StartTime - prev.EndTime).TotalMinutes;
                if (!string.Equals(prev.ItemKey, curr.ItemKey, StringComparison.OrdinalIgnoreCase) && gapMinutes <= 15)
                {
                    totalSwitches++;
                    report.HourlySwitches[curr.StartTime.Hour]++;
                    report.SwitchTimestamps.Add(curr.StartTime);
                }
            }

            report.TotalSwitches = totalSwitches;
            report.AvgSwitchesPerActiveHour = activeHours.Count > 0
                ? Math.Round((double)totalSwitches / activeHours.Count, 1)
                : 0;
            for (int h = 0; h < 24; h++)
            {
                report.HourlyStats[h].Switches = report.HourlySwitches[h];
            }

            // 检测连续 A -> B -> A -> B 来回横跳（允许窗口内 5 分钟）
            var pingPongMap = new Dictionary<string, FocusPingPongStat>(StringComparer.OrdinalIgnoreCase);
            int iIdx = 0;
            while (iIdx + 3 < segments.Count)
            {
                string keyA = segments[iIdx].ItemKey;
                string keyB = segments[iIdx + 1].ItemKey;
                if (string.Equals(keyA, keyB, StringComparison.OrdinalIgnoreCase))
                {
                    iIdx++;
                    continue;
                }

                // 统计从 iIdx 开始有多少个交替于 {keyA, keyB} 且相邻间隔 <= 5 分钟的连续片段
                int runEnd = iIdx + 1;
                while (runEnd + 1 < segments.Count)
                {
                    var prev = segments[runEnd];
                    var next = segments[runEnd + 1];
                    if ((next.StartTime - prev.EndTime).TotalMinutes > 5)
                    {
                        break;
                    }
                    bool matchesAlt = (runEnd + 1 - iIdx) % 2 == 0
                        ? string.Equals(next.ItemKey, keyA, StringComparison.OrdinalIgnoreCase)
                        : string.Equals(next.ItemKey, keyB, StringComparison.OrdinalIgnoreCase);
                    if (!matchesAlt)
                    {
                        break;
                    }
                    runEnd++;
                }

                int runLength = runEnd - iIdx + 1; // 至少 4 段代表 A->B->A->B
                if (runLength >= 4)
                {
                    var segA = segments[iIdx];
                    var segB = segments[iIdx + 1];
                    string nameA = segA.DisplayName;
                    string nameB = segB.DisplayName;
                    string orderedKey;
                    string firstKey, firstName, firstIcon, secondKey, secondName, secondIcon;
                    bool firstIsWeb, secondIsWeb;
                    if (string.Compare(keyA, keyB, StringComparison.OrdinalIgnoreCase) <= 0)
                    {
                        firstKey = keyA; firstName = nameA; firstIcon = segA.IconFile; firstIsWeb = segA.IsWeb;
                        secondKey = keyB; secondName = nameB; secondIcon = segB.IconFile; secondIsWeb = segB.IsWeb;
                    }
                    else
                    {
                        firstKey = keyB; firstName = nameB; firstIcon = segB.IconFile; firstIsWeb = segB.IsWeb;
                        secondKey = keyA; secondName = nameA; secondIcon = segA.IconFile; secondIsWeb = segA.IsWeb;
                    }
                    orderedKey = firstKey + "|" + secondKey;

                    if (!pingPongMap.TryGetValue(orderedKey, out FocusPingPongStat stat))
                    {
                        stat = new FocusPingPongStat
                        {
                            ItemAKey = firstKey,
                            ItemAName = firstName,
                            ItemAIconFile = firstIcon,
                            ItemAIsWeb = firstIsWeb,
                            ItemBKey = secondKey,
                            ItemBName = secondName,
                            ItemBIconFile = secondIcon,
                            ItemBIsWeb = secondIsWeb
                        };
                        pingPongMap[orderedKey] = stat;
                    }

                    int roundTrips = (runLength - 2) / 2;
                    int switchesInRun = runLength - 1;
                    int secInRun = 0;
                    for (int k = iIdx; k <= runEnd; k++)
                    {
                        secInRun += segments[k].DurationSeconds;
                    }
                    stat.RoundTrips += roundTrips;
                    stat.TotalSwitches += switchesInRun;
                    stat.TotalSeconds += secInRun;

                    iIdx = runEnd;
                }
                else
                {
                    iIdx++;
                }
            }

            report.PingPongStats = pingPongMap.Values
                .OrderByDescending(p => p.RoundTrips)
                .ThenByDescending(p => p.TotalSwitches)
                .Take(6)
                .ToList();
        }

        private void ComputeWebRabbitHole(
            List<WebFocusSessionModel> validWebSessions,
            Dictionary<int, WebSiteModel> siteMap,
            HashSet<string> ignoredSet,
            DateTime dayStart,
            DateTime dayEnd,
            FocusDayReport report)
        {
            var seq = new List<Tuple<DateTime, int>>();
            foreach (var ws in validWebSessions)
            {
                if (ws.StartTime < dayStart || ws.StartTime >= dayEnd) continue;
                var site = siteMap[ws.SiteId];
                if (ignoredSet.Contains(BuildWebKey(site.Domain))) continue;
                seq.Add(Tuple.Create(ws.StartTime, ws.SiteId));
                report.WebVisitPoints.Add(new FocusWebVisitPoint
                {
                    StartTime = ws.StartTime,
                    SiteId = ws.SiteId
                });
            }

            if (seq.Count == 0)
            {
                return;
            }

            int maxDistinct = 0;
            int rabbitHoleEvents = 0;
            DateTime lastEventEnd = DateTime.MinValue;

            int left = 0;
            var counts = new Dictionary<int, int>();
            for (int right = 0; right < seq.Count; right++)
            {
                int siteId = seq[right].Item2;
                counts[siteId] = counts.TryGetValue(siteId, out int c) ? c + 1 : 1;

                while ((seq[right].Item1 - seq[left].Item1).TotalMinutes > 15)
                {
                    int leftId = seq[left].Item2;
                    if (counts[leftId] <= 1) counts.Remove(leftId);
                    else counts[leftId]--;
                    left++;
                }

                if (counts.Count > maxDistinct)
                {
                    maxDistinct = counts.Count;
                }

                if (counts.Count >= 5 && seq[left].Item1 >= lastEventEnd)
                {
                    rabbitHoleEvents++;
                    lastEventEnd = seq[right].Item1;
                }
            }

            report.WebMaxDistinctDomainsIn15Min = maxDistinct;
            report.WebRabbitHoleCount = rabbitHoleEvents;

            // 按小时统计域名漫游（独立域名数、15分钟窗口峰值、高频漫游次数）
            var byHour = seq.GroupBy(s => s.Item1.Hour);
            foreach (var grp in byHour)
            {
                int h = grp.Key;
                if (h < 0 || h >= 24) continue;
                var hSeq = grp.OrderBy(x => x.Item1).ToList();
                var hCounts = new Dictionary<int, int>();
                int hMaxDistinct = 0;
                int hRabbit = 0;
                DateTime hLastEnd = DateTime.MinValue;
                int hLeft = 0;

                for (int r = 0; r < hSeq.Count; r++)
                {
                    int sid = hSeq[r].Item2;
                    hCounts[sid] = hCounts.TryGetValue(sid, out int c) ? c + 1 : 1;

                    while ((hSeq[r].Item1 - hSeq[hLeft].Item1).TotalMinutes > 15)
                    {
                        int lid = hSeq[hLeft].Item2;
                        if (hCounts[lid] <= 1) hCounts.Remove(lid);
                        else hCounts[lid]--;
                        hLeft++;
                    }

                    if (hCounts.Count > hMaxDistinct)
                    {
                        hMaxDistinct = hCounts.Count;
                    }
                    if (hCounts.Count >= 5 && hSeq[hLeft].Item1 >= hLastEnd)
                    {
                        hRabbit++;
                        hLastEnd = hSeq[r].Item1;
                    }
                }

                var hs = report.HourlyStats[h];
                hs.WebDistinctDomains = hSeq.Select(x => x.Item2).Distinct().Count();
                hs.WebMaxDistinctIn15Min = hMaxDistinct;
                hs.WebRabbitHoleCount = hRabbit;
            }
        }

        private void AssignLanes(
            List<RawSegment> segments,
            int topX,
            int rankMode,
            int hyperfocusSeconds,
            bool ignoreCategoryColor,
            List<string> pinnedList,
            HashSet<string> ignoredSet,
            Dictionary<int, AppModel> appMap,
            Dictionary<int, WebSiteModel> siteMap,
            Dictionary<int, CategoryModel> appCategories,
            Dictionary<int, WebSiteCategoryModel> webCategories,
            FocusDayReport report)
        {
            var statByKey = report.ItemStats.ToDictionary(s => s.ItemKey, s => s, StringComparer.OrdinalIgnoreCase);
            var selectedKeys = new List<string>();
            var selectedSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var appByName = new Dictionary<string, AppModel>(StringComparer.OrdinalIgnoreCase);
            foreach (var app in appMap.Values)
            {
                if (!string.IsNullOrWhiteSpace(app.Name) && !appByName.ContainsKey(app.Name))
                {
                    appByName[app.Name] = app;
                }
            }

            var siteByDomain = new Dictionary<string, WebSiteModel>(StringComparer.OrdinalIgnoreCase);
            foreach (var site in siteMap.Values)
            {
                if (!string.IsNullOrWhiteSpace(site.Domain) && !siteByDomain.ContainsKey(site.Domain))
                {
                    siteByDomain[site.Domain] = site;
                }
            }

            bool hasCategories = (appCategories != null && appCategories.Count > 0)
                || (webCategories != null && webCategories.Count > 0);
            bool colorLanesByCategory = hasCategories && !ignoreCategoryColor;

            // 1. 置顶对象优先占泳道（排除已屏蔽对象）
            foreach (string pinnedKey in pinnedList)
            {
                if (selectedKeys.Count >= topX) break;
                if (ignoredSet.Contains(pinnedKey) || selectedSet.Contains(pinnedKey)) continue;
                selectedKeys.Add(pinnedKey);
                selectedSet.Add(pinnedKey);
            }

            // 2. 剩余泳道由排行补齐
            var ranked = rankMode == 1
                ? report.ItemStats.OrderByDescending(s => s.MaxStreakSeconds).ThenByDescending(s => s.TotalSeconds)
                : report.ItemStats.OrderByDescending(s => s.TotalSeconds).ThenByDescending(s => s.MaxStreakSeconds);

            foreach (var item in ranked)
            {
                if (selectedKeys.Count >= topX) break;
                if (selectedSet.Contains(item.ItemKey)) continue;
                selectedKeys.Add(item.ItemKey);
                selectedSet.Add(item.ItemKey);
            }

            var lanes = new List<FocusLaneInfo>();
            var laneIndexByKey = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < selectedKeys.Count; i++)
            {
                string key = selectedKeys[i];
                laneIndexByKey[key] = i;
                statByKey.TryGetValue(key, out FocusItemStat stat);

                string displayName = stat != null ? stat.DisplayName : ResolveKeyDisplayName(key, appMap, siteMap);
                bool isWeb = key.StartsWith("web:", StringComparison.OrdinalIgnoreCase);

                string catName = null;
                string catColor = null;
                if (hasCategories)
                {
                    ResolveItemCategory(key, appByName, siteByDomain, appCategories, webCategories, out catName, out catColor);
                }

                lanes.Add(new FocusLaneInfo
                {
                    LaneIndex = i,
                    ItemKey = key,
                    DisplayName = displayName,
                    CategoryName = catName,
                    IsOther = false,
                    IsWeb = isWeb,
                    IsPinned = pinnedList.Any(p => string.Equals(p, key, StringComparison.OrdinalIgnoreCase)),
                    ColorHex = colorLanesByCategory ? (catColor ?? OtherLaneColor) : LanePalette[i % LanePalette.Length],
                    TotalSeconds = stat?.TotalSeconds ?? 0,
                    MaxStreakSeconds = stat?.MaxStreakSeconds ?? 0,
                    SessionCount = stat?.SessionCount ?? 0
                });
            }

            // 最后一行：「其他」
            int otherIndex = lanes.Count;
            var otherSegments = segments.Where(s => !selectedSet.Contains(s.ItemKey)).ToList();
            lanes.Add(new FocusLaneInfo
            {
                LaneIndex = otherIndex,
                ItemKey = "__other__",
                DisplayName = L10n.T("其他", "Other"),
                IsOther = true,
                IsWeb = false,
                IsPinned = false,
                ColorHex = OtherLaneColor,
                TotalSeconds = otherSegments.Sum(s => s.DurationSeconds),
                MaxStreakSeconds = otherSegments.Count > 0 ? otherSegments.Max(s => s.DurationSeconds) : 0,
                SessionCount = otherSegments.Count
            });

            var timelineSegments = new List<FocusTimelineSegment>(segments.Count);
            bool hasUncategorized = false;
            foreach (var seg in segments)
            {
                int laneIdx = laneIndexByKey.TryGetValue(seg.ItemKey, out int idx) ? idx : otherIndex;
                string colorHex;
                string segCatName = null;
                string segCatColor = null;
                if (hasCategories)
                {
                    ResolveItemCategory(seg.ItemKey, appByName, siteByDomain, appCategories, webCategories, out segCatName, out segCatColor);
                    segCatColor = segCatColor ?? OtherLaneColor;
                    if (string.IsNullOrEmpty(segCatName))
                    {
                        hasUncategorized = true;
                    }
                }
                colorHex = colorLanesByCategory ? segCatColor : lanes[laneIdx].ColorHex;

                timelineSegments.Add(new FocusTimelineSegment
                {
                    ItemKey = seg.ItemKey,
                    DisplayName = seg.DisplayName,
                    CategoryName = segCatName,
                    CategoryColorHex = segCatColor,
                    IsWeb = seg.IsWeb,
                    LaneIndex = laneIdx,
                    StartTime = seg.StartTime,
                    EndTime = seg.EndTime,
                    DurationSeconds = seg.DurationSeconds,
                    IsHyperfocus = seg.DurationSeconds >= hyperfocusSeconds,
                    ColorHex = colorHex
                });
            }

            var legends = new List<FocusCategoryLegendItem>();
            if (hasCategories)
            {
                var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (appCategories != null)
                {
                    foreach (var cat in appCategories.Values.OrderBy(c => c.ID))
                    {
                        if (!string.IsNullOrWhiteSpace(cat.Name) && !string.IsNullOrWhiteSpace(cat.Color) && seenNames.Add(cat.Name))
                        {
                            legends.Add(new FocusCategoryLegendItem { Name = cat.Name, ColorHex = cat.Color });
                        }
                    }
                }
                if (webCategories != null)
                {
                    foreach (var cat in webCategories.Values.OrderBy(c => c.ID))
                    {
                        if (!string.IsNullOrWhiteSpace(cat.Name) && !string.IsNullOrWhiteSpace(cat.Color) && seenNames.Add(cat.Name))
                        {
                            legends.Add(new FocusCategoryLegendItem { Name = cat.Name, ColorHex = cat.Color });
                        }
                    }
                }
                if (hasUncategorized)
                {
                    legends.Add(new FocusCategoryLegendItem { Name = L10n.T("未分类", "Uncategorized"), ColorHex = OtherLaneColor });
                }
            }

            report.Lanes = lanes;
            report.Segments = timelineSegments;
            report.CategoryLegends = legends;
        }

        private static void ResolveItemCategory(
            string itemKey,
            Dictionary<string, AppModel> appByName,
            Dictionary<string, WebSiteModel> siteByDomain,
            Dictionary<int, CategoryModel> appCategories,
            Dictionary<int, WebSiteCategoryModel> webCategories,
            out string categoryName,
            out string categoryColor)
        {
            categoryName = null;
            categoryColor = null;
            if (string.IsNullOrWhiteSpace(itemKey))
            {
                return;
            }

            if (itemKey.StartsWith("app:", StringComparison.OrdinalIgnoreCase))
            {
                string proc = itemKey.Substring(4);
                if (appByName.TryGetValue(proc, out AppModel app)
                    && app.CategoryID > 0
                    && appCategories != null
                    && appCategories.TryGetValue(app.CategoryID, out CategoryModel cat)
                    && !string.IsNullOrWhiteSpace(cat.Color))
                {
                    categoryName = cat.Name;
                    categoryColor = cat.Color;
                }
            }
            else if (itemKey.StartsWith("web:", StringComparison.OrdinalIgnoreCase))
            {
                string dom = itemKey.Substring(4);
                if (siteByDomain.TryGetValue(dom, out WebSiteModel site)
                    && site.CategoryID > 0
                    && webCategories != null
                    && webCategories.TryGetValue(site.CategoryID, out WebSiteCategoryModel wcat)
                    && !string.IsNullOrWhiteSpace(wcat.Color))
                {
                    categoryName = wcat.Name;
                    categoryColor = wcat.Color;
                }
            }
        }

        private string ResolveKeyDisplayName(string key, Dictionary<int, AppModel> appMap, Dictionary<int, WebSiteModel> siteMap)
        {
            if (key.StartsWith("app:", StringComparison.OrdinalIgnoreCase))
            {
                string proc = key.Substring(4);
                var app = appMap.Values.FirstOrDefault(a => string.Equals(a.Name, proc, StringComparison.OrdinalIgnoreCase));
                return app != null ? GetAppDisplayName(app) : proc;
            }
            if (key.StartsWith("web:", StringComparison.OrdinalIgnoreCase))
            {
                string dom = key.Substring(4);
                var site = siteMap.Values.FirstOrDefault(s => string.Equals(s.Domain, dom, StringComparison.OrdinalIgnoreCase));
                return site != null ? GetSiteDisplayName(site) : dom;
            }
            return key;
        }

        private static string BuildAppKey(string processName) => "app:" + processName;
        private static string BuildWebKey(string domain) => "web:" + domain;

        private static string GetAppDisplayName(AppModel app)
        {
            if (!string.IsNullOrWhiteSpace(app.Alias)) return app.Alias;
            if (!string.IsNullOrWhiteSpace(app.Description)) return app.Description;
            return app.Name;
        }

        private static string GetSiteDisplayName(WebSiteModel site)
        {
            if (!string.IsNullOrWhiteSpace(site.Alias)) return site.Alias;
            if (!string.IsNullOrWhiteSpace(site.Title)) return site.Title;
            return site.Domain;
        }

        private static bool IsInternalDomain(string domain)
        {
            if (string.IsNullOrWhiteSpace(domain)) return true;
            string d = domain.Trim().ToLowerInvariant();
            return d.StartsWith("about:")
                || d.StartsWith("chrome:")
                || d.StartsWith("edge:")
                || d.StartsWith("moz-extension:")
                || d.StartsWith("chrome-extension:");
        }

        private static void AddDaySeconds(Dictionary<string, int> map, string key, int seconds)
        {
            if (seconds <= 0) return;
            map[key] = map.TryGetValue(key, out int existing) ? existing + seconds : seconds;
        }

        private static int Percentile(List<int> sorted, double p)
        {
            if (sorted == null || sorted.Count == 0) return 0;
            if (sorted.Count == 1) return sorted[0];
            double index = p * (sorted.Count - 1);
            int low = (int)Math.Floor(index);
            int high = (int)Math.Ceiling(index);
            if (low == high) return sorted[low];
            double weight = index - low;
            return (int)Math.Round(sorted[low] * (1 - weight) + sorted[high] * weight);
        }
    }
}
