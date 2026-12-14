using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using SharvayaPetPooja.Common;
using SharvayaPetPooja.Models;

namespace SharvayaPetPooja.Services.Interfaces
{
    public interface IReservationService
    {
        Task<ServiceResponse<List<Reservation>>> GetReservationsAsync(int outletId, string? search, string? status, DateTime? date);
        Task<ServiceResponse<int>> CreateReservationAsync(int outletId, Reservation reservation);
        Task<ServiceResponse<bool>> UpdateReservationStatusAsync(int resvId, string status);
        Task<ServiceResponse<List<RestaurantTable>>> GetFreeTablesAsync(int outletId);
    }
}
