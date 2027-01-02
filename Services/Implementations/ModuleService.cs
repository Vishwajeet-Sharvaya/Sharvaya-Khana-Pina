using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;
using SharvayaPetPooja.Common;
using SharvayaPetPooja.Helpers;
using SharvayaPetPooja.Models;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Services.Implementations
{
    /// <summary>
    /// Multi-Company & Plug-In / Plug-Out Module service with in-memory caching.
    /// </summary>
    public class ModuleService : IModuleService
    {
        private readonly DatabaseHelper _db;
        private readonly IMemoryCache _cache;
        private static int _schemaEnsured;

        public ModuleService(DatabaseHelper db, IMemoryCache cache)
        {
            _db = db;
            _cache = cache;
        }

        private static string ModCacheKey(int companyId) => $"sp_company_mods_{companyId}";
        private static string InfoCacheKey(int companyId) => $"sp_company_info_{companyId}";
        private static string OutletCompanyCacheKey(int outletId) => $"sp_outlet_co_{outletId}";

        private void InvalidateCompanyCache(int companyId)
        {
            _cache.Remove(ModCacheKey(companyId));
            _cache.Remove(InfoCacheKey(companyId));
        }

        private async Task EnsureSchemaAsync(SqlConnection conn)
        {
            if (Volatile.Read(ref _schemaEnsured) == 1) return;

            const string ddl = @"
IF OBJECT_ID('dbo.MST_Company', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.MST_Company (
        CompanyId INT IDENTITY(1,1) PRIMARY KEY,
        CompanyName NVARCHAR(150) NOT NULL,
        Tagline NVARCHAR(150) NULL,
        GSTNumber NVARCHAR(30) NULL,
        Phone NVARCHAR(30) NULL,
        Email NVARCHAR(150) NULL,
        PlanName NVARCHAR(40) NOT NULL CONSTRAINT DF_MST_Company_Plan_Auto DEFAULT N'Enterprise',
        ExpiryDate DATE NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_MST_Company_Active_Auto DEFAULT 1,
        CreatedAt DATETIME NOT NULL CONSTRAINT DF_MST_Company_Created_Auto DEFAULT GETDATE()
    );
END
IF NOT EXISTS (SELECT 1 FROM dbo.MST_Company WHERE CompanyId = 1)
BEGIN
    SET IDENTITY_INSERT dbo.MST_Company ON;
    INSERT INTO dbo.MST_Company (CompanyId, CompanyName, Tagline, PlanName, IsActive)
    VALUES (1, N'Sharvaya Khana Pina', N'Enjoy Every Bite', N'Enterprise', 1);
    SET IDENTITY_INSERT dbo.MST_Company OFF;
END
IF OBJECT_ID('dbo.MST_CompanyModule', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.MST_CompanyModule (
        CompanyId INT NOT NULL,
        ModuleCode NVARCHAR(50) NOT NULL,
        IsEnabled BIT NOT NULL CONSTRAINT DF_MST_CompanyModule_Enabled_Auto DEFAULT 1,
        UpdatedAt DATETIME NOT NULL CONSTRAINT DF_MST_CompanyModule_Updated_Auto DEFAULT GETDATE(),
        CONSTRAINT PK_MST_CompanyModule PRIMARY KEY (CompanyId, ModuleCode),
        CONSTRAINT FK_MST_CompanyModule_Company FOREIGN KEY (CompanyId) REFERENCES dbo.MST_Company(CompanyId) ON DELETE CASCADE
    );
END";
            using var cmd = new SqlCommand(ddl, conn);
            await cmd.ExecuteNonQueryAsync();
            Interlocked.Exchange(ref _schemaEnsured, 1);
        }

        public async Task<HashSet<string>> GetEnabledModulesAsync(int companyId)
        {
            if (companyId <= 0) companyId = 1;
            var key = ModCacheKey(companyId);
            if (_cache.TryGetValue<HashSet<string>>(key, out var cached) && cached != null)
                return cached;

            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ModuleCodes.CorePos };
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();
                await EnsureSchemaAsync(conn);

                using var cmd = new SqlCommand(
                    "SELECT ModuleCode, IsEnabled FROM dbo.MST_CompanyModule WHERE CompanyId = @CId", conn);
                cmd.Parameters.AddWithValue("@CId", companyId);
                using var r = await cmd.ExecuteReaderAsync();
                int rowCount = 0;
                while (await r.ReadAsync())
                {
                    rowCount++;
                    if (Convert.ToBoolean(r["IsEnabled"]))
                    {
                        var code = r["ModuleCode"]?.ToString();
                        if (!string.IsNullOrWhiteSpace(code)) set.Add(code);
                    }
                }

                // If a company has no module rows seeded yet, default to all modules ON so nothing breaks
                if (rowCount == 0)
                {
                    foreach (var m in ModuleCodes.Catalog) set.Add(m.Code);
                }
            }
            catch
            {
                foreach (var m in ModuleCodes.Catalog) set.Add(m.Code);
            }

            _cache.Set(key, set, TimeSpan.FromMinutes(15));
            return set;
        }

        public async Task<bool> IsModuleEnabledAsync(int companyId, string moduleCode)
        {
            if (string.IsNullOrWhiteSpace(moduleCode) ||
                string.Equals(moduleCode, ModuleCodes.CorePos, StringComparison.OrdinalIgnoreCase))
                return true;

            var mods = await GetEnabledModulesAsync(companyId);
            return mods.Contains(moduleCode);
        }

        public async Task<CompanyInfo> GetCompanyInfoAsync(int companyId)
        {
            if (companyId <= 0) companyId = 1;
            var key = InfoCacheKey(companyId);
            if (_cache.TryGetValue<CompanyInfo>(key, out var cached) && cached != null)
                return cached;

            var info = new CompanyInfo { CompanyId = companyId };
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();
                await EnsureSchemaAsync(conn);

                using var cmd = new SqlCommand(
                    "SELECT TOP 1 CompanyId, CompanyName, Tagline, GSTNumber, Phone, Email, PlanName, ExpiryDate, IsActive, CreatedAt FROM dbo.MST_Company WHERE CompanyId = @CId", conn);
                cmd.Parameters.AddWithValue("@CId", companyId);
                using var r = await cmd.ExecuteReaderAsync();
                if (await r.ReadAsync())
                {
                    info.CompanyId = (int)r["CompanyId"];
                    info.CompanyName = r["CompanyName"]?.ToString() ?? "Sharvaya Khana Pina";
                    info.Tagline = r["Tagline"] == DBNull.Value ? "Enjoy Every Bite" : r["Tagline"].ToString();
                    info.GSTNumber = r["GSTNumber"] == DBNull.Value ? null : r["GSTNumber"].ToString();
                    info.Phone = r["Phone"] == DBNull.Value ? null : r["Phone"].ToString();
                    info.Email = r["Email"] == DBNull.Value ? null : r["Email"].ToString();
                    info.PlanName = r["PlanName"]?.ToString() ?? "Enterprise";
                    info.ExpiryDate = r["ExpiryDate"] == DBNull.Value ? null : Convert.ToDateTime(r["ExpiryDate"]);
                    info.IsActive = Convert.ToBoolean(r["IsActive"]);
                    info.CreatedAt = Convert.ToDateTime(r["CreatedAt"]);
                }
            }
            catch { }

            info.EnabledModules = await GetEnabledModulesAsync(companyId);
            _cache.Set(key, info, TimeSpan.FromMinutes(10));
            return info;
        }

        public async Task<int> GetCompanyIdForOutletAsync(int outletId)
        {
            if (outletId <= 0) return 1;
            var key = OutletCompanyCacheKey(outletId);
            if (_cache.TryGetValue<int>(key, out var cached) && cached > 0)
                return cached;

            int companyId = 1;
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();
                using var cmd = new SqlCommand("SELECT ISNULL(CompanyId, 1) FROM dbo.MST_Outlet WHERE OutletId = @OId", conn);
                cmd.Parameters.AddWithValue("@OId", outletId);
                var val = await cmd.ExecuteScalarAsync();
                if (val != null && val != DBNull.Value) companyId = Convert.ToInt32(val);
            }
            catch { }

            _cache.Set(key, companyId, TimeSpan.FromMinutes(30));
            return companyId;
        }

        public async Task<List<CompanyInfo>> GetAllCompaniesAsync()
        {
            var list = new List<CompanyInfo>();
            using var conn = _db.GetConnection();
            await conn.OpenAsync();
            await EnsureSchemaAsync(conn);

            using (var cmd = new SqlCommand(@"
                SELECT c.CompanyId, c.CompanyName, c.Tagline, c.GSTNumber, c.Phone, c.Email,
                       c.PlanName, c.ExpiryDate, c.IsActive, c.CreatedAt,
                       (SELECT COUNT(1) FROM dbo.MST_Outlet o WHERE ISNULL(o.CompanyId, 1) = c.CompanyId) AS OutletCount,
                       (SELECT COUNT(1) FROM dbo.MST_User u INNER JOIN dbo.MST_Outlet o ON u.OutletId = o.OutletId WHERE ISNULL(o.CompanyId, 1) = c.CompanyId) AS UserCount
                FROM dbo.MST_Company c
                ORDER BY c.CompanyId ASC", conn))
            {
                using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                {
                    list.Add(new CompanyInfo
                    {
                        CompanyId = (int)r["CompanyId"],
                        CompanyName = r["CompanyName"]?.ToString() ?? "",
                        Tagline = r["Tagline"] == DBNull.Value ? null : r["Tagline"].ToString(),
                        GSTNumber = r["GSTNumber"] == DBNull.Value ? null : r["GSTNumber"].ToString(),
                        Phone = r["Phone"] == DBNull.Value ? null : r["Phone"].ToString(),
                        Email = r["Email"] == DBNull.Value ? null : r["Email"].ToString(),
                        PlanName = r["PlanName"]?.ToString() ?? "Enterprise",
                        ExpiryDate = r["ExpiryDate"] == DBNull.Value ? null : Convert.ToDateTime(r["ExpiryDate"]),
                        IsActive = Convert.ToBoolean(r["IsActive"]),
                        CreatedAt = Convert.ToDateTime(r["CreatedAt"]),
                        OutletCount = Convert.ToInt32(r["OutletCount"]),
                        UserCount = Convert.ToInt32(r["UserCount"])
                    });
                }
            }

            // Load enabled modules for all companies in one query
            var map = list.ToDictionary(x => x.CompanyId);
            using (var mCmd = new SqlCommand("SELECT CompanyId, ModuleCode, IsEnabled FROM dbo.MST_CompanyModule", conn))
            {
                using var mr = await mCmd.ExecuteReaderAsync();
                while (await mr.ReadAsync())
                {
                    int cid = (int)mr["CompanyId"];
                    if (map.TryGetValue(cid, out var co) && Convert.ToBoolean(mr["IsEnabled"]))
                    {
                        co.EnabledModules.Add(mr["ModuleCode"]?.ToString() ?? "");
                    }
                }
            }

            foreach (var co in list)
                co.EnabledModules.Add(ModuleCodes.CorePos);

            return list;
        }

        public async Task<ServiceResponse<int>> CreateCompanyAsync(CreateCompanyRequest req)
        {
            if (req == null || string.IsNullOrWhiteSpace(req.CompanyName))
                return ServiceResponse<int>.Fail("Company name is required.");
            if (string.IsNullOrWhiteSpace(req.AdminEmail) || !req.AdminEmail.Contains('@'))
                return ServiceResponse<int>.Fail("Valid Company Admin email is required.");
            if (string.IsNullOrWhiteSpace(req.AdminPassword) || req.AdminPassword.Length < 6)
                return ServiceResponse<int>.Fail("Admin password must be at least 6 characters.");

            string companyName = req.CompanyName.Trim();
            string outletName = string.IsNullOrWhiteSpace(req.FirstOutletName) ? $"{companyName} - Main Branch" : req.FirstOutletName.Trim();
            string adminName = string.IsNullOrWhiteSpace(req.AdminFullName) ? $"{companyName} Admin" : req.AdminFullName.Trim();
            string adminEmail = req.AdminEmail.Trim();
            string plan = string.IsNullOrWhiteSpace(req.PlanName) ? "Pro" : req.PlanName.Trim();

            using var conn = _db.GetConnection();
            await conn.OpenAsync();
            await EnsureSchemaAsync(conn);
            using var tx = conn.BeginTransaction();

            try
            {
                using (var dupEmail = new SqlCommand("SELECT COUNT(1) FROM dbo.MST_User WHERE LOWER(Email) = LOWER(@Em)", conn, tx))
                {
                    dupEmail.Parameters.AddWithValue("@Em", adminEmail);
                    if (Convert.ToInt32(await dupEmail.ExecuteScalarAsync()) > 0)
                    {
                        await tx.RollbackAsync();
                        return ServiceResponse<int>.Fail($"A user with email '{adminEmail}' already exists.");
                    }
                }

                // 1. Insert Company
                int companyId;
                using (var cCmd = new SqlCommand(@"
                    INSERT INTO dbo.MST_Company (CompanyName, Tagline, GSTNumber, Phone, Email, PlanName, ExpiryDate, IsActive)
                    VALUES (@Name, @Tag, @Gst, @Ph, @Em, @Plan, @Exp, 1);
                    SELECT SCOPE_IDENTITY();", conn, tx))
                {
                    cCmd.Parameters.AddWithValue("@Name", companyName);
                    cCmd.Parameters.AddWithValue("@Tag", string.IsNullOrWhiteSpace(req.Tagline) ? "Enjoy Every Bite" : req.Tagline.Trim());
                    cCmd.Parameters.AddWithValue("@Gst", string.IsNullOrWhiteSpace(req.GSTNumber) ? DBNull.Value : req.GSTNumber.Trim().ToUpperInvariant());
                    cCmd.Parameters.AddWithValue("@Ph", string.IsNullOrWhiteSpace(req.Phone) ? DBNull.Value : req.Phone.Trim());
                    cCmd.Parameters.AddWithValue("@Em", string.IsNullOrWhiteSpace(req.Email) ? adminEmail : req.Email.Trim());
                    cCmd.Parameters.AddWithValue("@Plan", plan);
                    cCmd.Parameters.AddWithValue("@Exp", (object?)req.ExpiryDate ?? DBNull.Value);
                    companyId = Convert.ToInt32(await cCmd.ExecuteScalarAsync());
                }

                // 2. Seed Plan Modules (Plug-In / Plug-Out)
                var planMods = ModuleCodes.GetPlanDefaultModules(plan);
                foreach (var mod in ModuleCodes.Catalog)
                {
                    using var mCmd = new SqlCommand(@"
                        INSERT INTO dbo.MST_CompanyModule (CompanyId, ModuleCode, IsEnabled)
                        VALUES (@CId, @Code, @En);", conn, tx);
                    mCmd.Parameters.AddWithValue("@CId", companyId);
                    mCmd.Parameters.AddWithValue("@Code", mod.Code);
                    mCmd.Parameters.AddWithValue("@En", mod.IsCore || planMods.Contains(mod.Code) ? 1 : 0);
                    await mCmd.ExecuteNonQueryAsync();
                }

                // 3. Create First Outlet linked to CompanyId
                int outletId;
                using (var oCmd = new SqlCommand(@"
                    INSERT INTO dbo.MST_Outlet (CompanyId, OutletName, Address, Phone, Email, GSTNumber, IsActive)
                    VALUES (@CId, @OName, @Addr, @Ph, @Em, @Gst, 1);
                    SELECT SCOPE_IDENTITY();", conn, tx))
                {
                    oCmd.Parameters.AddWithValue("@CId", companyId);
                    oCmd.Parameters.AddWithValue("@OName", outletName);
                    oCmd.Parameters.AddWithValue("@Addr", string.IsNullOrWhiteSpace(req.OutletAddress) ? DBNull.Value : req.OutletAddress.Trim());
                    oCmd.Parameters.AddWithValue("@Ph", string.IsNullOrWhiteSpace(req.Phone) ? DBNull.Value : req.Phone.Trim());
                    oCmd.Parameters.AddWithValue("@Em", adminEmail);
                    oCmd.Parameters.AddWithValue("@Gst", string.IsNullOrWhiteSpace(req.GSTNumber) ? DBNull.Value : req.GSTNumber.Trim().ToUpperInvariant());
                    outletId = Convert.ToInt32(await oCmd.ExecuteScalarAsync());
                }

                // 4. Create default Main Hall floor area + T1..T4 starter tables
                int areaId;
                using (var aCmd = new SqlCommand("INSERT INTO dbo.MST_FloorArea (OutletId, AreaName) VALUES (@OId, N'Main Hall'); SELECT SCOPE_IDENTITY();", conn, tx))
                {
                    aCmd.Parameters.AddWithValue("@OId", outletId);
                    areaId = Convert.ToInt32(await aCmd.ExecuteScalarAsync());
                }
                for (int i = 1; i <= 4; i++)
                {
                    using var tCmd = new SqlCommand("INSERT INTO dbo.MST_Table (AreaId, TableNumber, Capacity, Status) VALUES (@AId, @Num, 4, N'Free');", conn, tx);
                    tCmd.Parameters.AddWithValue("@AId", areaId);
                    tCmd.Parameters.AddWithValue("@Num", $"T{i}");
                    await tCmd.ExecuteNonQueryAsync();
                }

                // 5. Create Company Admin User (RoleId = 2 Admin)
                bool hasRoleNameCol;
                using (var colChk = new SqlCommand("SELECT CASE WHEN COL_LENGTH('dbo.MST_User','RoleName') IS NOT NULL THEN 1 ELSE 0 END", conn, tx))
                {
                    hasRoleNameCol = Convert.ToInt32(await colChk.ExecuteScalarAsync()) == 1;
                }

                string userSql = hasRoleNameCol
                    ? "INSERT INTO dbo.MST_User (OutletId, RoleId, RoleName, FullName, Email, PasswordHash, IsActive) VALUES (@OId, 2, N'Admin', @Name, @Em, @Hash, 1);"
                    : "INSERT INTO dbo.MST_User (OutletId, RoleId, FullName, Email, PasswordHash, IsActive) VALUES (@OId, 2, @Name, @Em, @Hash, 1);";
                using (var uCmd = new SqlCommand(userSql, conn, tx))
                {
                    uCmd.Parameters.AddWithValue("@OId", outletId);
                    uCmd.Parameters.AddWithValue("@Name", adminName);
                    uCmd.Parameters.AddWithValue("@Em", adminEmail);
                    uCmd.Parameters.AddWithValue("@Hash", PasswordHelper.Hash(req.AdminPassword));
                    await uCmd.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                InvalidateCompanyCache(companyId);
                return ServiceResponse<int>.Ok(companyId, $"Company '{companyName}' onboarded with branch '{outletName}' and Admin login '{adminEmail}'.");
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                return ServiceResponse<int>.Fail("Failed to onboard company: " + ex.Message);
            }
        }

        public async Task<ServiceResponse<bool>> UpdateCompanyAsync(UpdateCompanyRequest req)
        {
            if (req == null || req.CompanyId <= 0 || string.IsNullOrWhiteSpace(req.CompanyName))
                return ServiceResponse<bool>.Fail("Valid company name is required.");

            if (req.CompanyId == 1 && !req.IsActive)
                return ServiceResponse<bool>.Fail("Primary platform company (#1) cannot be suspended.");

            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();
                using var cmd = new SqlCommand(@"
                    UPDATE dbo.MST_Company
                    SET CompanyName = @Name, Tagline = @Tag, GSTNumber = @Gst, Phone = @Ph, Email = @Em,
                        PlanName = @Plan, ExpiryDate = @Exp, IsActive = @Active
                    WHERE CompanyId = @Id", conn);
                cmd.Parameters.AddWithValue("@Id", req.CompanyId);
                cmd.Parameters.AddWithValue("@Name", req.CompanyName.Trim());
                cmd.Parameters.AddWithValue("@Tag", string.IsNullOrWhiteSpace(req.Tagline) ? "Enjoy Every Bite" : req.Tagline.Trim());
                cmd.Parameters.AddWithValue("@Gst", string.IsNullOrWhiteSpace(req.GSTNumber) ? DBNull.Value : req.GSTNumber.Trim().ToUpperInvariant());
                cmd.Parameters.AddWithValue("@Ph", string.IsNullOrWhiteSpace(req.Phone) ? DBNull.Value : req.Phone.Trim());
                cmd.Parameters.AddWithValue("@Em", string.IsNullOrWhiteSpace(req.Email) ? DBNull.Value : req.Email.Trim());
                cmd.Parameters.AddWithValue("@Plan", string.IsNullOrWhiteSpace(req.PlanName) ? "Enterprise" : req.PlanName.Trim());
                cmd.Parameters.AddWithValue("@Exp", (object?)req.ExpiryDate ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Active", req.IsActive ? 1 : 0);

                int affected = await cmd.ExecuteNonQueryAsync();
                if (affected == 0) return ServiceResponse<bool>.Fail("Company not found.");

                if (req.ApplyPlanModules)
                {
                    await ApplyPlanPresetAsync(req.CompanyId, string.IsNullOrWhiteSpace(req.PlanName) ? "Enterprise" : req.PlanName.Trim());
                }

                InvalidateCompanyCache(req.CompanyId);
                return ServiceResponse<bool>.Ok(true, req.ApplyPlanModules
                    ? $"Company '{req.CompanyName.Trim()}' updated & '{req.PlanName}' plan modules applied."
                    : $"Company '{req.CompanyName.Trim()}' updated.");
            }
            catch (Exception ex)
            {
                return ServiceResponse<bool>.Fail("Failed to update company: " + ex.Message);
            }
        }

        public async Task<ServiceResponse<bool>> SetCompanyModuleAsync(int companyId, string moduleCode, bool isEnabled)
        {
            if (companyId <= 0 || string.IsNullOrWhiteSpace(moduleCode))
                return ServiceResponse<bool>.Fail("Invalid company or module.");

            var def = ModuleCodes.Catalog.FirstOrDefault(m => string.Equals(m.Code, moduleCode, StringComparison.OrdinalIgnoreCase));
            if (def == null)
                return ServiceResponse<bool>.Fail("Unknown module code.");

            if (def.IsCore && !isEnabled)
                return ServiceResponse<bool>.Fail("Core POS module cannot be plugged out.");

            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();
                await EnsureSchemaAsync(conn);

                using var cmd = new SqlCommand(@"
                    IF EXISTS (SELECT 1 FROM dbo.MST_CompanyModule WHERE CompanyId = @CId AND ModuleCode = @Code)
                        UPDATE dbo.MST_CompanyModule SET IsEnabled = @En, UpdatedAt = GETDATE() WHERE CompanyId = @CId AND ModuleCode = @Code;
                    ELSE
                        INSERT INTO dbo.MST_CompanyModule (CompanyId, ModuleCode, IsEnabled) VALUES (@CId, @Code, @En);", conn);
                cmd.Parameters.AddWithValue("@CId", companyId);
                cmd.Parameters.AddWithValue("@Code", def.Code);
                cmd.Parameters.AddWithValue("@En", isEnabled ? 1 : 0);
                await cmd.ExecuteNonQueryAsync();

                InvalidateCompanyCache(companyId);
                return ServiceResponse<bool>.Ok(true, $"{def.Name} {(isEnabled ? "plugged IN" : "plugged OUT")} successfully.");
            }
            catch (Exception ex)
            {
                return ServiceResponse<bool>.Fail("Failed to toggle module: " + ex.Message);
            }
        }

        public async Task<ServiceResponse<bool>> ApplyPlanPresetAsync(int companyId, string planName)
        {
            if (companyId <= 0 || string.IsNullOrWhiteSpace(planName))
                return ServiceResponse<bool>.Fail("Invalid company or plan.");

            var planMods = ModuleCodes.GetPlanDefaultModules(planName);
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();
                await EnsureSchemaAsync(conn);
                using var tx = conn.BeginTransaction();

                using (var pCmd = new SqlCommand("UPDATE dbo.MST_Company SET PlanName = @Plan WHERE CompanyId = @CId", conn, tx))
                {
                    pCmd.Parameters.AddWithValue("@CId", companyId);
                    pCmd.Parameters.AddWithValue("@Plan", planName.Trim());
                    await pCmd.ExecuteNonQueryAsync();
                }

                foreach (var mod in ModuleCodes.Catalog)
                {
                    bool enable = mod.IsCore || planMods.Contains(mod.Code);
                    using var mCmd = new SqlCommand(@"
                        IF EXISTS (SELECT 1 FROM dbo.MST_CompanyModule WHERE CompanyId = @CId AND ModuleCode = @Code)
                            UPDATE dbo.MST_CompanyModule SET IsEnabled = @En, UpdatedAt = GETDATE() WHERE CompanyId = @CId AND ModuleCode = @Code;
                        ELSE
                            INSERT INTO dbo.MST_CompanyModule (CompanyId, ModuleCode, IsEnabled) VALUES (@CId, @Code, @En);", conn, tx);
                    mCmd.Parameters.AddWithValue("@CId", companyId);
                    mCmd.Parameters.AddWithValue("@Code", mod.Code);
                    mCmd.Parameters.AddWithValue("@En", enable ? 1 : 0);
                    await mCmd.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                InvalidateCompanyCache(companyId);
                return ServiceResponse<bool>.Ok(true, $"Applied '{planName}' plan modules.");
            }
            catch (Exception ex)
            {
                return ServiceResponse<bool>.Fail("Failed to apply plan preset: " + ex.Message);
            }
        }

        public async Task<CompanyDashboardViewModel> GetCompanyDashboardAsync(int? companyId = null, int? outletId = null, string? range = null, DateTime? fromDate = null, DateTime? toDate = null)
        {
            var today = DateTime.Today;
            int currentFyStart = today.Month >= 4 ? today.Year : today.Year - 1;
            var fyOptions = new List<(string Code, string Label, DateTime Start, DateTime End)>();
            for (int y = currentFyStart; y >= currentFyStart - 2; y--)
            {
                fyOptions.Add(($"fy_{y}", $"FY {y}-{(y + 1) % 100:D2}", new DateTime(y, 4, 1), new DateTime(y + 1, 3, 31)));
            }

            string rawRange = (range ?? "all").Trim().ToLowerInvariant();
            DateTime? resolvedFrom = fromDate?.Date;
            DateTime? resolvedTo = toDate?.Date;

            string normalizedRange;
            if (resolvedFrom.HasValue || resolvedTo.HasValue)
            {
                // If user picked a FinYear or preset whose dates match, keep the preset code; otherwise custom
                var matchedFy = fyOptions.FirstOrDefault(f => f.Code == rawRange && f.Start == resolvedFrom && f.End == resolvedTo);
                if (!string.IsNullOrEmpty(matchedFy.Code))
                    normalizedRange = matchedFy.Code;
                else if (rawRange is "today" or "7d" or "month" or "30d")
                    normalizedRange = rawRange;
                else
                    normalizedRange = "custom";
            }
            else if (rawRange.StartsWith("fy_") && rawRange.Length == 7 && int.TryParse(rawRange.Substring(3), out int fyYear))
            {
                normalizedRange = rawRange;
                resolvedFrom = new DateTime(fyYear, 4, 1);
                resolvedTo = new DateTime(fyYear + 1, 3, 31);
            }
            else
            {
                normalizedRange = rawRange switch
                {
                    "today" => "today",
                    "7d" => "7d",
                    "month" => "month",
                    "30d" => "30d",
                    _ => "all"
                };
                if (normalizedRange == "today") { resolvedFrom = today; resolvedTo = today; }
                else if (normalizedRange == "7d") { resolvedFrom = today.AddDays(-6); resolvedTo = today; }
                else if (normalizedRange == "30d") { resolvedFrom = today.AddDays(-29); resolvedTo = today; }
                else if (normalizedRange == "month") { resolvedFrom = new DateTime(today.Year, today.Month, 1); resolvedTo = today; }
            }

            var vm = new CompanyDashboardViewModel
            {
                SelectedCompanyId = companyId.HasValue && companyId.Value > 0 ? companyId.Value : null,
                SelectedOutletId = outletId.HasValue && outletId.Value > 0 ? outletId.Value : null,
                SelectedRange = normalizedRange,
                FromDate = resolvedFrom,
                ToDate = resolvedTo,
                FinYearOptions = fyOptions
            };
            using var conn = _db.GetConnection();
            await conn.OpenAsync();
            await EnsureSchemaAsync(conn);

            using var cmd = DatabaseHelper.CreateSpCommand(conn, "dbo.sp_Admin_GetCompanyDashboard", new
            {
                CompanyId = vm.SelectedCompanyId,
                OutletId = vm.SelectedOutletId,
                Range = normalizedRange,
                FromDate = resolvedFrom,
                ToDate = resolvedTo
            });
            using var r = await cmd.ExecuteReaderAsync();

            // Result Set 1: Platform KPIs
            if (await r.ReadAsync())
            {
                vm.TotalCompanies = Convert.ToInt32(r["TotalCompanies"]);
                vm.ActiveCompanies = Convert.ToInt32(r["ActiveCompanies"]);
                vm.SuspendedCompanies = Convert.ToInt32(r["SuspendedCompanies"]);
                vm.ExpiringSoonCount = Convert.ToInt32(r["ExpiringSoonCount"]);
                vm.ExpiredCount = Convert.ToInt32(r["ExpiredCount"]);
                vm.TotalOutlets = Convert.ToInt32(r["TotalOutlets"]);
                vm.TotalUsers = Convert.ToInt32(r["TotalUsers"]);
                vm.TotalOrders = Convert.ToInt32(r["TotalOrders"]);
                vm.TodayOrders = Convert.ToInt32(r["TodayOrders"]);
                vm.OpenKots = Convert.ToInt32(r["OpenKots"]);
                vm.TotalRevenue = Convert.ToDecimal(r["TotalRevenue"]);
                vm.TodayRevenue = Convert.ToDecimal(r["TodayRevenue"]);
                vm.TotalCustomers = Convert.ToInt32(r["TotalCustomers"]);
            }

            // Result Set 2: Per-Company Breakdown
            if (await r.NextResultAsync())
            {
                while (await r.ReadAsync())
                {
                    vm.Companies.Add(new CompanyDashboardRow
                    {
                        CompanyId = Convert.ToInt32(r["CompanyId"]),
                        CompanyName = r["CompanyName"]?.ToString() ?? "",
                        Tagline = r["Tagline"] == DBNull.Value ? null : r["Tagline"].ToString(),
                        PlanName = r["PlanName"]?.ToString() ?? "Enterprise",
                        ExpiryDate = r["ExpiryDate"] == DBNull.Value ? null : Convert.ToDateTime(r["ExpiryDate"]),
                        IsActive = Convert.ToBoolean(r["IsActive"]),
                        CreatedAt = Convert.ToDateTime(r["CreatedAt"]),
                        GSTNumber = r["GSTNumber"] == DBNull.Value ? null : r["GSTNumber"].ToString(),
                        Phone = r["Phone"] == DBNull.Value ? null : r["Phone"].ToString(),
                        Email = r["Email"] == DBNull.Value ? null : r["Email"].ToString(),
                        OutletCount = Convert.ToInt32(r["OutletCount"]),
                        ActiveOutletCount = Convert.ToInt32(r["ActiveOutletCount"]),
                        UserCount = Convert.ToInt32(r["UserCount"]),
                        EnabledModuleCount = Convert.ToInt32(r["EnabledModuleCount"]),
                        TotalOrders = Convert.ToInt32(r["TotalOrders"]),
                        TodayOrders = Convert.ToInt32(r["TodayOrders"]),
                        OpenOrders = Convert.ToInt32(r["OpenOrders"]),
                        TotalRevenue = Convert.ToDecimal(r["TotalRevenue"]),
                        TodayRevenue = Convert.ToDecimal(r["TodayRevenue"]),
                        CustomerCount = Convert.ToInt32(r["CustomerCount"])
                    });
                }
            }

            // Result Set 3: Plan Distribution
            if (await r.NextResultAsync())
            {
                while (await r.ReadAsync())
                {
                    vm.PlanDistribution.Add((
                        r["PlanName"]?.ToString() ?? "Enterprise",
                        Convert.ToInt32(r["CompanyCount"])
                    ));
                }
            }

            // Result Set 4: All Company Dropdown Options
            if (await r.NextResultAsync())
            {
                while (await r.ReadAsync())
                {
                    int cid = Convert.ToInt32(r["CompanyId"]);
                    string cname = r["CompanyName"]?.ToString() ?? $"Company #{cid}";
                    vm.CompanyOptions.Add((cid, cname));
                    if (vm.SelectedCompanyId == cid)
                        vm.SelectedCompanyName = cname;
                }
            }

            // Result Set 5: Outlet Dropdown Options (filtered by SelectedCompanyId if any)
            bool matchedSelectedOutlet = false;
            if (await r.NextResultAsync())
            {
                while (await r.ReadAsync())
                {
                    int oid = Convert.ToInt32(r["OutletId"]);
                    string oname = r["OutletName"]?.ToString() ?? $"Outlet #{oid}";
                    int ocid = Convert.ToInt32(r["CompanyId"]);
                    string ocname = r["CompanyName"]?.ToString() ?? $"Company #{ocid}";
                    vm.OutletOptions.Add((oid, oname, ocid, ocname));
                    if (vm.SelectedOutletId == oid)
                    {
                        vm.SelectedOutletName = oname;
                        matchedSelectedOutlet = true;
                        if (!vm.SelectedCompanyId.HasValue)
                            vm.SelectedCompanyName = ocname;
                    }
                }
            }
            if (vm.SelectedOutletId.HasValue && !matchedSelectedOutlet)
            {
                vm.SelectedOutletId = null;
                vm.SelectedOutletName = null;
            }

            return vm;
        }

        public async Task<object> GetCompanyDashboardDrilldownAsync(string metric, int? companyId = null, int? outletId = null, string? range = null, DateTime? fromDate = null, DateTime? toDate = null)
        {
            string m = (metric ?? "companies").Trim().ToLowerInvariant();
            int? scopedCompanyId = companyId.HasValue && companyId.Value > 0 ? companyId.Value : null;
            int? scopedOutletId = outletId.HasValue && outletId.Value > 0 ? outletId.Value : null;
            string normalizedRange = (range ?? "all").Trim().ToLowerInvariant();

            using var conn = _db.GetConnection();
            await conn.OpenAsync();
            await EnsureSchemaAsync(conn);

            using var cmd = DatabaseHelper.CreateSpCommand(conn, "dbo.sp_Admin_GetCompanyDashboardDrilldown", new
            {
                Metric = m,
                CompanyId = scopedCompanyId,
                OutletId = scopedOutletId,
                Range = normalizedRange,
                FromDate = fromDate?.Date,
                ToDate = toDate?.Date
            });

            using var r = await cmd.ExecuteReaderAsync();

            if (m == "companies")
            {
                var rows = new List<object>();
                while (await r.ReadAsync())
                {
                    rows.Add(new
                    {
                        companyId = Convert.ToInt32(r["CompanyId"]),
                        companyName = r["CompanyName"]?.ToString() ?? "",
                        planName = r["PlanName"]?.ToString() ?? "Enterprise",
                        status = r["Status"]?.ToString() ?? "Active",
                        expiry = r["ExpiryDate"] == DBNull.Value ? "No expiry" : Convert.ToDateTime(r["ExpiryDate"]).ToString("dd MMM yyyy"),
                        branches = Convert.ToInt32(r["Branches"]),
                        users = Convert.ToInt32(r["Users"]),
                        modules = Convert.ToInt32(r["Modules"])
                    });
                }
                return new { metric = m, rows };
            }

            if (m == "branches")
            {
                var branches = new List<object>();
                while (await r.ReadAsync())
                {
                    branches.Add(new
                    {
                        outletId = Convert.ToInt32(r["OutletId"]),
                        outletName = r["OutletName"]?.ToString() ?? "",
                        companyName = r["CompanyName"]?.ToString() ?? "",
                        address = r["Address"]?.ToString() ?? "—",
                        phone = r["Phone"]?.ToString() ?? "—",
                        status = r["Status"]?.ToString() ?? "Active"
                    });
                }
                var users = new List<object>();
                if (await r.NextResultAsync())
                {
                    while (await r.ReadAsync())
                    {
                        users.Add(new
                        {
                            userId = Convert.ToInt32(r["UserId"]),
                            fullName = r["FullName"]?.ToString() ?? "",
                            email = r["Email"]?.ToString() ?? "",
                            roleName = r["RoleName"]?.ToString() ?? "",
                            outletName = r["OutletName"]?.ToString() ?? "",
                            companyName = r["CompanyName"]?.ToString() ?? ""
                        });
                    }
                }
                return new { metric = m, branches, users };
            }

            // revenue or today
            var orders = new List<object>();
            while (await r.ReadAsync())
            {
                orders.Add(new
                {
                    orderNo = r["OrderNo"]?.ToString() ?? "",
                    companyName = r["CompanyName"]?.ToString() ?? "",
                    outletName = r["OutletName"]?.ToString() ?? "",
                    orderType = r["OrderType"]?.ToString() ?? "DineIn",
                    customerName = r["CustomerName"]?.ToString() ?? "Walk-in",
                    totalAmount = Convert.ToDecimal(r["TotalAmount"]),
                    paymentMode = m == "revenue" ? (r["PaymentMode"]?.ToString() ?? "—") : "",
                    status = r["Status"]?.ToString() ?? "Open",
                    createdAt = r["CreatedAt"] == DBNull.Value ? "" : Convert.ToDateTime(r["CreatedAt"]).ToString("dd MMM yyyy, hh:mm tt")
                });
            }
            return new { metric = m, rows = orders };
        }

        public async Task<List<object>> SearchCompanyOutletsAsync(int companyId, string? query = null)
        {
            if (companyId <= 0) companyId = 1;
            string q = (query ?? "").Trim();
            var outlets = new List<object>();

            using var conn = _db.GetConnection();
            await conn.OpenAsync();
            await EnsureSchemaAsync(conn);

            using var cmd = new SqlCommand(@"
                SELECT o.OutletId, o.OutletName, ISNULL(o.Address, N'') AS Address
                FROM dbo.MST_Outlet o
                WHERE ISNULL(o.CompanyId, 1) = @CId
                  AND ISNULL(o.IsActive, 1) = 1
                  AND (
                      @Q = N''
                      OR ISNULL(o.OutletName, N'') LIKE N'%' + @Q + N'%'
                      OR ISNULL(o.Address, N'') LIKE N'%' + @Q + N'%'
                      OR CAST(o.OutletId AS NVARCHAR(10)) = REPLACE(@Q, N'#', N'')
                  )
                ORDER BY o.OutletId ASC", conn);
            cmd.Parameters.AddWithValue("@CId", companyId);
            cmd.Parameters.AddWithValue("@Q", q);

            using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                outlets.Add(new
                {
                    outletId = Convert.ToInt32(r["OutletId"]),
                    outletName = r["OutletName"]?.ToString() ?? $"Outlet #{r["OutletId"]}",
                    address = r["Address"]?.ToString() ?? ""
                });
            }

            return outlets;
        }
    }
}
