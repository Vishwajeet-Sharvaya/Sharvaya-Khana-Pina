using System.Net;
using System.Net.Sockets;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SharvayaPetPooja.Helpers;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Controllers
{
    [Authorize]
    public class QrManagementController : Controller
    {
        private readonly IQrMenuService _qrService;

        public QrManagementController(IQrMenuService qrService)
        {
            _qrService = qrService;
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
                    var port = Request.Host.Port.HasValue ? $":{Request.Host.Port.Value}" : "";
                    return $"{Request.Scheme}://{ip}{port}";
                }
            }
            catch { }
            return $"{Request.Scheme}://{Request.Host}";
        }

        private string GetBaseUrl()
        {
            var custom = Request.Cookies["qr_base_url"];
            if (!string.IsNullOrWhiteSpace(custom) && Uri.TryCreate(custom.Trim(), UriKind.Absolute, out _))
                return custom.Trim().TrimEnd('/');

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

        [HttpPost]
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

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Generate(int tableId)
        {
            var res = await _qrService.GenerateTableQrAsync(GetOutletId(), tableId, GetBaseUrl());
            if (res.Success) TempData["Success"] = res.Message;
            else TempData["Error"] = res.Message;
            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Revoke(int tableId)
        {
            var res = await _qrService.RevokeTableQrAsync(GetOutletId(), tableId);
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

            var tableDesigns = (await _qrService.GetTableQrDesignsAsync(outletId)).Data;
            var design = (tableDesigns != null && tableDesigns.TryGetValue(tableId, out var td))
                ? td
                : ((await _qrService.GetQrDesignAsync(outletId)).Data ?? new SharvayaPetPooja.Models.DTOs.QrDesignSettingsDto());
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

            using var gen = new QRCoder.QRCodeGenerator();
            using var data = gen.CreateQrCode(tbl.QrUrl, QRCoder.QRCodeGenerator.ECCLevel.H);
            int size = data.ModuleMatrix.Count;
            var rows = new List<string>(size);
            for (int r = 0; r < size; r++)
            {
                var chars = new char[size];
                for (int c = 0; c < size; c++)
                    chars[c] = data.ModuleMatrix[r][c] ? '1' : '0';
                rows.Add(new string(chars));
            }
            return Json(new { success = true, size, rows, url = tbl.QrUrl, tableNumber = tbl.TableNumber });
        }

        [HttpPost]
        public async Task<IActionResult> SaveDesign([FromBody] SharvayaPetPooja.Models.DTOs.QrDesignSettingsDto design, int? tableId = null)
        {
            int outletId = GetOutletId();
            var res = (tableId.HasValue && tableId.Value > 0)
                ? await _qrService.SaveTableQrDesignAsync(outletId, tableId.Value, design)
                : await _qrService.SaveQrDesignAsync(outletId, design);
            return Json(new { success = res.Success, message = res.Message });
        }

        [HttpPost]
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

        [HttpPost]
        public async Task<IActionResult> ConfirmOrder(long qrRequestId)
        {
            var res = await _qrService.ConfirmQrOrderAsync(GetOutletId(), qrRequestId, GetUserId());
            return Json(new { success = res.Success, orderId = res.Data, message = res.Message });
        }

        [HttpPost]
        public async Task<IActionResult> RejectOrder(long qrRequestId, string? reason = null)
        {
            var res = await _qrService.RejectQrOrderAsync(GetOutletId(), qrRequestId, reason);
            return Json(new { success = res.Success, message = res.Message });
        }
    }
}
