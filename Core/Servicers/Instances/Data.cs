using Core.Librarys.SQLite;
using Core.Models;
using Core.Servicers.Interfaces;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Data.Entity;
using System.Windows.Threading;
using Core.Models.Data;
using Core.Librarys;
using Npoi.Mapper;
using System.IO;
using CsvHelper;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows;

namespace Core.Servicers.Instances
{
    public class Data : IData
    {
        private readonly IAppData _appData;
        private readonly IDatabase _database;
        private readonly object setLock = new object();
        public Data(IAppData appData_, IDatabase database_)
        {
            _appData = appData_;
            _database = database_;
        }

        public void UpdateAppDuration(string process_, int duration_, DateTime startTime_)
        {
            //  过滤无效值
            if (string.IsNullOrEmpty(process_) || duration_ <= 0 || startTime_ == DateTime.MinValue) return;

            Debug.WriteLine($"UpdateAppDuration,process:{process_},duration:{duration_},start:{startTime_}");
            //  开始时间剩余最大统计时长
            int startTimeMaxHoursDuration = (59 - startTime_.Minute) * 60 + (60 - startTime_.Second);
            //  开始时间使用时长
            int startTimeHoursDuration = duration_ > startTimeMaxHoursDuration ? startTimeMaxHoursDuration : duration_;
            //  剩余时长
            int outHoursDuration = duration_ - startTimeHoursDuration;
            //  结束时间
            DateTime endTime = new DateTime(startTime_.Year, startTime_.Month, startTime_.Day, startTime_.Hour, 0, 0);
            //  时段使用数据
            Dictionary<DateTime, int> durationHoursData = new Dictionary<DateTime, int>
            {
                { endTime, startTimeHoursDuration }
            };
            //  计算时段数据
            if (outHoursDuration > 0)
            {
                int outHours = outHoursDuration / 3600;

                DateTime outStartTime = new DateTime(startTime_.Year, startTime_.Month, startTime_.Day, startTime_.Hour, 0, 0);
                for (int i = 0; i < outHours; i++)
                {
                    outStartTime = outStartTime.AddHours(1);
                    int duration = 3600;
                    durationHoursData.Add(outStartTime, duration);
                }
                if (outHoursDuration % 3600 > 0)
                {
                    outStartTime = outStartTime.AddHours(1);
                    int duration = outHoursDuration - outHours * 3600;
                    durationHoursData.Add(outStartTime, duration);
                }
                endTime = outStartTime;
            }

            //  计算每日统计数据
            DateTime nextDayTime = new DateTime(startTime_.Year, startTime_.Month, startTime_.Day, 0, 0, 0).AddDays(1);
            int startTimeMaxDayDuration = (int)(nextDayTime - startTime_).TotalSeconds;
            //  开始时间使用时长
            int startTimeDayDuration = duration_ > startTimeMaxDayDuration ? startTimeMaxDayDuration : duration_;
            //  剩余时长
            int outDayDuration = duration_ - startTimeDayDuration;
            //  结束时间
            DateTime endDayTime = startTime_.Date;
            //  每日使用数据
            Dictionary<DateTime, int> durationDayData = new Dictionary<DateTime, int>
            {
                { startTime_.Date, startTimeDayDuration }
            };
            if (outDayDuration > 0)
            {
                int outDays = outDayDuration / 86400;

                DateTime outStartTime = new DateTime(startTime_.Year, startTime_.Month, startTime_.Day, 0, 0, 0);
                for (int i = 0; i < outDays; i++)
                {
                    outStartTime = outStartTime.AddDays(1);
                    int duration = 86400;
                    durationDayData.Add(outStartTime, duration);
                }
                if (outDayDuration % 86400 > 0)
                {
                    outStartTime = outStartTime.AddDays(1);
                    int duration = outDayDuration - outDays * 86400;
                    durationDayData.Add(outStartTime, duration);
                }
                endDayTime = outStartTime.Date;
            }

            //  开始写入数据
            try
            {
                using (var db = _database.GetWriterContext())
                {
                    var app = db.App.Where(m => m.Name == process_).FirstOrDefault();
                    if (app == null)
                    {
                        _database.CloseWriter();
                        return;
                    }

                    //  更新app累计总时长
                    app.TotalTime += duration_;

                    //  更新每日数据
                    var dailyLogs = db.DailyLog.Where(m => m.Date >= startTime_.Date && m.Date <= endDayTime && m.AppModelID == app.ID).ToList();
                    foreach (var item in durationDayData)
                    {
                        var log = dailyLogs.Where(m => m.Date == item.Key).FirstOrDefault();
                        if (log == null)
                        {
                            //数据库中没有时则创建
                            db.DailyLog.Add(new DailyLogModel()
                            {
                                Date = item.Key,
                                AppModelID = app.ID,
                                Time = item.Value,
                            });
                        }
                        else
                        {
                            int time = log.Time + item.Value;
                            log.Time = time > 86400 ? 86400 : time;
                        }
                    }
                    //  更新时段数据
                    var startDataTime = new DateTime(startTime_.Year, startTime_.Month, startTime_.Day, startTime_.Hour, 0, 0);
                    var hoursLogs = db.HoursLog.Where(m => m.DataTime >= startDataTime && m.DataTime <= endTime && m.AppModelID == app.ID).ToList();
                    foreach (var item in durationHoursData)
                    {
                        var log = hoursLogs.Where(m => m.DataTime == item.Key).FirstOrDefault();
                        if (log == null)
                        {
                            //  没有记录时创建
                            db.HoursLog.Add(new HoursLogModel()
                            {
                                DataTime = item.Key,
                                AppModelID = app.ID,
                                Time = item.Value
                            });
                        }
                        else
                        {
                            int time = log.Time + item.Value;
                            log.Time = time > 3600 ? 3600 : time;
                        }
                    }
                    db.SaveChanges();

                    var cachedApp = _appData.GetApp(app.ID);
                    if (cachedApp != null)
                    {
                        cachedApp.TotalTime = app.TotalTime;
                    }
                }
            }
            catch (Exception e)
            {
                Logger.Error($"UpdateAppDuration error!Process:{process_},Duration:{duration_},StartDateTime:{startTime_}.\r\nError:\r\n{e.Message}");
            }
        }

