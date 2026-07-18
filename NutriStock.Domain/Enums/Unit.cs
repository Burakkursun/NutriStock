namespace NutriStock.Domain.Enums;

/// <summary>
/// Faz 1 (Sprint 1C) — birim seti endüstriyel ihtiyaca genişletildi.
///
/// DİKKAT: Değerler int olarak saklanıyor — mevcut üyelerin SIRASI ASLA
/// değiştirilemez, yeni üye yalnız SONA eklenir (KG=0, Litre=1, Piece=2
/// üretim verisinde yaşıyor).
///
/// Türkçe görünen adlar istemcide eşlenir (mobil: src/utils/units.js).
/// API her zaman enum adını taşır ("Box", "Meter"...) — dil bağımsız sözleşme.
/// </summary>
public enum Unit
{
    KG = 0,          // Kilogram
    Litre = 1,       // Litre
    Piece = 2,       // Adet
    Gram = 3,        // Gram
    Box = 4,         // Koli
    Package = 5,     // Paket
    Meter = 6,       // Metre
    SquareMeter = 7, // Metrekare (m²)
    Ton = 8,         // Ton
    Roll = 9         // Rulo
}
