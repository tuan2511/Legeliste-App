using System.Security.Claims;
using LegelisteApp.Data;
using LegelisteApp.Data.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LegelisteApp.Services;

public class AuthService
{
    private readonly IDbContextFactory<AppDbContext> _dbContextFactory;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly PasswordHasher<User> _passwordHasher;

    private readonly ILogger<AuthService> _logger;

    public AuthService(IDbContextFactory<AppDbContext> dbContextFactory, IHttpContextAccessor httpContextAccessor, ILogger<AuthService> logger)
    {
        _dbContextFactory = dbContextFactory;
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;
        _passwordHasher = new PasswordHasher<User>();
    }

    public enum LoginErgebnis { Erfolgreich, Fehlgeschlagen, Gesperrt }

    private const int MaxFehlversuche = 5;
    private static readonly TimeSpan Sperrdauer = TimeSpan.FromMinutes(15);

    // Zum Vergleichen, wenn es den Benutzer nicht gibt: gleich lange Rechenzeit, damit man
    // an der Antwortzeit nicht erkennt, ob ein Benutzername existiert
    private static readonly string DummyHash = new PasswordHasher<User>().HashPassword(new User { Username = "", PasswordHash = "" }, Guid.NewGuid().ToString());

    public async Task<LoginErgebnis> LoginAsync(string username, string password)
    {
        await using var context = await _dbContextFactory.CreateDbContextAsync();
        var user = await context.Users.FirstOrDefaultAsync(u => u.Username == username);

        // Protokoll für Auffälligkeiten (Passwort-Raten). Kein Passwort im Log.
        var ip = _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

        if (user == null)
        {
            _logger.LogWarning("Anmeldung fehlgeschlagen: unbekannter Benutzer von {Ip}", ip);
            _passwordHasher.VerifyHashedPassword(new User { Username = "", PasswordHash = "" }, DummyHash, password);
            return LoginErgebnis.Fehlgeschlagen;
        }

        // Nach zu vielen Fehlversuchen kurz sperren (Schutz gegen Passwort-Raten)
        if (user.LockedUntil is DateTime bis && bis > DateTime.UtcNow)
        {
            _logger.LogWarning("Anmeldung abgewiesen: Konto {UserId} gesperrt, von {Ip}", user.Id, ip);
            return LoginErgebnis.Gesperrt;
        }

        var result = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
        if (result == PasswordVerificationResult.Failed || !user.IsActive)
        {
            if (result == PasswordVerificationResult.Failed)
            {
                user.FailedLoginCount++;
                _logger.LogWarning("Anmeldung fehlgeschlagen: falsches Passwort für Konto {UserId} von {Ip}", user.Id, ip);
                if (user.FailedLoginCount >= MaxFehlversuche)
                {
                    _logger.LogWarning("Konto {UserId} nach {Anzahl} Fehlversuchen für {Minuten} Minuten gesperrt", user.Id, MaxFehlversuche, Sperrdauer.TotalMinutes);
                    user.LockedUntil = DateTime.UtcNow.Add(Sperrdauer);
                    user.FailedLoginCount = 0;
                }
                await context.SaveChangesAsync();
            }
            return user.LockedUntil > DateTime.UtcNow ? LoginErgebnis.Gesperrt : LoginErgebnis.Fehlgeschlagen;
        }

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
            user.PasswordHash = _passwordHasher.HashPassword(user, password);
        if (user.FailedLoginCount != 0 || user.LockedUntil != null || result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.FailedLoginCount = 0;
            user.LockedUntil = null;
            await context.SaveChangesAsync();
        }

        return await AnmeldenAsync(user) ? LoginErgebnis.Erfolgreich : LoginErgebnis.Fehlgeschlagen;
    }

    /// <summary>Claim, solange der Benutzer sein vom Admin vergebenes Passwort noch ändern muss.</summary>
    public const string PasswortWechselClaim = "legeliste:pwwechsel";
    public const int MinPasswortLaenge = 8;

    // Setzt das Anmelde-Cookie (neu). Nötig nach Login und nach eigener Passwortänderung,
    // weil sich dabei der Sitzungsstempel ändert.
    private async Task<bool> AnmeldenAsync(User user)
    {
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.Name, user.Username),
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Role, user.Role.ToString()),
            new Claim(SitzungsStempel.ClaimTyp, SitzungsStempel.Berechnen(user))
        };
        if (user.MustChangePassword) claims.Add(new Claim(PasswortWechselClaim, "1"));

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        if (_httpContextAccessor.HttpContext == null) return false;
        // Dauerhaftes Cookie: Anmeldung hält 14 Tage (siehe Program.cs), auch wenn der Browser geschlossen wird
        await _httpContextAccessor.HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal,
            new AuthenticationProperties { IsPersistent = true });
        return true;
    }

    /// <summary>
    /// Eigenes Passwort ändern. Gibt eine Fehlermeldung zurück oder null bei Erfolg.
    /// Andere Geräte des Benutzers werden dabei abgemeldet (Sitzungsstempel), dieses bleibt angemeldet.
    /// </summary>
    public async Task<string?> PasswortAendernAsync(int userId, string aktuell, string neu, string wiederholung)
    {
        if (string.IsNullOrEmpty(neu) || neu.Length < MinPasswortLaenge)
            return $"Das neue Passwort muss mindestens {MinPasswortLaenge} Zeichen lang sein.";
        if (neu != wiederholung) return "Die beiden neuen Passwörter stimmen nicht überein.";
        if (neu == aktuell) return "Das neue Passwort muss sich vom bisherigen unterscheiden.";

        await using var context = await _dbContextFactory.CreateDbContextAsync();
        var user = await context.Users.FirstOrDefaultAsync(u => u.Id == userId && u.IsActive);
        if (user == null) return "Benutzer nicht gefunden.";
        if (_passwordHasher.VerifyHashedPassword(user, user.PasswordHash, aktuell) == PasswordVerificationResult.Failed)
        {
            _logger.LogWarning("Passwortänderung abgelehnt: falsches aktuelles Passwort für Konto {UserId}", user.Id);
            return "Das aktuelle Passwort ist falsch.";
        }

        user.PasswordHash = _passwordHasher.HashPassword(user, neu);
        user.MustChangePassword = false;
        await context.SaveChangesAsync();
        _logger.LogInformation("Konto {UserId} hat sein Passwort geändert", user.Id);
        await AnmeldenAsync(user);
        return null;
    }

    public async Task LogoutAsync()
    {
        if (_httpContextAccessor.HttpContext != null)
        {
            await _httpContextAccessor.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }
        
    }
}
