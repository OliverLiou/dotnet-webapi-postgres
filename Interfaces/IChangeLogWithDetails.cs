namespace DotnetWebapiPostgres.Interfaces
{
    public interface IChangeLogWithDetails<TChangeLogDetail> : IChangeLogInterface
        where TChangeLogDetail : class, IChangeLogDetailInterface
    {
        ICollection<TChangeLogDetail> Details { get; set; }
    }
}
