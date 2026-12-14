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

                var query = @"SELECT m.ItemId, m.CategoryId, c.Name AS CatName, m.Name, m.Description, m.Price, m.TaxRate, m.IsVeg, m.IsAvailable, m.ShortCode
                              FROM MST_MenuItem m INNER JOIN MST_Category c ON m.CategoryId = c.CategoryId
                              WHERE c.OutletId = @OId";

                if (categoryId.HasValue) query += " AND m.CategoryId = @CatId";
                if (!string.IsNullOrWhiteSpace(search)) query += " AND (m.Name LIKE @Search OR m.ShortCode LIKE @Search OR m.Description LIKE @Search)";
                if (type == "veg") query += " AND m.IsVeg = 1";
                else if (type == "nonveg") query += " AND m.IsVeg = 0";

                query += " ORDER BY c.DisplayOrder, m.Name";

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
                            ShortCode = r["ShortCode"] == DBNull.Value ? null : r["ShortCode"].ToString()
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
                    @"INSERT INTO MST_MenuItem(CategoryId, Name, Description, Price, TaxRate, IsVeg, IsAvailable, ShortCode)
                      VALUES(@CatId, @Name, @Desc, @Price, @TaxRate, @IsVeg, @IsAvail, @ShortCode);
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
                          TaxRate = @TaxRate, IsVeg = @IsVeg, IsAvailable = @IsAvail, ShortCode = @ShortCode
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
                            ShortCode = r["ShortCode"] == DBNull.Value ? null : r["ShortCode"].ToString()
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
