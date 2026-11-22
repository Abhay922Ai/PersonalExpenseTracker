using PersonalExpenseTracker.Models;

namespace PersonalExpenseTracker.ViewModels
{
    public class UnifiedTransactionItem
    {
        public DateTime Date { get; set; }
        public string Type { get; set; } = string.Empty; // "Income" or "Expense"
        public string CategoryOrSource { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string? Description { get; set; }
    }

    public class ReportsViewModel
    {
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public string FilterType { get; set; } = "this_month";

        public decimal TotalIncome { get; set; }
        public decimal TotalExpenses { get; set; }
        public decimal NetSavings => TotalIncome - TotalExpenses;

        public string UserName { get; set; } = string.Empty;
        public string UserEmail { get; set; } = string.Empty;
        public DateTime GeneratedAt { get; set; } = DateTime.Now;

        public List<UnifiedTransactionItem> Transactions { get; set; } = new();
        public List<CategorySpendingItem> CategorySummary { get; set; } = new();
    }
}