        public List<DailyLogModel> GetTodaylogList()
        {
            using (var db = _database.GetReaderContext())
            {
                var today = DateTime.Now.Date;
                var res = db.DailyLog.Where(m => m.Date == today && m.AppModelID != 0);
                return res.ToList();
            }
        }

        public IEnumerable<DailyLogModel> GetDateRangelogList(DateTime start, DateTime end, int take = -1, int skip = -1)
        {
            using (var db = _database.GetReaderContext())
            {
                var data = db.DailyLog
                .Where(m => m.Date >= start && m.Date <= end && m.AppModelID != 0)
                .GroupBy(m => m.AppModelID)
                .Select(m => new
                {
                    Time = m.Sum(a => a.Time),
                    Date = m.FirstOrDefault().Date,
                    AppID = m.FirstOrDefault().AppModelID
                });
                if (skip > 0 && take > 0)
                {
                    data = data.OrderByDescending(m => m.Time).Skip(skip).Take(take);
                }
                else if (skip > 0)
                {
                    data = data.OrderByDescending(m => m.Time).Skip(skip);
                }
                else if (take > 0)
                {
                    data = data.OrderByDescending(m => m.Time).Take(take);
                }
                else
                {
                    data = data.OrderByDescending(m => m.Time);
                }



                //: db.DailyLog
                //.Where(m => m.Date >= start && m.Date <= end && m.AppModelID != 0)
                //.GroupBy(m => m.AppModelID)
                //.Select(m => new
                //{
                //    Time = m.Sum(a => a.Time),
                //    Date = m.FirstOrDefault().Date,
                //    AppID = m.FirstOrDefault().AppModelID
                //})
                //.OrderByDescending(m => m.Time)
                //.Take(take);

                var res = data
                .ToList()
                .Select(m => new DailyLogModel
                {
                    Time = m.Time,
                    Date = m.Date,
                    AppModelID = m.AppID
                }).ToList();

                foreach (var log in res)
                {
                    log.AppModel = _appData.GetApp(log.AppModelID);
                }

                return res;
            }
        }

        public IEnumerable<DailyLogModel> GetThisWeeklogList()
        {
            DateTime weekStartDate = DateTime.Now, weekEndDate = DateTime.Now;
            if (DateTime.Now.DayOfWeek == DayOfWeek.Monday)
            {
                weekStartDate = DateTime.Now.Date;
                weekEndDate = DateTime.Now.Date.AddDays(6);
            }
            else
            {
                int weekNum = (int)DateTime.Now.DayOfWeek;
                if (weekNum == 0)
                {
                    weekNum = 7;
                }
                weekNum -= 1;
                weekStartDate = DateTime.Now.Date.AddDays(-weekNum);
                weekEndDate = weekStartDate.Date.AddDays(6);
            }

            return GetDateRangelogList(weekStartDate, weekEndDate);
        }

