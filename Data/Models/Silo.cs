using System.ComponentModel.DataAnnotations;

namespace LegelisteApp.Data.Models;

/// <summary>
/// Futtersilo. Lieferungen von außen erhöhen den Silo-Bestand (Seite Futterlieferungen).
/// Eine Futterlieferung an einen Stall im Formular bucht um: Silo minus, Stall plus.
/// </summary>
public class Silo
{
    [Key]
    public int Id { get; set; }

    [Required]
    [StringLength(100)]
    public required string Name { get; set; }

    public ICollection<Stall> Staelle { get; set; } = new List<Stall>();
}
