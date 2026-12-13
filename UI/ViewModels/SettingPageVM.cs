using Core.Librarys;
using Core.Librarys.SQLite;
using Core.Models.Config;
using Core.Models.Config.Link;
using Core.Models.Data;
using Core.Servicers.Instances;
using Core.Servicers.Interfaces;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using UI.Controls;
using UI.Controls.Select;
using UI.Models;
using UI.Servicers;

namespace UI.ViewModels
{
    public class SettingPageVM : SettingPageModel
    {
        private ConfigModel config;
        private bool _isInitializingFocus = true;
        private bool _isInitializingDataSettings = true;
        private bool _isRefreshingLanguage = false;
        private readonly IAppConfig appConfig;
        private readonly MainViewModel mainVM;
        private readonly IData data;
        private readonly IWebData _webData;
        private readonly IUIServicer _uiServicer;
        private readonly IDatabase _database;
        private readonly IFocusData _focusData;
        private readonly IAppData _appData;
        private readonly ICategorys _categorys;
        public Command OpenURL { get; set; }
        public Command CheckUpdate { get; set; }
        public Command DelDataCommand { get; set; }
        public Command ExportDataCommand { get; set; }
        public Command OpenDbFolderCommand { get; set; }
        public Command OpenBackupFolderCommand { get; set; }
        public Command BackupDbCommand { get; set; }
        public Command MaintainDbCommand { get; set; }
        public Command DetectLegacyDbCommand { get; set; }
        public Command ImportCandidateCommand { get; set; }
        public Command BrowseLegacyDbCommand { get; set; }
        public Command CloseLegacyCandidatesCommand { get; set; }

        public SettingPageVM(IAppConfig appConfig, MainViewModel mainVM, IData data, IWebData webData, IUIServicer uiServicer_, IDatabase database, IFocusData focusData, IAppData appData, ICategorys categorys)
        {
            this.appConfig = appConfig;
            this.mainVM = mainVM;
            this.data = data;
            _webData = webData;
            _uiServicer = uiServicer_;
            _database = database;
            _focusData = focusData;
            _appData = appData;
            _categorys = categorys;

            OpenURL = new Command(new Action<object>(OnOpenURL));
            CheckUpdate = new Command(new Action<object>(OnCheckUpdate));
            DelDataCommand = new Command(new Action<object>(OnDelData));
            ExportDataCommand = new Command(new Action<object>(OnExportData));
            OpenDbFolderCommand = new Command(new Action<object>(OnOpenDbFolder));
            OpenBackupFolderCommand = new Command(new Action<object>(OnOpenBackupFolder));
            BackupDbCommand = new Command(new Action<object>(OnBackupDb));
            MaintainDbCommand = new Command(new Action<object>(OnMaintainDb));
            DetectLegacyDbCommand = new Command(new Action<object>(OnDetectLegacyDb));
            ImportCandidateCommand = new Command(new Action<object>(OnImportCandidate));
            BrowseLegacyDbCommand = new Command(new Action<object>(OnBrowseLegacyDb));
            CloseLegacyCandidatesCommand = new Command(new Action<object>(OnCloseLegacyCandidates));

            Init();
        }



        private void OnCheckUpdate(object obj)
        {
            try
            {
                CheckUpdateBtnVisibility = System.Windows.Visibility.Collapsed;
                string updaterExePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                    "Updater.exe");
                string updaterCacheExePath = Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory,
                    "Update",
                    "Updater.exe");
                string updateDirPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Update");
                if (!Directory.Exists(updateDirPath))
                {
                    Directory.CreateDirectory(updateDirPath);
                }

                if (!File.Exists(updaterExePath))
                {
                    CheckUpdateBtnVisibility = System.Windows.Visibility.Visible;
                    mainVM.Toast(L10n.T("升级程序似乎已被删除，请手动前往发布页查看新版本", "Updater.exe seems missing; please check the Releases page manually"), Controls.Window.ToastType.Error, Controls.Base.IconTypes.None);
                    return;
                }
                File.Copy(updaterExePath, updaterCacheExePath, true);

                File.Copy(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Newtonsoft.Json.dll"), Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory,
                    "Update",
                    "Newtonsoft.Json.dll"), true);

