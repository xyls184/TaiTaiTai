using Core.Librarys;
using Core.Librarys.SQLite;
using Core.Models.Data;
using Core.Servicers.Interfaces;
using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.IO;
using System.Linq;
using System.Threading;

namespace Core.Servicers.Instances
{
    public class Database : IDatabase
    {
        private readonly SemaphoreSlim _writeSemaphore = new SemaphoreSlim(1, 1);
        private readonly TimeSpan _writeTimeout = TimeSpan.FromSeconds(30);
        private int _writerOwnerThreadId = -1;

        private bool TryAcquireWriteLock(TimeSpan timeout, bool throwOnReentrancy = true)
        {
            int currentTid = Environment.CurrentManagedThreadId;
            if (Volatile.Read(ref _writerOwnerThreadId) == currentTid)
            {
                Logger.Error($"Re-entrant database write lock acquisition blocked on thread {currentTid}.");
                if (throwOnReentrancy)
                {
                    throw new InvalidOperationException("Re-entrant database writer acquisition detected on the same thread.");
                }
                return false;
            }

            if (!_writeSemaphore.Wait(timeout))
            {
                return false;
            }

            Volatile.Write(ref _writerOwnerThreadId, currentTid);
            return true;
        }

        private void ReleaseWriteLock()
        {
            Volatile.Write(ref _writerOwnerThreadId, -1);
            _writeSemaphore.Release();
        }

        public TaiDbContext GetReaderContext()
        {
            var ctx = new TaiDbContext();
            ctx.Configuration.AutoDetectChangesEnabled = false;
            return ctx;
        }

        public void CloseReader()
        {
        }

        public TaiDbContext GetWriterContext()
        {
            if (!TryAcquireWriteLock(_writeTimeout))
            {
                throw new TimeoutException("Acquire database writer lock timed out.");
            }

            int released = 0;
            Action release = () =>
            {
                if (Interlocked.Exchange(ref released, 1) == 0)
                {
                    ReleaseWriteLock();
                }
            };

            try
            {
                return new TaiDbContext(release);
            }
            catch
            {
                release();
                throw;
            }
        }

        public void CloseWriter()
        {
            // 写锁生命周期由 TaiDbContext.Dispose() 唯一管理，避免并发覆盖释放他人持有的锁
        }

        public int GetSchemaVersion()
        {
            return DatabaseMigrator.GetCurrentVersion(TaiDbContext.DbFilePath);
        }

        public long GetDatabaseFileSize()
        {
            long total = 0;
            string dbPath = TaiDbContext.DbFilePath;
            if (File.Exists(dbPath))
            {
                total += new FileInfo(dbPath).Length;
            }
            string walPath = dbPath + "-wal";
            if (File.Exists(walPath))
            {
                total += new FileInfo(walPath).Length;
            }
            return total;
        }

        public string BackupDatabase(string targetFilePath = null, int maxAutoBackups = 5)
        {
            if (!TryAcquireWriteLock(_writeTimeout))
            {
                throw new TimeoutException("Acquire database backup lock timed out.");
            }

            try
            {
                string dbPath = TaiDbContext.DbFilePath;
                if (!File.Exists(dbPath))
                {
                    throw new FileNotFoundException("Database file not found.", dbPath);
                }

                bool isAuto = string.IsNullOrWhiteSpace(targetFilePath);
                string backupDir = Path.Combine(Path.GetDirectoryName(dbPath) ?? string.Empty, "backup");
                string destPath = isAuto
                    ? Path.Combine(backupDir, $"auto_backup_{DateTime.Now:yyyyMMdd_HHmmss}.db")
                    : targetFilePath;

                using (var conn = new SQLiteConnection(DatabaseMigrator.BuildConnectionString(dbPath)))
                {
                    conn.Open();
                    DatabaseMigrator.CreateOnlineBackup(conn, destPath);
                }

                if (isAuto && maxAutoBackups > 0 && Directory.Exists(backupDir))
                {
                    TrimOldAutoBackups(backupDir, maxAutoBackups);
                }

                return destPath;
            }
            finally
            {
                ReleaseWriteLock();
            }
        }

