using System.ComponentModel.DataAnnotations;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.IdentityModel.Tokens;
using SharvayaPetPooja.Helpers;

namespace SharvayaPetPooja.Controllers.Api
{
    [Route("api/v1/auth")]
    public class AuthApiController : ApiBaseController
    {
        private readonly DatabaseHelper _db;
        private readonly IConfiguration _config;

        public AuthApiController(DatabaseHelper db, IConfiguration config)
        {
            _db = db;
            _config = config;
        }

        public class ApiLoginRequest
        {
            [Required]
            public string Email { get; set; } = string.Empty;

            [Required]
            public string Password { get; set; } = string.Empty;
        }

        [HttpPost("login")]
        [AllowAnonymous]
        public async Task<IActionResult> Login([FromBody] ApiLoginRequest request)
        {
            if (!ModelState.IsValid)
                return BadRequest(new { success = false, message = "Email/username and password are required." });

            using var conn = _db.GetConnection();
            await conn.OpenAsync();

            var identifier = request.Email.Trim();
            var hash = PasswordHelper.Hash(request.Password);

            using var cmd = new SqlCommand(
                @"SELECT u.UserId, u.FullName, u.Email, u.OutletId, r.RoleName
                  FROM MST_User u
                  INNER JOIN MST_Role r ON u.RoleId = r.RoleId
                  WHERE (u.Email = @Id
                         OR u.FullName = @Id
                         OR (@Id = 'admin' AND u.Email = 'admin@sharvaya.com')
                         OR (@Id = 'cashier' AND u.Email = 'cashier@sharvaya.com')
                         OR (@Id = 'chef' AND u.Email = 'chef@sharvaya.com'))
                    AND u.PasswordHash = @Hash
                    AND u.IsActive = 1", conn);

            cmd.Parameters.AddWithValue("@Id", identifier);
            cmd.Parameters.AddWithValue("@Hash", hash);

            using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
                return Unauthorized(new { success = false, message = "Invalid credentials or inactive account." });

            var userId = reader["UserId"].ToString()!;
            var fullName = reader["FullName"].ToString()!;
            var email = reader["Email"].ToString()!;
            var role = reader["RoleName"].ToString()!;
            var outletId = reader["OutletId"].ToString()!;

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, userId),
                new(ClaimTypes.Name, fullName),
                new(ClaimTypes.Email, email),
                new(ClaimTypes.Role, role),
                new("OutletId", outletId)
            };

            var jwtKey = _config["Jwt:Key"] ?? "SharvayaPetPooja_SuperSecret_JWT_Key_2026_ChangeInProd!";
            var jwtIssuer = _config["Jwt:Issuer"] ?? "SharvayaPetPooja";
            var jwtAudience = _config["Jwt:Audience"] ?? "SharvayaPetPoojaClients";
            var expiryHours = int.TryParse(_config["Jwt:ExpiryHours"], out var h) ? h : 24;

            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
            var expiresAt = DateTime.UtcNow.AddHours(expiryHours);

            var token = new JwtSecurityToken(
                issuer: jwtIssuer,
                audience: jwtAudience,
                claims: claims,
                expires: expiresAt,
                signingCredentials: creds);

            return Ok(new
            {
                success = true,
                token = new JwtSecurityTokenHandler().WriteToken(token),
                expiresAt,
                user = new
                {
                    userId = int.Parse(userId),
                    fullName,
                    email,
                    role,
                    outletId = int.Parse(outletId)
                }
            });
        }

        [HttpGet("me")]
        public IActionResult Me()
        {
            return Ok(new
            {
                success = true,
                user = new
                {
                    userId = GetUserId(),
                    fullName = GetUserName(),
                    email = User.FindFirst(ClaimTypes.Email)?.Value,
                    role = User.FindFirst(ClaimTypes.Role)?.Value,
                    outletId = GetOutletId()
                }
            });
        }
    }
}
