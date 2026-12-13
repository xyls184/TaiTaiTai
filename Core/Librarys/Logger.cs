using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Reflection;
using System.Text;
using System.Timers;
using System.Windows.Forms;
using Timer = System.Timers.Timer;

namespace Core.Librarys
{
    public static class Logger
    {
        private const int threshold = 50;

        private static readonly object queueLock = new object();
        private static readonly object writeLock = new object();

        private static readonly List<string> loggers = new List<string>();
        private static readonly Timer flushTimer;

        static Logger()
        {
            flushTimer = new Timer(5 * 60 * 1000)
            {
                AutoReset = true
            };
            flushTimer.Elapsed += (s, e) => Save(true);
            flushTimer.Start();
        }

        private enum LogLevel
        {
            Info,
            Warn,
            Error,
        }

        public static void Info(string message, [CallerLineNumber] int callerLineNumber = -1, [CallerFilePath] string callerFilePath = null, [CallerMemberName] string callerMemberName = null)
        {
            AppendLog(LogLevel.Info, message, callerLineNumber, callerFilePath, callerMemberName);
        }

        public static void Warn(string message, [CallerLineNumber] int callerLineNumber = -1, [CallerFilePath] string callerFilePath = null, [CallerMemberName] string callerMemberName = null)
        {
            AppendLog(LogLevel.Warn, message, callerLineNumber, callerFilePath, callerMemberName);
        }

        public static void Error(string message, [CallerLineNumber] int callerLineNumber = -1, [CallerFilePath] string callerFilePath = null, [CallerMemberName] string callerMemberName = null)
        {
            AppendLog(LogLevel.Error, message, callerLineNumber, callerFilePath, callerMemberName);
        }

        private static void AppendLog(LogLevel level, string message, int callerLineNumber, string callerFilePath, string callerMemberName)
        {
            message = message + "\r\nLine:" + callerLineNumber + ",File:" + callerFilePath + ",name:" + callerMemberName;
            string formatted = Fromat(level, message);
            lock (queueLock)
            {
                loggers.Add(formatted);
            }
        }

        private static string Fromat(LogLevel logLevel, string message)
        {
            message = HandleMessage(message);
            string logText = $"[{logLevel}] {DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")}\r\n{message}\r\n------------------------\r\n\r\n";
            Debug.WriteLine(logText);
            return logText;
        }

        /// <summary>
        /// 将log写入文件
        /// </summary>
        /// <param name="isNow">是否强制立即写入</param>
        public static void Save(bool isNow = false)
        {
            string batch;
            lock (queueLock)
            {
                if ((!isNow && loggers.Count < threshold) || loggers.Count == 0)
                {
                    return;
                }
                batch = string.Join(string.Empty, loggers);
                loggers.Clear();
            }

            if (string.IsNullOrEmpty(batch))
            {
                return;
            }

            if (!Write(batch))
            {
                lock (queueLock)
                {
                    if (loggers.Count < 500)
                    {
                        loggers.Insert(0, batch);
                    }
                }
            }
        }

        public static void CleanOldLogs(int retainDays = 14)
        {
            if (retainDays <= 0) return;

            try
            {
                string logDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Log");
                if (!Directory.Exists(logDir))
                {
                    return;
                }

                DateTime cutoff = DateTime.Now.Date.AddDays(-retainDays);
                foreach (string file in Directory.EnumerateFiles(logDir, "*.log"))
                {
                    try
                    {
                        string stem = Path.GetFileNameWithoutExtension(file);
                        bool isExpired = DateTime.TryParseExact(stem, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime parsedDate)
                            ? parsedDate < cutoff
                            : File.GetLastWriteTime(file) < cutoff;
                        if (isExpired)
                        {
                            File.Delete(file);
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

        private static bool Write(string log_)
        {
            try
            {
                lock (writeLock)
                {
                    string loggerName = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                                 "Log", DateTime.Now.ToString("yyyy-MM-dd") + ".log");
                    string dir = Path.GetDirectoryName(loggerName);
                    if (!Directory.Exists(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }

                    if (!File.Exists(loggerName))
                    {
                        List<string> clientInfo = new List<string>(5);

                        //  记录客户端信息
                        clientInfo.Add(FromatItem("Core Version", Assembly.GetExecutingAssembly().GetName().Version.ToString()));
                        clientInfo.Add(FromatItem("OS Name", SystemCommon.GetWindowsVersionName()));
                        clientInfo.Add(FromatItem("Computer Type", GetComputerType()));
                        clientInfo.Add(FromatItem("Screen", GetScreenSize()));
                        clientInfo.Add("\r\n++++++++++++++++++++++++++++++++++++++++++++++++++\r\n\r\n");

                        File.WriteAllText(loggerName, string.Join("\r\n", clientInfo), Encoding.UTF8);
                    }
                    File.AppendAllText(loggerName, log_, Encoding.UTF8);
                }
                return true;
            }
            catch (Exception ec)
            {
                Debug.WriteLine("Logger.Write failed: " + ec.Message);
                return false;
            }
        }


        private static string GetScreenSize()
        {
            return SystemInformation.VirtualScreen.Width + "*" + SystemInformation.VirtualScreen.Height;
        }

        /// <summary>
        /// 获取电脑设备类型
        /// </summary>
        /// <returns>Desktop台式机，Laptop笔记本</returns>
        private static string GetComputerType()
        {
            if (SystemInformation.PowerStatus.BatteryChargeStatus == BatteryChargeStatus.NoSystemBattery)
            {
                return "Desktop";
            }
            else
            {
                return "Laptop";
            }
        }
        private static string FromatItem(string name, string text)
        {
            return $"{name}:{text}";
        }

        private static string HandleMessage(string message)
        {
            if (string.IsNullOrEmpty(message)) return string.Empty;
            message = message.Replace("\\u", "\\\\u");
            return message;
        }
    }
}
