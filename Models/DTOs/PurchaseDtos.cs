using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace SharvayaPetPooja.Models.DTOs
{
    public class PurchaseOrderCreateDto
    {
        [Required(ErrorMessage = "Please select a supplier.")]
        public int SupplierId { get; set; }

        [StringLength(100, ErrorMessage = "Invoice number cannot exceed 100 characters.")]
        public string InvoiceNumber { get; set; } = string.Empty;

        public int CompanyId { get; set; } = 1;

        [StringLength(20)]
        public string? FinYear { get; set; }

        [Required(ErrorMessage = "Invoice date is required.")]
        public DateTime InvoiceDate { get; set; } = DateTime.Today;

        public string PaymentStatus { get; set; } = "Paid"; // 'Paid', 'Pending', 'Partial'

        public string PaymentMode { get; set; } = "Bank Transfer";

        public string? Notes { get; set; }

        public bool PostStockImmediately { get; set; } = true;

        [Required(ErrorMessage = "At least one item must be added.")]
        [MinLength(1, ErrorMessage = "Please add at least one raw material item.")]
        public List<PurchaseOrderItemCreateDto> Items { get; set; } = new();
    }

    public class PurchaseOrderItemCreateDto
    {
        [Required]
        public int MaterialId { get; set; }

        public string? MaterialName { get; set; }

        [Range(0.001, 1000000.0, ErrorMessage = "Quantity must be greater than 0.")]
        public decimal Quantity { get; set; }

        [Required]
        public string Unit { get; set; } = "kg";

        [Range(0.01, 1000000.0, ErrorMessage = "Cost per unit must be greater than 0.")]
        public decimal CostPerUnit { get; set; }

        [Range(0.0, 100.0, ErrorMessage = "Tax % must be between 0 and 100.")]
        public decimal TaxPercent { get; set; } = 0;
    }

    public class PurchaseIndexViewModel
    {
        public List<PurchaseOrder> Purchases { get; set; } = new();
        public decimal TotalPurchaseValue { get; set; }
        public int TotalBillsCount { get; set; }
        public int PostedBillsCount { get; set; }
        public int PendingBillsCount { get; set; }
        public int ActiveSuppliersCount { get; set; }
        public List<Supplier> Suppliers { get; set; } = new();
        public int CompanyId { get; set; } = 1;
        public string FinYear { get; set; } = string.Empty;
        public string? SelectedFinYear { get; set; }
        public List<string> AvailableFinYears { get; set; } = new();
        public string? SelectedStatus { get; set; }
        public string? Search { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
    }

    public class PurchaseOrderCreatePageViewModel
    {
        public int CompanyId { get; set; } = 1;
        public string FinYear { get; set; } = string.Empty;
        public string NextInvoiceNumber { get; set; } = string.Empty;
        public List<Supplier> Suppliers { get; set; } = new();
        public List<RawMaterial> RawMaterials { get; set; } = new();
        public PurchaseOrderCreateDto Form { get; set; } = new();
    }

    public class PurchaseOrderDetailsViewModel
    {
        public PurchaseOrder PurchaseOrder { get; set; } = new();
        public Supplier? Supplier { get; set; }
        public List<StockTransaction> RelatedStockTransactions { get; set; } = new();
    }
}
