namespace DotnetWebapiPostgres.Interfaces
{
    public interface IChangeLogInterface
    {
        string Action { get; set; }

        DateTime ExecuteTime { get; set; }

        string EditorName { get; set; }
    }
}
