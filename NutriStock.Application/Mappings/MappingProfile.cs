using AutoMapper;
using NutriStock.Domain.Entities;
using NutriStock.Application.DTOs;
using System.Linq;
using System;

namespace NutriStock.Application.Mappings;

public class MappingProfile : Profile
{
    public MappingProfile()
    {
        CreateMap<Product, ProductDto>();

        CreateMap<Product, InventoryItemDto>()
            // Sum across batches with null-safety
            .ForMember(dest => dest.TotalQuantity, opt => opt.MapFrom(src =>
                src.StockBatches != null ? src.StockBatches.Sum(sb => sb.Quantity) : 0m))

            // Nearest expiration of any batch that still has stock
            .ForMember(dest => dest.NearestExpirationDate, opt => opt.MapFrom(src =>
                (src.StockBatches != null && src.StockBatches.Any(sb => sb.Quantity > 0))
                    ? src.StockBatches
                        .Where(sb => sb.Quantity > 0)
                        .OrderBy(sb => sb.ExpirationDate)
                        .Select(sb => (DateTime?)sb.ExpirationDate)
                        .FirstOrDefault()
                    : null))

            // Legacy free-text location on Product
            .ForMember(dest => dest.Location, opt => opt.MapFrom(src => src.Location ?? ""))

            // ─── Phase 1: physical storage from the nearest-expiration batch ───
            // We anchor the displayed location to the same batch whose date is shown,
            // so the user sees: "Use the batch in Shelf A-1, Ana Depo, expiring soon."
            .ForMember(dest => dest.ShelfCode, opt => opt.MapFrom(src =>
                (src.StockBatches != null && src.StockBatches.Any(sb => sb.Quantity > 0))
                    ? src.StockBatches
                        .Where(sb => sb.Quantity > 0)
                        .OrderBy(sb => sb.ExpirationDate)
                        .Select(sb => sb.Shelf != null ? sb.Shelf.ShelfCode : "")
                        .FirstOrDefault() ?? ""
                    : ""))

            .ForMember(dest => dest.WarehouseName, opt => opt.MapFrom(src =>
                (src.StockBatches != null && src.StockBatches.Any(sb => sb.Quantity > 0))
                    ? src.StockBatches
                        .Where(sb => sb.Quantity > 0)
                        .OrderBy(sb => sb.ExpirationDate)
                        .Select(sb => sb.Shelf != null && sb.Shelf.Warehouse != null
                            ? sb.Shelf.Warehouse.Name
                            : "")
                        .FirstOrDefault() ?? ""
                    : ""))

            .ForMember(dest => dest.BatchCount, opt => opt.MapFrom(src =>
                src.StockBatches != null
                    ? src.StockBatches.Count(sb => sb.Quantity > 0)
                    : 0))

            // Enum -> string for JSON friendliness
            .ForMember(dest => dest.Unit, opt => opt.MapFrom(src => src.Unit.ToString()))

            // Faz 1 (Sprint 1C): fotoğraf var mı? İstemci true görünce
            // GET /api/Inventory/{id}/image çağırır.
            .ForMember(dest => dest.HasImage, opt => opt.MapFrom(src =>
                src.ImageFileName != null && src.ImageFileName != ""));
    }
}