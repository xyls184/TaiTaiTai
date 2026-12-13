using Core.Enums;
using Core.Event;
using Core.Models.AppObserver;
using Core.Servicers.Interfaces;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Timers;

namespace Core.Servicers.Instances
{
    public class AppTimerServicer : IAppTimerServicer
    {
        public event AppTimerEventHandler OnAppDurationUpdated;

        private readonly IAppObserver _appObserver;

        private bool _isStart = false;
        private DateTime _startTime = DateTime.MinValue;
        private DateTime _endTime = DateTime.MinValue;
        private string _activeProcess;

        private ConcurrentDictionary<string, AppData> _appData;
        private AppDurationUpdatedEventArgs _lastInvokeEventArgs;

        public struct AppData
        {
            public AppInfo App { get; set; }
            public WindowInfo Window { get; set; }

        }
        public AppTimerServicer(IAppObserver appObserver_)
        {
            _appObserver = appObserver_;

        }

        private void Init()
        {
            _appData = new ConcurrentDictionary<string, AppData>();
            _activeProcess = string.Empty;
        }



        public void Start()
        {
            if (_isStart) { return; }

            Init();

            _isStart = true;
            _appObserver.OnAppActiveChanged += AppObserver_OnAppActiveChanged;
        }


        public void Stop()
        {
            if (!_isStart) { return; }

            _isStart = false;
            StopTimer();
            _appObserver.OnAppActiveChanged -= AppObserver_OnAppActiveChanged;
        }

        private void AppObserver_OnAppActiveChanged(object sender, AppActiveChangedEventArgs e)
        {
            string processName = e.App.Process;
            bool isStatistical = IsStatistical(e.App);

            Debug.WriteLine(processName+ " -> " + _activeProcess);
            if (processName != _activeProcess)
            {
                StopTimer();
                InvokeEvent();

                if (isStatistical)
                {
                    StartTimer();
                }

                _activeProcess = e.App.Type == AppType.SystemComponent ? string.Empty : processName;
            }

            if (isStatistical)
            {
                var data = new AppData()
                {
                    App = e.App,
                    Window = e.Window,
                };
                _appData[processName] = data;
            }
        }

        private void StartTimer()
        {
            _startTime = DateTime.Now;
            _endTime = DateTime.MinValue;
        }

        private void StopTimer()
        {
            _endTime = DateTime.Now;
        }

        private void InvokeEvent()
        {
            var info = GetAppDuration();
            if (info != null)
            {
                if (_lastInvokeEventArgs?.ActiveTime.ToString() != _startTime.ToString() || _lastInvokeEventArgs?.EndTime.ToString() != _endTime.ToString())
                {
                    Debug.WriteLine("【计时更新】" + info);
                    OnAppDurationUpdated?.Invoke(this, info);
                }
                else
                {
                    Debug.WriteLine("【重复！！】" + _lastInvokeEventArgs + "，【now】" + info);
                }
                _lastInvokeEventArgs = info;
            }
        }

        /// <summary>
        /// 判断应用是否需要被统计
        /// </summary>
        /// <param name="app_"></param>
        /// <returns>需要统计时返回 true </returns>
        private bool IsStatistical(AppInfo app_)
        {
            return !string.IsNullOrEmpty(app_.Process) && app_.Type != AppType.SystemComponent && !string.IsNullOrEmpty(app_.ExecutablePath);
        }

        public AppDurationUpdatedEventArgs GetAppDuration()
        {
            return GetAppDuration(null);
        }

        public AppDurationUpdatedEventArgs GetAppDuration(DateTime? overrideEndTime)
        {
            if (string.IsNullOrEmpty(_activeProcess) || !_appData.TryGetValue(_activeProcess, out AppData data))
            {
                return null;
            }

            if (_startTime == DateTime.MinValue)
            {
                return null;
            }

            DateTime effectiveEnd = overrideEndTime ?? (_endTime > _startTime ? _endTime : DateTime.Now);
            DateTime now = DateTime.Now;
            if (effectiveEnd > now)
            {
                effectiveEnd = now;
            }

            if (effectiveEnd <= _startTime)
            {
                return null;
            }

            int duration = (int)Math.Round((effectiveEnd - _startTime).TotalSeconds);
            if (duration > 0)
            {
                return new AppDurationUpdatedEventArgs(duration, data.App, data.Window, _startTime, effectiveEnd);
            }
            return null;
        }
    }
}
