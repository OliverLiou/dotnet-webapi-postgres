using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using DotnetWebapiPostgres.Interfaces;
using DotnetWebapiPostgres.Models.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace DotnetWebapiPostgres.Services
{
    /// <summary>
    /// 泛型 Repository 實作，並依白名單記錄欄位異動。
    /// </summary>
    public class RepositoryService<TEntity, TChangeLog, TChangeLogDetail>(
        TemplateContext context,
        IConfiguration configuration,
        IChangeLogConfiguration<TEntity, TChangeLog> changeLogConfiguration)
        : IRepositoryService<TEntity, TChangeLog, TChangeLogDetail>
        where TEntity : class
        where TChangeLog : class, IChangeLogWithDetails<TChangeLogDetail>, new()
        where TChangeLogDetail : class, IChangeLogDetailInterface, new()
    {
        private static readonly MethodInfo StringContainsMethod =
            typeof(string).GetMethod(nameof(string.Contains), [typeof(string)])!;

        private readonly TemplateContext _context = context;
        private readonly IChangeLogConfiguration<TEntity, TChangeLog> _changeLogConfiguration =
            ValidateChangeLogConfiguration(changeLogConfiguration);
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

        public async Task SaveSingleDataAsync(TEntity entity, string editorName)
        {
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
                    await AddChangeLogAsync(
                        entity,
                        null,
                        _createAction,
                        editorName,
                        executeTime,
                        includeAllFields: true);
                }
                else
                {
                    ApplyEntityValues(entity, keyValues);
                    await AddChangeLogAsync(
                        entity,
                        oldEntity,
                        _updateAction,
                        editorName,
                        executeTime,
                        includeAllFields: false);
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

        public async Task SaveMultipleDataAsync(List<TEntity> entities, string editorName)
        {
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
                    await AddChangeLogAsync(
                        entity,
                        oldEntity,
                        _updateAction,
                        editorName,
                        executeTime,
                        includeAllFields: false);
                }

                if (newEntities.Count > 0)
                {
                    await _context.Set<TEntity>().AddRangeAsync(newEntities);
                    await _context.SaveChangesAsync();

                    foreach (var entity in newEntities)
                    {
                        await AddChangeLogAsync(
                            entity,
                            null,
                            _createAction,
                            editorName,
                            executeTime,
                            includeAllFields: true);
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

        public async Task DeleteSingleDataAsync(object[] id, string editorName)
        {
            ValidateKeyValueCount(id);
            var transaction = await BeginTransactionIfRequiredAsync();
            try
            {
                var snapshot = await QueryByPrimaryKey(id)
                    .AsNoTracking()
                    .FirstOrDefaultAsync()
                    ?? throw new KeyNotFoundException(
                        $"{typeof(TEntity).Name}中找不到Id為{string.Join(",", id)}的資料");

                await AddChangeLogAsync(
                    snapshot,
                    snapshot,
                    _deleteAction,
                    editorName,
                    DateTime.UtcNow,
                    includeAllFields: true);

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

        public async Task CreateChangeLogAsync(TEntity entity, string editorName)
        {
            await AddChangeLogAsync(
                entity,
                null,
                _createAction,
                editorName,
                DateTime.UtcNow,
                includeAllFields: true);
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
            params Expression<Func<TEntity, object>>[] includes)
        {
            var items = _context.Set<TEntity>().AsNoTracking().AsQueryable();

            if (predicate != null)
            {
                items = items.Where(predicate);
            }

            items = ApplyKeywordSearch(items, querySearch);
            var total = await items.CountAsync();

            foreach (var include in includes)
            {
                items = items.Include(include);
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

        private async Task AddChangeLogAsync(
            TEntity currentEntity,
            TEntity? oldEntity,
            string action,
            string editorName,
            DateTime executeTime,
            bool includeAllFields)
        {
            var details = new List<TChangeLogDetail>();

            foreach (var field in _changeLogConfiguration.Fields)
            {
                var oldValue = oldEntity == null ? null : field.ValueSelector(oldEntity);
                var newValue = action == _deleteAction ? null : field.ValueSelector(currentEntity);

                if (!includeAllFields && Equals(oldValue, newValue))
                {
                    continue;
                }

                details.Add(new TChangeLogDetail
                {
                    FieldName = field.FieldName,
                    OldValue = FormatValue(oldValue),
                    NewValue = FormatValue(newValue)
                });
            }

            if (details.Count == 0)
            {
                return;
            }

            var changeLog = new TChangeLog
            {
                Action = action,
                ExecuteTime = executeTime,
                EditorName = editorName,
                Details = details
            };
            _changeLogConfiguration.SetEntityId(currentEntity, changeLog);
            await _context.Set<TChangeLog>().AddAsync(changeLog);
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

        private static string? FormatValue(object? value) =>
            value switch
            {
                null => null,
                DateTime dateTime => dateTime.ToString("O", CultureInfo.InvariantCulture),
                DateTimeOffset dateTimeOffset => dateTimeOffset.ToString("O", CultureInfo.InvariantCulture),
                IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
                _ => value.ToString()
            };

        private static IChangeLogConfiguration<TEntity, TChangeLog> ValidateChangeLogConfiguration(
            IChangeLogConfiguration<TEntity, TChangeLog> configuration)
        {
            var duplicateFields = configuration.Fields
                .GroupBy(field => field.FieldName, StringComparer.Ordinal)
                .Where(group => group.Count() > 1)
                .Select(group => group.Key)
                .ToList();
            if (duplicateFields.Count > 0)
            {
                throw new InvalidOperationException(
                    $"Change log configuration for {typeof(TEntity).Name} contains duplicate fields: "
                    + string.Join(", ", duplicateFields));
            }

            var missingFields = configuration.Fields
                .Where(field => typeof(TEntity).GetProperty(field.FieldName) == null)
                .Select(field => field.FieldName)
                .ToList();
            if (missingFields.Count > 0)
            {
                throw new InvalidOperationException(
                    $"Change log configuration for {typeof(TEntity).Name} contains unknown fields: "
                    + string.Join(", ", missingFields));
            }

            return configuration;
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
