using System;
using System.Collections.Generic;

namespace SharvayaPetPooja.Models
{
    public class CustomerReview
    {
        public int FeedbackId { get; set; }
        public int CompanyId { get; set; } = 1;
        public int OutletId { get; set; } = 1;
        public string OutletName { get; set; } = string.Empty;
        public int? CustomerId { get; set; }
        public int? OrderId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public int Rating { get; set; }
        public string Comment { get; set; } = string.Empty;
        public string Source { get; set; } = "Dine-In";
        public string? AdminReply { get; set; }
        public DateTime? RepliedAt { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class CustomerReviewsViewModel
    {
        public int OutletId { get; set; }
        public string OutletName { get; set; } = "Main Outlet";
        public double AverageRating { get; set; }
        public int TotalReviews { get; set; }
        public int PositiveCount { get; set; }
        public int NeedsAttentionCount { get; set; }
        public string? SourceFilter { get; set; }
        public int? RatingFilter { get; set; }
        public string? Search { get; set; }
        public List<CustomerReview> Reviews { get; set; } = new();
    }
}
