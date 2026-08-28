using System.Globalization;
using DotnetWebapiPostgres.Models.EntityLogs;

namespace DotnetWebapiPostgres.Services;

/// <summary>
/// 計算 Entity 前後值的差異明細。純邏輯、不依賴資料庫。
/// </summary>
public sealed class ChangeLogDiffService
{
    /// <summary>
    /// 計算指定欄位的前後差異。
    /// </summary>
    /// <typeparam name="TEntity">Entity 型別。</typeparam>
    /// <param name="oldEntity">異動前的資料；Create 時為 null。</param>
    /// <param name="newEntity">異動後的資料；Delete 時可為 null。</param>
    /// <param name="trackedFields">要追蹤的欄位定義。</param>
    /// <param name="isDelete">是否為刪除操作，刪除時 NewValue 一律為 null。</param>
    /// <param name="includeAllFields">是否納入所有欄位（Create/Delete 用），否則只納入有變化的欄位。</param>
    public List<ChangeLogDetail> ComputeDiff<TEntity>(
        TEntity? oldEntity,
        TEntity? newEntity,
        IReadOnlyList<TrackedField<TEntity>> trackedFields,
        bool isDelete,
        bool includeAllFields)
    {
        var details = new List<ChangeLogDetail>();

        foreach (var field in trackedFields)
        {
            var oldValue = oldEntity == null ? null : field.ValueSelector(oldEntity);
            var newValue = isDelete || newEntity == null ? null : field.ValueSelector(newEntity);

            if (!includeAllFields && Equals(oldValue, newValue))
            {
                continue;
            }

            details.Add(new ChangeLogDetail
            {
                FieldName = field.FieldName,
                OldValue = FormatValue(oldValue),
                NewValue = FormatValue(newValue)
            });
        }

        return details;
    }

    /// <summary>
    /// 將值序列化為可比對的 string 表示。
    /// </summary>
    public static string? FormatValue(object? value) =>
        value switch
        {
            null => null,
            DateTime dateTime => dateTime.ToString("O", CultureInfo.InvariantCulture),
            DateTimeOffset dateTimeOffset => dateTimeOffset.ToString("O", CultureInfo.InvariantCulture),
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString()
        };
}

/// <summary>
/// 單一追蹤欄位的名稱與取值委派。
/// </summary>
public sealed record TrackedField<TEntity>(string FieldName, Func<TEntity, object?> ValueSelector);
