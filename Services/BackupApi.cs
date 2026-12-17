using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using LegelisteApp.Data;
using Microsoft.EntityFrameworkCore;

namespace LegelisteApp.Services;

/// <summary>
/// Komplett-Backup für Admins (Notion: "Datenbank-Backup").
/// Liefert eine ZIP-Datei mit einer JSON-Datei pro Tabelle. Passwort-Hashes sind bewusst nicht enthalten,
/// damit eine verlorene Backup-Datei keine Anmeldedaten verrät.
/// </summary>
public static class BackupApi
{
    private static readonly JsonSerializerOptions JsonOptionen = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        TypeInfoResolver = new DefaultJsonTypeInfoResolver
        {
            Modifiers =
            {
                // Nur einfache Spalten sichern, keine Navigations-Eigenschaften (Stall, Creator, Listen ...)
                info =>
                {
                    if (info.Kind != JsonTypeInfoKind.Object || !info.Type.Namespace!.StartsWith("LegelisteApp.Data.Models")) return;
                    foreach (var p in info.Properties.ToList())
                    {
                        var t = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
                        var einfach = t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(decimal)
                                      || t == typeof(DateTime) || t == typeof(Guid) || t == typeof(TimeSpan);
                        if (!einfach || p.Name == "PasswordHash") info.Properties.Remove(p);
                    }
                }
            }
        }
    };

    public static void MapBackupApi(this WebApplication app)
    {
        app.MapGet("/api/backup", async (IDbContextFactory<AppDbContext> dbFactory, ILoggerFactory logger, HttpContext http) =>
        {
            using var db = await dbFactory.CreateDbContextAsync();
            var tabellen = new (string Name, object Daten)[]
            {
                ("Users", await db.Users.AsNoTracking().OrderBy(x => x.Id).ToListAsync()),
                ("Stalls", await db.Stalls.AsNoTracking().OrderBy(x => x.Id).ToListAsync()),
                ("StallDurchgaenge", await db.StallDurchgaenge.AsNoTracking().OrderBy(x => x.Id).ToListAsync()),
                ("DailyEntries", await db.DailyEntries.AsNoTracking().OrderBy(x => x.Id).ToListAsync()),
                ("FeedDeliveries", await db.FeedDeliveries.AsNoTracking().OrderBy(x => x.Id).ToListAsync()),
                ("OfflineKonflikte", await db.OfflineKonflikte.AsNoTracking().OrderBy(x => x.Id).ToListAsync()),
                ("Silos", await db.Silos.AsNoTracking().OrderBy(x => x.Id).ToListAsync()),
            };
            var migration = (await db.Database.GetAppliedMigrationsAsync()).LastOrDefault();

            var zip = new MemoryStream();
            using (var archiv = new ZipArchive(zip, ZipArchiveMode.Create, leaveOpen: true))
            {
                foreach (var (name, daten) in tabellen)
                {
                    var eintrag = archiv.CreateEntry(name + ".json", CompressionLevel.Optimal);
                    await using var s = eintrag.Open();
                    await JsonSerializer.SerializeAsync(s, daten, daten.GetType(), JsonOptionen);
                }

                var info = archiv.CreateEntry("LIESMICH.txt");
                await using var w = new StreamWriter(info.Open(), new UTF8Encoding(true));
                await w.WriteAsync(
                    $"Legeliste-App – Komplett-Backup\r\n" +
                    $"Erstellt: {DateTime.Now:dd.MM.yyyy HH:mm} von {http.User.Identity?.Name}\r\n" +
                    $"Datenbank-Stand (letzte Migration): {migration}\r\n\r\n" +
                    "Eine JSON-Datei pro Tabelle, alle Spalten außer den Passwort-Hashes der Benutzer.\r\n" +
                    "Nach einer Wiederherstellung müssen deshalb alle Passwörter neu gesetzt werden.\r\n" +
                    "Datei sicher aufbewahren: Sie enthält alle Betriebsdaten.\r\n");
            }

            logger.CreateLogger("Backup").LogInformation("Backup heruntergeladen von {User}", http.User.Identity?.Name);
            zip.Position = 0;
            return Results.File(zip, "application/zip", $"Legeliste_Backup_{DateTime.Now:yyyy-MM-dd_HHmm}.zip");
        }).RequireAuthorization(p => p.RequireRole("Admin"));
    }
}
