using Core.Enums;
using Core.Event;
using Core.Librarys;
using Core.Models.Config;
using Core.Servicers.Interfaces;
using Microsoft.Win32;
using System;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Core.Servicers.Instances
{
    public class Sleepdiscover : ISleepdiscover
    {
        public event SleepdiscoverEventHandler SleepStatusChanged;
        public DateTime LastInputTime { get; private set; } = DateTime.Now;

        private readonly IAppConfig _appConfig;
        private DispatcherTimer timer;
        private SleepStatus status = SleepStatus.Wake;
        private bool _isRunning = false;
        private int _currentIntervalMinutes = -1;

        /// <summary>
        /// 播放声音防休眠开始时间
        /// </summary>
        private DateTime playSoundStartTime;

        // 仅在睡眠期间挂载的全局唤醒钩子（清醒期间零钩子开销）
        private readonly Win32API.LowLevelKeyboardProc keyboardProc;
        private IntPtr hookKeyboardID = IntPtr.Zero;
        private readonly Win32API.LowLevelKeyboardProc mouseProc;
        private IntPtr hookMouseID = IntPtr.Zero;

        public Sleepdiscover(IAppConfig appConfig)
        {
            _appConfig = appConfig;
            _appConfig.ConfigChanged += AppConfig_ConfigChanged;

            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            SystemEvents.SessionSwitch += SystemEvents_SessionSwitch;

            keyboardProc = HookCallback;
            mouseProc = HookMouseCallback;
        }

        private void AppConfig_ConfigChanged(ConfigModel oldConfig, ConfigModel newConfig)
        {
            if (!_isRunning || newConfig?.Behavior == null)
            {
                return;
            }

            int nextInterval = newConfig.Behavior.GetSleepCheckMinutes();
            if (nextInterval != _currentIntervalMinutes && status == SleepStatus.Wake && newConfig.Behavior.IsSleepWatch)
            {
                StartTimer(nextInterval);
            }
        }

        public void Start()
        {
            _isRunning = true;
            LastInputTime = DateTime.Now;
            playSoundStartTime = DateTime.MinValue;

            if (status == SleepStatus.Wake)
            {
                StartTimer(GetCheckIntervalMinutes());
            }
        }

        public void Stop()
        {
            _isRunning = false;
            StopTimer();
            UninstallWakeHooks();
        }

        private int GetCheckIntervalMinutes()
        {
            var cfg = _appConfig?.GetConfig();
            return cfg?.Behavior != null ? cfg.Behavior.GetSleepCheckMinutes() : 5;
        }

        private int GetIdleThresholdMinutes()
        {
            var cfg = _appConfig?.GetConfig();
            return cfg?.Behavior != null ? cfg.Behavior.GetSleepIdleMinutes() : 5;
        }

        private int GetAudioMode()
        {
            var cfg = _appConfig?.GetConfig();
            return cfg?.Behavior != null ? cfg.Behavior.SleepAudioMode : 0;
        }

        private void StartTimer(int intervalMinutes)
        {
            StopTimer();
            _currentIntervalMinutes = Math.Max(1, intervalMinutes);
            timer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMinutes(_currentIntervalMinutes)
            };
            timer.Tick += Timer_Tick;
            timer.Start();
        }

        private void StopTimer()
        {
            if (timer != null)
            {
                timer.Tick -= Timer_Tick;
                timer.Stop();
                timer = null;
            }
        }

        private void InstallWakeHooks()
        {
            if (hookMouseID == IntPtr.Zero)
            {
                hookMouseID = Win32API.SetMouseHook(mouseProc);
            }
            if (hookKeyboardID == IntPtr.Zero)
            {
                hookKeyboardID = Win32API.SetKeyboardHook(keyboardProc);
            }
        }

        private void UninstallWakeHooks()
        {
            if (hookMouseID != IntPtr.Zero)
            {
                Win32API.UnhookWindowsHookEx(hookMouseID);
                hookMouseID = IntPtr.Zero;
            }
            if (hookKeyboardID != IntPtr.Zero)
            {
                Win32API.UnhookWindowsHookEx(hookKeyboardID);
                hookKeyboardID = IntPtr.Zero;
            }
        }

        private void SystemEvents_SessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (!_isRunning)
            {
                return;
            }

            if (e.Reason == SessionSwitchReason.SessionLock
                || e.Reason == SessionSwitchReason.RemoteDisconnect
                || e.Reason == SessionSwitchReason.ConsoleDisconnect)
            {
                if (status == SleepStatus.Wake)
                {
                    Logger.Info($"会话锁定或断开({e.Reason})，进入睡眠");
                    Sleep(DateTime.Now);
                }
            }
            else if (e.Reason == SessionSwitchReason.SessionUnlock)
            {
                if (status == SleepStatus.Sleep)
                {
                    Logger.Info("会话解锁，唤醒");
                    Wake();
                }
            }
        }

        private IntPtr HookMouseCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && status == SleepStatus.Sleep)
            {
                if (wParam == (IntPtr)Win32API.WM_LBUTTONUP
                    || wParam == (IntPtr)Win32API.WM_LBUTTONDBLCLK
                    || wParam == (IntPtr)Win32API.WM_WHEEL)
                {
                    Logger.Info("鼠标唤醒");
                    Wake();
                }
            }

            return Win32API.CallNextHookEx(hookMouseID, nCode, wParam, lParam);
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && status == SleepStatus.Sleep && wParam == (IntPtr)Win32API.WM_KEYDOWN)
            {
                Logger.Info("键盘唤醒");
                Wake();
            }

            return Win32API.CallNextHookEx(hookKeyboardID, nCode, wParam, lParam);
        }

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (!_isRunning)
            {
                return;
            }

            switch (e.Mode)
            {
                case PowerModes.Suspend:
                    if (status == SleepStatus.Wake)
                    {
                        Logger.Info("设备已休眠");
                        Sleep(DateTime.Now);
                    }
                    break;
                case PowerModes.Resume:
                    if (status == SleepStatus.Sleep)
                    {
                        Logger.Info("设备已恢复");
                        Wake();
                    }
                    break;
            }
        }

        private async Task<bool> ShouldKeepAwakeByAudioAsync()
        {
            int audioMode = GetAudioMode();
            if (audioMode == 2)
            {
                return false;
            }
            if (audioMode == 0 && !Win32API.IsForegroundWindowFullscreen())
            {
                return false;
            }

            if (Win32API.IsWindowsPlayingSound())
            {
                return true;
            }

            await Task.Delay(300).ConfigureAwait(false);
            return Win32API.IsWindowsPlayingSound();
        }

        private async void Timer_Tick(object sender, EventArgs e)
        {
            if (!_isRunning || status != SleepStatus.Wake)
            {
                return;
            }

            StopTimer();

            TimeSpan idle = Win32API.GetLastInputIdleTimeSpan();
            DateTime now = DateTime.Now;
            DateTime lastInput = now - idle;
            int idleMinutes = GetIdleThresholdMinutes();

            if (idle.TotalMinutes < idleMinutes)
            {
                LastInputTime = lastInput;
                playSoundStartTime = DateTime.MinValue;
                if (_isRunning && status == SleepStatus.Wake)
                {
                    StartTimer(GetCheckIntervalMinutes());
                }
                return;
            }

            bool keepByAudio = await ShouldKeepAwakeByAudioAsync();
            if (!_isRunning || status != SleepStatus.Wake)
            {
                return;
            }

            if (keepByAudio)
            {
                if (playSoundStartTime == DateTime.MinValue)
                {
                    playSoundStartTime = DateTime.Now;
                }

                if ((DateTime.Now - playSoundStartTime).TotalHours < 2.0)
                {
                    StartTimer(GetCheckIntervalMinutes());
                    return;
                }

                playSoundStartTime = DateTime.MinValue;
            }

            Logger.Info($"键鼠无操作已达 {idle.TotalMinutes:F1} 分钟，进入睡眠（最后操作时间：{lastInput:HH:mm:ss}）");
            Sleep(lastInput);
        }

        private void Sleep(DateTime effectiveSleepTime)
        {
            if (status == SleepStatus.Sleep)
            {
                return;
            }

            DateTime now = DateTime.Now;
            LastInputTime = effectiveSleepTime <= now ? effectiveSleepTime : now;

            StopTimer();
            status = SleepStatus.Sleep;
            InstallWakeHooks();

            SleepStatusChanged?.Invoke(status);
        }

        private void Wake()
        {
            if (status == SleepStatus.Wake)
            {
                return;
            }

            try
            {
                status = SleepStatus.Wake;
                UninstallWakeHooks();

                playSoundStartTime = DateTime.MinValue;
                LastInputTime = DateTime.Now;

                if (_isRunning)
                {
                    StartTimer(GetCheckIntervalMinutes());
                }

                SleepStatusChanged?.Invoke(status);
            }
            catch (Exception e)
            {
                Logger.Error(e.ToString());
            }
        }
    }
}
