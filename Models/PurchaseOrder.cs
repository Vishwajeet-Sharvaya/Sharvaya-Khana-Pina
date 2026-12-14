using System;
using System.Collections.Generic;

namespace SharvayaPetPooja.Models
{
    public class PurchaseOrder
    {
        public int POId { get; set; }
        public int CompanyId { get; set; } = 1;
        public int OutletId { get; set; }
        public string FinYear { get; set; } = string.Empty;
        public int SupplierId { get; set; }
        public string SupplierName { get; set; } = string.Empty;
        public string? SupplierPhone { get; set; }
        public string? SupplierGST { get; set; }
        public string? InvoiceNumber { get; set; }
        public string Status { get; set; } = "Received"; // 'Draft', 'Received', 'Cancelled'
        public string PaymentStatus { get; set; } = "Paid"; // 'Paid', 'Pending', 'Partial'
        public string PaymentMode { get; set; } = "Bank Transfer";
        public decimal SubTotal { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public DateTime OrderDate { get; set; } = DateTime.Now;
        public DateTime? ReceivedDate { get; set; }
        public bool IsStockPosted { get; set; }
        public DateTime? StockPostedAt { get; set; }
        public string? Notes { get; set; }
        public int TotalItemsCount { get; set; }
        public List<PurchaseOrderItem> Items { get; set; } = new();
    }

    public class PurchaseOrderItem
    {
        public int POItemId { get; set; }
        public int POId { get; set; }
        public int MaterialId { get; set; }
        public string MaterialName { get; set; } = string.Empty;
        public decimal Quantity { get; set; }
        public string Unit { get; set; } = "kg";
        public decimal CostPerUnit { get; set; }
        public decimal TaxPercent { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal TotalAmount { get; set; }
    }

    public class StockTransaction
    {
        public int TransactionId { get; set; }
        public int CompanyId { get; set; } = 1;
        public int OutletId { get; set; }
        public string FinYear { get; set; } = string.Empty;
        public int MaterialId { get; set; }
        public string MaterialName { get; set; } = string.Empty;
        public string TransactionType { get; set; } = "PURCHASE_IN"; // 'PURCHASE_IN', 'ADJUSTMENT', 'CONSUMPTION', 'RETURN'
        public decimal Quantity { get; set; }
        public string Unit { get; set; } = "kg";
        public decimal? PreviousStock { get; set; }
        public decimal? NewStock { get; set; }
        public decimal? CostPerUnit { get; set; }
        public string? ReferenceType { get; set; }
        public int? ReferenceId { get; set; }
        public string? Notes { get; set; }
        public string? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}
