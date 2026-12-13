using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.IO;
using System.Linq;

namespace Core.Librarys.SQLite
{
    /// <summary>
    /// 基于 PRAGMA user_version 与 _SchemaMigrations 的版本化 SQLite 数据库迁移器
    /// </summary>
    public static class DatabaseMigrator
    {
        public const int LatestVersion = 3;

        private static readonly object _migrateLock = new object();

        public static string BuildConnectionString(string dbPath)
        {
            var builder = new SQLiteConnectionStringBuilder
            {
                DataSource = dbPath,
                Pooling = true,
                JournalMode = SQLiteJournalModeEnum.Wal,
                SyncMode = SynchronizationModes.Normal,
                CacheSize = -8000,
                BusyTimeout = 5000
            };
            return builder.ConnectionString;
        }

        public static int GetCurrentVersion(string dbFilePath)
        {
            if (string.IsNullOrWhiteSpace(dbFilePath) || !File.Exists(dbFilePath))
            {
                return 0;
            }

            try
            {
                var builder = new SQLiteConnectionStringBuilder
                {
                    DataSource = dbFilePath,
                    ReadOnly = true,
                    Pooling = false,
                    BusyTimeout = 3000
                };
                using (var conn = new SQLiteConnection(builder.ConnectionString))
                {
                    conn.Open();
                    return ReadUserVersion(conn);
                }
            }
            catch
            {
                return 0;
            }
        }

        public static void Migrate(string dbFilePath)
        {
            if (string.IsNullOrWhiteSpace(dbFilePath))
            {
                throw new ArgumentException("Database file path cannot be empty.", nameof(dbFilePath));
            }

            lock (_migrateLock)
            {
                string dir = Path.GetDirectoryName(dbFilePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                bool hasExistingFile = File.Exists(dbFilePath) && new FileInfo(dbFilePath).Length > 0;

                using (var conn = new SQLiteConnection(BuildConnectionString(dbFilePath)))
                {
                    conn.Open();
                    ExecuteNonQuery(conn, "PRAGMA journal_mode=WAL;");
                    ExecuteNonQuery(conn, "PRAGMA synchronous=NORMAL;");
                    ExecuteNonQuery(conn, "PRAGMA busy_timeout=5000;");

                    int currentVersion = ReadUserVersion(conn);
                    if (currentVersion >= LatestVersion)
                    {
                        EnsureRuntimeObjects(conn);
                        return;
                    }

                    // 仅当确实要执行结构或数据升级且已有非空库时，留存一份可覆盖的 WAL-safe 迁移前快照
                    if (hasExistingFile)
                    {
                        string backupDir = Path.Combine(dir ?? FileHelper.GetRootDirectory(), "backup");
                        string snapshotPath = Path.Combine(backupDir, "data.migration.bak");
                        CreateOnlineBackup(conn, snapshotPath);
                    }

                    if (currentVersion < 1)
                    {
                        ApplyV1Baseline(conn);
                        currentVersion = 1;
                    }

                    if (currentVersion < 2)
                    {
                        ApplyV2CleanupAndIndexes(conn, Path.GetDirectoryName(dir ?? dbFilePath) ?? FileHelper.GetRootDirectory());
                        currentVersion = 2;
                    }

                    if (currentVersion < 3)
                    {
                        ApplyV3WebSiteDomainBinaryIndex(conn);
                        currentVersion = 3;
                    }

                    ExecuteNonQuery(conn, "PRAGMA optimize;");
                    SyncLegacyVersionFile(dbFilePath, currentVersion);
                }
            }
        }

        public static void CreateOnlineBackup(SQLiteConnection sourceConn, string destFilePath)
        {
            if (sourceConn == null) throw new ArgumentNullException(nameof(sourceConn));
            if (string.IsNullOrWhiteSpace(destFilePath)) throw new ArgumentException("Backup destination cannot be empty.", nameof(destFilePath));

            string destDir = Path.GetDirectoryName(destFilePath);
            if (!string.IsNullOrEmpty(destDir) && !Directory.Exists(destDir))
            {
                Directory.CreateDirectory(destDir);
            }

            string tempPath = destFilePath + ".tmp";
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }

            var destBuilder = new SQLiteConnectionStringBuilder
            {
                DataSource = tempPath,
                Pooling = false,
                BusyTimeout = 5000
            };

            using (var destConn = new SQLiteConnection(destBuilder.ConnectionString))
            {
                destConn.Open();
                sourceConn.BackupDatabase(destConn, "main", "main", -1, null, 0);
            }

            if (File.Exists(destFilePath))
            {
                File.Delete(destFilePath);
            }
            File.Move(tempPath, destFilePath);
        }

