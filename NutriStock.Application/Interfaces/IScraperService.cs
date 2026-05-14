namespace NutriStock.Application.Interfaces;

public interface IScraperService
{
    Task ScrapePricesAsync(CancellationToken cancellationToken);
}
