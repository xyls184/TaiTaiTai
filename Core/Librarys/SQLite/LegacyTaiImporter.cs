using Core.Models.Config;
using Core.Models.Config.Link;
using Core.Models.Data;
using Microsoft.Win32;
using Microsoft.Win32.TaskScheduler;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace Core.Librarys.SQLite
{
    /// <summary>
    /// 自动探测、校验并导入原版/旧版 Tai 数据库、配置与图标（仅替换导入模式）
    /// </summary>
    public static class LegacyTaiImporter
    {
        private static readonly byte[] SqliteHeaderMagic = Encoding.ASCII.GetBytes("SQLite format 3\0");

        public static List<LegacyDbCandidate> DetectCandidates(string currentRootDir = null)
        {
            string currentRoot = NormalizeDirectoryPath(currentRootDir ?? FileHelper.GetRootDirectory());
            string currentDbPath = string.IsNullOrEmpty(currentRoot)
                ? string.Empty
                : NormalizeFilePath(Path.Combine(currentRoot, "Data", "data.db"));

            var candidates = new Dictionary<string, LegacyDbCandidate>(StringComparer.OrdinalIgnoreCase);

            void TryAddFromExeDir(string exeOrDirPath, string sourceTag)
            {
                if (string.IsNullOrWhiteSpace(exeOrDirPath)) return;
                try
                {
                    string dir = Directory.Exists(exeOrDirPath)
                        ? exeOrDirPath
                        : Path.GetDirectoryName(exeOrDirPath);
                    if (string.IsNullOrWhiteSpace(dir)) return;

                    string dbPath = Path.Combine(dir, "Data", "data.db");
                    TryAddDbFile(dbPath, sourceTag);
                }
                catch
                {
                }
            }

            void TryAddDbFile(string dbPath, string sourceTag)
            {
                if (string.IsNullOrWhiteSpace(dbPath)) return;

                string normalizedDb = NormalizeFilePath(dbPath);
                if (string.IsNullOrEmpty(normalizedDb) || !File.Exists(normalizedDb)) return;

                if (string.Equals(normalizedDb, currentDbPath, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                if (!string.IsNullOrEmpty(currentRoot)
                    && normalizedDb.StartsWith(currentRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                if (candidates.ContainsKey(normalizedDb))
                {
                    return;
                }

                if (!ValidateTaiDatabase(normalizedDb, out _))
                {
                    return;
                }

                var fileInfo = new FileInfo(normalizedDb);
                string dataDir = Path.GetDirectoryName(normalizedDb);
                string appRoot = dataDir != null ? Directory.GetParent(dataDir)?.FullName : null;

                bool hasConfig = !string.IsNullOrEmpty(dataDir) && File.Exists(Path.Combine(dataDir, "AppConfig.json"));
                bool hasIcons = !string.IsNullOrEmpty(appRoot)
                    && Directory.Exists(Path.Combine(appRoot, "AppIcons"))
                    && Directory.EnumerateFiles(Path.Combine(appRoot, "AppIcons")).Any();

                string sizeText = FormatFileSize(fileInfo.Length);
                string timeText = fileInfo.LastWriteTime.ToString("yyyy-MM-dd HH:mm");
                string assetTag = (hasConfig && hasIcons) ? L10n.T("含配置与图标", "Config & Icons")
                    : hasConfig ? L10n.T("含配置文件", "Config Only")
                    : hasIcons ? L10n.T("含应用图标", "Icons Only")
                    : L10n.T("仅数据库", "DB Only");

                candidates[normalizedDb] = new LegacyDbCandidate
                {
                    DbPath = normalizedDb,
                    SourceTag = sourceTag,
                    FileSizeBytes = fileInfo.Length,
                    FileSizeText = sizeText,
                    LastWriteTime = fileInfo.LastWriteTime,
                    LastWriteTimeText = timeText,
                    HasAppConfig = hasConfig,
                    HasAppIcons = hasIcons,
                    ExtraInfoText = $"{sizeText} · {timeText} · {assetTag}"
                };
            }

            // 1. 优先读取 Windows 计划任务 "Tai task"（及名称含 Tai 的任务）
            DetectFromTaskScheduler(TryAddFromExeDir);

            // 2. 扫描快捷方式与当前其他运行中的 Tai.exe 进程
            DetectFromRunningProcesses(TryAddFromExeDir);
            DetectFromShortcuts(TryAddFromExeDir);

            // 3. 扫描当前程序父目录下的同级兄弟目录 (..\*\Data\data.db)
            DetectFromSiblingDirectories(currentRoot, TryAddDbFile);

            // 4. 兜底检查常见安装/解压目录与注册表开机启动项
            DetectFromCommonDirectories(TryAddDbFile);
            DetectFromRegistryRun(TryAddFromExeDir);

            return candidates.Values
                .OrderByDescending(c => c.LastWriteTime)
                .ThenBy(c => c.DbPath, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static void DetectFromTaskScheduler(Action<string, string> addFromExeOrDir)
        {
            try
            {
                using (var taskService = new TaskService())
                {
                    var allTasks = taskService.RootFolder.AllTasks?.ToList() ?? new List<Task>();
                    var ordered = allTasks
                        .Where(t => string.Equals(t.Name, "Tai task", StringComparison.OrdinalIgnoreCase))
                        .Concat(allTasks.Where(t =>
                            !string.Equals(t.Name, "Tai task", StringComparison.OrdinalIgnoreCase)
                            && t.Name.IndexOf("tai", StringComparison.OrdinalIgnoreCase) >= 0));

                    foreach (var task in ordered)
                    {
                        try
                        {
                            if (task.Definition?.Actions == null) continue;
                            foreach (var action in task.Definition.Actions.OfType<ExecAction>())
                            {
                                if (!string.IsNullOrWhiteSpace(action.Path) && IsTaiExecutablePath(action.Path))
                                {
                                    addFromExeOrDir(action.Path, L10n.T("计划任务", "Task Scheduler"));
                                }
                                if (!string.IsNullOrWhiteSpace(action.WorkingDirectory))
                                {
                                    addFromExeOrDir(action.WorkingDirectory, L10n.T("计划任务", "Task Scheduler"));
                                }
                            }
                        }
                        catch
                        {
                        }
                    }
                }
            }
            catch
            {
            }
        }

        private static void DetectFromRunningProcesses(Action<string, string> addFromExeOrDir)
        {
            int currentPid = Process.GetCurrentProcess().Id;
            try
            {
                foreach (var proc in Process.GetProcessesByName("Tai"))
                {
                    try
                    {
                        if (proc.Id == currentPid) continue;
                        string exePath = proc.MainModule?.FileName;
                        if (!string.IsNullOrWhiteSpace(exePath) && IsTaiExecutablePath(exePath))
                        {
                            addFromExeOrDir(exePath, L10n.T("运行进程", "Running Process"));
                        }
                    }
                    catch
                    {
                    }
                    finally
                    {
                        proc.Dispose();
                    }
                }
            }
            catch
            {
            }
        }

        private static void DetectFromShortcuts(Action<string, string> addFromExeOrDir)
        {
            var lnkFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            string[] topFolders = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.Startup),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup)
            };

            foreach (string folder in topFolders)
            {
                if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) continue;
                try
                {
                    foreach (string file in Directory.EnumerateFiles(folder, "*.lnk", SearchOption.TopDirectoryOnly))
                    {
                        lnkFiles.Add(file);
                    }
                }
                catch
                {
                }
            }

            string[] startMenuFolders = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu)
            };

            foreach (string folder in startMenuFolders)
            {
                CollectMatchingShortcuts(folder, "*tai*.lnk", 0, 3, lnkFiles);
            }

            if (lnkFiles.Count == 0) return;

            object shellObj = null;
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return;
                shellObj = Activator.CreateInstance(shellType);
                dynamic shell = shellObj;

                foreach (string lnkPath in lnkFiles)
                {
                    object shortcutObj = null;
                    try
                    {
                        shortcutObj = shell.CreateShortcut(lnkPath);
                        dynamic shortcut = shortcutObj;
                        string targetPath = shortcut?.TargetPath as string;
                        string workingDir = shortcut?.WorkingDirectory as string;

                        if (!string.IsNullOrWhiteSpace(targetPath) && IsTaiExecutablePath(targetPath))
                        {
                            addFromExeOrDir(targetPath, L10n.T("快捷方式", "Shortcut"));
                            if (!string.IsNullOrWhiteSpace(workingDir))
                            {
                                addFromExeOrDir(workingDir, L10n.T("快捷方式", "Shortcut"));
                            }
                        }
                    }
                    catch
                    {
                    }
                    finally
                    {
                        if (shortcutObj != null && Marshal.IsComObject(shortcutObj))
                        {
                            Marshal.ReleaseComObject(shortcutObj);
                        }
                    }
                }
            }
            catch
            {
            }
            finally
            {
                if (shellObj != null && Marshal.IsComObject(shellObj))
                {
                    Marshal.ReleaseComObject(shellObj);
                }
            }
        }

        private static void CollectMatchingShortcuts(string dir, string pattern, int depth, int maxDepth, HashSet<string> results)
        {
            if (depth > maxDepth || string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) return;

            try
            {
                foreach (string file in Directory.EnumerateFiles(dir, pattern, SearchOption.TopDirectoryOnly))
                {
                    results.Add(file);
                }

                if (depth < maxDepth)
                {
                    foreach (string subDir in Directory.EnumerateDirectories(dir))
                    {
                        CollectMatchingShortcuts(subDir, pattern, depth + 1, maxDepth, results);
                    }
                }
            }
            catch
            {
            }
        }

        private static void DetectFromSiblingDirectories(string currentRoot, Action<string, string> addDbFile)
        {
            if (string.IsNullOrWhiteSpace(currentRoot)) return;
            try
            {
                string parentDir = Directory.GetParent(currentRoot)?.FullName;
                if (string.IsNullOrWhiteSpace(parentDir) || !Directory.Exists(parentDir)) return;

                foreach (string sibling in Directory.EnumerateDirectories(parentDir))
                {
                    string normalizedSibling = NormalizeDirectoryPath(sibling);
                    if (string.Equals(normalizedSibling, currentRoot, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    addDbFile(Path.Combine(normalizedSibling, "Data", "data.db"), L10n.T("同级目录", "Sibling Dir"));
                }
            }
            catch
            {
            }
        }

        private static void DetectFromCommonDirectories(Action<string, string> addDbFile)
        {
            string[] commonRoots = new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Tai"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Tai"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Tai"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Tai"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Tai")
            };

            foreach (string root in commonRoots)
            {
                if (string.IsNullOrWhiteSpace(root)) continue;
                addDbFile(Path.Combine(root, "Data", "data.db"), L10n.T("常见目录", "Common Dir"));
            }
        }

        private static void DetectFromRegistryRun(Action<string, string> addFromExeOrDir)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", false))
                {
                    if (key == null) return;
                    foreach (string valueName in key.GetValueNames())
                    {
                        string raw = key.GetValue(valueName) as string;
                        if (string.IsNullOrWhiteSpace(raw)) continue;

                        string exePath = ExtractExecutablePathFromCommandLine(raw);
                        if (!string.IsNullOrWhiteSpace(exePath) && IsTaiExecutablePath(exePath))
                        {
                            addFromExeOrDir(exePath, L10n.T("注册表启动项", "Startup Registry"));
                        }
                    }
                }
            }
            catch
            {
            }
        }

        public static bool ValidateTaiDatabase(string dbPath, out string errorMessage)
        {
            errorMessage = string.Empty;
            if (string.IsNullOrWhiteSpace(dbPath) || !File.Exists(dbPath))
            {
                errorMessage = L10n.T("所选数据库文件不存在", "Selected database file does not exist");
                return false;
            }

            try
            {
                var info = new FileInfo(dbPath);
                if (info.Length < 1024)
                {
                    errorMessage = L10n.T("文件体积过小，不是有效的 SQLite 数据库", "File is too small to be a valid SQLite database");
                    return false;
                }

                byte[] header = new byte[SqliteHeaderMagic.Length];
                using (var fs = new FileStream(dbPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    if (fs.Read(header, 0, header.Length) < SqliteHeaderMagic.Length)
                    {
                        errorMessage = L10n.T("文件头不完整，不是有效的 SQLite 数据库", "Incomplete file header; not a valid SQLite database");
                        return false;
                    }
                }

                for (int i = 0; i < SqliteHeaderMagic.Length; i++)
                {
                    if (header[i] != SqliteHeaderMagic[i])
                    {
                        errorMessage = L10n.T("所选文件不是 SQLite 数据库", "Selected file is not a valid SQLite database");
                        return false;
                    }
                }

                int tableCount = QueryCoreTableCount(dbPath);
                if (tableCount < 2)
                {
                    errorMessage = L10n.T("所选文件不是有效的 Tai 数据库（缺少 AppModels 或 DailyLogModels 表）", "Selected file is not a valid Tai database (missing AppModels or DailyLogModels)");
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                errorMessage = L10n.Format("无法校验数据库：{0}", "Failed to validate database: {0}", ex.Message);
                return false;
            }
        }

        private static int QueryCoreTableCount(string dbPath)
        {
            bool[] readOnlyModes = { true, false };
            Exception lastEx = null;

            foreach (bool isReadOnly in readOnlyModes)
            {
                try
                {
                    var builder = new SQLiteConnectionStringBuilder
                    {
                        DataSource = dbPath,
                        ReadOnly = isReadOnly,
                        Pooling = false,
                        BusyTimeout = 3000
                    };
                    using (var conn = new SQLiteConnection(builder.ConnectionString))
                    {
                        conn.Open();
                        using (var cmd = new SQLiteCommand(
                            "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name IN ('AppModels', 'DailyLogModels');",
                            conn))
                        {
                            object val = cmd.ExecuteScalar();
                            return val != null && int.TryParse(val.ToString(), out int cnt) ? cnt : 0;
                        }
                    }
                }
                catch (Exception ex)
                {
                    lastEx = ex;
                }
            }

            throw lastEx ?? new InvalidOperationException("Failed to open SQLite database.");
        }

        public static int CopyMissingAppIcons(string sourceDbPath, string targetRootDir = null)
        {
            if (string.IsNullOrWhiteSpace(sourceDbPath)) return 0;

            string sourceDataDir = Path.GetDirectoryName(sourceDbPath);
            string sourceRoot = sourceDataDir != null ? Directory.GetParent(sourceDataDir)?.FullName : null;
            if (string.IsNullOrWhiteSpace(sourceRoot)) return 0;

            string srcIconsDir = Path.Combine(sourceRoot, "AppIcons");
            if (!Directory.Exists(srcIconsDir)) return 0;

            string dstIconsDir = Path.Combine(targetRootDir ?? FileHelper.GetRootDirectory(), "AppIcons");
            if (!Directory.Exists(dstIconsDir))
            {
                Directory.CreateDirectory(dstIconsDir);
            }

            int copied = 0;
            foreach (string srcFile in Directory.EnumerateFiles(srcIconsDir))
            {
                try
                {
                    var info = new FileInfo(srcFile);
                    if (info.Length == 0) continue;

                    string dstFile = Path.Combine(dstIconsDir, info.Name);
                    if (!File.Exists(dstFile))
                    {
                        File.Copy(srcFile, dstFile, false);
                        copied++;
                    }
                }
                catch
                {
                }
            }
            return copied;
        }

        public static bool TryMigrateLegacyConfig(string sourceDbPath, ConfigModel targetConfig)
        {
            if (string.IsNullOrWhiteSpace(sourceDbPath) || targetConfig == null)
            {
                return false;
            }

            string dataDir = Path.GetDirectoryName(sourceDbPath);
            if (string.IsNullOrWhiteSpace(dataDir))
            {
                return false;
            }

            string legacyConfigPath = Path.Combine(dataDir, "AppConfig.json");
            if (!File.Exists(legacyConfigPath))
            {
                return false;
            }

            try
            {
                string json = File.ReadAllText(legacyConfigPath, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json)) return false;

                var root = JObject.Parse(json);

                if (targetConfig.General == null) targetConfig.General = new GeneralModel();
                if (targetConfig.Behavior == null) targetConfig.Behavior = new BehaviorModel();
                if (targetConfig.Focus == null) targetConfig.Focus = new FocusConfigModel();
                if (targetConfig.Links == null) targetConfig.Links = new List<LinkModel>();

                var genObj = root["General"] as JObject;
                if (genObj != null)
                {
                    if (TryGetInt(genObj, "Theme", out int theme))
                    {
                        targetConfig.General.Theme = Clamp(theme, 0, 2);
                    }

                    string themeColor = genObj["ThemeColor"]?.Value<string>();
                    if (!string.IsNullOrWhiteSpace(themeColor)
                        && Regex.IsMatch(themeColor.Trim(), @"^#([0-9A-Fa-f]{3}|[0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})$"))
                    {
                        targetConfig.General.ThemeColor = themeColor.Trim();
                    }

                    if (TryGetInt(genObj, "StartPage", out int startPage))
                    {
                        targetConfig.General.StartPage = Clamp(startPage, 0, 5);
                    }
                    if (TryGetBool(genObj, "IsStartupShowMainWindow", out bool showMain))
                    {
                        targetConfig.General.IsStartupShowMainWindow = showMain;
                    }
                    if (TryGetInt(genObj, "IndexPageFrequentUseNum", out int freqNum))
                    {
                        targetConfig.General.IndexPageFrequentUseNum = Clamp(freqNum, 0, 9);
                    }
                    if (TryGetInt(genObj, "IndexPageMoreNum", out int moreNum))
                    {
                        targetConfig.General.IndexPageMoreNum = Clamp(moreNum, 0, 19);
                    }
                    if (TryGetBool(genObj, "IsWebEnabled", out bool webEnabled))
                    {
                        targetConfig.General.IsWebEnabled = webEnabled;
                    }
                    if (TryGetBool(genObj, "IsSaveWindowSize", out bool saveWinSize))
                    {
                        targetConfig.General.IsSaveWindowSize = saveWinSize;
                    }
                    if (TryGetDouble(genObj, "WindowWidth", out double winW) && winW >= 814 && winW <= 10000)
                    {
                        targetConfig.General.WindowWidth = winW;
                    }
                    if (TryGetDouble(genObj, "WindowHeight", out double winH) && winH >= 585 && winH <= 10000)
                    {
                        targetConfig.General.WindowHeight = winH;
                    }
                    if (TryGetDouble(genObj, "WindowLeft", out double winLeft) && !double.IsNaN(winLeft) && !double.IsInfinity(winLeft))
                    {
                        targetConfig.General.WindowLeft = winLeft;
                    }
                    if (TryGetDouble(genObj, "WindowTop", out double winTop) && !double.IsNaN(winTop) && !double.IsInfinity(winTop))
                    {
                        targetConfig.General.WindowTop = winTop;
                    }
                    if (TryGetBool(genObj, "IsWindowMaximized", out bool winMax))
                    {
                        targetConfig.General.IsWindowMaximized = winMax;
                    }
                }

                // 保持用户显式要求：定期自动备份默认关闭，且不自动覆写本机开机自启计划任务
                targetConfig.General.IsAutoBackupDb = false;

                var behObj = root["Behavior"] as JObject;
                if (behObj != null)
                {
                    if (TryGetBool(behObj, "IsSleepWatch", out bool sleepWatch))
                    {
                        targetConfig.Behavior.IsSleepWatch = sleepWatch;
                    }
                    if (TryGetBool(behObj, "IsWhiteList", out bool whiteList))
                    {
                        targetConfig.Behavior.IsWhiteList = whiteList;
                    }
                    if (TryGetInt(behObj, "SleepIdleMinutesIndex", out int idleIdx))
                    {
                        targetConfig.Behavior.SleepIdleMinutesIndex = Clamp(idleIdx, 0, 4);
                    }
                    if (TryGetInt(behObj, "SleepCheckIntervalIndex", out int checkIdx))
                    {
                        targetConfig.Behavior.SleepCheckIntervalIndex = Clamp(checkIdx, 0, 3);
                    }
                    if (TryGetInt(behObj, "SleepAudioMode", out int audioMode))
                    {
                        targetConfig.Behavior.SleepAudioMode = Clamp(audioMode, 0, 2);
                    }

                    var ignoreProc = TryGetStringList(behObj, "IgnoreProcessList");
                    if (ignoreProc != null) targetConfig.Behavior.IgnoreProcessList = ignoreProc;

                    var ignoreUrl = TryGetStringList(behObj, "IgnoreURLList");
                    if (ignoreUrl != null) targetConfig.Behavior.IgnoreURLList = ignoreUrl;

                    var whiteProc = TryGetStringList(behObj, "ProcessWhiteList");
                    if (whiteProc != null) targetConfig.Behavior.ProcessWhiteList = whiteProc;
                }

                var linksArr = root["Links"] as JArray;
                if (linksArr != null)
                {
                    var migratedLinks = linksArr.ToObject<List<LinkModel>>();
                    if (migratedLinks != null)
                    {
                        targetConfig.Links = migratedLinks.Where(l => l != null).ToList();
                    }
                }

                var focusObj = root["Focus"] as JObject;
                if (focusObj != null)
                {
                    if (TryGetInt(focusObj, "TopX", out int topX)) targetConfig.Focus.TopX = Clamp(topX, 2, 8);
                    if (TryGetInt(focusObj, "RankMode", out int rankMode)) targetConfig.Focus.RankMode = Clamp(rankMode, 0, 1);
                    if (TryGetInt(focusObj, "HyperfocusMinutes", out int hyperMin)) targetConfig.Focus.HyperfocusMinutes = Clamp(hyperMin, 30, 180);
                    if (TryGetInt(focusObj, "MergeGapSeconds", out int gapSec)) targetConfig.Focus.MergeGapSeconds = Math.Max(0, gapSec);
                    if (TryGetBool(focusObj, "FilterInternalPages", out bool filterInternal)) targetConfig.Focus.FilterInternalPages = filterInternal;
                    if (TryGetBool(focusObj, "ShowActiveRangeOnly", out bool showActiveOnly)) targetConfig.Focus.ShowActiveRangeOnly = showActiveOnly;
                    if (TryGetBool(focusObj, "ShowOverviewBar", out bool showOverviewBar)) targetConfig.Focus.ShowOverviewBar = showOverviewBar;
                    if (TryGetBool(focusObj, "IgnoreCategoryColor", out bool ignoreCatColor)) targetConfig.Focus.IgnoreCategoryColor = ignoreCatColor;
                    if (TryGetInt(focusObj, "RetentionDays", out int retDays)) targetConfig.Focus.RetentionDays = Math.Max(7, retDays);

                    var pinned = TryGetStringList(focusObj, "PinnedKeys");
                    if (pinned != null) targetConfig.Focus.PinnedKeys = pinned;

                    var ignored = TryGetStringList(focusObj, "IgnoredKeys");
                    if (ignored != null) targetConfig.Focus.IgnoredKeys = ignored;
                }

                return true;
            }
            catch (Exception ex)
            {
                Logger.Warn($"Migrate legacy AppConfig.json failed: {ex.Message}");
                return false;
            }
        }

        private static bool IsTaiExecutablePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            try
            {
                string fileName = Path.GetFileName(path.Trim().Trim('"'));
                return string.Equals(fileName, "Tai.exe", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static string ExtractExecutablePathFromCommandLine(string commandLine)
        {
            string trimmed = commandLine.Trim();
            if (trimmed.StartsWith("\"", StringComparison.Ordinal))
            {
                int closeIdx = trimmed.IndexOf('"', 1);
                if (closeIdx > 1)
                {
                    return trimmed.Substring(1, closeIdx - 1);
                }
            }

            int exeIdx = trimmed.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            if (exeIdx > 0)
            {
                return trimmed.Substring(0, exeIdx + 4);
            }

            int spaceIdx = trimmed.IndexOf(' ');
            return spaceIdx > 0 ? trimmed.Substring(0, spaceIdx) : trimmed;
        }

        private static string NormalizeDirectoryPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return string.Empty;
            try
            {
                return Path.GetFullPath(path).TrimEnd('\\', '/');
            }
            catch
            {
                return path.Trim().TrimEnd('\\', '/');
            }
        }

        private static string NormalizeFilePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return string.Empty;
            try
            {
                return Path.GetFullPath(path);
            }
            catch
            {
                return path.Trim();
            }
        }

        private static string FormatFileSize(long bytes)
        {
            if (bytes < 1024) return $"{bytes} B";
            if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
            return $"{bytes / (1024.0 * 1024.0):F2} MB";
        }

        private static int Clamp(int value, int min, int max) => Math.Max(min, Math.Min(max, value));

        private static bool TryGetInt(JObject obj, string key, out int value)
        {
            value = 0;
            var token = obj[key];
            if (token == null || token.Type == JTokenType.Null) return false;
            if (token.Type == JTokenType.Integer)
            {
                value = token.Value<int>();
                return true;
            }
            return int.TryParse(token.ToString(), out value);
        }

        private static bool TryGetDouble(JObject obj, string key, out double value)
        {
            value = 0;
            var token = obj[key];
            if (token == null || token.Type == JTokenType.Null) return false;
            if (token.Type == JTokenType.Float || token.Type == JTokenType.Integer)
            {
                value = token.Value<double>();
                return true;
            }
            return double.TryParse(token.ToString(), out value);
        }

        private static bool TryGetBool(JObject obj, string key, out bool value)
        {
            value = false;
            var token = obj[key];
            if (token == null || token.Type == JTokenType.Null) return false;
            if (token.Type == JTokenType.Boolean)
            {
                value = token.Value<bool>();
                return true;
            }
            return bool.TryParse(token.ToString(), out value);
        }

        private static List<string> TryGetStringList(JObject obj, string key)
        {
            var arr = obj[key] as JArray;
            if (arr == null) return null;
            return arr
                .Where(t => t != null && t.Type != JTokenType.Null)
                .Select(t => t.ToString())
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .ToList();
        }
    }
}
