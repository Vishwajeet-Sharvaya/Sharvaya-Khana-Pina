using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SharvayaPetPooja.Helpers;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Controllers
{
    [Authorize]
    [RequireModule(SharvayaPetPooja.Models.ModuleCodes.QrMenu)]
    public class QrManagementController : Controller
    {
        private static readonly string[] AllowedLogoExtensions = { ".png", ".jpg", ".jpeg", ".webp", ".svg" };
        private readonly IQrMenuService _qrService;
        private readonly IWebHostEnvironment _env;

        public QrManagementController(IQrMenuService qrService, IWebHostEnvironment env)
        {
            _qrService = qrService;
            _env = env;
        }

        private string GetDetectedLanBaseUrl()
        {
            try
            {
                var ip = Dns.GetHostEntry(Dns.GetHostName())
                    .AddressList
                    .FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a));
                if (ip != null)
                {
                    // Use plain HTTP on port 5250 for LAN Wi-Fi phones so self-signed dev HTTPS certs never block scanning
                    return $"http://{ip}:5250";
                }
            }
            catch { }
            return $"{Request.Scheme}://{Request.Host}";
        }

        private static bool IsStaleDevHttpsLanUrl(Uri uri)
        {
            if (uri.Port != 7042) return false;
            var host = uri.Host;
            return host.StartsWith("192.168.", StringComparison.Ordinal)
                || host.StartsWith("10.", StringComparison.Ordinal)
                || host.StartsWith("172.", StringComparison.Ordinal);
        }

        private string GetBaseUrl()
        {
            var custom = Request.Cookies["qr_base_url"];
            if (!string.IsNullOrWhiteSpace(custom) &&
                Uri.TryCreate(custom.Trim(), UriKind.Absolute, out var customUri) &&
                !IsStaleDevHttpsLanUrl(customUri))
            {
                return custom.Trim().TrimEnd('/');
            }

            if (Request.Host.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
                Request.Host.Host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase))
            {
                var envPublic = Environment.GetEnvironmentVariable("QR_PUBLIC_URL");
                if (!string.IsNullOrWhiteSpace(envPublic) && Uri.TryCreate(envPublic.Trim(), UriKind.Absolute, out _))
                    return envPublic.Trim().TrimEnd('/');

                return GetDetectedLanBaseUrl();
            }

            return $"{Request.Scheme}://{Request.Host}";
        }
        private int GetOutletId() => OutletContextHelper.GetActiveOutletId(HttpContext);
        private int GetUserId() => int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var u) ? u : 1;

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            int outletId = GetOutletId();
            var tablesRes = await _qrService.GetAdminQrTablesAsync(outletId, GetBaseUrl());
            var pendingRes = await _qrService.GetPendingQrRequestsAsync(outletId);
            var designRes = await _qrService.GetQrDesignAsync(outletId);
            var tableDesignsRes = await _qrService.GetTableQrDesignsAsync(outletId);
            ViewBag.PendingRequests = pendingRes.Data ?? new();
            ViewBag.QrDesign = designRes.Data ?? new SharvayaPetPooja.Models.DTOs.QrDesignSettingsDto();
            ViewBag.TableDesigns = tableDesignsRes.Data ?? new Dictionary<int, SharvayaPetPooja.Models.DTOs.QrDesignSettingsDto>();
            ViewBag.QrBaseUrl = GetBaseUrl();
            ViewBag.DetectedLanUrl = GetDetectedLanBaseUrl();
            return View(tablesRes.Data ?? new());
        }

        [HttpPost, ValidateAntiForgeryToken]
        public IActionResult SetQrBaseUrl(string? baseUrl)
        {
            if (string.IsNullOrWhiteSpace(baseUrl))
            {
                Response.Cookies.Delete("qr_base_url");
                return Json(new { success = true, baseUrl = GetBaseUrl(), message = "Reset to automatic LAN/Host URL." });
            }
            var clean = baseUrl.Trim().TrimEnd('/');
            if (!Uri.TryCreate(clean, UriKind.Absolute, out _))
                return Json(new { success = false, message = "Please enter a valid URL starting with http:// or https://" });

            Response.Cookies.Append("qr_base_url", clean, new CookieOptions { Expires = DateTimeOffset.UtcNow.AddDays(30), HttpOnly = false, SameSite = SameSiteMode.Lax });
            return Json(new { success = true, baseUrl = clean, message = "QR Base URL updated! All QR codes now point to " + clean });
        }

        private static List<string> BuildQrMatrixRows(string qrUrl)
        {
            using var gen = new QRCoder.QRCodeGenerator();
            using var data = gen.CreateQrCode(qrUrl, QRCoder.QRCodeGenerator.ECCLevel.H);
            int fullSize = data.ModuleMatrix.Count;

            // Trim QRCoder's built-in 4-module blank quiet zone so (0,0) aligns exactly with the 7x7 finder eye
            int minIdx = fullSize, maxIdx = -1;
            for (int r = 0; r < fullSize; r++)
            {
                for (int c = 0; c < fullSize; c++)
                {
                    if (data.ModuleMatrix[r][c])
                    {
                        if (r < minIdx) minIdx = r;
                        if (c < minIdx) minIdx = c;
                        if (r > maxIdx) maxIdx = r;
                        if (c > maxIdx) maxIdx = c;
                    }
                }
            }
            if (maxIdx < minIdx) { minIdx = 0; maxIdx = fullSize - 1; }
            int trimmedSize = maxIdx - minIdx + 1;

            var rows = new List<string>(trimmedSize);
            for (int r = minIdx; r <= maxIdx; r++)
            {
                var chars = new char[trimmedSize];
                for (int c = minIdx; c <= maxIdx; c++)
                    chars[c - minIdx] = data.ModuleMatrix[r][c] ? '1' : '0';
                rows.Add(new string(chars));
            }
            return rows;
        }

        private bool IsAjaxRequest()
        {
            return string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase)
                || Request.Headers["Accept"].ToString().Contains("application/json", StringComparison.OrdinalIgnoreCase);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Generate(int tableId)
        {
            int outletId = GetOutletId();
            string baseUrl = GetBaseUrl();
            var res = await _qrService.GenerateTableQrAsync(outletId, tableId, baseUrl);
            if (IsAjaxRequest())
            {
                if (!res.Success)
                    return Json(new { success = false, message = res.Message });

                var tablesRes = await _qrService.GetAdminQrTablesAsync(outletId, baseUrl);
                var tbl = tablesRes.Data?.FirstOrDefault(t => t.TableId == tableId);
                var rows = (tbl != null && !string.IsNullOrWhiteSpace(tbl.QrUrl))
                    ? BuildQrMatrixRows(tbl.QrUrl)
                    : new List<string>();

                return Json(new
                {
                    success = true,
                    message = res.Message,
                    tableId,
                    tableNumber = tbl?.TableNumber ?? "",
                    tokenVersion = tbl?.TokenVersion ?? 1,
                    qrUrl = tbl?.QrUrl ?? "",
                    rows
                });
            }

            if (res.Success) TempData["Success"] = res.Message;
            else TempData["Error"] = res.Message;
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UploadLogo(IFormFile? logoFile)
        {
            if (logoFile == null || logoFile.Length == 0)
                return Json(new { success = false, message = "Please select a logo image file." });

            if (logoFile.Length > 5 * 1024 * 1024)
                return Json(new { success = false, message = "Logo file is too large (max 5 MB)." });

            var ext = Path.GetExtension(logoFile.FileName).ToLowerInvariant();
            if (!AllowedLogoExtensions.Contains(ext))
                return Json(new { success = false, message = "Only PNG, JPG, JPEG, WEBP, or SVG logos are allowed." });

            var folder = Path.Combine(_env.WebRootPath, "images", "qr-logos");
            Directory.CreateDirectory(folder);

            var fileName = $"qr-logo-{GetOutletId()}-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}{ext}";
            var fullPath = Path.Combine(folder, fileName);

            await using (var fs = new FileStream(fullPath, FileMode.Create))
            {
                await logoFile.CopyToAsync(fs);
            }

            return Json(new { success = true, logoUrl = $"/images/qr-logos/{fileName}", message = "Logo uploaded! Preview updated." });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Revoke(int tableId)
        {
            var res = await _qrService.RevokeTableQrAsync(GetOutletId(), tableId);
            if (IsAjaxRequest())
                return Json(new { success = res.Success, message = res.Message, tableId });

            if (res.Success) TempData["Success"] = res.Message;
            else TempData["Error"] = res.Message;
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> QrImage(int tableId, bool download = false, string? fg = null, string? bg = null)
        {
            int outletId = GetOutletId();
            var tablesRes = await _qrService.GetAdminQrTablesAsync(outletId, GetBaseUrl());
            var tbl = tablesRes.Data?.FirstOrDefault(t => t.TableId == tableId);
            if (tbl == null || string.IsNullOrWhiteSpace(tbl.QrUrl))
                return NotFound("QR not generated for this table.");

            var design = (await _qrService.GetQrDesignAsync(outletId)).Data
                ?? new SharvayaPetPooja.Models.DTOs.QrDesignSettingsDto();
            var png = _qrService.GenerateQrPng(tbl.QrUrl, fg ?? design.FgColor, bg ?? design.BgColor);
            if (download)
                return File(png, "image/png", $"Table_{tbl.TableNumber}_QR.png");

            return File(png, "image/png");
        }

        [HttpGet]
        public async Task<IActionResult> QrMatrixJson(int tableId)
        {
            int outletId = GetOutletId();
            var tablesRes = await _qrService.GetAdminQrTablesAsync(outletId, GetBaseUrl());
            var tbl = tablesRes.Data?.FirstOrDefault(t => t.TableId == tableId);
            if (tbl == null || string.IsNullOrWhiteSpace(tbl.QrUrl))
                return Json(new { success = false });

            var rows = BuildQrMatrixRows(tbl.QrUrl);
            return Json(new { success = true, size = rows.Count, rows, url = tbl.QrUrl, tableNumber = tbl.TableNumber });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveDesign([FromBody] SharvayaPetPooja.Models.DTOs.QrDesignSettingsDto design)
        {
            var res = await _qrService.SaveQrDesignAsync(GetOutletId(), design);
            return Json(new { success = res.Success, message = res.Message });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetTableDesign(int tableId)
        {
            var res = await _qrService.ResetTableQrDesignAsync(GetOutletId(), tableId);
            return Json(new { success = res.Success, message = res.Message });
        }

        [HttpGet]
        public async Task<IActionResult> PendingRequestsJson()
        {
            var res = await _qrService.GetPendingQrRequestsAsync(GetOutletId());
            var list = res.Data ?? new();
            return Json(new { success = res.Success, count = list.Count, requests = list });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmOrder(long qrRequestId)
        {
            var res = await _qrService.ConfirmQrOrderAsync(GetOutletId(), qrRequestId, GetUserId());
            return Json(new { success = res.Success, orderId = res.Data, message = res.Message });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> RejectOrder(long qrRequestId, string? reason = null)
        {
            var res = await _qrService.RejectQrOrderAsync(GetOutletId(), qrRequestId, reason);
            return Json(new { success = res.Success, message = res.Message });
        }
    }
}
