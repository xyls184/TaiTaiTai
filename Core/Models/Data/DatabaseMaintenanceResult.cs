namespace Core.Models.Data
{
    public class DatabaseMaintenanceResult
    {
        public bool Success { get; set; }
        public bool IntegrityOk { get; set; }
        public string IntegrityMessage { get; set; }
        public long SizeBeforeBytes { get; set; }
        public long SizeAfterBytes { get; set; }
        public int SchemaVersion { get; set; }
        public string ErrorMessage { get; set; }
    }
}
