using System;
using System.Collections.Generic;
using System.Data;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace SharvayaPetPooja.Helpers
{
    /// <summary>
    /// Centralized SQL Server connection and Stored Procedure execution helper.
    /// Keeps data access clean, parameterized, and boilerplate-free across all services.
    /// </summary>
    public class DatabaseHelper
    {
        private readonly string _connectionString;

        public DatabaseHelper(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
        }

        public SqlConnection GetConnection() => new SqlConnection(_connectionString);

        /// <summary>
        /// Creates a SqlCommand configured for CommandType.StoredProcedure with optional parameters.
        /// </summary>
        public static SqlCommand CreateSpCommand(SqlConnection conn, string spName, object? parameters = null, SqlTransaction? tx = null)
        {
            var cmd = tx == null ? new SqlCommand(spName, conn) : new SqlCommand(spName, conn, tx);
            cmd.CommandType = CommandType.StoredProcedure;
            AddParameters(cmd, parameters);
            return cmd;
        }

        /// <summary>
        /// Executes a non-query Stored Procedure and returns affected rows.
        /// </summary>
        public async Task<int> ExecuteSpNonQueryAsync(string spName, object? parameters = null)
        {
            using var conn = GetConnection();
            await conn.OpenAsync();
            using var cmd = CreateSpCommand(conn, spName, parameters);
            return await cmd.ExecuteNonQueryAsync();
        }

        /// <summary>
        /// Executes a Stored Procedure and returns the first column of the first row.
        /// </summary>
        public async Task<T?> ExecuteSpScalarAsync<T>(string spName, object? parameters = null)
        {
            using var conn = GetConnection();
            await conn.OpenAsync();
            using var cmd = CreateSpCommand(conn, spName, parameters);
            var val = await cmd.ExecuteScalarAsync();
            if (val == null || val == DBNull.Value) return default;
            var targetType = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
            return (T)Convert.ChangeType(val, targetType);
        }

        /// <summary>
        /// Executes a Stored Procedure and maps each row to T using a custom mapper.
        /// </summary>
        public async Task<List<T>> QuerySpAsync<T>(string spName, Func<SqlDataReader, T> map, object? parameters = null)
        {
            var list = new List<T>();
            using var conn = GetConnection();
            await conn.OpenAsync();
            using var cmd = CreateSpCommand(conn, spName, parameters);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                list.Add(map(reader));
            return list;
        }

        /// <summary>
        /// Executes a Stored Procedure and returns the first mapped row or default.
        /// </summary>
        public async Task<T?> QuerySpFirstOrDefaultAsync<T>(string spName, Func<SqlDataReader, T> map, object? parameters = null)
        {
            using var conn = GetConnection();
            await conn.OpenAsync();
            using var cmd = CreateSpCommand(conn, spName, parameters);
            using var reader = await cmd.ExecuteReaderAsync();
            return await reader.ReadAsync() ? map(reader) : default;
        }

        private static void AddParameters(SqlCommand cmd, object? parameters)
        {
            if (parameters == null) return;
            foreach (PropertyInfo prop in parameters.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                var val = prop.GetValue(parameters);
                cmd.Parameters.AddWithValue("@" + prop.Name, val ?? DBNull.Value);
            }
        }
    }
}
