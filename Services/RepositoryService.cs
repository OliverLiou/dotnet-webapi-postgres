using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading.Tasks;
using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using DotnetWebapiPostgres.Models.Context;
using DotnetWebapiPostgres.Interfaces;
using DotnetWebapiPostgres.Models.EntityLogs;

namespace DotnetWebapiPostgres.Services
{
    /// <summary>
    /// 泛型 Repository 實作
    /// </summary>
    public class RepositoryService<T, TLog>(TemplateContext context, IConfiguration configuration, IMapper mapper) : IRepositoryService<T, TLog> where T : class where TLog : class, ILogInterface
    {
        private static readonly MethodInfo StringContainsMethod = typeof(string).GetMethod(nameof(string.Contains), [typeof(string)])!;
        private readonly TemplateContext _context = context;
        private readonly IMapper _mapper = mapper;
        private readonly string _create = configuration.GetSection("MethodName")["Create"]!;
        private readonly string _update = configuration.GetSection("MethodName")["Update"]!;
        private readonly string _delete = configuration.GetSection("MethodName")["Delete"]!;

        public async Task<T?> GetDataWithIdAsync(object[] id, bool asNoTracking = false)
        {
            if (!asNoTracking)
            {
                return await _context.Set<T>().FindAsync(id);
            }

            var keyProperties = _context.Model.FindEntityType(typeof(T))?.FindPrimaryKey()?.Properties;
            if (keyProperties == null)
            {
                return await _context.Set<T>().FindAsync(id);
            }

            var parameter = Expression.Parameter(typeof(T), "x");
            Expression? body = null;
            for (int i = 0; i < keyProperties.Count; i++)
            {
                var keyProp = keyProperties[i];
                var propExpr = Expression.Property(parameter, keyProp.Name);
                var valExpr = Expression.Constant(id[i], keyProp.ClrType);
                var eqExpr = Expression.Equal(propExpr, valExpr);
                body = body == null ? eqExpr : Expression.AndAlso(body, eqExpr);
            }

            if (body == null) return null;
            var predicate = Expression.Lambda<Func<T, bool>>(body, parameter);
            return await _context.Set<T>().AsNoTracking().FirstOrDefaultAsync(predicate);
        }

