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

        public static string DbFilePath => _dbFilePath;

        static TaiDbContext()
        {
            DbConfiguration.SetConfiguration(new SQLiteConfiguration());
            System.Data.Entity.Database.SetInitializer<TaiDbContext>(null);
        }

        public static string BuildConnectionString(string dbPath = null)
        {
            return DatabaseMigrator.BuildConnectionString(string.IsNullOrWhiteSpace(dbPath) ? _dbFilePath : dbPath);
        }

        public TaiDbContext() : this(null)
        {
        }

        public TaiDbContext(Action onDispose)
            : base(new SQLiteConnection(BuildConnectionString()), true)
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
            base.OnModelCreating(modelBuilder);
        }

        public void SelfCheck()
        {
            DatabaseMigrator.Migrate(_dbFilePath);
        }
    }
}