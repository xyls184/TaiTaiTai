using Core.Enums;
using Core.Event;
using Core.Librarys;
using Core.Librarys.Browser;
using Core.Librarys.Browser.Favicon;
using Core.Librarys.SQLite;
using Core.Models;
using Core.Models.Config;
using Core.Models.Config.Link;
using Core.Models.Data;
using Core.Servicers.Interfaces;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.Entity;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Timers;
using System.Windows.Threading;

namespace Core.Servicers.Instances
{
    public class Main : IMain
    {
        private readonly IAppObserver appObserver;
        private readonly IData data;
        private readonly ISleepdiscover sleepdiscover;
        private readonly IAppConfig appConfig;
        private readonly IAppData appData;
        private readonly ICategorys categories;
        private readonly IWebFilter _webFilter;
        private readonly IAppTimerServicer _appTimer;
        private readonly IWebServer _webServer;
        private readonly IWebData _webData;
        private readonly IFocusData _focusData;
        private readonly IDatabase _database;
        //  忽略的进程
        private readonly string[] DefaultIgnoreProcess = new string[] {
            "Tai",
            "SearchHost",
            "Taskmgr",
            "ApplicationFrameHost",
            "StartMenuExperienceHost",
            "ShellExperienceHost",
            "OpenWith",
            "Updater",
            "LockApp",
            "dwm",
            "SystemSettingsAdminFlows"
        };

        /// <summary>
        /// 睡眠状态
        /// </summary>
        private SleepStatus sleepStatus;

        /// <summary>
        /// app config
        /// </summary>
        private ConfigModel config;

        public event EventHandler OnUpdateTime;
        public event EventHandler OnStarted;

        /// <summary>
        /// 忽略进程缓存列表
        /// </summary>
        private List<string> IgnoreProcessCacheList;

        /// <summary>
        /// 配置正则忽略进程列表
        /// </summary>
        private List<string> ConfigIgnoreProcessRegxList;
        /// <summary>
        /// 配置忽略进程名称列表
        /// </summary>
        private List<string> ConfigIgnoreProcessList;
        //  更新应用日期
        private DateTime updadteAppDateTime_ = DateTime.Now.Date;
        //  已经更新过的应用列表
        private List<string> updatedAppList = new List<string>();
        private List<string> _configProcessNameWhiteList, _configProcessRegexWhiteList;
        private readonly object _filterRuleLock = new object();

        private struct PendingDurationWork
        {
            public AppDurationUpdatedEventArgs Args;
            public FocusEndReason Reason;
            public bool ResetActiveChainAfter;
        }
        private readonly ConcurrentQueue<PendingDurationWork> _durationQueue = new ConcurrentQueue<PendingDurationWork>();
        private readonly object _durationWorkerLock = new object();
        private Task _durationWorkerTask = Task.CompletedTask;
        public Main(
            IAppObserver appObserver,
            IData data,
            ISleepdiscover sleepdiscover,
            IAppConfig appConfig,
            IDateTimeObserver dateTimeObserver,
            IAppData appData, ICategorys categories,
            IWebFilter webFilter_,
            IAppTimerServicer appTimer_,
            IWebServer webServer_,
            IWebData webData_,
            IFocusData focusData_,
            IDatabase database_)
        {
            this.appObserver = appObserver;
            this.data = data;
            this.sleepdiscover = sleepdiscover;
            this.appConfig = appConfig;
            this.appData = appData;
            this.categories = categories;
            _webFilter = webFilter_;
            _appTimer = appTimer_;
            _webServer = webServer_;
            _webData = webData_;
            _focusData = focusData_;
            _database = database_;

            IgnoreProcessCacheList = new List<string>();
            ConfigIgnoreProcessRegxList = new List<string>();
            ConfigIgnoreProcessList = new List<string>();
            _configProcessNameWhiteList = new List<string>();
            _configProcessRegexWhiteList = new List<string>();

            sleepdiscover.SleepStatusChanged += Sleepdiscover_SleepStatusChanged;
            appConfig.ConfigChanged += AppConfig_ConfigChanged;
            _appTimer.OnAppDurationUpdated += _appTimer_OnAppDurationUpdated;
            WebSocketEvent.OnWebLog += WebSocketEvent_OnWebLog;
        }

