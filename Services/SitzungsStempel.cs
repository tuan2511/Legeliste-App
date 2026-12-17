using System.Security.Cryptography;
using System.Text;
using LegelisteApp.Data.Models;

namespace LegelisteApp.Services;

/// <summary>
/// Kurzer Fingerabdruck aus Passwort-Hash, Rolle und Aktiv-Status. Er steht im Anmelde-Cookie.
/// Ändert der Admin Passwort, Rolle oder Status, passt der Stempel nicht mehr und alle
/// bestehenden Anmeldungen dieses Benutzers (auch auf anderen Geräten) werden beendet.
/// </summary>
public static class SitzungsStempel
{
    public const string ClaimTyp = "legeliste:stempel";

    public static string Berechnen(User user)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{user.PasswordHash}|{user.Role}|{user.IsActive}"));
        return Convert.ToHexString(bytes, 0, 16);
    }
}
