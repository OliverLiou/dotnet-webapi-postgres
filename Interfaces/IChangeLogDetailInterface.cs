namespace DotnetWebapiPostgres.Interfaces
{
    public interface IChangeLogDetailInterface
    {
        string FieldName { get; set; }

        string? OldValue { get; set; }

        string? NewValue { get; set; }
    }
}
