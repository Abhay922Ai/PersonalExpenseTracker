namespace PersonalExpenseTracker.ViewModels
{
    public class DashboardViewModel
    {
        public string FullName { get; set; } = string.Empty;

        public decimal TotalIncome { get; set; }

        public decimal TotalExpenses { get; set; }

        public decimal Balance { get; set; }

        public decimal TotalSavings { get; set; }

        public decimal SavingsTarget { get; set; }

        public string SavingsGoalName { get; set; } = string.Empty;

        public decimal SavingsPercentage
        {
            get
            {
                if (SavingsTarget <= 0)
                    return 0;

                return (TotalSavings / SavingsTarget) * 100;
            }
        }

        public decimal SavingsRate => TotalIncome > 0
            ? Math.Round(((TotalIncome - TotalExpenses) / TotalIncome) * 100, 1)
            : 0;

        public int OverBudgetAlertCount { get; set; }

        public int ActiveBudgetsCount { get; set; }
    }
}