                ProcessHelper.Run(updaterCacheExePath, new string[] { Version });
                CheckUpdateBtnVisibility = System.Windows.Visibility.Visible;
            }
            catch (Exception ex)
            {
                CheckUpdateBtnVisibility = System.Windows.Visibility.Visible;

                Logger.Error(ex.Message);
                mainVM.Toast(L10n.T("无法正确启动检查更新程序", "Failed to launch the updater"), Controls.Window.ToastType.Error, Controls.Base.IconTypes.None);
            }
        }

        private void OnOpenURL(object obj)
        {
            Process.Start(new ProcessStartInfo(obj.ToString()));
        }

        private void Init()
        {
            config = appConfig.GetConfig();

            Data = config.General;

            TabbarData = BuildTabbarData();

            InitFocusSettings();
            InitDataSettings();

            PropertyChanged += SettingPageVM_PropertyChanged;
            L10n.LanguageChanged += OnLanguageChanged;

            Version = Assembly.GetExecutingAssembly().GetName().Version.ToString();

            DelDataStartMonthDate = DateTime.Now;
            DelDataEndMonthDate = DateTime.Now;

            ExportDataStartMonthDate = DateTime.Now;
            ExportDataEndMonthDate = DateTime.Now;
        }

        public override void Dispose()
        {
            L10n.LanguageChanged -= OnLanguageChanged;
            PropertyChanged -= SettingPageVM_PropertyChanged;
            base.Dispose();
        }

        private static System.Collections.ObjectModel.ObservableCollection<string> BuildTabbarData()
        {
            return new System.Collections.ObjectModel.ObservableCollection<string>()
            {
                L10n.T("常规", "General"),
                L10n.T("关联", "Links"),
                L10n.T("行为", "Behavior"),
                L10n.T("专注", "Focus"),
                L10n.T("数据", "Data"),
                L10n.T("关于", "About")
            };
        }

        private static List<SelectItemModel> BuildFocusRankModeOptions()
        {
            return new List<SelectItemModel>
            {
                new SelectItemModel { Id = 0, Name = L10n.T("按累计时长", "Total Time") },
                new SelectItemModel { Id = 1, Name = L10n.T("按单次最长", "Longest Streak") }
            };
        }

        private static string GetDefaultLegacyImportHint()
        {
            return L10n.T(
                "原版 Tai 数据库位于旧软件解压目录下的 Data\\data.db，导入时同步迁入配置与图标",
                "Legacy Tai stores its database at <LegacyDir>\\Data\\data.db; config and missing icons will also be migrated");
        }

        private void OnLanguageChanged(object sender, EventArgs e)
        {
            _isRefreshingLanguage = true;
            try
            {
                int savedTab = TabbarSelectedIndex;
                TabbarData = BuildTabbarData();
                TabbarSelectedIndex = savedTab;

                int savedRankId = FocusRankMode != null ? FocusRankMode.Id : (config.Focus != null ? config.Focus.RankMode : 0);
                _isInitializingFocus = true;
                FocusRankModeOptions = BuildFocusRankModeOptions();
                FocusRankMode = FocusRankModeOptions.FirstOrDefault(o => o.Id == savedRankId) ?? FocusRankModeOptions[0];
                _isInitializingFocus = false;

                OnPropertyChanged(nameof(FocusTopXText));
                OnPropertyChanged(nameof(FocusHyperfocusMinutesText));
                RefreshDbStatus();
                if (!IsShowingLegacyCandidates)
                {
                    LegacyImportHintText = GetDefaultLegacyImportHint();
                }

                if (Data != null)
                {
                    var curData = Data;
                    Data = null;
                    Data = curData;
                }
            }
            finally
            {
                _isRefreshingLanguage = false;
            }
        }

        private void InitDataSettings()
        {
            _isInitializingDataSettings = true;
            IsAutoBackupDb = config.General != null && config.General.IsAutoBackupDb;
            _isInitializingDataSettings = false;
            RefreshDbStatus();
        }

        private void RefreshDbStatus()
        {
            if (_database == null) return;
            long sizeBytes = _database.GetDatabaseFileSize();
            int version = _database.GetSchemaVersion();
            DbStatusText = L10n.Format("当前体积 {0} · 数据库结构 v{1}", "Size {0} · Schema v{1}", FormatFileSize(sizeBytes), version);
        }

        private static string FormatFileSize(long bytes)
        {
            if (bytes < 1024) return $"{bytes} B";
            if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
            return $"{bytes / (1024.0 * 1024.0):F2} MB";
        }



        private void InitFocusSettings()
        {
            _isInitializingFocus = true;
            if (config.Focus == null)
            {
                config.Focus = new FocusConfigModel();
            }

            FocusRankModeOptions = BuildFocusRankModeOptions();

            FocusTopX = Math.Max(2, Math.Min(8, config.Focus.TopX));
            FocusShowOverviewBar = config.Focus.ShowOverviewBar;
            FocusIgnoreCategoryColor = config.Focus.IgnoreCategoryColor;
            FocusHyperfocusMinutes = Math.Max(30, Math.Min(180, config.Focus.HyperfocusMinutes));
            FocusRankMode = FocusRankModeOptions.FirstOrDefault(o => o.Id == config.Focus.RankMode) ?? FocusRankModeOptions[0];
            FocusFilterInternalPages = config.Focus.FilterInternalPages;
            _isInitializingFocus = false;
        }

        private void SaveFocusSettings()
        {
            if (_isInitializingFocus) return;
            if (config.Focus == null)
            {
                config.Focus = new FocusConfigModel();
            }
            config.Focus.TopX = Math.Max(2, Math.Min(8, FocusTopX));
            config.Focus.ShowOverviewBar = FocusShowOverviewBar;
            config.Focus.IgnoreCategoryColor = FocusIgnoreCategoryColor;
            config.Focus.HyperfocusMinutes = Math.Max(30, Math.Min(180, FocusHyperfocusMinutes));
            if (FocusRankMode != null)
            {
                config.Focus.RankMode = FocusRankMode.Id;
            }
            config.Focus.FilterInternalPages = FocusFilterInternalPages;
            appConfig.Save();
        }

        private void SettingPageVM_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (_isRefreshingLanguage)
            {
                return;
            }

            if (e.PropertyName == nameof(IsAutoBackupDb))
            {
                if (_isInitializingDataSettings || config.General == null) return;
                config.General.IsAutoBackupDb = IsAutoBackupDb;
                appConfig.Save();
                return;
            }

            if (e.PropertyName == nameof(FocusTopX)
                || e.PropertyName == nameof(FocusShowOverviewBar)
                || e.PropertyName == nameof(FocusIgnoreCategoryColor)
                || e.PropertyName == nameof(FocusHyperfocusMinutes)
                || e.PropertyName == nameof(FocusRankMode)
                || e.PropertyName == nameof(FocusFilterInternalPages))
            {
                SaveFocusSettings();
                return;
            }

            if (e.PropertyName == nameof(Data))
            {
                if (TabbarSelectedIndex == 0)
                {
                    config.General = Data as GeneralModel;
                }
                else if (TabbarSelectedIndex == 1)
                {
                    if (Data != null)
                    {
                        var newData = new List<LinkModel>();
                        foreach (var item in Data as IEnumerable<object>)
                        {
                            newData.Add(item as LinkModel);
                            Debug.WriteLine(item.ToString());
                        }
                        config.Links = newData;
                    }

                }
                else if (TabbarSelectedIndex == 2)
                {
                    config.Behavior = Data as BehaviorModel;
                }
                else
                {
                    return;
                }

                appConfig.Save();
            }

            if (e.PropertyName == nameof(TabbarSelectedIndex))
            {
                if (TabbarSelectedIndex == 0)
                {
                    //  常规
                    Data = config.General;
                }
                else if (TabbarSelectedIndex == 1)
                {
                    //  关联
                    Data = config.Links;
                }
                else if (TabbarSelectedIndex == 2)
                {
                    //  行为
                    Data = config.Behavior;
                }
                else
                {
                    Data = null;
                    if (TabbarSelectedIndex == 4)
                    {
                        RefreshDbStatus();
                    }
                }
            }
        }

        private async void OnDelData(object obj)
        {
            if (DelDataStartMonthDate > DelDataEndMonthDate)
            {
                mainVM.Toast(L10n.T("时间范围选择错误", "Invalid date range"), Controls.Window.ToastType.Error, Controls.Base.IconTypes.IncidentTriangle);
                return;
            }

            bool isConfirm = await _uiServicer.ShowConfirmDialogAsync(L10n.T("删除确认", "Confirm Delete"), L10n.T("是否执行此操作？", "Are you sure you want to delete the selected data?"));
            if (isConfirm)
            {
                data.ClearRange(DelDataStartMonthDate, DelDataEndMonthDate);
                _webData.Clear(DelDataStartMonthDate, DelDataEndMonthDate);
                _focusData?.InvalidateCache();
                RefreshDbStatus();
                mainVM.Toast(L10n.T("操作已完成", "Data deleted"), Controls.Window.ToastType.Success);
            }
        }

        private async void OnBackupDb(object obj)
        {
            if (IsDbMaintaining || _database == null) return;

            try
            {
                SaveFileDialog dialog = new SaveFileDialog
                {
                    Title = L10n.T("选择数据库备份保存位置", "Save Database Backup"),
                    Filter = L10n.T("SQLite 数据库 (*.db)|*.db", "SQLite Database (*.db)|*.db"),
                    FileName = $"Tai_backup_{DateTime.Now:yyyyMMdd_HHmmss}.db"
                };

                if (dialog.ShowDialog() != DialogResult.OK)
                {
                    return;
                }

                IsDbMaintaining = true;
                string fileName = dialog.FileName;
                await Task.Run(() => _database.BackupDatabase(fileName));
                mainVM.Toast(L10n.T("数据库备份完成", "Database backup completed"), Controls.Window.ToastType.Success);
            }
            catch (Exception ex)
            {
                Logger.Error("Manual database backup failed: " + ex);
                mainVM.Toast(L10n.T("数据库备份失败", "Database backup failed"), Controls.Window.ToastType.Error, Controls.Base.IconTypes.IncidentTriangle);
            }
            finally
            {
                IsDbMaintaining = false;
            }
        }

        private async void OnMaintainDb(object obj)
        {
            if (IsDbMaintaining || _database == null) return;

            try
            {
                IsDbMaintaining = true;
                DbStatusText = L10n.T("正在校验并整理数据库...", "Verifying and compacting database...");
                var result = await Task.Run(() => _database.Maintain(vacuum: true));
                RefreshDbStatus();

                if (result.Success)
                {
                    string summary = L10n.Format("校验通过 · {0} → {1}", "Verified · {0} → {1}", FormatFileSize(result.SizeBeforeBytes), FormatFileSize(result.SizeAfterBytes));
                    mainVM.Toast(summary, Controls.Window.ToastType.Success);
                }
                else
                {
                    mainVM.Toast(L10n.Format("维护异常：{0}", "Maintenance error: {0}", result.ErrorMessage), Controls.Window.ToastType.Error, Controls.Base.IconTypes.IncidentTriangle);
                }
            }
            catch (Exception ex)
            {
                RefreshDbStatus();
                Logger.Error("Database maintenance failed: " + ex);
                mainVM.Toast(L10n.T("数据库维护失败", "Database maintenance failed"), Controls.Window.ToastType.Error, Controls.Base.IconTypes.IncidentTriangle);
            }
            finally
            {
                IsDbMaintaining = false;
            }
        }

        private async void OnDetectLegacyDb(object obj)
        {
            if (IsDbMaintaining) return;

            try
            {
                IsDbMaintaining = true;
                LegacyImportHintText = L10n.T("正在自动探测旧版 Tai 数据库...", "Scanning for legacy Tai databases...");
                var candidates = await Task.Run(() => LegacyTaiImporter.DetectCandidates());

                LegacyCandidates.Clear();
                if (candidates.Count > 0)
                {
                    foreach (var candidate in candidates)
                    {
                        LegacyCandidates.Add(candidate);
                    }
                    IsShowingLegacyCandidates = true;
                    LegacyImportHintText = L10n.Format(
                        "已自动发现 {0} 个旧版数据库，请选择要替换导入的库或手动指定其他文件",
                        "Found {0} legacy database(s). Choose one to replace current data or browse manually.",
                        candidates.Count);
                }
                else
                {
                    IsShowingLegacyCandidates = false;
                    LegacyImportHintText = L10n.T("未自动发现旧版库，请手动选择原版 Tai 解压目录下的 Data\\data.db", "No legacy database found automatically. Please browse to <LegacyDir>\\Data\\data.db.");
                    IsDbMaintaining = false;
                    mainVM.Toast(L10n.T("未自动发现旧版库，请选择旧软件目录\\Data\\data.db", "No legacy DB found automatically; select <LegacyDir>\\Data\\data.db"), Controls.Window.ToastType.Info, Controls.Base.IconTypes.Info);
                    await BrowseAndImportLegacyDbAsync();
                    return;
                }
            }
            catch (Exception ex)
            {
                Logger.Error("Detect legacy databases failed: " + ex);
                LegacyImportHintText = L10n.T("自动探测异常，请手动选择旧软件目录下的 Data\\data.db", "Auto-detection failed. Please browse to <LegacyDir>\\Data\\data.db.");
                IsDbMaintaining = false;
                await BrowseAndImportLegacyDbAsync();
                return;
            }
            finally
            {
                IsDbMaintaining = false;
            }
        }

        private async void OnImportCandidate(object obj)
        {
            if (obj is LegacyDbCandidate candidate && !string.IsNullOrWhiteSpace(candidate.DbPath))
            {
                await ConfirmAndImportLegacyDbAsync(candidate.DbPath);
            }
        }

        private async void OnBrowseLegacyDb(object obj)
        {
            await BrowseAndImportLegacyDbAsync();
        }

        private void OnCloseLegacyCandidates(object obj)
        {
            IsShowingLegacyCandidates = false;
            LegacyImportHintText = GetDefaultLegacyImportHint();
        }

        private async Task BrowseAndImportLegacyDbAsync()
        {
            if (IsDbMaintaining) return;

            OpenFileDialog dialog = new OpenFileDialog
            {
                Title = L10n.T("选择旧版 Tai 数据库（旧软件目录\\Data\\data.db）", "Select Legacy Tai Database (<LegacyDir>\\Data\\data.db)"),
                Filter = L10n.T("Tai 数据库 (data.db)|data.db|SQLite 数据库 (*.db)|*.db", "Tai Database (data.db)|data.db|SQLite Database (*.db)|*.db"),
                CheckFileExists = true
            };

            if (dialog.ShowDialog() != DialogResult.OK)
            {
                return;
            }

            await ConfirmAndImportLegacyDbAsync(dialog.FileName);
        }

        private async Task ConfirmAndImportLegacyDbAsync(string sourceDbPath)
        {
            if (IsDbMaintaining || _database == null || string.IsNullOrWhiteSpace(sourceDbPath))
            {
                return;
            }

            if (!LegacyTaiImporter.ValidateTaiDatabase(sourceDbPath, out string validationError))
            {
                mainVM.Toast(validationError, Controls.Window.ToastType.Error, Controls.Base.IconTypes.IncidentTriangle);
                return;
            }

            bool isConfirm = await _uiServicer.ShowConfirmDialogAsync(
                L10n.T("确认替换导入", "Confirm Replace Import"),
                L10n.Format(
                    "将使用以下旧版数据库替换当前数据，并自动升级数据结构、迁入配置与缺失图标：\n{0}\n\n替换前会自动留存一份安全快照（data.before_import.bak）。是否继续？",
                    "Replace current data with this legacy database, upgrade its schema, and migrate config and missing icons?\n{0}\n\nA backup snapshot (data.before_import.bak) will be saved automatically.",
                    sourceDbPath));
            if (!isConfirm)
            {
                return;
            }

            try
            {
                IsDbMaintaining = true;
                DbStatusText = L10n.T("正在替换导入并升级旧版数据库...", "Replacing and upgrading legacy database...");
                var result = await Task.Run(() => _database.ImportReplaceDatabase(sourceDbPath));

                if (!result.Success)
                {
                    RefreshDbStatus();
                    mainVM.Toast(L10n.Format("导入失败：{0}", "Import failed: {0}", result.ErrorMessage), Controls.Window.ToastType.Error, Controls.Base.IconTypes.IncidentTriangle);
                    return;
                }

                // 在 UI 线程迁入旧版 AppConfig.json 并保存，以便 ThemeServicer 安全刷新资源字典
                bool configImported = LegacyTaiImporter.TryMigrateLegacyConfig(sourceDbPath, config);
                if (configImported)
                {
                    appConfig.Save();
                }

                await Task.Run(() =>
                {
                    _categorys?.Load();
                    _appData?.Load();
                    _focusData?.InvalidateCache();
                });

                Core.Librarys.Image.Imager.ClearFailedCache();
                InitFocusSettings();
                InitDataSettings();
                RefreshDbStatus();
                IsShowingLegacyCandidates = false;
                LegacyCandidates.Clear();
                LegacyImportHintText = GetDefaultLegacyImportHint();

                string summary = L10n.Format("导入完成 · 已升级至 v{0}", "Imported · Upgraded to v{0}", result.SchemaVersion)
                    + (configImported ? L10n.T(" · 已迁入配置", " · Config migrated") : string.Empty)
                    + (result.CopiedIconCount > 0 ? L10n.Format(" · 补充 {0} 个图标", " · {0} icons copied", result.CopiedIconCount) : string.Empty);
                mainVM.Toast(summary, Controls.Window.ToastType.Success);
            }
            catch (Exception ex)
            {
                RefreshDbStatus();
                Logger.Error("Import legacy database failed: " + ex);
                mainVM.Toast(L10n.T("导入旧版数据库失败", "Legacy database import failed"), Controls.Window.ToastType.Error, Controls.Base.IconTypes.IncidentTriangle);
            }
            finally
            {
                IsDbMaintaining = false;
            }
        }

        private void OnExportData(object obj)
        {
            try
            {
                FolderBrowserDialog dialog = new FolderBrowserDialog();
                dialog.Description = L10n.T("请选择导出位置", "Select Export Destination");
                if (dialog.ShowDialog() == DialogResult.OK)
                {
                    data.ExportToExcel(dialog.SelectedPath, ExportDataStartMonthDate, ExportDataEndMonthDate);
                    _webData.Export(dialog.SelectedPath, ExportDataStartMonthDate, ExportDataEndMonthDate);
                    mainVM.Toast(L10n.T("导出数据完成", "Data exported"), Controls.Window.ToastType.Success);
                }
            }
            catch (Exception ec)
            {
                Logger.Error(ec.ToString());
                mainVM.Toast(L10n.T("导出数据失败", "Data export failed"), Controls.Window.ToastType.Error, Controls.Base.IconTypes.IncidentTriangle);
            }
        }

        private void OnOpenDbFolder(object obj)
        {
            string dataDir = Path.GetDirectoryName(TaiDbContext.DbFilePath);
            if (string.IsNullOrWhiteSpace(dataDir))
            {
                dataDir = Path.Combine(FileHelper.GetRootDirectory(), "Data");
            }
            OpenDirectoryInExplorer(dataDir, L10n.T("打开数据库文件夹失败", "Failed to open database folder"));
        }

        private void OnOpenBackupFolder(object obj)
        {
            string dataDir = Path.GetDirectoryName(TaiDbContext.DbFilePath);
            if (string.IsNullOrWhiteSpace(dataDir))
            {
                dataDir = Path.Combine(FileHelper.GetRootDirectory(), "Data");
            }
            string backupDir = Path.Combine(dataDir, "backup");
            OpenDirectoryInExplorer(backupDir, L10n.T("打开备份文件夹失败", "Failed to open backup folder"));
        }

        private void OpenDirectoryInExplorer(string dirPath, string errorToast)
        {
            try
            {
                if (!Directory.Exists(dirPath))
                {
                    Directory.CreateDirectory(dirPath);
                }
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = $"\"{dirPath}\"",
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                Logger.Error(ex.ToString());
                mainVM.Toast(errorToast, Controls.Window.ToastType.Error, Controls.Base.IconTypes.IncidentTriangle);
            }
        }
    }
}