        public IEnumerable<DailyLogModel> GetLastWeeklogList()
        {
            DateTime weekStartDate = DateTime.Now, weekEndDate = DateTime.Now;

            int weekNum = (int)DateTime.Now.DayOfWeek;
            if (weekNum == 0)
            {
                weekNum = 7;
            }


            weekStartDate = DateTime.Now.Date.AddDays(-6 - weekNum);
            weekEndDate = weekStartDate.AddDays(6);

            return GetDateRangelogList(weekStartDate, weekEndDate);
        }

        public List<DailyLogModel> GetProcessMonthLogList(int appID, DateTime month)
        {
            var range = Time.GetMonthDate(month);
            DateTime monthStart = range[0].Date;
            DateTime monthEndExclusive = range[1].Date.AddDays(1);
            using (var db = _database.GetReaderContext())
            {
                var res = db.DailyLog
                    .AsNoTracking()
                    .Where(m => m.AppModelID == appID && m.Date >= monthStart && m.Date < monthEndExclusive)
                    .ToList();
                var app = _appData.GetApp(appID);
                foreach (var log in res)
                {
                    log.AppModel = app;
                }
                return res;
            }
        }


        public void Clear(int appID, DateTime month)
        {
            DateTime monthStart = new DateTime(month.Year, month.Month, 1);
            DateTime monthEndExclusive = monthStart.AddMonths(1);

            using (var db = _database.GetWriterContext())
            {
                db.DailyLog.RemoveRange(
                    db.DailyLog.Where(m =>
                        m.AppModelID == appID
                        && m.Date >= monthStart
                        && m.Date < monthEndExclusive));

                db.HoursLog.RemoveRange(
                    db.HoursLog.Where(m =>
                        m.AppModelID == appID
                        && m.DataTime >= monthStart
                        && m.DataTime < monthEndExclusive));

                db.FocusSessions.RemoveRange(
                    db.FocusSessions.Where(m =>
                        m.AppModelID == appID
                        && m.StartTime >= monthStart
                        && m.StartTime < monthEndExclusive));

                db.SaveChanges();

                int updatedTotal = db.DailyLog
                    .Where(m => m.AppModelID == appID)
                    .Select(m => (int?)m.Time)
                    .Sum() ?? 0;

                db.Database.ExecuteSqlCommand("update AppModels set TotalTime = {0} where ID = {1}", updatedTotal, appID);

                var cachedApp = _appData.GetApp(appID);
                if (cachedApp != null)
                {
                    cachedApp.TotalTime = updatedTotal;
                }
            }
        }

        public DailyLogModel GetProcess(int appID, DateTime day)
        {
            DateTime dayStart = day.Date;
            DateTime dayEndExclusive = dayStart.AddDays(1);

            using (var db = _database.GetReaderContext())
            {
                return db.DailyLog
                    .AsNoTracking()
                    .FirstOrDefault(m =>
                        m.AppModelID == appID
                        && m.Date >= dayStart
                        && m.Date < dayEndExclusive);
            }
        }

        public struct CategoryHoursDataModel
        {
            public int Total { get; set; }
            public int CategoryID { get; set; }
            public DateTime Time { get; set; }

        }

        public List<ColumnDataModel> GetCategoryHoursData(DateTime date)
        {
            using (var db = _database.GetReaderContext())
            {
                string startStr = date.Date.ToString("yyyy-MM-dd 00:00:00");
                string endStr = date.Date.ToString("yyyy-MM-dd 23:59:59");
                var data = db.Database.SqlQuery<CategoryHoursDataModel>(
                    "select sum(HoursLogModels.Time) as Total,AppModels.CategoryID,HoursLogModels.DataTime as Time from HoursLogModels join AppModels on AppModels.ID=HoursLogModels.AppModelID where HoursLogModels.DataTime>={0} and HoursLogModels.DataTime<={1} GROUP BY AppModels.CategoryID,HoursLogModels.DataTime",
                    startStr, endStr).ToArray();

                var categoryIds = data.Select(m => m.CategoryID).Distinct().OrderByDescending(id => id).ToList();
                var lookup = new Dictionary<Tuple<int, int>, int>();
                foreach (var row in data)
                {
                    var key = Tuple.Create(row.CategoryID, row.Time.Hour);
                    lookup[key] = (lookup.TryGetValue(key, out int existing) ? existing : 0) + row.Total;
                }

                var list = new List<ColumnDataModel>(categoryIds.Count);
                foreach (int categoryId in categoryIds)
                {
                    var values = new double[24];
                    for (int h = 0; h < 24; h++)
                    {
                        if (lookup.TryGetValue(Tuple.Create(categoryId, h), out int total))
                        {
                            values[h] = total;
                        }
                    }
                    list.Add(new ColumnDataModel
                    {
                        CategoryID = categoryId,
                        Values = values
                    });
                }
                return list;
            }
        }

