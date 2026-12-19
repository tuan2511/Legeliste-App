using System.Security.Claims;
using System.Text.Json;
using LegelisteApp.Data;
using LegelisteApp.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace LegelisteApp.Services;

/// <summary>
/// Schnittstelle für das Offline-Formular (wwwroot/offline). Notion: "Offline-Formular".
/// Das Formular lädt die Stammdaten vorab, speichert Einträge ohne Netz im Gerät und
/// sendet sie später hierher. Gibt es für Stall und Tag schon einen Eintrag, wird nichts
/// überschrieben; der Eintrag landet als Hinweis für den Admin in OfflineKonflikte.
/// </summary>
public static class OfflineFormularApi
{
    public record OfflineEintrag(
        Guid OfflineId,
        DateTime Date,
        int StallId,
        DateTime ErfasstAm,
        int? Verluste,
        int? ZugaengeTiere,
        int? Eier1Wahl,
        int? Eier2Wahl,
        decimal? FutterKg,
        decimal? WasserLiter,
        decimal? FutterlieferungKg,
        string? LichtVon,
        string? LichtBis,
        string?[]? Kontrollzeiten,
        string?[]? AuslaufVon,
        string?[]? AuslaufBis,
        decimal? Eigewicht,
        decimal? KoerpergewichtKg,
        string? Bemerkungen);

