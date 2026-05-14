using NutriStock.Domain.Enums;

namespace NutriStock.Domain.Entities;

public class Warehouse
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public TempType TempType { get; set; }

    public ICollection<Shelf> Shelves { get; set; } = new List<Shelf>();
}