        public List<ColumnDataModel> GetCategoryRangeData(DateTime start, DateTime end)
        {
            using (var db = _database.GetReaderContext())
            {
                string startStr = start.Date.ToString("yyyy-MM-dd HH:mm:ss");
                string endStr = end.Date.ToString("yyyy-MM-dd HH:mm:ss");
                var data = db.Database.SqlQuery<CategoryHoursDataModel>(
                    "select sum(DailyLogModels.Time) as Total,AppModels.CategoryID,DailyLogModels.Date as Time from DailyLogModels join AppModels on AppModels.ID=DailyLogModels.AppModelID where DailyLogModels.Date>={0} and DailyLogModels.Date<={1} GROUP BY AppModels.CategoryID,DailyLogModels.Date",
                    startStr, endStr).ToArray();

                var categoryIds = data.Select(m => m.CategoryID).Distinct().OrderByDescending(id => id).ToList();
                int days = (int)(end.Date - start.Date).TotalDays + 1;
                var lookup = new Dictionary<Tuple<int, DateTime>, int>();
                foreach (var row in data)
                {
                    var key = Tuple.Create(row.CategoryID, row.Time.Date);
                    lookup[key] = (lookup.TryGetValue(key, out int existing) ? existing : 0) + row.Total;
                }

                var list = new List<ColumnDataModel>(categoryIds.Count);
                foreach (int categoryId in categoryIds)
                {
                    var values = new double[days];
                    for (int i = 0; i < days; i++)
                    {
                        DateTime day = start.Date.AddDays(i);
                        if (lookup.TryGetValue(Tuple.Create(categoryId, day), out int total))
                        {
                            values[i] = total;
                        }
                    }
                    list.Add(new ColumnDataModel
                    {
                        CategoryID = categoryId,
                        Values = values
                    });
                }
                return list;
            }
        }

        public List<ColumnDataModel> GetCategoryYearData(DateTime date)
        {
            using (var db = _database.GetReaderContext())
            {
                var dateArr = Time.GetYearDate(date);
                string startStr = dateArr[0].Date.ToString("yyyy-MM-dd HH:mm:ss");
                string endStr = dateArr[1].Date.ToString("yyyy-MM-dd HH:mm:ss");
                var data = db.Database.SqlQuery<CategoryHoursDataModel>(
                    "select sum(DailyLogModels.Time) as Total,AppModels.CategoryID,DailyLogModels.Date as Time from DailyLogModels join AppModels on AppModels.ID=DailyLogModels.AppModelID where DailyLogModels.Date>={0} and DailyLogModels.Date<={1} GROUP BY AppModels.CategoryID,DailyLogModels.Date",
                    startStr, endStr).ToArray();

                var categoryIds = data.Select(m => m.CategoryID).Distinct().OrderByDescending(id => id).ToList();
                var lookup = new Dictionary<Tuple<int, int>, int>();
                foreach (var row in data)
                {
                    var key = Tuple.Create(row.CategoryID, row.Time.Month);
                    lookup[key] = (lookup.TryGetValue(key, out int existing) ? existing : 0) + row.Total;
                }

                var list = new List<ColumnDataModel>(categoryIds.Count);
                foreach (int categoryId in categoryIds)
                {
                    var values = new double[12];
                    for (int m = 1; m <= 12; m++)
                    {
                        if (lookup.TryGetValue(Tuple.Create(categoryId, m), out int total))
                        {
                            values[m - 1] = total;
                        }
                    }
                    list.Add(new ColumnDataModel
                    {
                        CategoryID = categoryId,
                        Values = values
                    });
                }
                return list;
            }
        }

