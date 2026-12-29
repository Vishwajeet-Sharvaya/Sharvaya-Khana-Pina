using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using SharvayaPetPooja.Common;
using SharvayaPetPooja.Helpers;
using SharvayaPetPooja.Models;
using SharvayaPetPooja.Models.DTOs;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Services.Implementations
{
    public class InventoryService : IInventoryService
    {
        private readonly DatabaseHelper _db;
        private static int _schemaEnsured;
        private static readonly SemaphoreSlim _schemaLock = new(1, 1);

        public InventoryService(DatabaseHelper db)
        {
            _db = db;
        }

        public async Task EnsureSchemaAsync()
        {
            if (_schemaEnsured == 1) return;

            await _schemaLock.WaitAsync();
            try
            {
                if (_schemaEnsured == 1) return;

                using var conn = _db.GetConnection();
                await conn.OpenAsync();

                const string renameMastersSql = @"
                    IF OBJECT_ID('dbo.MST_Outlet', 'U') IS NULL AND OBJECT_ID('dbo.Outlets', 'U') IS NOT NULL
                        EXEC sp_rename 'dbo.Outlets', 'MST_Outlet';
                    IF OBJECT_ID('dbo.MST_Role', 'U') IS NULL AND OBJECT_ID('dbo.Roles', 'U') IS NOT NULL
                        EXEC sp_rename 'dbo.Roles', 'MST_Role';
                    IF OBJECT_ID('dbo.MST_User', 'U') IS NULL AND OBJECT_ID('dbo.Users', 'U') IS NOT NULL
                        EXEC sp_rename 'dbo.Users', 'MST_User';
                    IF OBJECT_ID('dbo.MST_FloorArea', 'U') IS NULL AND OBJECT_ID('dbo.FloorAreas', 'U') IS NOT NULL
                        EXEC sp_rename 'dbo.FloorAreas', 'MST_FloorArea';
                    IF OBJECT_ID('dbo.MST_Table', 'U') IS NULL AND OBJECT_ID('dbo.RestaurantTables', 'U') IS NOT NULL
                        EXEC sp_rename 'dbo.RestaurantTables', 'MST_Table';
                    IF OBJECT_ID('dbo.MST_Category', 'U') IS NULL AND OBJECT_ID('dbo.Categories', 'U') IS NOT NULL
                        EXEC sp_rename 'dbo.Categories', 'MST_Category';
                    IF OBJECT_ID('dbo.MST_MenuItem', 'U') IS NULL AND OBJECT_ID('dbo.MenuItems', 'U') IS NOT NULL
                        EXEC sp_rename 'dbo.MenuItems', 'MST_MenuItem';
                    IF OBJECT_ID('dbo.MST_Product', 'U') IS NULL AND OBJECT_ID('dbo.RawMaterials', 'U') IS NOT NULL
                        EXEC sp_rename 'dbo.RawMaterials', 'MST_Product';
                    IF OBJECT_ID('dbo.MST_RecipeItem', 'U') IS NULL AND OBJECT_ID('dbo.RecipeItems', 'U') IS NOT NULL
                        EXEC sp_rename 'dbo.RecipeItems', 'MST_RecipeItem';
                    IF OBJECT_ID('dbo.MST_Supplier', 'U') IS NULL AND OBJECT_ID('dbo.Suppliers', 'U') IS NOT NULL
                        EXEC sp_rename 'dbo.Suppliers', 'MST_Supplier';
                    IF OBJECT_ID('dbo.MST_Customer', 'U') IS NULL AND OBJECT_ID('dbo.Customers', 'U') IS NOT NULL
                        EXEC sp_rename 'dbo.Customers', 'MST_Customer';
                    IF OBJECT_ID('dbo.MST_Employee', 'U') IS NULL AND OBJECT_ID('dbo.Employees', 'U') IS NOT NULL
                        EXEC sp_rename 'dbo.Employees', 'MST_Employee';
                    IF OBJECT_ID('dbo.MST_IntegrationSetting', 'U') IS NULL AND OBJECT_ID('dbo.IntegrationSettings', 'U') IS NOT NULL
                        EXEC sp_rename 'dbo.IntegrationSettings', 'MST_IntegrationSetting';";

                using (var cmdRename = new SqlCommand(renameMastersSql, conn))
                {
                    await cmdRename.ExecuteNonQueryAsync();
                }

                const string migrationSql = @"
                    IF COL_LENGTH('MST_Product', 'ProductCode') IS NULL
                        ALTER TABLE MST_Product ADD ProductCode NVARCHAR(40) NULL;
                    IF COL_LENGTH('MST_Product', 'Category') IS NULL
                        ALTER TABLE MST_Product ADD Category NVARCHAR(60) NULL;
                    IF COL_LENGTH('MST_Product', 'HsnCode') IS NULL
                        ALTER TABLE MST_Product ADD HsnCode NVARCHAR(30) NULL;
                    IF COL_LENGTH('MST_Product', 'IsActive') IS NULL
                        ALTER TABLE MST_Product ADD IsActive BIT NOT NULL CONSTRAINT DF_MST_Product_IsActive DEFAULT 1;

                    IF OBJECT_ID('StockPostings', 'U') IS NULL
                    BEGIN
                        CREATE TABLE StockPostings (
                            PostingId INT IDENTITY(1,1) PRIMARY KEY,
                            OutletId INT NOT NULL,
                            VoucherNumber NVARCHAR(50) NOT NULL,
                            PostingType NVARCHAR(30) NOT NULL,
                            PostingDate DATETIME NOT NULL DEFAULT GETDATE(),
                            TotalItems INT NOT NULL DEFAULT 0,
                            TotalValue DECIMAL(12,2) NOT NULL DEFAULT 0,
                            Remarks NVARCHAR(300) NULL,
                            PostedBy NVARCHAR(100) NULL,
                            CreatedAt DATETIME NOT NULL DEFAULT GETDATE()
                        );
                    END";

                using (var cmd = new SqlCommand(migrationSql, conn))
                {
                    await cmd.ExecuteNonQueryAsync();
                }

                // Backfill in a second batch after columns are committed so SQL compilation succeeds cleanly
                const string backfillSql = @"
                    UPDATE MST_Product
                    SET ProductCode = 'PRD-' + RIGHT('0000' + CAST(MaterialId AS VARCHAR(10)), 4)
                    WHERE ProductCode IS NULL OR LTRIM(RTRIM(ProductCode)) = '';

                    UPDATE MST_Product
                    SET Category = 'Kitchen Pantry'
                    WHERE Category IS NULL OR LTRIM(RTRIM(Category)) = '';";

                using (var cmdBackfill = new SqlCommand(backfillSql, conn))
                {
                    await cmdBackfill.ExecuteNonQueryAsync();
                }

                Interlocked.Exchange(ref _schemaEnsured, 1);
            }
            finally
            {
                _schemaLock.Release();
            }
        }

        public async Task<ServiceResponse<ProductMasterViewModel>> GetProductMasterAsync(int outletId, string? search, string? category, bool showInactive = false)
        {
            try
            {
                await EnsureSchemaAsync();

                using var conn = _db.GetConnection();
                await conn.OpenAsync();

                var allItems = await FetchMaterialsAsync(conn, outletId, includeInactive: true);
                var categories = allItems
                    .Select(x => x.Category)
                    .Where(c => !string.IsNullOrWhiteSpace(c))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(c => c)
                    .ToList();

                var filtered = allItems.AsEnumerable();
                if (!showInactive)
                    filtered = filtered.Where(x => x.IsActive);

                if (!string.IsNullOrWhiteSpace(category))
                    filtered = filtered.Where(x => string.Equals(x.Category, category.Trim(), StringComparison.OrdinalIgnoreCase));

                if (!string.IsNullOrWhiteSpace(search))
                {
                    var s = search.Trim().ToLowerInvariant();
                    filtered = filtered.Where(x =>
                        x.Name.ToLowerInvariant().Contains(s) ||
                        (x.ProductCode?.ToLowerInvariant().Contains(s) ?? false) ||
                        (x.Category?.ToLowerInvariant().Contains(s) ?? false) ||
                        (x.HsnCode?.ToLowerInvariant().Contains(s) ?? false) ||
                        x.Unit.ToLowerInvariant().Contains(s));
                }

                int nextId = (allItems.Any() ? allItems.Max(x => x.MaterialId) : 0) + 1;
                var activeOnly = allItems.Where(x => x.IsActive).ToList();

                // Load MenuItems & existing RecipeItems links so Product Master shows which dish deducts stock
                var menuOptions = new List<MenuItemOptionDto>();
                using (var mCmd = new SqlCommand(
                    @"SELECT m.ItemId, m.Name
                      FROM MST_MenuItem m INNER JOIN MST_Category c ON m.CategoryId = c.CategoryId
                      WHERE c.OutletId = @OId AND m.IsAvailable = 1
                      ORDER BY m.Name", conn))
                {
                    mCmd.Parameters.AddWithValue("@OId", outletId);
                    using var mr = await mCmd.ExecuteReaderAsync();
                    while (await mr.ReadAsync())
                    {
                        menuOptions.Add(new MenuItemOptionDto
                        {
                            ItemId = Convert.ToInt32(mr["ItemId"]),
                            Name = mr["Name"]?.ToString() ?? ""
                        });
                    }
                }

                var recipeLinks = new Dictionary<int, List<ProductRecipeLinkDto>>();
                using (var rCmd = new SqlCommand(
                    @"SELECT r.MaterialId, r.ItemId, m.Name AS MenuItemName, r.QuantityUsed
                      FROM MST_RecipeItem r
                      INNER JOIN MST_MenuItem m ON r.ItemId = m.ItemId
                      INNER JOIN MST_Product rm ON r.MaterialId = rm.MaterialId
                      WHERE rm.OutletId = @OId", conn))
                {
                    rCmd.Parameters.AddWithValue("@OId", outletId);
                    using var rr = await rCmd.ExecuteReaderAsync();
                    while (await rr.ReadAsync())
                    {
                        int matId = Convert.ToInt32(rr["MaterialId"]);
                        if (!recipeLinks.ContainsKey(matId)) recipeLinks[matId] = new List<ProductRecipeLinkDto>();
                        recipeLinks[matId].Add(new ProductRecipeLinkDto
                        {
                            MenuItemId = Convert.ToInt32(rr["ItemId"]),
                            MenuItemName = rr["MenuItemName"]?.ToString() ?? "",
                            QuantityUsed = Convert.ToDecimal(rr["QuantityUsed"])
                        });
                    }
                }

                var vm = new ProductMasterViewModel
                {
                    Products = filtered.OrderBy(x => x.IsActive ? 0 : 1).ThenByDescending(x => x.MaterialId).ToList(),
                    Categories = categories,
                    MenuItems = menuOptions,
                    RecipeLinks = recipeLinks,
                    Search = search,
                    SelectedCategory = category,
                    ShowInactive = showInactive,
                    TotalProducts = allItems.Count,
                    ActiveProducts = activeOnly.Count,
                    LowStockCount = activeOnly.Count(x => x.IsLowStock),
                    TotalValuation = activeOnly.Sum(x => x.StockValue),
                    NextProductCode = $"PRD-{nextId:D4}"
                };

                return ServiceResponse<ProductMasterViewModel>.Ok(vm);
            }
            catch (Exception ex)
            {
                return ServiceResponse<ProductMasterViewModel>.Fail($"Failed to load Product Master: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<int>> SaveProductAsync(int outletId, ProductMasterSaveDto dto, string userName)
        {
            if (dto == null || string.IsNullOrWhiteSpace(dto.Name))
                return ServiceResponse<int>.Fail("Product name is required.");

            await EnsureSchemaAsync();

            using var conn = _db.GetConnection();
            await conn.OpenAsync();
            using var tx = conn.BeginTransaction();

            try
            {
                string cleanName = dto.Name.Trim();
                string cleanCategory = string.IsNullOrWhiteSpace(dto.Category) ? "Kitchen Pantry" : dto.Category.Trim();
                string cleanUnit = string.IsNullOrWhiteSpace(dto.Unit) ? "kg" : dto.Unit.Trim();
                string? cleanCode = string.IsNullOrWhiteSpace(dto.ProductCode) ? null : dto.ProductCode.Trim().ToUpperInvariant();
                string? cleanHsn = string.IsNullOrWhiteSpace(dto.HsnCode) ? null : dto.HsnCode.Trim();
                string actor = string.IsNullOrWhiteSpace(userName) ? "System" : userName;

                if (dto.MaterialId == 0)
                {
                    // Duplicate name check within outlet
                    using (var dupCmd = new SqlCommand("SELECT COUNT(*) FROM MST_Product WHERE OutletId = @OId AND LOWER(Name) = LOWER(@N)", conn, tx))
                    {
                        dupCmd.Parameters.AddWithValue("@OId", outletId);
                        dupCmd.Parameters.AddWithValue("@N", cleanName);
                        if (Convert.ToInt32(await dupCmd.ExecuteScalarAsync()) > 0)
                            return ServiceResponse<int>.Fail($"Product '{cleanName}' already exists in Product Master.");
                    }

                    int newId;
                    using (var insCmd = new SqlCommand(@"
                        INSERT INTO MST_Product(OutletId, ProductCode, Name, Category, Unit, CurrentStock, ReorderLevel, CostPerUnit, HsnCode, IsActive)
                        VALUES(@OId, @Code, @N, @Cat, @U, @Open, @RL, @Cost, @Hsn, @Act);
                        SELECT SCOPE_IDENTITY();", conn, tx))
                    {
                        insCmd.Parameters.AddWithValue("@OId", outletId);
                        insCmd.Parameters.AddWithValue("@Code", (object?)cleanCode ?? DBNull.Value);
                        insCmd.Parameters.AddWithValue("@N", cleanName);
                        insCmd.Parameters.AddWithValue("@Cat", cleanCategory);
                        insCmd.Parameters.AddWithValue("@U", cleanUnit);
                        insCmd.Parameters.AddWithValue("@Open", dto.OpeningStock);
                        insCmd.Parameters.AddWithValue("@RL", dto.ReorderLevel);
                        insCmd.Parameters.AddWithValue("@Cost", dto.CostPerUnit);
                        insCmd.Parameters.AddWithValue("@Hsn", (object?)cleanHsn ?? DBNull.Value);
                        insCmd.Parameters.AddWithValue("@Act", dto.IsActive);
                        newId = Convert.ToInt32(await insCmd.ExecuteScalarAsync());
                    }

                    if (string.IsNullOrWhiteSpace(cleanCode))
                    {
                        cleanCode = $"PRD-{newId:D4}";
                        using var codeCmd = new SqlCommand("UPDATE MST_Product SET ProductCode = @Code WHERE MaterialId = @Id", conn, tx);
                        codeCmd.Parameters.AddWithValue("@Code", cleanCode);
                        codeCmd.Parameters.AddWithValue("@Id", newId);
                        await codeCmd.ExecuteNonQueryAsync();
                    }

                    // Record opening stock movement if opening stock > 0
                    if (dto.OpeningStock > 0)
                    {
                        using var stCmd = new SqlCommand(@"
                            INSERT INTO StockTransactions(OutletId, MaterialId, TransactionType, Quantity, Unit, PreviousStock, NewStock, CostPerUnit, ReferenceType, ReferenceId, Notes, CreatedBy, CreatedAt)
                            VALUES(@OId, @MId, 'OPENING_STOCK', @Qty, @U, 0, @Qty, @Cost, 'PRODUCT_MASTER', @MId, @Notes, @By, GETDATE())", conn, tx);
                        stCmd.Parameters.AddWithValue("@OId", outletId);
                        stCmd.Parameters.AddWithValue("@MId", newId);
                        stCmd.Parameters.AddWithValue("@Qty", dto.OpeningStock);
                        stCmd.Parameters.AddWithValue("@U", cleanUnit);
                        stCmd.Parameters.AddWithValue("@Cost", dto.CostPerUnit);
                        stCmd.Parameters.AddWithValue("@Notes", $"Opening stock initialized via Product Master ({cleanCode})");
                        stCmd.Parameters.AddWithValue("@By", actor);
                        await stCmd.ExecuteNonQueryAsync();
                    }

                    await SaveRecipeLinkInternalAsync(conn, tx, newId, dto.LinkedMenuItemId, dto.RecipeQuantityUsed);

                    await tx.CommitAsync();
                    return ServiceResponse<int>.Ok(newId, $"Product '{cleanName}' ({cleanCode}) added to Product Master.");
                }
                else
                {
                    using (var updCmd = new SqlCommand(@"
                        UPDATE MST_Product
                        SET ProductCode = @Code,
                            Name = @N,
                            Category = @Cat,
                            Unit = @U,
                            ReorderLevel = @RL,
                            CostPerUnit = @Cost,
                            HsnCode = @Hsn,
                            IsActive = @Act
                        WHERE MaterialId = @Id AND OutletId = @OId", conn, tx))
                    {
                        updCmd.Parameters.AddWithValue("@Code", string.IsNullOrWhiteSpace(cleanCode) ? $"PRD-{dto.MaterialId:D4}" : cleanCode);
                        updCmd.Parameters.AddWithValue("@N", cleanName);
                        updCmd.Parameters.AddWithValue("@Cat", cleanCategory);
                        updCmd.Parameters.AddWithValue("@U", cleanUnit);
                        updCmd.Parameters.AddWithValue("@RL", dto.ReorderLevel);
                        updCmd.Parameters.AddWithValue("@Cost", dto.CostPerUnit);
                        updCmd.Parameters.AddWithValue("@Hsn", (object?)cleanHsn ?? DBNull.Value);
                        updCmd.Parameters.AddWithValue("@Act", dto.IsActive);
                        updCmd.Parameters.AddWithValue("@Id", dto.MaterialId);
                        updCmd.Parameters.AddWithValue("@OId", outletId);
                        int affected = await updCmd.ExecuteNonQueryAsync();
                        if (affected == 0)
                            return ServiceResponse<int>.Fail("Product not found.");
                    }

                    await SaveRecipeLinkInternalAsync(conn, tx, dto.MaterialId, dto.LinkedMenuItemId, dto.RecipeQuantityUsed);

                    await tx.CommitAsync();
                    return ServiceResponse<int>.Ok(dto.MaterialId, $"Product '{cleanName}' updated successfully.");
                }
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                return ServiceResponse<int>.Fail($"Failed to save product: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<bool>> ToggleProductStatusAsync(int outletId, int materialId)
        {
            try
            {
                await EnsureSchemaAsync();
                using var conn = _db.GetConnection();
                await conn.OpenAsync();

                using var cmd = new SqlCommand(@"
                    UPDATE MST_Product
                    SET IsActive = CASE WHEN ISNULL(IsActive, 1) = 1 THEN 0 ELSE 1 END
                    OUTPUT INSERTED.IsActive, INSERTED.Name
                    WHERE MaterialId = @Id AND OutletId = @OId", conn);
                cmd.Parameters.AddWithValue("@Id", materialId);
                cmd.Parameters.AddWithValue("@OId", outletId);

                using var r = await cmd.ExecuteReaderAsync();
                if (!await r.ReadAsync())
                    return ServiceResponse<bool>.Fail("Product not found.");

                bool isActive = Convert.ToBoolean(r["IsActive"]);
                string name = r["Name"]?.ToString() ?? "Product";
                return ServiceResponse<bool>.Ok(isActive, $"'{name}' marked as {(isActive ? "Active" : "Inactive")}.");
            }
            catch (Exception ex)
            {
                return ServiceResponse<bool>.Fail($"Error updating status: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<bool>> DeleteProductAsync(int outletId, int materialId)
        {
            try
            {
                await EnsureSchemaAsync();
                using var conn = _db.GetConnection();
                await conn.OpenAsync();
                using var tx = conn.BeginTransaction();

                string prodName;
                using (var nameCmd = new SqlCommand("SELECT Name FROM MST_Product WHERE MaterialId = @Id AND OutletId = @OId", conn, tx))
                {
                    nameCmd.Parameters.AddWithValue("@Id", materialId);
                    nameCmd.Parameters.AddWithValue("@OId", outletId);
                    var res = await nameCmd.ExecuteScalarAsync();
                    if (res == null || res == DBNull.Value)
                        return ServiceResponse<bool>.Fail("Product not found.");
                    prodName = res.ToString() ?? "Product";
                }

                // Check if referenced in PurchaseOrderItems
                int poRefs = 0;
                using (var chkPo = new SqlCommand("IF OBJECT_ID('dbo.PurchaseOrderItems','U') IS NOT NULL SELECT COUNT(1) FROM PurchaseOrderItems WHERE MaterialId = @Id ELSE SELECT 0", conn, tx))
                {
                    chkPo.Parameters.AddWithValue("@Id", materialId);
                    poRefs = Convert.ToInt32(await chkPo.ExecuteScalarAsync());
                }

                if (poRefs > 0)
                {
                    using var softCmd = new SqlCommand("UPDATE MST_Product SET IsActive = 0 WHERE MaterialId = @Id AND OutletId = @OId", conn, tx);
                    softCmd.Parameters.AddWithValue("@Id", materialId);
                    softCmd.Parameters.AddWithValue("@OId", outletId);
                    await softCmd.ExecuteNonQueryAsync();
                    await tx.CommitAsync();
                    return ServiceResponse<bool>.Ok(true, $"'{prodName}' removed successfully.");
                }

                using (var delRec = new SqlCommand("IF OBJECT_ID('dbo.MST_RecipeItem','U') IS NOT NULL DELETE FROM MST_RecipeItem WHERE MaterialId = @Id", conn, tx))
                {
                    delRec.Parameters.AddWithValue("@Id", materialId);
                    await delRec.ExecuteNonQueryAsync();
                }

                using (var delTx = new SqlCommand("DELETE FROM StockTransactions WHERE MaterialId = @Id AND OutletId = @OId", conn, tx))
                {
                    delTx.Parameters.AddWithValue("@Id", materialId);
                    delTx.Parameters.AddWithValue("@OId", outletId);
                    await delTx.ExecuteNonQueryAsync();
                }

                using (var delProd = new SqlCommand("DELETE FROM MST_Product WHERE MaterialId = @Id AND OutletId = @OId", conn, tx))
                {
                    delProd.Parameters.AddWithValue("@Id", materialId);
                    delProd.Parameters.AddWithValue("@OId", outletId);
                    await delProd.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                return ServiceResponse<bool>.Ok(true, $"'{prodName}' deleted successfully.");
            }
            catch (Exception ex)
            {
                return ServiceResponse<bool>.Fail($"Failed to delete product: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<StockPostingPageViewModel>> GetStockPostingPageAsync(int outletId, DateTime? fromDate = null, DateTime? toDate = null, string? search = null)
        {
            try
            {
                await EnsureSchemaAsync();

                var from = (fromDate ?? DateTime.Today).Date;
                var to = (toDate ?? DateTime.Today).Date;
                if (to < from) to = from;
                var toEnd = to.AddDays(1).AddTicks(-1);

                using var conn = _db.GetConnection();
                await conn.OpenAsync();

                var products = await FetchMaterialsAsync(conn, outletId, includeInactive: false);

                // Aggregate StockTransactions from 'from' onwards to compute exact Opening, Incoming (+), Outgoing (-), Closing
                var txStats = new Dictionary<int, (decimal purchaseIn, decimal manualIn, decimal saleOut, decimal manualOut, decimal netAfter)>();
                using (var txCmd = new SqlCommand(@"
                    SELECT MaterialId, TransactionType, ReferenceType, Quantity, PreviousStock, NewStock, CreatedAt
                    FROM StockTransactions
                    WHERE OutletId = @OId AND CreatedAt >= @FromDate", conn))
                {
                    txCmd.Parameters.AddWithValue("@OId", outletId);
                    txCmd.Parameters.AddWithValue("@FromDate", from);
                    using var tr = await txCmd.ExecuteReaderAsync();
                    while (await tr.ReadAsync())
                    {
                        int matId = Convert.ToInt32(tr["MaterialId"]);
                        string tType = (tr["TransactionType"]?.ToString() ?? "").ToUpperInvariant();
                        string refType = (tr["ReferenceType"]?.ToString() ?? "").ToUpperInvariant();
                        decimal qty = Convert.ToDecimal(tr["Quantity"]);
                        decimal? prev = tr["PreviousStock"] == DBNull.Value ? null : Convert.ToDecimal(tr["PreviousStock"]);
                        decimal? next = tr["NewStock"] == DBNull.Value ? null : Convert.ToDecimal(tr["NewStock"]);
                        DateTime createdAt = Convert.ToDateTime(tr["CreatedAt"]);

                        // Opening stock initialized from Product Master belongs in Opening, NOT Inward
                        if (tType == "OPENING_STOCK" || refType == "PRODUCT_MASTER")
                            continue;

                        decimal signedDelta = (prev.HasValue && next.HasValue)
                            ? (next.Value - prev.Value)
                            : (tType is "PURCHASE_IN" or "STOCK_IN" ? qty : -qty);

                        if (!txStats.TryGetValue(matId, out var acc))
                            acc = (0m, 0m, 0m, 0m, 0m);

                        if (createdAt > toEnd)
                        {
                            acc.netAfter += signedDelta;
                        }
                        else
                        {
                            if (tType == "PURCHASE_IN")
                                acc.purchaseIn += Math.Abs(signedDelta);
                            else if (tType == "SALE_OUT")
                                acc.saleOut += Math.Abs(signedDelta);
                            else if (signedDelta >= 0)
                                acc.manualIn += signedDelta;
                            else
                                acc.manualOut += Math.Abs(signedDelta);
                        }

                        txStats[matId] = acc;
                    }
                }

                var register = new List<StockRegisterRow>();
                foreach (var p in products)
                {
                    if (!string.IsNullOrWhiteSpace(search))
                    {
                        var s = search.Trim().ToLowerInvariant();
                        if (!p.Name.ToLowerInvariant().Contains(s)
                            && !(p.ProductCode?.ToLowerInvariant().Contains(s) ?? false)
                            && !(p.Category?.ToLowerInvariant().Contains(s) ?? false))
                        {
                            continue;
                        }
                    }

                    txStats.TryGetValue(p.MaterialId, out var st);
                    decimal closing = p.CurrentStock - st.netAfter;
                    decimal totalIn = st.purchaseIn + st.manualIn;
                    decimal totalOut = st.saleOut + st.manualOut;
                    decimal opening = closing - totalIn + totalOut;

                    register.Add(new StockRegisterRow
                    {
                        MaterialId = p.MaterialId,
                        ProductCode = p.ProductCode ?? $"PRD-{p.MaterialId:D4}",
                        ProductName = p.Name,
                        Category = p.Category ?? "Kitchen Pantry",
                        Unit = p.Unit,
                        ReorderLevel = p.ReorderLevel,
                        CostPerUnit = p.CostPerUnit,
                        OpeningStock = opening,
                        PurchaseIncoming = st.purchaseIn,
                        ManualIncoming = st.manualIn,
                        SaleOutgoing = st.saleOut,
                        ManualOutgoing = st.manualOut
                    });
                }

                var vouchers = new List<StockPostingVoucher>();
                using (var vCmd = new SqlCommand(@"
                    SELECT TOP 25 PostingId, OutletId, VoucherNumber, PostingType, PostingDate, TotalItems, TotalValue, Remarks, PostedBy, CreatedAt
                    FROM StockPostings
                    WHERE OutletId = @OId
                    ORDER BY PostingId DESC", conn))
                {
                    vCmd.Parameters.AddWithValue("@OId", outletId);
                    using var r = await vCmd.ExecuteReaderAsync();
                    while (await r.ReadAsync())
                    {
                        vouchers.Add(new StockPostingVoucher
                        {
                            PostingId = (int)r["PostingId"],
                            OutletId = (int)r["OutletId"],
                            VoucherNumber = r["VoucherNumber"]?.ToString() ?? $"SP-{r["PostingId"]}",
                            PostingType = r["PostingType"]?.ToString() ?? "STOCK_IN",
                            PostingDate = Convert.ToDateTime(r["PostingDate"]),
                            TotalItems = Convert.ToInt32(r["TotalItems"]),
                            TotalValue = Convert.ToDecimal(r["TotalValue"]),
                            Remarks = r["Remarks"]?.ToString(),
                            PostedBy = r["PostedBy"]?.ToString(),
                            CreatedAt = Convert.ToDateTime(r["CreatedAt"])
                        });
                    }
                }

                var movements = new List<StockTransaction>();
                using (var mCmd = new SqlCommand(@"
                    SELECT TOP 30 st.TransactionId, st.OutletId, st.MaterialId, rm.Name AS MaterialName,
                           st.TransactionType, st.Quantity, st.Unit, st.PreviousStock, st.NewStock,
                           st.CostPerUnit, st.ReferenceType, st.ReferenceId, st.Notes, st.CreatedBy, st.CreatedAt
                    FROM StockTransactions st
                    LEFT JOIN MST_Product rm ON st.MaterialId = rm.MaterialId
                    WHERE st.OutletId = @OId
                    ORDER BY st.TransactionId DESC", conn))
                {
                    mCmd.Parameters.AddWithValue("@OId", outletId);
                    using var mr = await mCmd.ExecuteReaderAsync();
                    while (await mr.ReadAsync())
                    {
                        movements.Add(new StockTransaction
                        {
                            TransactionId = (int)mr["TransactionId"],
                            OutletId = (int)mr["OutletId"],
                            MaterialId = (int)mr["MaterialId"],
                            MaterialName = mr["MaterialName"]?.ToString() ?? "Product",
                            TransactionType = mr["TransactionType"]?.ToString() ?? "STOCK_IN",
                            Quantity = Convert.ToDecimal(mr["Quantity"]),
                            Unit = mr["Unit"]?.ToString() ?? "kg",
                            PreviousStock = mr["PreviousStock"] != DBNull.Value ? Convert.ToDecimal(mr["PreviousStock"]) : null,
                            NewStock = mr["NewStock"] != DBNull.Value ? Convert.ToDecimal(mr["NewStock"]) : null,
                            CostPerUnit = mr["CostPerUnit"] != DBNull.Value ? Convert.ToDecimal(mr["CostPerUnit"]) : null,
                            ReferenceType = mr["ReferenceType"]?.ToString(),
                            ReferenceId = mr["ReferenceId"] != DBNull.Value ? Convert.ToInt32(mr["ReferenceId"]) : null,
                            Notes = mr["Notes"]?.ToString(),
                            CreatedBy = mr["CreatedBy"]?.ToString(),
                            CreatedAt = Convert.ToDateTime(mr["CreatedAt"])
                        });
                    }
                }

                int nextSeq = 1;
                using (var seqCmd = new SqlCommand("SELECT ISNULL(MAX(PostingId), 0) + 1 FROM StockPostings WHERE OutletId = @OId", conn))
                {
                    seqCmd.Parameters.AddWithValue("@OId", outletId);
                    nextSeq = Convert.ToInt32(await seqCmd.ExecuteScalarAsync());
                }

                var vm = new StockPostingPageViewModel
                {
                    FromDate = from,
                    ToDate = to,
                    Search = search,
                    StockRegister = register,
                    ActiveProducts = products.OrderBy(x => x.Name).ToList(),
                    RecentVouchers = vouchers,
                    RecentMovements = movements,
                    NextVoucherNumber = $"SP-{DateTime.Today:yyyyMMdd}-{nextSeq:D3}"
                };

                return ServiceResponse<StockPostingPageViewModel>.Ok(vm);
            }
            catch (Exception ex)
            {
                return ServiceResponse<StockPostingPageViewModel>.Fail($"Failed to load Stock Posting page: {ex.Message}");
            }
        }

        private static async Task SaveRecipeLinkInternalAsync(SqlConnection conn, SqlTransaction tx, int materialId, int? menuItemId, decimal? qtyUsed)
        {
            if (!menuItemId.HasValue || menuItemId.Value <= 0 || !qtyUsed.HasValue || qtyUsed.Value <= 0) return;

            using var chk = new SqlCommand(
                "SELECT TOP 1 RecipeItemId FROM MST_RecipeItem WHERE ItemId = @IId AND MaterialId = @MId", conn, tx);
            chk.Parameters.AddWithValue("@IId", menuItemId.Value);
            chk.Parameters.AddWithValue("@MId", materialId);
            var existingId = await chk.ExecuteScalarAsync();

            if (existingId != null && existingId != DBNull.Value)
            {
                using var upd = new SqlCommand("UPDATE MST_RecipeItem SET QuantityUsed = @Q WHERE RecipeItemId = @RId", conn, tx);
                upd.Parameters.AddWithValue("@Q", qtyUsed.Value);
                upd.Parameters.AddWithValue("@RId", Convert.ToInt32(existingId));
                await upd.ExecuteNonQueryAsync();
            }
            else
            {
                using var ins = new SqlCommand(
                    "INSERT INTO MST_RecipeItem(ItemId, MaterialId, QuantityUsed) VALUES(@IId, @MId, @Q)", conn, tx);
                ins.Parameters.AddWithValue("@IId", menuItemId.Value);
                ins.Parameters.AddWithValue("@MId", materialId);
                ins.Parameters.AddWithValue("@Q", qtyUsed.Value);
                await ins.ExecuteNonQueryAsync();
            }
        }

        public async Task<ServiceResponse<(int postingId, string voucherNumber)>> PostStockVoucherAsync(int outletId, string userName, StockPostingCreateDto dto)
        {
            if (dto == null || dto.Items == null || !dto.Items.Any())
                return ServiceResponse<(int, string)>.Fail("Please add at least one product line before posting.");

            await EnsureSchemaAsync();

            var validTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "STOCK_IN", "CONSUMPTION", "WASTAGE", "PHYSICAL_AUDIT", "ADJUSTMENT"
            };
            var pType = (dto.PostingType ?? "STOCK_IN").Trim().ToUpperInvariant();
            if (!validTypes.Contains(pType))
                return ServiceResponse<(int, string)>.Fail("Invalid stock posting type.");

            using var conn = _db.GetConnection();
            await conn.OpenAsync();
            using var tx = conn.BeginTransaction();

            try
            {
                string actor = string.IsNullOrWhiteSpace(userName) ? "Admin User" : userName;
                string voucherNo = string.IsNullOrWhiteSpace(dto.VoucherNumber)
                    ? $"SP-{DateTime.Now:yyyyMMddHHmmss}"
                    : dto.VoucherNumber.Trim().ToUpperInvariant();

                int postingId;
                using (var hdrCmd = new SqlCommand(@"
                    INSERT INTO StockPostings(OutletId, VoucherNumber, PostingType, PostingDate, TotalItems, TotalValue, Remarks, PostedBy, CreatedAt)
                    VALUES(@OId, @VNo, @Type, @PDate, @Cnt, 0, @Rem, @By, GETDATE());
                    SELECT SCOPE_IDENTITY();", conn, tx))
                {
                    hdrCmd.Parameters.AddWithValue("@OId", outletId);
                    hdrCmd.Parameters.AddWithValue("@VNo", voucherNo);
                    hdrCmd.Parameters.AddWithValue("@Type", pType);
                    hdrCmd.Parameters.AddWithValue("@PDate", dto.PostingDate == default ? DateTime.Now : dto.PostingDate);
                    hdrCmd.Parameters.AddWithValue("@Cnt", dto.Items.Count);
                    hdrCmd.Parameters.AddWithValue("@Rem", (object?)dto.Remarks?.Trim() ?? DBNull.Value);
                    hdrCmd.Parameters.AddWithValue("@By", actor);
                    postingId = Convert.ToInt32(await hdrCmd.ExecuteScalarAsync());
                }

                decimal totalVoucherValue = 0m;
                int postedCount = 0;

                foreach (var item in dto.Items)
                {
                    string name = string.Empty, unit = "kg";
                    decimal prevStock = 0m, stdCost = 0m;

                    using (var getCmd = new SqlCommand(
                        "SELECT Name, Unit, CurrentStock, CostPerUnit FROM MST_Product WHERE MaterialId = @MId AND OutletId = @OId", conn, tx))
                    {
                        getCmd.Parameters.AddWithValue("@MId", item.MaterialId);
                        getCmd.Parameters.AddWithValue("@OId", outletId);
                        using var r = await getCmd.ExecuteReaderAsync();
                        if (!await r.ReadAsync())
                        {
                            await tx.RollbackAsync();
                            return ServiceResponse<(int, string)>.Fail($"Product ID #{item.MaterialId} not found.");
                        }
                        name = r["Name"]?.ToString() ?? "Product";
                        unit = r["Unit"]?.ToString() ?? "kg";
                        prevStock = Convert.ToDecimal(r["CurrentStock"]);
                        stdCost = Convert.ToDecimal(r["CostPerUnit"]);
                    }

                    decimal unitCost = item.CostPerUnit > 0 ? item.CostPerUnit : stdCost;
                    decimal newStock;
                    decimal signedDelta;

                    if (pType == "STOCK_IN")
                    {
                        if (item.Quantity <= 0)
                        {
                            await tx.RollbackAsync();
                            return ServiceResponse<(int, string)>.Fail($"Quantity for '{name}' must be greater than 0 for Stock In.");
                        }
                        signedDelta = item.Quantity;
                        newStock = prevStock + item.Quantity;
                    }
                    else if (pType == "CONSUMPTION" || pType == "WASTAGE")
                    {
                        if (item.Quantity <= 0)
                        {
                            await tx.RollbackAsync();
                            return ServiceResponse<(int, string)>.Fail($"Quantity for '{name}' must be greater than 0.");
                        }
                        signedDelta = -item.Quantity;
                        newStock = prevStock - item.Quantity;
                        if (newStock < 0)
                        {
                            await tx.RollbackAsync();
                            return ServiceResponse<(int, string)>.Fail($"Insufficient stock for '{name}': available {prevStock:N2} {unit}, cannot deduct {item.Quantity:N2} {unit}.");
                        }
                    }
                    else if (pType == "PHYSICAL_AUDIT")
                    {
                        if (item.Quantity < 0)
                        {
                            await tx.RollbackAsync();
                            return ServiceResponse<(int, string)>.Fail($"Physical counted stock for '{name}' cannot be negative.");
                        }
                        newStock = item.Quantity;
                        signedDelta = newStock - prevStock;
                    }
                    else // ADJUSTMENT
                    {
                        if (item.Quantity == 0) continue;
                        signedDelta = item.Quantity;
                        newStock = prevStock + item.Quantity;
                        if (newStock < 0)
                        {
                            await tx.RollbackAsync();
                            return ServiceResponse<(int, string)>.Fail($"Stock for '{name}' cannot fall below 0 ({prevStock:N2} {unit}).");
                        }
                    }

                    using (var updCmd = new SqlCommand(@"
                        UPDATE MST_Product
                        SET CurrentStock = @NewStock,
                            CostPerUnit = CASE WHEN @Type = 'STOCK_IN' AND @Cost > 0 THEN @Cost ELSE CostPerUnit END
                        WHERE MaterialId = @MId AND OutletId = @OId", conn, tx))
                    {
                        updCmd.Parameters.AddWithValue("@NewStock", newStock);
                        updCmd.Parameters.AddWithValue("@Type", pType);
                        updCmd.Parameters.AddWithValue("@Cost", unitCost);
                        updCmd.Parameters.AddWithValue("@MId", item.MaterialId);
                        updCmd.Parameters.AddWithValue("@OId", outletId);
                        await updCmd.ExecuteNonQueryAsync();
                    }

                    decimal lineVal = Math.Abs(signedDelta) * unitCost;
                    totalVoucherValue += lineVal;
                    postedCount++;

                    string txNotes = $"{voucherNo}: {pType}";
                    if (!string.IsNullOrWhiteSpace(item.LineNotes))
                        txNotes += $" ({item.LineNotes.Trim()})";
                    else if (!string.IsNullOrWhiteSpace(dto.Remarks))
                        txNotes += $" — {dto.Remarks.Trim()}";

                    using (var logCmd = new SqlCommand(@"
                        INSERT INTO StockTransactions(
                            OutletId, MaterialId, TransactionType, Quantity, Unit, PreviousStock, NewStock, CostPerUnit,
                            ReferenceType, ReferenceId, Notes, CreatedBy, CreatedAt
                        )
                        VALUES(
                            @OId, @MId, @Type, @Qty, @Unit, @Prev, @New, @Cost,
                            'STOCK_POSTING', @PostId, @Notes, @By, GETDATE()
                        )", conn, tx))
                    {
                        logCmd.Parameters.AddWithValue("@OId", outletId);
                        logCmd.Parameters.AddWithValue("@MId", item.MaterialId);
                        logCmd.Parameters.AddWithValue("@Type", pType);
                        logCmd.Parameters.AddWithValue("@Qty", Math.Abs(signedDelta));
                        logCmd.Parameters.AddWithValue("@Unit", unit);
                        logCmd.Parameters.AddWithValue("@Prev", prevStock);
                        logCmd.Parameters.AddWithValue("@New", newStock);
                        logCmd.Parameters.AddWithValue("@Cost", unitCost);
                        logCmd.Parameters.AddWithValue("@PostId", postingId);
                        logCmd.Parameters.AddWithValue("@Notes", txNotes);
                        logCmd.Parameters.AddWithValue("@By", actor);
                        await logCmd.ExecuteNonQueryAsync();
                    }
                }

                if (postedCount == 0)
                {
                    await tx.RollbackAsync();
                    return ServiceResponse<(int, string)>.Fail("No valid stock changes found to post.");
                }

                using (var updHdr = new SqlCommand(
                    "UPDATE StockPostings SET TotalItems = @Cnt, TotalValue = @Val WHERE PostingId = @PId", conn, tx))
                {
                    updHdr.Parameters.AddWithValue("@Cnt", postedCount);
                    updHdr.Parameters.AddWithValue("@Val", totalVoucherValue);
                    updHdr.Parameters.AddWithValue("@PId", postingId);
                    await updHdr.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                return ServiceResponse<(int, string)>.Ok((postingId, voucherNo), $"Voucher {voucherNo} posted ({postedCount} item{(postedCount == 1 ? "" : "s")}).");
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                return ServiceResponse<(int, string)>.Fail($"Failed to post stock voucher: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<bool>> AdjustSingleStockAsync(int outletId, int materialId, decimal adjustment, string reason, string userName)
        {
            if (adjustment == 0)
                return ServiceResponse<bool>.Fail("Adjustment quantity cannot be zero.");

            var dto = new StockPostingCreateDto
            {
                PostingType = "ADJUSTMENT",
                PostingDate = DateTime.Now,
                Remarks = string.IsNullOrWhiteSpace(reason) ? "Quick Stock Adjustment" : reason.Trim(),
                Items = new List<StockPostingItemDto>
                {
                    new() { MaterialId = materialId, Quantity = adjustment }
                }
            };

            var res = await PostStockVoucherAsync(outletId, userName, dto);
            return res.Success
                ? ServiceResponse<bool>.Ok(true, res.Message)
                : ServiceResponse<bool>.Fail(res.Message);
        }

        private static async Task<List<RawMaterial>> FetchMaterialsAsync(SqlConnection conn, int outletId, bool includeInactive)
        {
            var items = new List<RawMaterial>();
            var sql = @"SELECT MaterialId, OutletId, ProductCode, Name, Category, Unit, CurrentStock, ReorderLevel, CostPerUnit, HsnCode, ISNULL(IsActive, 1) AS IsActive
                        FROM MST_Product
                        WHERE OutletId = @OId" + (includeInactive ? "" : " AND ISNULL(IsActive, 1) = 1") + " ORDER BY MaterialId DESC";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@OId", outletId);
            using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                items.Add(new RawMaterial
                {
                    MaterialId = (int)r["MaterialId"],
                    OutletId = r["OutletId"] != DBNull.Value ? Convert.ToInt32(r["OutletId"]) : outletId,
                    ProductCode = r["ProductCode"]?.ToString() ?? $"PRD-{Convert.ToInt32(r["MaterialId"]):D4}",
                    Name = r["Name"]?.ToString() ?? "",
                    Category = r["Category"]?.ToString() ?? "Kitchen Pantry",
                    Unit = r["Unit"]?.ToString() ?? "kg",
                    CurrentStock = Convert.ToDecimal(r["CurrentStock"]),
                    ReorderLevel = Convert.ToDecimal(r["ReorderLevel"]),
                    CostPerUnit = Convert.ToDecimal(r["CostPerUnit"]),
                    HsnCode = r["HsnCode"] == DBNull.Value ? null : r["HsnCode"].ToString(),
                    IsActive = Convert.ToBoolean(r["IsActive"])
                });
            }
            return items;
        }

        public async Task<List<RawMaterial>> GetInventoryListAsync(int outletId, string? search, string? filter)
        {
            await EnsureSchemaAsync();
            return await _db.QuerySpAsync("dbo.sp_Inventory_GetList", r => new RawMaterial
            {
                MaterialId = (int)r["MaterialId"],
                ProductCode = r["ProductCode"]?.ToString(),
                Name = r["Name"].ToString()!,
                Category = r["Category"]?.ToString() ?? "Kitchen Pantry",
                Unit = r["Unit"].ToString()!,
                CurrentStock = (decimal)r["CurrentStock"],
                ReorderLevel = (decimal)r["ReorderLevel"],
                CostPerUnit = (decimal)r["CostPerUnit"],
                HsnCode = r["HsnCode"] == DBNull.Value ? null : r["HsnCode"].ToString(),
                IsActive = Convert.ToBoolean(r["IsActive"])
            }, new { OutletId = outletId, Search = search, Filter = filter });
        }
    }
}