        private static void EnsureRuntimeObjects(SQLiteConnection conn)
        {
            ExecuteNonQuery(conn, "CREATE TABLE IF NOT EXISTS \"_SchemaMigrations\" ([Version] INTEGER PRIMARY KEY, [Name] TEXT NOT NULL, [AppliedAt] TEXT NOT NULL);");
        }

        private static void ApplyV1Baseline(SQLiteConnection conn)
        {
            using (var tx = conn.BeginTransaction())
            {
                try
                {
                    ExecuteNonQuery(conn, tx, "CREATE TABLE IF NOT EXISTS \"_SchemaMigrations\" ([Version] INTEGER PRIMARY KEY, [Name] TEXT NOT NULL, [AppliedAt] TEXT NOT NULL);");

                    ExecuteNonQuery(conn, tx, "CREATE TABLE IF NOT EXISTS \"AppModels\" ([ID] INTEGER PRIMARY KEY,[Name] nvarchar NULL DEFAULT '',[Alias] nvarchar NULL DEFAULT '',[Description] nvarchar NULL DEFAULT '',[File] nvarchar NULL DEFAULT '',[CategoryID] int NULL DEFAULT 0,[IconFile] nvarchar NULL DEFAULT '',[TotalTime] int NULL DEFAULT 0);");
                    ExecuteNonQuery(conn, tx, "CREATE TABLE IF NOT EXISTS \"CategoryModels\" ([ID] INTEGER PRIMARY KEY,[Name] nvarchar NULL DEFAULT '',[IconFile] nvarchar NULL DEFAULT '',[Color] nvarchar NULL DEFAULT '',[IsDirectoryMath] INTEGER DEFAULT 0,[Directories] nvarchar NULL DEFAULT '');");
                    ExecuteNonQuery(conn, tx, "CREATE TABLE IF NOT EXISTS \"DailyLogModels\" ([ID] INTEGER PRIMARY KEY,[Date] datetime NULL DEFAULT '',[Time] int NULL DEFAULT 0,[AppModelID] int NULL DEFAULT 0);");
                    ExecuteNonQuery(conn, tx, "CREATE TABLE IF NOT EXISTS \"HoursLogModels\" ([ID] INTEGER PRIMARY KEY,[DataTime] datetime NULL DEFAULT '',[Time] int NULL DEFAULT 0,[AppModelID] int NULL DEFAULT 0);");
                    ExecuteNonQuery(conn, tx, "CREATE TABLE IF NOT EXISTS \"WebSiteModels\" ([ID] INTEGER PRIMARY KEY,[Title] nvarchar NULL DEFAULT '',[Domain] nvarchar NULL DEFAULT '',[Alias] nvarchar NULL DEFAULT '',[CategoryID] int NULL DEFAULT 0,[IconFile] nvarchar NULL DEFAULT '',[Duration] int NULL DEFAULT 0);");
                    ExecuteNonQuery(conn, tx, "CREATE TABLE IF NOT EXISTS \"WebSiteCategoryModels\" ([ID] INTEGER PRIMARY KEY,[Name] nvarchar NULL DEFAULT '',[IconFile] nvarchar NULL DEFAULT '',[Color] nvarchar NULL DEFAULT '');");
                    ExecuteNonQuery(conn, tx, "CREATE TABLE IF NOT EXISTS \"WebUrlModels\" ([ID] INTEGER PRIMARY KEY,[Title] nvarchar NULL DEFAULT '',[Url] nvarchar NULL DEFAULT '',[IconFile] nvarchar NULL DEFAULT '');");
                    ExecuteNonQuery(conn, tx, "CREATE TABLE IF NOT EXISTS \"WebBrowseLogModels\" ([ID] INTEGER PRIMARY KEY,[UrlId] int NULL DEFAULT 0,[LogTime] datetime NULL DEFAULT '',[Duration] int NULL DEFAULT 0,[SiteId] int NULL DEFAULT 0);");
                    ExecuteNonQuery(conn, tx, "CREATE TABLE IF NOT EXISTS \"FocusSessionModels\" ([ID] INTEGER PRIMARY KEY,[AppModelID] int NULL DEFAULT 0,[PrevAppModelID] int NULL DEFAULT 0,[StartTime] datetime NULL DEFAULT '',[EndTime] datetime NULL DEFAULT '',[Duration] int NULL DEFAULT 0,[EndReason] int NULL DEFAULT 0);");
                    ExecuteNonQuery(conn, tx, "CREATE TABLE IF NOT EXISTS \"WebFocusSessionModels\" ([ID] INTEGER PRIMARY KEY,[SiteId] int NULL DEFAULT 0,[PrevSiteId] int NULL DEFAULT 0,[StartTime] datetime NULL DEFAULT '',[EndTime] datetime NULL DEFAULT '',[Duration] int NULL DEFAULT 0);");

                    // 兼容早期 Tai 1.3-1.5 数据库可能缺少的列
                    EnsureColumnExists(conn, tx, "AppModels", "Alias", "nvarchar NULL DEFAULT ''");
                    EnsureColumnExists(conn, tx, "WebSiteModels", "Alias", "nvarchar NULL DEFAULT ''");
                    EnsureColumnExists(conn, tx, "CategoryModels", "IsDirectoryMath", "INTEGER DEFAULT 0");
                    EnsureColumnExists(conn, tx, "CategoryModels", "Directories", "nvarchar NULL DEFAULT ''");

                    RecordMigration(conn, tx, 1, "baseline_schema_and_legacy_columns");
                    ExecuteNonQuery(conn, tx, "PRAGMA user_version = 1;");
                    tx.Commit();
                }
                catch
                {
                    tx.Rollback();
                    throw;
                }
            }
        }

