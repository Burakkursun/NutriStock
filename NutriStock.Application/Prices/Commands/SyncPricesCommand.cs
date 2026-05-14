using MediatR;
using NutriStock.Application.Interfaces;

namespace NutriStock.Application.Prices.Commands;

public record SyncPricesCommand : IRequest<bool>;

public class SyncPricesCommandHandler : IRequestHandler<SyncPricesCommand, bool>
{
    private readonly IScraperService _scraperService;

    public SyncPricesCommandHandler(IScraperService scraperService)
    {
        _scraperService = scraperService;
    }

    public async Task<bool> Handle(SyncPricesCommand request, CancellationToken cancellationToken)
    {
        await _scraperService.ScrapePricesAsync(cancellationToken);
        return true;
    }
}
