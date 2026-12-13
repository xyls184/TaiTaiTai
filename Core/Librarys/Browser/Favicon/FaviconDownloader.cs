using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace Core.Librarys.Browser.Favicon
{
    public class FaviconDownloader
    {
        private static readonly HttpClient _httpClient;
        private static readonly ConcurrentDictionary<string, DateTime> _failedUrls = new ConcurrentDictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        private static readonly TimeSpan FailedRetryTtl = TimeSpan.FromHours(6);
        private static readonly char[] InvalidFileChars = Path.GetInvalidFileNameChars();

        static FaviconDownloader()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
            }
            catch
            {
            }

            var handler = new HttpClientHandler
            {
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
                AllowAutoRedirect = true
            };
            _httpClient = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(8)
            };
            _httpClient.DefaultRequestHeaders.TryAddWithoutValidation(
                "User-Agent",
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
        }

        public static string BuildSafeFileName(string domain)
        {
            string normalized = (domain ?? string.Empty).Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(normalized))
            {
                return "unknown.ico";
            }

            var sb = new StringBuilder(normalized.Length);
            foreach (char c in normalized)
            {
                if (Array.IndexOf(InvalidFileChars, c) >= 0 || char.IsWhiteSpace(c))
                {
                    sb.Append('_');
                }
                else
                {
                    sb.Append(c);
                }
            }

            string clean = sb.ToString().Trim('.');
            if (string.IsNullOrEmpty(clean))
            {
                clean = ComputeShortHash(normalized);
            }
            else if (clean.Length > 56)
            {
                clean = clean.Substring(0, 47) + "_" + ComputeShortHash(normalized);
            }

            return clean + ".ico";
        }

        /// <summary>
        /// 下载或解码网站图标，返回相对于程序根目录的相对路径（如 WebFavicons\github.com.ico）；失败返回空串
        /// </summary>
        public static async Task<string> DownloadAsync(string url_, string saveName_)
        {
            if (string.IsNullOrWhiteSpace(url_) || string.IsNullOrWhiteSpace(saveName_))
            {
                return string.Empty;
            }

            string rootDir = FileHelper.GetRootDirectory();
            string relativePath = Path.Combine("WebFavicons", saveName_);
            string savePath = Path.Combine(rootDir, relativePath);
            string dir = Path.GetDirectoryName(savePath);

            try
            {
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                if (File.Exists(savePath))
                {
                    if (new FileInfo(savePath).Length >= 16)
                    {
                        return relativePath;
                    }
                    try
                    {
                        File.Delete(savePath);
                    }
                    catch
                    {
                    }
                }

                string trimmedUrl = url_.Trim();
                if (IsNegativeCached(trimmedUrl))
                {
                    return string.Empty;
                }

                byte[] bytes = null;
                if (trimmedUrl.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                {
                    if (trimmedUrl.StartsWith("data:image/svg+xml", StringComparison.OrdinalIgnoreCase))
                    {
                        RecordFailure(trimmedUrl);
                        return string.Empty;
                    }
                    bytes = TryDecodeDataUri(trimmedUrl);
                }
                else
                {
                    if (!Uri.TryCreate(trimmedUrl, UriKind.Absolute, out Uri uri)
                        || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                    {
                        return string.Empty;
                    }

                    if (uri.AbsolutePath.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
                    {
                        RecordFailure(trimmedUrl);
                        return string.Empty;
                    }

                    using (var response = await _httpClient.GetAsync(uri).ConfigureAwait(false))
                    {
                        if (!response.IsSuccessStatusCode)
                        {
                            RecordFailure(trimmedUrl);
                            return string.Empty;
                        }

                        string mediaType = response.Content.Headers.ContentType?.MediaType;
                        if (!string.IsNullOrEmpty(mediaType)
                            && (mediaType.IndexOf("svg", StringComparison.OrdinalIgnoreCase) >= 0
                                || mediaType.StartsWith("text/", StringComparison.OrdinalIgnoreCase)))
                        {
                            RecordFailure(trimmedUrl);
                            return string.Empty;
                        }

                        bytes = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                    }
                }

                if (!IsValidRasterImage(bytes))
                {
                    RecordFailure(trimmedUrl);
                    return string.Empty;
                }

                string tempPath = savePath + ".tmp";
                File.WriteAllBytes(tempPath, bytes);
                if (File.Exists(savePath))
                {
                    File.Delete(savePath);
                }
                File.Move(tempPath, savePath);
                return relativePath;
            }
            catch (Exception e)
            {
                RecordFailure(url_);
                Logger.Warn($"下载图标失败({saveName_}): {e.Message}");
                return string.Empty;
            }
        }

        private static bool IsNegativeCached(string url)
        {
            if (_failedUrls.TryGetValue(url, out DateTime failedUtc))
            {
                if (DateTime.UtcNow - failedUtc < FailedRetryTtl)
                {
                    return true;
                }
                _failedUrls.TryRemove(url, out _);
            }
            return false;
        }

        private static void RecordFailure(string url)
        {
            if (string.IsNullOrEmpty(url)) return;
            if (_failedUrls.Count > 1024)
            {
                _failedUrls.Clear();
            }
            _failedUrls[url] = DateTime.UtcNow;
        }

        private static byte[] TryDecodeDataUri(string dataUri)
        {
            int commaIdx = dataUri.IndexOf(',');
            if (commaIdx <= 0 || commaIdx >= dataUri.Length - 1)
            {
                return null;
            }

            string header = dataUri.Substring(0, commaIdx);
            if (header.IndexOf(";base64", StringComparison.OrdinalIgnoreCase) < 0)
            {
                return null;
            }

            string base64 = dataUri.Substring(commaIdx + 1).Trim();
            try
            {
                return Convert.FromBase64String(base64);
            }
            catch
            {
                return null;
            }
        }

        private static bool IsValidRasterImage(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 16 || bytes.Length > 2 * 1024 * 1024)
            {
                return false;
            }

            // PNG: 89 50 4E 47
            if (bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47) return true;
            // ICO: 00 00 01 00 / CUR: 00 00 02 00
            if (bytes[0] == 0x00 && bytes[1] == 0x00 && (bytes[2] == 0x01 || bytes[2] == 0x02) && bytes[3] == 0x00) return true;
            // JPEG: FF D8 FF
            if (bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF) return true;
            // GIF: 47 49 46 38
            if (bytes[0] == 0x47 && bytes[1] == 0x49 && bytes[2] == 0x46 && bytes[3] == 0x38) return true;
            // BMP: 42 4D
            if (bytes[0] == 0x42 && bytes[1] == 0x4D) return true;
            // WebP: RIFF....WEBP
            if (bytes[0] == 0x52 && bytes[1] == 0x49 && bytes[2] == 0x46 && bytes[3] == 0x46
                && bytes[8] == 0x57 && bytes[9] == 0x45 && bytes[10] == 0x42 && bytes[11] == 0x50) return true;

            return false;
        }

        private static string ComputeShortHash(string input)
        {
            using (var md5 = MD5.Create())
            {
                byte[] hash = md5.ComputeHash(Encoding.UTF8.GetBytes(input));
                return BitConverter.ToString(hash, 0, 4).Replace("-", string.Empty).ToLowerInvariant();
            }
        }
    }
}
