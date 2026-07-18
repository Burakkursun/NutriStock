namespace NutriStock.Domain.Entities;

/// <summary>
/// Faz 1 (Sprint 1D) — denetim izi satırı (SRS #9).
///
/// Her MediatR *Command* çalıştığında AuditBehavior bir satır yazar:
/// kim (UserId + o anki kullanıcı adı), nereden (IP), ne zaman, hangi
/// işlem, başarılı mı ve redaksiyonlu parametre özeti.
///
/// Username SNAPSHOT'tır (FK değil): hesap silinse/adı değişse bile log
/// tarihteki gerçeği söylemeye devam eder — denetim kaydının amacı budur.
/// Login öncesi işlemler (login denemesinin kendisi) UserId=null taşır.
/// </summary>
public class AuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Guid? UserId { get; set; }

    /// <summary>O anki kullanıcı adı; anonim istekte null.</summary>
    public string? Username { get; set; }

    /// <summary>İstek IP'si ("::1", "192.168.1.34"...).</summary>
    public string? IpAddress { get; set; }

    /// <summary>Komut adı, "Command" eki olmadan: "Login", "AddStock", "TransferStock"...</summary>
    public string Action { get; set; } = string.Empty;

    /// <summary>Handler sonucu (varsa Success alanından); exception'da false.</summary>
    public bool Success { get; set; } = true;

    /// <summary>Redaksiyonlu parametre özeti (JSON, max 1000). Parola/token ASLA girmez.</summary>
    public string? Detail { get; set; }
}
