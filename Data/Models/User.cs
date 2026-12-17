using System.ComponentModel.DataAnnotations;

namespace LegelisteApp.Data.Models;

public class User
{
    [Key]
    public int Id { get; set; }

    [Required]
    [StringLength(50)]
    public required string Username { get; set; }

    [Required]
    public required string PasswordHash { get; set; }

    [Required]
    public UserRole Role { get; set; }

    public bool IsActive { get; set; } = true;
    public bool MustChangePassword { get; set; } = false;

    /// <summary>Fehlgeschlagene Anmeldungen in Folge (wird bei Erfolg zurückgesetzt).</summary>
    public int FailedLoginCount { get; set; }

    /// <summary>Gesperrt bis (UTC) nach zu vielen Fehlversuchen. Null = nicht gesperrt.</summary>
    public DateTime? LockedUntil { get; set; }
}
