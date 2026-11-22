using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PersonalExpenseTracker.Data;
using PersonalExpenseTracker.ViewModels;

namespace PersonalExpenseTracker.Controllers
{
    public class AnalyticsController : Controller
    {
        private readonly DbConnection _dbConnection;

        public AnalyticsController(DbConnection dbConnection)
        {
            _dbConnection = dbConnection;
        }

        public IActionResult Index(string period = "this_month", DateTime? startDate = null, DateTime? endDate = null)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            DateTime now = DateTime.Now;
            DateTime? rangeStart = null;
            DateTime? rangeEnd = null;
            string periodTitle = "This Month";

            switch (period.ToLower())
            {
                case "last_month":
                    DateTime firstOfThisMonth = new DateTime(now.Year, now.Month, 1);
                    DateTime lastMonth = firstOfThisMonth.AddMonths(-1);
                    rangeStart = new DateTime(lastMonth.Year, lastMonth.Month, 1);
                    rangeEnd = firstOfThisMonth.AddTicks(-1);
                    periodTitle = lastMonth.ToString("MMMM yyyy");
                    break;

                case "last_3_months":
                    rangeStart = new DateTime(now.Year, now.Month, 1).AddMonths(-2);
                    rangeEnd = now;
                    periodTitle = "Last 3 Months";
                    break;

                case "this_year":
                    rangeStart = new DateTime(now.Year, 1, 1);
                    rangeEnd = new DateTime(now.Year, 12, 31, 23, 59, 59);
                    periodTitle = $"Year {now.Year}";
                    break;

                case "all":
                    rangeStart = null;
                    rangeEnd = null;
                    periodTitle = "All Time";
                    break;

                case "custom":
                    rangeStart = startDate;
                    rangeEnd = endDate.HasValue ? endDate.Value.Date.AddDays(1).AddTicks(-1) : null;
                    periodTitle = startDate.HasValue && endDate.HasValue
                        ? $"{startDate.Value:dd MMM yyyy} - {endDate.Value:dd MMM yyyy}"
                        : "Custom Range";
                    break;

                case "this_month":
                default:
                    period = "this_month";
                    rangeStart = new DateTime(now.Year, now.Month, 1);
                    rangeEnd = rangeStart.Value.AddMonths(1).AddTicks(-1);
                    periodTitle = now.ToString("MMMM yyyy");
                    break;
            }

            var model = new AnalyticsViewModel
            {
                Period = period,
                StartDate = startDate,
                EndDate = endDate,
                PeriodTitle = periodTitle
            };

            using SqlConnection connection = _dbConnection.GetConnection();
            connection.Open();

            // 1. Fetch Expenses in range
            var expenseList = new List<(string Category, decimal Amount, DateTime Date, string? Description)>();
            string expenseQuery = @"
                SELECT Category, Amount, ExpenseDate, Description
                FROM Expenses
                WHERE UserId = @UserId"
                + (rangeStart.HasValue ? " AND ExpenseDate >= @RangeStart" : "")
                + (rangeEnd.HasValue ? " AND ExpenseDate <= @RangeEnd" : "")
                + " ORDER BY ExpenseDate ASC";

            using (SqlCommand cmd = new SqlCommand(expenseQuery, connection))
            {
                cmd.Parameters.AddWithValue("@UserId", userId.Value);
                if (rangeStart.HasValue) cmd.Parameters.AddWithValue("@RangeStart", rangeStart.Value);
                if (rangeEnd.HasValue) cmd.Parameters.AddWithValue("@RangeEnd", rangeEnd.Value);

                using SqlDataReader reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    expenseList.Add((
                        reader["Category"].ToString() ?? "Uncategorized",
                        Convert.ToDecimal(reader["Amount"]),
                        Convert.ToDateTime(reader["ExpenseDate"]),
                        reader["Description"] == DBNull.Value ? null : reader["Description"].ToString()
                    ));
                }
            }

            // 2. Fetch Income in range
            var incomeList = new List<(string Source, decimal Amount, DateTime Date)>();
            string incomeQuery = @"
                SELECT Source, Amount, IncomeDate
                FROM Income
                WHERE UserId = @UserId"
                + (rangeStart.HasValue ? " AND IncomeDate >= @RangeStart" : "")
                + (rangeEnd.HasValue ? " AND IncomeDate <= @RangeEnd" : "")
                + " ORDER BY IncomeDate ASC";