        private void AppConfig_ConfigChanged(ConfigModel oldConfig, ConfigModel newConfig)
        {
            if (oldConfig != newConfig && newConfig?.General != null)
            {
                //  仅当开机自启项变化时才操作 Windows 计划任务，避免窗口拖拽保存位置时高频触发 RPC
                if (oldConfig?.General != null && oldConfig.General.IsStartatboot != newConfig.General.IsStartatboot)
                {
                    try
                    {
                        SystemCommon.SetStartup(newConfig.General.IsStartatboot);
                    }
                    catch (Exception ex)
                    {
                        Logger.Warn("SetStartup failed: " + ex.Message);
                    }
                }

                //  更新忽略规则
                UpdateConfigIgnoreProcess();

                //  更新白名单
                UpdateConfigProcessWhiteList();

                //  仅当网站统计开关变化时才启停 WebServer
                if (oldConfig?.General == null || oldConfig.General.IsWebEnabled != newConfig.General.IsWebEnabled)
                {
                    HandleWebServiceConfig();
                }

                //  同步睡眠监测开关
                if (oldConfig?.Behavior != null && newConfig?.Behavior != null
                    && oldConfig.Behavior.IsSleepWatch != newConfig.Behavior.IsSleepWatch)
                {
                    if (newConfig.Behavior.IsSleepWatch)
                    {
                        sleepdiscover.Start();
                    }
                    else
                    {
                        sleepdiscover.Stop();
                    }
                }
            }
        }

        public async void Run()
        {
            await Task.Run(() =>
             {
                 CreateDirectory();

                 //  数据库自检
                 using (var db = new TaiDbContext())
                 {
                     db.SelfCheck();
                 }

                 //  加载app信息
                 appData.Load();

                 // 加载分类信息
                 categories.Load();

                 AppState.IsLoading = false;
             });



            //  加载应用配置（确保配置文件最先加载
            appConfig.Load();
            config = appConfig.GetConfig();
            UpdateConfigIgnoreProcess();
            UpdateConfigProcessWhiteList();

            //  初始化过滤器
            _webFilter.Init();

            //  后台清理超期专注流水
            int retentionDays = config.Focus != null ? config.Focus.RetentionDays : 90;
            Task.Run(() => _focusData.PruneOldSessions(retentionDays));

            //  清理 14 天前的历史日志
            Task.Run(() => Logger.CleanOldLogs(14));

            //  仅当用户主动开启定期自动备份时，检查每周 WAL-safe 备份
            if (config.General != null && config.General.IsAutoBackupDb)
            {
                Task.Run(() => TryRunScheduledBackup());
            }

            //  启动主服务
            Start();

            OnStarted?.Invoke(this, EventArgs.Empty);
        }