        public struct ColumnItemDataModel
        {
            public int Total { get; set; }
            public int AppID { get; set; }
            public DateTime Time { get; set; }

        }

        public List<ColumnDataModel> GetAppDayData(int appID, DateTime date)
        {
            using (var db = _database.GetReaderContext())
            {
                string startStr = date.Date.ToString("yyyy-MM-dd HH:mm:ss");
                string endStr = date.Date.ToString("yyyy-MM-dd 23:59:59");
                var data = db.Database.SqlQuery<ColumnItemDataModel>(
                    "select sum(Time) as Total,AppModelID as AppID,DataTime as Time from HoursLogModels where AppModelID={0} and DataTime>={1} and DataTime<={2} GROUP BY AppModelID,DataTime",
                    appID, startStr, endStr).ToArray();

                var lookup = new Dictionary<int, int>();
                foreach (var row in data)
                {
                    lookup[row.Time.Hour] = (lookup.TryGetValue(row.Time.Hour, out int existing) ? existing : 0) + row.Total;
                }

                var values = new double[24];
                for (int h = 0; h < 24; h++)
                {
                    if (lookup.TryGetValue(h, out int total))
                    {
                        values[h] = total;
                    }
                }

                return new List<ColumnDataModel>
                {
                    new ColumnDataModel
                    {
                        AppId = appID,
                        Values = values
                    }
                };
            }
        }

        public List<ColumnDataModel> GetAppRangeData(int appID, DateTime start, DateTime end)
        {
            using (var db = _database.GetReaderContext())
            {
                string startStr = start.Date.ToString("yyyy-MM-dd HH:mm:ss");
                string endStr = end.Date.ToString("yyyy-MM-dd HH:mm:ss");
                var data = db.Database.SqlQuery<ColumnItemDataModel>(
                    "select sum(Time) as Total,AppModelID as AppID,Date as Time from DailyLogModels where AppModelID={0} and Date>={1} and Date<={2} GROUP BY Date",
                    appID, startStr, endStr).ToArray();

                int days = (int)(end.Date - start.Date).TotalDays + 1;
                var lookup = new Dictionary<DateTime, int>();
                foreach (var row in data)
                {
                    DateTime key = row.Time.Date;
                    lookup[key] = (lookup.TryGetValue(key, out int existing) ? existing : 0) + row.Total;
                }

                var values = new double[days];
                for (int i = 0; i < days; i++)
                {
                    if (lookup.TryGetValue(start.Date.AddDays(i), out int total))
                    {
                        values[i] = total;
                    }
                }

                return new List<ColumnDataModel>
                {
                    new ColumnDataModel
                    {
                        AppId = appID,
                        Values = values
                    }
                };
            }
        }

        public List<ColumnDataModel> GetAppYearData(int appID, DateTime date)
        {
            using (var db = _database.GetReaderContext())
            {
                var dateArr = Time.GetYearDate(date);
                string startStr = dateArr[0].Date.ToString("yyyy-MM-dd HH:mm:ss");
                string endStr = dateArr[1].Date.ToString("yyyy-MM-dd HH:mm:ss");
                var data = db.Database.SqlQuery<ColumnItemDataModel>(
                    "select sum(Time) as Total,AppModelID as AppID,Date as Time from DailyLogModels where AppModelID={0} and Date>={1} and Date<={2} GROUP BY Date",
                    appID, startStr, endStr).ToArray();

                var lookup = new Dictionary<int, int>();
                foreach (var row in data)
                {
                    lookup[row.Time.Month] = (lookup.TryGetValue(row.Time.Month, out int existing) ? existing : 0) + row.Total;
                }

                var values = new double[12];
                for (int m = 1; m <= 12; m++)
                {
                    if (lookup.TryGetValue(m, out int total))
                    {
                        values[m - 1] = total;
                    }
                }

                return new List<ColumnDataModel>
                {
                    new ColumnDataModel
                    {
                        AppId = appID,
                        Values = values
                    }
                };
            }
        }

