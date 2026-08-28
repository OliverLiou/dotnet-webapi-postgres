using System.ComponentModel.DataAnnotations;

namespace DotnetWebapiPostgres.Models.Entities
{
    /// <summary>
    /// Table1 的實體類別
    /// </summary>
    public class Table1
    {
        [Key]
        public int Table1Id { get; set; }

        public string? Column1 { get; set; }
    }
}

