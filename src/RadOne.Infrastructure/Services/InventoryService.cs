using Microsoft.EntityFrameworkCore;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.Domain.Entities;
using RadOne.Domain.Errors;
using RadOne.Domain.Primitives;

namespace RadOne.Infrastructure.Services;

public sealed class InventoryService : IInventoryService
{
    private readonly Data.RadOneDbContext _db;
    private readonly Audit.IAuditWriter _audit;

    public InventoryService(Data.RadOneDbContext db, Audit.IAuditWriter audit)
    {
        _db = db;
        _audit = audit;
    }

    public async Task<IReadOnlyList<ProductDto>> ListProductsAsync(long companyId, CancellationToken ct = default)
    {
        var products = await _db.Set<Product>().AsNoTracking()
            .Where(p => p.CompanyId == companyId)
            .OrderBy(p => p.Code)
            .ToListAsync(ct);

        var moveRows = await _db.Set<StockMove>().AsNoTracking()
            .Where(m => m.CompanyId == companyId)
            .Select(m => new { m.ProductId, m.MoveType, m.Quantity })
            .ToListAsync(ct);

        return products.Select(p =>
        {
            decimal balance = 0;
            foreach (var m in moveRows.Where(x => x.ProductId == p.Id))
            {
                balance += m.MoveType switch
                {
                    StockMoveType.In => m.Quantity,
                    StockMoveType.Out => -m.Quantity,
                    StockMoveType.Adjust => m.Quantity,
                    _ => 0
                };
            }

            return new ProductDto(
                p.Id, p.Code, p.Name, p.Unit, p.MinStock,
                balance, StockCalculator.IsBelowMinimum(balance, p.MinStock),
                p.IsActive, p.IncomeAccountId, p.ExpenseAccountId);
        }).ToList();
    }

    public async Task<ProductDto> CreateProductAsync(CreateProductRequest request, CancellationToken ct = default)
    {
        var product = Product.Create(
            request.CompanyId, request.Code, request.Name,
            request.Unit, request.MinStock,
            request.IncomeAccountId, request.ExpenseAccountId);

        _db.Set<Product>().Add(product);
        await _db.SaveChangesAsync(ct);

        await _audit.WriteAsync("PRODUCT_CREATE", "Product", product.Id,
            null, null, request.CompanyId,
            after: new { product.Code, product.Name });

        return new ProductDto(
            product.Id, product.Code, product.Name, product.Unit, product.MinStock,
            0, false, product.IsActive, product.IncomeAccountId, product.ExpenseAccountId);
    }

    public async Task<ProductDto> UpdateProductAsync(UpdateProductRequest request, CancellationToken ct = default)
    {
        var p = await _db.Set<Product>().FirstAsync(x => x.Id == request.Id, ct);
        p.Update(request.Name, request.Unit, request.MinStock,
            request.IncomeAccountId, request.ExpenseAccountId);
        await _db.SaveChangesAsync(ct);

        await _audit.WriteAsync("PRODUCT_UPDATE", "Product", p.Id,
            null, null, p.CompanyId, after: new { p.Name, p.MinStock });

        var products = await ListProductsAsync(p.CompanyId, ct);
        return products.First(x => x.Id == p.Id);
    }

    public async Task DeactivateProductAsync(long id, CancellationToken ct = default)
    {
        var p = await _db.Set<Product>().FirstAsync(x => x.Id == id, ct);
        p.Deactivate();
        await _db.SaveChangesAsync(ct);
        await _audit.WriteAsync("PRODUCT_DEACTIVATE", "Product", id, null, null, p.CompanyId);
    }

