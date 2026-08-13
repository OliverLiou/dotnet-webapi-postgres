namespace DotnetWebapiPostgres.Interfaces
{
    public sealed record ChangeLogField<TEntity>(string FieldName, Func<TEntity, object?> ValueSelector);

    public interface IChangeLogConfiguration<TEntity, in TChangeLog>
        where TEntity : class
        where TChangeLog : class, IChangeLogInterface
    {
        IReadOnlyList<ChangeLogField<TEntity>> Fields { get; }

        void SetEntityId(TEntity entity, TChangeLog changeLog);
    }
}
