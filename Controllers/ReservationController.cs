using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SharvayaPetPooja.Models;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Controllers
{
    [Authorize]
    public class ReservationController : Controller
    {
        private readonly IReservationService _reservationService;
        private readonly INotificationService _notificationService;

        public ReservationController(IReservationService reservationService, INotificationService notificationService)
        {
            _reservationService = reservationService;
            _notificationService = notificationService;
        }

        public async Task<IActionResult> Index(string? search, string? status, DateTime? date)
        {
            var result = await _reservationService.GetReservationsAsync(GetOutletId(), search, status, date);
            ViewBag.Search = search;
            ViewBag.SelectedStatus = status;
            ViewBag.SelectedDate = date?.ToString("yyyy-MM-dd");

            if (!result.Success)
            {
                TempData["Error"] = result.Message;
                return View(new List<Reservation>());
            }
            return View(result.Data);
        }

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var freeTables = await _reservationService.GetFreeTablesAsync(GetOutletId());
            ViewBag.Tables = freeTables.Data ?? new List<RestaurantTable>();
            return View(new Reservation { ResvDate = DateTime.Today, ResvTime = DateTime.Now.TimeOfDay });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Reservation model)
        {
            if (!ModelState.IsValid)
            {
                var freeTables = await _reservationService.GetFreeTablesAsync(GetOutletId());
                ViewBag.Tables = freeTables.Data ?? new List<RestaurantTable>();
                return View(model);
            }

            var result = await _reservationService.CreateReservationAsync(GetOutletId(), model);
            if (!result.Success)
            {
                TempData["Error"] = result.Message;
                var freeTables = await _reservationService.GetFreeTablesAsync(GetOutletId());
                ViewBag.Tables = freeTables.Data ?? new List<RestaurantTable>();
                return View(model);
            }

            TempData["Success"] = result.Message;

            // Trigger automated SMS & Meta WhatsApp notification to guest
            try
            {
                await _notificationService.SendReservationNotificationAsync(result.Data, GetOutletId());
            }
            catch { /* non-blocking */ }

            return RedirectToAction("Index");
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(int resvId, string status)
        {
            var result = await _reservationService.UpdateReservationStatusAsync(resvId, status);
            if (!result.Success)
            {
                TempData["Error"] = result.Message;
            }
            else
            {
                TempData["Success"] = result.Message;
                if (status == "Confirmed")
                {
                    try { await _notificationService.SendReservationNotificationAsync(resvId, GetOutletId()); } catch {}
                }
            }
            return RedirectToAction("Index");
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SendNotification(int resvId)
        {
            var res = await _notificationService.SendReservationNotificationAsync(resvId, GetOutletId());
            if (res.Success)
                TempData["Success"] = "Reservation notification dispatched to guest!";
            else
                TempData["Error"] = res.Message;

            return RedirectToAction("Index");
        }

        private int GetOutletId() => SharvayaPetPooja.Helpers.OutletContextHelper.GetActiveOutletId(HttpContext);
    }
}
