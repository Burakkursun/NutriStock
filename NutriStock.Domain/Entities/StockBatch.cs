namespace NutriStock.Domain.Entities;

public class StockBatch
{
    public Guid Id { get; set; } = Guid.NewGuid();
    
    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;

    public Guid ShelfId { get; set; }
    public Shelf Shelf { get; set; } = null!;

    public decimal Quantity { get; set; }
    public DateTime ExpirationDate { get; set; }
    public DateTime ReceivedDate { get; set; } = DateTime.UtcNow;
}