        public void ClearRange(DateTime start, DateTime end)
        {
            end = new DateTime(end.Year, end.Month, DateTime.DaysInMonth(end.Year, end.Month));
            string startStr = start.Date.ToString("yyyy-MM-01 00:00:00");
            string endStr = end.Date.ToString("yyyy-MM-dd 23:59:59");

            using (var db = _database.GetWriterContext())
            {
                db.Database.ExecuteSqlCommand("delete from DailyLogModels where Date >= {0} and Date <= {1}", startStr, endStr);
                db.Database.ExecuteSqlCommand("delete from HoursLogModels where DataTime >= {0} and DataTime <= {1}", startStr, endStr);
                db.Database.ExecuteSqlCommand("delete from FocusSessionModels where StartTime >= {0} and StartTime <= {1}", startStr, endStr);
                db.Database.ExecuteSqlCommand("update AppModels set TotalTime = COALESCE((select sum(Time) from DailyLogModels where DailyLogModels.AppModelID = AppModels.ID), 0)");

                var refreshedTotals = db.App.AsNoTracking().Select(a => new { a.ID, a.TotalTime }).ToList();
                foreach (var item in refreshedTotals)
                {
                    var cachedApp = _appData.GetApp(item.ID);
                    if (cachedApp != null)
                    {
                        cachedApp.TotalTime = item.TotalTime;
                    }
                }
            }
        }

        public void ExportToExcel(string dir, DateTime start, DateTime end)
        {
            start = new DateTime(start.Year, start.Month, 1, 0, 0, 0);
            end = new DateTime(end.Year, end.Month, DateTime.DaysInMonth(end.Year, end.Month), 23, 59, 59);

            using (var db = _database.GetReaderContext())
            {
                var categoryMap = db.Categorys
                    .AsNoTracking()
                    .ToList()
                    .ToDictionary(c => c.ID, c => c);
                var appMap = db.App
                    .AsNoTracking()
                    .ToList()
                    .ToDictionary(a => a.ID, a => a);

                var day = db.DailyLog
                    .AsNoTracking()
                    .Where(m => m.Date >= start.Date && m.Date <= end.Date)
                    .ToList()
                    .Select(m =>
                    {
                        appMap.TryGetValue(m.AppModelID, out var app);
                        CategoryModel category = null;
                        if (app != null)
                        {
                            categoryMap.TryGetValue(app.CategoryID, out category);
                        }
                        return new
                        {
                            日期 = m.Date,
                            应用 = app != null ? app.Name : "未知",
                            描述 = app != null ? app.Description : "未知",
                            时长 = m.Time,
                            分类 = category != null ? category.Name : "未知"
                        };
                    })
                    .ToList();

                var hours = db.HoursLog
                    .AsNoTracking()
                    .Where(m => m.DataTime >= start && m.DataTime <= end)
                    .ToList()
                    .Select(m =>
                    {
                        appMap.TryGetValue(m.AppModelID, out var app);
                        CategoryModel category = null;
                        if (app != null)
                        {
                            categoryMap.TryGetValue(app.CategoryID, out category);
                        }
                        return new
                        {
                            时段 = m.DataTime,
                            应用 = app != null ? app.Name : "未知",
                            描述 = app != null ? app.Description : "未知",
                            时长 = m.Time,
                            分类 = category != null ? category.Name : "未知"
                        };
                    })
                    .ToList();
                var mapper = new Mapper();
                mapper.Put(day, "每日");
                mapper.Put(hours, "时段");

                string name = $"Tai数据({start.ToString("yyyy年MM月")}-{end.ToString("yyyy年MM月")})";
                if (start.Year == end.Year && start.Month == end.Month)
                {
                    name = $"Tai数据({start.ToString("yyyy年MM月")})";
                }
                mapper.Save(Path.Combine(dir, $"{name}.xlsx"));

                //  导出csv
                using (var writer = new StreamWriter(Path.Combine(dir, $"{name}-每日.csv"), false, System.Text.Encoding.UTF8))
                using (var csv = new CsvWriter(writer, CultureInfo.InvariantCulture))
                {
                    csv.WriteRecords(day);
                }

                using (var writer = new StreamWriter(Path.Combine(dir, $"{name}-时段.csv"), false, System.Text.Encoding.UTF8))
                using (var csv = new CsvWriter(writer, CultureInfo.InvariantCulture))
                {
                    csv.WriteRecords(hours);
                }
            }
        }

        public int GetDateRangeAppCount(DateTime start, DateTime end)
        {
            using (var db = _database.GetReaderContext())
            {
                var res = db.DailyLog
                .Where(m => m.Date >= start && m.Date <= end && m.AppModelID != 0)
                .GroupBy(m => m.AppModelID)
                .Count();

                return res;
            }
        }