    public async Task<StockMoveDto> AddMoveAsync(CreateStockMoveRequest request, CancellationToken ct = default)
    {
        var type = request.MoveType.ToLowerInvariant() switch
        {
            "in" => StockMoveType.In,
            "out" => StockMoveType.Out,
            "adjust" => StockMoveType.Adjust,
            _ => throw new DomainException(ErrorCodes.NotAuthorized,
                "نوع حرکت نامعتبر است (In / Out / Adjust).")
        };

        var date = VoucherService.ParseSolarDate(request.MoveDate);
        var move = StockMove.Create(
            request.CompanyId, request.ProductId, type,
            request.Quantity, request.UnitPrice, date,
            request.CreatedBy, description: request.Description);

        _db.Set<StockMove>().Add(move);
        await _db.SaveChangesAsync(ct);

        await _audit.WriteAsync("STOCK_MOVE", "StockMove", move.Id,
            request.CreatedBy, null, request.CompanyId,
            after: new { Type = type.ToString(), request.Quantity, request.UnitPrice });

        var product = await _db.Set<Product>().AsNoTracking()
            .FirstAsync(p => p.Id == request.ProductId, ct);

        return new StockMoveDto(
            move.Id, product.Id, product.Name, type.ToString(),
            move.Quantity, move.UnitPrice,
            move.Quantity * move.UnitPrice,
            move.MoveDate.ToString(), move.Description);
    }

    public async Task<IReadOnlyList<StockMoveDto>> ListMovesAsync(
        long companyId, long? productId = null, CancellationToken ct = default)
    {
        var q = _db.Set<StockMove>().AsNoTracking()
            .Where(m => m.CompanyId == companyId);
        if (productId is long pid)
            q = q.Where(m => m.ProductId == pid);

        var moves = await q.OrderByDescending(m => m.MoveDate)
            .ThenByDescending(m => m.Id)
            .Take(200)
            .ToListAsync(ct);

        var productIds = moves.Select(m => m.ProductId).Distinct().ToList();
        var products = await _db.Set<Product>().AsNoTracking()
            .Where(p => productIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.Name, ct);

        return moves.Select(m =>
        {
            products.TryGetValue(m.ProductId, out var name);
            return new StockMoveDto(
                m.Id, m.ProductId, name ?? "?", m.MoveType.ToString(),
                m.Quantity, m.UnitPrice, m.Quantity * m.UnitPrice,
                m.MoveDate.ToString(), m.Description);
        }).ToList();
    }

    public async Task<StockDashboardDto> DashboardAsync(long companyId, CancellationToken ct = default)
    {
        var products = await ListProductsAsync(companyId, ct);
        var moves = await ListMovesAsync(companyId, null, ct);

        var totalValue = products.Sum(p => p.CurrentStock *
            (moves.Where(m => m.ProductId == p.Id).Select(m => m.UnitPrice).DefaultIfEmpty(0).Max()));

        return new StockDashboardDto(
            products.Count,
            products.Count(p => p.IsBelowMinimum),
            totalValue,
            products,
            moves.Take(10).ToList());
    }
}

public sealed class ProductConfiguration :
    Microsoft.EntityFrameworkCore.IEntityTypeConfiguration<Product>
{
    public void Configure(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<Product> b)
    {
        b.ToTable("products");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityAlwaysColumn();
        b.Property(x => x.CompanyId).IsRequired();
        b.Property(x => x.Code).HasMaxLength(32).IsRequired();
        b.HasIndex(x => new { x.CompanyId, x.Code }).IsUnique();
        b.Property(x => x.Name).HasMaxLength(128).IsRequired();
        b.Property(x => x.Unit).HasMaxLength(32);
        b.Property(x => x.MinStock).HasPrecision(18, 3);
        b.Property(x => x.IsActive).HasDefaultValue(true);
    }
}

public sealed class StockMoveConfiguration :
    Microsoft.EntityFrameworkCore.IEntityTypeConfiguration<StockMove>
{
    public void Configure(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<StockMove> b)
    {
        b.ToTable("stock_moves");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityAlwaysColumn();
        b.Property(x => x.CompanyId).IsRequired();
        b.Property(x => x.ProductId).IsRequired();
        b.HasIndex(x => new { x.CompanyId, x.ProductId });
        b.Property(x => x.MoveType).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Quantity).HasPrecision(18, 3);
        b.Property(x => x.UnitPrice).HasPrecision(18, 2);
        b.Property(x => x.VoucherId);
        b.Property(x => x.Description).HasMaxLength(512);
        b.Property(x => x.MoveDate)
            .HasConversion(new Converters.SolarDateToIntConverter())
            .HasColumnName("move_date");
    }
}
