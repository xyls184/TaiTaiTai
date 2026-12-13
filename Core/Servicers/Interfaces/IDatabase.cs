using Core.Librarys.SQLite;
using Core.Models.Data;

namespace Core.Servicers.Interfaces
{
    public interface IDatabase
    {
        TaiDbContext GetReaderContext();
        TaiDbContext GetWriterContext();
        void CloseWriter();
        int GetSchemaVersion();
        long GetDatabaseFileSize();
        string BackupDatabase(string targetFilePath = null, int maxAutoBackups = 5);
        DatabaseMaintenanceResult Maintain(bool vacuum = true);
        void CheckpointAndOptimize();
        LegacyImportResult ImportReplaceDatabase(string sourceDbPath);
    }
}
