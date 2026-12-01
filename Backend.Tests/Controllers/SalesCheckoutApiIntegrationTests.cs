using System.Data.Common;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Backend.Authorization;
using Backend.Controllers;
using Backend.Data;
using Backend.DependencyInjection;
using Backend.ExceptionHandling;
using Backend.Models;
using Backend.Options;
using Backend.Repositories;
using Backend.Services;
using Backend.Tests.Helpers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests.Controllers;

/// <summary>
/// POS checkout, FEFO, sales lookup and POS product search against in-memory SQLite.
/// SQLite runs the full Controller -> Service -> Repository path and enforces the schema
/// constraints, but it ignores the SQL Server lock hints (LockInventoriesForUpdateAsync and
/// the Category locks are no-ops here), so these tests do not prove concurrency safety.
/// </summary>
public sealed class SalesCheckoutApiIntegrationTests
{
    static SalesCheckoutApiIntegrationTests()
    {
        SqliteTestProvider.Initialize();
    }

    [Fact]
    public async Task CashCheckoutCreatesCompletedOrderPaymentMovementsAndDeductsInventory()
    {
        await using var host = await SalesTestHost.CreateAsync();
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var product = await host.CreateProductAsync(price: 12.50m);
        var lot = await host.AddLotStockAsync(product, "LOT-1", host.Today.AddDays(10), 10m);

        using var response = await host.CheckoutAsync(cashier.AccessToken, "CASH", (product, 3m));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var json = await ReadJsonAsync(response);
        var root = json.RootElement;
        var orderId = root.GetProperty("salesOrderId").GetGuid();
        Assert.EndsWith($"/api/v1/sales/{orderId}", response.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal("COMPLETED", root.GetProperty("status").GetString());
        Assert.Equal(37.50m, root.GetProperty("subtotal").GetDecimal());
        Assert.Equal(37.50m, root.GetProperty("totalAmount").GetDecimal());
        Assert.Equal(cashier.EmployeeId, root.GetProperty("employeeId").GetGuid());
        var payment = root.GetProperty("payment");
        Assert.Equal("CASH", payment.GetProperty("paymentMethod").GetString());
        Assert.Equal(37.50m, payment.GetProperty("amount").GetDecimal());
        Assert.Equal(cashier.EmployeeId, payment.GetProperty("confirmedByEmployeeId").GetGuid());

        var state = await host.ReadStateAsync();
        var order = Assert.Single(state.Orders);
        Assert.Equal(orderId, order.SalesOrderId);
        Assert.Equal(cashier.EmployeeId, order.EmployeeId);
        Assert.Equal(host.UtcNow.UtcDateTime, order.CreatedAt);
        var storedPayment = Assert.Single(state.Payments);
        Assert.Equal(host.UtcNow.UtcDateTime, storedPayment.PaidAt);
        var movement = Assert.Single(state.Movements);
        Assert.Equal(StockMovementTypes.Sale, movement.MovementType);
        Assert.Null(movement.ReceivingId);
        Assert.Equal(orderId, movement.SalesOrderId);
        Assert.Equal(lot, movement.LotId);
        Assert.Equal(3m, movement.QuantityChange);
        Assert.Equal(cashier.UserId, movement.CreatedBy);
        Assert.Equal(7m, state.QuantityOf(lot));
    }

    [Fact]
    public async Task QrCheckoutRecordsManuallyConfirmedQrPayment()
    {
        await using var host = await SalesTestHost.CreateAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var product = await host.CreateProductAsync(price: 20m);
        await host.AddLotStockAsync(product, "LOT-1", null, 5m);

        using var response = await host.CheckoutAsync(manager.AccessToken, "qr", (product, 2m));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var state = await host.ReadStateAsync();
        var payment = Assert.Single(state.Payments);
        Assert.Equal(PaymentMethods.Qr, payment.PaymentMethod);
        Assert.Equal(40m, payment.Amount);
        Assert.Equal(manager.EmployeeId, payment.ConfirmedByEmployeeId);
    }

    [Fact]
    public async Task OrderCodeUsesBmGuidFormatAndIsUniquePerOrder()
    {
        await using var host = await SalesTestHost.CreateAsync();
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var product = await host.CreateProductAsync(price: 1m);
        await host.AddLotStockAsync(product, "LOT-1", null, 10m);

        using var first = await host.CheckoutAsync(cashier.AccessToken, "CASH", (product, 1m));
        using var second = await host.CheckoutAsync(cashier.AccessToken, "CASH", (product, 1m));

        var codes = (await host.ReadStateAsync()).Orders.Select(order => order.OrderCode).ToArray();
        Assert.Equal(2, codes.Distinct().Count());
        Assert.All(codes, code =>
        {
            Assert.Matches(new Regex("^BM-[0-9a-f]{32}$"), code);
            Assert.Equal(35, code.Length);
        });
    }

    [Fact]
    public async Task LinesSnapshotProductDataAndRoundLineTotals()
    {
        await using var host = await SalesTestHost.CreateAsync();
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var first = await host.CreateProductAsync(price: 3.33m, sku: "SKU-A", name: "Milk", unitName: "bottle");
        var second = await host.CreateProductAsync(price: 0.10m, sku: "SKU-B", name: "Candy", unitName: "piece");
        await host.AddLotStockAsync(first, "LOT-A", null, 10m);
        await host.AddLotStockAsync(second, "LOT-B", null, 10m);

        using var response = await host.CheckoutAsync(
            cashier.AccessToken,
            "CASH",
            (first, 1.555m),
            (second, 0.005m));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var json = await ReadJsonAsync(response);
        var orderId = json.RootElement.GetProperty("salesOrderId").GetGuid();

        // 1.555 x 3.33 = 5.17815 -> 5.18; 0.005 x 0.10 = 0.0005 -> 0.00.
        Assert.Equal(5.18m, json.RootElement.GetProperty("subtotal").GetDecimal());
        await host.RenameProductAsync(first, "Renamed milk", 99m);

        var lines = (await host.ReadStateAsync()).Lines.OrderBy(line => line.SkuSnapshot).ToArray();
        Assert.Equal(("SKU-A", "Milk", "bottle", 1.555m, 3.33m, 5.18m),
            (lines[0].SkuSnapshot, lines[0].ProductNameSnapshot, lines[0].UnitNameSnapshot,
                lines[0].Quantity, lines[0].UnitPrice, lines[0].LineTotal));
        Assert.Equal(("SKU-B", "Candy", "piece", 0.005m, 0.10m, 0.00m),
            (lines[1].SkuSnapshot, lines[1].ProductNameSnapshot, lines[1].UnitNameSnapshot,
                lines[1].Quantity, lines[1].UnitPrice, lines[1].LineTotal));

        using var detail = await host.GetAsync($"/api/v1/sales/{orderId}", cashier.AccessToken);
        using var detailJson = await ReadJsonAsync(detail);
        var detailLine = detailJson.RootElement.GetProperty("lines")[0];
        Assert.Equal("Milk", detailLine.GetProperty("productName").GetString());
        Assert.Equal(3.33m, detailLine.GetProperty("unitPrice").GetDecimal());
    }

    [Fact]
    public async Task FefoAllocatesEarliestExpiryFirstAndNoExpiryLotsLast()
    {
        await using var host = await SalesTestHost.CreateAsync();
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var product = await host.CreateProductAsync(price: 1m);
        var noExpiry = await host.AddLotStockAsync(product, "NO-EXP", null, 10m, createdMinutesAgo: 500);
        var late = await host.AddLotStockAsync(product, "LATE", host.Today.AddDays(30), 2m, createdMinutesAgo: 400);
        var soonNewer = await host.AddLotStockAsync(product, "SOON-NEW", host.Today.AddDays(3), 2m, createdMinutesAgo: 10);
        var soonOlder = await host.AddLotStockAsync(product, "SOON-OLD", host.Today.AddDays(3), 2m, createdMinutesAgo: 20);

        using var response = await host.CheckoutAsync(cashier.AccessToken, "CASH", (product, 7m));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var json = await ReadJsonAsync(response);
        var lots = json.RootElement.GetProperty("lines")[0].GetProperty("lots")
            .EnumerateArray()
            .Select(item => (item.GetProperty("lotId").GetGuid(), item.GetProperty("quantity").GetDecimal()))
            .ToArray();
        Assert.Equal(new[] { (soonOlder, 2m), (soonNewer, 2m), (late, 2m), (noExpiry, 1m) }, lots);

        var state = await host.ReadStateAsync();
        Assert.Equal(0m, state.QuantityOf(soonOlder));
        Assert.Equal(0m, state.QuantityOf(soonNewer));
        Assert.Equal(0m, state.QuantityOf(late));
        Assert.Equal(9m, state.QuantityOf(noExpiry));
    }

    [Fact]
    public async Task ExpiredLotsAreNotSoldAndLotsExpiringTodayAre()
    {
        await using var host = await SalesTestHost.CreateAsync();
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var product = await host.CreateProductAsync(price: 1m);
        var expired = await host.AddLotStockAsync(product, "EXPIRED", host.Today.AddDays(-1), 100m, createdMinutesAgo: 100);
        var today = await host.AddLotStockAsync(product, "TODAY", host.Today, 2m);

        using var tooMuch = await host.CheckoutAsync(cashier.AccessToken, "CASH", (product, 3m));
        Assert.Equal(HttpStatusCode.Conflict, tooMuch.StatusCode);

        using var exact = await host.CheckoutAsync(cashier.AccessToken, "CASH", (product, 2m));
        Assert.Equal(HttpStatusCode.Created, exact.StatusCode);
        var state = await host.ReadStateAsync();
        var allocation = Assert.Single(state.LineLots);
        Assert.Equal(today, allocation.LotId);
        Assert.Equal(100m, state.QuantityOf(expired));
        Assert.Equal(0m, state.QuantityOf(today));
        Assert.DoesNotContain(state.Movements, movement => movement.LotId == expired);
    }

    [Fact]
    public async Task NoExpiryLotsAreNotSoldWhenTheCategoryRequiresExpiry()
    {
        await using var host = await SalesTestHost.CreateAsync();
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var product = await host.CreateProductAsync(price: 1m, requiresExpiryDate: true);
        var noExpiry = await host.AddLotStockAsync(product, "NO-EXP", null, 50m, createdMinutesAgo: 100);
        var dated = await host.AddLotStockAsync(product, "DATED", host.Today.AddDays(5), 1m);

        using var tooMuch = await host.CheckoutAsync(cashier.AccessToken, "CASH", (product, 2m));
        Assert.Equal(HttpStatusCode.Conflict, tooMuch.StatusCode);
        using var problem = await ReadJsonAsync(tooMuch);
        Assert.Equal(product, problem.RootElement.GetProperty("productId").GetGuid());

        using var ok = await host.CheckoutAsync(cashier.AccessToken, "CASH", (product, 1m));
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
        var state = await host.ReadStateAsync();
        Assert.Equal(dated, Assert.Single(state.LineLots).LotId);
        Assert.Equal(50m, state.QuantityOf(noExpiry));
    }

    [Fact]
    public async Task InsufficientStockReturns409AndLeavesNoSalesData()
    {
        await using var host = await SalesTestHost.CreateAsync();
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var enough = await host.CreateProductAsync(price: 1m);
        var scarce = await host.CreateProductAsync(price: 1m);
        var enoughLot = await host.AddLotStockAsync(enough, "LOT-E", null, 10m);
        var scarceLot = await host.AddLotStockAsync(scarce, "LOT-S", null, 1m);

        using var response = await host.CheckoutAsync(
            cashier.AccessToken,
            "CASH",
            (enough, 5m),
            (scarce, 2m));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var problem = await ReadJsonAsync(response);
        Assert.Equal("Insufficient sellable stock.", problem.RootElement.GetProperty("title").GetString());
        await AssertNoSalesDataAsync(host);
        var state = await host.ReadStateAsync();
        Assert.Equal(10m, state.QuantityOf(enoughLot));
        Assert.Equal(1m, state.QuantityOf(scarceLot));
    }

    [Fact]
    public async Task FailureWhileSavingRollsBackOrderPaymentMovementsAndInventory()
    {
        await using var host = await SalesTestHost.CreateAsync();
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var product = await host.CreateProductAsync(price: 1m);
        var lot = await host.AddLotStockAsync(product, "LOT-1", null, 10m);
        await host.ExecuteSqlAsync(
            "CREATE TRIGGER FailSaleMovementInsert BEFORE INSERT ON StockMovements "
            + "BEGIN SELECT RAISE(ABORT, 'simulated stock movement failure'); END;");

        using var response = await host.CheckoutAsync(cashier.AccessToken, "CASH", (product, 4m));

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("simulated", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("StockMovements", body, StringComparison.OrdinalIgnoreCase);
        await AssertNoSalesDataAsync(host);
        Assert.Equal(10m, (await host.ReadStateAsync()).QuantityOf(lot));
    }

    [Fact]
    public async Task AllocationsMatchLineQuantitiesPaymentMatchesTotalAndStockIsDeductedOnce()
    {
        await using var host = await SalesTestHost.CreateAsync();
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var first = await host.CreateProductAsync(price: 2.25m);
        var second = await host.CreateProductAsync(price: 7m);
        await host.AddLotStockAsync(first, "F-1", host.Today.AddDays(1), 1.25m);
        await host.AddLotStockAsync(first, "F-2", host.Today.AddDays(2), 5m);
        await host.AddLotStockAsync(second, "S-1", null, 3m);
        var before = await host.ReadStateAsync();

        using var response = await host.CheckoutAsync(
            cashier.AccessToken,
            "CASH",
            (first, 3.5m),
            (second, 3m));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var after = await host.ReadStateAsync();
        foreach (var line in after.Lines)
        {
            Assert.Equal(
                line.Quantity,
                after.LineLots.Where(item => item.SalesOrderLineId == line.SalesOrderLineId).Sum(item => item.Quantity));
            Assert.Equal(
                line.Quantity,
                after.Movements.Where(item => item.ProductId == line.ProductId).Sum(item => item.QuantityChange));
        }

        var order = Assert.Single(after.Orders);
        Assert.Equal(after.Lines.Sum(line => line.LineTotal), order.Subtotal);
        Assert.Equal(order.Subtotal, order.TotalAmount);
        Assert.Equal(order.TotalAmount, Assert.Single(after.Payments).Amount);
        Assert.Equal(7.88m + 21m, order.TotalAmount);
        Assert.Equal(before.TotalQuantity(first) - 3.5m, after.TotalQuantity(first));
        Assert.Equal(before.TotalQuantity(second) - 3m, after.TotalQuantity(second));
        Assert.All(after.Inventories, inventory => Assert.True(inventory.QuantityOnHand >= 0m));
    }

    [Fact]
    public async Task ClientSuppliedPricesTotalsAndEmployeeAreIgnored()
    {
        await using var host = await SalesTestHost.CreateAsync();
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var other = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var product = await host.CreateProductAsync(price: 15m);
        await host.AddLotStockAsync(product, "LOT-1", null, 10m);

        using var response = await host.SendAsync(
            HttpMethod.Post,
            "/api/v1/sales/checkout",
            cashier.AccessToken,
            new
            {
                employeeId = other.EmployeeId,
                subtotal = 0.01m,
                totalAmount = 0.01m,
                paymentMethod = "CASH",
                lines = new[]
                {
                    new { productId = product, quantity = 2m, unitPrice = 0.01m, lineTotal = 0.01m }
                }
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var state = await host.ReadStateAsync();
        var order = Assert.Single(state.Orders);
        Assert.Equal(cashier.EmployeeId, order.EmployeeId);
        Assert.Equal(30m, order.TotalAmount);
        Assert.Equal(15m, Assert.Single(state.Lines).UnitPrice);
        Assert.Equal(cashier.EmployeeId, Assert.Single(state.Payments).ConfirmedByEmployeeId);
        Assert.Equal(30m, state.Payments[0].Amount);
    }

    [Fact]
    public async Task CashierSeesOnlyOwnOrdersWhileManagerSeesAllAndAdminIsForbidden()
    {
        await using var host = await SalesTestHost.CreateAsync();
        var cashierA = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var cashierB = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var admin = await host.AddUserAsync(RoleAuthorizationPolicies.AdminRole);
        var product = await host.CreateProductAsync(price: 1m);
        await host.AddLotStockAsync(product, "LOT-1", null, 10m);
        using var orderA = await host.CheckoutAsync(cashierA.AccessToken, "CASH", (product, 1m));
        using var orderAJson = await ReadJsonAsync(orderA);
        var orderAId = orderAJson.RootElement.GetProperty("salesOrderId").GetGuid();

        using var listB = await host.GetAsync("/api/v1/sales", cashierB.AccessToken);
        Assert.Equal(HttpStatusCode.OK, listB.StatusCode);
        using var listBJson = await ReadJsonAsync(listB);
        Assert.Equal(0, listBJson.RootElement.GetProperty("totalItems").GetInt32());
        using var detailB = await host.GetAsync($"/api/v1/sales/{orderAId}", cashierB.AccessToken);
        Assert.Equal(HttpStatusCode.NotFound, detailB.StatusCode);

        using var listA = await host.GetAsync("/api/v1/sales", cashierA.AccessToken);
        using var listAJson = await ReadJsonAsync(listA);
        Assert.Equal(orderAId, Assert.Single(listAJson.RootElement.GetProperty("items").EnumerateArray())
            .GetProperty("salesOrderId").GetGuid());
        using var detailA = await host.GetAsync($"/api/v1/sales/{orderAId}", cashierA.AccessToken);
        Assert.Equal(HttpStatusCode.OK, detailA.StatusCode);
        using var detailAJson = await ReadJsonAsync(detailA);
        var lot = detailAJson.RootElement.GetProperty("lines")[0].GetProperty("lots")[0];
        Assert.Equal("LOT-1", lot.GetProperty("lotCode").GetString());
        Assert.Equal("CASH", detailAJson.RootElement.GetProperty("payment").GetProperty("paymentMethod").GetString());

        using var managerDetail = await host.GetAsync($"/api/v1/sales/{orderAId}", manager.AccessToken);
        Assert.Equal(HttpStatusCode.OK, managerDetail.StatusCode);
        using var managerList = await host.GetAsync("/api/v1/sales", manager.AccessToken);
        using var managerListJson = await ReadJsonAsync(managerList);
        Assert.Equal(1, managerListJson.RootElement.GetProperty("totalItems").GetInt32());
        using var missing = await host.GetAsync($"/api/v1/sales/{Guid.NewGuid()}", manager.AccessToken);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        // ADMIN manages accounts only (Task 8.5.13): no POS or sales history access.
        using var adminList = await host.GetAsync("/api/v1/sales", admin.AccessToken);
        Assert.Equal(HttpStatusCode.Forbidden, adminList.StatusCode);
        using var adminDetail = await host.GetAsync($"/api/v1/sales/{orderAId}", admin.AccessToken);
        Assert.Equal(HttpStatusCode.Forbidden, adminDetail.StatusCode);
        using var adminPos = await host.GetAsync("/api/v1/pos/products", admin.AccessToken);
        Assert.Equal(HttpStatusCode.Forbidden, adminPos.StatusCode);
        using var adminCheckout = await host.CheckoutAsync(admin.AccessToken, "CASH", (product, 1m));
        Assert.Equal(HttpStatusCode.Forbidden, adminCheckout.StatusCode);
    }

    [Fact]
    public async Task InvalidCartsAreRejectedWith400AndCreateNothing()
    {
        await using var host = await SalesTestHost.CreateAsync();
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var product = await host.CreateProductAsync(price: 1m);
        await host.AddLotStockAsync(product, "LOT-1", null, 10m);

        object[] invalidBodies =
        [
            new { paymentMethod = "CASH", lines = Array.Empty<object>() },
            new { paymentMethod = "CASH", lines = new[] { new { productId = product, quantity = 0m } } },
            new { paymentMethod = "CASH", lines = new[] { new { productId = product, quantity = -1m } } },
            new { paymentMethod = "CASH", lines = new[] { new { productId = product, quantity = 1.0001m } } },
            new { paymentMethod = "CREDIT", lines = new[] { new { productId = product, quantity = 1m } } },
            new { paymentMethod = "CASH", lines = new[] { new { productId = Guid.Empty, quantity = 1m } } },
            new
            {
                paymentMethod = "CASH",
                lines = new[] { new { productId = product, quantity = 1m }, new { productId = product, quantity = 2m } }
            }
        ];

        foreach (var body in invalidBodies)
        {
            using var response = await host.SendAsync(
                HttpMethod.Post,
                "/api/v1/sales/checkout",
                cashier.AccessToken,
                body);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        await AssertNoSalesDataAsync(host);
    }

    [Fact]
    public async Task UnknownProductIs404AndInactiveProductIs409()
    {
        await using var host = await SalesTestHost.CreateAsync();
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var inactive = await host.CreateProductAsync(price: 1m, isActive: false);
        await host.AddLotStockAsync(inactive, "LOT-1", null, 10m);

        using var unknown = await host.CheckoutAsync(cashier.AccessToken, "CASH", (Guid.NewGuid(), 1m));
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        using var inactiveResponse = await host.CheckoutAsync(cashier.AccessToken, "CASH", (inactive, 1m));
        Assert.Equal(HttpStatusCode.Conflict, inactiveResponse.StatusCode);
        await AssertNoSalesDataAsync(host);
    }

    [Fact]
    public async Task ZeroTotalIsRejectedBecausePaymentMustBePositive()
    {
        await using var host = await SalesTestHost.CreateAsync();
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var free = await host.CreateProductAsync(price: 0m);
        await host.AddLotStockAsync(free, "LOT-1", null, 10m);

        using var response = await host.CheckoutAsync(cashier.AccessToken, "CASH", (free, 1m));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await AssertNoSalesDataAsync(host);
    }

    [Fact]
    public async Task CheckoutRequiresAuthenticationPosRoleAndActiveEmployee()
    {
        await using var host = await SalesTestHost.CreateAsync();
        var warehouse = await host.AddUserAsync(RoleAuthorizationPolicies.WarehouseStaffRole);
        var inactiveEmployee = await host.AddUserAsync(
            RoleAuthorizationPolicies.CashierRole,
            employeeIsActive: false);
        var inactiveAccount = await host.AddUserAsync(
            RoleAuthorizationPolicies.CashierRole,
            userIsActive: false);
        var product = await host.CreateProductAsync(price: 1m);
        await host.AddLotStockAsync(product, "LOT-1", null, 10m);

        using var anonymous = await host.CheckoutAsync(null, "CASH", (product, 1m));
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using var noPos = await host.CheckoutAsync(warehouse.AccessToken, "CASH", (product, 1m));
        Assert.Equal(HttpStatusCode.Forbidden, noPos.StatusCode);
        using var noEmployee = await host.CheckoutAsync(inactiveEmployee.AccessToken, "CASH", (product, 1m));
        Assert.Equal(HttpStatusCode.Forbidden, noEmployee.StatusCode);
        using var noAccount = await host.CheckoutAsync(inactiveAccount.AccessToken, "CASH", (product, 1m));
        Assert.Equal(HttpStatusCode.Forbidden, noAccount.StatusCode);
        using var warehouseSales = await host.GetAsync("/api/v1/sales", warehouse.AccessToken);
        Assert.Equal(HttpStatusCode.Forbidden, warehouseSales.StatusCode);
        await AssertNoSalesDataAsync(host);
    }

    [Fact]
    public async Task PosProductSearchFindsByNameSkuAndExactBarcodeWithSellableStock()
    {
        await using var host = await SalesTestHost.CreateAsync();
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var warehouse = await host.AddUserAsync(RoleAuthorizationPolicies.WarehouseStaffRole);
        var milk = await host.CreateProductAsync(
            price: 25000m,
            sku: "MILK-001",
            name: "Fresh milk",
            barcode: "8930000000017",
            requiresExpiryDate: true);
        await host.CreateProductAsync(price: 1m, sku: "MILK-OLD", name: "Old milk", isActive: false);
        await host.AddLotStockAsync(milk, "VALID", host.Today, 4m);
        await host.AddLotStockAsync(milk, "EXPIRED", host.Today.AddDays(-1), 100m);
        await host.AddLotStockAsync(milk, "NO-EXP", null, 50m);

        // SQLite's instr-based Contains is case-sensitive; SQL Server's default CI collation is not.
        using var byName = await host.GetAsync("/api/v1/pos/products?search=Fresh", cashier.AccessToken);
        Assert.Equal(HttpStatusCode.OK, byName.StatusCode);
        using var byNameJson = await ReadJsonAsync(byName);
        var item = Assert.Single(byNameJson.RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal(milk, item.GetProperty("productId").GetGuid());
        Assert.Equal(25000m, item.GetProperty("sellingPrice").GetDecimal());
        Assert.Equal(4m, item.GetProperty("availableQuantity").GetDecimal());
        Assert.Equal("piece", item.GetProperty("unitName").GetString());

        using var bySku = await host.GetAsync("/api/v1/pos/products?search=MILK-", cashier.AccessToken);
        using var bySkuJson = await ReadJsonAsync(bySku);
        Assert.Equal(1, bySkuJson.RootElement.GetProperty("totalItems").GetInt32());

        using var byBarcode = await host.GetAsync("/api/v1/pos/products?barcode=8930000000017", cashier.AccessToken);
        using var byBarcodeJson = await ReadJsonAsync(byBarcode);
        Assert.Equal(milk, Assert.Single(byBarcodeJson.RootElement.GetProperty("items").EnumerateArray())
            .GetProperty("productId").GetGuid());

        using var partialBarcode = await host.GetAsync("/api/v1/pos/products?barcode=893000", cashier.AccessToken);
        using var partialJson = await ReadJsonAsync(partialBarcode);
        Assert.Equal(0, partialJson.RootElement.GetProperty("totalItems").GetInt32());

        using var paged = await host.GetAsync("/api/v1/pos/products?page=1&pageSize=1", cashier.AccessToken);
        using var pagedJson = await ReadJsonAsync(paged);
        Assert.Equal(1, pagedJson.RootElement.GetProperty("pageSize").GetInt32());
        Assert.Equal(1, pagedJson.RootElement.GetProperty("totalPages").GetInt32());

        using var inventoryForCashier = await host.GetAsync("/api/v1/inventory", cashier.AccessToken);
        Assert.Equal(HttpStatusCode.Forbidden, inventoryForCashier.StatusCode);
        using var posForWarehouse = await host.GetAsync("/api/v1/pos/products", warehouse.AccessToken);
        Assert.Equal(HttpStatusCode.Forbidden, posForWarehouse.StatusCode);
        using var anonymous = await host.GetAsync("/api/v1/pos/products", null);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    private static async Task AssertNoSalesDataAsync(SalesTestHost host)
    {
        var state = await host.ReadStateAsync();
        Assert.Empty(state.Orders);
        Assert.Empty(state.Lines);
        Assert.Empty(state.LineLots);
        Assert.Empty(state.Payments);
        Assert.Empty(state.Movements);
    }

    private static async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response)
    {
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }

    private sealed record SalesUser(Guid UserId, Guid EmployeeId, string AccessToken);

    private sealed record SalesState(
        IReadOnlyList<SalesOrder> Orders,
        IReadOnlyList<SalesOrderLine> Lines,
        IReadOnlyList<SalesOrderLineLot> LineLots,
        IReadOnlyList<Payment> Payments,
        IReadOnlyList<StockMovement> Movements,
        IReadOnlyList<Inventory> Inventories)
    {
        public decimal QuantityOf(Guid lotId) =>
            Inventories.Single(inventory => inventory.LotId == lotId).QuantityOnHand;

        public decimal TotalQuantity(Guid productId) =>
            Inventories.Where(inventory => inventory.ProductId == productId).Sum(inventory => inventory.QuantityOnHand);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class SalesTestHost : IAsyncDisposable
    {
        private static readonly TimeZoneInfo StoreTimeZone =
            TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");

        private readonly WebApplication application;
        private readonly SqliteConnection databaseKeeper;
        private readonly Guid supplierId;

        private SalesTestHost(
            WebApplication application,
            SqliteConnection databaseKeeper,
            Guid supplierId,
            DateTimeOffset utcNow)
        {
            this.application = application;
            this.databaseKeeper = databaseKeeper;
            this.supplierId = supplierId;
            UtcNow = utcNow;
            Today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(utcNow, StoreTimeZone).DateTime);
            Client = application.GetTestClient();
        }

        public HttpClient Client { get; }

        /// <summary>Fixed clock used by the services (whole seconds, close to real time so JWTs validate).</summary>
        public DateTimeOffset UtcNow { get; }

        /// <summary>Store date in Asia/Ho_Chi_Minh for <see cref="UtcNow"/>.</summary>
        public DateOnly Today { get; }

        public static async Task<SalesTestHost> CreateAsync()
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = $"sales-checkout-{Guid.NewGuid():N}",
                Mode = SqliteOpenMode.Memory,
                Cache = SqliteCacheMode.Shared,
                DefaultTimeout = 10
            }.ToString();
            var databaseKeeper = new SqliteConnection(connectionString);
            await databaseKeeper.OpenAsync();
            SqliteTestProvider.RegisterEmailCollation(databaseKeeper);

            var now = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                EnvironmentName = "Development"
            });
            builder.WebHost.UseTestServer();
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"{JwtOptions.SectionName}:SigningKey"] =
                    Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            });
            builder.Services.AddControllers()
                .AddApplicationPart(typeof(SalesController).Assembly);
            builder.Services.AddDbContext<AppDbContext>(options =>
                options.UseSqlite(connectionString)
                    .AddInterceptors(new EmailCollationInterceptor()));
            builder.Services.AddScoped<ICatalogRepository, CatalogRepository>();
            builder.Services.AddScoped<IInventoryRepository, InventoryRepository>();
            builder.Services.AddScoped<IInventoryService, InventoryService>();
            builder.Services.AddScoped<ISalesRepository, SalesRepository>();
            builder.Services.AddScoped<ISalesService, SalesService>();
            builder.Services.AddExceptionHandler<ApiExceptionHandler>();
            builder.Services.AddProblemDetails();
            builder.Services.AddJwtTokenServices();
            builder.Services.AddJwtBearerAuthentication();
            builder.Services.AddSingleton<TimeProvider>(new FixedTimeProvider(now));

            var application = builder.Build();
            var supplierId = Guid.NewGuid();
            await using (var scope = application.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await db.Database.EnsureCreatedAsync();
                db.Roles.AddRange(
                    CreateRole(RoleAuthorizationPolicies.AdminRole),
                    CreateRole(RoleAuthorizationPolicies.ManagerRole),
                    CreateRole(RoleAuthorizationPolicies.CashierRole),
                    CreateRole(RoleAuthorizationPolicies.WarehouseStaffRole));
                db.Suppliers.Add(new Supplier
                {
                    SupplierId = supplierId,
                    Name = $"Supplier-{Guid.NewGuid():N}",
                    IsActive = true
                });
                await db.SaveChangesAsync();
            }

            application.UseExceptionHandler();
            application.UseAuthentication();
            application.UseAuthorization();
            application.MapControllers();
            await application.StartAsync();
            return new SalesTestHost(application, databaseKeeper, supplierId, now);
        }

