namespace NutriStock.Domain.Entities;

public class Shelf
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string ShelfCode { get; set; } = string.Empty;
    
    public Guid WarehouseId { get; set; }
    public Warehouse Warehouse { get; set; } = null!;
}
