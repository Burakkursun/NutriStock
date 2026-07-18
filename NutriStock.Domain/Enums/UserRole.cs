namespace NutriStock.Domain.Enums;

/// <summary>
/// Sprint 5D — role tag on a User account.
/// Faz 1 (Sprint 1A) — expanded to the four-tier corporate model:
///
///   Admin   → everything: user management, wipe, system configuration.
///   Manager → Yönetici: Staff yetkileri + silme, cari/ödeme, firma profili.
///   Staff   → Personel: günlük operasyon — stok girişi/çıkışı/düzeltme,
///             belge oluşturma, sayım. Silemez, finansal işlem yapamaz.
///   Viewer  → Görüntüleyici: salt-okunur (patron/denetçi profili) — tüm
///             listeler ve raporlar açık, hiçbir yazma işlemi yok.
///
/// Stored as string in the database so role names appear human-readable in
/// pgAdmin and so adding new roles later doesn't shift existing values.
/// The authorization policies live in Program.cs:
///   CanOperate = Admin | Manager | Staff
///   CanManage  = Admin | Manager
///   Admin-only endpoints use [Authorize(Roles = "Admin")] directly.
/// </summary>
public enum UserRole
{
    Admin = 0,
    Staff = 1,
    Manager = 2,
    Viewer = 3
}

/// <summary>
/// Faz 1 — tek doğruluk kaynağı: geçerli rol adları ve normalizasyon.
/// Register/Update komutları serbest metin rol girişini buradan geçirir.
/// </summary>
public static class UserRoles
{
    public const string Admin = "Admin";
    public const string Manager = "Manager";
    public const string Staff = "Staff";
    public const string Viewer = "Viewer";

    public static readonly string[] All = { Admin, Manager, Staff, Viewer };

    /// <summary>Case-insensitive eşleme; bilinmeyen değer → null.</summary>
    public static string? Normalize(string? role)
    {
        if (string.IsNullOrWhiteSpace(role)) return null;
        foreach (var r in All)
        {
            if (string.Equals(r, role.Trim(), StringComparison.OrdinalIgnoreCase))
                return r;
        }
        return null;
    }
}