        public DatabaseMaintenanceResult Maintain(bool vacuum = true)
        {
            var result = new DatabaseMaintenanceResult
            {
                SizeBeforeBytes = GetDatabaseFileSize(),
                SchemaVersion = GetSchemaVersion()
            };

            if (!TryAcquireWriteLock(_writeTimeout))
            {
                result.Success = false;
                result.ErrorMessage = L10n.T("获取数据库维护锁超时", "Timed out acquiring database maintenance lock");
                return result;
            }

            try
            {
                string dbPath = TaiDbContext.DbFilePath;
                if (!File.Exists(dbPath))
                {
                    result.Success = false;
                    result.ErrorMessage = L10n.T("数据库文件不存在", "Database file does not exist");
                    return result;
                }

                using (var conn = new SQLiteConnection(DatabaseMigrator.BuildConnectionString(dbPath)))
                {
                    conn.Open();
                    var messages = new List<string>();
                    using (var cmd = new SQLiteCommand("PRAGMA integrity_check;", conn))
                    using (var rd = cmd.ExecuteReader())
                    {
                        while (rd.Read())
                        {
                            string line = rd[0]?.ToString();
                            if (!string.IsNullOrWhiteSpace(line))
                            {
                                messages.Add(line);
                            }
                        }
                    }

                    result.IntegrityMessage = messages.Count > 0 ? string.Join("; ", messages) : "ok";
                    result.IntegrityOk = messages.Count == 1 && string.Equals(messages[0], "ok", StringComparison.OrdinalIgnoreCase);

                    using (var cmd = new SQLiteCommand("PRAGMA wal_checkpoint(TRUNCATE);", conn))
                    {
                        cmd.ExecuteNonQuery();
                    }
                }

                if (vacuum && result.IntegrityOk)
                {
                    SQLiteConnection.ClearAllPools();
                    var nonPooled = new SQLiteConnectionStringBuilder
                    {
                        DataSource = dbPath,
                        Pooling = false,
                        JournalMode = SQLiteJournalModeEnum.Wal,
                        SyncMode = SynchronizationModes.Normal,
                        BusyTimeout = 10000
                    };
                    using (var conn = new SQLiteConnection(nonPooled.ConnectionString))
                    {
                        conn.Open();
                        using (var cmd = new SQLiteCommand("VACUUM; PRAGMA wal_checkpoint(TRUNCATE); PRAGMA optimize;", conn))
                        {
                            cmd.ExecuteNonQuery();
                        }
                    }
                }
                else
                {
                    using (var conn = new SQLiteConnection(DatabaseMigrator.BuildConnectionString(dbPath)))
                    {
                        conn.Open();
                        using (var cmd = new SQLiteCommand("PRAGMA optimize;", conn))
                        {
                            cmd.ExecuteNonQuery();
                        }
                    }
                }

                result.SizeAfterBytes = GetDatabaseFileSize();
                result.SchemaVersion = GetSchemaVersion();
                result.Success = result.IntegrityOk;
                if (!result.IntegrityOk)
                {
                    result.ErrorMessage = result.IntegrityMessage;
                }
                return result;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = ex.Message;
                return result;
            }
            finally
            {
                ReleaseWriteLock();
            }
        }

        public void CheckpointAndOptimize()
        {
            if (!TryAcquireWriteLock(TimeSpan.FromSeconds(2), throwOnReentrancy: false))
            {
                return;
            }

            try
            {
                string dbPath = TaiDbContext.DbFilePath;
                if (!File.Exists(dbPath))
                {
                    return;
                }

                using (var conn = new SQLiteConnection(DatabaseMigrator.BuildConnectionString(dbPath)))
                {
                    conn.Open();
                    using (var cmd = new SQLiteCommand("PRAGMA wal_checkpoint(TRUNCATE); PRAGMA optimize;", conn))
                    {
                        cmd.ExecuteNonQuery();
                    }
                }
            }
            catch
            {
            }
            finally
            {
                ReleaseWriteLock();
            }
        }

