using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using SharvayaPetPooja.Helpers;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Services.Implementations
{
    /// <summary>
    /// Outlet, branch hierarchy & user management service backed by Stored Procedures.
    /// </summary>
    public class AdminService : IAdminService
    {
        private readonly DatabaseHelper _db;
        public AdminService(DatabaseHelper db) => _db = db;

        public async Task<BranchesDataResult> GetBranchesDataAsync(bool isSuperAdmin, int currentOutletId, int companyId = 1)
        {
            var res = new BranchesDataResult();
            using var conn = _db.GetConnection();
            await conn.OpenAsync();
            using var cmd = DatabaseHelper.CreateSpCommand(conn, "dbo.sp_Admin_GetBranchesData", new
            {
                IsSuperAdmin = isSuperAdmin,
                CurrentOutletId = currentOutletId,
                CompanyId = companyId
            });
            using var r = await cmd.ExecuteReaderAsync();

            while (await r.ReadAsync())
            {
                res.Outlets.Add((
                    (int)r["OutletId"],
                    r["OutletName"]?.ToString() ?? "",
                    r["Address"]?.ToString(),
                    r["Phone"]?.ToString(),
                    r["GSTNumber"]?.ToString(),
                    Convert.ToBoolean(r["IsActive"])
                ));
            }

            if (await r.NextResultAsync())
            {
                while (await r.ReadAsync())
                {
                    res.Users.Add((
                        (int)r["UserId"],
                        r["FullName"]?.ToString() ?? "",
                        r["Email"]?.ToString() ?? "",
                        (int)r["OutletId"],
                        r["OutletName"]?.ToString() ?? "",
                        r["RoleName"]?.ToString() ?? "",
                        Convert.ToBoolean(r["IsActive"])
                    ));
                }
            }

            if (await r.NextResultAsync())
            {
                while (await r.ReadAsync())
                {
                    res.Roles.Add(((int)r["RoleId"], r["RoleName"]?.ToString() ?? ""));
                }
            }

            return res;
        }

        public Task<int> CreateOutletAsync(string outletName, string? address, string? phone, string? email, string? gstNumber, int companyId = 1)
        {
            return _db.ExecuteSpScalarAsync<int>("dbo.sp_Admin_CreateOutlet", new
            {
                OutletName = outletName.Trim(),
                Address = address?.Trim(),
                Phone = phone?.Trim(),
                Email = email?.Trim(),
                GSTNumber = gstNumber?.Trim(),
                CompanyId = companyId
            });
        }

        public Task UpdateOutletAsync(int outletId, string outletName, string? address, string? phone, string? email, string? gstNumber, bool? isActive = null)
        {
            return _db.ExecuteSpNonQueryAsync("dbo.sp_Admin_UpdateOutlet", new
            {
                OutletId = outletId,
                OutletName = outletName.Trim(),
                Address = address?.Trim(),
                Phone = phone?.Trim(),
                Email = email?.Trim(),
                GSTNumber = gstNumber?.Trim(),
                IsActive = isActive
            });
        }

        public async Task<(bool Success, string Message)> CreateBranchUserAsync(int targetOutletId, int roleId, string fullName, string email, string passwordHash, bool isSuperAdmin)
        {
            var row = await _db.QuerySpFirstOrDefaultAsync("dbo.sp_Admin_CreateBranchUser", r => (
                Success: Convert.ToBoolean(r["Success"]),
                Message: r["Message"]?.ToString() ?? ""
            ), new
            {
                OutletId = targetOutletId,
                RoleId = roleId,
                FullName = fullName.Trim(),
                Email = email.Trim(),
                PasswordHash = passwordHash,
                IsSuperAdmin = isSuperAdmin
            });
            return row;
        }

        public async Task<(bool Success, string Message)> UpdateBranchUserAsync(int userId, string fullName, string email, int roleId, int? targetOutletId, int currentOutletId, string? newPasswordHash, bool isSuperAdmin)
        {
            var row = await _db.QuerySpFirstOrDefaultAsync("dbo.sp_Admin_UpdateBranchUser", r => (
                Success: Convert.ToBoolean(r["Success"]),
                Message: r["Message"]?.ToString() ?? ""
            ), new
            {
                UserId = userId,
                FullName = fullName.Trim(),
                Email = email.Trim(),
                RoleId = roleId,
                TargetOutletId = targetOutletId,
                CurrentOutletId = currentOutletId,
                PasswordHash = newPasswordHash,
                IsSuperAdmin = isSuperAdmin
            });
            return row;
        }

        public Task ToggleUserStatusAsync(int userId, int currentOutletId, bool isSuperAdmin)
        {
            return _db.ExecuteSpNonQueryAsync("dbo.sp_Admin_ToggleUserStatus", new
            {
                UserId = userId,
                CurrentOutletId = currentOutletId,
                IsSuperAdmin = isSuperAdmin
            });
        }

        public Task<List<(int OutletId, string OutletName)>> GetActiveOutletsAsync()
        {
            return _db.QuerySpAsync("dbo.sp_Admin_GetActiveOutlets", r => (
                (int)r["OutletId"],
                r["OutletName"]?.ToString() ?? $"Outlet #{r["OutletId"]}"
            ));
        }
    }
}
