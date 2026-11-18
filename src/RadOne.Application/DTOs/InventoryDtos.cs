namespace RadOne.Application.DTOs;

public record ProductDto(
    long Id,
    string Code,
    string Name,
    string? Unit,
    decimal MinStock,
    decimal CurrentStock,
    bool IsBelowMinimum,
    bool IsActive,
    long? IncomeAccountId,
    long? ExpenseAccountId);

public record CreateProductRequest(
    long CompanyId,
    string Code,
    string Name,
    string? Unit = null,
    decimal MinStock = 0,
    long? IncomeAccountId = null,
    long? ExpenseAccountId = null);

public record UpdateProductRequest(
    long Id,
    string Name,
    string? Unit,
    decimal MinStock,
    long? IncomeAccountId,
    long? ExpenseAccountId);

public record StockMoveDto(
    long Id,
    long ProductId,
    string ProductName,
    string MoveType,
    decimal Quantity,
    decimal UnitPrice,
    decimal Total,
    string MoveDate,
    string? Description);

public record CreateStockMoveRequest(
    long CompanyId,
    long ProductId,
    string MoveType, // In | Out | Adjust
    decimal Quantity,
    decimal UnitPrice,
    string MoveDate,
    long CreatedBy,
    string? Description = null);

public record StockDashboardDto(
    int ProductCount,
    int BelowMinCount,
    decimal TotalStockValue,
    IReadOnlyList<ProductDto> Products,
    IReadOnlyList<StockMoveDto> RecentMoves);
