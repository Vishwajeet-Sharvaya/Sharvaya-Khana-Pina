using System;
using System.Globalization;

namespace SharvayaPetPooja.Helpers
{
    public static class FinYearHelper
    {
        /// <summary>
        /// Returns the standard April-to-March financial year string (e.g. "2026-2027").
        /// </summary>
        public static string GetFinYear(DateTime date)
        {
            int startYear = date.Month >= 4 ? date.Year : date.Year - 1;
            return $"{startYear}-{startYear + 1}";
        }

        /// <summary>
        /// Returns the monthly purchase bill prefix in format "PB-MMM-" (e.g. "PB-DEC-").
        /// </summary>
        public static string GetPurchaseMonthPrefix(DateTime date)
        {
            var monthAbbr = date.ToString("MMM", CultureInfo.InvariantCulture).ToUpperInvariant();
            return $"PB-{monthAbbr}-";
        }

        /// <summary>
        /// Formats a monthly purchase invoice number such as "PB-DEC-001".
        /// </summary>
        public static string FormatPurchaseInvoiceNumber(DateTime date, int sequence)
        {
            return $"{GetPurchaseMonthPrefix(date)}{sequence:D3}";
        }

        /// <summary>
        /// Returns the monthly order number prefix in format "ORD-MMM-" (e.g. "ORD-DEC-").
        /// </summary>
        public static string GetOrderMonthPrefix(DateTime date)
        {
            var monthAbbr = date.ToString("MMM", CultureInfo.InvariantCulture).ToUpperInvariant();
            return $"ORD-{monthAbbr}-";
        }

        /// <summary>
        /// Formats a monthly order number such as "ORD-DEC-001".
        /// </summary>
        public static string FormatOrderNumber(DateTime date, int sequence)
        {
            return $"{GetOrderMonthPrefix(date)}{sequence:D3}";
        }
    }
}
