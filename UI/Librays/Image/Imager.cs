using System;
using System.Collections.Concurrent;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Resources;

namespace Core.Librarys.Image
{
    public class Imager
    {
        private const string DefaultIconUri = "pack://application:,,,/Tai;component/Resources/Icons/defaultIcon.png";
        private static readonly ConcurrentDictionary<string, BitmapImage> _cache = new ConcurrentDictionary<string, BitmapImage>(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, BitmapImage> _defaultIconCache = new ConcurrentDictionary<string, BitmapImage>(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, byte> _failedCache = new ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);

        public static BitmapImage Load(string filePath, string defaultPath = DefaultIconUri)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                return GetDefaultIcon(defaultPath);
            }

            string cacheKey = NormalizePath(filePath);
            if (_cache.TryGetValue(cacheKey, out BitmapImage cached))
            {
                return cached;
            }
            if (_failedCache.ContainsKey(cacheKey))
            {
                return GetDefaultIcon(defaultPath);
            }

            try
            {
                BitmapImage bitmap = null;
                if (cacheKey.IndexOf("pack://", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    StreamResourceInfo info = Application.GetResourceStream(new Uri(cacheKey, UriKind.RelativeOrAbsolute));
                    if (info != null)
                    {
                        using (var st = info.Stream)
                        {
                            bitmap = DecodeFromStream(st);
                        }
                    }
                }
                else
                {
                    if (!File.Exists(cacheKey))
                    {
                        RecordFailed(cacheKey);
                        return GetDefaultIcon(defaultPath);
                    }

                    var fileInfo = new FileInfo(cacheKey);
                    if (fileInfo.Length == 0)
                    {
                        RecordFailed(cacheKey);
                        return GetDefaultIcon(defaultPath);
                    }

                    byte[] imageData = File.ReadAllBytes(cacheKey);
                    using (var ms = new MemoryStream(imageData))
                    {
                        bitmap = DecodeFromStream(ms);
                    }
                }

                if (bitmap == null)
                {
                    RecordFailed(cacheKey);
                    return GetDefaultIcon(defaultPath);
                }

                if (_cache.Count > 512)
                {
                    _cache.Clear();
                }
                _cache[cacheKey] = bitmap;
                return bitmap;
            }
            catch (Exception ec)
            {
                if (RecordFailed(cacheKey))
                {
                    Logger.Error("无法读取图片：" + filePath + "。" + ec.Message);
                }
                return GetDefaultIcon(defaultPath);
            }
        }

        public static void ClearFailedCache()
        {
            _failedCache.Clear();
        }

        private static bool RecordFailed(string cacheKey)
        {
            if (_failedCache.Count > 512)
            {
                _failedCache.Clear();
            }
            return _failedCache.TryAdd(cacheKey, 1);
        }

        private static string NormalizePath(string filePath)
        {
            if (filePath.IndexOf("pack://", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return filePath;
            }
            if (filePath.IndexOf(":", StringComparison.Ordinal) == -1)
            {
                return Path.GetFullPath(Path.Combine(FileHelper.GetRootDirectory(), filePath));
            }
            return filePath;
        }

        private static BitmapImage DecodeFromStream(Stream stream)
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.DecodePixelWidth = 64;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }

        private static BitmapImage GetDefaultIcon(string defaultPath)
        {
            string key = string.IsNullOrWhiteSpace(defaultPath) ? DefaultIconUri : defaultPath;
            return _defaultIconCache.GetOrAdd(key, uri =>
            {
                try
                {
                    StreamResourceInfo info = Application.GetResourceStream(new Uri(uri, UriKind.RelativeOrAbsolute));
                    if (info != null)
                    {
                        using (var st = info.Stream)
                        {
                            return DecodeFromStream(st);
                        }
                    }
                }
                catch
                {
                }
                return null;
            });
        }
    }
}
