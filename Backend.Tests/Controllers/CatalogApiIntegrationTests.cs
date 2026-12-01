using System.Data.Common;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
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

public sealed class CatalogApiIntegrationTests
{
    static CatalogApiIntegrationTests()
    {
        SqliteTestProvider.Initialize();
    }

    [Fact]
    public async Task CategoryCrudValidatesDuplicatesAndUsesStatusInsteadOfDelete()
    {
        await using var host = await TestHost.CreateAsync();
        var catalogManager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);

        using var invalidRequest = host.CreateRequest(
            HttpMethod.Post,
            "/api/v1/categories",
            catalogManager.AccessToken,
            new { name = "  ", description = (string?)null });
        using var invalidResponse = await host.Client.SendAsync(invalidRequest);
        Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);

        var category = await host.CreateCategoryAsync(
            catalogManager.AccessToken,
            "Pantry",
            "Shelf-stable goods");
        using var duplicateRequest = host.CreateRequest(
            HttpMethod.Post,
            "/api/v1/categories",
            catalogManager.AccessToken,
            new { name = "Pantry", description = (string?)null });
        using var duplicateResponse = await host.Client.SendAsync(duplicateRequest);
        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);

        using var updateRequest = host.CreateRequest(
            HttpMethod.Put,
            $"/api/v1/categories/{category.Id}",
            manager.AccessToken,
            new
            {
                name = "Dry Goods",
                description = "Updated description",
                requiresExpiryDate = false
            });
        using var updateResponse = await host.Client.SendAsync(updateRequest);
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        using var statusRequest = host.CreateRequest(
            HttpMethod.Patch,
            $"/api/v1/categories/{category.Id}/status",
            catalogManager.AccessToken,
            new { isActive = false });
        using var statusResponse = await host.Client.SendAsync(statusRequest);
        Assert.Equal(HttpStatusCode.OK, statusResponse.StatusCode);

        using var getRequest = host.CreateRequest(
            HttpMethod.Get,
            $"/api/v1/categories/{category.Id}",
            manager.AccessToken);
        using var getResponse = await host.Client.SendAsync(getRequest);
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        using var responseJson = JsonDocument.Parse(
            await getResponse.Content.ReadAsStringAsync());
        Assert.False(responseJson.RootElement.GetProperty("isActive").GetBoolean());
        Assert.Equal("Dry Goods", responseJson.RootElement.GetProperty("name").GetString());

        using var deleteRequest = host.CreateRequest(
            HttpMethod.Delete,
            $"/api/v1/categories/{category.Id}",
            catalogManager.AccessToken);
        using var deleteResponse = await host.Client.SendAsync(deleteRequest);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, deleteResponse.StatusCode);
        Assert.Equal(1, await host.ReadAsync(db => db.Categories.CountAsync()));
    }

    [Fact]
    public async Task CategoryExpiryPolicyAllowsEmptyOrDatedLotsAndKeepsDatesWhenDisabled()
    {
        await using var host = await TestHost.CreateAsync();
        var catalogManager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var category = await host.CreateCategoryAsync(catalogManager.AccessToken, "Expiry Goods");
        var firstProduct = await host.CreateProductAsync(
            catalogManager.AccessToken,
            category.Id,
            "EXP-001",
            null,
            "First product",
            10m);

        using var enableWithoutInventory = await host.UpdateCategoryExpiryAsync(
            catalogManager.AccessToken,
            category.Id,
            "Expiry Goods",
            true);
        Assert.Equal(HttpStatusCode.OK, enableWithoutInventory.StatusCode);

        using var disableWithoutInventory = await host.UpdateCategoryExpiryAsync(
            catalogManager.AccessToken,
            category.Id,
            "Expiry Goods",
            false);
        Assert.Equal(HttpStatusCode.OK, disableWithoutInventory.StatusCode);

        await host.AddLotInventoryAsync(firstProduct.Id, expiryDate: null, quantity: 0m);
        var secondProduct = await host.CreateProductAsync(
            catalogManager.AccessToken,
            category.Id,
            "EXP-002",
            null,
            "Second product",
            10m);
        var expectedExpiryDate = new DateOnly(2030, 5, 1);
        var datedLotId = await host.AddLotInventoryAsync(
            secondProduct.Id,
            expectedExpiryDate,
            quantity: 2m);

        using var enableWithOnlyValidStock = await host.UpdateCategoryExpiryAsync(
            catalogManager.AccessToken,
            category.Id,
            "Expiry Goods",
            true);
        Assert.Equal(HttpStatusCode.OK, enableWithOnlyValidStock.StatusCode);
        using var disableAgain = await host.UpdateCategoryExpiryAsync(
            catalogManager.AccessToken,
            category.Id,
            "Expiry Goods",
            false);
        Assert.Equal(HttpStatusCode.OK, disableAgain.StatusCode);

        var persistedExpiry = await host.ReadAsync(db => db.InventoryLots
            .Where(lot => lot.LotId == datedLotId)
            .Select(lot => lot.ExpiryDate)
            .SingleAsync());
        Assert.Equal(expectedExpiryDate, persistedExpiry);
    }

    [Fact]
    public async Task CategoryExpiryPolicyRejectsAnyPositiveUndatedLotAcrossProducts()
    {
        await using var host = await TestHost.CreateAsync();
        var catalogManager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var category = await host.CreateCategoryAsync(catalogManager.AccessToken, "Mixed Lots");
        var datedProduct = await host.CreateProductAsync(
            catalogManager.AccessToken,
            category.Id,
            "MIX-001",
            null,
            "Dated product",
            10m);
        var undatedProduct = await host.CreateProductAsync(
            catalogManager.AccessToken,
            category.Id,
            "MIX-002",
            null,
            "Undated product",
            10m);
        await host.AddLotInventoryAsync(
            datedProduct.Id,
            new DateOnly(2030, 5, 1),
            quantity: 1m);
        await host.AddLotInventoryAsync(undatedProduct.Id, expiryDate: null, quantity: 1m);

        using var updateResponse = await host.UpdateCategoryExpiryAsync(
            catalogManager.AccessToken,
            category.Id,
            "Mixed Lots",
            true);
        Assert.Equal(HttpStatusCode.Conflict, updateResponse.StatusCode);
        using var problem = JsonDocument.Parse(
            await updateResponse.Content.ReadAsStringAsync());
        Assert.Contains(
            "ExpiryDate",
            problem.RootElement.GetProperty("detail").GetString(),
            StringComparison.Ordinal);

        var requiresExpiryDate = await host.ReadAsync(db => db.Categories
            .Where(item => item.CategoryId == category.Id)
            .Select(item => item.RequiresExpiryDate)
            .SingleAsync());
        Assert.False(requiresExpiryDate);
    }

    [Fact]
    public async Task CategoryExpiryPolicyRejectsPositiveInventoryWithoutLotAssignment()
    {
        await using var host = await TestHost.CreateAsync();
        var catalogManager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var category = await host.CreateCategoryAsync(catalogManager.AccessToken, "Unassigned stock");
        var product = await host.CreateProductAsync(
            catalogManager.AccessToken,
            category.Id,
            "UNASSIGNED-001",
            null,
            "Unassigned stock product",
            10m);
        await host.AddUnassignedInventoryAsync(product.Id, 1m);

        using var updateResponse = await host.UpdateCategoryExpiryAsync(
            catalogManager.AccessToken,
            category.Id,
            "Unassigned stock",
            true);

        Assert.Equal(HttpStatusCode.Conflict, updateResponse.StatusCode);
        var requiresExpiryDate = await host.ReadAsync(db => db.Categories
            .Where(item => item.CategoryId == category.Id)
            .Select(item => item.RequiresExpiryDate)
            .SingleAsync());
        Assert.False(requiresExpiryDate);
    }

    [Fact]
    public async Task ProductCrudChecksCategorySkuBarcodeAndPriceAndKeepsInactiveHistory()
    {
        await using var host = await TestHost.CreateAsync();
        var catalogManager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var category = await host.CreateCategoryAsync(catalogManager.AccessToken, "Fresh");

        var product = await host.CreateProductAsync(
            manager.AccessToken,
            category.Id,
            sku: "FRESH-001",
            barcode: "400001",
            name: "Apples",
            sellingPrice: 1250.50m,
            unitName: "  mL  ");

        Assert.Equal(1250.50m, product.SellingPrice);
        Assert.Equal("mL", product.UnitName);

        using var missingUnitNameRequest = host.CreateRequest(
            HttpMethod.Post,
            "/api/v1/products",
            catalogManager.AccessToken,
            new
            {
                sku = "FRESH-006",
                barcode = (string?)null,
                name = "Missing unit",
                description = (string?)null,
                categoryId = category.Id,
                sellingPrice = 10m
            });
        using var missingUnitNameResponse =
            await host.Client.SendAsync(missingUnitNameRequest);
        Assert.Equal(HttpStatusCode.BadRequest, missingUnitNameResponse.StatusCode);

        using var whitespaceUnitNameRequest = host.CreateRequest(
            HttpMethod.Post,
            "/api/v1/products",
            catalogManager.AccessToken,
            ProductPayload(
                category.Id,
                "FRESH-007",
                null,
                "Whitespace unit",
                10m,
                "   "));
        using var whitespaceUnitNameResponse =
            await host.Client.SendAsync(whitespaceUnitNameRequest);
        Assert.Equal(HttpStatusCode.BadRequest, whitespaceUnitNameResponse.StatusCode);

        using var longUnitNameRequest = host.CreateRequest(
            HttpMethod.Post,
            "/api/v1/products",
            catalogManager.AccessToken,
            ProductPayload(
                category.Id,
                "FRESH-008",
                null,
                "Long unit",
                10m,
                new string('x', 51)));
        using var longUnitNameResponse = await host.Client.SendAsync(longUnitNameRequest);
        Assert.Equal(HttpStatusCode.BadRequest, longUnitNameResponse.StatusCode);

        var maximumLengthUnitName = new string('x', 50);
        using var trimmedBoundaryUnitNameRequest = host.CreateRequest(
            HttpMethod.Post,
            "/api/v1/products",
            catalogManager.AccessToken,
            ProductPayload(
                category.Id,
                "FRESH-009",
                null,
                "Maximum unit",
                10m,
                $" {maximumLengthUnitName} "));
        using var trimmedBoundaryUnitNameResponse =
            await host.Client.SendAsync(trimmedBoundaryUnitNameRequest);
        Assert.Equal(HttpStatusCode.Created, trimmedBoundaryUnitNameResponse.StatusCode);
        using var trimmedBoundaryJson = JsonDocument.Parse(
            await trimmedBoundaryUnitNameResponse.Content.ReadAsStringAsync());
        Assert.Equal(
            maximumLengthUnitName,
            trimmedBoundaryJson.RootElement.GetProperty("unitName").GetString());

        using var duplicateSkuRequest = host.CreateRequest(
            HttpMethod.Post,
            "/api/v1/products",
            catalogManager.AccessToken,
            ProductPayload(category.Id, "FRESH-001", "400002", "Other apples", 1400m));
        using var duplicateSkuResponse = await host.Client.SendAsync(duplicateSkuRequest);
        Assert.Equal(HttpStatusCode.Conflict, duplicateSkuResponse.StatusCode);

        using var duplicateBarcodeRequest = host.CreateRequest(
            HttpMethod.Post,
            "/api/v1/products",
            catalogManager.AccessToken,
            ProductPayload(category.Id, "FRESH-002", "400001", "Other product", 100m));
        using var duplicateBarcodeResponse = await host.Client.SendAsync(duplicateBarcodeRequest);
        Assert.Equal(HttpStatusCode.Conflict, duplicateBarcodeResponse.StatusCode);

        using var invalidPriceRequest = host.CreateRequest(
            HttpMethod.Post,
            "/api/v1/products",
            catalogManager.AccessToken,
            ProductPayload(category.Id, "FRESH-003", null, "Negative price", -1m));
        using var invalidPriceResponse = await host.Client.SendAsync(invalidPriceRequest);
        Assert.Equal(HttpStatusCode.BadRequest, invalidPriceResponse.StatusCode);

        using var missingCategoryRequest = host.CreateRequest(
            HttpMethod.Post,
            "/api/v1/products",
            catalogManager.AccessToken,
            ProductPayload(Guid.NewGuid(), "FRESH-004", null, "Missing category", 10m));
        using var missingCategoryResponse = await host.Client.SendAsync(missingCategoryRequest);
        Assert.Equal(HttpStatusCode.BadRequest, missingCategoryResponse.StatusCode);

        using var disableCategoryRequest = host.CreateRequest(
            HttpMethod.Patch,
            $"/api/v1/categories/{category.Id}/status",
            catalogManager.AccessToken,
            new { isActive = false });
        using var disableCategoryResponse = await host.Client.SendAsync(disableCategoryRequest);
        Assert.Equal(HttpStatusCode.OK, disableCategoryResponse.StatusCode);

        using var inactiveCategoryRequest = host.CreateRequest(
            HttpMethod.Post,
            "/api/v1/products",
            catalogManager.AccessToken,
            ProductPayload(category.Id, "FRESH-005", null, "Inactive category", 10m));
        using var inactiveCategoryResponse = await host.Client.SendAsync(inactiveCategoryRequest);
        Assert.Equal(HttpStatusCode.BadRequest, inactiveCategoryResponse.StatusCode);

        using var updateRequest = host.CreateRequest(
            HttpMethod.Put,
            $"/api/v1/products/{product.Id}",
            manager.AccessToken,
            ProductPayload(
                category.Id,
                "FRESH-001",
                "400001",
                "Apples Updated",
                1300.25m,
                "  box  "));
        using var updateResponse = await host.Client.SendAsync(updateRequest);
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        using var updateJson = JsonDocument.Parse(await updateResponse.Content.ReadAsStringAsync());
        Assert.Equal("Apples Updated", updateJson.RootElement.GetProperty("name").GetString());
        Assert.Equal("box", updateJson.RootElement.GetProperty("unitName").GetString());
        Assert.Equal(
            "Fresh",
            updateJson.RootElement.GetProperty("categoryName").GetString());

        using var statusRequest = host.CreateRequest(
            HttpMethod.Patch,
            $"/api/v1/products/{product.Id}/status",
            catalogManager.AccessToken,
            new { isActive = false });
        using var statusResponse = await host.Client.SendAsync(statusRequest);
        Assert.Equal(HttpStatusCode.OK, statusResponse.StatusCode);

        using var deleteRequest = host.CreateRequest(
            HttpMethod.Delete,
            $"/api/v1/products/{product.Id}",
            catalogManager.AccessToken);
        using var deleteResponse = await host.Client.SendAsync(deleteRequest);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, deleteResponse.StatusCode);

        var persisted = await host.ReadAsync(db => db.Products
            .Include(item => item.Category)
            .SingleAsync(item => item.ProductId == product.Id));
        Assert.False(persisted.IsActive);
        Assert.Equal("Fresh", persisted.Category.Name);
        Assert.Equal(1300.25m, persisted.SellingPrice);
        Assert.Equal("box", persisted.UnitName);
        Assert.Equal(2, await host.ReadAsync(db => db.Products.CountAsync()));
    }

    [Fact]
    public async Task ProductCategoryTransitionChecksOnlyWhenMovingAndPreservesLotExpiry()
    {
        await using var host = await TestHost.CreateAsync();
        var catalogManager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var source = await host.CreateCategoryAsync(catalogManager.AccessToken, "Source");
        var noExpiryTarget = await host.CreateCategoryAsync(catalogManager.AccessToken, "No expiry");
        var expiryTarget = await host.CreateCategoryAsync(catalogManager.AccessToken, "Expiry target");
        using (var enableExpiry = await host.UpdateCategoryExpiryAsync(
                   catalogManager.AccessToken,
                   expiryTarget.Id,
                   "Expiry target",
                   true))
        {
            Assert.Equal(HttpStatusCode.OK, enableExpiry.StatusCode);
        }

        var blockedProduct = await host.CreateProductAsync(
            catalogManager.AccessToken,
            source.Id,
            "MOVE-001",
            null,
            "Blocked product",
            10m);
        await host.AddUnassignedInventoryAsync(blockedProduct.Id, 1m);

        using var unchangedCategoryRequest = host.CreateRequest(
            HttpMethod.Put,
            $"/api/v1/products/{blockedProduct.Id}",
            manager.AccessToken,
            ProductPayload(
                source.Id,
                "MOVE-001",
                null,
                "Blocked product",
                10m));
        using var unchangedCategoryResponse =
            await host.Client.SendAsync(unchangedCategoryRequest);
        Assert.Equal(HttpStatusCode.OK, unchangedCategoryResponse.StatusCode);

        using var blockedMoveRequest = host.CreateRequest(
            HttpMethod.Put,
            $"/api/v1/products/{blockedProduct.Id}",
            manager.AccessToken,
            ProductPayload(
                expiryTarget.Id,
                "MOVE-001",
                null,
                "Blocked product",
                10m));
        using var blockedMoveResponse = await host.Client.SendAsync(blockedMoveRequest);
        Assert.Equal(HttpStatusCode.Conflict, blockedMoveResponse.StatusCode);

        var blockedProductCategoryId = await host.ReadAsync(db => db.Products
            .Where(product => product.ProductId == blockedProduct.Id)
            .Select(product => product.CategoryId)
            .SingleAsync());
        Assert.Equal(source.Id, blockedProductCategoryId);

        var noExpiryProduct = await host.CreateProductAsync(
            catalogManager.AccessToken,
            source.Id,
            "MOVE-002",
            null,
            "No expiry product",
            10m);
        var storedExpiryDate = new DateOnly(2031, 6, 1);
        var lotId = await host.AddLotInventoryAsync(
            noExpiryProduct.Id,
            storedExpiryDate,
            quantity: 1m);
        using var allowedMoveRequest = host.CreateRequest(
            HttpMethod.Put,
            $"/api/v1/products/{noExpiryProduct.Id}",
            manager.AccessToken,
            ProductPayload(
                noExpiryTarget.Id,
                "MOVE-002",
                null,
                "No expiry product",
                10m));
        using var allowedMoveResponse = await host.Client.SendAsync(allowedMoveRequest);
        Assert.Equal(HttpStatusCode.OK, allowedMoveResponse.StatusCode);
        Assert.Equal(
            storedExpiryDate,
            await host.ReadAsync(db => db.InventoryLots
                .Where(lot => lot.LotId == lotId)
                .Select(lot => lot.ExpiryDate)
                .SingleAsync()));

        var validExpiryProduct = await host.CreateProductAsync(
            catalogManager.AccessToken,
            source.Id,
            "MOVE-003",
            null,
            "Valid expiry product",
            10m);
        var validLotId = await host.AddLotInventoryAsync(
            validExpiryProduct.Id,
            storedExpiryDate,
            quantity: 1m);
        using var validMoveRequest = host.CreateRequest(
            HttpMethod.Put,
            $"/api/v1/products/{validExpiryProduct.Id}",
            manager.AccessToken,
            ProductPayload(
                expiryTarget.Id,
                "MOVE-003",
                null,
                "Valid expiry product",
                10m));
        using var validMoveResponse = await host.Client.SendAsync(validMoveRequest);
        Assert.Equal(HttpStatusCode.OK, validMoveResponse.StatusCode);
        Assert.Equal(
            storedExpiryDate,
            await host.ReadAsync(db => db.InventoryLots
                .Where(lot => lot.LotId == validLotId)
                .Select(lot => lot.ExpiryDate)
                .SingleAsync()));
    }

    [Fact]
    public async Task ProductSearchAndPagingWorkAndReadPoliciesMatchTheRoleMatrix()
    {
        await using var host = await TestHost.CreateAsync();
        var catalogManager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var warehouse = await host.AddUserAsync(RoleAuthorizationPolicies.WarehouseStaffRole);
        var category = await host.CreateCategoryAsync(catalogManager.AccessToken, "Bakery");
        await host.CreateProductAsync(
            catalogManager.AccessToken, category.Id, "BREAD-001", null, "Bread One", 100m);
        await host.CreateProductAsync(
            catalogManager.AccessToken, category.Id, "BREAD-002", null, "Bread Two", 200m);

        using var searchRequest = host.CreateRequest(
            HttpMethod.Get,
            "/api/v1/products?search=BREAD-002&page=1&pageSize=1",
            cashier.AccessToken);
        using var searchResponse = await host.Client.SendAsync(searchRequest);
        Assert.Equal(HttpStatusCode.OK, searchResponse.StatusCode);
        using var searchJson = JsonDocument.Parse(
            await searchResponse.Content.ReadAsStringAsync());
        Assert.Equal(1, searchJson.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(
            "BREAD-002",
            searchJson.RootElement.GetProperty("items")[0].GetProperty("sku").GetString());
        Assert.Equal(1, searchJson.RootElement.GetProperty("totalPages").GetInt32());

        using var warehouseReadRequest = host.CreateRequest(
            HttpMethod.Get,
            "/api/v1/products",
            warehouse.AccessToken);
        using var warehouseReadResponse = await host.Client.SendAsync(warehouseReadRequest);
        Assert.Equal(HttpStatusCode.OK, warehouseReadResponse.StatusCode);

        using var cashierWriteRequest = host.CreateRequest(
            HttpMethod.Post,
            "/api/v1/products",
            cashier.AccessToken,
            ProductPayload(category.Id, "BREAD-003", null, "Forbidden", 100m));
        using var cashierWriteResponse = await host.Client.SendAsync(cashierWriteRequest);
        Assert.Equal(HttpStatusCode.Forbidden, cashierWriteResponse.StatusCode);

        using var categoryReadRequest = host.CreateRequest(
            HttpMethod.Get,
            "/api/v1/categories",
            cashier.AccessToken);
        using var categoryReadResponse = await host.Client.SendAsync(categoryReadRequest);
        Assert.Equal(HttpStatusCode.Forbidden, categoryReadResponse.StatusCode);

        using var anonymousRequest = host.Client.GetAsync("/api/v1/products");
        using var anonymousResponse = await anonymousRequest;
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);

        // ADMIN manages accounts only (Task 8.5.13): no catalog read or write.
        var admin = await host.AddUserAsync(RoleAuthorizationPolicies.AdminRole);
        foreach (var (method, path) in new[]
        {
            (HttpMethod.Get, "/api/v1/products"),
            (HttpMethod.Get, "/api/v1/categories"),
            (HttpMethod.Get, "/api/v1/suppliers"),
            (HttpMethod.Post, "/api/v1/products")
        })
        {
            using var adminRequest = host.CreateRequest(
                method,
                path,
                admin.AccessToken,
                method == HttpMethod.Post ? ProductPayload(category.Id, "ADMIN-001", null, "Admin", 1m) : null);
            using var adminResponse = await host.Client.SendAsync(adminRequest);
            Assert.Equal(HttpStatusCode.Forbidden, adminResponse.StatusCode);
        }
    }

    [Fact]
    public async Task SupplierCrudValidatesDuplicatesAndRestrictsWarehouseToReadOnly()
    {
        await using var host = await TestHost.CreateAsync();
        var catalogManager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var warehouse = await host.AddUserAsync(RoleAuthorizationPolicies.WarehouseStaffRole);
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);

        using var invalidRequest = host.CreateRequest(
            HttpMethod.Post,
            "/api/v1/suppliers",
            catalogManager.AccessToken,
            new
            {
                name = "Supplier One",
                contactName = "Contact",
                phoneNumber = "123",
                email = "not-an-email",
                address = "Address"
            });
        using var invalidResponse = await host.Client.SendAsync(invalidRequest);
        Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);

        var supplier = await host.CreateSupplierAsync(
            catalogManager.AccessToken,
            "Supplier One",
            "contact@example.com");
        using var duplicateRequest = host.CreateRequest(
            HttpMethod.Post,
            "/api/v1/suppliers",
            catalogManager.AccessToken,
            SupplierPayload("Supplier One", "duplicate@example.com"));
        using var duplicateResponse = await host.Client.SendAsync(duplicateRequest);
        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);

        using var updateRequest = host.CreateRequest(
            HttpMethod.Put,
            $"/api/v1/suppliers/{supplier.Id}",
            manager.AccessToken,
            SupplierPayload("Supplier Updated", "updated@example.com"));
        using var updateResponse = await host.Client.SendAsync(updateRequest);
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        using var warehouseReadRequest = host.CreateRequest(
            HttpMethod.Get,
            $"/api/v1/suppliers/{supplier.Id}",
            warehouse.AccessToken);
        using var warehouseReadResponse = await host.Client.SendAsync(warehouseReadRequest);
        Assert.Equal(HttpStatusCode.OK, warehouseReadResponse.StatusCode);

        using var warehouseWriteRequest = host.CreateRequest(
            HttpMethod.Patch,
            $"/api/v1/suppliers/{supplier.Id}/status",
            warehouse.AccessToken,
            new { isActive = false });
        using var warehouseWriteResponse = await host.Client.SendAsync(warehouseWriteRequest);
        Assert.Equal(HttpStatusCode.Forbidden, warehouseWriteResponse.StatusCode);

        using var cashierReadRequest = host.CreateRequest(
            HttpMethod.Get,
            "/api/v1/suppliers",
            cashier.AccessToken);
        using var cashierReadResponse = await host.Client.SendAsync(cashierReadRequest);
        Assert.Equal(HttpStatusCode.Forbidden, cashierReadResponse.StatusCode);

        using var statusRequest = host.CreateRequest(
            HttpMethod.Patch,
            $"/api/v1/suppliers/{supplier.Id}/status",
            catalogManager.AccessToken,
            new { isActive = false });
        using var statusResponse = await host.Client.SendAsync(statusRequest);
        Assert.Equal(HttpStatusCode.OK, statusResponse.StatusCode);

        using var deleteRequest = host.CreateRequest(
            HttpMethod.Delete,
            $"/api/v1/suppliers/{supplier.Id}",
            catalogManager.AccessToken);
        using var deleteResponse = await host.Client.SendAsync(deleteRequest);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, deleteResponse.StatusCode);
        Assert.Equal(1, await host.ReadAsync(db => db.Suppliers.CountAsync()));
    }

    private static object ProductPayload(
        Guid categoryId,
        string sku,
        string? barcode,
        string name,
        decimal sellingPrice,
        string unitName = "piece")
    {
        return new
        {
            sku,
            barcode,
            name,
            description = (string?)null,
            unitName,
            categoryId,
            sellingPrice
        };
    }

    private static object SupplierPayload(string name, string email)
    {
        return new
        {
            name,
            contactName = "Main contact",
            phoneNumber = "0900000000",
            email,
            address = "Sample address"
        };
    }

    [Fact]
    public async Task ProductMoveLocksCurrentAndTargetCategoriesOnceInAscendingOrder()
    {
        await using var host = await TestHost.CreateAsync();
        var catalogManager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var first = await host.CreateCategoryAsync(catalogManager.AccessToken, "Lock A");
        var second = await host.CreateCategoryAsync(catalogManager.AccessToken, "Lock B");
        var product = await host.CreateProductAsync(
            catalogManager.AccessToken, first.Id, "LOCK-001", null, "Lock product", 10m);

        host.CatalogCalls.Reset();
        using var moveRequest = host.CreateRequest(
            HttpMethod.Put,
            $"/api/v1/products/{product.Id}",
            catalogManager.AccessToken,
            ProductPayload(second.Id, "LOCK-001", null, "Lock product", 10m));
        using var moveResponse = await host.Client.SendAsync(moveRequest);
        Assert.Equal(HttpStatusCode.OK, moveResponse.StatusCode);
        host.CatalogCalls.AssertProductUpdateProtocol([first.Id, second.Id]);

        // Moving back requests the categories in the opposite order; the lock order is
        // still ascending by id.
        host.CatalogCalls.Reset();
        using var backRequest = host.CreateRequest(
            HttpMethod.Put,
            $"/api/v1/products/{product.Id}",
            catalogManager.AccessToken,
            ProductPayload(first.Id, "LOCK-001", null, "Lock product", 10m));
        using var backResponse = await host.Client.SendAsync(backRequest);
        Assert.Equal(HttpStatusCode.OK, backResponse.StatusCode);
        host.CatalogCalls.AssertProductUpdateProtocol([second.Id, first.Id]);
        Assert.Equal(
            new[] { first.Id, second.Id }.Order().ToArray(),
            host.CatalogCalls.LockedCategoryIds());
    }

    [Fact]
    public async Task ProductUpdateInTheSameCategoryLocksThatCategoryOnce()
    {
        await using var host = await TestHost.CreateAsync();
        var catalogManager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var category = await host.CreateCategoryAsync(catalogManager.AccessToken, "Same");
        var product = await host.CreateProductAsync(
            catalogManager.AccessToken, category.Id, "SAME-001", null, "Same product", 10m);

        host.CatalogCalls.Reset();
        using var request = host.CreateRequest(
            HttpMethod.Put,
            $"/api/v1/products/{product.Id}",
            catalogManager.AccessToken,
            ProductPayload(category.Id, "SAME-001", null, "Renamed product", 11m));
        using var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        host.CatalogCalls.AssertProductUpdateProtocol([category.Id]);
        Assert.Equal(new[] { category.Id }, host.CatalogCalls.LockedCategoryIds());
    }

    [Fact]
    public async Task ProductCategoryChangedAfterPreReadReturnsConflictAndChangesNothing()
    {
        await using var host = await TestHost.CreateAsync();
        var catalogManager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var original = await host.CreateCategoryAsync(catalogManager.AccessToken, "Original");
        var target = await host.CreateCategoryAsync(catalogManager.AccessToken, "Target");
        var concurrent = await host.CreateCategoryAsync(catalogManager.AccessToken, "Concurrent");
        var product = await host.CreateProductAsync(
            catalogManager.AccessToken, original.Id, "RACE-001", null, "Race product", 10m);
        var before = await host.CountStockRowsAsync();

        host.CatalogCalls.Reset();
        host.CatalogCalls.AfterFirstPreRead =
            () => host.SetProductCategoryDirectlyAsync(product.Id, concurrent.Id);
        using var request = host.CreateRequest(
            HttpMethod.Put,
            $"/api/v1/products/{product.Id}",
            catalogManager.AccessToken,
            ProductPayload(target.Id, "RACE-001", null, "Should not be saved", 99m));
        using var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Contains(
            "category changed",
            problem.RootElement.GetProperty("title").GetString(),
            StringComparison.OrdinalIgnoreCase);
        var stored = await host.ReadAsync(db => db.Products
            .SingleAsync(item => item.ProductId == product.Id));
        Assert.Equal(concurrent.Id, stored.CategoryId);
        Assert.Equal("Race product", stored.Name);
        Assert.Equal(10m, stored.SellingPrice);
        Assert.Equal(
            new[] { original.Id, target.Id }.Order().ToArray(),
            host.CatalogCalls.LockedCategoryIds());
        Assert.Equal(before, await host.CountStockRowsAsync());
    }

    [Fact]
    public async Task ProductRemovedAfterPreReadReturnsNotFoundAndWritesNothing()
    {
        await using var host = await TestHost.CreateAsync();
        var catalogManager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var category = await host.CreateCategoryAsync(catalogManager.AccessToken, "Removed");
        var product = await host.CreateProductAsync(
            catalogManager.AccessToken, category.Id, "GONE-001", null, "Gone product", 10m);

        host.CatalogCalls.Reset();
        host.CatalogCalls.AfterFirstPreRead = () => host.DeleteProductDirectlyAsync(product.Id);
        using var request = host.CreateRequest(
            HttpMethod.Put,
            $"/api/v1/products/{product.Id}",
            catalogManager.AccessToken,
            ProductPayload(category.Id, "GONE-001", null, "Gone product", 10m));
        using var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.False(await host.ReadAsync(db => db.Products.AnyAsync(
            item => item.ProductId == product.Id)));
        Assert.Equal((0, 0, 0, 0), await host.CountStockRowsAsync());
    }

    [Fact]
    public async Task ProductMoveToExpiryCategoryStillRejectsUndatedLotUnderTheNewProtocol()
    {
        await using var host = await TestHost.CreateAsync();
        var catalogManager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var source = await host.CreateCategoryAsync(catalogManager.AccessToken, "Undated source");
        var expiryTarget = await host.CreateCategoryAsync(catalogManager.AccessToken, "Dated target");
        using (var enable = await host.UpdateCategoryExpiryAsync(
                   catalogManager.AccessToken, expiryTarget.Id, "Dated target", true))
        {
            Assert.Equal(HttpStatusCode.OK, enable.StatusCode);
        }

        var product = await host.CreateProductAsync(
            catalogManager.AccessToken, source.Id, "UNDATED-001", null, "Undated product", 10m);
        await host.AddLotInventoryAsync(product.Id, expiryDate: null, quantity: 3m);
        var before = await host.CountStockRowsAsync();

        host.CatalogCalls.Reset();
        using var request = host.CreateRequest(
            HttpMethod.Put,
            $"/api/v1/products/{product.Id}",
            catalogManager.AccessToken,
            ProductPayload(expiryTarget.Id, "UNDATED-001", null, "Undated product", 10m));
        using var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        host.CatalogCalls.AssertProductUpdateProtocol([source.Id, expiryTarget.Id]);
        Assert.Equal(
            source.Id,
            await host.ReadAsync(db => db.Products
                .Where(item => item.ProductId == product.Id)
                .Select(item => item.CategoryId)
                .SingleAsync()));
        Assert.Equal(before, await host.CountStockRowsAsync());
        Assert.Null(await host.ReadAsync(db => db.InventoryLots
            .Where(lot => lot.ProductId == product.Id)
            .Select(lot => lot.ExpiryDate)
            .SingleAsync()));
    }
    private sealed record TestUser(string AccessToken);

    private sealed record TestResource(
        Guid Id,
        decimal SellingPrice = 0,
        string? UnitName = null);

    private sealed class TestHost : IAsyncDisposable
    {
        private readonly WebApplication _application;
        private readonly SqliteConnection _databaseKeeper;
        private readonly HttpClient _client;

        private TestHost(
            WebApplication application,
            SqliteConnection databaseKeeper,
            HttpClient client)
        {
            _application = application;
            _databaseKeeper = databaseKeeper;
            _client = client;
        }

        public HttpClient Client => _client;

        public CatalogCallRecorder CatalogCalls =>
            _application.Services.GetRequiredService<CatalogCallRecorder>();

        public static async Task<TestHost> CreateAsync()
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = $"catalog-{Guid.NewGuid():N}",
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
                .AddApplicationPart(typeof(CategoriesController).Assembly);
            builder.Services.AddDbContext<AppDbContext>(options =>
                options.UseSqlite(connectionString)
                    .AddInterceptors(new EmailCollationInterceptor()));
            builder.Services.AddSingleton<CatalogCallRecorder>();
            builder.Services.AddScoped<ICatalogRepository, RecordingCatalogRepository>();
            builder.Services.AddScoped<IInventoryRepository, InventoryRepository>();
            builder.Services.AddScoped<ICategoryService, CategoryService>();
            builder.Services.AddScoped<IProductService, ProductService>();
            builder.Services.AddScoped<ISupplierService, SupplierService>();
            builder.Services.AddExceptionHandler<ApiExceptionHandler>();
            builder.Services.AddProblemDetails();
            builder.Services.AddJwtTokenServices();
            builder.Services.AddJwtBearerAuthentication();

            var application = builder.Build();
            await using (var scope = application.Services.CreateAsyncScope())
            {
                var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await dbContext.Database.EnsureCreatedAsync();
                dbContext.Roles.AddRange(
                    CreateRole(RoleAuthorizationPolicies.AdminRole),
                    CreateRole(RoleAuthorizationPolicies.ManagerRole),
                    CreateRole(RoleAuthorizationPolicies.CashierRole),
                    CreateRole(RoleAuthorizationPolicies.WarehouseStaffRole));
                await dbContext.SaveChangesAsync();
            }

            application.UseExceptionHandler();
            application.UseAuthentication();
            application.UseAuthorization();
            application.MapControllers();
            await application.StartAsync();
            return new TestHost(
                application,
                databaseKeeper,
                application.GetTestClient());
        }

        public HttpRequestMessage CreateRequest(
            HttpMethod method,
            string path,
            string? accessToken,
            object? body = null)
        {
            var request = new HttpRequestMessage(method, path);
            if (accessToken is not null)
            {
                request.Headers.Authorization =
                    new AuthenticationHeaderValue("Bearer", accessToken);
            }

            if (body is not null)
            {
                request.Content = JsonContent.Create(body);
            }

            return request;
        }

        public async Task<TestUser> AddUserAsync(string roleCode)
        {
            await using var scope = _application.Services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var role = await dbContext.Roles.SingleAsync(item => item.RoleCode == roleCode);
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
                .HashPassword(user, "test-password-for-catalog");
            dbContext.Employees.Add(employee);
            dbContext.Users.Add(user);
            await dbContext.SaveChangesAsync();

            var tokenService = scope.ServiceProvider.GetRequiredService<IAccessTokenService>();
            return new TestUser(tokenService.CreateAccessToken(user).AccessToken);
        }

        public async Task<TestResource> CreateCategoryAsync(
            string accessToken,
            string name,
            string? description = null)
        {
            using var request = CreateRequest(
                HttpMethod.Post,
                "/api/v1/categories",
                accessToken,
                new { name, description });
            using var response = await Client.SendAsync(request);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return new TestResource(json.RootElement.GetProperty("categoryId").GetGuid());
        }

        public Task<HttpResponseMessage> UpdateCategoryExpiryAsync(
            string accessToken,
            Guid categoryId,
            string name,
            bool requiresExpiryDate)
        {
            var request = CreateRequest(
                HttpMethod.Put,
                $"/api/v1/categories/{categoryId}",
                accessToken,
                new
                {
                    name,
                    description = (string?)null,
                    requiresExpiryDate
                });
            return Client.SendAsync(request);
        }

        public async Task<TestResource> CreateProductAsync(
            string accessToken,
            Guid categoryId,
            string sku,
            string? barcode,
            string name,
            decimal sellingPrice,
            string unitName = "piece")
        {
            using var request = CreateRequest(
                HttpMethod.Post,
                "/api/v1/products",
                accessToken,
                ProductPayload(categoryId, sku, barcode, name, sellingPrice, unitName));
            using var response = await Client.SendAsync(request);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return new TestResource(
                json.RootElement.GetProperty("productId").GetGuid(),
                json.RootElement.GetProperty("sellingPrice").GetDecimal(),
                json.RootElement.GetProperty("unitName").GetString());
        }

        public async Task<Guid> AddLotInventoryAsync(
            Guid productId,
            DateOnly? expiryDate,
            decimal quantity)
        {
            await using var scope = _application.Services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var supplier = new Supplier
            {
                SupplierId = Guid.NewGuid(),
                Name = $"Lot supplier {Guid.NewGuid():N}",
                IsActive = true
            };
            var lot = new InventoryLot
            {
                LotId = Guid.NewGuid(),
                ProductId = productId,
                SupplierId = supplier.SupplierId,
                LotCode = $"LOT-{Guid.NewGuid():N}",
                ExpiryDate = expiryDate,
                CreatedAt = DateTime.UtcNow
            };
            dbContext.Suppliers.Add(supplier);
            dbContext.InventoryLots.Add(lot);
            dbContext.Inventory.Add(new Inventory
            {
                InventoryId = Guid.NewGuid(),
                ProductId = productId,
                LotId = lot.LotId,
                QuantityOnHand = quantity,
                UpdatedAt = DateTime.UtcNow
            });
            await dbContext.SaveChangesAsync();
            return lot.LotId;
        }

        public async Task AddUnassignedInventoryAsync(Guid productId, decimal quantity)
        {
            await using var scope = _application.Services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            dbContext.Inventory.Add(new Inventory
            {
                InventoryId = Guid.NewGuid(),
                ProductId = productId,
                LotId = null,
                QuantityOnHand = quantity,
                UpdatedAt = DateTime.UtcNow
            });
            await dbContext.SaveChangesAsync();
        }

        public async Task<TestResource> CreateSupplierAsync(
            string accessToken,
            string name,
            string email)
        {
            using var request = CreateRequest(
                HttpMethod.Post,
                "/api/v1/suppliers",
                accessToken,
                SupplierPayload(name, email));
            using var response = await Client.SendAsync(request);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return new TestResource(json.RootElement.GetProperty("supplierId").GetGuid());
        }

        public async Task SetProductCategoryDirectlyAsync(Guid productId, Guid categoryId)
        {
            await using var scope = _application.Services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.Products
                .Where(product => product.ProductId == productId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(
                    product => product.CategoryId,
                    categoryId));
        }

        public async Task DeleteProductDirectlyAsync(Guid productId)
        {
            await using var scope = _application.Services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.Products
                .Where(product => product.ProductId == productId)
                .ExecuteDeleteAsync();
        }

        public Task<(int Receivings, int Lots, int Inventory, int Movements)> CountStockRowsAsync()
        {
            return ReadAsync(async db => (
                await db.Receivings.CountAsync(),
                await db.InventoryLots.CountAsync(),
                await db.Inventory.CountAsync(),
                await db.StockMovements.CountAsync()));
        }
        public async Task<T> ReadAsync<T>(Func<AppDbContext, Task<T>> query)
        {
            await using var scope = _application.Services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            return await query(dbContext);
        }

        public async ValueTask DisposeAsync()
        {
            _client.Dispose();
            await _application.StopAsync();
            await _application.DisposeAsync();
            await _databaseKeeper.DisposeAsync();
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
