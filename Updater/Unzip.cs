using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Updater
{
    public class Unzip
    {
        /// <summary>
        /// 忽略的文件列表
        /// </summary>
        static readonly string[] IgnoreFiles = { };
        public static bool ExtractZipFile(string zipPath, string extractPath)
        {
            try
            {
                if (!extractPath.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
                    extractPath += Path.DirectorySeparatorChar;

                using (ZipArchive archive = ZipFile.OpenRead(zipPath))
                {
                    string commonRootPrefix = DetectCommonRootPrefix(archive);

                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        string relativeName = entry.FullName;
                        if (!string.IsNullOrEmpty(commonRootPrefix)
                            && relativeName.StartsWith(commonRootPrefix, StringComparison.OrdinalIgnoreCase))
                        {
                            relativeName = relativeName.Substring(commonRootPrefix.Length);
                        }
                        if (string.IsNullOrEmpty(relativeName))
                        {
                            continue;
                        }

                        if (!IsIgnoreFile(relativeName))
                        {
                            string destinationPath = Path.GetFullPath(Path.Combine(extractPath, relativeName));
                            if (!IsDir(destinationPath) && !string.IsNullOrEmpty(entry.Name))
                            {
                                string dir = Path.GetDirectoryName(destinationPath);
                                if (!Directory.Exists(dir))
                                {
                                    Directory.CreateDirectory(dir);
                                }

                                if (File.Exists(destinationPath))
                                {
                                    File.Delete(destinationPath);
                                }
                                Debug.WriteLine($"抽取：{destinationPath}");
                                if (destinationPath.StartsWith(extractPath, StringComparison.Ordinal))
                                    entry.ExtractToFile(destinationPath);
                            }
                            else
                            {
                                Directory.CreateDirectory(destinationPath);
                            }
                        }
                    }
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        private static string DetectCommonRootPrefix(ZipArchive archive)
        {
            string prefix = null;
            foreach (ZipArchiveEntry entry in archive.Entries)
            {
                string norm = (entry.FullName ?? string.Empty).Replace('\\', '/');
                int slash = norm.IndexOf('/');
                if (slash <= 0)
                {
                    return string.Empty;
                }
                string candidate = norm.Substring(0, slash + 1);
                if (prefix == null)
                {
                    prefix = candidate;
                }
                else if (!string.Equals(prefix, candidate, StringComparison.OrdinalIgnoreCase))
                {
                    return string.Empty;
                }
            }
            return prefix ?? string.Empty;
        }

        /// <summary>
        /// 指示文件是否是忽略的
        /// </summary>
        /// <param name="fileName"></param>
        /// <returns></returns>
        static bool IsIgnoreFile(string fileName)
        {
            return (Array.IndexOf(IgnoreFiles, fileName) != -1);
        }
        /// <summary>
        /// 指示路径是否是目录
        /// </summary>
        /// <param name="path"></param>
        /// <returns></returns>
        static bool IsDir(string path)
        {
            return (path.Last() == '\\');
        }
    }
}
