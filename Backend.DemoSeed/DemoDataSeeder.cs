using Backend.Data;
using Backend.DTOs.Catalog;
using Backend.DTOs.Purchases;
using Backend.DTOs.Receivings;
using Backend.DTOs.Sales;
using Backend.Models;
using Backend.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.DemoSeed;

public enum DemoSeedStatus
{
    Seeded,
    RefusedDatabaseName,
    RefusedState
}

public sealed record DemoSeedSummary(
    DateOnly Today,
    int SalesOrders,
    int CashOrders,
    int QrOrders,
    decimal Revenue,
    IReadOnlyDictionary<string, int> OrdersBySeller);

public sealed record DemoSeedResult(DemoSeedStatus Status, string Message, DemoSeedSummary? Summary = null);

/// <summary>A step of the demo timeline was rejected by a Backend service.</summary>
public sealed class DemoSeedException(string message) : Exception(message);

/// <summary>
/// Creates the demo data of docs/demo/DEMO_DATA.md. Accounts are inserted directly (like
/// Backend.Seed); everything else goes through the real Backend services, one DI scope per
/// step (like one HTTP request), with <see cref="DemoClock"/> set to the step's time.
/// </summary>
public sealed class DemoDataSeeder(
    IServiceScopeFactory scopeFactory,
    DemoClock clock,
    IPasswordHasher<User> passwordHasher)
{
    private static readonly (int Lines, double Weight)[] LineCountWeights =
        [(1, 0.30), (2, 0.30), (3, 0.20), (4, 0.12), (5, 0.08)];

    public async Task<DemoSeedResult> SeedAsync(
        string databaseName,
        DateOnly today,
        Action<string>? log = null,
        CancellationToken cancellationToken = default)
    {
        log ??= _ => { };
        if (!DemoSeedGuard.IsDemoDatabaseName(databaseName))
        {
            return new DemoSeedResult(
                DemoSeedStatus.RefusedDatabaseName,
                $"Database '{databaseName}' is not a demo database (name must start with '{DemoSeedGuard.DatabaseNamePrefix}'). Nothing was written.");
        }

        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var problem = await DemoSeedGuard.FindStateProblemAsync(db, cancellationToken);
            if (problem is not null)
            {
                return new DemoSeedResult(DemoSeedStatus.RefusedState, problem + " Nothing was written.");
            }
        }

        var run = new SeedRun(new DemoTimeline(today));
        log($"Demo day D = {today:yyyy-MM-dd} (Asia/Ho_Chi_Minh).");

        clock.Set(run.Timeline.At(-40, 8, 0));
        await CreateAccountsAsync(run, cancellationToken);
        log("Accounts: 5 users, 6 employees.");
        await CreateCatalogAsync(run, cancellationToken);
        log("Catalog: 6 categories, 5 suppliers, 30 products.");

        var steps = BuildTimeline(run);
        log($"Timeline: {steps.Count} steps from D-37 to D-1.");
        foreach (var step in steps.OrderBy(item => item.At).ThenBy(item => item.Sequence))
        {
            clock.Set(step.At);
            await step.Run(cancellationToken);
        }

        var summary = await SummarizeAsync(run, cancellationToken);
        log($"Sales: {summary.SalesOrders} orders ({summary.CashOrders} CASH, {summary.QrOrders} QR), revenue {summary.Revenue:N0} VND.");
        return new DemoSeedResult(DemoSeedStatus.Seeded, "Demo data created.", summary);
    }

    // ---------------------------------------------------------------- accounts and catalog

    private async Task CreateAccountsAsync(SeedRun run, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var roles = await db.Roles.AsNoTracking().ToDictionaryAsync(role => role.RoleCode, cancellationToken);

        foreach (var account in DemoCatalog.Accounts)
        {
            var employee = new Employee
            {
                EmployeeId = Guid.NewGuid(),
                FullName = account.FullName,
                PhoneNumber = account.PhoneNumber,
                IsActive = true
            };
            var user = new User
            {
                UserId = Guid.NewGuid(),
                EmployeeId = employee.EmployeeId,
                RoleId = roles[account.RoleCode].RoleId,
                Email = account.Email,
                IsActive = true
            };
            user.PasswordHash = passwordHasher.HashPassword(user, DemoCatalog.DemoPassword);
            db.Employees.Add(employee);
            db.Users.Add(user);
            run.Users[account.Email] = user.UserId;
        }

        db.Employees.Add(new Employee
        {
            EmployeeId = Guid.NewGuid(),
            FullName = DemoCatalog.EmployeeWithoutAccount.FullName,
            PhoneNumber = DemoCatalog.EmployeeWithoutAccount.PhoneNumber,
            IsActive = true
        });

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task CreateCatalogAsync(SeedRun run, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var categories = scope.ServiceProvider.GetRequiredService<ICategoryService>();
        var suppliers = scope.ServiceProvider.GetRequiredService<ISupplierService>();
        var products = scope.ServiceProvider.GetRequiredService<IProductService>();

        foreach (var category in DemoCatalog.Categories)
        {
            var created = Require(
                await categories.CreateAsync(
                    new CategoryCreateRequest { Name = category.Name, Description = category.Description },
                    cancellationToken),
                $"create category '{category.Name}'");
            if (category.RequiresExpiryDate)
            {
                Require(
                    await categories.UpdateAsync(
                        created.CategoryId,
                        new CategoryUpdateRequest
                        {
                            Name = category.Name,
                            Description = category.Description,
                            RequiresExpiryDate = true
                        },
                        cancellationToken),
                    $"require expiry dates for category '{category.Name}'");
            }

            run.Categories[category.No] = created.CategoryId;
        }

        foreach (var supplier in DemoCatalog.Suppliers)
        {
            var created = Require(
                await suppliers.CreateAsync(
                    new SupplierCreateRequest
                    {
                        Name = supplier.Name,
                        ContactName = supplier.ContactName,
                        PhoneNumber = supplier.PhoneNumber,
                        Email = supplier.Email,
                        Address = supplier.Address
                    },
                    cancellationToken),
                $"create supplier '{supplier.Name}'");
            run.Suppliers[supplier.No] = created.SupplierId;
        }

        foreach (var product in DemoCatalog.Products)
        {
            var created = Require(
                await products.CreateAsync(
                    new ProductCreateRequest
                    {
                        Sku = product.Sku,
                        Barcode = product.Barcode,
                        Name = product.Name,
                        Description = product.Description,
                        UnitName = product.UnitName,
                        CategoryId = run.Categories[product.CategoryNo],
                        SellingPrice = product.SellingPrice
                    },
                    cancellationToken),
                $"create product {product.Sku}");
            run.Products[product.No] = created.ProductId;
            run.ProductNoById[created.ProductId] = product.No;

            if (!product.IsActive)
            {
                Require(
                    await products.SetActiveAsync(created.ProductId, false, cancellationToken),
                    $"discontinue product {product.Sku}");
            }
        }
    }

    // ---------------------------------------------------------------- timeline

    private sealed record TimelineStep(DateTimeOffset At, int Sequence, Func<CancellationToken, Task> Run);

    private sealed record SalePlan(int Day, bool FirstOfDay, string SellerEmail, string PaymentMethod, int LineCount);

    private List<TimelineStep> BuildTimeline(SeedRun run)
    {
        var steps = new List<TimelineStep>();
        var sequence = 0;
        var timeline = run.Timeline;
        var expiryRandom = new Random(DemoCatalog.RandomSeed + 2);

        foreach (var purchase in DemoCatalog.Purchases.OrderBy(item => item.No))
        {
            // Expiry dates are fixed when the plan is built, in purchase/line order (deterministic).
            foreach (var line in purchase.Lines)
            {
                run.Expiry[(purchase.No, line.ProductNo)] = PlanExpiry(purchase.No, line.ProductNo, timeline, expiryRandom);
            }

            var current = purchase;
            steps.Add(new TimelineStep(
                timeline.At(purchase.CreatedDay, purchase.CreatedHour, purchase.CreatedMinute),
                sequence++,
                ct => CreatePurchaseAsync(run, current, ct)));

            var eventAt = timeline.At(purchase.EventDay, purchase.EventHour, purchase.EventMinute);
            switch (purchase.Outcome)
            {
                case PurchaseOutcome.Received:
                    steps.Add(new TimelineStep(eventAt.AddMinutes(-20), sequence++, ct => CreateReceivingAsync(run, current, ct)));
                    steps.Add(new TimelineStep(eventAt, sequence++, ct => ConfirmReceivingAsync(run, current, ct)));
                    break;
                case PurchaseOutcome.DraftReceiving:
                    steps.Add(new TimelineStep(eventAt, sequence++, ct => CreateReceivingAsync(run, current, ct)));
                    break;
                case PurchaseOutcome.Cancelled:
                    steps.Add(new TimelineStep(eventAt, sequence++, ct => CancelPurchaseAsync(run, current, ct)));
                    break;
                case PurchaseOutcome.Draft:
                    break;
            }
        }

        var planRandom = new Random(DemoCatalog.RandomSeed);
        var cartRandom = new Random(DemoCatalog.RandomSeed + 1);
        foreach (var (at, plan) in PlanSales(timeline, planRandom))
        {
            var currentPlan = plan;
            steps.Add(new TimelineStep(at, sequence++, ct => CheckoutAsync(run, currentPlan, cartRandom, ct)));
        }

        return steps;
    }

    private static DateOnly? PlanExpiry(int purchaseNo, int productNo, DemoTimeline timeline, Random random)
    {
        var product = DemoCatalog.Product(productNo);
        var requiresExpiry = DemoCatalog.Categories[product.CategoryNo - 1].RequiresExpiryDate;
        var defaultOffset = 60 + random.Next(0, 306);
        if (!requiresExpiry)
        {
            return null;
        }

        return DemoCatalog.FixedExpiryOffsets.TryGetValue((purchaseNo, productNo), out var fixedOffset)
            ? timeline.Day(fixedOffset)
            : timeline.Day(defaultOffset);
    }

    /// <summary>Exactly <see cref="DemoCatalog.SalesOrderCount"/> orders; weekend days get 1.5 times the weekday share.</summary>
    private static IEnumerable<(DateTimeOffset At, SalePlan Plan)> PlanSales(DemoTimeline timeline, Random random)
    {
        var days = Enumerable.Range(DemoCatalog.SalesFirstDay, DemoCatalog.SalesLastDay - DemoCatalog.SalesFirstDay + 1).ToArray();
        var weights = days
            .Select(day => timeline.Day(day).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? 1.5 : 1.0)
            .ToArray();
        var totalWeight = weights.Sum();
        var exact = weights.Select(weight => weight / totalWeight * DemoCatalog.SalesOrderCount).ToArray();
        var counts = exact.Select(value => (int)Math.Floor(value)).ToArray();
        var remaining = DemoCatalog.SalesOrderCount - counts.Sum();
        foreach (var index in Enumerable.Range(0, days.Length)
                     .OrderByDescending(index => exact[index] - counts[index])
                     .ThenBy(index => index)
                     .Take(remaining))
        {
            counts[index]++;
        }

        for (var index = 0; index < days.Length; index++)
        {
            // Distinct minutes between 07:00 and 20:59; seconds 1-59 so no order coincides
            // with a purchasing step (those are on whole minutes).
            var minutes = Enumerable.Range(0, 14 * 60)
                .OrderBy(_ => random.Next())
                .Take(counts[index])
                .Order()
                .ToArray();
            for (var order = 0; order < minutes.Length; order++)
            {
                var seller = random.NextDouble() switch
                {
                    < 0.45 => DemoCatalog.Cashier1Email,
                    < 0.80 => DemoCatalog.Cashier2Email,
                    _ => DemoCatalog.ManagerEmail
                };
                var payment = random.NextDouble() < 0.6 ? PaymentMethods.Cash : PaymentMethods.Qr;
                var lineCount = PickLineCount(random);
                var second = random.Next(1, 60);
                var at = timeline.At(days[index], 7 + minutes[order] / 60, minutes[order] % 60, second);
                yield return (at, new SalePlan(days[index], order == 0, seller, payment, lineCount));
            }
        }
    }

    private static int PickLineCount(Random random)
    {
        var roll = random.NextDouble();
        foreach (var (lines, weight) in LineCountWeights)
        {
            if (roll < weight)
            {
                return lines;
            }

            roll -= weight;
        }

        return LineCountWeights[^1].Lines;
    }

    // ---------------------------------------------------------------- purchasing steps

    private async Task CreatePurchaseAsync(SeedRun run, DemoPurchase purchase, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IPurchasingService>();
        var created = Require(
            await service.CreatePurchaseAsync(
                new CreatePurchaseRequest
                {
                    SupplierId = run.Suppliers[purchase.SupplierNo],
                    Lines = purchase.Lines
                        .Select(line => new PurchaseLineRequest
                        {
                            ProductId = run.Products[line.ProductNo],
                            OrderedQuantity = line.OrderedQuantity,
                            UnitCost = DemoCatalog.Product(line.ProductNo).UnitCost
                        })
                        .ToArray()
                },
                run.Users[DemoCatalog.WarehouseEmail],
                cancellationToken),
            $"create purchase PO-{purchase.No}");
        run.Purchases[purchase.No] = created.PurchaseId;
        foreach (var line in created.Lines)
        {
            run.PurchaseLines[(purchase.No, run.ProductNoById[line.ProductId])] = line.PurchaseLineId;
        }
    }

    private async Task CreateReceivingAsync(SeedRun run, DemoPurchase purchase, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IReceivingService>();
        var created = Require(
            await service.CreateReceivingAsync(
                run.Purchases[purchase.No],
                new CreateReceivingRequest
                {
                    Lines = purchase.Lines
                        .Select(line => new ReceivingLineRequest
                        {
                            PurchaseLineId = run.PurchaseLines[(purchase.No, line.ProductNo)],
                            ActualReceivedQuantity = line.ReceivedQuantity ?? line.OrderedQuantity,
                            LotCode = DemoCatalog.LotCode(purchase.No, line.ProductNo),
                            ExpiryDate = run.Expiry[(purchase.No, line.ProductNo)]
                        })
                        .ToArray()
                },
                run.Users[DemoCatalog.WarehouseEmail],
                cancellationToken),
            $"create receiving for PO-{purchase.No}");
        run.Receivings[purchase.No] = created.ReceivingId;

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var supplierId = run.Suppliers[purchase.SupplierNo];
        foreach (var line in purchase.Lines)
        {
            var productId = run.Products[line.ProductNo];
            var lotCode = DemoCatalog.LotCode(purchase.No, line.ProductNo);
            var lot = await db.InventoryLots.AsNoTracking().SingleAsync(
                item => item.ProductId == productId && item.SupplierId == supplierId && item.LotCode == lotCode,
                cancellationToken);
            run.Lots[(purchase.No, line.ProductNo)] = lot.LotId;
        }
    }

    private async Task ConfirmReceivingAsync(SeedRun run, DemoPurchase purchase, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IReceivingService>();
        Require(
            await service.ConfirmReceivingAsync(
                run.Receivings[purchase.No],
                run.Users[DemoCatalog.ManagerEmail],
                cancellationToken),
            $"confirm receiving for PO-{purchase.No}");
    }

    private async Task CancelPurchaseAsync(SeedRun run, DemoPurchase purchase, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var purchasing = scope.ServiceProvider.GetRequiredService<IPurchasingService>();
        Require(
            await purchasing.UpdatePurchaseStatusAsync(run.Purchases[purchase.No], PurchaseStatuses.Cancelled, cancellationToken),
            $"cancel purchase PO-{purchase.No}");

        var supplier = DemoCatalog.Suppliers[purchase.SupplierNo - 1];
        if (!supplier.IsActive)
        {
            var suppliers = scope.ServiceProvider.GetRequiredService<ISupplierService>();
            Require(
                await suppliers.SetActiveAsync(run.Suppliers[supplier.No], false, cancellationToken),
                $"deactivate supplier '{supplier.Name}'");
        }
    }

    // ---------------------------------------------------------------- sales step

    private sealed record LotStock(Guid LotId, Guid ProductId, DateOnly? ExpiryDate, DateTime CreatedAt, decimal Quantity);

    private async Task CheckoutAsync(SeedRun run, SalePlan plan, Random random, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var storeDate = DemoTimeline.CurrentStoreDate(clock);
        var stock = await LoadStockAsync(db, cancellationToken);
        var requiresExpiry = DemoCatalog.Products.ToDictionary(
            product => product.No,
            product => DemoCatalog.Categories[product.CategoryNo - 1].RequiresExpiryDate);

        decimal MaxSellable(int productNo)
        {
            var productId = run.Products[productNo];
            var lots = FefoAllocator.GetSellableLotsInOrder(
                stock.Where(lot => lot.ProductId == productId)
                    .Select(lot => new FefoLotStock(lot.LotId, lot.ExpiryDate, lot.CreatedAt, lot.Quantity)),
                storeDate,
                requiresExpiry[productNo]);
            var total = 0m;
            foreach (var lot in lots)
            {
                var reserve = DemoCatalog.ReserveRules.FirstOrDefault(rule =>
                    rule.ProductNo == productNo
                    && plan.Day <= rule.UntilDay
                    && run.Lots.TryGetValue((rule.PurchaseNo, rule.ProductNo), out var reservedLotId)
                    && reservedLotId == lot.LotId);
                if (reserve is not null)
                {
                    // FEFO would take this lot next; never take it below its reserve.
                    return total + Math.Max(0m, lot.QuantityOnHand - reserve.Minimum);
                }

                total += lot.QuantityOnHand;
            }

            return total;
        }

        var cart = new Dictionary<int, decimal>();

        // Drain rules: the first order of the day sells the lot down towards its target.
        if (plan.FirstOfDay)
        {
            foreach (var rule in DemoCatalog.DrainRules.Where(rule => plan.Day >= rule.FromDay && plan.Day <= rule.ByDay))
            {
                if (!run.Lots.TryGetValue((rule.PurchaseNo, rule.ProductNo), out var lotId))
                {
                    continue;
                }

                var onHand = stock.Where(lot => lot.LotId == lotId).Sum(lot => lot.Quantity);
                var excess = onHand - rule.Target;
                if (excess <= 0m)
                {
                    continue;
                }

                var daysLeft = rule.ByDay - plan.Day + 1;
                var quantity = Math.Min(Math.Ceiling(excess / daysLeft), Math.Floor(MaxSellable(rule.ProductNo)));
                if (quantity >= 1m)
                {
                    cart[rule.ProductNo] = quantity;
                }
            }
        }

        // Random lines, weighted by demand group, only products with sellable stock.
        var randomLines = Math.Max(plan.LineCount - cart.Count, cart.Count == 0 ? 1 : 0);
        var candidates = DemoCatalog.Products
            .Where(product => product.IsActive && !cart.ContainsKey(product.No))
            .Select(product => (Product: product, Max: MaxSellable(product.No)))
            .Where(item => item.Max >= MinimumQuantity(item.Product.Group))
            .ToList();
        for (var line = 0; line < randomLines && candidates.Count > 0; line++)
        {
            var totalWeight = candidates.Sum(item => GroupWeight(item.Product.Group));
            var roll = random.Next(totalWeight);
            var index = 0;
            while (roll >= GroupWeight(candidates[index].Product.Group))
            {
                roll -= GroupWeight(candidates[index].Product.Group);
                index++;
            }

            var (product, max) = candidates[index];
            candidates.RemoveAt(index);
            var quantity = Math.Min(RandomQuantity(product.Group, random), FloorToStep(max, product.Group));
            if (quantity >= MinimumQuantity(product.Group))
            {
                cart[product.No] = quantity;
            }
        }

        if (cart.Count == 0)
        {
            throw new DemoSeedException($"No sellable stock for the order planned on D{plan.Day}.");
        }

        var sales = scope.ServiceProvider.GetRequiredService<ISalesService>();
        var result = await sales.CheckoutAsync(
            new CheckoutRequest
            {
                PaymentMethod = plan.PaymentMethod,
                Lines = cart
                    .Select(item => new CheckoutLineRequest { ProductId = run.Products[item.Key], Quantity = item.Value })
                    .ToArray()
            },
            run.Users[plan.SellerEmail],
            cancellationToken);
        if (result.Error != SalesError.None)
        {
            var product = result.ProductId is Guid id && run.ProductNoById.TryGetValue(id, out var no)
                ? DemoCatalog.Product(no).Sku
                : "-";
            throw new DemoSeedException($"Checkout on D{plan.Day} was rejected: {result.Error} (product {product}).");
        }
    }

    private static async Task<List<LotStock>> LoadStockAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        // Small tables: filter in memory (SQLite has no native decimal comparison).
        var inventories = await db.Inventory.AsNoTracking()
            .Where(item => item.LotId != null)
            .Select(item => new { item.LotId, item.ProductId, item.QuantityOnHand })
            .ToListAsync(cancellationToken);
        var lots = await db.InventoryLots.AsNoTracking()
            .Select(lot => new { lot.LotId, lot.ExpiryDate, lot.CreatedAt })
            .ToDictionaryAsync(lot => lot.LotId, cancellationToken);
        return inventories
            .Where(item => item.QuantityOnHand > 0m)
            .Select(item => new LotStock(
                item.LotId!.Value,
                item.ProductId,
                lots[item.LotId.Value].ExpiryDate,
                lots[item.LotId.Value].CreatedAt,
                item.QuantityOnHand))
            .ToList();
    }

    private static int GroupWeight(DemandGroup group) => group switch
    {
        DemandGroup.A => 6,
        DemandGroup.B => 3,
        DemandGroup.C => 1,
        DemandGroup.K => 2,
        _ => 0
    };

    private static decimal MinimumQuantity(DemandGroup group) => group == DemandGroup.K ? 0.5m : 1m;

    private static decimal FloorToStep(decimal value, DemandGroup group) =>
        group == DemandGroup.K ? Math.Floor(value * 2m) / 2m : Math.Floor(value);

    private static decimal RandomQuantity(DemandGroup group, Random random) => group switch
    {
        DemandGroup.A => random.Next(1, 7),
        DemandGroup.B => random.Next(1, 5),
        DemandGroup.C => random.Next(1, 3),
        DemandGroup.K => random.Next(1, 11) * 0.5m,
        _ => 0m
    };

    // ---------------------------------------------------------------- summary and helpers

    private async Task<DemoSeedSummary> SummarizeAsync(SeedRun run, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var orders = await db.SalesOrders.AsNoTracking()
            .Select(order => new { order.EmployeeId, order.TotalAmount, Method = order.Payment!.PaymentMethod })
            .ToListAsync(cancellationToken);
        var emailByEmployee = await db.Users.AsNoTracking()
            .ToDictionaryAsync(user => user.EmployeeId, user => user.Email, cancellationToken);
        return new DemoSeedSummary(
            run.Timeline.Today,
            orders.Count,
            orders.Count(order => order.Method == PaymentMethods.Cash),
            orders.Count(order => order.Method == PaymentMethods.Qr),
            orders.Sum(order => order.TotalAmount),
            orders.GroupBy(order => emailByEmployee[order.EmployeeId])
                .OrderBy(group => group.Key, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.Count()));
    }

    private static T Require<T>(CatalogResult<T> result, string step) =>
        result.Error == CatalogError.None && result.Value is not null
            ? result.Value
            : throw new DemoSeedException($"Could not {step}: {result.Error}.");

    private static T Require<T>(PurchasingResult<T> result, string step) =>
        result.Error == PurchasingError.None && result.Value is not null
            ? result.Value
            : throw new DemoSeedException($"Could not {step}: {result.Error}.");

    /// <summary>Ids created during one run, keyed by the demo numbers of DemoCatalog.</summary>
    private sealed class SeedRun(DemoTimeline timeline)
    {
        public DemoTimeline Timeline { get; } = timeline;
        public Dictionary<string, Guid> Users { get; } = new(StringComparer.Ordinal);
        public Dictionary<int, Guid> Categories { get; } = [];
        public Dictionary<int, Guid> Suppliers { get; } = [];
        public Dictionary<int, Guid> Products { get; } = [];
        public Dictionary<Guid, int> ProductNoById { get; } = [];
        public Dictionary<int, Guid> Purchases { get; } = [];
        public Dictionary<(int PurchaseNo, int ProductNo), Guid> PurchaseLines { get; } = [];
        public Dictionary<int, Guid> Receivings { get; } = [];
        public Dictionary<(int PurchaseNo, int ProductNo), Guid> Lots { get; } = [];
        public Dictionary<(int PurchaseNo, int ProductNo), DateOnly?> Expiry { get; } = [];
    }
}
