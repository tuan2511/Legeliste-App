using System.ComponentModel.DataAnnotations;

namespace LegelisteApp.Data.Models;

public class Stall
{
    [Key]
    public int Id { get; set; }

    [Required]
    [StringLength(100)]
    public required string Name { get; set; }

    [Required]
    [Range(0, int.MaxValue, ErrorMessage = "Der Anfangsbestand darf nicht negativ sein.")]
    public int AnfangsbestandTiere { get; set; }

    [Required]
    [DataType(DataType.Date)]
    public DateTime Einstallungsdatum { get; set; }

    /// <summary>Anzahl Tage, für die eine Futter-/Wasser-Ablesung in diesem Stall gilt (null/1 = täglich).</summary>
    public int? FutterWasserZyklusTage { get; set; }

    // Navigation property
    public ICollection<DailyEntry> DailyEntries { get; set; } = new List<DailyEntry>();
}
