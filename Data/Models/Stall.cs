using System.ComponentModel.DataAnnotations;

namespace LegelisteApp.Data.Models;

public class Stall
{
    [Key]
    public int Id { get; set; }

    [Required]
    [StringLength(100)]
    public required string Name { get; set; }

    /// <summary>Name des laufenden Durchgangs, z. B. "Stall A – 2026/1". Null bei Altdaten.</summary>
    [StringLength(100)]
    public string? DurchgangName { get; set; }

    [Required]
    [Range(0, int.MaxValue, ErrorMessage = "Der Anfangsbestand darf nicht negativ sein.")]
    public int AnfangsbestandTiere { get; set; }

    [Required]
    [DataType(DataType.Date)]
    public DateTime Einstallungsdatum { get; set; }

    /// <summary>Anzahl Tage, für die eine Futter-/Wasser-Ablesung in diesem Stall gilt (null/1 = täglich).</summary>
    public int? FutterWasserZyklusTage { get; set; }

    /// <summary>Tag, an dem der gesamte Bestand ausgestallt wurde (null = Stall ist belegt). Wird nur vom Admin auf der Stallseite gesetzt.</summary>
    [DataType(DataType.Date)]
    public DateTime? AusstallungsDatum { get; set; }

    /// <summary>Silo, aus dem dieser Stall Futter bekommt (null = Lieferungen kommen direkt von auÃŸen).</summary>
    public int? SiloId { get; set; }

    public Silo? Silo { get; set; }

    public bool IstAusgestalltAm(DateTime date) => AusstallungsDatum is DateTime d && d.Date <= date.Date;

    // Navigation property
    public ICollection<DailyEntry> DailyEntries { get; set; } = new List<DailyEntry>();
    public ICollection<StallDurchgang> Durchgaenge { get; set; } = new List<StallDurchgang>();
}
