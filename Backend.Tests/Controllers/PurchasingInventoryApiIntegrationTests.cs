using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Data.Common;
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

public sealed class PurchasingInventoryApiIntegrationTests
{
    static PurchasingInventoryApiIntegrationTests()
    {
        SqliteTestProvider.Initialize();
    }

    [Fact]
    public async Task PurchaseReceivingAndInventoryWorkflowDoesNotRequireSupplierPayment()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var admin = await host.AddUserAsync(RoleAuthorizationPolicies.AdminRole);
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var warehouse = await host.AddUserAsync(RoleAuthorizationPolicies.WarehouseStaffRole);

        using var anonymousRequest = host.CreateRequest(
            HttpMethod.Get,
            "/api/v1/purchases");
        using var anonymousResponse = await host.Client.SendAsync(anonymousRequest);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);

        using var cashierRequest = host.CreateRequest(
            HttpMethod.Get,
            "/api/v1/purchases",
            cashier.AccessToken);
        using var cashierResponse = await host.Client.SendAsync(cashierRequest);
        Assert.Equal(HttpStatusCode.Forbidden, cashierResponse.StatusCode);

        // ADMIN manages accounts only (Task 8.5.13): no purchasing, receiving or inventory access.
        foreach (var path in new[] { "/api/v1/purchases", "/api/v1/receivings", "/api/v1/inventory", "/api/v1/inventory/transactions" })
        {
            using var adminRequest = host.CreateRequest(HttpMethod.Get, path, admin.AccessToken);
            using var adminResponse = await host.Client.SendAsync(adminRequest);
            Assert.Equal(HttpStatusCode.Forbidden, adminResponse.StatusCode);
        }

        using var createPurchaseRequest = host.CreateRequest(
            HttpMethod.Post,
            "/api/v1/purchases",
            warehouse.AccessToken,
            new
            {
                supplierId = product.SupplierId,
                lines = new[]
                {
                    new
                    {
                        productId = product.ProductId,
                        orderedQuantity = 2m,
                        unitCost = 120.25m
                    }
                }
            });
        using var createPurchaseResponse = await host.Client.SendAsync(createPurchaseRequest);
        Assert.Equal(HttpStatusCode.Created, createPurchaseResponse.StatusCode);
        using var purchaseJson = JsonDocument.Parse(
            await createPurchaseResponse.Content.ReadAsStringAsync());
        var purchaseId = purchaseJson.RootElement.GetProperty("purchaseId").GetGuid();
        var purchaseLineId = purchaseJson.RootElement
            .GetProperty("lines")[0]
            .GetProperty("purchaseLineId")
            .GetGuid();
        Assert.Equal(
            240.50m,
            purchaseJson.RootElement.GetProperty("totalAmount").GetDecimal());
        Assert.False(purchaseJson.RootElement.TryGetProperty("payments", out _));
        Assert.False(purchaseJson.RootElement.TryGetProperty("amountPaid", out _));
        Assert.False(purchaseJson.RootElement.TryGetProperty("amountOutstanding", out _));

        using var removedPaymentRequest = host.CreateRequest(
            HttpMethod.Post,
            $"/api/v1/purchases/{purchaseId}/payments",
            manager.AccessToken,
            new { amount = 100m, paymentMethod = "CASH", referenceCode = (string?)null });
        using var removedPaymentResponse = await host.Client.SendAsync(removedPaymentRequest);
        Assert.Equal(HttpStatusCode.NotFound, removedPaymentResponse.StatusCode);

        using var openApiRequest = host.CreateRequest(
            HttpMethod.Get,
            "/openapi/v1.json",
            manager.AccessToken);
        using var openApiResponse = await host.Client.SendAsync(openApiRequest);
        Assert.Equal(HttpStatusCode.OK, openApiResponse.StatusCode);
        using var openApiDocument = JsonDocument.Parse(
            await openApiResponse.Content.ReadAsStringAsync());
        var purchasePaths = openApiDocument.RootElement.GetProperty("paths");
        Assert.True(purchasePaths.TryGetProperty("/api/v1/purchases", out _));
        Assert.True(purchasePaths.TryGetProperty("/api/v1/purchases/{id}", out _));
        Assert.True(purchasePaths.TryGetProperty("/api/v1/purchases/{id}/status", out _));
        Assert.True(purchasePaths.TryGetProperty(
            "/api/v1/purchases/{purchaseId}/receiving",
            out _));
        Assert.False(purchasePaths.TryGetProperty(
            "/api/v1/purchases/{id}/payments",
            out _));

        using var purchaseDetailRequest = host.CreateRequest(
            HttpMethod.Get,
            $"/api/v1/purchases/{purchaseId}",
            warehouse.AccessToken);
        using var purchaseDetailResponse = await host.Client.SendAsync(purchaseDetailRequest);
        Assert.Equal(HttpStatusCode.OK, purchaseDetailResponse.StatusCode);
        using var purchaseDetailJson = JsonDocument.Parse(
            await purchaseDetailResponse.Content.ReadAsStringAsync());
        Assert.Equal(
            240.50m,
            purchaseDetailJson.RootElement.GetProperty("totalAmount").GetDecimal());
        Assert.False(purchaseDetailJson.RootElement.TryGetProperty("payments", out _));
        Assert.False(purchaseDetailJson.RootElement.TryGetProperty("amountPaid", out _));

        using var purchaseListRequest = host.CreateRequest(
            HttpMethod.Get,
            "/api/v1/purchases",
            warehouse.AccessToken);
        using var purchaseListResponse = await host.Client.SendAsync(purchaseListRequest);
        Assert.Equal(HttpStatusCode.OK, purchaseListResponse.StatusCode);
        using var purchaseListJson = JsonDocument.Parse(
            await purchaseListResponse.Content.ReadAsStringAsync());
        var listedPurchase = Assert.Single(
            purchaseListJson.RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal(
            240.50m,
            listedPurchase.GetProperty("totalAmount").GetDecimal());
        Assert.False(listedPurchase.TryGetProperty("amountPaid", out _));

        using var createReceivingResponse = await host.CreateDraftReceivingAsync(
            warehouse.AccessToken,
            purchaseId,
            2m);
        Assert.Equal(HttpStatusCode.Created, createReceivingResponse.StatusCode);
        using var receivingJson = JsonDocument.Parse(
            await createReceivingResponse.Content.ReadAsStringAsync());
        var receivingId = receivingJson.RootElement.GetProperty("receivingId").GetGuid();
        Assert.Equal(
            2m,
            receivingJson.RootElement.GetProperty("lines")[0]
                .GetProperty("actualReceivedQuantity")
                .GetDecimal());

        using var updateReceivingRequest = host.CreateRequest(
            HttpMethod.Put,
            $"/api/v1/receivings/{receivingId}",
            warehouse.AccessToken,
            new
            {
                lines = new[]
                {
                    new
                    {
                        purchaseLineId,
                        actualReceivedQuantity = 1.500m,
                        lotCode = "LOT-A",
                        expiryDate = (DateOnly?)null
                    }
                }
            });
        using var updateReceivingResponse = await host.Client.SendAsync(updateReceivingRequest);
        Assert.Equal(HttpStatusCode.OK, updateReceivingResponse.StatusCode);

        using var unauthorizedConfirmRequest = host.CreateRequest(
            HttpMethod.Post,
            $"/api/v1/receivings/{receivingId}/confirm",
            warehouse.AccessToken);
        using var unauthorizedConfirmResponse = await host.Client.SendAsync(
            unauthorizedConfirmRequest);
        Assert.Equal(HttpStatusCode.Forbidden, unauthorizedConfirmResponse.StatusCode);

        using var confirmRequest = host.CreateRequest(
            HttpMethod.Post,
            $"/api/v1/receivings/{receivingId}/confirm",
            manager.AccessToken);
        using var confirmResponse = await host.Client.SendAsync(confirmRequest);
        Assert.Equal(HttpStatusCode.OK, confirmResponse.StatusCode);
        using var confirmedJson = JsonDocument.Parse(
            await confirmResponse.Content.ReadAsStringAsync());
        Assert.Equal(
            ReceivingStatuses.Confirmed,
            confirmedJson.RootElement.GetProperty("status").GetString());
        Assert.Equal(manager.UserId, confirmedJson.RootElement.GetProperty("confirmedBy").GetGuid());

        using var inventoryRequest = host.CreateRequest(
            HttpMethod.Get,
            $"/api/v1/inventory/{product.ProductId}",
            manager.AccessToken);
        using var inventoryResponse = await host.Client.SendAsync(inventoryRequest);
        Assert.Equal(HttpStatusCode.OK, inventoryResponse.StatusCode);
        using var inventoryJson = JsonDocument.Parse(
            await inventoryResponse.Content.ReadAsStringAsync());
        Assert.Equal(
            1.5m,
            inventoryJson.RootElement.GetProperty("quantityOnHand").GetDecimal());

        using var movementsRequest = host.CreateRequest(
            HttpMethod.Get,
            $"/api/v1/inventory/transactions?receivingId={receivingId}",
            manager.AccessToken);
        using var movementsResponse = await host.Client.SendAsync(movementsRequest);
        Assert.Equal(HttpStatusCode.OK, movementsResponse.StatusCode);
        using var movementsJson = JsonDocument.Parse(
            await movementsResponse.Content.ReadAsStringAsync());
        Assert.Equal(
            1,
            movementsJson.RootElement.GetProperty("totalItems").GetInt32());
        Assert.Equal(
            1.5m,
            movementsJson.RootElement.GetProperty("items")[0]
                .GetProperty("quantityChange")
                .GetDecimal());

        using var duplicateConfirmRequest = host.CreateRequest(
            HttpMethod.Post,
            $"/api/v1/receivings/{receivingId}/confirm",
            manager.AccessToken);
        using var duplicateConfirmResponse = await host.Client.SendAsync(duplicateConfirmRequest);
        Assert.Equal(HttpStatusCode.Conflict, duplicateConfirmResponse.StatusCode);

        var state = await host.ReadAsync(async db => new
        {
            InventoryQuantity = await db.Inventory
                .Where(item => item.ProductId == product.ProductId)
                .Select(item => item.QuantityOnHand)
                .SingleAsync(),
            MovementCount = await db.StockMovements.CountAsync(
                movement => movement.ReceivingId == receivingId),
            PurchaseStatus = await db.PurchaseOrders
                .Where(item => item.PurchaseId == purchaseId)
                .Select(item => item.Status)
                .SingleAsync()
        });
        Assert.Equal(1.5m, state.InventoryQuantity);
        Assert.Equal(1, state.MovementCount);
        Assert.Equal(PurchaseStatuses.Received, state.PurchaseStatus);
    }

    [Fact]
    public async Task ConfirmReceivingStoresExpiryRequiredLotInventoryAndMovement()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        await host.SetCategoryRequiresExpiryAsync(product.ProductId, true);
        var purchaseId = await host.CreatePurchaseAsync(
            manager.AccessToken, product.SupplierId, product.ProductId, 4m, 10m);
        var expiry = FutureDate();
        using var created = await host.CreateDraftReceivingAsync(
            manager.AccessToken, purchaseId, 4m, "LOT-EXP", expiry);
        var receivingId = await ReadReceivingIdAsync(created);

        using var confirmed = await host.ConfirmAsync(manager.AccessToken, receivingId);
        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);

        var row = Assert.Single(await host.ReadAsync(db => db.Inventory
            .Include(item => item.InventoryLot)
            .ToListAsync()));
        Assert.NotNull(row.LotId);
        Assert.Equal(4m, row.QuantityOnHand);
        Assert.Equal(expiry, row.InventoryLot!.ExpiryDate);
    }

    [Fact]
    public async Task ConfirmRejectsLotWithoutExpiryWhenCategoryBecameExpiryRequired()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var purchaseId = await host.CreatePurchaseAsync(
            manager.AccessToken, product.SupplierId, product.ProductId, 4m, 10m);
        using var created = await host.CreateDraftReceivingAsync(
            manager.AccessToken, purchaseId, 4m, "LOT-NOEXP");
        var receivingId = await ReadReceivingIdAsync(created);
        await host.SetCategoryRequiresExpiryAsync(product.ProductId, true);

        using var confirmed = await host.ConfirmAsync(manager.AccessToken, receivingId);

        Assert.Equal(HttpStatusCode.Conflict, confirmed.StatusCode);
        using var problem = JsonDocument.Parse(await confirmed.Content.ReadAsStringAsync());
        Assert.Contains(
            "expiry policy",
            problem.RootElement.GetProperty("title").GetString(),
            StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, await host.ReadAsync(db => db.Inventory.CountAsync()));
        Assert.Equal(0, await host.ReadAsync(db => db.StockMovements.CountAsync()));
        Assert.Equal(
            ReceivingStatuses.Draft,
            await host.ReadAsync(db => db.Receivings
                .Where(item => item.ReceivingId == receivingId)
                .Select(item => item.Status)
                .SingleAsync()));
    }

    [Fact]
    public async Task ConfirmCreatesInventoryAndMovementPerLotAndAggregatesProduct()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var purchaseId = await host.CreatePurchaseAsync(
            manager.AccessToken, product.SupplierId, product.ProductId, 100m, 1m);
        var purchaseLineId = await host.GetPurchaseLineIdAsync(purchaseId);
        using var created = await host.SendLinesAsync(
            HttpMethod.Post,
            $"/api/v1/purchases/{purchaseId}/receiving",
            manager.AccessToken,
            (purchaseLineId, 40m, "LOT-A", FutureDate()),
            (purchaseLineId, 35m, "LOT-B", FutureDate().AddDays(1)),
            (purchaseLineId, 25m, "LOT-C", null));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var receivingId = await ReadReceivingIdAsync(created);

        using var confirmed = await host.ConfirmAsync(manager.AccessToken, receivingId);
        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);

        var state = await host.ReadAsync(async db => new
        {
            Rows = await db.Inventory.Include(item => item.InventoryLot).ToListAsync(),
            Movements = await db.StockMovements.ToListAsync()
        });
        Assert.Equal(3, state.Rows.Count);
        Assert.All(state.Rows, row => Assert.NotNull(row.LotId));
        Assert.Equal(
            new[] { 25m, 35m, 40m },
            state.Rows.Select(row => row.QuantityOnHand).Order().ToArray());
        Assert.Equal(3, state.Movements.Count);
        foreach (var row in state.Rows)
        {
            var movement = Assert.Single(state.Movements, item => item.LotId == row.LotId);
            Assert.Equal(row.QuantityOnHand, movement.QuantityChange);
            Assert.Equal(receivingId, movement.ReceivingId);
            Assert.Equal(product.ProductId, movement.ProductId);
        }

        using var detailRequest = host.CreateRequest(
            HttpMethod.Get, $"/api/v1/inventory/{product.ProductId}", manager.AccessToken);
        using var detail = await host.Client.SendAsync(detailRequest);
        using var detailJson = JsonDocument.Parse(await detail.Content.ReadAsStringAsync());
        Assert.Equal(100m, detailJson.RootElement.GetProperty("quantityOnHand").GetDecimal());
        var lots = detailJson.RootElement.GetProperty("lots");
        Assert.Equal(3, lots.GetArrayLength());
        Assert.Equal(
            100m,
            lots.EnumerateArray().Sum(lot => lot.GetProperty("quantityOnHand").GetDecimal()));
        Assert.Equal("LOT-A", lots[0].GetProperty("lotCode").GetString());

        using var listRequest = host.CreateRequest(
            HttpMethod.Get, "/api/v1/inventory", manager.AccessToken);
        using var list = await host.Client.SendAsync(listRequest);
        using var listJson = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        var item = Assert.Single(listJson.RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal(100m, item.GetProperty("quantityOnHand").GetDecimal());
        Assert.Equal(1, listJson.RootElement.GetProperty("totalItems").GetInt32());

        using var movementsRequest = host.CreateRequest(
            HttpMethod.Get,
            $"/api/v1/inventory/transactions?receivingId={receivingId}",
            manager.AccessToken);
        using var movements = await host.Client.SendAsync(movementsRequest);
        using var movementsJson = JsonDocument.Parse(await movements.Content.ReadAsStringAsync());
        var movementItems = movementsJson.RootElement.GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal(3, movementItems.Length);
        Assert.All(movementItems, movement =>
            Assert.False(string.IsNullOrEmpty(movement.GetProperty("lotCode").GetString())));
    }

    [Fact]
    public async Task ConfirmAddsToExistingLotInventoryWithoutDuplicateRows()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var firstPurchase = await host.CreatePurchaseAsync(
            manager.AccessToken, product.SupplierId, product.ProductId, 5m, 1m);
        var secondPurchase = await host.CreatePurchaseAsync(
            manager.AccessToken, product.SupplierId, product.ProductId, 7m, 1m);
        using var first = await host.CreateDraftReceivingAsync(
            manager.AccessToken, firstPurchase, 5m, "Lot-Shared", FutureDate());
        using var second = await host.CreateDraftReceivingAsync(
            manager.AccessToken, secondPurchase, 7m, "LOT-SHARED", FutureDate());
        var firstId = await ReadReceivingIdAsync(first);
        var secondId = await ReadReceivingIdAsync(second);

        using var firstConfirm = await host.ConfirmAsync(manager.AccessToken, firstId);
        using var secondConfirm = await host.ConfirmAsync(manager.AccessToken, secondId);
        Assert.Equal(HttpStatusCode.OK, firstConfirm.StatusCode);
        Assert.Equal(HttpStatusCode.OK, secondConfirm.StatusCode);

        var row = Assert.Single(await host.ReadAsync(db => db.Inventory.ToListAsync()));
        Assert.Equal(12m, row.QuantityOnHand);
        var movements = await host.ReadAsync(db => db.StockMovements.ToListAsync());
        Assert.Equal(2, movements.Count);
        Assert.All(movements, movement => Assert.Equal(row.LotId, movement.LotId));
        Assert.Equal(new[] { 5m, 7m }, movements.Select(m => m.QuantityChange).Order().ToArray());
    }

    [Fact]
    public async Task ConfirmedPurchaseCannotReceiveAgainAndConfirmedReceivingCannotBeConfirmedTwice()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var purchaseId = await host.CreatePurchaseAsync(
            manager.AccessToken, product.SupplierId, product.ProductId, 5m, 1m);
        using var created = await host.CreateDraftReceivingAsync(
            manager.AccessToken, purchaseId, 5m);
        var receivingId = await ReadReceivingIdAsync(created);
        using var confirmed = await host.ConfirmAsync(manager.AccessToken, receivingId);
        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);

        using var again = await host.ConfirmAsync(manager.AccessToken, receivingId);
        using var another = await host.CreateDraftReceivingAsync(
            manager.AccessToken, purchaseId, 1m, "LOT-LATE");

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, another.StatusCode);
        Assert.Equal(5m, Assert.Single(await host.ReadAsync(db => db.Inventory.ToListAsync())).QuantityOnHand);
        Assert.Equal(1, await host.ReadAsync(db => db.StockMovements.CountAsync()));
    }

    [Fact]
    public async Task InventoryInsertFailureRollsBackMovementAndStatuses()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var purchaseId = await host.CreatePurchaseAsync(
            manager.AccessToken, product.SupplierId, product.ProductId, 5m, 1m);
        using var created = await host.CreateDraftReceivingAsync(
            manager.AccessToken, purchaseId, 5m);
        var receivingId = await ReadReceivingIdAsync(created);
        await host.ExecuteSqlAsync(
            "CREATE TRIGGER FailInventoryInsert BEFORE INSERT ON Inventory "
            + "BEGIN SELECT RAISE(ABORT, 'simulated inventory failure'); END;");

        using var confirmed = await host.ConfirmAsync(manager.AccessToken, receivingId);

        Assert.Equal(HttpStatusCode.InternalServerError, confirmed.StatusCode);
        await AssertNothingConfirmedAsync(host, purchaseId, receivingId);

        await host.ExecuteSqlAsync("DROP TRIGGER FailInventoryInsert;");
        using var retry = await host.ConfirmAsync(manager.AccessToken, receivingId);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Equal(5m, Assert.Single(await host.ReadAsync(db => db.Inventory.ToListAsync())).QuantityOnHand);
    }

    [Fact]
    public async Task StatusUpdateFailureRollsBackInventoryAndMovement()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var purchaseId = await host.CreatePurchaseAsync(
            manager.AccessToken, product.SupplierId, product.ProductId, 5m, 1m);
        using var created = await host.CreateDraftReceivingAsync(
            manager.AccessToken, purchaseId, 5m);
        var receivingId = await ReadReceivingIdAsync(created);
        await host.ExecuteSqlAsync(
            "CREATE TRIGGER FailReceivingConfirm BEFORE UPDATE OF Status ON Receivings "
            + "WHEN NEW.Status = 'CONFIRMED' "
            + "BEGIN SELECT RAISE(ABORT, 'simulated status failure'); END;");

        using var confirmed = await host.ConfirmAsync(manager.AccessToken, receivingId);

        Assert.Equal(HttpStatusCode.InternalServerError, confirmed.StatusCode);
        await AssertNothingConfirmedAsync(host, purchaseId, receivingId);
    }

    [Fact]
    public async Task CancelledDraftAndZeroReceiptNeverTouchInventory()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var purchaseId = await host.CreatePurchaseAsync(
            manager.AccessToken, product.SupplierId, product.ProductId, 5m, 1m);
        using var draft = await host.CreateDraftReceivingAsync(
            manager.AccessToken, purchaseId, 5m);
        var draftId = await ReadReceivingIdAsync(draft);
        using var cancelRequest = host.CreateRequest(
            HttpMethod.Post, $"/api/v1/receivings/{draftId}/cancel-draft", manager.AccessToken);
        using var cancelResponse = await host.Client.SendAsync(cancelRequest);
        Assert.Equal(HttpStatusCode.OK, cancelResponse.StatusCode);
        using var confirmCancelled = await host.ConfirmAsync(manager.AccessToken, draftId);
        Assert.Equal(HttpStatusCode.Conflict, confirmCancelled.StatusCode);

        using var zero = await host.CreateDraftReceivingAsync(
            manager.AccessToken, purchaseId, 0m);
        var zeroId = await ReadReceivingIdAsync(zero);
        using var confirmZero = await host.ConfirmAsync(manager.AccessToken, zeroId);
        Assert.Equal(HttpStatusCode.Conflict, confirmZero.StatusCode);
        using var cancelZeroRequest = host.CreateRequest(
            HttpMethod.Post,
            $"/api/v1/receivings/{zeroId}/cancel-zero-receipt",
            manager.AccessToken);
        using var cancelZero = await host.Client.SendAsync(cancelZeroRequest);
        Assert.Equal(HttpStatusCode.OK, cancelZero.StatusCode);

        Assert.Equal(0, await host.ReadAsync(db => db.Inventory.CountAsync()));
        Assert.Equal(0, await host.ReadAsync(db => db.StockMovements.CountAsync()));
    }

    [Fact]
    public async Task ConfirmingDifferentReceivingsForTheSameLotLosesNoQuantityOnSqlite()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var receivingIds = new List<Guid>();
        for (var i = 0; i < 3; i++)
        {
            var purchaseId = await host.CreatePurchaseAsync(
                manager.AccessToken, product.SupplierId, product.ProductId, 2m, 1m);
            using var created = await host.CreateDraftReceivingAsync(
                manager.AccessToken, purchaseId, 2m, "LOT-CONC", FutureDate());
            receivingIds.Add(await ReadReceivingIdAsync(created));
        }

        var responses = await Task.WhenAll(receivingIds.Select(
            id => host.ConfirmAsync(manager.AccessToken, id)));
        var succeeded = responses.Count(response => response.StatusCode == HttpStatusCode.OK);
        foreach (var response in responses)
        {
            response.Dispose();
        }

        // SQLite serialises writers differently from SQL Server and may reject some
        // requests; whatever succeeds must be reflected exactly once and nothing is lost.
        Assert.True(succeeded >= 1);
        var state = await host.ReadAsync(async db => new
        {
            Rows = await db.Inventory.ToListAsync(),
            Movements = await db.StockMovements.CountAsync()
        });
        Assert.Equal(succeeded * 2m, Assert.Single(state.Rows).QuantityOnHand);
        Assert.Equal(succeeded, state.Movements);
    }

    [Fact]
    public async Task DatabaseRejectsNegativeInventoryAndDuplicateLotRows()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var purchaseId = await host.CreatePurchaseAsync(
            manager.AccessToken, product.SupplierId, product.ProductId, 5m, 1m);
        using var created = await host.CreateDraftReceivingAsync(
            manager.AccessToken, purchaseId, 5m);
        using var confirmed = await host.ConfirmAsync(
            manager.AccessToken, await ReadReceivingIdAsync(created));
        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        var row = Assert.Single(await host.ReadAsync(db => db.Inventory.ToListAsync()));

        await Assert.ThrowsAnyAsync<Exception>(() => host.ExecuteSqlAsync(
            $"UPDATE Inventory SET QuantityOnHand = -1 WHERE InventoryId = '{row.InventoryId.ToString().ToUpperInvariant()}'"));
        await Assert.ThrowsAnyAsync<Exception>(() => host.ExecuteSqlAsync(
            "INSERT INTO Inventory (InventoryId, ProductId, LotId, QuantityOnHand, UpdatedAt, Version) VALUES "
            + $"('{Guid.NewGuid().ToString().ToUpperInvariant()}', '{row.ProductId.ToString().ToUpperInvariant()}', '{row.LotId.ToString()!.ToUpperInvariant()}', 1, '2026-01-01', '{Guid.NewGuid().ToString().ToUpperInvariant()}')"));
        Assert.Equal(5m, Assert.Single(await host.ReadAsync(db => db.Inventory.ToListAsync())).QuantityOnHand);
    }

    public enum ProductScenario
    {
        SameProduct,
        SameCategoryDifferentProducts,
        DifferentCategories
    }

    /// <summary>
    /// Task 2C-06E: Create and Confirm running at the same time. SQLite serializes writers
    /// and ignores SQL Server lock hints, so this checks application invariants only; the
    /// SQL Server variant is SqlServerConcurrencyTests.TC08_*.
    /// </summary>
    [Theory]
    [InlineData(ProductScenario.SameProduct)]
    [InlineData(ProductScenario.SameCategoryDifferentProducts)]
    [InlineData(ProductScenario.DifferentCategories)]
    public async Task ConcurrentCreateAndConfirmKeepStockConsistentOnSqlite(ProductScenario scenario)
    {
        await using var host = await TestHost.CreateAsync();
        var first = await host.CreateProductAndSupplierAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var secondProductId = scenario switch
        {
            ProductScenario.SameProduct => first.ProductId,
            ProductScenario.SameCategoryDifferentProducts => await host.CreateProductInCategoryOfAsync(first.ProductId),
            _ => await host.CreateAdditionalProductAsync()
        };
        var productIds = new[] { first.ProductId, secondProductId };

        var toConfirm = new List<Guid>();
        var toCreate = new List<Guid>();
        for (var i = 0; i < 4; i++)
        {
            var productId = productIds[i % 2];
            var confirmPurchase = await host.CreatePurchaseAsync(
                manager.AccessToken, first.SupplierId, productId, 2m, 1m);
            using var draft = await host.CreateDraftReceivingAsync(
                manager.AccessToken, confirmPurchase, 2m, "LOT-MIX", FutureDate());
            toConfirm.Add(await ReadReceivingIdAsync(draft));
            toCreate.Add(await host.CreatePurchaseAsync(
                manager.AccessToken, first.SupplierId, productId, 2m, 1m));
        }

        var confirms = toConfirm.Select(id => host.ConfirmAsync(manager.AccessToken, id));
        var creates = toCreate.Select(id => host.CreateDraftReceivingAsync(
            manager.AccessToken, id, 2m, "LOT-MIX", FutureDate()));
        var responses = await Task.WhenAll(confirms.Concat(creates));
        var confirmStatuses = responses.Take(4).Select(response => response.StatusCode).ToArray();
        foreach (var response in responses)
        {
            response.Dispose();
        }

        Assert.All(
            confirmStatuses,
            status => Assert.Contains(status, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict, HttpStatusCode.InternalServerError }));
        var state = await host.ReadAsync(async db => new
        {
            Inventory = await db.Inventory.ToListAsync(),
            Movements = await db.StockMovements.ToListAsync(),
            ConfirmedReceivings = await db.Receivings
                .Where(item => item.Status == ReceivingStatuses.Confirmed)
                .Select(item => new { item.ReceivingId, PurchaseStatus = item.PurchaseOrder.Status })
                .ToListAsync(),
            ActivePerPurchase = await db.Receivings
                .Where(item => item.Status != ReceivingStatuses.Cancelled)
                .GroupBy(item => item.PurchaseId)
                .Select(group => group.Count())
                .ToListAsync()
        });

        Assert.Equal(confirmStatuses.Count(status => status == HttpStatusCode.OK), state.ConfirmedReceivings.Count);
        Assert.All(state.ConfirmedReceivings, item => Assert.Equal(PurchaseStatuses.Received, item.PurchaseStatus));
        Assert.All(state.ActivePerPurchase, count => Assert.Equal(1, count));
        Assert.All(state.Inventory, row => Assert.True(row.QuantityOnHand >= 0m));
        Assert.Equal(
            state.Movements.Count,
            state.Movements.Select(movement => (movement.ReceivingId, movement.LotId)).Distinct().Count());
        Assert.Equal(state.ConfirmedReceivings.Count, state.Movements.Select(movement => movement.ReceivingId).Distinct().Count());
        Assert.Equal(state.ConfirmedReceivings.Count * 2m, state.Inventory.Sum(row => row.QuantityOnHand));
        foreach (var productId in productIds.Distinct())
        {
            Assert.Equal(
                state.Movements.Where(movement => movement.ProductId == productId).Sum(movement => movement.QuantityChange),
                state.Inventory.Where(row => row.ProductId == productId).Sum(row => row.QuantityOnHand));
        }
    }
    private static async Task<Guid> ReadReceivingIdAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("receivingId").GetGuid();
    }

    private static async Task AssertNothingConfirmedAsync(
        TestHost host,
        Guid purchaseId,
        Guid receivingId)
    {
        var state = await host.ReadAsync(async db => new
        {
            Inventory = await db.Inventory.CountAsync(),
            Movements = await db.StockMovements.CountAsync(),
            Purchase = await db.PurchaseOrders
                .Where(item => item.PurchaseId == purchaseId)
                .Select(item => item.Status)
                .SingleAsync(),
            Receiving = await db.Receivings
                .Where(item => item.ReceivingId == receivingId)
                .Select(item => item.Status)
                .SingleAsync()
        });
        Assert.Equal(0, state.Inventory);
        Assert.Equal(0, state.Movements);
        Assert.Equal(PurchaseStatuses.Draft, state.Purchase);
        Assert.Equal(ReceivingStatuses.Draft, state.Receiving);
    }
    [Fact]
    public async Task PurchaseRejectsDuplicateLinesAndInactiveSupplier()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);

        using var duplicateLinesRequest = host.CreateRequest(
            HttpMethod.Post,
            "/api/v1/purchases",
            manager.AccessToken,
            new
            {
                supplierId = product.SupplierId,
                lines = new[]
                {
                    new { productId = product.ProductId, orderedQuantity = 1m, unitCost = 1m },
                    new { productId = product.ProductId, orderedQuantity = 1m, unitCost = 1m }
                }
            });
        using var duplicateLinesResponse = await host.Client.SendAsync(duplicateLinesRequest);
        Assert.Equal(HttpStatusCode.BadRequest, duplicateLinesResponse.StatusCode);

        await host.SetSupplierActiveAsync(product.SupplierId, false);
        using var inactiveSupplierRequest = host.CreateRequest(
            HttpMethod.Post,
            "/api/v1/purchases",
            manager.AccessToken,
            new
            {
                supplierId = product.SupplierId,
                lines = new[]
                {
                    new { productId = product.ProductId, orderedQuantity = 1m, unitCost = 1m }
                }
            });
        using var inactiveSupplierResponse = await host.Client.SendAsync(inactiveSupplierRequest);
        Assert.Equal(HttpStatusCode.BadRequest, inactiveSupplierResponse.StatusCode);
    }

    [Fact]
    public async Task PurchaseValidatesProductsAndReplacesOnlyDraftDetails()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);

        using var missingSupplierRequest = host.CreateRequest(
            HttpMethod.Post,
            "/api/v1/purchases",
            manager.AccessToken,
            new
            {
                supplierId = Guid.NewGuid(),
                lines = new[]
                {
                    new { productId = product.ProductId, orderedQuantity = 1m, unitCost = 2m }
                }
            });
        using var missingSupplierResponse = await host.Client.SendAsync(missingSupplierRequest);
        Assert.Equal(HttpStatusCode.NotFound, missingSupplierResponse.StatusCode);

        using var invalidQuantityRequest = host.CreateRequest(
            HttpMethod.Post,
            "/api/v1/purchases",
            manager.AccessToken,
            new
            {
                supplierId = product.SupplierId,
                lines = new[]
                {
                    new { productId = product.ProductId, orderedQuantity = 0m, unitCost = 2m }
                }
            });
        using var invalidQuantityResponse = await host.Client.SendAsync(invalidQuantityRequest);
        Assert.Equal(HttpStatusCode.BadRequest, invalidQuantityResponse.StatusCode);

        using var invalidCostRequest = host.CreateRequest(
            HttpMethod.Post,
            "/api/v1/purchases",
            manager.AccessToken,
            new
            {
                supplierId = product.SupplierId,
                lines = new[]
                {
                    new { productId = product.ProductId, orderedQuantity = 1m, unitCost = -1m }
                }
            });
        using var invalidCostResponse = await host.Client.SendAsync(invalidCostRequest);
        Assert.Equal(HttpStatusCode.BadRequest, invalidCostResponse.StatusCode);

        await host.SetProductActiveAsync(product.ProductId, false);
        using var inactiveProductRequest = host.CreateRequest(
            HttpMethod.Post,
            "/api/v1/purchases",
            manager.AccessToken,
            new
            {
                supplierId = product.SupplierId,
                lines = new[]
                {
                    new { productId = product.ProductId, orderedQuantity = 1m, unitCost = 2m }
                }
            });
        using var inactiveProductResponse = await host.Client.SendAsync(inactiveProductRequest);
        Assert.Equal(HttpStatusCode.BadRequest, inactiveProductResponse.StatusCode);

        await host.SetProductActiveAsync(product.ProductId, true);
        var purchaseId = await host.CreatePurchaseAsync(
            manager.AccessToken,
            product.SupplierId,
            product.ProductId,
            1m,
            2m);
        using var updatePurchaseRequest = host.CreateRequest(
            HttpMethod.Put,
            $"/api/v1/purchases/{purchaseId}",
            manager.AccessToken,
            new
            {
                supplierId = product.SupplierId,
                lines = new[]
                {
                    new { productId = product.ProductId, orderedQuantity = 3m, unitCost = 4m }
                }
            });
        using var updatePurchaseResponse = await host.Client.SendAsync(updatePurchaseRequest);
        Assert.Equal(HttpStatusCode.OK, updatePurchaseResponse.StatusCode);
        using var updatedPurchaseJson = JsonDocument.Parse(
            await updatePurchaseResponse.Content.ReadAsStringAsync());
        Assert.Equal(
            12m,
            updatedPurchaseJson.RootElement.GetProperty("totalAmount").GetDecimal());
        Assert.Equal(
            3m,
            updatedPurchaseJson.RootElement.GetProperty("lines")[0]
                .GetProperty("orderedQuantity")
                .GetDecimal());

        var replacementProductId = await host.CreateAdditionalProductAsync();
        using var replaceLineRequest = host.CreateRequest(
            HttpMethod.Put,
            $"/api/v1/purchases/{purchaseId}",
            manager.AccessToken,
            new
            {
                supplierId = product.SupplierId,
                lines = new[]
                {
                    new
                    {
                        productId = replacementProductId,
                        orderedQuantity = 1m,
                        unitCost = 8m
                    }
                }
            });
        using var replaceLineResponse = await host.Client.SendAsync(replaceLineRequest);
        Assert.Equal(HttpStatusCode.OK, replaceLineResponse.StatusCode);
        using var replacementJson = JsonDocument.Parse(
            await replaceLineResponse.Content.ReadAsStringAsync());
        Assert.Equal(
            1,
            replacementJson.RootElement.GetProperty("lines").GetArrayLength());
        Assert.Equal(
            replacementProductId,
            replacementJson.RootElement.GetProperty("lines")[0]
                .GetProperty("productId")
                .GetGuid());
    }

    [Fact]
    public async Task ConfirmReceivingRollsBackWhenStockMovementInsertFails()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var purchaseId = await host.CreatePurchaseAsync(
            manager.AccessToken,
            product.SupplierId,
            product.ProductId,
            2m,
            5m);

        using var receivingResponse = await host.CreateDraftReceivingAsync(
            manager.AccessToken,
            purchaseId,
            2m);
        Assert.Equal(HttpStatusCode.Created, receivingResponse.StatusCode);
        using var receivingJson = JsonDocument.Parse(
            await receivingResponse.Content.ReadAsStringAsync());
        var receivingId = receivingJson.RootElement.GetProperty("receivingId").GetGuid();

        await host.InstallStockMovementFailureTriggerAsync();
        using var confirmRequest = host.CreateRequest(
            HttpMethod.Post,
            $"/api/v1/receivings/{receivingId}/confirm",
            manager.AccessToken);
        using var confirmResponse = await host.Client.SendAsync(confirmRequest);
        Assert.Equal(HttpStatusCode.InternalServerError, confirmResponse.StatusCode);

        var stateAfterFailure = await host.ReadAsync(async db => new
        {
            InventoryCount = await db.Inventory.CountAsync(),
            MovementCount = await db.StockMovements.CountAsync(),
            PurchaseStatus = await db.PurchaseOrders
                .Where(item => item.PurchaseId == purchaseId)
                .Select(item => item.Status)
                .SingleAsync(),
            ReceivingStatus = await db.Receivings
                .Where(item => item.ReceivingId == receivingId)
                .Select(item => item.Status)
                .SingleAsync()
        });
        Assert.Equal(0, stateAfterFailure.InventoryCount);
        Assert.Equal(0, stateAfterFailure.MovementCount);
        Assert.Equal(PurchaseStatuses.Draft, stateAfterFailure.PurchaseStatus);
        Assert.Equal(ReceivingStatuses.Draft, stateAfterFailure.ReceivingStatus);
    }

    [Fact]
    public async Task ConcurrentReceivingConfirmationCreatesAtMostOneStockMovement()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var purchaseId = await host.CreatePurchaseAsync(
            manager.AccessToken,
            product.SupplierId,
            product.ProductId,
            2m,
            5m);

        using var receivingResponse = await host.CreateDraftReceivingAsync(
            manager.AccessToken,
            purchaseId,
            2m);
        Assert.Equal(HttpStatusCode.Created, receivingResponse.StatusCode);
        using var receivingJson = JsonDocument.Parse(
            await receivingResponse.Content.ReadAsStringAsync());
        var receivingId = receivingJson.RootElement.GetProperty("receivingId").GetGuid();

        using var firstConfirmRequest = host.CreateRequest(
            HttpMethod.Post,
            $"/api/v1/receivings/{receivingId}/confirm",
            manager.AccessToken);
        using var secondConfirmRequest = host.CreateRequest(
            HttpMethod.Post,
            $"/api/v1/receivings/{receivingId}/confirm",
            manager.AccessToken);
        var confirmations = await Task.WhenAll(
            host.Client.SendAsync(firstConfirmRequest),
            host.Client.SendAsync(secondConfirmRequest));
        using var firstConfirmation = confirmations[0];
        using var secondConfirmation = confirmations[1];

        Assert.Single(
            confirmations,
            response => response.StatusCode == HttpStatusCode.OK);
        var duplicateConfirmation = Assert.Single(
            confirmations,
            response => response.StatusCode != HttpStatusCode.OK);
        Assert.Equal(HttpStatusCode.Conflict, duplicateConfirmation.StatusCode);
        var state = await host.ReadAsync(async db => new
        {
            InventoryQuantity = await db.Inventory
                .Where(item => item.ProductId == product.ProductId)
                .Select(item => item.QuantityOnHand)
                .SingleAsync(),
            MovementCount = await db.StockMovements.CountAsync(
                movement => movement.ReceivingId == receivingId)
        });
        Assert.Equal(2m, state.InventoryQuantity);
        Assert.Equal(1, state.MovementCount);
    }

    [Fact]
    public async Task ReceivingSplitsPurchaseLineAcrossLotsAndReusesLotsCaseInsensitively()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var purchaseId = await host.CreatePurchaseAsync(
            manager.AccessToken, product.SupplierId, product.ProductId, 10m, 5m);
        var purchaseLineId = await host.GetPurchaseLineIdAsync(purchaseId);
        var expiry = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(60));

        using var createResponse = await host.SendLinesAsync(
            HttpMethod.Post,
            $"/api/v1/purchases/{purchaseId}/receiving",
            manager.AccessToken,
            (purchaseLineId, 4m, "  Lot-Mixed  ", expiry),
            (purchaseLineId, 6m, "LOT-B", null));
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        using var createdJson = JsonDocument.Parse(await createResponse.Content.ReadAsStringAsync());
        var receivingId = createdJson.RootElement.GetProperty("receivingId").GetGuid();
        Assert.Equal(2, createdJson.RootElement.GetProperty("lines").GetArrayLength());

        var lots = await host.ReadAsync(db => db.InventoryLots
            .Where(lot => lot.ProductId == product.ProductId)
            .Select(lot => lot.LotCode)
            .ToListAsync());
        Assert.Contains("Lot-Mixed", lots);
        Assert.Equal(2, lots.Count);

        using var updateResponse = await host.SendLinesAsync(
            HttpMethod.Put,
            $"/api/v1/receivings/{receivingId}",
            manager.AccessToken,
            (purchaseLineId, 10m, "LOT-MIXED", expiry));
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        Assert.Equal(2, await host.ReadAsync(db => db.InventoryLots.CountAsync()));

        using var mismatchResponse = await host.SendLinesAsync(
            HttpMethod.Put,
            $"/api/v1/receivings/{receivingId}",
            manager.AccessToken,
            (purchaseLineId, 10m, "lot-mixed", expiry.AddDays(1)));
        Assert.Equal(HttpStatusCode.Conflict, mismatchResponse.StatusCode);

        using var overResponse = await host.SendLinesAsync(
            HttpMethod.Put,
            $"/api/v1/receivings/{receivingId}",
            manager.AccessToken,
            (purchaseLineId, 6m, "LOT-A", null),
            (purchaseLineId, 4.001m, "LOT-B", null));
        Assert.Equal(HttpStatusCode.BadRequest, overResponse.StatusCode);

        using var duplicateResponse = await host.SendLinesAsync(
            HttpMethod.Put,
            $"/api/v1/receivings/{receivingId}",
            manager.AccessToken,
            (purchaseLineId, 1m, "LOT-A", null),
            (purchaseLineId, 1m, " lot-a ", null));
        Assert.Equal(HttpStatusCode.BadRequest, duplicateResponse.StatusCode);
    }

    [Fact]
    public async Task ReceivingValidatesExpiryAndPurchaseLineOwnership()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        await host.ReadAsync(async db =>
        {
            var category = await db.Products
                .Where(item => item.ProductId == product.ProductId)
                .Select(item => item.Category)
                .SingleAsync();
            category.RequiresExpiryDate = true;
            await db.SaveChangesAsync();
            return true;
        });
        var purchaseId = await host.CreatePurchaseAsync(
            manager.AccessToken, product.SupplierId, product.ProductId, 5m, 5m);
        var otherPurchaseId = await host.CreatePurchaseAsync(
            manager.AccessToken, product.SupplierId, product.ProductId, 5m, 5m);
        var purchaseLineId = await host.GetPurchaseLineIdAsync(purchaseId);
        var otherPurchaseLineId = await host.GetPurchaseLineIdAsync(otherPurchaseId);
        var url = $"/api/v1/purchases/{purchaseId}/receiving";

        using var missingExpiry = await host.SendLinesAsync(
            HttpMethod.Post, url, manager.AccessToken, (purchaseLineId, 1m, "L1", null));
        Assert.Equal(HttpStatusCode.BadRequest, missingExpiry.StatusCode);

        using var pastExpiry = await host.SendLinesAsync(
            HttpMethod.Post,
            url,
            manager.AccessToken,
            (purchaseLineId, 1m, "L1", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2))));
        Assert.Equal(HttpStatusCode.BadRequest, pastExpiry.StatusCode);

        using var foreignLine = await host.SendLinesAsync(
            HttpMethod.Post,
            url,
            manager.AccessToken,
            (otherPurchaseLineId, 1m, "L1", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10))));
        Assert.Equal(HttpStatusCode.BadRequest, foreignLine.StatusCode);

        using var blankLot = await host.SendLinesAsync(
            HttpMethod.Post,
            url,
            manager.AccessToken,
            (purchaseLineId, 1m, "   ", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10))));
        Assert.Equal(HttpStatusCode.BadRequest, blankLot.StatusCode);

        Assert.Equal(0, await host.ReadAsync(db => db.Receivings.CountAsync()));
        Assert.Equal(0, await host.ReadAsync(db => db.InventoryLots.CountAsync()));
    }

    [Fact]
    public async Task CancelledDraftReceivingCanBeReplacedAndOnlyOneActiveReceivingIsAllowed()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var warehouse = await host.AddUserAsync(RoleAuthorizationPolicies.WarehouseStaffRole);
        var purchaseId = await host.CreatePurchaseAsync(
            manager.AccessToken, product.SupplierId, product.ProductId, 3m, 5m);

        using var first = await host.CreateDraftReceivingAsync(warehouse.AccessToken, purchaseId, 3m);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var firstId = JsonDocument.Parse(await first.Content.ReadAsStringAsync())
            .RootElement.GetProperty("receivingId").GetGuid();

        using var second = await host.CreateDraftReceivingAsync(warehouse.AccessToken, purchaseId, 3m);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);

        using var cancelRequest = host.CreateRequest(
            HttpMethod.Post, $"/api/v1/receivings/{firstId}/cancel-draft", warehouse.AccessToken);
        using var cancelResponse = await host.Client.SendAsync(cancelRequest);
        Assert.Equal(HttpStatusCode.OK, cancelResponse.StatusCode);

        using var updateCancelled = await host.SendLinesAsync(
            HttpMethod.Put,
            $"/api/v1/receivings/{firstId}",
            warehouse.AccessToken,
            (await host.GetPurchaseLineIdAsync(purchaseId), 1m, "LOT-A", null));
        Assert.Equal(HttpStatusCode.Conflict, updateCancelled.StatusCode);

        Assert.Equal(
            PurchaseStatuses.Draft,
            await host.ReadAsync(db => db.PurchaseOrders
                .Where(item => item.PurchaseId == purchaseId)
                .Select(item => item.Status)
                .SingleAsync()));

        using var replacement = await host.CreateDraftReceivingAsync(
            warehouse.AccessToken, purchaseId, 3m);
        Assert.Equal(HttpStatusCode.Created, replacement.StatusCode);
        var replacementId = JsonDocument.Parse(await replacement.Content.ReadAsStringAsync())
            .RootElement.GetProperty("receivingId").GetGuid();

        using var confirmRequest = host.CreateRequest(
            HttpMethod.Post, $"/api/v1/receivings/{replacementId}/confirm", manager.AccessToken);
        using var confirmResponse = await host.Client.SendAsync(confirmRequest);
        Assert.Equal(HttpStatusCode.OK, confirmResponse.StatusCode);

        using var cancelConfirmedRequest = host.CreateRequest(
            HttpMethod.Post,
            $"/api/v1/receivings/{replacementId}/cancel-draft",
            manager.AccessToken);
        using var cancelConfirmed = await host.Client.SendAsync(cancelConfirmedRequest);
        Assert.Equal(HttpStatusCode.Conflict, cancelConfirmed.StatusCode);

        using var updateConfirmed = await host.SendLinesAsync(
            HttpMethod.Put,
            $"/api/v1/receivings/{replacementId}",
            manager.AccessToken,
            (await host.GetPurchaseLineIdAsync(purchaseId), 1m, "LOT-A", null));
        Assert.Equal(HttpStatusCode.Conflict, updateConfirmed.StatusCode);
    }

    [Fact]
    public async Task ZeroReceiptCancelsReceivingAndPurchaseForManagersOnly()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var warehouse = await host.AddUserAsync(RoleAuthorizationPolicies.WarehouseStaffRole);
        var purchaseId = await host.CreatePurchaseAsync(
            manager.AccessToken, product.SupplierId, product.ProductId, 3m, 5m);

        using var created = await host.CreateDraftReceivingAsync(
            warehouse.AccessToken, purchaseId, 0m);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var receivingId = JsonDocument.Parse(await created.Content.ReadAsStringAsync())
            .RootElement.GetProperty("receivingId").GetGuid();

        using var confirmRequest = host.CreateRequest(
            HttpMethod.Post, $"/api/v1/receivings/{receivingId}/confirm", manager.AccessToken);
        using var confirmResponse = await host.Client.SendAsync(confirmRequest);
        Assert.Equal(HttpStatusCode.Conflict, confirmResponse.StatusCode);

        using var forbiddenRequest = host.CreateRequest(
            HttpMethod.Post,
            $"/api/v1/receivings/{receivingId}/cancel-zero-receipt",
            warehouse.AccessToken);
        using var forbidden = await host.Client.SendAsync(forbiddenRequest);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        using var cancelRequest = host.CreateRequest(
            HttpMethod.Post,
            $"/api/v1/receivings/{receivingId}/cancel-zero-receipt",
            manager.AccessToken);
        using var cancelResponse = await host.Client.SendAsync(cancelRequest);
        Assert.Equal(HttpStatusCode.OK, cancelResponse.StatusCode);

        var state = await host.ReadAsync(async db => new
        {
            Purchase = await db.PurchaseOrders
                .Where(item => item.PurchaseId == purchaseId)
                .Select(item => item.Status)
                .SingleAsync(),
            Receiving = await db.Receivings
                .Where(item => item.ReceivingId == receivingId)
                .Select(item => item.Status)
                .SingleAsync(),
            Inventory = await db.Inventory.CountAsync(),
            Movements = await db.StockMovements.CountAsync()
        });
        Assert.Equal(PurchaseStatuses.Cancelled, state.Purchase);
        Assert.Equal(ReceivingStatuses.Cancelled, state.Receiving);
        Assert.Equal(0, state.Inventory);
        Assert.Equal(0, state.Movements);
    }

    [Fact]
    public async Task ZeroReceiptCancellationRejectsPositiveQuantities()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var purchaseId = await host.CreatePurchaseAsync(
            manager.AccessToken, product.SupplierId, product.ProductId, 3m, 5m);
        using var created = await host.CreateDraftReceivingAsync(manager.AccessToken, purchaseId, 1m);
        var receivingId = JsonDocument.Parse(await created.Content.ReadAsStringAsync())
            .RootElement.GetProperty("receivingId").GetGuid();

        using var request = host.CreateRequest(
            HttpMethod.Post,
            $"/api/v1/receivings/{receivingId}/cancel-zero-receipt",
            manager.AccessToken);
        using var response = await host.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(
            PurchaseStatuses.Draft,
            await host.ReadAsync(db => db.PurchaseOrders
                .Where(item => item.PurchaseId == purchaseId)
                .Select(item => item.Status)
                .SingleAsync()));
    }

    [Fact]
    public async Task NewLotIsCreatedWithTrimmedCodeAndOriginalCasing()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var purchaseId = await host.CreatePurchaseAsync(
            manager.AccessToken, product.SupplierId, product.ProductId, 5m, 5m);

        using var response = await host.CreateDraftReceivingAsync(
            manager.AccessToken, purchaseId, 5m, "  Lot-New  ", FutureDate());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var lot = Assert.Single(await host.ReadAsync(db => db.InventoryLots.ToListAsync()));
        Assert.Equal("Lot-New", lot.LotCode);
        Assert.Equal(FutureDate(), lot.ExpiryDate);
    }

    [Fact]
    public async Task ExistingLotIsReusedWhenExpiryMatchesAndCodeDiffersOnlyByCase()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var firstPurchase = await host.CreatePurchaseAsync(
            manager.AccessToken, product.SupplierId, product.ProductId, 5m, 5m);
        var secondPurchase = await host.CreatePurchaseAsync(
            manager.AccessToken, product.SupplierId, product.ProductId, 5m, 5m);

        using var first = await host.CreateDraftReceivingAsync(
            manager.AccessToken, firstPurchase, 5m, "Lot-Case", FutureDate());
        using var second = await host.CreateDraftReceivingAsync(
            manager.AccessToken, secondPurchase, 5m, "lot-CASE", FutureDate());
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);

        var lot = Assert.Single(await host.ReadAsync(db => db.InventoryLots.ToListAsync()));
        Assert.Equal("Lot-Case", lot.LotCode);
        Assert.Equal(
            2,
            await host.ReadAsync(db => db.ReceivingDetails.CountAsync(
                line => line.LotId == lot.LotId)));
    }

    [Fact]
    public async Task ExistingLotWithDifferentExpiryReturnsConflictProblemDetails()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var firstPurchase = await host.CreatePurchaseAsync(
            manager.AccessToken, product.SupplierId, product.ProductId, 5m, 5m);
        var secondPurchase = await host.CreatePurchaseAsync(
            manager.AccessToken, product.SupplierId, product.ProductId, 5m, 5m);
        using var first = await host.CreateDraftReceivingAsync(
            manager.AccessToken, firstPurchase, 5m, "LOT-X", FutureDate());
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        using var second = await host.CreateDraftReceivingAsync(
            manager.AccessToken, secondPurchase, 5m, "lot-x", FutureDate().AddDays(1));
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        using var problem = JsonDocument.Parse(await second.Content.ReadAsStringAsync());
        Assert.Equal(409, problem.RootElement.GetProperty("status").GetInt32());

        var lot = Assert.Single(await host.ReadAsync(db => db.InventoryLots.ToListAsync()));
        Assert.Equal(FutureDate(), lot.ExpiryDate);
        Assert.Equal(1, await host.ReadAsync(db => db.Receivings.CountAsync()));
    }

    [Fact]
    public async Task LosingTheLotCreationRaceReusesTheWinnerWhenExpiryMatches()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var purchaseId = await host.CreatePurchaseAsync(
            manager.AccessToken, product.SupplierId, product.ProductId, 5m, 5m);
        host.LotRace.Competing = new LotRaceHook.CompetingLot("RACE-1", FutureDate());

        using var response = await host.CreateDraftReceivingAsync(
            manager.AccessToken, purchaseId, 5m, "race-1", FutureDate());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var lot = Assert.Single(await host.ReadAsync(db => db.InventoryLots.ToListAsync()));
        Assert.Equal("RACE-1", lot.LotCode);
        var line = Assert.Single(await host.ReadAsync(db => db.ReceivingDetails.ToListAsync()));
        Assert.Equal(lot.LotId, line.LotId);
        Assert.Equal(1, await host.ReadAsync(db => db.Receivings.CountAsync()));
    }

    [Fact]
    public async Task LosingTheLotCreationRaceWithDifferentExpiryReturnsConflict()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var purchaseId = await host.CreatePurchaseAsync(
            manager.AccessToken, product.SupplierId, product.ProductId, 5m, 5m);
        host.LotRace.Competing = new LotRaceHook.CompetingLot("RACE-2", FutureDate());

        using var response = await host.CreateDraftReceivingAsync(
            manager.AccessToken, purchaseId, 5m, "RACE-2", FutureDate().AddDays(3));

        // The simulated winner is inserted inside the request's own transaction, so it is
        // rolled back with the 409; only the absence of a Receiving can be asserted here.
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(0, await host.ReadAsync(db => db.Receivings.CountAsync()));
        Assert.Equal(0, await host.ReadAsync(db => db.ReceivingDetails.CountAsync()));
    }

    [Fact]
    public async Task UnrelatedDatabaseFailureWhileCreatingLotIsNotSwallowed()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var purchaseId = await host.CreatePurchaseAsync(
            manager.AccessToken, product.SupplierId, product.ProductId, 5m, 5m);
        await host.ReadAsync(async db =>
        {
            await db.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER FailLotInsert BEFORE INSERT ON InventoryLots "
                + "BEGIN SELECT RAISE(ABORT, 'simulated unrelated lot failure'); END;");
            return true;
        });

        using var response = await host.CreateDraftReceivingAsync(
            manager.AccessToken, purchaseId, 5m, "LOT-FAIL", FutureDate());

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(0, await host.ReadAsync(db => db.InventoryLots.CountAsync()));
        Assert.Equal(0, await host.ReadAsync(db => db.Receivings.CountAsync()));
    }

    [Fact]
    public async Task UniqueViolationWithNoLotFoundAfterwardsIsNotTreatedAsSuccess()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var purchaseId = await host.CreatePurchaseAsync(
            manager.AccessToken, product.SupplierId, product.ProductId, 5m, 5m);
        host.LotRace.Competing = new LotRaceHook.CompetingLot("RACE-3", FutureDate());
        host.LotRace.HideWinnerAfterRace = true;

        using var response = await host.CreateDraftReceivingAsync(
            manager.AccessToken, purchaseId, 5m, "RACE-3", FutureDate());

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(0, await host.ReadAsync(db => db.Receivings.CountAsync()));
        Assert.Equal(0, await host.ReadAsync(db => db.ReceivingDetails.CountAsync()));
    }

    [Fact]
    public void LotIdentityViolationMatchesOnlyTheLotIdentityIndex()
    {
        const string lotMessage =
            "Cannot insert duplicate key row in object 'dbo.InventoryLots' with unique index "
            + "'IX_InventoryLots_ProductId_SupplierId_LotCode'. The duplicate key value is (...).";
        const string otherMessage =
            "Cannot insert duplicate key row in object 'dbo.Receivings' with unique index "
            + "'IX_Receivings_PurchaseId'. The duplicate key value is (...).";

        Assert.True(InventoryLotIdentityViolation.Matches(2601, lotMessage));
        Assert.True(InventoryLotIdentityViolation.Matches(2627, lotMessage));
        Assert.False(InventoryLotIdentityViolation.Matches(2601, otherMessage));
        Assert.False(InventoryLotIdentityViolation.Matches(547, lotMessage));
        Assert.False(InventoryLotIdentityViolation.Matches(1205, lotMessage));
        Assert.False(InventoryLotIdentityViolation.Matches(2601, null));
    }

    private static DateOnly FutureDate() =>
        DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30));

    private sealed class LotRaceHook
    {
        public sealed record CompetingLot(string LotCode, DateOnly? ExpiryDate);

        public CompetingLot? Competing { get; set; }

        public bool HideWinnerAfterRace { get; set; }

        public bool HideLookups { get; set; }
    }

    /// <summary>
    /// Simulates losing the lot creation race on SQLite: just before the service
    /// inserts a lot, the competing lot is committed-equivalent (same connection and
    /// transaction), and the lookup reports "not found" as a stale read would.
    /// </summary>
    private sealed class RacingPurchasingRepository : PurchasingRepository
    {
        private readonly AppDbContext db;
        private readonly LotRaceHook hook;
        private readonly CatalogCallRecorder recorder;

        public RacingPurchasingRepository(
            AppDbContext db,
            LotRaceHook hook,
            CatalogCallRecorder recorder)
            : base(db)
        {
            this.db = db;
            this.hook = hook;
            this.recorder = recorder;
        }

        private bool InTransaction => db.Database.CurrentTransaction is not null;

        public override Task<PurchaseOrder?> GetPurchaseForUpdateAsync(
            Guid purchaseId,
            CancellationToken cancellationToken)
        {
            recorder.Record("GetPurchaseForUpdate", InTransaction, [purchaseId]);
            return base.GetPurchaseForUpdateAsync(purchaseId, cancellationToken);
        }

        public override Task<Receiving?> GetReceivingForUpdateAsync(
            Guid receivingId,
            CancellationToken cancellationToken)
        {
            recorder.Record("GetReceivingForUpdate", InTransaction, [receivingId]);
            return base.GetReceivingForUpdateAsync(receivingId, cancellationToken);
        }

        public override Task<bool> HasMovementsForReceivingAsync(
            Guid receivingId,
            CancellationToken cancellationToken)
        {
            recorder.Record("HasMovementsForReceiving", InTransaction, [receivingId]);
            return base.HasMovementsForReceivingAsync(receivingId, cancellationToken);
        }

        public override async Task<InventoryLot?> GetInventoryLotForUpdateAsync(
            Guid productId,
            Guid supplierId,
            string lotCode,
            CancellationToken cancellationToken)
        {
            if (hook.Competing is { } competing)
            {
                hook.Competing = null;
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"INSERT INTO InventoryLots (LotId, ProductId, SupplierId, LotCode, ExpiryDate, CreatedAt) VALUES ({Guid.NewGuid()}, {productId}, {supplierId}, {competing.LotCode}, {competing.ExpiryDate}, {DateTime.UtcNow})",
                    cancellationToken);
                hook.HideLookups = hook.HideWinnerAfterRace;
                return null;
            }

            if (hook.HideLookups)
            {
                return null;
            }

            return await base.GetInventoryLotForUpdateAsync(
                productId,
                supplierId,
                lotCode,
                cancellationToken);
        }

        public override bool IsInventoryLotIdentityViolation(DbUpdateException exception)
        {
            return exception.GetBaseException() is SqliteException { SqliteErrorCode: 19 } sqlite
                && sqlite.Message.Contains(
                    "UNIQUE constraint failed: InventoryLots.ProductId, InventoryLots.SupplierId, InventoryLots.LotCode",
                    StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task CreateUpdateAndConfirmFollowTheCategoryFirstLockingProtocol()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var secondProductId = await host.CreateAdditionalProductAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var purchaseId = await host.CreateTwoProductPurchaseAsync(
            manager.AccessToken, product.SupplierId, product.ProductId, secondProductId);
        var lineA = await host.GetPurchaseLineIdForProductAsync(purchaseId, product.ProductId);
        var lineB = await host.GetPurchaseLineIdForProductAsync(purchaseId, secondProductId);
        var expectedCategories = await host.ReadAsync(db => db.Products
            .Where(item => item.ProductId == product.ProductId
                || item.ProductId == secondProductId)
            .Select(item => item.CategoryId)
            .ToListAsync());

        host.CatalogCalls.Reset();
        using var created = await host.SendLinesAsync(
            HttpMethod.Post,
            $"/api/v1/purchases/{purchaseId}/receiving",
            manager.AccessToken,
            (lineA, 1m, "LOT-A", null),
            (lineB, 1m, "LOT-B", null));
        var receivingId = await ReadReceivingIdAsync(created);
        host.CatalogCalls.AssertCategoryFirstProtocol(expectedCategories);
        host.CatalogCalls.AssertCategoryLockBeforeChildReads();

        host.CatalogCalls.Reset();
        using var updated = await host.SendLinesAsync(
            HttpMethod.Put,
            $"/api/v1/receivings/{receivingId}",
            manager.AccessToken,
            (lineA, 2m, "LOT-A", null),
            (lineB, 2m, "LOT-B", null));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        host.CatalogCalls.AssertCategoryFirstProtocol(expectedCategories);
        host.CatalogCalls.AssertCategoryLockBeforeChildReads();

        host.CatalogCalls.Reset();
        using var confirmed = await host.ConfirmAsync(manager.AccessToken, receivingId);
        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        host.CatalogCalls.AssertCategoryFirstProtocol(expectedCategories);
        host.CatalogCalls.AssertCategoryLockBeforeChildReads();
    }

    [Fact]
    public async Task CategoryMappingChangedAfterPreReadReturnsConflictOnCreate()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var purchaseId = await host.CreatePurchaseAsync(
            manager.AccessToken, product.SupplierId, product.ProductId, 5m, 1m);
        host.CatalogCalls.AfterFirstPreRead = () => host.MoveProductToNewCategoryAsync(product.ProductId);

        using var response = await host.CreateDraftReceivingAsync(
            manager.AccessToken, purchaseId, 5m);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(0, await host.ReadAsync(db => db.Receivings.CountAsync()));
        Assert.Equal(0, await host.ReadAsync(db => db.InventoryLots.CountAsync()));
    }

    [Fact]
    public async Task CategoryMappingChangedAfterPreReadReturnsConflictOnUpdate()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var purchaseId = await host.CreatePurchaseAsync(
            manager.AccessToken, product.SupplierId, product.ProductId, 5m, 1m);
        using var created = await host.CreateDraftReceivingAsync(
            manager.AccessToken, purchaseId, 5m, "LOT-ORIG");
        var receivingId = await ReadReceivingIdAsync(created);
        var purchaseLineId = await host.GetPurchaseLineIdAsync(purchaseId);
        host.CatalogCalls.Reset();
        host.CatalogCalls.AfterFirstPreRead = () => host.MoveProductToNewCategoryAsync(product.ProductId);

        using var response = await host.SendLinesAsync(
            HttpMethod.Put,
            $"/api/v1/receivings/{receivingId}",
            manager.AccessToken,
            (purchaseLineId, 3m, "LOT-NEW", null));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var line = Assert.Single(await host.ReadAsync(db => db.ReceivingDetails
            .Include(item => item.InventoryLot)
            .ToListAsync()));
        Assert.Equal("LOT-ORIG", line.InventoryLot!.LotCode);
        Assert.Equal(5m, line.ReceivedQuantity);
    }

    [Fact]
    public async Task CategoryMappingChangedAfterPreReadReturnsConflictOnConfirm()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var purchaseId = await host.CreatePurchaseAsync(
            manager.AccessToken, product.SupplierId, product.ProductId, 5m, 1m);
        using var created = await host.CreateDraftReceivingAsync(
            manager.AccessToken, purchaseId, 5m);
        var receivingId = await ReadReceivingIdAsync(created);
        host.CatalogCalls.Reset();
        host.CatalogCalls.AfterFirstPreRead = () => host.MoveProductToNewCategoryAsync(product.ProductId);

        using var response = await host.ConfirmAsync(manager.AccessToken, receivingId);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await AssertNothingConfirmedAsync(host, purchaseId, receivingId);
    }

    [Fact]
    public async Task ConfirmReturnsConflictWhenLotExpiredAfterDraftWasCreated()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var purchaseId = await host.CreatePurchaseAsync(
            manager.AccessToken, product.SupplierId, product.ProductId, 5m, 1m);
        using var created = await host.CreateDraftReceivingAsync(
            manager.AccessToken, purchaseId, 5m, "LOT-OLD", FutureDate());
        var receivingId = await ReadReceivingIdAsync(created);
        await host.ExecuteSqlAsync(
            "UPDATE InventoryLots SET ExpiryDate = '2000-01-01' WHERE LotCode = 'LOT-OLD'");

        using var response = await host.ConfirmAsync(manager.AccessToken, receivingId);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await AssertNothingConfirmedAsync(host, purchaseId, receivingId);
    }

    [Fact]
    public async Task InvalidReceivingInputIsStillBadRequest()
    {
        await using var host = await TestHost.CreateAsync();
        var product = await host.CreateProductAndSupplierAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        await host.SetCategoryRequiresExpiryAsync(product.ProductId, true);
        var purchaseId = await host.CreatePurchaseAsync(
            manager.AccessToken, product.SupplierId, product.ProductId, 5m, 1m);
        var purchaseLineId = await host.GetPurchaseLineIdAsync(purchaseId);
        var url = $"/api/v1/purchases/{purchaseId}/receiving";

        using var missingLotCode = host.CreateRequest(
            HttpMethod.Post,
            url,
            manager.AccessToken,
            new { lines = new[] { new { purchaseLineId, actualReceivedQuantity = 1m } } });
        using var missingLotCodeResponse = await host.Client.SendAsync(missingLotCode);
        Assert.Equal(HttpStatusCode.BadRequest, missingLotCodeResponse.StatusCode);

        using var negative = await host.SendLinesAsync(
            HttpMethod.Post, url, manager.AccessToken,
            (purchaseLineId, -1m, "LOT-1", FutureDate()));
        Assert.Equal(HttpStatusCode.BadRequest, negative.StatusCode);

        using var missingExpiry = await host.SendLinesAsync(
            HttpMethod.Post, url, manager.AccessToken, (purchaseLineId, 1m, "LOT-1", null));
        Assert.Equal(HttpStatusCode.BadRequest, missingExpiry.StatusCode);

        using var created = await host.CreateDraftReceivingAsync(
            manager.AccessToken, purchaseId, 1m, "LOT-OK", FutureDate());
        var receivingId = await ReadReceivingIdAsync(created);
        using var updateMissingExpiry = await host.SendLinesAsync(
            HttpMethod.Put,
            $"/api/v1/receivings/{receivingId}",
            manager.AccessToken,
            (purchaseLineId, 1m, "LOT-OK", null));
        Assert.Equal(HttpStatusCode.BadRequest, updateMissingExpiry.StatusCode);
    }

    private sealed class TestHost : IAsyncDisposable
    {
        private readonly WebApplication application;
        private readonly SqliteConnection databaseKeeper;

        private TestHost(WebApplication application, SqliteConnection databaseKeeper)
        {
            this.application = application;
            this.databaseKeeper = databaseKeeper;
            Client = application.GetTestClient();
        }

        public HttpClient Client { get; }

        public CatalogCallRecorder CatalogCalls => application.Services.GetRequiredService<CatalogCallRecorder>();

        public LotRaceHook LotRace => application.Services.GetRequiredService<LotRaceHook>();

        public static async Task<TestHost> CreateAsync()
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = $"purchase-inventory-{Guid.NewGuid():N}",
                Mode = SqliteOpenMode.Memory,
                Cache = SqliteCacheMode.Shared,
                DefaultTimeout = 10
            }.ToString();
            var databaseKeeper = new SqliteConnection(connectionString);
            await databaseKeeper.OpenAsync();
            SqliteTestProvider.RegisterEmailCollation(databaseKeeper);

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
                .AddApplicationPart(typeof(PurchasesController).Assembly);
            builder.Services.AddOpenApi();
            builder.Services.AddDbContext<AppDbContext>(options =>
                options.UseSqlite(connectionString)
                    .AddInterceptors(new EmailCollationInterceptor()));
            builder.Services.AddSingleton<LotRaceHook>();
            builder.Services.AddScoped<IPurchasingRepository, RacingPurchasingRepository>();
            builder.Services.AddSingleton<CatalogCallRecorder>();
            builder.Services.AddScoped<ICatalogRepository, RecordingCatalogRepository>();
            builder.Services.AddScoped<IInventoryRepository, InventoryRepository>();
            builder.Services.AddScoped<IPurchasingService, PurchasingService>();
            builder.Services.AddScoped<IReceivingService, ReceivingService>();
            builder.Services.AddScoped<IInventoryService, InventoryService>();
            builder.Services.AddExceptionHandler<ApiExceptionHandler>();
            builder.Services.AddProblemDetails();
            builder.Services.AddJwtTokenServices();
            builder.Services.AddJwtBearerAuthentication();

            var application = builder.Build();
            await using (var scope = application.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await db.Database.EnsureCreatedAsync();
                db.Roles.AddRange(
                    CreateRole(RoleAuthorizationPolicies.AdminRole),
                    CreateRole(RoleAuthorizationPolicies.ManagerRole),
                    CreateRole(RoleAuthorizationPolicies.CashierRole),
                    CreateRole(RoleAuthorizationPolicies.WarehouseStaffRole));
                await db.SaveChangesAsync();
            }

            application.UseExceptionHandler();
            application.UseAuthentication();
            application.UseAuthorization();
            application.MapOpenApi();
            application.MapControllers();
            await application.StartAsync();
            return new TestHost(application, databaseKeeper);
        }

        public HttpRequestMessage CreateRequest(
            HttpMethod method,
            string path,
            string? accessToken = null,
            object? body = null)
        {
            var request = new HttpRequestMessage(method, path);
            if (accessToken is not null)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue(
                    "Bearer",
                    accessToken);
            }

            if (body is not null)
            {
                request.Content = JsonContent.Create(body);
            }

            return request;
        }

        public async Task<TestProduct> CreateProductAndSupplierAsync()
        {
            await using var scope = application.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var category = new Category
            {
                CategoryId = Guid.NewGuid(),
                Name = $"Category-{Guid.NewGuid():N}",
                IsActive = true
            };
            var supplier = new Supplier
            {
                SupplierId = Guid.NewGuid(),
                Name = $"Supplier-{Guid.NewGuid():N}",
                IsActive = true
            };
            var product = new Product
            {
                ProductId = Guid.NewGuid(),
                CategoryId = category.CategoryId,
                Sku = $"SKU-{Guid.NewGuid():N}",
                Name = "Test product",
                SellingPrice = 10m,
                UnitName = "piece",
                IsActive = true
            };
            db.Categories.Add(category);
            db.Suppliers.Add(supplier);
            db.Products.Add(product);
            await db.SaveChangesAsync();
            return new TestProduct(supplier.SupplierId, product.ProductId);
        }

        public async Task<Guid> CreateProductInCategoryOfAsync(Guid existingProductId)
        {
            await using var scope = application.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var categoryId = await db.Products
                .Where(item => item.ProductId == existingProductId)
                .Select(item => item.CategoryId)
                .SingleAsync();
            var product = new Product
            {
                ProductId = Guid.NewGuid(),
                CategoryId = categoryId,
                Sku = $"SKU-{Guid.NewGuid():N}",
                Name = "Same category product",
                SellingPrice = 10m,
                UnitName = "piece",
                IsActive = true
            };
            db.Products.Add(product);
            await db.SaveChangesAsync();
            return product.ProductId;
        }

        public async Task<Guid> CreateAdditionalProductAsync()
        {
            await using var scope = application.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var category = new Category
            {
                CategoryId = Guid.NewGuid(),
                Name = $"Category-{Guid.NewGuid():N}",
                IsActive = true
            };
            var product = new Product
            {
                ProductId = Guid.NewGuid(),
                CategoryId = category.CategoryId,
                Sku = $"SKU-{Guid.NewGuid():N}",
                Name = "Replacement product",
                SellingPrice = 10m,
                UnitName = "piece",
                IsActive = true
            };
            db.Categories.Add(category);
            db.Products.Add(product);
            await db.SaveChangesAsync();
            return product.ProductId;
        }

        public async Task SetSupplierActiveAsync(Guid supplierId, bool isActive)
        {
            await using var scope = application.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var supplier = await db.Suppliers.SingleAsync(item => item.SupplierId == supplierId);
            supplier.IsActive = isActive;
            await db.SaveChangesAsync();
        }

        public async Task SetProductActiveAsync(Guid productId, bool isActive)
        {
            await using var scope = application.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var product = await db.Products.SingleAsync(item => item.ProductId == productId);
            product.IsActive = isActive;
            await db.SaveChangesAsync();
        }

        public async Task InstallStockMovementFailureTriggerAsync()
        {
            await using var scope = application.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER FailStockMovementInsert "
                + "BEFORE INSERT ON StockMovements "
                + "BEGIN SELECT RAISE(ABORT, 'simulated stock movement failure'); END;");
        }

        public async Task<Guid> CreatePurchaseAsync(
            string accessToken,
            Guid supplierId,
            Guid productId,
            decimal quantity,
            decimal unitCost)
        {
            using var request = CreateRequest(
                HttpMethod.Post,
                "/api/v1/purchases",
                accessToken,
                new
                {
                    supplierId,
                    lines = new[] { new { productId, orderedQuantity = quantity, unitCost } }
                });
            using var response = await Client.SendAsync(request);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return json.RootElement.GetProperty("purchaseId").GetGuid();
        }

        public async Task<HttpResponseMessage> SendLinesAsync(
            HttpMethod method,
            string path,
            string accessToken,
            params (Guid PurchaseLineId, decimal Quantity, string LotCode, DateOnly? ExpiryDate)[] lines)
        {
            using var request = CreateRequest(
                method,
                path,
                accessToken,
                new
                {
                    lines = lines.Select(line => new
                    {
                        purchaseLineId = line.PurchaseLineId,
                        actualReceivedQuantity = line.Quantity,
                        lotCode = line.LotCode,
                        expiryDate = line.ExpiryDate
                    }).ToArray()
                });
            return await Client.SendAsync(request);
        }

        public Task<HttpResponseMessage> ConfirmAsync(string accessToken, Guid receivingId)
        {
            var request = CreateRequest(
                HttpMethod.Post,
                $"/api/v1/receivings/{receivingId}/confirm",
                accessToken);
            return Client.SendAsync(request);
        }

        public async Task ExecuteSqlAsync(string sql)
        {
            await using var scope = application.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.ExecuteSqlRawAsync(sql);
        }

        public Task SetCategoryRequiresExpiryAsync(Guid productId, bool requiresExpiry)
        {
            return ReadAsync(async db =>
            {
                var category = await db.Products
                    .Where(item => item.ProductId == productId)
                    .Select(item => item.Category)
                    .SingleAsync();
                category.RequiresExpiryDate = requiresExpiry;
                await db.SaveChangesAsync();
                return true;
            });
        }
        public async Task<Guid> CreateTwoProductPurchaseAsync(
            string accessToken,
            Guid supplierId,
            Guid firstProductId,
            Guid secondProductId)
        {
            using var request = CreateRequest(
                HttpMethod.Post,
                "/api/v1/purchases",
                accessToken,
                new
                {
                    supplierId,
                    lines = new[]
                    {
                        new { productId = firstProductId, orderedQuantity = 5m, unitCost = 1m },
                        new { productId = secondProductId, orderedQuantity = 5m, unitCost = 1m }
                    }
                });
            using var response = await Client.SendAsync(request);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return json.RootElement.GetProperty("purchaseId").GetGuid();
        }

        public Task<Guid> GetPurchaseLineIdForProductAsync(Guid purchaseId, Guid productId)
        {
            return ReadAsync(db => db.PurchaseOrderDetails
                .Where(line => line.PurchaseId == purchaseId && line.ProductId == productId)
                .Select(line => line.PurchaseLineId)
                .SingleAsync());
        }

        public async Task MoveProductToNewCategoryAsync(Guid productId)
        {
            await using var scope = application.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var category = new Category
            {
                CategoryId = Guid.NewGuid(),
                Name = $"Moved-{Guid.NewGuid():N}",
                IsActive = true
            };
            db.Categories.Add(category);
            var product = await db.Products.SingleAsync(item => item.ProductId == productId);
            product.CategoryId = category.CategoryId;
            await db.SaveChangesAsync();
        }
        public async Task<Guid> GetPurchaseLineIdAsync(Guid purchaseId, int index = 0)
        {
            var ids = await ReadAsync(db => db.PurchaseOrderDetails
                .Where(line => line.PurchaseId == purchaseId)
                .OrderBy(line => line.SkuSnapshot)
                .Select(line => line.PurchaseLineId)
                .ToListAsync());
            return ids[index];
        }

        public async Task<HttpResponseMessage> CreateDraftReceivingAsync(
            string accessToken,
            Guid purchaseId,
            decimal quantity,
            string lotCode = "LOT-A",
            DateOnly? expiryDate = null)
        {
            var purchaseLineId = await GetPurchaseLineIdAsync(purchaseId);
            using var request = CreateRequest(
                HttpMethod.Post,
                $"/api/v1/purchases/{purchaseId}/receiving",
                accessToken,
                new
                {
                    lines = new[]
                    {
                        new
                        {
                            purchaseLineId,
                            actualReceivedQuantity = quantity,
                            lotCode,
                            expiryDate
                        }
                    }
                });
            return await Client.SendAsync(request);
        }

        public async Task<TestUser> AddUserAsync(string roleCode)
        {
            await using var scope = application.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var role = await db.Roles.SingleAsync(item => item.RoleCode == roleCode);
            var employee = new Employee
            {
                EmployeeId = Guid.NewGuid(),
                FullName = $"{roleCode} Employee",
                IsActive = true
            };
            var user = new User
            {
                UserId = Guid.NewGuid(),
                EmployeeId = employee.EmployeeId,
                RoleId = role.RoleId,
                Email = $"{Guid.NewGuid():N}@example.com",
                IsActive = true,
                Role = role
            };
            user.PasswordHash = new PasswordHasher<User>()
                .HashPassword(user, "test-password-for-purchasing");
            db.Employees.Add(employee);
            db.Users.Add(user);
            await db.SaveChangesAsync();

            var tokenService = scope.ServiceProvider.GetRequiredService<IAccessTokenService>();
            return new TestUser(user.UserId, tokenService.CreateAccessToken(user).AccessToken);
        }

        public async Task<T> ReadAsync<T>(Func<AppDbContext, Task<T>> read)
        {
            await using var scope = application.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            return await read(db);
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

    private sealed record TestProduct(Guid SupplierId, Guid ProductId);

    private sealed record TestUser(Guid UserId, string AccessToken);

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
