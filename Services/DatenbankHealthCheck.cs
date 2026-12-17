using LegelisteApp.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace LegelisteApp.Services;

/// <summary>Prüft für /health, ob die Datenbank erreichbar ist.</summary>
public class DatenbankHealthCheck(IDbContextFactory<AppDbContext> dbFactory) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            return await db.Database.CanConnectAsync(cancellationToken)
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("Datenbank nicht erreichbar");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Datenbank nicht erreichbar", ex);
        }
    }
}
