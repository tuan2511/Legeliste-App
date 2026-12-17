using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LegelisteApp.Data.Models;

/// <summary>
/// Abgeschlossener (archivierter) Durchgang eines Stalls.
/// Der laufende Durchgang steht direkt am Stall (Name, Einstallungsdatum, Anfangsbestand);
/// erst beim Start eines neuen Durchgangs wird er hier archiviert und seine Einträge werden zugeordnet.
/// </summary>
public class StallDurchgang
{
    [Key]
    public int Id { get; set; }

    [Required]
    public int StallId { get; set; }

    [ForeignKey(nameof(StallId))]
    public Stall? Stall { get; set; }

    [Required]
    [StringLength(100)]
    public required string Name { get; set; }

    [DataType(DataType.Date)]
    public DateTime Einstallungsdatum { get; set; }

    [DataType(DataType.Date)]
    public DateTime? AusstallungsDatum { get; set; }

    public int AnfangsbestandTiere { get; set; }

    public DateTime ArchiviertAm { get; set; } = DateTime.Now;

    public ICollection<DailyEntry> DailyEntries { get; set; } = new List<DailyEntry>();
}
