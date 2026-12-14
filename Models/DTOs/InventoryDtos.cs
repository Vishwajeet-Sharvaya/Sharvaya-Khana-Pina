using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace SharvayaPetPooja.Models.DTOs
{
    public class ProductMasterSaveDto
    {
        public int MaterialId { get; set; }

        [StringLength(40, ErrorMessage = "Product code cannot exceed 40 characters.")]
        public string? ProductCode { get; set; }

        [Required(ErrorMessage = "Product name is required.")]
        [StringLength(150, MinimumLength = 2, ErrorMessage = "Name must be between 2 and 150 characters.")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "Category is required.")]
        [StringLength(60)]
        public string Category { get; set; } = "Kitchen Pantry";

        [Required(ErrorMessage = "Unit is required.")]
        [StringLength(20)]
        public string Unit { get; set; } = "kg";

        [Range(0, 1000000.0, ErrorMessage = "Opening stock must be 0 or greater.")]
        public decimal OpeningStock { get; set; }

        [Range(0, 1000000.0, ErrorMessage = "Reorder level must be 0 or greater.")]
        public decimal ReorderLevel { get; set; }

        [Range(0, 500000.0, ErrorMessage = "Cost per unit must be between ₹0 and ₹5,00,000.")]
        public decimal CostPerUnit { get; set; }

        [StringLength(30)]
        public string? HsnCode { get; set; }

        public bool IsActive { get; set; } = true;

        public int? LinkedMenuItemId { get; set; }

        [Range(0, 10000.0, ErrorMessage = "Recipe quantity per order must be positive.")]
        public decimal? RecipeQuantityUsed { get; set; }
    }

    public class MenuItemOptionDto
    {
        public int ItemId { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    public class ProductRecipeLinkDto
    {
        public int MenuItemId { get; set; }
        public string MenuItemName { get; set; } = string.Empty;
        public decimal QuantityUsed { get; set; }
    }

    public class ProductMasterViewModel
    {
        public List<RawMaterial> Products { get; set; } = new();
        public List<string> Categories { get; set; } = new();
        public List<MenuItemOptionDto> MenuItems { get; set; } = new();
        public Dictionary<int, List<ProductRecipeLinkDto>> RecipeLinks { get; set; } = new();
        public string? Search { get; set; }
        public string? SelectedCategory { get; set; }
        public bool ShowInactive { get; set; }
        public int TotalProducts { get; set; }
        public int ActiveProducts { get; set; }
        public int LowStockCount { get; set; }
        public decimal TotalValuation { get; set; }
        public string NextProductCode { get; set; } = "PRD-0001";
    }

    public class StockPostingVoucher
    {
        public int PostingId { get; set; }
        public int OutletId { get; set; }
        public string VoucherNumber { get; set; } = string.Empty;
        public string PostingType { get; set; } = "STOCK_IN";
        public DateTime PostingDate { get; set; } = DateTime.Now;
        public int TotalItems { get; set; }
        public decimal TotalValue { get; set; }
        public string? Remarks { get; set; }
        public string? PostedBy { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }

    public class StockPostingCreateDto
    {
        [Required(ErrorMessage = "Posting type is required.")]
        public string PostingType { get; set; } = "STOCK_IN"; // STOCK_IN, CONSUMPTION, WASTAGE, PHYSICAL_AUDIT, ADJUSTMENT

        public DateTime PostingDate { get; set; } = DateTime.Now;

        [StringLength(50)]
        public string? VoucherNumber { get; set; }

        [StringLength(300)]
        public string? Remarks { get; set; }

        [Required(ErrorMessage = "Add at least one product row to post stock.")]
        [MinLength(1, ErrorMessage = "Add at least one product row to post stock.")]
        public List<StockPostingItemDto> Items { get; set; } = new();
    }

    public class StockPostingItemDto
    {
        [Required]
        public int MaterialId { get; set; }

        public decimal Quantity { get; set; }

        [Range(0, 1000000.0, ErrorMessage = "Cost per unit cannot be negative.")]
        public decimal CostPerUnit { get; set; }

        [StringLength(200)]
        public string? LineNotes { get; set; }
    }

    public class StockRegisterRow
    {
        public int MaterialId { get; set; }
        public string ProductCode { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public string Category { get; set; } = "Kitchen Pantry";
        public string Unit { get; set; } = "kg";
        public decimal ReorderLevel { get; set; }
        public decimal CostPerUnit { get; set; }
        public decimal OpeningStock { get; set; }
        public decimal PurchaseIncoming { get; set; }
        public decimal ManualIncoming { get; set; }
        public decimal TotalIncoming => PurchaseIncoming + ManualIncoming;
        public decimal SaleOutgoing { get; set; }
        public decimal ManualOutgoing { get; set; }
        public decimal TotalOutgoing => SaleOutgoing + ManualOutgoing;
        public decimal ClosingStock => (OpeningStock + TotalIncoming) - TotalOutgoing;
        public decimal ClosingValue => ClosingStock * CostPerUnit;
        public bool IsLowStock => ClosingStock <= ReorderLevel;
    }

    public class StockPostingPageViewModel
    {
        public DateTime FromDate { get; set; } = DateTime.Today;
        public DateTime ToDate { get; set; } = DateTime.Today;
        public string? Search { get; set; }
        public List<StockRegisterRow> StockRegister { get; set; } = new();
        public List<RawMaterial> ActiveProducts { get; set; } = new();
        public List<StockPostingVoucher> RecentVouchers { get; set; } = new();
        public List<StockTransaction> RecentMovements { get; set; } = new();
        public string NextVoucherNumber { get; set; } = string.Empty;
    }
}
