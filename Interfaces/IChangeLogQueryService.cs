using DotnetWebapiPostgres.DTOs.Responses.ChangeLog;
using DotnetWebapiPostgres.DTOs.Responses.Data;

namespace DotnetWebapiPostgres.Interfaces
{
    /// <summary>
    /// 查詢指定 Entity 的異動紀錄，並補上前端顯示所需的欄位名稱、值型別與外鍵名稱。
    /// </summary>
    public interface IChangeLogQueryService
    {
        /// <summary>
        /// 分頁查詢與指定 Entity 相關的異動事件（依執行時間新到舊）。
        /// </summary>
        /// <typeparam name="TEntity">要查詢的 Entity 型別。</typeparam>
        /// <param name="keyValues">主鍵值，型別須與主鍵屬性一致（例如 int 主鍵傳 int），才能比對到紀錄。</param>
        /// <param name="currentPage">頁碼，從 1 開始。</param>
        /// <param name="pageSize">每頁筆數。</param>
        Task<PagedResult<ChangeLogEventDto>> FindAsync<TEntity>(
            object[] keyValues,
            int currentPage,
            int pageSize)
            where TEntity : class;
    }
}
