using System;

namespace Core.Models.Data
{
    public class LegacyDbCandidate
    {
        public string DbPath { get; set; }
        public string SourceTag { get; set; }
        public long FileSizeBytes { get; set; }
        public string FileSizeText { get; set; }
        public DateTime LastWriteTime { get; set; }
        public string LastWriteTimeText { get; set; }
        public bool HasAppConfig { get; set; }
        public bool HasAppIcons { get; set; }
        public string ExtraInfoText { get; set; }
    }

    public class LegacyImportResult
    {
        public bool Success { get; set; }
        public string ErrorMessage { get; set; }
        public int SchemaVersion { get; set; }
        public bool ConfigImported { get; set; }
        public int CopiedIconCount { get; set; }
        public string SourceDbPath { get; set; }
    }
}
