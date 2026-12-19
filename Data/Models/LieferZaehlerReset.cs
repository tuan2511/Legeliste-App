using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LegelisteApp.Data.Models;

/// <summary>
/// Zurücksetzen des Lieferzählers auf der Seite Futterlieferungen (Notion: "Gesamtbilanz Futterlieferung").
/// Wie ein Tageskilometerzähler: Beim Zurücksetzen wird die bis dahin insgesamt gelieferte Menge gemerkt.
/// Der Zähler zeigt "insgesamt geliefert minus Startwert des letzten Zurücksetzens".
/// Jedes Zurücksetzen bleibt als eigene Zeile erhalten (wer, wann).
/// </summary>
public class LieferZaehlerReset
{
    [Key]
    public int Id { get; set; }

    /// <summary>Insgesamt gelieferte Menge (kg) zum Zeitpunkt des Zurücksetzens.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal StartwertKg { get; set; }

    public DateTime ZurueckgesetztAm { get; set; }

    [StringLength(100)]
    public string? ZurueckgesetztVon { get; set; }
}