        public LegacyImportResult ImportReplaceDatabase(string sourceDbPath)
        {
            var result = new LegacyImportResult
            {
                SourceDbPath = sourceDbPath
            };

            if (string.IsNullOrWhiteSpace(sourceDbPath))
            {
                result.ErrorMessage = L10n.T("未指定旧版数据库路径", "Legacy database path was not specified");
                return result;
            }

            string normalizedSource;
            string targetDbPath;
            try
            {
                normalizedSource = Path.GetFullPath(sourceDbPath);
                targetDbPath = Path.GetFullPath(TaiDbContext.DbFilePath);
            }
            catch (Exception ex)
            {
                result.ErrorMessage = L10n.Format("路径无效：{0}", "Invalid path: {0}", ex.Message);
                return result;
            }

            if (string.Equals(normalizedSource, targetDbPath, StringComparison.OrdinalIgnoreCase))
            {
                result.ErrorMessage = L10n.T("不能导入当前正在使用的数据库", "Cannot import the currently active database");
                return result;
            }

            if (!LegacyTaiImporter.ValidateTaiDatabase(normalizedSource, out string validationError))
            {
                result.ErrorMessage = validationError;
                return result;
            }

            if (!TryAcquireWriteLock(_writeTimeout))
            {
                result.ErrorMessage = L10n.T("获取数据库写入锁超时，请稍后重试", "Timed out acquiring database write lock; please try again");
                return result;
            }

            string dataDir = Path.GetDirectoryName(targetDbPath) ?? string.Empty;
            string backupDir = Path.Combine(dataDir, "backup");
            string beforeImportBak = Path.Combine(backupDir, "data.before_import.bak");
            string stagingPath = targetDbPath + ".import.tmp";
            bool hasBeforeSnapshot = false;

            try
            {
                if (!string.IsNullOrEmpty(dataDir) && !Directory.Exists(dataDir))
                {
                    Directory.CreateDirectory(dataDir);
                }
                if (!Directory.Exists(backupDir))
                {
                    Directory.CreateDirectory(backupDir);
                }

                // 1. 导入前为当前库留存一份可覆盖的 WAL-safe 快照
                if (File.Exists(targetDbPath) && new FileInfo(targetDbPath).Length > 0)
                {
                    using (var currConn = new SQLiteConnection(DatabaseMigrator.BuildConnectionString(targetDbPath)))
                    {
                        currConn.Open();
                        DatabaseMigrator.CreateOnlineBackup(currConn, beforeImportBak);
                        hasBeforeSnapshot = File.Exists(beforeImportBak);
                    }
                }

                // 2. 用 SQLite 在线备份 API 安全读取旧库（兼容旧库 WAL）写入临时 staging 文件
                CopySourceWithOnlineBackup(normalizedSource, stagingPath);

                // 3. 释放所有池化连接并清除旧的 WAL/SHM sidecar 后原子替换目标库
                SQLiteConnection.ClearAllPools();
                GC.Collect();
                GC.WaitForPendingFinalizers();
                SQLiteConnection.ClearAllPools();

                TryDeleteFile(targetDbPath + "-wal");
                TryDeleteFile(targetDbPath + "-shm");
                if (File.Exists(targetDbPath))
                {
                    File.Delete(targetDbPath);
                }
                File.Move(stagingPath, targetDbPath);

                // 4. 升级数据结构并执行清洗/建索引（v1 -> LatestVersion）
                DatabaseMigrator.Migrate(targetDbPath);

                // 5. 仅补缺拷贝旧软件 AppIcons（不覆盖现有图标）
                int copiedIcons = LegacyTaiImporter.CopyMissingAppIcons(normalizedSource);

                result.Success = true;
                result.SchemaVersion = DatabaseMigrator.GetCurrentVersion(targetDbPath);
                result.CopiedIconCount = copiedIcons;
                return result;
            }
            catch (Exception ex)
            {
                TryDeleteFile(stagingPath);
                if (hasBeforeSnapshot && File.Exists(beforeImportBak))
                {
                    try
                    {
                        SQLiteConnection.ClearAllPools();
                        TryDeleteFile(targetDbPath + "-wal");
                        TryDeleteFile(targetDbPath + "-shm");
                        if (File.Exists(targetDbPath))
                        {
                            File.Delete(targetDbPath);
                        }
                        File.Copy(beforeImportBak, targetDbPath, true);
                    }
                    catch
                    {
                    }
                }

                result.Success = false;
                result.ErrorMessage = ex.Message;
                return result;
            }
            finally
            {
                ReleaseWriteLock();
            }
        }

        private static void CopySourceWithOnlineBackup(string sourceDbPath, string destPath)
        {
            bool[] readOnlyModes = { false, true };
            Exception lastEx = null;

            foreach (bool isReadOnly in readOnlyModes)
            {
                try
                {
                    var builder = new SQLiteConnectionStringBuilder
                    {
                        DataSource = sourceDbPath,
                        ReadOnly = isReadOnly,
                        Pooling = false,
                        BusyTimeout = 5000
                    };
                    using (var srcConn = new SQLiteConnection(builder.ConnectionString))
                    {
                        srcConn.Open();
                        DatabaseMigrator.CreateOnlineBackup(srcConn, destPath);
                        return;
                    }
                }
                catch (Exception ex)
                {
                    lastEx = ex;
                }
            }

            throw lastEx ?? new InvalidOperationException("Failed to back up source database.");
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
            }
        }

        private static void TrimOldAutoBackups(string backupDir, int maxAutoBackups)
        {
            try
            {
                var files = Directory.EnumerateFiles(backupDir, "auto_backup_*.db")
                    .Select(p => new FileInfo(p))
                    .OrderByDescending(f => f.CreationTimeUtc)
                    .Skip(maxAutoBackups)
                    .ToList();
                foreach (var oldFile in files)
                {
                    try
                    {
                        oldFile.Delete();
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
    }
}
