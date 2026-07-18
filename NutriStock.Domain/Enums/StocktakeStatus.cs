namespace NutriStock.Domain.Enums;

/// <summary>
/// Faz 3B — fiziksel sayım oturumunun durumu.
///   Open      — sayım sürüyor; kalemler eklenip güncellenebilir.
///   Completed — fark onaylandı, stok düzeltmeleri (CountAdjust) uygulandı.
///   Cancelled — iptal; hiçbir stok değişmedi.
/// </summary>
public enum StocktakeStatus
{
    Open = 0,
    Completed = 1,
    Cancelled = 2
}
