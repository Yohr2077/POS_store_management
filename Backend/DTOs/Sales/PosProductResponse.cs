namespace Backend.DTOs.Sales;

/// <summary>
/// An active product as seen by the POS. AvailableQuantity counts only lots that can be
/// sold today: not expired, and with an ExpiryDate when the Category requires one.
/// </summary>
public sealed record PosProductResponse(
    Guid ProductId,
    string Sku,
    string? Barcode,
    string Name,
    string CategoryName,
    string UnitName,
    decimal SellingPrice,
    decimal AvailableQuantity);
