using LegelisteApp.Data;
using LegelisteApp.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace LegelisteApp.Services;

/// <summary>
/// Futterbestände nach dem Silo-Modell (Notion: "Futterlieferungen"):
/// Lieferung ins Silo = Silo plus. Futterlieferung im Formular = Umbuchung (Silo des Stalls minus, Stall plus).
/// Hat ein Stall kein Silo, kommt die Lieferung aus dem Formular direkt von außen.
/// </summary>
public static class FutterBilanz
{
    public record SiloBestand(int SiloId, string Name, decimal GeliefertKg, decimal UmgebuchtKg, int AnzahlStaelle)
    {
        public decimal BestandKg => GeliefertKg - UmgebuchtKg;
    }

    public static async Task<List<SiloBestand>> SiloBestaendeAsync(AppDbContext context)
    {
        var silos = await context.Silos.AsNoTracking().OrderBy(s => s.Name).ToListAsync();

        var geliefert = await context.FeedDeliveries
            .Where(f => f.SiloId != null)
            .GroupBy(f => f.SiloId!.Value)
            .Select(g => new { SiloId = g.Key, Kg = g.Sum(f => f.AmountKg) })
            .ToListAsync();

        // Umbuchungen: freigegebene Formular-Lieferungen aller Durchgänge an Ställe, die aus diesem Silo beliefert werden
        var umgebucht = await context.DailyEntries
            .Where(e => e.Status == EntryStatus.Freigegeben && e.FutterlieferungKg != null && e.Stall!.SiloId != null)
            .GroupBy(e => e.Stall!.SiloId!.Value)
            .Select(g => new { SiloId = g.Key, Kg = g.Sum(e => e.FutterlieferungKg ?? 0) })
            .ToListAsync();

        var staelle = await context.Stalls
            .Where(s => s.SiloId != null)
            .GroupBy(s => s.SiloId!.Value)
            .Select(g => new { SiloId = g.Key, Anzahl = g.Count() })
            .ToListAsync();

        return silos.Select(s => new SiloBestand(
                s.Id,
                s.Name,
                geliefert.FirstOrDefault(x => x.SiloId == s.Id)?.Kg ?? 0,
                umgebucht.FirstOrDefault(x => x.SiloId == s.Id)?.Kg ?? 0,
                staelle.FirstOrDefault(x => x.SiloId == s.Id)?.Anzahl ?? 0))
            .ToList();
    }
}
