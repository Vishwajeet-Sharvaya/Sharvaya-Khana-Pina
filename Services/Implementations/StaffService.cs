using Microsoft.Data.SqlClient;
using SharvayaPetPooja.Common;
using SharvayaPetPooja.Helpers;
using SharvayaPetPooja.Models;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Services.Implementations
{
    public class StaffService : IStaffService
    {
        private readonly DatabaseHelper _db;
        private readonly ILogger<StaffService> _logger;

        public StaffService(DatabaseHelper db, ILogger<StaffService> logger)
        {
            _db = db;
            _logger = logger;
        }

        public async Task<ServiceResponse<List<Employee>>> GetStaffListAsync(int outletId, string? search = null, int? roleId = null, bool? activeOnly = null)
        {
            var staff = new List<Employee>();
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();

                var query = @"SELECT e.EmpId, e.OutletId, e.Name, e.Phone, e.Email, e.Salary, e.JoinDate, e.IsActive, ISNULL(r.RoleName, '—') AS RoleName, e.RoleId
                              FROM MST_Employee e 
                              LEFT JOIN MST_Role r ON e.RoleId = r.RoleId
                              WHERE e.OutletId = @OId";

                if (!string.IsNullOrWhiteSpace(search))
                    query += " AND (e.Name LIKE @Search OR e.Phone LIKE @Search OR e.Email LIKE @Search)";
                if (roleId.HasValue && roleId.Value > 0)
                    query += " AND e.RoleId = @RoleId";
                if (activeOnly.HasValue && activeOnly.Value)
                    query += " AND e.IsActive = 1";

                query += " ORDER BY e.IsActive DESC, e.Name ASC";

                using var cmd = new SqlCommand(query, conn);
                cmd.Parameters.AddWithValue("@OId", outletId);
                if (!string.IsNullOrWhiteSpace(search)) cmd.Parameters.AddWithValue("@Search", $"%{search.Trim()}%");
                if (roleId.HasValue && roleId.Value > 0) cmd.Parameters.AddWithValue("@RoleId", roleId.Value);

                using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                {
                    staff.Add(new Employee
                    {
                        EmpId = (int)r["EmpId"],
                        OutletId = (int)r["OutletId"],
                        Name = r["Name"].ToString()!,
                        Phone = r["Phone"] == DBNull.Value ? null : r["Phone"].ToString(),
                        Email = r["Email"] == DBNull.Value ? null : r["Email"].ToString(),
                        RoleId = r["RoleId"] == DBNull.Value ? null : (int)r["RoleId"],
                        RoleName = r["RoleName"].ToString()!,
                        Salary = (decimal)r["Salary"],
                        JoinDate = r["JoinDate"] == DBNull.Value ? null : (DateTime)r["JoinDate"],
                        IsActive = (bool)r["IsActive"]
                    });
                }

                return ServiceResponse<List<Employee>>.Ok(staff);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching staff list for outlet {OutletId}", outletId);
                return ServiceResponse<List<Employee>>.Fail("Failed to retrieve staff directory: " + ex.Message);
            }
        }

        public async Task<ServiceResponse<List<(int Id, string Name)>>> GetRolesAsync()
        {
            var roles = new List<(int Id, string Name)>();
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();

                using var cmd = new SqlCommand("SELECT RoleId, RoleName FROM MST_Role ORDER BY RoleName", conn);
                using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                {
                    roles.Add(((int)r["RoleId"], r["RoleName"].ToString()!));
                }

                return ServiceResponse<List<(int Id, string Name)>>.Ok(roles);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching roles");
                return ServiceResponse<List<(int Id, string Name)>>.Fail("Failed to load roles: " + ex.Message);
            }
        }

        public async Task<ServiceResponse> CreateStaffAsync(Employee model, int outletId)
        {
            if (string.IsNullOrWhiteSpace(model.Name))
                return ServiceResponse.FailureResult("Staff full name is required.");

            if (model.Salary < 0)
                return ServiceResponse.FailureResult("Salary cannot be negative.");

            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();

                var query = @"INSERT INTO MST_Employee (OutletId, Name, Phone, Email, RoleId, Salary, JoinDate, IsActive)
                              VALUES (@OId, @N, @Ph, @Em, @R, @S, @J, 1)";
                using var cmd = new SqlCommand(query, conn);
                cmd.Parameters.AddWithValue("@OId", outletId);
                cmd.Parameters.AddWithValue("@N", model.Name.Trim());
                cmd.Parameters.AddWithValue("@Ph", (object?)model.Phone?.Trim() ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Em", (object?)model.Email?.Trim() ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@R", (object?)model.RoleId ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@S", model.Salary);
                cmd.Parameters.AddWithValue("@J", (object?)model.JoinDate ?? DateTime.Today);

                await cmd.ExecuteNonQueryAsync();
                return ServiceResponse.SuccessResult($"Employee '{model.Name}' registered successfully.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating employee {Name}", model.Name);
                return ServiceResponse.FailureResult("Failed to register employee: " + ex.Message);
            }
        }

        public async Task<ServiceResponse> UpdateStaffAsync(Employee model, int outletId)
        {
            if (model == null || model.EmpId <= 0)
                return ServiceResponse.FailureResult("Invalid employee record.");

            if (string.IsNullOrWhiteSpace(model.Name))
                return ServiceResponse.FailureResult("Staff full name is required.");

            if (model.Salary < 0)
                return ServiceResponse.FailureResult("Salary cannot be negative.");

            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();

                var query = @"UPDATE MST_Employee
                              SET Name = @N, Phone = @Ph, Email = @Em, RoleId = @R, Salary = @S, JoinDate = @J
                              WHERE EmpId = @Id AND OutletId = @OId";
                using var cmd = new SqlCommand(query, conn);
                cmd.Parameters.AddWithValue("@Id", model.EmpId);
                cmd.Parameters.AddWithValue("@OId", outletId);
                cmd.Parameters.AddWithValue("@N", model.Name.Trim());
                cmd.Parameters.AddWithValue("@Ph", string.IsNullOrWhiteSpace(model.Phone) ? DBNull.Value : model.Phone.Trim());
                cmd.Parameters.AddWithValue("@Em", string.IsNullOrWhiteSpace(model.Email) ? DBNull.Value : model.Email.Trim());
                cmd.Parameters.AddWithValue("@R", model.RoleId.HasValue && model.RoleId.Value > 0 ? (object)model.RoleId.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@S", model.Salary);
                cmd.Parameters.AddWithValue("@J", (object?)model.JoinDate ?? DBNull.Value);

                var affected = await cmd.ExecuteNonQueryAsync();
                if (affected == 0)
                    return ServiceResponse.FailureResult("Employee record not found.");

                return ServiceResponse.SuccessResult($"Employee '{model.Name.Trim()}' updated successfully.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating employee {EmpId}", model.EmpId);
                return ServiceResponse.FailureResult("Failed to update employee: " + ex.Message);
            }
        }

        public async Task<ServiceResponse> ToggleStatusAsync(int empId, int outletId)
        {
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();

                var query = "UPDATE MST_Employee SET IsActive = CASE WHEN IsActive = 1 THEN 0 ELSE 1 END WHERE EmpId = @Id AND OutletId = @OId";
                using var cmd = new SqlCommand(query, conn);
                cmd.Parameters.AddWithValue("@Id", empId);
                cmd.Parameters.AddWithValue("@OId", outletId);

                var affected = await cmd.ExecuteNonQueryAsync();
                if (affected > 0)
                    return ServiceResponse.SuccessResult("Staff status toggled successfully.");
                return ServiceResponse.FailureResult("Staff record not found.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error toggling staff status for EmpId {EmpId}", empId);
                return ServiceResponse.FailureResult("Failed to update status: " + ex.Message);
            }
        }
    }
}