        private static void ApplyV2CleanupAndIndexes(SQLiteConnection conn, string rootDir)
        {
            using (var tx = conn.BeginTransaction())
            {
                try
                {
                    // 1. 实体表去重（保证后续唯一索引不失败）
                    DeduplicateApps(conn, tx);
                    DeduplicateWebSites(conn, tx);
                    DeduplicateWebUrls(conn, tx);

                    // 2. 日志表清理与重复聚合
                    ExecuteNonQuery(conn, tx, "DELETE FROM DailyLogModels WHERE Time <= 0 OR Date IS NULL OR Date = '' OR AppModelID IS NULL OR AppModelID <= 0;");
                    ExecuteNonQuery(conn, tx, @"
                        UPDATE DailyLogModels
                        SET Time = MIN(86400, (
                            SELECT SUM(d2.Time) FROM DailyLogModels d2
                            WHERE d2.Date = DailyLogModels.Date AND d2.AppModelID = DailyLogModels.AppModelID
                        ))
                        WHERE ID IN (
                            SELECT MIN(ID) FROM DailyLogModels GROUP BY Date, AppModelID HAVING COUNT(*) > 1
                        );");
                    ExecuteNonQuery(conn, tx, @"
                        DELETE FROM DailyLogModels
                        WHERE ID NOT IN (
                            SELECT MIN(ID) FROM DailyLogModels GROUP BY Date, AppModelID
                        );");

                    ExecuteNonQuery(conn, tx, "DELETE FROM HoursLogModels WHERE Time <= 0 OR DataTime IS NULL OR DataTime = '' OR AppModelID IS NULL OR AppModelID <= 0;");
                    ExecuteNonQuery(conn, tx, @"
                        UPDATE HoursLogModels
                        SET Time = MIN(3600, (
                            SELECT SUM(h2.Time) FROM HoursLogModels h2
                            WHERE h2.DataTime = HoursLogModels.DataTime AND h2.AppModelID = HoursLogModels.AppModelID
                        ))
                        WHERE ID IN (
                            SELECT MIN(ID) FROM HoursLogModels GROUP BY DataTime, AppModelID HAVING COUNT(*) > 1
                        );");
                    ExecuteNonQuery(conn, tx, @"
                        DELETE FROM HoursLogModels
                        WHERE ID NOT IN (
                            SELECT MIN(ID) FROM HoursLogModels GROUP BY DataTime, AppModelID
                        );");

                    ExecuteNonQuery(conn, tx, "DELETE FROM WebBrowseLogModels WHERE Duration <= 0 OR LogTime IS NULL OR LogTime = '' OR UrlId IS NULL OR UrlId <= 0;");
                    ExecuteNonQuery(conn, tx, @"
                        UPDATE WebBrowseLogModels
                        SET Duration = MIN(3600, (
                            SELECT SUM(w2.Duration) FROM WebBrowseLogModels w2
                            WHERE w2.LogTime = WebBrowseLogModels.LogTime AND w2.UrlId = WebBrowseLogModels.UrlId
                        ))
                        WHERE ID IN (
                            SELECT MIN(ID) FROM WebBrowseLogModels GROUP BY LogTime, UrlId HAVING COUNT(*) > 1
                        );");
                    ExecuteNonQuery(conn, tx, @"
                        DELETE FROM WebBrowseLogModels
                        WHERE ID NOT IN (
                            SELECT MIN(ID) FROM WebBrowseLogModels GROUP BY LogTime, UrlId
                        );");

                    // 清理无浏览日志引用的孤儿 URL
                    ExecuteNonQuery(conn, tx, @"
                        DELETE FROM WebUrlModels
                        WHERE NOT EXISTS (
                            SELECT 1 FROM WebBrowseLogModels b WHERE b.UrlId = WebUrlModels.ID
                        );");

                    // 3. 重新校准 AppModels.TotalTime 与 WebSiteModels.Duration 累计漂移
                    ExecuteNonQuery(conn, tx, @"
                        UPDATE AppModels
                        SET TotalTime = COALESCE((
                            SELECT SUM(d.Time) FROM DailyLogModels d WHERE d.AppModelID = AppModels.ID
                        ), 0);");
                    ExecuteNonQuery(conn, tx, @"
                        UPDATE WebSiteModels
                        SET Duration = COALESCE((
                            SELECT SUM(b.Duration) FROM WebBrowseLogModels b WHERE b.SiteId = WebSiteModels.ID
                        ), 0);");

                    // 4. 清理失效或绝对路径的网站图标引用，转为相对路径
                    NormalizeWebFaviconPaths(conn, tx, "WebSiteModels", rootDir);
                    NormalizeWebFaviconPaths(conn, tx, "WebUrlModels", rootDir);

                    // 5. 替换并补齐高频查询索引
                    ExecuteNonQuery(conn, tx, "DROP INDEX IF EXISTS idx_dailylog_date_app;");
                    ExecuteNonQuery(conn, tx, "DROP INDEX IF EXISTS idx_hourslog_time_app;");
                    ExecuteNonQuery(conn, tx, "DROP INDEX IF EXISTS idx_webbrowselog_time_url;");

                    string[] indexSqlList = new string[]
                    {
                        "CREATE UNIQUE INDEX IF NOT EXISTS ux_app_name ON AppModels(Name);",
                        "CREATE UNIQUE INDEX IF NOT EXISTS ux_website_domain ON WebSiteModels(Domain);",
                        "CREATE UNIQUE INDEX IF NOT EXISTS ux_weburl_url ON WebUrlModels(Url);",
                        "CREATE UNIQUE INDEX IF NOT EXISTS ux_dailylog_date_app ON DailyLogModels(Date, AppModelID);",
                        "CREATE INDEX IF NOT EXISTS idx_dailylog_app_date ON DailyLogModels(AppModelID, Date);",
                        "CREATE UNIQUE INDEX IF NOT EXISTS ux_hourslog_time_app ON HoursLogModels(DataTime, AppModelID);",
                        "CREATE INDEX IF NOT EXISTS idx_hourslog_app_time ON HoursLogModels(AppModelID, DataTime);",
                        "CREATE UNIQUE INDEX IF NOT EXISTS ux_webbrowselog_time_url ON WebBrowseLogModels(LogTime, UrlId);",
                        "CREATE INDEX IF NOT EXISTS idx_webbrowselog_time_site ON WebBrowseLogModels(LogTime, SiteId);",
                        "CREATE INDEX IF NOT EXISTS idx_webbrowselog_site_time ON WebBrowseLogModels(SiteId, LogTime);",
                        "CREATE INDEX IF NOT EXISTS idx_webbrowselog_url ON WebBrowseLogModels(UrlId);",
                        "CREATE INDEX IF NOT EXISTS idx_focussession_time_app ON FocusSessionModels(StartTime, AppModelID);",
                        "CREATE INDEX IF NOT EXISTS idx_focussession_end_start ON FocusSessionModels(EndTime, StartTime);",
                        "CREATE INDEX IF NOT EXISTS idx_focussession_app_time ON FocusSessionModels(AppModelID, StartTime);",
                        "CREATE INDEX IF NOT EXISTS idx_webfocussession_time_site ON WebFocusSessionModels(StartTime, SiteId);",
                        "CREATE INDEX IF NOT EXISTS idx_webfocussession_end_start ON WebFocusSessionModels(EndTime, StartTime);",
                        "CREATE INDEX IF NOT EXISTS idx_webfocussession_site_time ON WebFocusSessionModels(SiteId, StartTime);"
                    };

                    foreach (string sql in indexSqlList)
                    {
                        ExecuteNonQuery(conn, tx, sql);
                    }

                    RecordMigration(conn, tx, 2, "integrity_cleanup_relative_favicons_and_indexes");
                    ExecuteNonQuery(conn, tx, "PRAGMA user_version = 2;");
                    tx.Commit();
                }
                catch
                {
                    tx.Rollback();
                    throw;
                }
            }

            // 事务提交后清理本地 WebFavicons 中的 0 字节损坏文件
            CleanZeroByteFavicons(rootDir);
        }

        private static void ApplyV3WebSiteDomainBinaryIndex(SQLiteConnection conn)
        {
            using (var tx = conn.BeginTransaction())
            {
                try
                {
                    ExecuteNonQuery(conn, tx, "DROP INDEX IF EXISTS ux_website_domain;");
                    ExecuteNonQuery(conn, tx, "CREATE UNIQUE INDEX IF NOT EXISTS ux_website_domain ON WebSiteModels(Domain);");
                    RecordMigration(conn, tx, 3, "website_domain_binary_unique_index");
                    ExecuteNonQuery(conn, tx, "PRAGMA user_version = 3;");
                    tx.Commit();
                }
                catch
                {
                    tx.Rollback();
                    throw;
                }
            }
        }

        private static void DeduplicateApps(SQLiteConnection conn, SQLiteTransaction tx)
        {
            var groups = new List<Tuple<string, int>>();
            using (var cmd = new SQLiteCommand("SELECT Name, MIN(ID) FROM AppModels GROUP BY Name HAVING COUNT(*) > 1;", conn, tx))
            using (var rd = cmd.ExecuteReader())
            {
                while (rd.Read())
                {
                    string name = rd.IsDBNull(0) ? string.Empty : rd.GetString(0);
                    int keepId = rd.GetInt32(1);
                    groups.Add(Tuple.Create(name, keepId));
                }
            }

            foreach (var g in groups)
            {
                var dupIds = new List<int>();
                using (var cmd = new SQLiteCommand("SELECT ID FROM AppModels WHERE COALESCE(Name, '') = @name AND ID <> @keepId;", conn, tx))
                {
                    cmd.Parameters.AddWithValue("@name", g.Item1);
                    cmd.Parameters.AddWithValue("@keepId", g.Item2);
                    using (var rd = cmd.ExecuteReader())
                    {
                        while (rd.Read())
                        {
                            dupIds.Add(rd.GetInt32(0));
                        }
                    }
                }

                foreach (int oldId in dupIds)
                {
                    ExecuteParam(conn, tx, "UPDATE DailyLogModels SET AppModelID = @keepId WHERE AppModelID = @oldId;", g.Item2, oldId);
                    ExecuteParam(conn, tx, "UPDATE HoursLogModels SET AppModelID = @keepId WHERE AppModelID = @oldId;", g.Item2, oldId);
                    ExecuteParam(conn, tx, "UPDATE FocusSessionModels SET AppModelID = @keepId WHERE AppModelID = @oldId;", g.Item2, oldId);
                    ExecuteParam(conn, tx, "UPDATE FocusSessionModels SET PrevAppModelID = @keepId WHERE PrevAppModelID = @oldId;", g.Item2, oldId);
                    ExecuteParam(conn, tx, "DELETE FROM AppModels WHERE ID = @oldId;", 0, oldId);
                }
            }
        }

        private static void DeduplicateWebSites(SQLiteConnection conn, SQLiteTransaction tx)
        {
            ExecuteNonQuery(conn, tx, "UPDATE WebSiteModels SET Domain = LOWER(TRIM(COALESCE(Domain, '')));");

            var groups = new List<Tuple<string, int>>();
            using (var cmd = new SQLiteCommand("SELECT LOWER(Domain), MIN(ID) FROM WebSiteModels GROUP BY LOWER(Domain) HAVING COUNT(*) > 1;", conn, tx))
            using (var rd = cmd.ExecuteReader())
            {
                while (rd.Read())
                {
                    string domain = rd.IsDBNull(0) ? string.Empty : rd.GetString(0);
                    int keepId = rd.GetInt32(1);
                    groups.Add(Tuple.Create(domain, keepId));
                }
            }

            foreach (var g in groups)
            {
                var dupIds = new List<int>();
                using (var cmd = new SQLiteCommand("SELECT ID FROM WebSiteModels WHERE LOWER(COALESCE(Domain, '')) = @domain AND ID <> @keepId;", conn, tx))
                {
                    cmd.Parameters.AddWithValue("@domain", g.Item1);
                    cmd.Parameters.AddWithValue("@keepId", g.Item2);
                    using (var rd = cmd.ExecuteReader())
                    {
                        while (rd.Read())
                        {
                            dupIds.Add(rd.GetInt32(0));
                        }
                    }
                }

                foreach (int oldId in dupIds)
                {
                    ExecuteParam(conn, tx, "UPDATE WebBrowseLogModels SET SiteId = @keepId WHERE SiteId = @oldId;", g.Item2, oldId);
                    ExecuteParam(conn, tx, "UPDATE WebFocusSessionModels SET SiteId = @keepId WHERE SiteId = @oldId;", g.Item2, oldId);
                    ExecuteParam(conn, tx, "UPDATE WebFocusSessionModels SET PrevSiteId = @keepId WHERE PrevSiteId = @oldId;", g.Item2, oldId);
                    ExecuteParam(conn, tx, "DELETE FROM WebSiteModels WHERE ID = @oldId;", 0, oldId);
                }
            }
        }

        private static void DeduplicateWebUrls(SQLiteConnection conn, SQLiteTransaction tx)
        {
            var groups = new List<Tuple<string, int>>();
            using (var cmd = new SQLiteCommand("SELECT Url, MIN(ID) FROM WebUrlModels GROUP BY Url HAVING COUNT(*) > 1;", conn, tx))
            using (var rd = cmd.ExecuteReader())
            {
                while (rd.Read())
                {
                    string url = rd.IsDBNull(0) ? string.Empty : rd.GetString(0);
                    int keepId = rd.GetInt32(1);
                    groups.Add(Tuple.Create(url, keepId));
                }
            }

            foreach (var g in groups)
            {
                var dupIds = new List<int>();
                using (var cmd = new SQLiteCommand("SELECT ID FROM WebUrlModels WHERE COALESCE(Url, '') = @url AND ID <> @keepId;", conn, tx))
                {
                    cmd.Parameters.AddWithValue("@url", g.Item1);
                    cmd.Parameters.AddWithValue("@keepId", g.Item2);
                    using (var rd = cmd.ExecuteReader())
                    {
                        while (rd.Read())
                        {
                            dupIds.Add(rd.GetInt32(0));
                        }
                    }
                }

                foreach (int oldId in dupIds)
                {
                    ExecuteParam(conn, tx, "UPDATE WebBrowseLogModels SET UrlId = @keepId WHERE UrlId = @oldId;", g.Item2, oldId);
                    ExecuteParam(conn, tx, "DELETE FROM WebUrlModels WHERE ID = @oldId;", 0, oldId);
                }
            }
        }

        private static void NormalizeWebFaviconPaths(SQLiteConnection conn, SQLiteTransaction tx, string tableName, string rootDir)
        {
            var updates = new List<Tuple<int, string>>();
            string favDir = Path.Combine(rootDir, "WebFavicons");

            using (var cmd = new SQLiteCommand($"SELECT ID, IconFile FROM {tableName} WHERE IconFile IS NOT NULL AND IconFile <> '';", conn, tx))
            using (var rd = cmd.ExecuteReader())
            {
                while (rd.Read())
                {
                    int id = rd.GetInt32(0);
                    string iconFile = rd.IsDBNull(1) ? string.Empty : rd.GetString(1);
                    if (string.IsNullOrWhiteSpace(iconFile))
                    {
                        continue;
                    }

                    string fileName = Path.GetFileName(iconFile);
                    string normalizedRel = string.IsNullOrEmpty(fileName) ? string.Empty : Path.Combine("WebFavicons", fileName);
                    string localCandidate = string.IsNullOrEmpty(fileName) ? string.Empty : Path.Combine(favDir, fileName);

                    bool localValid = !string.IsNullOrEmpty(localCandidate) && File.Exists(localCandidate) && new FileInfo(localCandidate).Length >= 16;
                    string nextValue = localValid ? normalizedRel : string.Empty;
                    if (!string.Equals(iconFile, nextValue, StringComparison.Ordinal))
                    {
                        updates.Add(Tuple.Create(id, nextValue));
                    }
                }
            }

            if (updates.Count == 0)
            {
                return;
            }

            using (var cmd = new SQLiteCommand($"UPDATE {tableName} SET IconFile = @icon WHERE ID = @id;", conn, tx))
            {
                var pIcon = cmd.Parameters.Add("@icon", System.Data.DbType.String);
                var pId = cmd.Parameters.Add("@id", System.Data.DbType.Int32);
                foreach (var item in updates)
                {
                    pId.Value = item.Item1;
                    pIcon.Value = item.Item2;
                    cmd.ExecuteNonQuery();
                }
            }
        }

        private static void CleanZeroByteFavicons(string rootDir)
        {
            try
            {
                string favDir = Path.Combine(rootDir, "WebFavicons");
                if (!Directory.Exists(favDir))
                {
                    return;
                }

                foreach (string file in Directory.EnumerateFiles(favDir))
                {
                    try
                    {
                        var info = new FileInfo(file);
                        if (info.Length == 0 || info.Name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
                        {
                            info.Delete();
                        }
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }
        }

        private static void EnsureColumnExists(SQLiteConnection conn, SQLiteTransaction tx, string tableName, string columnName, string columnDef)
        {
            bool exists = false;
            using (var cmd = new SQLiteCommand($"PRAGMA table_info([{tableName}]);", conn, tx))
            using (var rd = cmd.ExecuteReader())
            {
                while (rd.Read())
                {
                    string existing = rd["name"]?.ToString();
                    if (string.Equals(existing, columnName, StringComparison.OrdinalIgnoreCase))
                    {
                        exists = true;
                        break;
                    }
                }
            }

            if (!exists)
            {
                ExecuteNonQuery(conn, tx, $"ALTER TABLE [{tableName}] ADD COLUMN [{columnName}] {columnDef};");
            }
        }

        private static void RecordMigration(SQLiteConnection conn, SQLiteTransaction tx, int version, string name)
        {
            using (var cmd = new SQLiteCommand("INSERT OR REPLACE INTO _SchemaMigrations (Version, Name, AppliedAt) VALUES (@v, @n, @t);", conn, tx))
            {
                cmd.Parameters.AddWithValue("@v", version);
                cmd.Parameters.AddWithValue("@n", name);
                cmd.Parameters.AddWithValue("@t", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                cmd.ExecuteNonQuery();
            }
        }

        private static void ExecuteParam(SQLiteConnection conn, SQLiteTransaction tx, string sql, int keepId, int oldId)
        {
            using (var cmd = new SQLiteCommand(sql, conn, tx))
            {
                if (sql.Contains("@keepId"))
                {
                    cmd.Parameters.AddWithValue("@keepId", keepId);
                }
                if (sql.Contains("@oldId"))
                {
                    cmd.Parameters.AddWithValue("@oldId", oldId);
                }
                cmd.ExecuteNonQuery();
            }
        }

        private static int ReadUserVersion(SQLiteConnection conn)
        {
            using (var cmd = new SQLiteCommand("PRAGMA user_version;", conn))
            {
                object val = cmd.ExecuteScalar();
                return val != null && int.TryParse(val.ToString(), out int ver) ? ver : 0;
            }
        }

        private static void ExecuteNonQuery(SQLiteConnection conn, string sql)
        {
            using (var cmd = new SQLiteCommand(sql, conn))
            {
                cmd.ExecuteNonQuery();
            }
        }

        private static void ExecuteNonQuery(SQLiteConnection conn, SQLiteTransaction tx, string sql)
        {
            using (var cmd = new SQLiteCommand(sql, conn, tx))
            {
                cmd.ExecuteNonQuery();
            }
        }

        private static void SyncLegacyVersionFile(string dbFilePath, int version)
        {
            try
            {
                File.WriteAllText($"{dbFilePath}.version", $"schema-v{version}");
            }
            catch
            {
            }
        }
    }
}
