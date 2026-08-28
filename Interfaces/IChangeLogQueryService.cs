using DotnetWebapiPostgres.DTOs.Responses.ChangeLog;

namespace DotnetWebapiPostgres.Interfaces
{
    /// <summary>
    /// 依 EntityId（含複合主鍵）查詢異動歷史。
    /// </summary>
    public interface IChangeLogQueryService
    {
        /// <summary>
        /// 取得指定 Entity 的異動歷史。
        /// </summary>
        /// <param name="entityName">Entity 型別名稱（如 "User"、"Table1"、"IdentityUserRole"）。</param>
        /// <param name="entityKey">主鍵值陣列，順序依 EF 主鍵定義，支援複合主鍵。</param>
        Task<ChangeLogHistoryDto> GetHistoryAsync(string entityName, object[] entityKey);
    }
}