        public async Task<SalesUser> AddUserAsync(
            string roleCode,
            bool userIsActive = true,
            bool employeeIsActive = true)
        {
            await using var scope = application.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var role = await db.Roles.SingleAsync(item => item.RoleCode == roleCode);
            var employee = new Employee
            {
                EmployeeId = Guid.NewGuid(),
                FullName = $"{roleCode} Employee",
                IsActive = employeeIsActive
            };
            var user = new User
            {
                UserId = Guid.NewGuid(),
                EmployeeId = employee.EmployeeId,
                RoleId = role.RoleId,
                Email = $"{Guid.NewGuid():N}@example.com",
                IsActive = userIsActive,
                Role = role
            };
            user.PasswordHash = new PasswordHasher<User>()
                .HashPassword(user, "test-password-for-sales");
            db.Employees.Add(employee);
            db.Users.Add(user);
            await db.SaveChangesAsync();

            var tokenService = scope.ServiceProvider.GetRequiredService<IAccessTokenService>();
            return new SalesUser(
                user.UserId,
                employee.EmployeeId,
                tokenService.CreateAccessToken(user).AccessToken);
        }

        public async Task<Guid> CreateProductAsync(
            decimal price,
            bool requiresExpiryDate = false,
            string? sku = null,
            string name = "Test product",
            string unitName = "piece",
            string? barcode = null,
            bool isActive = true)
        {
            await using var scope = application.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var category = new Category
            {
                CategoryId = Guid.NewGuid(),
                Name = $"Category-{Guid.NewGuid():N}",
                IsActive = true,
                RequiresExpiryDate = requiresExpiryDate
            };
            var product = new Product
            {
                ProductId = Guid.NewGuid(),
                CategoryId = category.CategoryId,
                Sku = sku ?? $"SKU-{Guid.NewGuid():N}"[..20],
                Barcode = barcode,
                Name = name,
                SellingPrice = price,
                UnitName = unitName,
                IsActive = isActive
            };
            db.Categories.Add(category);
            db.Products.Add(product);
            await db.SaveChangesAsync();
            return product.ProductId;
        }

