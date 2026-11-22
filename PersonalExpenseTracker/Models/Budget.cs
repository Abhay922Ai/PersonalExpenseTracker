namespace PersonalExpenseTracker.Models
{
    public class Budget
    {
        public int BudgetId { get; set; }

        public int UserId { get; set; }

        public string Category { get; set; } = string.Empty;

        public decimal MonthlyLimit { get; set; }

        public int Month { get; set; }

        public int Year { get; set; }

        public DateTime CreatedAt { get; set; }
    }
}