        public IEnumerable<HoursLogModel> GetTimeRangelogList(DateTime time)
        {
            time = new DateTime(time.Year, time.Month, time.Day, time.Hour, 0, 0);
            using (var db = _database.GetReaderContext())
            {
                var res = db.HoursLog.Where(m => m.DataTime == time).ToList();

                foreach (var log in res)
                {
                    log.AppModel = _appData.GetApp(log.AppModelID);
                }

                return res;
            }
        }

        public struct TimeDataModel
        {
            public int Total { get; set; }
            public DateTime Time { get; set; }
        }
        public double[] GetRangeTotalData(DateTime start, DateTime end)
        {
            using (var db = _database.GetReaderContext())
            {
                if (start.Date == end.Date)
                {
                    string startStr = start.Date.ToString("yyyy-MM-dd 00:00:00");
                    string endStr = start.Date.ToString("yyyy-MM-dd 23:59:59");
                    var data = db.Database.SqlQuery<TimeDataModel>(
                        "select sum(Time) as Total,DataTime as Time from HoursLogModels where HoursLogModels.DataTime>={0} and HoursLogModels.DataTime<={1} GROUP BY DataTime",
                        startStr, endStr).ToArray();

                    var lookup = new Dictionary<int, int>();
                    foreach (var row in data)
                    {
                        lookup[row.Time.Hour] = (lookup.TryGetValue(row.Time.Hour, out int existing) ? existing : 0) + row.Total;
                    }

                    double[] result = new double[24];
                    for (int h = 0; h < 24; h++)
                    {
                        if (lookup.TryGetValue(h, out int total))
                        {
                            result[h] = total;
                        }
                    }
                    return result;
                }
                else
                {
                    int days = (int)(end.Date - start.Date).TotalDays + 1;
                    string startStr = start.Date.ToString("yyyy-MM-dd 00:00:00");
                    string endStr = end.Date.ToString("yyyy-MM-dd 23:59:59");
                    var data = db.Database.SqlQuery<TimeDataModel>(
                        "select sum(Time) as Total,Date as Time from DailyLogModels where DailyLogModels.Date>={0} and DailyLogModels.Date<={1} GROUP BY Date",
                        startStr, endStr).ToArray();

                    var lookup = new Dictionary<DateTime, int>();
                    foreach (var row in data)
                    {
                        DateTime key = row.Time.Date;
                        lookup[key] = (lookup.TryGetValue(key, out int existing) ? existing : 0) + row.Total;
                    }

                    double[] result = new double[days];
                    for (int i = 0; i < days; i++)
                    {
                        if (lookup.TryGetValue(start.Date.AddDays(i), out int total))
                        {
                            result[i] = total;
                        }
                    }

                    return result;
                }
            }
        }

        public double[] GetMonthTotalData(DateTime date)
        {
            using (var db = _database.GetReaderContext())
            {
                var dateArr = Time.GetYearDate(date);
                string startStr = dateArr[0].Date.ToString("yyyy-MM-dd HH:mm:ss");
                string endStr = dateArr[1].Date.ToString("yyyy-MM-dd HH:mm:ss");
                var data = db.Database.SqlQuery<TimeDataModel>(
                    "select sum(Time) as Total,Date as Time from DailyLogModels where Date>={0} and Date<={1} GROUP BY Date",
                    startStr, endStr).ToArray();

                var lookup = new Dictionary<int, int>();
                foreach (var row in data)
                {
                    lookup[row.Time.Month] = (lookup.TryGetValue(row.Time.Month, out int existing) ? existing : 0) + row.Total;
                }

                double[] result = new double[12];
                for (int m = 1; m <= 12; m++)
                {
                    if (lookup.TryGetValue(m, out int total))
                    {
                        result[m - 1] = total;
                    }
                }
                return result;
            }
        }

        public void Clear(int appID_)
        {
            using (var db = _database.GetWriterContext())
            {
                db.Database.ExecuteSqlCommand("delete from DailyLogModels where AppModelID = {0}", appID_);
                db.Database.ExecuteSqlCommand("delete from HoursLogModels where AppModelID = {0}", appID_);
                db.Database.ExecuteSqlCommand("delete from FocusSessionModels where AppModelID = {0}", appID_);
                db.Database.ExecuteSqlCommand("update AppModels set TotalTime = 0 where ID = {0}", appID_);

                var cachedApp = _appData.GetApp(appID_);
                if (cachedApp != null)
                {
                    cachedApp.TotalTime = 0;
                }
            }
        }
    }
}
