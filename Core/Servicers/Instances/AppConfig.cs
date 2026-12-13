using Core.Event;
using Core.Librarys;
using Core.Models.Config;
using Core.Servicers.Interfaces;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace Core.Servicers.Instances
{
    public class AppConfig : IAppConfig
    {
        private readonly string fileName;
        private readonly object _saveLock = new object();
        private ConfigModel config;

        public event AppConfigEventHandler ConfigChanged;
        private ConfigModel oldConfig;

        public AppConfig()
        {
            fileName = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                "Data",
                "AppConfig.json");
        }
        public void Load()
        {
            string configText = string.Empty;
            try
            {
                if (File.Exists(fileName))
                {
                    configText = File.ReadAllText(fileName);
                    config = JsonConvert.DeserializeObject<ConfigModel>(configText);
                }

                if (config == null && File.Exists(fileName + ".bak"))
                {
                    configText = File.ReadAllText(fileName + ".bak");
                    config = JsonConvert.DeserializeObject<ConfigModel>(configText);
                    if (config != null)
                    {
                        Save();
                    }
                }

                if (config == null)
                {
                    //  创建基础配置
                    CreateDefaultConfig();
                    Save();
                }

                CopyToOldConfig();

                CheckOption(config);
            }
            catch (Exception ex) when (ex is JsonSerializationException || ex is JsonReaderException)
            {
                TryRecoverFromBackupOrDefault(ex.Message, configText);
            }
            catch (Exception ex)
            {
                Logger.Error(ex.Message);
                if (config == null)
                {
                    CreateDefaultConfig();
                }
            }
        }

        private void TryRecoverFromBackupOrDefault(string err, string configText)
        {
            string bakPath = fileName + ".bak";
            if (File.Exists(bakPath))
            {
                try
                {
                    string bakText = File.ReadAllText(bakPath);
                    var restored = JsonConvert.DeserializeObject<ConfigModel>(bakText);
                    if (restored != null)
                    {
                        config = restored;
                        CheckOption(config);
                        Save();
                        Logger.Warn($"AppConfig corrupted ({err}); restored from backup.");
                        return;
                    }
                }
                catch
                {
                }
            }

            HandleLoadFail(err, configText);
        }

        private void CopyToOldConfig()
        {
            string configStr = JsonConvert.SerializeObject(config);
            oldConfig = JsonConvert.DeserializeObject<ConfigModel>(configStr);
        }

        private void HandleLoadFail(string err, string configText)
        {
            //  创建基础配置
            CreateDefaultConfig();

            Save();

            Logger.Error(err + "\r\nConfig content: " + configText);
        }
        private void CreateDefaultConfig()
        {
            config = new ConfigModel();
            config.Links = new List<Models.Config.Link.LinkModel>();

            config.General = new GeneralModel();
            config.General.IsStartatboot = false;

            config.Behavior = new BehaviorModel();
            config.Focus = new FocusConfigModel();
        }

        public ConfigModel GetConfig()
        {
            return config;
        }


        public void Save()
        {
            try
            {
                lock (_saveLock)
                {
                    string dir = Path.GetDirectoryName(fileName);
                    if (!Directory.Exists(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }

                    string serialized = JsonConvert.SerializeObject(config);
                    string tmpPath = fileName + ".tmp";
                    string bakPath = fileName + ".bak";
                    File.WriteAllText(tmpPath, serialized, Encoding.UTF8);

                    if (File.Exists(fileName))
                    {
                        File.Replace(tmpPath, fileName, bakPath, true);
                    }
                    else
                    {
                        File.Move(tmpPath, fileName);
                    }
                }

                var prevConfig = oldConfig ?? config;
                CopyToOldConfig();

                ConfigChanged?.Invoke(prevConfig, config);
            }
            catch (Exception ex)
            {
                Logger.Error(ex.ToString());
            }
        }

        private void CheckOption(object obj)
        {
            System.Reflection.PropertyInfo[] properties = obj.GetType().GetProperties(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);

            foreach (System.Reflection.PropertyInfo item in properties)
            {
                string name = item.Name;
                object value = item.GetValue(obj, null);
                if (value == null)
                {
                    //配置项不存在时创建
                    Type[] types = new Type[0];
                    object[] objs = new object[0];

                    ConstructorInfo ctor = item.PropertyType.GetConstructor(types);
                    if (ctor != null)
                    {
                        object instance = ctor.Invoke(objs);
                        item.SetValue(obj, instance);
                    }
                }
            }
        }
    }
}
