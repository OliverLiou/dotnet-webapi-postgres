using DotnetWebapiPostgres.Interfaces;

namespace DotnetWebapiPostgres.Models.EntityLogs
{
    /// <summary>
    /// 異動操作的共用中繼資料。
    /// </summary>
    public class ChangeLog : IChangeLogInterface
    {
        public string Action { get; set; } = string.Empty;

        public DateTime ExecuteTime { get; set; }

        public string EditorName { get; set; } = string.Empty;
    }
}