        public async Task<Guid> AddLotStockAsync(
            Guid productId,
            string lotCode,
            DateOnly? expiryDate,
            decimal quantity,
            int createdMinutesAgo = 0)
        {
            await using var scope = application.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var lot = new InventoryLot
            {
                LotId = Guid.NewGuid(),
                ProductId = productId,
                SupplierId = supplierId,
                LotCode = lotCode,
                ExpiryDate = expiryDate,
                CreatedAt = UtcNow.UtcDateTime.AddMinutes(-createdMinutesAgo)
            };
            db.InventoryLots.Add(lot);
            db.Inventory.Add(new Inventory
            {
                InventoryId = Guid.NewGuid(),
                ProductId = productId,
                LotId = lot.LotId,
                QuantityOnHand = quantity,
                UpdatedAt = UtcNow.UtcDateTime
            });
            await db.SaveChangesAsync();
            return lot.LotId;
        }

        public async Task RenameProductAsync(Guid productId, string name, decimal price)
        {
            await using var scope = application.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var product = await db.Products.SingleAsync(item => item.ProductId == productId);
            product.Name = name;
            product.SellingPrice = price;
            await db.SaveChangesAsync();
        }

        public async Task ExecuteSqlAsync(string sql)
        {
            await using var scope = application.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.ExecuteSqlRawAsync(sql);
        }

