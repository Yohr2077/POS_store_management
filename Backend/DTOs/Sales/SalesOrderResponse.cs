namespace Backend.DTOs.Sales;

/// <summary>A completed sale with its product snapshots, lot allocations and payment.</summary>
public sealed record SalesOrderResponse(
    Guid SalesOrderId,
    string OrderCode,
    Guid EmployeeId,
    string? EmployeeName,
    DateTimeOffset CreatedAt,
    decimal Subtotal,
    decimal TotalAmount,
    string Status,
    IReadOnlyList<SalesOrderLineResponse> Lines,
    PaymentResponse? Payment);

/// <summary>A sold product. Sku, ProductName, UnitName and UnitPrice are checkout snapshots.</summary>
public sealed record SalesOrderLineResponse(
    Guid SalesOrderLineId,
    Guid ProductId,
    string Sku,
    string ProductName,
    string UnitName,
    decimal Quantity,
    decimal UnitPrice,
    decimal LineTotal,
    IReadOnlyList<SalesOrderLineLotResponse> Lots);

/// <summary>Quantity of a sales line taken from one inventory lot (FEFO).</summary>
public sealed record SalesOrderLineLotResponse(
    Guid LotId,
    string? LotCode,
    DateOnly? ExpiryDate,
    decimal Quantity);

/// <summary>The single payment of a sale.</summary>
public sealed record PaymentResponse(
    Guid PaymentId,
    string PaymentMethod,
    decimal Amount,
    DateTimeOffset PaidAt,
    Guid ConfirmedByEmployeeId);

/// <summary>Summary row for the sales list.</summary>
public sealed record SalesOrderListItemResponse(
    Guid SalesOrderId,
    string OrderCode,
    Guid EmployeeId,
    string? EmployeeName,
    DateTimeOffset CreatedAt,
    decimal TotalAmount,
    string Status,
    string? PaymentMethod);