        private void TryRunScheduledBackup()
        {
            try
            {
                string backupDir = Path.Combine(FileHelper.GetRootDirectory(), "Data", "backup");
                bool needBackup = true;
                if (Directory.Exists(backupDir))
                {
                    var latest = Directory.EnumerateFiles(backupDir, "auto_backup_*.db")
                        .Select(p => new FileInfo(p))
                        .OrderByDescending(f => f.LastWriteTimeUtc)
                        .FirstOrDefault();
                    if (latest != null && (DateTime.UtcNow - latest.LastWriteTimeUtc).TotalDays < 7)
                    {
                        needBackup = false;
                    }
                }

                if (needBackup)
                {
                    _database?.BackupDatabase(null, 5);
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("Scheduled database backup failed: " + ex.Message);
            }
        }
        public void Start()
        {
            //  appTimer必须比Observer先启动*
            _appTimer.Start();
            appObserver.Start();
            if (config.General.IsWebEnabled)
            {
                _webServer.Start();
            }
            if (config.Behavior.IsSleepWatch)
            {
                //  启动睡眠监测
                sleepdiscover.Start();
            }
        }
        public void Stop()
        {
            appObserver.Stop();
            _appTimer.Stop();
            _webServer.Stop();
        }
        public void Exit()
        {
            try
            {
                appObserver?.Stop();
                _appTimer?.Stop();
                EnqueueAppDurationUpdate(_appTimer?.GetAppDuration(), FocusEndReason.Exit);
                Task worker;
                lock (_durationWorkerLock)
                {
                    worker = _durationWorkerTask;
                }
                worker?.Wait(TimeSpan.FromSeconds(3));
                _database?.CheckpointAndOptimize();
                Logger.Save(true);
            }
            catch (Exception ex)
            {
                Logger.Error(ex.ToString());
            }
        }

        /// <summary>
        /// 创建程序目录
        /// </summary>
        private void CreateDirectory()
        {
            string dir = Path.Combine(FileHelper.GetRootDirectory(), "Data");
            Directory.CreateDirectory(dir);
        }

        private void UpdateConfigIgnoreProcess()
        {
            if (config == null)
            {
                return;
            }
            lock (_filterRuleLock)
            {
                IgnoreProcessCacheList = new List<string>();
                ConfigIgnoreProcessList = config.Behavior.IgnoreProcessList.Where(m => !IsRegex(m)).ToList();
                ConfigIgnoreProcessRegxList = config.Behavior.IgnoreProcessList.Where(m => IsRegex(m)).ToList();
            }
        }

        private void UpdateConfigProcessWhiteList()
        {
            if (config == null)
            {
                return;
            }
            lock (_filterRuleLock)
            {
                _configProcessNameWhiteList = config.Behavior.ProcessWhiteList.Where(m => !IsRegex(m)).ToList();
                _configProcessRegexWhiteList = config.Behavior.ProcessWhiteList.Where(m => IsRegex(m)).ToList();
            }
        }

        private bool IsRegex(string str)
        {
            return Regex.IsMatch(str, @"[\.|\*|\?|\{|\\|\[|\^|\|]");
        }

        private void Sleepdiscover_SleepStatusChanged(Enums.SleepStatus sleepStatus)
        {
            this.sleepStatus = sleepStatus;

            Logger.Info($"[{sleepStatus}]");
            if (sleepStatus == SleepStatus.Sleep)
            {
                //  进入睡眠状态
                Debug.WriteLine("进入睡眠状态");

                //  通知sokcet客户端
                _webServer?.SendMsg("sleep");
                //  停止服务
                Stop();

                //  更新时间（回退到最后一次有效输入时间，扣除空闲等待）并顺序重置连续切换链
                EnqueueAppDurationUpdate(_appTimer.GetAppDuration(sleepdiscover.LastInputTime), FocusEndReason.Sleep, resetActiveChainAfter: true);
            }
            else
            {
                //  从睡眠状态唤醒
                Debug.WriteLine("从睡眠状态唤醒");

                _webServer?.SendMsg("wake");

                Start();
            }
        }


        /// <summary>
        /// 检查应用是否需要记录数据
        /// </summary>
        /// <param name="processName"></param>
        /// <param name="description"></param>
        /// <param name="file"></param>
        private bool IsCheckApp(string processName, string description, string file)
        {
            List<string> ignoreNames;
            List<string> ignoreRegexes;
            List<string> ignoreCache;
            List<string> whiteNames;
            List<string> whiteRegexes;
            lock (_filterRuleLock)
            {
                ignoreNames = ConfigIgnoreProcessList;
                ignoreRegexes = ConfigIgnoreProcessRegxList;
                ignoreCache = IgnoreProcessCacheList;
                whiteNames = _configProcessNameWhiteList;
                whiteRegexes = _configProcessRegexWhiteList;
            }

            if (string.IsNullOrEmpty(file) || string.IsNullOrEmpty(processName) || DefaultIgnoreProcess.Contains(processName) || ignoreCache.Contains(processName))
            {
                return false;
            }

            //  从名称判断
            if (ignoreNames.Contains(processName))
            {
                return false;
            }

            //  正则表达式
            foreach (string reg in ignoreRegexes)
            {
                if (RegexHelper.IsMatch(processName, reg) || RegexHelper.IsMatch(file, reg))
                {
                    lock (_filterRuleLock)
                    {
                        if (!IgnoreProcessCacheList.Contains(processName))
                        {
                            IgnoreProcessCacheList.Add(processName);
                        }
                    }
                    return false;
                }
            }

            //  应用白名单过滤
            if (config.Behavior.IsWhiteList && config.Behavior.ProcessWhiteList.Count > 0)
            {
                bool isWhite = false;
                //  通过进程名称判断
                if (whiteNames.Contains(processName))
                {
                    isWhite = true;
                }
                else
                {
                    //  进程名称中匹配不到时尝试正则表达式
                    foreach (string reg in whiteRegexes)
                    {
                        if (RegexHelper.IsMatch(processName, reg) || RegexHelper.IsMatch(file, reg))
                        {
                            isWhite = true;
                            break;
                        }
                    }
                }
                //  白名单中找不到时不统计
                Debug.WriteLine("白名单过滤结果：" + processName + " -> " + isWhite);
                if (!isWhite) return false;
            }

            AppModel app = appData.GetApp(processName);
            if (app == null)
            {
                //  记录应用信息

                //  提取icon
                string iconFile = Iconer.ExtractFromFile(file, processName, description);

                appData.AddApp(new AppModel()
                {
                    Name = processName,
                    Description = description,
                    File = file,
                    CategoryID = 0,
                    IconFile = iconFile,
                });
            }
            else
            {
                if (updadteAppDateTime_ != DateTime.Now.Date)
                {
                    updadteAppDateTime_ = DateTime.Now.Date;
                    updatedAppList.Clear();
                }

                if (!updatedAppList.Contains(processName))
                {
                    //  更新应用信息
                    app.IconFile = Iconer.ExtractFromFile(file, processName, description);

                    if (app.Description != description)
                    {
                        app.Description = description;
                    }
                    if (app.File != file)
                    {
                        app.File = file;
                    }
                    appData.UpdateApp(app);
                    updatedAppList.Add(processName);
                }
            }

            return true;
        }

        private void HandleLinks(string processName, int seconds, DateTime time)
        {
            Task.Run(() =>
            {
                try
                {
                    List<LinkModel> links = config.Links != null ? config.Links : new List<LinkModel>();
                    foreach (LinkModel link in links)
                    {
                        if (link.ProcessList != null
                            && link.ProcessList.Count >= 2
                            && link.ProcessList.Contains(processName))
                        {
                            //  属于关联进程
                            foreach (string linkProcess in link.ProcessList)
                            {
                                if (linkProcess != processName)
                                {
                                    if (IsProcessRuning(linkProcess))
                                    {
                                        //  同步更新
                                        data.UpdateAppDuration(linkProcess, seconds, time);
                                    }

                                }
                            }
                            break;
                        }
                    }

                }
                catch (Exception ex)
                {
                    Logger.Error(ex.Message + "，关联进程更新错误，Process Name: " + processName + "，Time: " + seconds);
                }
            });
        }

        #region 判断进程是否在运行中
        /// <summary>
        /// 判断进程是否在运行中
        /// </summary>
        /// <param name="processName"></param>
        /// <returns></returns>
        private bool IsProcessRuning(string processName)
        {
            Process[] process = Process.GetProcessesByName(processName);
            return process != null && process.Length > 0;
        }
        #endregion

        #region 处理网站数据记录配置项开关
        /// <summary>
        /// 处理网站数据记录配置项开关
        /// </summary>
        private void HandleWebServiceConfig()
        {
            if (config == null)
            {
                return;
            }

            if (config.General.IsWebEnabled)
            {
                _webServer.Start();
            }
            else
            {
                _webServer.Stop();
            }
        }
        #endregion

        private void _appTimer_OnAppDurationUpdated(object sender, Event.AppDurationUpdatedEventArgs e)
        {
            EnqueueAppDurationUpdate(e, FocusEndReason.Switch);
        }

        private void EnqueueAppDurationUpdate(AppDurationUpdatedEventArgs e, FocusEndReason reason, bool resetActiveChainAfter = false)
        {
            if (e == null && !resetActiveChainAfter)
            {
                return;
            }

            _durationQueue.Enqueue(new PendingDurationWork
            {
                Args = e,
                Reason = reason,
                ResetActiveChainAfter = resetActiveChainAfter
            });

            lock (_durationWorkerLock)
            {
                if (_durationWorkerTask == null || _durationWorkerTask.IsCompleted)
                {
                    _durationWorkerTask = Task.Run(() => DrainDurationQueue());
                }
            }
        }

        private void DrainDurationQueue()
        {
            while (true)
            {
                while (_durationQueue.TryDequeue(out PendingDurationWork work))
                {
                    if (work.Args != null)
                    {
                        UpdateAppDuration(work.Args, work.Reason);
                    }
                    if (work.ResetActiveChainAfter)
                    {
                        _focusData.ResetActiveChain();
                    }
                }

                lock (_durationWorkerLock)
                {
                    if (_durationQueue.IsEmpty)
                    {
                        return;
                    }
                }
            }
        }

        private void UpdateAppDuration()
        {
            EnqueueAppDurationUpdate(_appTimer.GetAppDuration(), FocusEndReason.Switch);
        }
        private void UpdateAppDuration(AppDurationUpdatedEventArgs e, FocusEndReason reason = FocusEndReason.Switch)
        {
            if (e == null) return;

            try
            {
                var app = e.App;
                int duration = e.Duration;
                DateTime startTime = e.ActiveTime;

                bool isCheck = IsCheckApp(app.Process, app.Description, app.ExecutablePath);
                if (isCheck)
                {
                    //  更新统计时长
                    data.UpdateAppDuration(app.Process, duration, startTime);
                    //  记录专注连续停留流水（不保存窗口标题）
                    var appModel = appData.GetApp(app.Process);
                    if (appModel != null)
                    {
                        _focusData.RecordAppSession(appModel.ID, startTime, e.EndTime, duration, reason);
                    }
                    //  关联进程更新
                    HandleLinks(app.Process, duration, startTime);
                    OnUpdateTime?.Invoke(this, null);
                    //  自动分类
                    DispatchCateogry(app.Process, app.ExecutablePath);
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex.ToString());
            }
        }

        #region 浏览器记录
        private void WebSocketEvent_OnWebLog(Models.WebPage.NotifyWeb args)
        {
            try
            {
                if (_webFilter.IsIgnore(args.Url))
                {
                    Debug.WriteLine($"URL已被过滤，{args.Url}");
                    return;
                }

                //  记录数据
                var site = new Models.WebPage.Site()
                {
                    Url = args.Url,
                    Title = args.Title
                };

                _webData.AddUrlBrowseTime(site, args.Duration, args.ActiveDateTime);

                //  记录网页域名级连续停留流水（仅记录域名，保留 Duration=0 的快速切换信号）
                Task.Run(() => _focusData.RecordWebSession(args.Url, args.Duration, args.ActiveDateTime));

                //  处理图标（按域名安全命名，统一存相对路径，失败时不覆写空串）
                if (!string.IsNullOrWhiteSpace(args.Icon))
                {
                    Task.Run(async () =>
                    {
                        string domain = UrlHelper.GetDomain(args.Url);
                        string saveName = FaviconDownloader.BuildSafeFileName(domain);
                        string path = await FaviconDownloader.DownloadAsync(args.Icon, saveName);
                        if (!string.IsNullOrEmpty(path))
                        {
                            _webData.UpdateUrlFavicon(site, path);
                        }
                    });
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex.ToString());
            }
        }
        #endregion

        #region 自动分类
        /// <summary>
        /// 自动分类
        /// </summary>
        /// <param name="processName_">进程名称</param>
        private void DispatchCateogry(string processName_, string executablePath_)
        {
            try
            {
                AppModel app = appData.GetApp(processName_);
                if (app != null && app.CategoryID == 0)
                {
                    var categoryList = categories.GetCategories().Where(c => c.IsDirectoryMath && c.DirectoryList.Count > 0).ToList();
                    CategoryModel mathCategory = null;
                    foreach (var category in categoryList)
                    {
                        if (mathCategory != null)
                        {
                            break;
                        }
                        foreach (var item in category.DirectoryList)
                        {
                            string pattern = "^" + Regex.Escape(item);
                            if (Regex.IsMatch(executablePath_, pattern, RegexOptions.IgnoreCase))
                            {
                                mathCategory = category;
                                Debug.WriteLine("匹配成功：" + category.Name);
                                break;
                            }
                        }

                    }
                    if (mathCategory != null)
                    {
                        //  匹配成功
                        app.Category = mathCategory;
                        app.CategoryID = mathCategory.ID;
                        appData.UpdateApp(app);
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex.ToString());
            }
        }
        #endregion
    }
}
