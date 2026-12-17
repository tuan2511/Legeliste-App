using System.Security.Claims;
using LegelisteApp.Data;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.EntityFrameworkCore;

namespace LegelisteApp.Services;

/// <summary>
/// Eine offene Blazor-Verbindung prüft die Anmeldung sonst nie wieder. Dieser Provider prüft alle
/// paar Minuten, ob der Benutzer noch aktiv ist und Passwort/Rolle unverändert sind.
/// </summary>
public class RevalidierenderAuthStateProvider(ILoggerFactory loggerFactory, IDbContextFactory<AppDbContext> dbFactory)
    : RevalidatingServerAuthenticationStateProvider(loggerFactory)
{
    protected override TimeSpan RevalidationInterval => TimeSpan.FromMinutes(5);

    protected override async Task<bool> ValidateAuthenticationStateAsync(AuthenticationState authenticationState, CancellationToken cancellationToken)
    {
        var principal = authenticationState.User;
        if (principal.Identity?.IsAuthenticated != true) return true;
        return await IstGueltigAsync(dbFactory, principal, cancellationToken);
    }

    public static async Task<bool> IstGueltigAsync(IDbContextFactory<AppDbContext> dbFactory, ClaimsPrincipal principal, CancellationToken ct = default)
    {
        var idText = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var stempel = principal.FindFirst(SitzungsStempel.ClaimTyp)?.Value;
        if (!int.TryParse(idText, out var id) || stempel == null) return false;

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id, ct);
        return user != null && user.IsActive && SitzungsStempel.Berechnen(user) == stempel;
    }
}