    public static void MapOfflineFormularApi(this WebApplication app)
    {
        var api = app.MapGroup("/api/offline").RequireAuthorization();

        // Stammdaten zum Vorladen: Ställe, Zyklus, letzte Lichtzeit, angemeldeter Benutzer
        api.MapGet("/stammdaten", async (ClaimsPrincipal user, IDbContextFactory<AppDbContext> dbFactory) =>
        {
            using var context = await dbFactory.CreateDbContextAsync();
            var stalls = await context.Stalls.AsNoTracking().OrderBy(s => s.Name).ToListAsync();
            var letzteLicht = await context.DailyEntries.AsNoTracking()
                .Where(e => e.DurchgangId == null && e.LichtVon != null && e.LichtBis != null)
                .GroupBy(e => e.StallId)
                .Select(g => g.OrderByDescending(e => e.Date).Select(e => new { e.StallId, e.LichtVon, e.LichtBis }).First())
                .ToListAsync();
            // Auslaufzeiten vom letzten Eintrag je Stall (auch "kein Auslauf"), wie im normalen Formular
            var letzteAuslauf = await context.DailyEntries.AsNoTracking()
                .Where(e => e.DurchgangId == null)
                .GroupBy(e => e.StallId)
                .Select(g => g.OrderByDescending(e => e.Date).Select(e => new
                {
                    e.StallId,
                    e.Auslaufzeit1Von, e.Auslaufzeit1Bis, e.Auslaufzeit2Von, e.Auslaufzeit2Bis,
                    e.Auslaufzeit3Von, e.Auslaufzeit3Bis, e.Auslaufzeit4Von, e.Auslaufzeit4Bis
                }).First())
                .ToListAsync();
            var auslaufJeStall = letzteAuslauf.ToDictionary(a => a.StallId, a => new[]
                {
                    (Von: a.Auslaufzeit1Von, Bis: a.Auslaufzeit1Bis), (Von: a.Auslaufzeit2Von, Bis: a.Auslaufzeit2Bis),
                    (Von: a.Auslaufzeit3Von, Bis: a.Auslaufzeit3Bis), (Von: a.Auslaufzeit4Von, Bis: a.Auslaufzeit4Bis)
                }
                .Where(z => !string.IsNullOrEmpty(z.Von) || !string.IsNullOrEmpty(z.Bis))
                .Select(z => new { von = z.Von, bis = z.Bis })
                .ToList());

            return Results.Ok(new
            {
                benutzer = user.Identity?.Name,
                geladenAm = DateTime.Now,
                staelle = stalls.Select(s => new
                {
                    id = s.Id,
                    name = s.Name,
                    zyklusTage = s.FutterWasserZyklusTage,
                    ausstallungsDatum = s.AusstallungsDatum?.ToString("yyyy-MM-dd"),
                    lichtVon = letzteLicht.FirstOrDefault(l => l.StallId == s.Id)?.LichtVon,
                    lichtBis = letzteLicht.FirstOrDefault(l => l.StallId == s.Id)?.LichtBis,
                    // null = noch kein Eintrag, [] = zuletzt kein Auslauf
                    auslauf = auslaufJeStall.GetValueOrDefault(s.Id)
                })
            });
        });

        api.MapPost("/eintraege", [Microsoft.AspNetCore.Mvc.RequestSizeLimit(64 * 1024)] async (HttpContext http, OfflineEintrag e, ClaimsPrincipal user, IDbContextFactory<AppDbContext> dbFactory) =>
        {
            // Nur JSON annehmen: ein fremdes Formular kann keinen JSON-Request ohne CORS-Preflight senden
            if (http.Request.ContentType?.StartsWith("application/json", StringComparison.OrdinalIgnoreCase) != true)
                return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);

            if (!int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
                return Results.Unauthorized();

            if (e.OfflineId == Guid.Empty) return Fehler("Eintrag ohne Kennung.");
            if (e.Date.Date > DateTime.Today) return Fehler("Datum darf nicht in der Zukunft liegen.");
            if (new decimal?[] { e.Verluste, e.ZugaengeTiere, e.Eier1Wahl, e.Eier2Wahl, e.FutterKg, e.WasserLiter,
                                 e.FutterlieferungKg, e.Eigewicht, e.KoerpergewichtKg }.Any(v => v < 0))
                return Fehler("Zahlenwerte dürfen nicht negativ sein.");

            using var context = await dbFactory.CreateDbContextAsync();
            if (!await context.Users.AnyAsync(u => u.Id == userId && u.IsActive)) return Results.Unauthorized();

            // Wiederholtes Senden desselben Eintrags (z. B. Antwort ging verloren)
            if (await context.DailyEntries.AnyAsync(d => d.OfflineId == e.OfflineId))
                return Results.Ok(new { status = "gespeichert" });
            if (await context.OfflineKonflikte.AnyAsync(k => k.OfflineId == e.OfflineId))
                return Results.Ok(new { status = "konflikt" });

            var stall = await context.Stalls.FindAsync(e.StallId);
            if (stall == null) return Fehler("Stall nicht gefunden.");
            if (stall.IstAusgestalltAm(e.Date))
                return Fehler($"Stall {stall.Name} wurde am {stall.AusstallungsDatum:dd.MM.yyyy} ausgestallt.");

            var datum = e.Date.Date;
            if (await context.DailyEntries.AnyAsync(d => d.StallId == e.StallId && d.Date == datum))
            {
                context.OfflineKonflikte.Add(new OfflineKonflikt
                {
                    OfflineId = e.OfflineId,
                    StallId = e.StallId,
                    Date = datum,
                    CreatorId = userId,
                    ErfasstAm = e.ErfasstAm.Kind == DateTimeKind.Utc ? e.ErfasstAm.ToLocalTime() : e.ErfasstAm,
                    DatenJson = JsonSerializer.Serialize(e)
                });
                await context.SaveChangesAsync();
                return Results.Ok(new { status = "konflikt" });
            }

            string? Slot(string?[]? arr, int i) => arr != null && arr.Length > i && !string.IsNullOrWhiteSpace(arr[i]) ? arr[i] : null;

            context.DailyEntries.Add(new DailyEntry
            {
                Date = datum,
                CreatedAt = DateTime.Now,
                StallId = e.StallId,
                CreatorId = userId,
                Status = EntryStatus.WartetAufFreigabe,
                OfflineId = e.OfflineId,
                Verluste = e.Verluste ?? 0,
                ZugaengeTiere = e.ZugaengeTiere,
                Eier1Wahl = e.Eier1Wahl ?? 0,
                Eier2Wahl = e.Eier2Wahl ?? 0,
                FutterKg = e.FutterKg ?? 0,
                WasserLiter = e.WasserLiter ?? 0,
                FutterlieferungKg = e.FutterlieferungKg,
                FutterWasserZyklusBis = stall.FutterWasserZyklusTage is int zt && zt > 1 ? datum.AddDays(zt - 1) : null,
                LichtVon = e.LichtVon,
                LichtBis = e.LichtBis,
                Kontrollzeit1 = Slot(e.Kontrollzeiten, 0),
                Kontrollzeit2 = Slot(e.Kontrollzeiten, 1),
                Kontrollzeit3 = Slot(e.Kontrollzeiten, 2),
                Kontrollzeit4 = Slot(e.Kontrollzeiten, 3),
                Auslaufzeit1Von = Slot(e.AuslaufVon, 0),
                Auslaufzeit1Bis = Slot(e.AuslaufBis, 0),
                Auslaufzeit2Von = Slot(e.AuslaufVon, 1),
                Auslaufzeit2Bis = Slot(e.AuslaufBis, 1),
                Auslaufzeit3Von = Slot(e.AuslaufVon, 2),
                Auslaufzeit3Bis = Slot(e.AuslaufBis, 2),
                Auslaufzeit4Von = Slot(e.AuslaufVon, 3),
                Auslaufzeit4Bis = Slot(e.AuslaufBis, 3),
                Eigewicht = e.Eigewicht,
                Koerpergewicht = e.KoerpergewichtKg * 1000,
                Bemerkungen = string.IsNullOrWhiteSpace(e.Bemerkungen) ? null : e.Bemerkungen.Trim()[..Math.Min(500, e.Bemerkungen.Trim().Length)]
            });

            try
            {
                await context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Gleichzeitig hat jemand denselben Stall/Tag gespeichert: als Konflikt ablegen
                context.ChangeTracker.Clear();
                context.OfflineKonflikte.Add(new OfflineKonflikt
                {
                    OfflineId = e.OfflineId, StallId = e.StallId, Date = datum, CreatorId = userId,
                    ErfasstAm = e.ErfasstAm.Kind == DateTimeKind.Utc ? e.ErfasstAm.ToLocalTime() : e.ErfasstAm, DatenJson = JsonSerializer.Serialize(e)
                });
                await context.SaveChangesAsync();
                return Results.Ok(new { status = "konflikt" });
            }
            return Results.Ok(new { status = "gespeichert" });
        });
    }

    private static IResult Fehler(string text) => Results.BadRequest(new { status = "fehler", text });
}