        public Task<HttpResponseMessage> CheckoutAsync(
            string? accessToken,
            string paymentMethod,
            params (Guid ProductId, decimal Quantity)[] lines)
        {
            return SendAsync(
                HttpMethod.Post,
                "/api/v1/sales/checkout",
                accessToken,
                new
                {
                    paymentMethod,
                    lines = lines.Select(line => new { productId = line.ProductId, quantity = line.Quantity }).ToArray()
                });
        }

        public Task<HttpResponseMessage> GetAsync(string path, string? accessToken)
        {
            return SendAsync(HttpMethod.Get, path, accessToken, null);
        }

        public async Task<HttpResponseMessage> SendAsync(
            HttpMethod method,
            string path,
            string? accessToken,
            object? body)
        {
            using var request = new HttpRequestMessage(method, path);
            if (accessToken is not null)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            }

            if (body is not null)
            {
                request.Content = JsonContent.Create(body);
            }

            return await Client.SendAsync(request);
        }

        public async Task<SalesState> ReadStateAsync()
        {
            await using var scope = application.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            return new SalesState(
                await db.SalesOrders.AsNoTracking().ToListAsync(),
                await db.SalesOrderLines.AsNoTracking().ToListAsync(),
                await db.SalesOrderLineLots.AsNoTracking().ToListAsync(),
                await db.Payments.AsNoTracking().ToListAsync(),
                await db.StockMovements.AsNoTracking().ToListAsync(),
                await db.Inventory.AsNoTracking().ToListAsync());
        }

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await application.DisposeAsync();
            await databaseKeeper.DisposeAsync();
        }

        private static Role CreateRole(string roleCode)
        {
            return new Role
            {
                RoleId = Guid.NewGuid(),
                RoleCode = roleCode,
                RoleName = roleCode,
                IsSystemRole = true,
                IsActive = true
            };
        }
    }

    private sealed class EmailCollationInterceptor : DbConnectionInterceptor
    {
        public override void ConnectionOpened(
            DbConnection connection,
            ConnectionEndEventData eventData)
        {
            if (connection is SqliteConnection sqliteConnection)
            {
                SqliteTestProvider.RegisterEmailCollation(sqliteConnection);
            }
        }

        public override Task ConnectionOpenedAsync(
            DbConnection connection,
            ConnectionEndEventData eventData,
            CancellationToken cancellationToken = default)
        {
            if (connection is SqliteConnection sqliteConnection)
            {
                SqliteTestProvider.RegisterEmailCollation(sqliteConnection);
            }

            return Task.CompletedTask;
        }
    }
}
