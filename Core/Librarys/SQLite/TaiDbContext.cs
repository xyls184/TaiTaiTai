using Core.Models;
using Core.Models.Db;
using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Data.SQLite;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Core.Librarys.SQLite
{
    public class TaiDbContext : DbContext
    {
        /// <summary>
        /// 每日数据
        /// </summary>
        public DbSet<DailyLogModel> DailyLog { get; set; }
        /// <summary>
        /// 时段数据
        /// </summary>
        public DbSet<HoursLogModel> HoursLog { get; set; }
        public DbSet<AppModel> App { get; set; }
        /// <summary>
        /// 分类
        /// </summary>
        public DbSet<CategoryModel> Categorys { get; set; }
        /// <summary>
        /// 网站
        /// </summary>
        public DbSet<WebSiteModel> WebSites { get; set; }
        /// <summary>
        /// 网站分类
        /// </summary>
        public DbSet<WebSiteCategoryModel> WebSiteCategories { get; set; }
        /// <summary>
        /// 网页浏览记录（每小时）
        /// </summary>
        public DbSet<WebBrowseLogModel> WebBrowserLogs { get; set; }
        /// <summary>
        /// 网页链接
        /// </summary>
        public DbSet<WebUrlModel> WebUrls { get; set; }
        /// <summary>
        /// 应用连续停留明细
        /// </summary>
        public DbSet<FocusSessionModel> FocusSessions { get; set; }
        /// <summary>
        /// 网页域名连续停留明细
        /// </summary>
        public DbSet<WebFocusSessionModel> WebFocusSessions { get; set; }

        private static string _dbFilePath = Path.Combine(FileHelper.GetRootDirectory(), "Data", "data.db");
        private Action _onDispose;

        static TaiDbContext()
        {
            DbConfiguration.SetConfiguration(new SQLiteConfiguration());
        }

        public TaiDbContext() : this(null)
        {
        }

        public TaiDbContext(Action onDispose)
       : base(new SQLiteConnection()
       {
           ConnectionString = $"Data Source={_dbFilePath}",
           BusyTimeout = 5000
       }, true)
        {
            _onDispose = onDispose;
        }

        protected override void Dispose(bool disposing)
        {
            try
            {
                base.Dispose(disposing);
            }
            finally
            {
                Interlocked.Exchange(ref _onDispose, null)?.Invoke();
            }
        }

        protected override void OnModelCreating(DbModelBuilder modelBuilder)
        {
            var model = modelBuilder.Build(Database.Connection);
            new SQLiteBuilder(model).SelfCheck();
        }

        public void SelfCheck()
        {
            Database.ExecuteSqlCommand("select count(*) from sqlite_master where type='table' and name='tai'");
            Database.ExecuteSqlCommand(TransactionalBehavior.DoNotEnsureTransaction, "PRAGMA journal_mode=WAL;");
            Database.ExecuteSqlCommand(TransactionalBehavior.DoNotEnsureTransaction, "PRAGMA synchronous=NORMAL;");
            Database.ExecuteSqlCommand("CREATE INDEX IF NOT EXISTS idx_dailylog_date_app ON DailyLogModels(Date, AppModelID);");
            Database.ExecuteSqlCommand("CREATE INDEX IF NOT EXISTS idx_hourslog_time_app ON HoursLogModels(DataTime, AppModelID);");
            Database.ExecuteSqlCommand("CREATE INDEX IF NOT EXISTS idx_webbrowselog_time_site ON WebBrowseLogModels(LogTime, SiteId);");
            Database.ExecuteSqlCommand("CREATE INDEX IF NOT EXISTS idx_webbrowselog_time_url ON WebBrowseLogModels(LogTime, UrlId);");
            Database.ExecuteSqlCommand("CREATE TABLE IF NOT EXISTS \"FocusSessionModels\" ([ID] INTEGER PRIMARY KEY,[AppModelID] int NULL DEFAULT 0,[PrevAppModelID] int NULL DEFAULT 0,[StartTime] datetime NULL DEFAULT '',[EndTime] datetime NULL DEFAULT '',[Duration] int NULL DEFAULT 0,[EndReason] int NULL DEFAULT 0);");
            Database.ExecuteSqlCommand("CREATE TABLE IF NOT EXISTS \"WebFocusSessionModels\" ([ID] INTEGER PRIMARY KEY,[SiteId] int NULL DEFAULT 0,[PrevSiteId] int NULL DEFAULT 0,[StartTime] datetime NULL DEFAULT '',[EndTime] datetime NULL DEFAULT '',[Duration] int NULL DEFAULT 0);");
            Database.ExecuteSqlCommand("CREATE INDEX IF NOT EXISTS idx_focussession_time_app ON FocusSessionModels(StartTime, AppModelID);");
            Database.ExecuteSqlCommand("CREATE INDEX IF NOT EXISTS idx_webfocussession_time_site ON WebFocusSessionModels(StartTime, SiteId);");
        }
    }
}