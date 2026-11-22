namespace PersonalExpenseTracker.ViewModels
{
    public class CategorySpendingItem
    {
        public string Category { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public decimal Percentage { get; set; }
        public int TransactionCount { get; set; }
    }

    public class MonthlyTrendItem
    {
        public string MonthLabel { get; set; } = string.Empty; // e.g. "Oct 2026"
        public decimal Income { get; set; }
        public decimal Expense { get; set; }
        public decimal Savings => Income - Expense;
    }

    public class DailySpendItem
    {
        public string DateLabel { get; set; } = string.Empty; // e.g. "15 Nov"
        public decimal Amount { get; set; }
    }

    public class AnalyticsViewModel
    {
        // Filters
        public string Period { get; set; } = "this_month";
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public string PeriodTitle { get; set; } = "This Month";

        // Summary KPIs
        public decimal TotalIncome { get; set; }
        public decimal TotalExpenses { get; set; }
        public decimal NetSavings => TotalIncome - TotalExpenses;

        public decimal SavingsRate => TotalIncome > 0
            ? Math.Round(((TotalIncome - TotalExpenses) / TotalIncome) * 100, 1)
            : 0;

        public decimal AvgDailySpending { get; set; }
        public int TotalExpenseTransactions { get; set; }
        public int TotalIncomeTransactions { get; set; }

        public string TopExpenseCategory { get; set; } = "N/A";
        public decimal TopExpenseAmount { get; set; }

        public string TopIncomeSource { get; set; } = "N/A";
        public decimal TopIncomeAmount { get; set; }

        public string HighestSingleExpenseCategory { get; set; } = "N/A";
        public decimal HighestSingleExpenseAmount { get; set; }
        public DateTime? HighestSingleExpenseDate { get; set; }

        // Category breakdown
        public List<CategorySpendingItem> CategoryBreakdown { get; set; } = new();

        // Trend over time (last 6-12 months)
        public List<MonthlyTrendItem> MonthlyTrends { get; set; } = new();

        // Daily spending trend in selected range
        public List<DailySpendItem> DailySpending { get; set; } = new();

        // 50/30/20 Rule Breakdown
        public decimal NeedsAmount { get; set; }
        public decimal NeedsPercent { get; set; }

        public decimal WantsAmount { get; set; }
        public decimal WantsPercent { get; set; }

        public decimal SavingsRuleAmount => Math.Max(0, NetSavings);
        public decimal SavingsRulePercent => TotalIncome > 0
            ? Math.Round((Math.Max(0, NetSavings) / TotalIncome) * 100, 1)
            : 0;

        // Smart recommendations & Insights
        public List<string> SmartInsights { get; set; } = new();
    }
}
