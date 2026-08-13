using System.Linq.Expressions;

namespace DotnetWebapiPostgres.Interfaces
{
    /// <summary>
    /// 提供實體存取與欄位異動日誌的泛型 Repository。
    /// </summary>
    public interface IRepositoryService<TEntity, TChangeLog, TChangeLogDetail>
        where TEntity : class
        where TChangeLog : class, IChangeLogWithDetails<TChangeLogDetail>, new()
        where TChangeLogDetail : class, IChangeLogDetailInterface, new()
    {
        Task<TEntity?> GetDataWithIdAsync(object[] id, bool asNoTracking = false);

        Task SaveSingleDataAsync(TEntity entity, string editorName);

        Task SaveMultipleDataAsync(List<TEntity> entities, string editorName);

        Task DeleteSingleDataAsync(object[] id, string editorName);

        /// <summary>
        /// 為已由外部流程保存的新增實體建立 Create 異動日誌。
        /// </summary>
        Task CreateChangeLogAsync(TEntity entity, string editorName);

        Task<List<TEntity>> GetAllDataAsync();

        Task<(List<TEntity>, int)> FindDataAsync(
            int currentPage,
            int pageSize,
            string? querySearch,
            Expression<Func<TEntity, bool>>? predicate,
            List<(string, bool)> sortColumns,
            params Expression<Func<TEntity, object>>[] includes);
    }
}
