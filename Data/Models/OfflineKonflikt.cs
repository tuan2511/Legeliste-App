using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LegelisteApp.Data.Models;

/// <summary>
/// Ein offline erfasster Eintrag, der beim Senden nicht gespeichert wurde, weil es für Stall und Tag
/// schon einen Eintrag gab. Er überschreibt nichts; der Admin sieht ihn als Hinweis im Dashboard.
/// </summary>
public class OfflineKonflikt
{
    [Key]
    public int Id { get; set; }

    public Guid OfflineId { get; set; }

    public int StallId { get; set; }

    [ForeignKey(nameof(StallId))]
    public Stall? Stall { get; set; }

    [DataType(DataType.Date)]
    public DateTime Date { get; set; }

    public int CreatorId { get; set; }

    [ForeignKey(nameof(CreatorId))]
    public User? Creator { get; set; }

    /// <summary>Zeitpunkt, an dem der Mitarbeiter den Eintrag offline gespeichert hat.</summary>
    public DateTime ErfasstAm { get; set; }

    public DateTime EmpfangenAm { get; set; } = DateTime.Now;

    /// <summary>Die gesendeten Werte als JSON, damit der Admin sie vergleichen kann.</summary>
    public required string DatenJson { get; set; }

    public bool Erledigt { get; set; }
}