        public async Task SaveSingleDataAsync(T entity, string editorName)
        {
            var hasExistingTransaction = _context.Database.CurrentTransaction != null;
            var transaction = hasExistingTransaction ? null : await _context.Database.BeginTransactionAsync();
            try
            {
                var id = GetPrimaryKeyValues(entity);
                var oldEntity = await GetDataWithIdAsync(id!);
                var methodName = _create;

                if (oldEntity == null)
                {
                    await _context.Set<T>().AddAsync(entity);
                    await _context.SaveChangesAsync();
                }
                else
                {
                    methodName = _update;
                    _context.Entry(oldEntity).CurrentValues.SetValues(entity);
                }

                var log = new Log() { Method = methodName, EditorName = editorName, ExecuteTime = DateTime.UtcNow };

                await ContextCreateLog(entity, log);

                await _context.SaveChangesAsync();
                
                if (transaction != null)
                {
                    await transaction.CommitAsync();
                }
            }
            catch (Exception)
            {
                if (transaction != null)
                {
                    await transaction.RollbackAsync();
                }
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

        /// <summary>
        /// 批次從資料庫中找出已存在於資料庫的實體，以避免 N+1 查詢問題
        /// </summary>
        private async Task<List<T>> GetExistingEntitiesAsync(List<T> entities)
        {
            var keyProperties = _context.Model.FindEntityType(typeof(T))?.FindPrimaryKey()?.Properties;
            if (keyProperties == null || keyProperties.Count == 0)
            {
                return [];
            }

            var parameter = Expression.Parameter(typeof(T), "x");
            Expression? body = null;

            // 動態組裝表達式樹: (Key1 == val1 && Key2 == val2) || (Key1 == val3 && Key2 == val4) ...
            foreach (var entity in entities)
            {
                Expression? entityMatch = null;
                foreach (var keyProp in keyProperties)
                {
                    var propExpr = Expression.Property(parameter, keyProp.Name);
                    var val = entity.GetType().GetProperty(keyProp.Name)?.GetValue(entity);
                    var valExpr = Expression.Constant(val, keyProp.ClrType);
                    var eqExpr = Expression.Equal(propExpr, valExpr);
                    
                    entityMatch = entityMatch == null ? eqExpr : Expression.AndAlso(entityMatch, eqExpr);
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

            var predicate = Expression.Lambda<Func<T, bool>>(body, parameter);
            return await _context.Set<T>().Where(predicate).ToListAsync();
        }

        public async Task SaveMultipleDataAsync(List<T> entities, string editorName)
        {
            if (entities == null || entities.Count == 0) return;

            var hasExistingTransaction = _context.Database.CurrentTransaction != null;
            var transaction = hasExistingTransaction ? null : await _context.Database.BeginTransactionAsync();
            try
            {
                var utcNow = DateTime.UtcNow;
                var keyProperties = _context.Model.FindEntityType(typeof(T))?.FindPrimaryKey()?.Properties;
                if (keyProperties == null) 
                    throw new InvalidOperationException($"Entity type {typeof(T).Name} does not have a primary key defined.");

                // 1. 批次向資料庫查詢已存在的實體 (避免 N+1 查詢)
                var dbEntities = await GetExistingEntitiesAsync(entities);

                var existingEntities = new List<(T CurrentEntity, T InputEntity)>();
                var newEntities = new List<T>();

                // 取得主鍵值的輔助函式
                object?[] GetKeys(T ent) => keyProperties.Select(p => ent.GetType().GetProperty(p.Name)?.GetValue(ent)).ToArray();

                // 2. 將傳入的實體區分為「更新」與「新增」
                foreach (var entity in entities)
                {
                    var idKeys = GetKeys(entity);
                    var currentEntity = dbEntities.FirstOrDefault(dbEnt => GetKeys(dbEnt).SequenceEqual(idKeys));

                    if (currentEntity == null)
                        newEntities.Add(entity);
                    else
                        existingEntities.Add((currentEntity, entity));
                }

                // 3. 處理更新資料的狀態與日誌
                foreach (var (currentEntity, inputEntity) in existingEntities)
                {
                    _context.Entry(currentEntity).CurrentValues.SetValues(inputEntity);
                    await ContextCreateLog(inputEntity, new Log { EditorName = editorName, Method = _update, ExecuteTime = utcNow });
                }

                // 4. 處理新增資料並儲存以產生主鍵
                if (newEntities.Count > 0)
                {
                    await _context.Set<T>().AddRangeAsync(newEntities);
                    await _context.SaveChangesAsync();
                }

                foreach (var entity in newEntities)
                {
                    await ContextCreateLog(entity, new Log { EditorName = editorName, Method = _create, ExecuteTime = utcNow });
                }

                await _context.SaveChangesAsync();
                
                if (transaction != null)
                {
                    await transaction.CommitAsync();
                }
            }
            catch (Exception)
            {
                if (transaction != null)
                {
                    await transaction.RollbackAsync();
                }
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
            var hasExistingTransaction = _context.Database.CurrentTransaction != null;
            var transaction = hasExistingTransaction ? null : await _context.Database.BeginTransactionAsync();
            try
            {
                var entity = await GetDataWithIdAsync(id) ?? throw new KeyNotFoundException(string.Format("{0}中找不到Id為{1}的資料", typeof(T).Name, string.Join(",", id.Select(s => s))));
                var log = new Log() { EditorName = editorName, ExecuteTime = DateTime.UtcNow, Method = _delete };
                await ContextCreateLog(entity, log);

                _context.Entry(entity).State = EntityState.Deleted;

                await _context.SaveChangesAsync();
                
                if (transaction != null)
                {
                    await transaction.CommitAsync();
                }
            }
            catch (Exception)
            {
                if (transaction != null)
                {
                    await transaction.RollbackAsync();
                }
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

        public async Task<List<T>> GetAllDataAsync() => await _context.Set<T>().AsNoTracking().ToListAsync();

        public async Task<(List<T>, int)> FindDataAsync(
            int currentPage,
            int pageSize,
            string? querySearch,
            Expression<Func<T, bool>>? predicate,
            List<(string, bool)> sortColumns,
            params Expression<Func<T, object>>[] includes)
        {
            var items = _context.Set<T>().AsNoTracking().AsQueryable();

            if (predicate != null)
                items = items.Where(predicate);

            items = ApplyKeywordSearch(items, querySearch);

            var total = await items.CountAsync();

            foreach (var include in includes)
            {
                items = items.Include(include);
            }

            if (sortColumns.Count > 0)
            {
                bool isFirst = true;
                foreach (var sortColumn in sortColumns)
                {
                    var (propertyName, isAscending) = sortColumn;
                    var parameter = Expression.Parameter(typeof(T), "x");
                    var property = Expression.Property(parameter, propertyName);
                    var lambda = Expression.Lambda(property, parameter);
                    var methodName = isFirst ? (isAscending ? "OrderBy" : "OrderByDescending") :
                                                (isAscending ? "ThenBy" : "ThenByDescending");

                    var genericMethod = typeof(Queryable).GetMethods().First(m => m.Name == methodName && m.GetParameters().Length == 2)
                                                         .MakeGenericMethod(typeof(T), property.Type);
                    items = (IQueryable<T>)genericMethod.Invoke(null, new object[] { items, lambda })!;
                    isFirst = false;
                }
            }

            items = items.Skip((currentPage - 1) * pageSize).Take(pageSize);

            return (await items.ToListAsync(), total);
        }

        private static IQueryable<T> ApplyKeywordSearch(IQueryable<T> items, string? querySearch)
        {
            if (string.IsNullOrWhiteSpace(querySearch))
                return items;

            var keyword = querySearch.Trim();
            var parameter = Expression.Parameter(typeof(T), "x");
            Expression? filterExpression = null;
            var includeNumericFields = keyword.All(char.IsDigit);

            foreach (var entityProperty in typeof(T).GetProperties())
            {
                var propertyExpression = BuildPropertyExpression(parameter, entityProperty, keyword, includeNumericFields);
                if (propertyExpression == null)
                    continue;

                filterExpression = filterExpression == null
                    ? propertyExpression
                    : Expression.OrElse(filterExpression, propertyExpression);
            }

            if (filterExpression == null)
                return items;

            var predicate = Expression.Lambda<Func<T, bool>>(filterExpression, parameter);
            return items.Where(predicate);
        }

        private static Expression? BuildPropertyExpression(ParameterExpression parameter, PropertyInfo entityProperty, string keyword, bool includeNumericFields)
        {
            var property = Expression.Property(parameter, entityProperty);

            if (entityProperty.PropertyType == typeof(string))
            {
                var notNullExpression = Expression.NotEqual(property, Expression.Constant(null, typeof(string)));
                var propertyToLower = Expression.Call(property, typeof(string).GetMethod(nameof(string.ToLower), Type.EmptyTypes)!);
                var containsExpression = Expression.Call(propertyToLower, StringContainsMethod, Expression.Constant(keyword.ToLower()));
                return Expression.AndAlso(notNullExpression, containsExpression);
            }

            if (!includeNumericFields || !IsNumericType(entityProperty.PropertyType))
                return null;

            return BuildNumericContainsExpression(property, entityProperty.PropertyType, keyword);
        }

        private static Expression BuildNumericContainsExpression(MemberExpression property, Type propertyType, string keyword)
        {
            if (Nullable.GetUnderlyingType(propertyType) != null)
            {
                var hasValueExpression = Expression.Property(property, nameof(Nullable<int>.HasValue));
                var valueExpression = Expression.Property(property, nameof(Nullable<int>.Value));
                var containsExpression = BuildContainsExpression(valueExpression, valueExpression.Type, keyword);
                return Expression.AndAlso(hasValueExpression, containsExpression);
            }

            return BuildContainsExpression(property, propertyType, keyword);
        }

        private static Expression BuildContainsExpression(Expression property, Type propertyType, string keyword)
        {
            var toStringMethod = propertyType.GetMethod(nameof(object.ToString), Type.EmptyTypes)!;
            var stringValueExpression = Expression.Call(property, toStringMethod);
            return Expression.Call(stringValueExpression, StringContainsMethod, Expression.Constant(keyword));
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

        private object?[] GetPrimaryKeyValues(T entity) => _context.Entry(entity).Metadata.FindPrimaryKey()!.Properties
                                                                    .Select(p => entity.GetType().GetProperty(p.Name)?.GetValue(entity))
                                                                    .ToArray();

        private async Task ContextCreateLog(T source, Log log)
        {
            var entityLog = _mapper.Map<TLog>(source);
            if (entityLog is ILogInterface logEntity)
            {
                logEntity.Method = log.Method;
                logEntity.ExecuteTime = log.ExecuteTime;
                logEntity.EditorName = log.EditorName;
            }

            await _context.Set<TLog>().AddAsync(entityLog);
        }
    }
}
