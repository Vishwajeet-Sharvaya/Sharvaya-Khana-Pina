using System;
using System.Collections.Generic;

namespace SharvayaPetPooja.Models.AI
{
    public class AIDashboardViewModel
    {
        public string ExecutiveSummary { get; set; } = string.Empty;
        public decimal TomorrowPredictedRevenue { get; set; }
        public int TomorrowPredictedOrders { get; set; }
        public string NextPeakRushWindow { get; set; } = string.Empty;
        public int CriticalStockCount { get; set; }
        public int StarDishesCount { get; set; }
        public List<DailyDemandForecast> WeekForecast { get; set; } = new();
        public List<HourlyRushPrediction> TodayRushHeatmap { get; set; } = new();
        public List<InventoryDepletionPrediction> UrgentStockouts { get; set; } = new();
        public List<MenuEngineeringItem> TopStars { get; set; } = new();
        public List<string> StrategicRecommendations { get; set; } = new();
    }

    public class DailyDemandForecast
    {
        public DateTime Date { get; set; }
        public string DayName { get; set; } = string.Empty;
        public decimal PredictedRevenue { get; set; }
        public decimal ConfidenceMin { get; set; }
        public decimal ConfidenceMax { get; set; }
        public int PredictedOrders { get; set; }
        public string Trend { get; set; } = "Normal"; // 'Surge', 'Steady', 'Dip'
        public string WeatherFactor { get; set; } = "Clear";
        public string StaffingAdvice { get; set; } = string.Empty;
    }

    public class HourlyRushPrediction
    {
        public int Hour { get; set; }
        public string TimeLabel { get; set; } = string.Empty;
        public int PredictedOrders { get; set; }
        public decimal PredictedSales { get; set; }
        public bool IsPeakRush { get; set; }
        public int RequiredStaff { get; set; }
        public string HeatLevel { get; set; } = "low"; // 'low', 'medium', 'high', 'peak'
    }

    public class InventoryDepletionPrediction
    {
        public int MaterialId { get; set; }
        public string MaterialName { get; set; } = string.Empty;
        public string Unit { get; set; } = "kg";
        public decimal CurrentStock { get; set; }
        public decimal ReorderLevel { get; set; }
        public decimal DailyBurnRate { get; set; }
        public decimal DaysRemaining { get; set; }
        public DateTime DepletionDate { get; set; }
        public string UrgencyStatus { get; set; } = "Healthy"; // 'Critical', 'Warning', 'Healthy'
        public decimal SuggestedReorderQty { get; set; }
        public decimal EstimatedCost { get; set; }
        public string PreferredSupplier { get; set; } = "Central Wholesale";
    }

    public class MenuEngineeringItem
    {
        public int ItemId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public decimal EstimatedCost { get; set; }
        public decimal MarginAmount { get; set; }
        public decimal MarginPercent { get; set; }
        public int UnitsSold { get; set; }
        public decimal TotalRevenue { get; set; }
        public decimal TotalProfit { get; set; }
        public string Classification { get; set; } = "Star"; // 'Star', 'Plowhorse', 'Puzzle', 'Dog'
        public string ActionAdvice { get; set; } = string.Empty;
    }

    public class MenuMatrixViewModel
    {
        public List<MenuEngineeringItem> Stars { get; set; } = new();
        public List<MenuEngineeringItem> Plowhorses { get; set; } = new();
        public List<MenuEngineeringItem> Puzzles { get; set; } = new();
        public List<MenuEngineeringItem> Dogs { get; set; } = new();
        public decimal AvgMarginPercent { get; set; }
        public decimal AvgUnitsSold { get; set; }
        public List<string> StrategicTips { get; set; } = new();
    }

    public class SmartUpsellRequest
    {
        public List<int> CartItemIds { get; set; } = new();
    }

    public class SmartUpsellItemDto
    {
        public int ItemId { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public string CategoryName { get; set; } = string.Empty;
        public int AffinityPercent { get; set; }
        public string Reason { get; set; } = string.Empty;
        public bool IsVeg { get; set; }
    }

    public class SmartOrderRequest
    {
        public string Prompt { get; set; } = string.Empty;
    }

    public class SmartOrderParsedItem
    {
        public int ItemId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal TaxRate { get; set; }
        public bool IsVeg { get; set; }
        public int ConfidenceScore { get; set; }
    }

    public class SmartOrderResponse
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public List<SmartOrderParsedItem> Items { get; set; } = new();
        public List<string> UnmatchedWords { get; set; } = new();
    }

    public class CopilotChatTurn
    {
        public string Role { get; set; } = "user"; // "user" or "model"
        public string Text { get; set; } = string.Empty;
    }

    public class CopilotQueryRequest
    {
        public string Query { get; set; } = string.Empty;
        public string? Language { get; set; } = "en";
        public List<CopilotChatTurn>? History { get; set; }
    }

    public class CopilotQueryResponse
    {
        public string Answer { get; set; } = string.Empty;
        public string Category { get; set; } = "General";
        public bool UsedLlm { get; set; }
        public List<CopilotActionPill> QuickActions { get; set; } = new();
    }

    public class CopilotActionPill
    {
        public string Label { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public string Icon { get; set; } = "bi-arrow-right";
    }
}
