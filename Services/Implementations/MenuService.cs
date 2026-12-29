using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using SharvayaPetPooja.Common;
using SharvayaPetPooja.Helpers;
using SharvayaPetPooja.Models;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Services.Implementations
{
    public class MenuService : IMenuService
    {
        private readonly DatabaseHelper _db;
        public MenuService(DatabaseHelper db) => _db = db;

        public async Task<ServiceResponse<List<MenuItem>>> GetMenuItemsAsync(int outletId, int? categoryId, string? search, string? type)
        {
            try
            {
                var items = new List<MenuItem>();
                using var conn = _db.GetConnection();
                await conn.OpenAsync();

                var query = @"SELECT m.ItemId, m.CategoryId, c.Name AS CatName, m.Name, m.Description, m.Price, m.TaxRate, m.IsVeg, m.IsAvailable, m.ShortCode, m.ImageUrl
                              FROM MST_MenuItem m INNER JOIN MST_Category c ON m.CategoryId = c.CategoryId
                              WHERE c.OutletId = @OId";

                if (categoryId.HasValue) query += " AND m.CategoryId = @CatId";
                if (!string.IsNullOrWhiteSpace(search)) query += " AND (m.Name LIKE @Search OR m.ShortCode LIKE @Search OR m.Description LIKE @Search)";
                if (type == "veg") query += " AND m.IsVeg = 1";
                else if (type == "nonveg") query += " AND m.IsVeg = 0";

                query += " ORDER BY m.ItemId DESC";

                using (var cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@OId", outletId);
                    if (categoryId.HasValue) cmd.Parameters.AddWithValue("@CatId", categoryId.Value);
                    if (!string.IsNullOrWhiteSpace(search)) cmd.Parameters.AddWithValue("@Search", $"%{search.Trim()}%");

                    using var r = await cmd.ExecuteReaderAsync();
                    while (await r.ReadAsync())
                    {
                        items.Add(new MenuItem
                        {
                            ItemId = (int)r["ItemId"],
                            CategoryId = (int)r["CategoryId"],
                            CategoryName = r["CatName"].ToString()!,
                            Name = r["Name"].ToString()!,
                            Description = r["Description"] == DBNull.Value ? null : r["Description"].ToString(),
                            Price = (decimal)r["Price"],
                            TaxRate = (decimal)r["TaxRate"],
                            IsVeg = (bool)r["IsVeg"],
                            IsAvailable = (bool)r["IsAvailable"],
                            ShortCode = r["ShortCode"] == DBNull.Value ? null : r["ShortCode"].ToString(),
                            ImageUrl = r["ImageUrl"] == DBNull.Value ? null : r["ImageUrl"].ToString()
                        });
                    }
                }

                return ServiceResponse<List<MenuItem>>.Ok(items);
            }
            catch (Exception ex)
            {
                return ServiceResponse<List<MenuItem>>.Fail($"Error loading menu items: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<List<(int Id, string Name)>>> GetCategoriesAsync(int outletId)
        {
            try
            {
                var cats = new List<(int, string)>();
                using var conn = _db.GetConnection();
                await conn.OpenAsync();
                using (var cmd = new SqlCommand("SELECT CategoryId, Name FROM MST_Category WHERE OutletId = @OId AND IsActive = 1 ORDER BY DisplayOrder", conn))
                {
                    cmd.Parameters.AddWithValue("@OId", outletId);
                    using var r = await cmd.ExecuteReaderAsync();
                    while (await r.ReadAsync())
                        cats.Add(((int)r["CategoryId"], r["Name"].ToString()!));
                }
                return ServiceResponse<List<(int Id, string Name)>>.Ok(cats);
            }
            catch (Exception ex)
            {
                return ServiceResponse<List<(int Id, string Name)>>.Fail($"Error loading categories: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<int>> CreateMenuItemAsync(int outletId, MenuItem item)
        {
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();
                int itemId;
                using (var cmd = new SqlCommand(
                    @"INSERT INTO MST_MenuItem(CategoryId, Name, Description, Price, TaxRate, IsVeg, IsAvailable, ShortCode, ImageUrl)
                      VALUES(@CatId, @Name, @Desc, @Price, @TaxRate, @IsVeg, @IsAvail, @ShortCode, @ImageUrl);
                      SELECT SCOPE_IDENTITY();", conn))
                {
                    cmd.Parameters.AddWithValue("@CatId", item.CategoryId);
                    cmd.Parameters.AddWithValue("@Name", item.Name.Trim());
                    cmd.Parameters.AddWithValue("@Desc", (object?)item.Description ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@Price", item.Price);
                    cmd.Parameters.AddWithValue("@TaxRate", item.TaxRate);
                    cmd.Parameters.AddWithValue("@IsVeg", item.IsVeg);
                    cmd.Parameters.AddWithValue("@IsAvail", item.IsAvailable);
                    cmd.Parameters.AddWithValue("@ShortCode", (object?)item.ShortCode ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@ImageUrl", (object?)item.ImageUrl ?? DBNull.Value);
                    itemId = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                }
                return ServiceResponse<int>.Ok(itemId, $"Menu item '{item.Name}' added successfully.");
            }
            catch (Exception ex)
            {
                return ServiceResponse<int>.Fail($"Failed to add menu item: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<bool>> UpdateMenuItemAsync(int outletId, MenuItem item)
        {
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();
                using (var cmd = new SqlCommand(
                    @"UPDATE MST_MenuItem
                      SET CategoryId = @CatId, Name = @Name, Description = @Desc, Price = @Price,
                          TaxRate = @TaxRate, IsVeg = @IsVeg, IsAvailable = @IsAvail, ShortCode = @ShortCode,
                          ImageUrl = COALESCE(@ImageUrl, ImageUrl)
                      WHERE ItemId = @ItemId", conn))
                {
                    cmd.Parameters.AddWithValue("@ItemId", item.ItemId);
                    cmd.Parameters.AddWithValue("@CatId", item.CategoryId);
                    cmd.Parameters.AddWithValue("@Name", item.Name.Trim());
                    cmd.Parameters.AddWithValue("@Desc", (object?)item.Description ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@Price", item.Price);
                    cmd.Parameters.AddWithValue("@TaxRate", item.TaxRate);
                    cmd.Parameters.AddWithValue("@IsVeg", item.IsVeg);
                    cmd.Parameters.AddWithValue("@IsAvail", item.IsAvailable);
                    cmd.Parameters.AddWithValue("@ShortCode", (object?)item.ShortCode ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@ImageUrl", (object?)item.ImageUrl ?? DBNull.Value);
                    await cmd.ExecuteNonQueryAsync();
                }
                return ServiceResponse<bool>.Ok(true, $"Menu item '{item.Name}' updated.");
            }
            catch (Exception ex)
            {
                return ServiceResponse<bool>.Fail($"Failed to update menu item: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<MenuItem>> GetMenuItemByIdAsync(int outletId, int itemId)
        {
            try
            {
                MenuItem? item = null;
                using var conn = _db.GetConnection();
                await conn.OpenAsync();
                using (var cmd = new SqlCommand("SELECT * FROM MST_MenuItem WHERE ItemId = @Id", conn))
                {
                    cmd.Parameters.AddWithValue("@Id", itemId);
                    using var r = await cmd.ExecuteReaderAsync();
                    if (await r.ReadAsync())
                    {
                        item = new MenuItem
                        {
                            ItemId = (int)r["ItemId"],
                            CategoryId = (int)r["CategoryId"],
                            Name = r["Name"].ToString()!,
                            Description = r["Description"] == DBNull.Value ? null : r["Description"].ToString(),
                            Price = (decimal)r["Price"],
                            TaxRate = (decimal)r["TaxRate"],
                            IsVeg = (bool)r["IsVeg"],
                            IsAvailable = (bool)r["IsAvailable"],
                            ShortCode = r["ShortCode"] == DBNull.Value ? null : r["ShortCode"].ToString(),
                            ImageUrl = r["ImageUrl"] == DBNull.Value ? null : r["ImageUrl"].ToString()
                        };
                    }
                }
                if (item == null) return ServiceResponse<MenuItem>.Fail("Menu item not found.");
                return ServiceResponse<MenuItem>.Ok(item);
            }
            catch (Exception ex)
            {
                return ServiceResponse<MenuItem>.Fail($"Error loading menu item: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<int>> CreateCategoryAsync(int outletId, string name)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(name))
                    return ServiceResponse<int>.Fail("Category name is required.");

                using var conn = _db.GetConnection();
                await conn.OpenAsync();
                using var cmd = new SqlCommand(
                    @"IF EXISTS (SELECT 1 FROM MST_Category WHERE OutletId = @OId AND LOWER(Name) = LOWER(@Name))
                          SELECT -1;
                      ELSE
                      BEGIN
                          DECLARE @NextOrder INT = ISNULL((SELECT MAX(DisplayOrder) FROM MST_Category WHERE OutletId = @OId), 0) + 1;
                          INSERT INTO MST_Category(OutletId, Name, DisplayOrder, IsActive)
                          VALUES(@OId, @Name, @NextOrder, 1);
                          SELECT CAST(SCOPE_IDENTITY() AS INT);
                      END", conn);
                cmd.Parameters.AddWithValue("@OId", outletId);
                cmd.Parameters.AddWithValue("@Name", name.Trim());
                var id = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                if (id == -1) return ServiceResponse<int>.Fail($"Category '{name.Trim()}' already exists.");
                return ServiceResponse<int>.Ok(id, $"Category '{name.Trim()}' created.");
            }
            catch (Exception ex)
            {
                return ServiceResponse<int>.Fail($"Failed to create category: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<bool>> UpdateMenuItemImageAsync(int outletId, int itemId, string imageUrl)
        {
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();
                using var cmd = new SqlCommand(
                    @"UPDATE m SET m.ImageUrl = @ImageUrl
                      FROM MST_MenuItem m
                      INNER JOIN MST_Category c ON m.CategoryId = c.CategoryId
                      WHERE m.ItemId = @ItemId AND c.OutletId = @OId", conn);
                cmd.Parameters.AddWithValue("@ItemId", itemId);
                cmd.Parameters.AddWithValue("@OId", outletId);
                cmd.Parameters.AddWithValue("@ImageUrl", (object?)imageUrl ?? DBNull.Value);
                var rows = await cmd.ExecuteNonQueryAsync();
                if (rows == 0) return ServiceResponse<bool>.Fail("Menu item not found.");
                return ServiceResponse<bool>.Ok(true, "Dish image updated successfully.");
            }
            catch (Exception ex)
            {
                return ServiceResponse<bool>.Fail($"Failed to update image: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<bool>> UpdateMenuItemPriceAsync(int outletId, int itemId, decimal price)
        {
            if (price <= 0 || price > 100000)
                return ServiceResponse<bool>.Fail("Price must be between ₹0.01 and ₹1,00,000.");

            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();
                using var cmd = new SqlCommand(
                    @"UPDATE m SET m.Price = @Price
                      FROM MST_MenuItem m
                      INNER JOIN MST_Category c ON m.CategoryId = c.CategoryId
                      WHERE m.ItemId = @ItemId AND c.OutletId = @OId", conn);
                cmd.Parameters.AddWithValue("@ItemId", itemId);
                cmd.Parameters.AddWithValue("@OId", outletId);
                cmd.Parameters.AddWithValue("@Price", price);
                var rows = await cmd.ExecuteNonQueryAsync();
                if (rows == 0) return ServiceResponse<bool>.Fail("Menu item not found.");
                return ServiceResponse<bool>.Ok(true, $"Price updated to ₹{price:N2}.");
            }
            catch (Exception ex)
            {
                return ServiceResponse<bool>.Fail($"Failed to update price: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<bool>> DeleteMenuItemAsync(int outletId, int itemId)
        {
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();

                // Check if referenced in historical orders
                using (var chk = new SqlCommand("SELECT COUNT(1) FROM OrderItems WHERE ItemId = @Id", conn))
                {
                    chk.Parameters.AddWithValue("@Id", itemId);
                    var refCount = Convert.ToInt32(await chk.ExecuteScalarAsync());
                    if (refCount > 0)
                    {
                        using var offCmd = new SqlCommand(
                            @"UPDATE m SET m.IsAvailable = 0
                              FROM MST_MenuItem m
                              INNER JOIN MST_Category c ON m.CategoryId = c.CategoryId
                              WHERE m.ItemId = @Id AND c.OutletId = @OId", conn);
                        offCmd.Parameters.AddWithValue("@Id", itemId);
                        offCmd.Parameters.AddWithValue("@OId", outletId);
                        await offCmd.ExecuteNonQueryAsync();
                        return ServiceResponse<bool>.Ok(true, "Item has past order history, so it was marked Off-Menu instead of permanently deleted.");
                    }
                }

                using (var recCmd = new SqlCommand("IF OBJECT_ID('dbo.MST_RecipeItem','U') IS NOT NULL DELETE FROM MST_RecipeItem WHERE ItemId = @Id", conn))
                {
                    recCmd.Parameters.AddWithValue("@Id", itemId);
                    await recCmd.ExecuteNonQueryAsync();
                }

                using (var delCmd = new SqlCommand(
                    @"DELETE m FROM MST_MenuItem m
                      INNER JOIN MST_Category c ON m.CategoryId = c.CategoryId
                      WHERE m.ItemId = @Id AND c.OutletId = @OId", conn))
                {
                    delCmd.Parameters.AddWithValue("@Id", itemId);
                    delCmd.Parameters.AddWithValue("@OId", outletId);
                    await delCmd.ExecuteNonQueryAsync();
                }

                return ServiceResponse<bool>.Ok(true, "Menu item deleted successfully.");
            }
            catch (Exception ex)
            {
                return ServiceResponse<bool>.Fail($"Failed to delete menu item: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<bool>> ToggleAvailabilityAsync(int itemId)
        {
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();
                using (var cmd = new SqlCommand("UPDATE MST_MenuItem SET IsAvailable = ~IsAvailable WHERE ItemId = @Id", conn))
                {
                    cmd.Parameters.AddWithValue("@Id", itemId);
                    await cmd.ExecuteNonQueryAsync();
                }
                return ServiceResponse<bool>.Ok(true, "Availability toggled.");
            }
            catch (Exception ex)
            {
                return ServiceResponse<bool>.Fail($"Error toggling availability: {ex.Message}");
            }
        }
    }
}
