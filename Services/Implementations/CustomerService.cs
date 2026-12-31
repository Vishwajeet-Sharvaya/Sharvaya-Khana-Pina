using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using SharvayaPetPooja.Helpers;
using SharvayaPetPooja.Models;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Services.Implementations
{
    /// <summary>
    /// Customer & loyalty service backed by Stored Procedures.
    /// </summary>
    public class CustomerService : ICustomerService
    {
        private readonly DatabaseHelper _db;
        public CustomerService(DatabaseHelper db) => _db = db;

        public Task<List<Customer>> GetCustomersAsync(int outletId, string? search, string? sort)
        {
            return _db.QuerySpAsync("dbo.sp_Customer_GetList", r => new Customer
            {
                CustomerId = (int)r["CustomerId"],
                Name = r["Name"].ToString()!,
                Phone = r["Phone"] == DBNull.Value ? null : r["Phone"].ToString(),
                Email = r["Email"] == DBNull.Value ? null : r["Email"].ToString(),
                DOB = r["DOB"] == DBNull.Value ? null : (DateTime)r["DOB"],
                Anniversary = r["Anniversary"] == DBNull.Value ? null : (DateTime)r["Anniversary"],
                TotalVisits = (int)r["TotalVisits"],
                TotalSpend = (decimal)r["TotalSpend"],
                LoyaltyPoints = (decimal)r["LoyaltyPoints"],
                CreatedAt = (DateTime)r["CreatedAt"]
            }, new { OutletId = outletId, Search = search, Sort = sort });
        }

        public Task<int> CreateCustomerAsync(int outletId, Customer model)
        {
            return _db.ExecuteSpScalarAsync<int>("dbo.sp_Customer_Create", new
            {
                OutletId = outletId,
                model.Name,
                model.Phone,
                model.Email,
                model.DOB,
                model.Anniversary
            });
        }

        public async Task<(bool Success, string Message, int CustomerId)> SaveCustomerAsync(int outletId, Customer model)
        {
            if (model == null || string.IsNullOrWhiteSpace(model.Name))
                return (false, "Customer name is required.", 0);

            string name = model.Name.Trim();
            string? phone = string.IsNullOrWhiteSpace(model.Phone) ? null : model.Phone.Trim();
            string? email = string.IsNullOrWhiteSpace(model.Email) ? null : model.Email.Trim();

            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();

                if (!string.IsNullOrEmpty(phone))
                {
                    using var dupCmd = new SqlCommand(
                        "SELECT COUNT(1) FROM dbo.MST_Customer WHERE OutletId = @OId AND Phone = @Ph AND CustomerId <> @Id", conn);
                    dupCmd.Parameters.AddWithValue("@OId", outletId);
                    dupCmd.Parameters.AddWithValue("@Ph", phone);
                    dupCmd.Parameters.AddWithValue("@Id", model.CustomerId);
                    if (Convert.ToInt32(await dupCmd.ExecuteScalarAsync()) > 0)
                        return (false, $"Another customer already uses mobile number '{phone}'.", 0);
                }

                if (model.CustomerId > 0)
                {
                    using var updCmd = new SqlCommand(@"
                        UPDATE dbo.MST_Customer
                        SET Name = @Name, Phone = @Phone, Email = @Email, DOB = @DOB, Anniversary = @Anniversary
                        WHERE CustomerId = @Id AND OutletId = @OId", conn);
                    updCmd.Parameters.AddWithValue("@Id", model.CustomerId);
                    updCmd.Parameters.AddWithValue("@OId", outletId);
                    updCmd.Parameters.AddWithValue("@Name", name);
                    updCmd.Parameters.AddWithValue("@Phone", (object?)phone ?? DBNull.Value);
                    updCmd.Parameters.AddWithValue("@Email", (object?)email ?? DBNull.Value);
                    updCmd.Parameters.AddWithValue("@DOB", (object?)model.DOB ?? DBNull.Value);
                    updCmd.Parameters.AddWithValue("@Anniversary", (object?)model.Anniversary ?? DBNull.Value);

                    int affected = await updCmd.ExecuteNonQueryAsync();
                    if (affected == 0)
                        return (false, "Customer record not found.", 0);

                    return (true, $"Customer '{name}' updated successfully.", model.CustomerId);
                }
                else
                {
                    model.Name = name;
                    model.Phone = phone;
                    model.Email = email;
                    int newId = await CreateCustomerAsync(outletId, model);
                    return (true, $"Customer '{name}' added successfully.", newId);
                }
            }
            catch (Exception ex)
            {
                return (false, "Failed to save customer: " + ex.Message, 0);
            }
        }

        public Task<List<object>> SearchQuickAsync(int outletId, string? query)
        {
            return _db.QuerySpAsync<object>("dbo.sp_Customer_SearchQuick", r => new
            {
                customerId = (int)r["CustomerId"],
                name = r["Name"]?.ToString() ?? "",
                phone = r["Phone"]?.ToString() ?? "",
                email = r["Email"]?.ToString() ?? "",
                totalVisits = Convert.ToInt32(r["TotalVisits"]),
                loyaltyPoints = Convert.ToDecimal(r["LoyaltyPoints"])
            }, new { OutletId = outletId, Query = query });
        }

        public async Task<CustomerReviewsViewModel> GetOutletReviewsAsync(int outletId, string? source = null, int? rating = null, string? search = null)
        {
            var vm = new CustomerReviewsViewModel
            {
                OutletId = outletId,
                SourceFilter = source,
                RatingFilter = rating,
                Search = search
            };

            using var conn = _db.GetConnection();
            await conn.OpenAsync();

            using (var cmdOut = new SqlCommand("SELECT TOP 1 OutletName FROM dbo.MST_Outlet WHERE OutletId = @OId", conn))
            {
                cmdOut.Parameters.AddWithValue("@OId", outletId);
                var nm = await cmdOut.ExecuteScalarAsync();
                if (nm != null && nm != DBNull.Value) vm.OutletName = nm.ToString()!;
            }

            // KPI totals for the active outlet (unfiltered)
            using (var cmdKpi = new SqlCommand(@"
                SELECT COUNT(*) AS TotalCnt,
                       ISNULL(AVG(CAST(Rating AS FLOAT)), 0) AS AvgRating,
                       ISNULL(SUM(CASE WHEN Rating >= 4 THEN 1 ELSE 0 END), 0) AS PosCnt,
                       ISNULL(SUM(CASE WHEN Rating <= 3 THEN 1 ELSE 0 END), 0) AS AttCnt
                FROM dbo.CustomerFeedback
                WHERE OutletId = @OId", conn))
            {
                cmdKpi.Parameters.AddWithValue("@OId", outletId);
                using var rk = await cmdKpi.ExecuteReaderAsync();
                if (await rk.ReadAsync())
                {
                    vm.TotalReviews = Convert.ToInt32(rk["TotalCnt"]);
                    vm.AverageRating = Math.Round(Convert.ToDouble(rk["AvgRating"]), 1);
                    vm.PositiveCount = Convert.ToInt32(rk["PosCnt"]);
                    vm.NeedsAttentionCount = Convert.ToInt32(rk["AttCnt"]);
                }
            }

            // Filtered outlet-wise list via company-standard CustomerReviewList SP
            using var cmd = new SqlCommand("dbo.CustomerReviewList", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@pkID", 0L);
            cmd.Parameters.AddWithValue("@OutletId", outletId);
            cmd.Parameters.AddWithValue("@Source", (object?)source ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Rating", rating.HasValue && rating.Value > 0 ? rating.Value : DBNull.Value);
            cmd.Parameters.AddWithValue("@SearchKey", (object?)search ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@PageNo", 1);
            cmd.Parameters.AddWithValue("@PageSize", 100);
            var totalOut = new SqlParameter("@TotalCount", SqlDbType.Int) { Direction = ParameterDirection.Output };
            cmd.Parameters.Add(totalOut);

            using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                vm.Reviews.Add(new CustomerReview
                {
                    FeedbackId = Convert.ToInt32(r["pkID"]),
                    CompanyId = Convert.ToInt32(r["CompanyId"]),
                    OutletId = Convert.ToInt32(r["OutletId"]),
                    OutletName = r["OutletName"]?.ToString() ?? vm.OutletName,
                    CustomerId = r["CustomerId"] == DBNull.Value ? null : Convert.ToInt32(r["CustomerId"]),
                    OrderId = r["OrderId"] == DBNull.Value ? null : Convert.ToInt32(r["OrderId"]),
                    CustomerName = r["CustomerName"]?.ToString() ?? "Guest",
                    Rating = Convert.ToInt32(r["Rating"]),
                    Comment = r["Comment"]?.ToString() ?? string.Empty,
                    Source = r["Source"]?.ToString() ?? "Dine-In",
                    AdminReply = r["AdminReply"] == DBNull.Value ? null : r["AdminReply"].ToString(),
                    RepliedAt = r["RepliedAt"] == DBNull.Value ? null : Convert.ToDateTime(r["RepliedAt"]),
                    CreatedAt = Convert.ToDateTime(r["CreatedAt"])
                });
            }

            return vm;
        }

        public async Task<(bool Success, string Message)> AddReviewAsync(int companyId, int outletId, string customerName, int rating, string comment, string source, int? orderId = null, string? loginUserId = null)
        {
            using var conn = _db.GetConnection();
            await conn.OpenAsync();
            using var cmd = new SqlCommand("dbo.CustomerReview_INS_UPD", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@pkID", 0L);
            cmd.Parameters.AddWithValue("@CompanyId", companyId);
            cmd.Parameters.AddWithValue("@OutletId", outletId);
            cmd.Parameters.AddWithValue("@OrderId", (object?)orderId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@CustomerName", customerName);
            cmd.Parameters.AddWithValue("@Rating", Math.Clamp(rating, 1, 5));
            cmd.Parameters.AddWithValue("@Comment", comment ?? string.Empty);
            cmd.Parameters.AddWithValue("@Source", string.IsNullOrWhiteSpace(source) ? "Dine-In" : source);
            cmd.Parameters.AddWithValue("@LoginUserID", (object?)loginUserId ?? DBNull.Value);
            var codeParam = new SqlParameter("@ReturnCode", SqlDbType.Int) { Direction = ParameterDirection.Output };
            var msgParam = new SqlParameter("@ReturnMsg", SqlDbType.NVarChar, 255) { Direction = ParameterDirection.Output };
            cmd.Parameters.Add(codeParam);
            cmd.Parameters.Add(msgParam);

            await cmd.ExecuteNonQueryAsync();
            int code = codeParam.Value != DBNull.Value ? Convert.ToInt32(codeParam.Value) : 0;
            return (code > 0, msgParam.Value?.ToString() ?? "Review saved.");
        }

        public async Task<(bool Success, string Message)> ReplyToReviewAsync(int outletId, int feedbackId, string reply, string? loginUserId = null)
        {
            using var conn = _db.GetConnection();
            await conn.OpenAsync();
            using var cmd = new SqlCommand("dbo.CustomerReview_INS_UPD", conn) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@pkID", (long)feedbackId);
            cmd.Parameters.AddWithValue("@OutletId", outletId);
            cmd.Parameters.AddWithValue("@AdminReply", reply);
            cmd.Parameters.AddWithValue("@LoginUserID", (object?)loginUserId ?? DBNull.Value);
            var codeParam = new SqlParameter("@ReturnCode", SqlDbType.Int) { Direction = ParameterDirection.Output };
            var msgParam = new SqlParameter("@ReturnMsg", SqlDbType.NVarChar, 255) { Direction = ParameterDirection.Output };
            cmd.Parameters.Add(codeParam);
            cmd.Parameters.Add(msgParam);

            await cmd.ExecuteNonQueryAsync();
            int code = codeParam.Value != DBNull.Value ? Convert.ToInt32(codeParam.Value) : 0;
            return (code > 0, msgParam.Value?.ToString() ?? "Reply saved.");
        }
    }
}
