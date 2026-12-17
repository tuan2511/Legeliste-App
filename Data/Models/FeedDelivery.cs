using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LegelisteApp.Data.Models;

public class FeedDelivery
{
    [Key]
    public int Id { get; set; }

    [Required]
    [DataType(DataType.Date)]
    public DateTime Date { get; set; }

    /// <summary>
    /// Optional: Dem Stall zugeordnete Lieferung. Altdaten: direkte Lieferung an einen Stall ohne Silo.
    /// </summary>
    public int? StallId { get; set; }

    [ForeignKey(nameof(StallId))]
    public Stall? Stall { get; set; }

    /// <summary>
    /// Gelieferte Menge in Kilogramm.
    /// </summary>
    /// <summary>
    /// Lieferung ins Silo (Normalfall). Null bei Altdaten, die direkt an einen Stall gingen.
    /// </summary>
    public int? SiloId { get; set; }

    [ForeignKey(nameof(SiloId))]
    public Silo? Silo { get; set; }

    [Required]
    [Column(TypeName = "decimal(18,2)")]
    public decimal AmountKg { get; set; }

    [MaxLength(500)]
    public string? Notes { get; set; }
}
