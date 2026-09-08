using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;
using DotnetWebapiPostgres.Interfaces;
using DotnetWebapiPostgres.Models.Context;
using DotnetWebapiPostgres.Models.EntityLogs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace DotnetWebapiPostgres.Services
{
    /// <summary>
    /// 泛型 Repository 實作，並自動記錄欄位異動（Create / Update / Delete）。
    /// </summary>
    public class RepositoryService<TEntity>(
        TemplateContext context,
        IConfiguration configuration,
        ChangeLogDiffService diffService)
        : IRepositoryService<TEntity>
        where TEntity : class
    {
        private static readonly MethodInfo StringContainsMethod =
            typeof(string).GetMethod(nameof(string.Contains), [typeof(string)])!;

        private readonly TemplateContext _context = context;
        private readonly ChangeLogDiffService _diffService = diffService;
        private readonly IReadOnlyList<TrackedField<TEntity>> _trackedFields = BuildTrackedFields(context);
        private readonly string _createAction = GetRequiredAction(configuration, "Create");
        private readonly string _updateAction = GetRequiredAction(configuration, "Update");
        private readonly string _deleteAction = GetRequiredAction(configuration, "Delete");

        public async Task<TEntity?> GetDataWithIdAsync(object[] id, bool asNoTracking = false)
        {
            ValidateKeyValueCount(id);

            if (!asNoTracking)
            {
                return await _context.Set<TEntity>().FindAsync(id);
            }

            return await QueryByPrimaryKey(id).AsNoTracking().FirstOrDefaultAsync();
        }

        public async Task SaveSingleDataAsync(TEntity entity, string editorUserId)
        {
            ValidateEditorUserId(editorUserId);
            var transaction = await BeginTransactionIfRequiredAsync();
            try
            {
                var executeTime = DateTime.UtcNow;
                var keyValues = GetPrimaryKeyValues(entity);
                var oldEntity = HasDefaultGeneratedKey(keyValues)
                    ? null
                    : await QueryByPrimaryKey(keyValues).AsNoTracking().FirstOrDefaultAsync();

                if (oldEntity == null)
                {
                    await _context.Set<TEntity>().AddAsync(entity);
                    await _context.SaveChangesAsync();
                    await RecordChangeAsync(
                        entity,
                        null,
                        _createAction,
                        editorUserId,
                        executeTime,
                        includeAllFields: true,
                        isDelete: false);
                }
                else
                {
                    ApplyEntityValues(entity, keyValues);
                    await RecordChangeAsync(
                        entity,
                        oldEntity,
                        _updateAction,
                        editorUserId,
                        executeTime,
                        includeAllFields: false,
                        isDelete: false);
                }

                await _context.SaveChangesAsync();
                await CommitIfOwnedAsync(transaction);
            }
            catch
            {
                await RollbackIfOwnedAsync(transaction);
                throw;
            }
            finally
            {
                if (transaction != null)
                {
                    await transaction.DisposeAsync();
                }
            }
        }

        public async Task SaveMultipleDataAsync(List<TEntity> entities, string editorUserId)
        {
            ValidateEditorUserId(editorUserId);
            if (entities.Count == 0)
            {
                return;
            }

            var transaction = await BeginTransactionIfRequiredAsync();
            try
            {
                var executeTime = DateTime.UtcNow;
                var keyProperties = GetPrimaryKeyProperties();
                var existingSnapshots = await GetExistingEntitiesAsync(entities, keyProperties);
                var newEntities = new List<TEntity>();

                foreach (var entity in entities)
                {
                    var keyValues = GetPrimaryKeyValues(entity, keyProperties);
                    var oldEntity = existingSnapshots.FirstOrDefault(
                        snapshot => GetPrimaryKeyValues(snapshot, keyProperties).SequenceEqual(keyValues));

                    if (oldEntity == null)
                    {
                        newEntities.Add(entity);
                        continue;
                    }

                    ApplyEntityValues(entity, keyValues);
                    await RecordChangeAsync(
                        entity,
                        oldEntity,
                        _updateAction,
                        editorUserId,
                        executeTime,
                        includeAllFields: false,
                        isDelete: false);
                }

                if (newEntities.Count > 0)
                {
                    await _context.Set<TEntity>().AddRangeAsync(newEntities);
                    await _context.SaveChangesAsync();

                    foreach (var entity in newEntities)
                    {
                        await RecordChangeAsync(
                            entity,
                            null,
                            _createAction,
                            editorUserId,
                            executeTime,
                            includeAllFields: true,
                            isDelete: false);
                    }
                }

                await _context.SaveChangesAsync();
                await CommitIfOwnedAsync(transaction);
            }
            catch
            {
                await RollbackIfOwnedAsync(transaction);
                throw;
            }
            finally
            {
                if (transaction != null)
                {
                    await transaction.DisposeAsync();
                }
            }
        }

        public async Task DeleteSingleDataAsync(object[] id, string editorUserId)
        {
            ValidateEditorUserId(editorUserId);
            ValidateKeyValueCount(id);
            var transaction = await BeginTransactionIfRequiredAsync();
            try
            {
                var snapshot = await QueryByPrimaryKey(id)
                    .AsNoTracking()
                    .FirstOrDefaultAsync()
                    ?? throw new KeyNotFoundException(
                        $"{typeof(TEntity).Name}中找不到Id為{string.Join(",", id)}的資料");

                await RecordChangeAsync(
                    snapshot,
                    snapshot,
                    _deleteAction,
                    editorUserId,
                    DateTime.UtcNow,
                    includeAllFields: true,
                    isDelete: true);

                var trackedEntity = FindTrackedEntity(id);
                _context.Set<TEntity>().Remove(trackedEntity ?? snapshot);

                await _context.SaveChangesAsync();
                await CommitIfOwnedAsync(transaction);
            }
            catch
            {
                await RollbackIfOwnedAsync(transaction);
                throw;
            }
            finally
            {
                if (transaction != null)
                {
                    await transaction.DisposeAsync();
                }
            }
        }

        public async Task CreateChangeLogAsync(TEntity entity, string editorUserId)
        {
            ValidateEditorUserId(editorUserId);
            await RecordChangeAsync(
                entity,
                null,
                _createAction,
                editorUserId,
                DateTime.UtcNow,
                includeAllFields: true,
                isDelete: false);
            await _context.SaveChangesAsync();
        }

        public async Task<List<TEntity>> GetAllDataAsync() =>
            await _context.Set<TEntity>().AsNoTracking().ToListAsync();

        public async Task<(List<TEntity>, int)> FindDataAsync(
            int currentPage,
            int pageSize,
            string? querySearch,
            Expression<Func<TEntity, bool>>? predicate,
            List<(string, bool)> sortColumns,
            Expression<Func<TEntity, bool>>? entityIds = null,
            Func<IQueryable<TEntity>, IQueryable<TEntity>>? includeQuery = null)
        {
            var items = _context.Set<TEntity>().AsNoTracking().AsQueryable();

            if (predicate != null)
            {
                items = items.Where(predicate);
            }

            if (entityIds != null)
            {
                items = items.Where(entityIds);
            }

            items = ApplyKeywordSearch(items, querySearch);
            var total = await items.CountAsync();

            if (includeQuery != null)
            {
                items = includeQuery(items);
            }

            if (sortColumns.Count > 0)
            {
                var isFirst = true;
                foreach (var (propertyName, isAscending) in sortColumns)
                {
                    var parameter = Expression.Parameter(typeof(TEntity), "x");
                    var property = Expression.Property(parameter, propertyName);
                    var lambda = Expression.Lambda(property, parameter);
                    var methodName = isFirst
                        ? isAscending ? "OrderBy" : "OrderByDescending"
                        : isAscending ? "ThenBy" : "ThenByDescending";

                    var genericMethod = typeof(Queryable)
                        .GetMethods()
                        .First(method => method.Name == methodName && method.GetParameters().Length == 2)
                        .MakeGenericMethod(typeof(TEntity), property.Type);
                    items = (IQueryable<TEntity>)genericMethod.Invoke(null, [items, lambda])!;
                    isFirst = false;
                }
            }

            items = items.Skip((currentPage - 1) * pageSize).Take(pageSize);
            return (await items.ToListAsync(), total);
        }

        private async Task<List<TEntity>> GetExistingEntitiesAsync(
            List<TEntity> entities,
            IReadOnlyList<IProperty> keyProperties)
        {
            var parameter = Expression.Parameter(typeof(TEntity), "x");
            Expression? body = null;

            foreach (var entity in entities)
            {
                var keyValues = GetPrimaryKeyValues(entity, keyProperties);
                if (HasDefaultGeneratedKey(keyValues))
                {
                    continue;
                }

                Expression? entityMatch = null;
                for (var index = 0; index < keyProperties.Count; index++)
                {
                    var keyProperty = keyProperties[index];
                    var property = Expression.Property(parameter, keyProperty.Name);
                    var value = Expression.Constant(keyValues[index], keyProperty.ClrType);
                    var equals = Expression.Equal(property, value);
                    entityMatch = entityMatch == null
                        ? equals
                        : Expression.AndAlso(entityMatch, equals);
                }

                if (entityMatch != null)
                {
                    body = body == null ? entityMatch : Expression.OrElse(body, entityMatch);
                }
            }

            if (body == null)
            {
                return [];
            }

            var predicate = Expression.Lambda<Func<TEntity, bool>>(body, parameter);
            return await _context.Set<TEntity>()
                .AsNoTracking()
                .Where(predicate)
                .ToListAsync();
        }

        private void ApplyEntityValues(TEntity entity, object?[] keyValues)
        {
            var trackedEntity = FindTrackedEntity(keyValues);
            if (trackedEntity == null)
            {
                _context.Set<TEntity>().Attach(entity);
                _context.Entry(entity).State = EntityState.Modified;
                return;
            }

            if (!ReferenceEquals(trackedEntity, entity))
            {
                _context.Entry(trackedEntity).CurrentValues.SetValues(entity);
            }

            _context.Entry(trackedEntity).State = EntityState.Modified;
        }

        private TEntity? FindTrackedEntity(IReadOnlyList<object?> keyValues)
        {
            var keyProperties = GetPrimaryKeyProperties();
            return _context.Set<TEntity>().Local.FirstOrDefault(
                entity => GetPrimaryKeyValues(entity, keyProperties).SequenceEqual(keyValues));
        }

        private static void ValidateEditorUserId(string editorUserId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(editorUserId);
        }

        /// <summary>
        /// 紀錄一次異動：建立/取得共用 ChangeLog，並新增一個 ChangeLogEntry（含欄位明細）。
        /// </summary>
        private async Task RecordChangeAsync(
            TEntity currentEntity,
            TEntity? oldEntity,
            string action,
            string editorUserId,
            DateTime executeTime,
            bool includeAllFields,
            bool isDelete)
        {
            var details = _diffService.ComputeDiff(
                oldEntity,
                currentEntity,
                _trackedFields,
                isDelete,
                includeAllFields);

            if (details.Count == 0)
            {
                return;
            }

            var changeLog = ChangeLogScope.BindCurrent(
                _context,
                editorUserId,
                executeTime)
                ?? new ChangeLog
                {
                    EditorUserId = editorUserId,
                    ExecuteTime = executeTime
                };

            var changeLogEntry = new ChangeLogEntry
            {
                ChangeLog = changeLog,
                EntityName = typeof(TEntity).Name,
                Action = action,
                EntityKeyJson = SerializeEntityKey(currentEntity),
                ExecuteTime = executeTime,
                ChangeLogDetails = details,
                ChangeLogEntryRelations = BuildChangeLogEntryRelations(currentEntity, oldEntity)
            };
            changeLog.ChangeLogEntries.Add(changeLogEntry);

            if (_context.Entry(changeLog).State == EntityState.Detached)
            {
                await _context.Set<ChangeLog>().AddAsync(changeLog);
                return;
            }

            await _context.Set<ChangeLogEntry>().AddAsync(changeLogEntry);
        }

        private IQueryable<TEntity> QueryByPrimaryKey(IReadOnlyList<object?> keyValues)
        {
            var keyProperties = GetPrimaryKeyProperties();
            ValidateKeyValueCount(keyValues, keyProperties);

            var parameter = Expression.Parameter(typeof(TEntity), "entity");
            Expression? body = null;

            for (var index = 0; index < keyProperties.Count; index++)
            {
                var keyProperty = keyProperties[index];
                var property = Expression.Property(parameter, keyProperty.Name);
                var value = Expression.Constant(keyValues[index], keyProperty.ClrType);
                var equals = Expression.Equal(property, value);
                body = body == null ? equals : Expression.AndAlso(body, equals);
            }

            var predicate = Expression.Lambda<Func<TEntity, bool>>(body!, parameter);
            return _context.Set<TEntity>().Where(predicate);
        }

        private IReadOnlyList<IProperty> GetPrimaryKeyProperties() =>
            _context.Model.FindEntityType(typeof(TEntity))?.FindPrimaryKey()?.Properties
            ?? throw new InvalidOperationException(
                $"Entity type {typeof(TEntity).Name} does not have a primary key defined.");

        private object?[] GetPrimaryKeyValues(TEntity entity) =>
            GetPrimaryKeyValues(entity, GetPrimaryKeyProperties());

        private static object?[] GetPrimaryKeyValues(
            TEntity entity,
            IReadOnlyList<IProperty> keyProperties) =>
            keyProperties
                .Select(property => property.PropertyInfo?.GetValue(entity))
                .ToArray();

        private bool HasDefaultGeneratedKey(IReadOnlyList<object?> keyValues)
        {
            var keyProperties = GetPrimaryKeyProperties();
            for (var index = 0; index < keyProperties.Count; index++)
            {
                var property = keyProperties[index];
                if (property.ValueGenerated == ValueGenerated.Never)
                {
                    continue;
                }

                var value = keyValues[index];
                var defaultValue = property.ClrType.IsValueType
                    ? Activator.CreateInstance(property.ClrType)
                    : null;
                if (Equals(value, defaultValue))
                {
                    return true;
                }
            }

            return false;
        }

        private void ValidateKeyValueCount(IReadOnlyList<object?> keyValues) =>
            ValidateKeyValueCount(keyValues, GetPrimaryKeyProperties());

        private static void ValidateKeyValueCount(
            IReadOnlyList<object?> keyValues,
            IReadOnlyList<IProperty> keyProperties)
        {
            if (keyValues.Count != keyProperties.Count)
            {
                throw new ArgumentException(
                    $"Expected {keyProperties.Count} key values, but received {keyValues.Count}.",
                    nameof(keyValues));
            }
        }

        private string SerializeEntityKey(TEntity entity) =>
            JsonSerializer.Serialize(GetPrimaryKeyValues(entity));

        private List<ChangeLogEntryRelation> BuildChangeLogEntryRelations(
            TEntity currentEntity,
            TEntity? oldEntity)
        {
            var entityType = _context.Model.FindEntityType(typeof(TEntity))
                ?? throw new InvalidOperationException(
                    $"Entity type {typeof(TEntity).Name} is not part of the model.");
            var relationKeys = new HashSet<(string EntityName, string EntityKeyJson)>();

            AddChangeLogEntryRelationKeys(relationKeys, entityType, currentEntity);
            if (oldEntity != null)
            {
                AddChangeLogEntryRelationKeys(relationKeys, entityType, oldEntity);
            }

            return relationKeys
                .Select(relation => new ChangeLogEntryRelation
                {
                    RelatedEntityName = relation.EntityName,
                    RelatedEntityKeyJson = relation.EntityKeyJson
                })
                .ToList();
        }

        private void AddChangeLogEntryRelationKeys(
            ISet<(string EntityName, string EntityKeyJson)> relationKeys,
            IEntityType entityType,
            TEntity entity)
        {
            var primaryKey = entityType.FindPrimaryKey()
                ?? throw new InvalidOperationException(
                    $"Entity type {entityType.ClrType.Name} does not have a primary key defined.");

            if (TryGetPropertyValues(entity, primaryKey.Properties, out var primaryKeyValues))
            {
                relationKeys.Add((
                    entityType.ClrType.Name,
                    JsonSerializer.Serialize(primaryKeyValues)));
            }

            foreach (var foreignKey in entityType.GetForeignKeys())
            {
                if (!foreignKey.PrincipalKey.IsPrimaryKey() ||
                    !TryGetPropertyValues(entity, foreignKey.Properties, out var foreignKeyValues) ||
                    foreignKeyValues.Any(value => value == null))
                {
                    continue;
                }

                relationKeys.Add((
                    foreignKey.PrincipalEntityType.ClrType.Name,
                    JsonSerializer.Serialize(foreignKeyValues)));
            }
        }

        private bool TryGetPropertyValues(
            TEntity entity,
            IReadOnlyList<IProperty> properties,
            out object?[] values)
        {
            values = new object?[properties.Count];
            for (var index = 0; index < properties.Count; index++)
            {
                var property = properties[index];
                if (property.PropertyInfo != null)
                {
                    values[index] = property.PropertyInfo.GetValue(entity);
                    continue;
                }

                if (property.FieldInfo != null)
                {
                    values[index] = property.FieldInfo.GetValue(entity);
                    continue;
                }

                var entityEntry = _context.Entry(entity);
                if (entityEntry.State == EntityState.Detached)
                {
                    return false;
                }

                values[index] = entityEntry.Property(property.Name).CurrentValue;
            }

            return true;
        }

        private static IReadOnlyList<TrackedField<TEntity>> BuildTrackedFields(
            TemplateContext context)
        {
            var entityType = context.Model.FindEntityType(typeof(TEntity))
                ?? throw new InvalidOperationException(
                    $"Entity type {typeof(TEntity).Name} is not part of the model.");

            return entityType.GetProperties()
                .Select(property => typeof(TEntity).GetProperty(property.Name))
                .OfType<PropertyInfo>()
                .Where(propertyInfo => !propertyInfo.IsDefined(typeof(SkipChangeLogAttribute), inherit: true))
                .Select(propertyInfo => new TrackedField<TEntity>(
                    propertyInfo.Name,
                    entity => propertyInfo.GetValue(entity)))
                .ToArray();
        }

        private static string GetRequiredAction(IConfiguration configuration, string actionName) =>
            configuration[$"ActionName:{actionName}"]
            ?? throw new InvalidOperationException(
                $"ActionName:{actionName} configuration is required.");

        private async Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction?>
            BeginTransactionIfRequiredAsync() =>
            _context.Database.CurrentTransaction == null
                ? await _context.Database.BeginTransactionAsync()
                : null;

        private static async Task CommitIfOwnedAsync(
            Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction? transaction)
        {
            if (transaction != null)
            {
                await transaction.CommitAsync();
            }
        }

        private static async Task RollbackIfOwnedAsync(
            Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction? transaction)
        {
            if (transaction != null)
            {
                await transaction.RollbackAsync();
            }
        }

        private static IQueryable<TEntity> ApplyKeywordSearch(
            IQueryable<TEntity> items,
            string? querySearch)
        {
            if (string.IsNullOrWhiteSpace(querySearch))
            {
                return items;
            }

            var keyword = querySearch.Trim();
            var parameter = Expression.Parameter(typeof(TEntity), "x");
            Expression? filterExpression = null;
            var includeNumericFields = keyword.All(char.IsDigit);

            foreach (var entityProperty in typeof(TEntity).GetProperties())
            {
                var propertyExpression = BuildPropertyExpression(
                    parameter,
                    entityProperty,
                    keyword,
                    includeNumericFields);
                if (propertyExpression == null)
                {
                    continue;
                }

                filterExpression = filterExpression == null
                    ? propertyExpression
                    : Expression.OrElse(filterExpression, propertyExpression);
            }

            if (filterExpression == null)
            {
                return items;
            }

            var predicate = Expression.Lambda<Func<TEntity, bool>>(filterExpression, parameter);
            return items.Where(predicate);
        }

        private static Expression? BuildPropertyExpression(
            ParameterExpression parameter,
            PropertyInfo entityProperty,
            string keyword,
            bool includeNumericFields)
        {
            var property = Expression.Property(parameter, entityProperty);

            if (entityProperty.PropertyType == typeof(string))
            {
                var notNull = Expression.NotEqual(property, Expression.Constant(null, typeof(string)));
                var propertyToLower = Expression.Call(
                    property,
                    typeof(string).GetMethod(nameof(string.ToLower), Type.EmptyTypes)!);
                var contains = Expression.Call(
                    propertyToLower,
                    StringContainsMethod,
                    Expression.Constant(keyword.ToLowerInvariant()));
                return Expression.AndAlso(notNull, contains);
            }

            if (!includeNumericFields || !IsNumericType(entityProperty.PropertyType))
            {
                return null;
            }

            return BuildNumericContainsExpression(property, entityProperty.PropertyType, keyword);
        }

        private static Expression BuildNumericContainsExpression(
            MemberExpression property,
            Type propertyType,
            string keyword)
        {
            if (Nullable.GetUnderlyingType(propertyType) != null)
            {
                var hasValue = Expression.Property(property, nameof(Nullable<int>.HasValue));
                var value = Expression.Property(property, nameof(Nullable<int>.Value));
                var contains = BuildContainsExpression(value, value.Type, keyword);
                return Expression.AndAlso(hasValue, contains);
            }

            return BuildContainsExpression(property, propertyType, keyword);
        }

        private static Expression BuildContainsExpression(
            Expression property,
            Type propertyType,
            string keyword)
        {
            var toStringMethod = propertyType.GetMethod(nameof(object.ToString), Type.EmptyTypes)!;
            var stringValue = Expression.Call(property, toStringMethod);
            return Expression.Call(
                stringValue,
                StringContainsMethod,
                Expression.Constant(keyword));
        }

        private static bool IsNumericType(Type propertyType)
        {
            var actualType = Nullable.GetUnderlyingType(propertyType) ?? propertyType;
            return actualType == typeof(byte)
                   || actualType == typeof(short)
                   || actualType == typeof(int)
                   || actualType == typeof(long)
                   || actualType == typeof(float)
                   || actualType == typeof(double)
                   || actualType == typeof(decimal);
        }
    }
}
