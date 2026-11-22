using System.ComponentModel.DataAnnotations;

namespace PersonalExpenseTracker.ViewModels
{
    public class BudgetViewModel
    {
        public int BudgetId { get; set; }

        [Required(ErrorMessage = "Please select or enter a category")]
        [StringLength(100)]
        public string Category { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please enter a monthly limit")]
        [Range(1, 100000000, ErrorMessage = "Limit must be greater than 0")]
        [Display(Name = "Monthly Limit (₹)")]
        public decimal MonthlyLimit { get; set; }

        [Range(1, 12)]
        public int Month { get; set; } = DateTime.Now.Month;

        [Range(2020, 2099)]
        public int Year { get; set; } = DateTime.Now.Year;

        // Progress Tracking properties
        public decimal CurrentSpent { get; set; }

        public decimal RemainingAmount => Math.Max(0, MonthlyLimit - CurrentSpent);

        public decimal OverBudgetAmount => Math.Max(0, CurrentSpent - MonthlyLimit);

        public decimal PercentageSpent => MonthlyLimit > 0
            ? Math.Round((CurrentSpent / MonthlyLimit) * 100, 1)
            : 0;

        public bool IsOverBudget => CurrentSpent > MonthlyLimit;

        public bool IsNearLimit => !IsOverBudget && PercentageSpent >= 75;
    }
}
