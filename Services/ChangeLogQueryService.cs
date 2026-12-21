using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;
using DotnetWebapiPostgres.DTOs.Responses.ChangeLog;
using DotnetWebapiPostgres.DTOs.Responses.Data;
using DotnetWebapiPostgres.Interfaces;
using DotnetWebapiPostgres.Models.Context;
using DotnetWebapiPostgres.Models.EntityLogs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace DotnetWebapiPostgres.Services;

/// <summary>
/// 讀取異動紀錄時，依 EF Model 補上顯示資訊。顯示資訊不寫入紀錄，所以修改 Entity 的設定後，舊紀錄也會跟著更新：
/// <list type="bullet">
/// <item>欄位與資料表名稱：EF 的 Comment（[Comment] 或 HasComment），未設定時用屬性／類別名稱。</item>
/// <item>不顯示的欄位：標記 [SkipChangeLog] 的屬性。</item>
/// <item>外鍵：主表類別上 [DisplayColumn] 指定的欄位值，查不到時用原始鍵值。</item>
/// </list>
/// </summary>
public sealed class ChangeLogQueryService(
    TemplateContext context,
    IRepositoryService<ChangeLog> changeLogRepository,
    IAvatarUrlBuilder avatarUrlBuilder) : IChangeLogQueryService
{
    private static readonly HashSet<Type> NumberTypes =
    [
        typeof(byte), typeof(sbyte), typeof(short), typeof(ushort),
        typeof(int), typeof(uint), typeof(long), typeof(ulong),
        typeof(float), typeof(double), typeof(decimal)
    ];

    private readonly TemplateContext _context = context;
    private readonly IRepositoryService<ChangeLog> _changeLogRepository = changeLogRepository;
    private readonly IAvatarUrlBuilder _avatarUrlBuilder = avatarUrlBuilder;

    public async Task<PagedResult<ChangeLogEventDto>> FindAsync<TEntity>(
        object[] keyValues,
        int currentPage,
        int pageSize)
        where TEntity : class
    {
        var entityName = typeof(TEntity).Name;
        var entityKeyJson = JsonSerializer.Serialize(keyValues);
        Expression<Func<ChangeLog, bool>> relatedToEntity = changeLog =>
            changeLog.ChangeLogEntries.Any(entry => entry.ChangeLogEntryRelations.Any(relation =>
                relation.RelatedEntityName == entityName &&
                relation.RelatedEntityKeyJson == entityKeyJson));
        Func<IQueryable<ChangeLog>, IQueryable<ChangeLog>> includeDetails = query => query
            .Include(changeLog => changeLog.ChangeLogEntries)
            .ThenInclude(entry => entry.ChangeLogDetails);
        var sortColumns = new List<(string PropertyName, bool IsAscending)>
        {
            (nameof(ChangeLog.ExecuteTime), false)
        };

        var (changeLogs, totalCount) = await _changeLogRepository.FindDataAsync(
            currentPage,
            pageSize,
            null,
            null,
            sortColumns,
            relatedToEntity,
            includeDetails);

        var editors = await FindEditorsAsync(changeLogs);
        var model = _context.GetService<IDesignTimeModel>().Model;
        var display = new DisplayContext(
            model,
            model.FindEntityType(typeof(TEntity)),
            keyValues.Length == 1 ? ChangeLogDiffService.FormatValue(keyValues[0]) : null);

        var events = new List<ChangeLogEventDto>(changeLogs.Count);
        foreach (var changeLog in changeLogs)
        {
            editors.TryGetValue(changeLog.EditorUserId, out var editor);
            events.Add(new ChangeLogEventDto
            {
                EditorName = editor?.EmployeeName,
                EditorAvatarUrl = _avatarUrlBuilder.Build(editor?.AvatarUrl),
                ExecuteTime = changeLog.ExecuteTime,
                RelatedTables = await BuildRelatedTablesAsync(changeLog, display)
            });
        }

        return new PagedResult<ChangeLogEventDto>(events, totalCount);
    }

    private async Task<Dictionary<string, EditorInfo>> FindEditorsAsync(List<ChangeLog> changeLogs)
    {
        var editorUserIds = changeLogs
            .Select(changeLog => changeLog.EditorUserId)
            .Distinct()
            .ToList();

        return await _context.Users
            .AsNoTracking()
            .Where(user => editorUserIds.Contains(user.Id))
            .Select(user => new EditorInfo(user.Id, user.EmployeeName, user.AvatarUrl))
            .ToDictionaryAsync(user => user.Id);
    }

    private async Task<List<RelatedTableDto>> BuildRelatedTablesAsync(
        ChangeLog changeLog,
        DisplayContext display)
    {
        var tables = new List<RelatedTableDto>();
        var entries = changeLog.ChangeLogEntries
            .OrderBy(entry => entry.ExecuteTime)
            .ThenBy(entry => entry.ChangeLogEntryId);

        foreach (var entry in entries)
        {
            var entityType = display.FindEntityType(entry.EntityName);
            var fieldChanges = new List<FieldChangeDto>();

            foreach (var detail in entry.ChangeLogDetails.OrderBy(detail => detail.ChangeLogDetailId))
            {
                var fieldChange = await BuildFieldChangeAsync(entityType, detail, display);
                if (fieldChange != null)
                {
                    fieldChanges.Add(fieldChange);
                }
            }

            if (fieldChanges.Count == 0)
            {
                continue;
            }

            tables.Add(new RelatedTableDto
            {
                EntityName = entry.EntityName,
                EntityDisplayName = entityType?.GetComment() ?? entry.EntityName,
                Action = entry.Action,
                FieldChanges = fieldChanges
            });
        }

        return tables;
    }

    /// <summary>
    /// 轉換單一欄位明細；不需顯示時回傳 null。
    /// </summary>
    private async Task<FieldChangeDto?> BuildFieldChangeAsync(
        IEntityType? entityType,
        ChangeLogDetail detail,
        DisplayContext display)
    {
        if (detail.OldValue == null && detail.NewValue == null)
        {
            return null;
        }

        var property = entityType?.FindProperty(detail.FieldName);
        if (property == null)
        {
            // 欄位已不在 Model 中（例如已移除的屬性），保留原始內容。
            return new FieldChangeDto
            {
                FieldName = detail.FieldName,
                DisplayName = detail.FieldName,
                OldValue = detail.OldValue,
                NewValue = detail.NewValue
            };
        }

        if (IsSkipped(property))
        {
            return null;
        }

        var foreignKey = property.GetContainingForeignKeys()
            .FirstOrDefault(key => key.Properties.Count == 1 && key.PrincipalKey.IsPrimaryKey());
        if (foreignKey != null && display.PointsToQueriedEntity(foreignKey, detail))
        {
            // 查詢的就是這個對象，指向它的外鍵是多餘資訊。
            return null;
        }

        return new FieldChangeDto
        {
            FieldName = detail.FieldName,
            DisplayName = property.GetComment() ?? detail.FieldName,
            ValueType = foreignKey == null
                ? GetValueType(property.ClrType)
                : ChangeLogValueTypes.Text,
            OldValue = foreignKey == null
                ? detail.OldValue
                : await ResolveReferenceAsync(foreignKey, detail.OldValue, display),
            NewValue = foreignKey == null
                ? detail.NewValue
                : await ResolveReferenceAsync(foreignKey, detail.NewValue, display)
        };
    }

    /// <summary>
    /// 把外鍵值換成主表 [DisplayColumn] 欄位的值；主表未標記或查不到資料時回傳原始鍵值。
    /// </summary>
    private async Task<string?> ResolveReferenceAsync(
        IForeignKey foreignKey,
        string? rawValue,
        DisplayContext display)
    {
        if (rawValue == null)
        {
            return null;
        }

        var principalClrType = foreignKey.PrincipalEntityType.ClrType;
        var displayColumn = principalClrType.GetCustomAttribute<DisplayColumnAttribute>()?.DisplayColumn;
        var displayProperty = displayColumn == null ? null : principalClrType.GetProperty(displayColumn);
        if (displayProperty == null)
        {
            return rawValue;
        }

        var cacheKey = (principalClrType, rawValue);
        if (display.ReferenceCache.TryGetValue(cacheKey, out var cached))
        {
            return cached;
        }

        string? resolved = null;
        var keyValue = ConvertKey(rawValue, foreignKey.PrincipalKey.Properties[0].ClrType);
        if (keyValue != null)
        {
            var principal = await _context.FindAsync(principalClrType, keyValue);
            if (principal != null)
            {
                resolved = ChangeLogDiffService.FormatValue(displayProperty.GetValue(principal));
            }
        }

        var result = string.IsNullOrWhiteSpace(resolved) ? rawValue : resolved;
        display.ReferenceCache[cacheKey] = result;
        return result;
    }

    private static object? ConvertKey(string rawValue, Type keyType)
    {
        try
        {
            return TypeDescriptor.GetConverter(keyType).ConvertFromInvariantString(rawValue);
        }
        catch (Exception exception) when (exception is FormatException or NotSupportedException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>
    /// 與寫入時 (RepositoryService.BuildTrackedFields) 相同的判斷：以最終覆寫的屬性讀取 [SkipChangeLog]。
    /// 讀取時再判斷一次，讓新加上的 [SkipChangeLog] 也套用到舊紀錄。
    /// </summary>
    private static bool IsSkipped(IProperty property) =>
        property.DeclaringType.ClrType.GetProperty(property.Name)
            ?.IsDefined(typeof(SkipChangeLogAttribute), inherit: true) == true;

    private static string GetValueType(Type clrType)
    {
        var type = Nullable.GetUnderlyingType(clrType) ?? clrType;
        if (type == typeof(bool))
        {
            return ChangeLogValueTypes.Boolean;
        }

        if (type == typeof(DateTime) || type == typeof(DateTimeOffset))
        {
            return ChangeLogValueTypes.DateTime;
        }

        return NumberTypes.Contains(type) ? ChangeLogValueTypes.Number : ChangeLogValueTypes.Text;
    }

    private sealed record EditorInfo(string Id, string? EmployeeName, string? AvatarUrl);

    /// <summary>
    /// 單次查詢共用的 Model 對照與外鍵名稱快取。
    /// </summary>
    private sealed class DisplayContext(IModel model, IEntityType? queriedEntityType, string? queriedKey)
    {
        private readonly Dictionary<string, IEntityType> _entityTypes = model.GetEntityTypes()
            .GroupBy(entityType => entityType.ClrType.Name)
            .ToDictionary(group => group.Key, group => group.First());

        public Dictionary<(Type, string), string> ReferenceCache { get; } = [];

        public IEntityType? FindEntityType(string entityName) =>
            _entityTypes.GetValueOrDefault(entityName);

        public bool PointsToQueriedEntity(IForeignKey foreignKey, ChangeLogDetail detail) =>
            queriedEntityType != null &&
            queriedKey != null &&
            foreignKey.PrincipalEntityType == queriedEntityType &&
            (detail.OldValue == null || detail.OldValue == queriedKey) &&
            (detail.NewValue == null || detail.NewValue == queriedKey);
    }
}
