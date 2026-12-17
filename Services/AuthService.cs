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

    public AuthService(IDbContextFactory<AppDbContext> dbContextFactory, IHttpContextAccessor httpContextAccessor)
    {
        _dbContextFactory = dbContextFactory;
        _httpContextAccessor = httpContextAccessor;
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

        if (user == null)
        {
            _passwordHasher.VerifyHashedPassword(new User { Username = "", PasswordHash = "" }, DummyHash, password);
            return LoginErgebnis.Fehlgeschlagen;
        }

        // Nach zu vielen Fehlversuchen kurz sperren (Schutz gegen Passwort-Raten)
        if (user.LockedUntil is DateTime bis && bis > DateTime.UtcNow)
            return LoginErgebnis.Gesperrt;

        var result = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
        if (result == PasswordVerificationResult.Failed || !user.IsActive)
        {
            if (result == PasswordVerificationResult.Failed)
            {
                user.FailedLoginCount++;
                if (user.FailedLoginCount >= MaxFehlversuche)
                {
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

        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.Name, user.Username),
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Role, user.Role.ToString()),
            new Claim(SitzungsStempel.ClaimTyp, SitzungsStempel.Berechnen(user))
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        if (_httpContextAccessor.HttpContext != null)
        {
            // Dauerhaftes Cookie: Anmeldung hält 14 Tage (siehe Program.cs), auch wenn der Browser geschlossen wird
            await _httpContextAccessor.HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal,
                new AuthenticationProperties { IsPersistent = true });
            return LoginErgebnis.Erfolgreich;
        }

        return LoginErgebnis.Fehlgeschlagen;
    }

    public async Task LogoutAsync()
    {
        if (_httpContextAccessor.HttpContext != null)
        {
            await _httpContextAccessor.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }
        
    }
}
