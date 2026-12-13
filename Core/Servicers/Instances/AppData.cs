using Core.Librarys;
using Core.Librarys.SQLite;
using Core.Models;
using Core.Servicers.Interfaces;
using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Diagnostics;
using System.Linq;

namespace Core.Servicers.Instances
{
    public class AppData : IAppData
    {
        private List<AppModel> _apps = new List<AppModel>();

        private readonly IDatabase _databse;
        private readonly object _locker = new object();
        public AppData(IDatabase databse)
        {
            _databse = databse;
        }
        public List<AppModel> GetAllApps()
        {
            lock (_locker)
            {
                return _apps.ToList();
            }
        }

        public void Load()
        {
            Debug.WriteLine("加载app开始");
            using (var db = _databse.GetReaderContext())
            {
                var categoryMap = db.Categorys
                    .AsNoTracking()
                    .ToList()
                    .ToDictionary(c => c.ID, c => c);

                var loaded = db.App
                    .AsNoTracking()
                    .ToList()
                    .Select(m =>
                    {
                        categoryMap.TryGetValue(m.CategoryID, out var category);
                        return new AppModel
                        {
                            ID = m.ID,
                            Category = category,
                            CategoryID = m.CategoryID,
                            Description = m.Description,
                            File = m.File,
                            IconFile = m.IconFile,
                            Name = m.Name,
                            Alias = m.Alias,
                            TotalTime = m.TotalTime
                        };
                    })
                    .ToList();

                lock (_locker)
                {
                    _apps = loaded;
                }
            }
        }

        /// <summary>
        /// 更新app元数据（不覆盖数据库累计总时长 TotalTime，避免内存缓存陈旧值覆盖持久化时长）
        /// </summary>
        public void UpdateApp(AppModel app_)
        {
            if (app_ == null) return;

            try
            {
                using (var db = _databse.GetWriterContext())
                {
                    var app = db.App.FirstOrDefault(c => c.ID == app_.ID);
                    if (app != null)
                    {
                        app.IconFile = app_.IconFile;
                        app.Name = app_.Name;
                        app.Description = app_.Description;
                        app.File = app_.File;
                        app.CategoryID = app_.CategoryID;
                        app.Alias = app_.Alias;
                        db.SaveChanges();

                        lock (_locker)
                        {
                            var cached = _apps.FirstOrDefault(c => c.ID == app_.ID);
                            if (cached != null)
                            {
                                cached.IconFile = app.IconFile;
                                cached.Name = app.Name;
                                cached.Description = app.Description;
                                cached.File = app.File;
                                cached.CategoryID = app.CategoryID;
                                cached.Alias = app.Alias;
                                cached.Category = app_.Category;
                                cached.TotalTime = app.TotalTime;
                            }
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Logger.Error(e.ToString());
            }
        }
        public AppModel GetApp(string name)
        {
            lock (_locker)
            {
                return _apps.FirstOrDefault(m => m.Name == name);
            }
        }
        public AppModel GetApp(int id)
        {
            lock (_locker)
            {
                return _apps.FirstOrDefault(m => m.ID == id);
            }
        }
        public void AddApp(AppModel app)
        {
            if (app == null || string.IsNullOrEmpty(app.Name))
            {
                return;
            }

            lock (_locker)
            {
                if (_apps.Any(m => m.Name == app.Name))
                {
                    return;
                }
            }

            try
            {
                AppModel addedOrExisting = null;
                using (var db = _databse.GetWriterContext())
                {
                    var existing = db.App.FirstOrDefault(m => m.Name == app.Name);
                    if (existing != null)
                    {
                        addedOrExisting = existing;
                    }
                    else
                    {
                        var r = db.App.Add(app);
                        int res = db.SaveChanges();
                        if (res > 0)
                        {
                            Debug.WriteLine("add done!" + r.ID);
                            addedOrExisting = app;
                        }
                    }
                }

                if (addedOrExisting != null)
                {
                    lock (_locker)
                    {
                        if (!_apps.Any(m => m.Name == addedOrExisting.Name))
                        {
                            _apps.Add(addedOrExisting);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Logger.Error(e.ToString());
            }
        }


        public List<AppModel> GetAppsByCategoryID(int categoryID)
        {
            lock (_locker)
            {
                return _apps.Where(m => m.CategoryID == categoryID).ToList();
            }
        }
    }
}