            using (SqlCommand cmd = new SqlCommand(incomeQuery, connection))
            {
                cmd.Parameters.AddWithValue("@UserId", userId.Value);
                if (rangeStart.HasValue) cmd.Parameters.AddWithValue("@RangeStart", rangeStart.Value);
                if (rangeEnd.HasValue) cmd.Parameters.AddWithValue("@RangeEnd", rangeEnd.Value);

                using SqlDataReader reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    incomeList.Add((
                        reader["Source"].ToString() ?? "Other",
                        Convert.ToDecimal(reader["Amount"]),
                        Convert.ToDateTime(reader["IncomeDate"])
                    ));
                }
            }

            // Summary computations
            model.TotalExpenses = expenseList.Sum(e => e.Amount);
            model.TotalIncome = incomeList.Sum(i => i.Amount);
            model.TotalExpenseTransactions = expenseList.Count;
            model.TotalIncomeTransactions = incomeList.Count;

            // Days in period for daily average
            int days = 1;
            if (rangeStart.HasValue && rangeEnd.HasValue)
            {
                days = Math.Max(1, (int)(rangeEnd.Value.Date - rangeStart.Value.Date).TotalDays + 1);
            }
            else if (expenseList.Any())
            {
                var minDate = expenseList.Min(e => e.Date);
                var maxDate = expenseList.Max(e => e.Date);
                days = Math.Max(1, (int)(maxDate.Date - minDate.Date).TotalDays + 1);
            }
            model.AvgDailySpending = days > 0 ? Math.Round(model.TotalExpenses / days, 2) : 0;

            // Category Breakdown
            var categoryGroups = expenseList
                .GroupBy(e => e.Category, StringComparer.OrdinalIgnoreCase)
                .Select(g => new CategorySpendingItem
                {
                    Category = g.Key,
                    Amount = g.Sum(x => x.Amount),
                    TransactionCount = g.Count(),
                    Percentage = model.TotalExpenses > 0
                        ? Math.Round((g.Sum(x => x.Amount) / model.TotalExpenses) * 100, 1)
                        : 0
                })
                .OrderByDescending(c => c.Amount)
                .ToList();
            model.CategoryBreakdown = categoryGroups;

            if (categoryGroups.Any())
            {
                model.TopExpenseCategory = categoryGroups.First().Category;
                model.TopExpenseAmount = categoryGroups.First().Amount;
            }

            // Top Income Source
            var incomeSources = incomeList
                .GroupBy(i => i.Source, StringComparer.OrdinalIgnoreCase)
                .Select(g => new { Source = g.Key, Amount = g.Sum(x => x.Amount) })
                .OrderByDescending(i => i.Amount)
                .FirstOrDefault();
            if (incomeSources != null)
            {
                model.TopIncomeSource = incomeSources.Source;
                model.TopIncomeAmount = incomeSources.Amount;
            }

            // Highest Single Expense
            if (expenseList.Any())
            {
                var maxExpense = expenseList.OrderByDescending(e => e.Amount).First();
                model.HighestSingleExpenseCategory = maxExpense.Category;
                model.HighestSingleExpenseAmount = maxExpense.Amount;
                model.HighestSingleExpenseDate = maxExpense.Date;
            }

            // Daily Spending Trend
            model.DailySpending = expenseList
                .GroupBy(e => e.Date.Date)
                .OrderBy(g => g.Key)
                .Select(g => new DailySpendItem
                {
                    DateLabel = g.Key.ToString("dd MMM"),
                    Amount = g.Sum(e => e.Amount)
                })
                .ToList();

            // Monthly Trends (Past 6 months trend)
            DateTime sixMonthsAgo = new DateTime(now.Year, now.Month, 1).AddMonths(-5);
            var trendDict = new Dictionary<string, (decimal Income, decimal Expense)>();

            for (int i = 0; i < 6; i++)
            {
                DateTime m = sixMonthsAgo.AddMonths(i);
                trendDict[m.ToString("MMM yyyy")] = (0, 0);
            }

            string trendExpQuery = @"
                SELECT FORMAT(ExpenseDate, 'MMM yyyy') AS MonthLabel,
                       SUM(Amount) AS TotalExp,
                       MIN(ExpenseDate) AS MinD
                FROM Expenses
                WHERE UserId = @UserId AND ExpenseDate >= @StartDate
                GROUP BY FORMAT(ExpenseDate, 'MMM yyyy')
                ORDER BY MIN(ExpenseDate)";

            using (SqlCommand cmd = new SqlCommand(trendExpQuery, connection))
            {
                cmd.Parameters.AddWithValue("@UserId", userId.Value);
                cmd.Parameters.AddWithValue("@StartDate", sixMonthsAgo);
                using SqlDataReader reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    string label = reader["MonthLabel"].ToString() ?? "";
                    decimal total = Convert.ToDecimal(reader["TotalExp"]);
                    if (trendDict.ContainsKey(label))
                    {
                        var curr = trendDict[label];
                        trendDict[label] = (curr.Income, total);
                    }
                }
            }

            string trendIncQuery = @"
                SELECT FORMAT(IncomeDate, 'MMM yyyy') AS MonthLabel,
                       SUM(Amount) AS TotalInc,
                       MIN(IncomeDate) AS MinD
                FROM Income
                WHERE UserId = @UserId AND IncomeDate >= @StartDate
                GROUP BY FORMAT(IncomeDate, 'MMM yyyy')
                ORDER BY MIN(IncomeDate)";

            using (SqlCommand cmd = new SqlCommand(trendIncQuery, connection))
            {
                cmd.Parameters.AddWithValue("@UserId", userId.Value);
                cmd.Parameters.AddWithValue("@StartDate", sixMonthsAgo);
                using SqlDataReader reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    string label = reader["MonthLabel"].ToString() ?? "";
                    decimal total = Convert.ToDecimal(reader["TotalInc"]);
                    if (trendDict.ContainsKey(label))
                    {
                        var curr = trendDict[label];
                        trendDict[label] = (total, curr.Expense);
                    }
                }
            }

            model.MonthlyTrends = trendDict.Select(kv => new MonthlyTrendItem
            {
                MonthLabel = kv.Key,
                Income = kv.Value.Income,
                Expense = kv.Value.Expense
            }).ToList();

            // 50/30/20 Rule Analysis
            var needsKeywords = new[] { "rent", "housing", "grocer", "utilit", "bill", "health", "medic", "transport", "fuel", "gas", "educat", "insurance", "emi", "loan" };
            decimal needsTotal = 0;
            decimal wantsTotal = 0;

            foreach (var item in expenseList)
            {
                bool isNeed = needsKeywords.Any(k => item.Category.ToLower().Contains(k) || (item.Description != null && item.Description.ToLower().Contains(k)));
                if (isNeed)
                {
                    needsTotal += item.Amount;
                }
                else
                {
                    wantsTotal += item.Amount;
                }
            }

            model.NeedsAmount = needsTotal;
            model.WantsAmount = wantsTotal;
            if (model.TotalExpenses > 0)
            {
                model.NeedsPercent = Math.Round((needsTotal / model.TotalExpenses) * 100, 1);
                model.WantsPercent = Math.Round((wantsTotal / model.TotalExpenses) * 100, 1);
            }

            // Smart Insights Generation
            GenerateSmartInsights(model);

            return View(model);
        }

        private void GenerateSmartInsights(AnalyticsViewModel model)
        {
            var insights = new List<string>();

            // Savings Rate Analysis
            if (model.TotalIncome > 0)
            {
                if (model.SavingsRate >= 20)
                {
                    insights.Add($"🎉 Healthy Savings: You are saving {model.SavingsRate}% of your income, beating the standard 20% financial benchmark!");
                }
                else if (model.SavingsRate > 0)
                {
                    insights.Add($"⚠️ Moderate Savings: Your savings rate is {model.SavingsRate}%. Financial experts suggest aiming for 20% or higher.");
                }
                else
                {
                    insights.Add($"🚨 Deficit Alert: Your spending exceeds your income by ₹{Math.Abs(model.NetSavings):N2} for this period.");
                }
            }
            else if (model.TotalExpenses > 0)
            {
                insights.Add("💡 No income was recorded for this selected period. Be sure to log incoming funds to see your full cash flow ratio.");
            }

            // Top Category Insight
            if (model.CategoryBreakdown.Any() && model.TotalExpenses > 0)
            {
                var top = model.CategoryBreakdown.First();
                if (top.Percentage >= 35)
                {
                    insights.Add($"📊 Heavy Concentration: '{top.Category}' consumes {top.Percentage}% of your total expenses (₹{top.Amount:N2}). Consider reviewing opportunities to trim this category.");
                }
                else
                {
                    insights.Add($"✅ Well-Balanced Spending: Your largest expense category '{top.Category}' represents {top.Percentage}% of spending, showing balanced spending distribution.");
                }
            }

            // 50/30/20 Rule Insight
            if (model.TotalExpenses > 0)
            {
                if (model.WantsPercent > 40)
                {
                    insights.Add($"🛍️ Discretionary Alert: Discretionary/lifestyle expenses account for {model.WantsPercent}% of spending. The 50/30/20 guideline suggests keeping wants under 30%.");
                }
                else
                {
                    insights.Add($"🎯 Budget Discipline: Needs account for {model.NeedsPercent}% and Wants account for {model.WantsPercent}% of your spending.");
                }
            }

            // Highest Transaction
            if (model.HighestSingleExpenseAmount > 0)
            {
                insights.Add($"🏷️ Peak Outflow: Your single largest expense was ₹{model.HighestSingleExpenseAmount:N2} in '{model.HighestSingleExpenseCategory}'" +
                    (model.HighestSingleExpenseDate.HasValue ? $" on {model.HighestSingleExpenseDate.Value:dd MMM yyyy}." : "."));
            }

            model.SmartInsights = insights;
        }
    }
}
