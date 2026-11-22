using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PersonalExpenseTracker.Data;
using PersonalExpenseTracker.ViewModels;

namespace PersonalExpenseTracker.Controllers
{
    public class ReportsController : Controller
    {
        private readonly DbConnection _dbConnection;

        public ReportsController(DbConnection dbConnection)
        {
            _dbConnection = dbConnection;
        }

        public IActionResult Index(string filter = "this_month", DateTime? startDate = null, DateTime? endDate = null)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var (start, end) = ResolveDates(filter, startDate, endDate);
            var model = BuildReportsModel(userId.Value, filter, start, end);

            return View(model);
        }

        public IActionResult Statement(string filter = "this_month", DateTime? startDate = null, DateTime? endDate = null)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var (start, end) = ResolveDates(filter, startDate, endDate);
            var model = BuildReportsModel(userId.Value, filter, start, end);

            return View(model);
        }

        public IActionResult ExportExpensesCsv(DateTime? startDate = null, DateTime? endDate = null)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var sb = new StringBuilder();
            sb.AppendLine("ExpenseId,Date,Category,Amount,Description");

            using SqlConnection connection = _dbConnection.GetConnection();
            connection.Open();

            string query = @"
                SELECT ExpenseId, ExpenseDate, Category, Amount, Description
                FROM Expenses
                WHERE UserId = @UserId"
                + (startDate.HasValue ? " AND ExpenseDate >= @StartDate" : "")
                + (endDate.HasValue ? " AND ExpenseDate <= @EndDate" : "")
                + " ORDER BY ExpenseDate DESC";

            using SqlCommand cmd = new SqlCommand(query, connection);
            cmd.Parameters.AddWithValue("@UserId", userId.Value);
            if (startDate.HasValue) cmd.Parameters.AddWithValue("@StartDate", startDate.Value);
            if (endDate.HasValue) cmd.Parameters.AddWithValue("@EndDate", endDate.Value.Date.AddDays(1).AddTicks(-1));

            using SqlDataReader reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                int id = Convert.ToInt32(reader["ExpenseId"]);
                DateTime date = Convert.ToDateTime(reader["ExpenseDate"]);
                string cat = EscapeCsv(reader["Category"].ToString() ?? "");
                decimal amount = Convert.ToDecimal(reader["Amount"]);
                string desc = EscapeCsv(reader["Description"] == DBNull.Value ? "" : reader["Description"].ToString() ?? "");

                sb.AppendLine($"{id},{date:yyyy-MM-dd},{cat},{amount:F2},{desc}");
            }

            byte[] buffer = Encoding.UTF8.GetBytes(sb.ToString());
            return File(buffer, "text/csv", $"Expenses_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
        }

        public IActionResult ExportIncomeCsv(DateTime? startDate = null, DateTime? endDate = null)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var sb = new StringBuilder();
            sb.AppendLine("IncomeId,Date,Source,Amount,Description");

            using SqlConnection connection = _dbConnection.GetConnection();
            connection.Open();

            string query = @"
                SELECT IncomeId, IncomeDate, Source, Amount, Description
                FROM Income
                WHERE UserId = @UserId"
                + (startDate.HasValue ? " AND IncomeDate >= @StartDate" : "")
                + (endDate.HasValue ? " AND IncomeDate <= @EndDate" : "")
                + " ORDER BY IncomeDate DESC";

            using SqlCommand cmd = new SqlCommand(query, connection);
            cmd.Parameters.AddWithValue("@UserId", userId.Value);
            if (startDate.HasValue) cmd.Parameters.AddWithValue("@StartDate", startDate.Value);
            if (endDate.HasValue) cmd.Parameters.AddWithValue("@EndDate", endDate.Value.Date.AddDays(1).AddTicks(-1));

            using SqlDataReader reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                int id = Convert.ToInt32(reader["IncomeId"]);
                DateTime date = Convert.ToDateTime(reader["IncomeDate"]);
                string src = EscapeCsv(reader["Source"].ToString() ?? "");
                decimal amount = Convert.ToDecimal(reader["Amount"]);
                string desc = EscapeCsv(reader["Description"] == DBNull.Value ? "" : reader["Description"].ToString() ?? "");

                sb.AppendLine($"{id},{date:yyyy-MM-dd},{src},{amount:F2},{desc}");
            }

            byte[] buffer = Encoding.UTF8.GetBytes(sb.ToString());
            return File(buffer, "text/csv", $"Income_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
        }

        public IActionResult ExportAllCsv(DateTime? startDate = null, DateTime? endDate = null)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var (start, end) = (startDate, endDate.HasValue ? endDate.Value.Date.AddDays(1).AddTicks(-1) : (DateTime?)null);
            var model = BuildReportsModel(userId.Value, "custom", start, end);

            var sb = new StringBuilder();
            sb.AppendLine("Date,Type,CategoryOrSource,Amount,Description");

            foreach (var t in model.Transactions.OrderByDescending(t => t.Date))
            {
                sb.AppendLine($"{t.Date:yyyy-MM-dd},{t.Type},{EscapeCsv(t.CategoryOrSource)},{t.Amount:F2},{EscapeCsv(t.Description ?? "")}");
            }

            byte[] buffer = Encoding.UTF8.GetBytes(sb.ToString());
            return File(buffer, "text/csv", $"Financial_Statement_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
        }

        private ReportsViewModel BuildReportsModel(int userId, string filter, DateTime? start, DateTime? end)
        {
            var model = new ReportsViewModel
            {
                FilterType = filter,
                StartDate = start,
                EndDate = end,
                UserName = HttpContext.Session.GetString("FullName") ?? "User"
            };

            using SqlConnection connection = _dbConnection.GetConnection();
            connection.Open();

            // Fetch Email
            string emailQuery = "SELECT Email FROM Users WHERE UserId = @UserId";
            using (SqlCommand cmd = new SqlCommand(emailQuery, connection))
            {
                cmd.Parameters.AddWithValue("@UserId", userId);
                var emailObj = cmd.ExecuteScalar();
                if (emailObj != null) model.UserEmail = emailObj.ToString() ?? "";
            }

            // Fetch Expenses
            string expQuery = @"
                SELECT Category, Amount, ExpenseDate, Description
                FROM Expenses
                WHERE UserId = @UserId"
                + (start.HasValue ? " AND ExpenseDate >= @Start" : "")
                + (end.HasValue ? " AND ExpenseDate <= @End" : "");

            using (SqlCommand cmd = new SqlCommand(expQuery, connection))
            {
                cmd.Parameters.AddWithValue("@UserId", userId);
                if (start.HasValue) cmd.Parameters.AddWithValue("@Start", start.Value);
                if (end.HasValue) cmd.Parameters.AddWithValue("@End", end.Value);

                using SqlDataReader reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    model.Transactions.Add(new UnifiedTransactionItem
                    {
                        Date = Convert.ToDateTime(reader["ExpenseDate"]),
                        Type = "Expense",
                        CategoryOrSource = reader["Category"].ToString() ?? "",
                        Amount = Convert.ToDecimal(reader["Amount"]),
                        Description = reader["Description"] == DBNull.Value ? null : reader["Description"].ToString()
                    });
                }
            }

            // Fetch Income
            string incQuery = @"
                SELECT Source, Amount, IncomeDate, Description
                FROM Income
                WHERE UserId = @UserId"
                + (start.HasValue ? " AND IncomeDate >= @Start" : "")
                + (end.HasValue ? " AND IncomeDate <= @End" : "");

            using (SqlCommand cmd = new SqlCommand(incQuery, connection))
            {
                cmd.Parameters.AddWithValue("@UserId", userId);
                if (start.HasValue) cmd.Parameters.AddWithValue("@Start", start.Value);
                if (end.HasValue) cmd.Parameters.AddWithValue("@End", end.Value);

                using SqlDataReader reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    model.Transactions.Add(new UnifiedTransactionItem
                    {
                        Date = Convert.ToDateTime(reader["IncomeDate"]),
                        Type = "Income",
                        CategoryOrSource = reader["Source"].ToString() ?? "",
                        Amount = Convert.ToDecimal(reader["Amount"]),
                        Description = reader["Description"] == DBNull.Value ? null : reader["Description"].ToString()
                    });
                }
            }

            model.TotalExpenses = model.Transactions.Where(t => t.Type == "Expense").Sum(t => t.Amount);
            model.TotalIncome = model.Transactions.Where(t => t.Type == "Income").Sum(t => t.Amount);

            // Category summary
            model.CategorySummary = model.Transactions
                .Where(t => t.Type == "Expense")
                .GroupBy(t => t.CategoryOrSource)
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

            model.Transactions = model.Transactions.OrderByDescending(t => t.Date).ToList();

            return model;
        }

        private (DateTime? start, DateTime? end) ResolveDates(string filter, DateTime? startDate, DateTime? endDate)
        {
            DateTime now = DateTime.Now;
            switch (filter.ToLower())
            {
                case "last_month":
                    var firstThis = new DateTime(now.Year, now.Month, 1);
                    var lastM = firstThis.AddMonths(-1);
                    return (new DateTime(lastM.Year, lastM.Month, 1), firstThis.AddTicks(-1));
                case "this_year":
                    return (new DateTime(now.Year, 1, 1), new DateTime(now.Year, 12, 31, 23, 59, 59));
                case "all":
                    return (null, null);
                case "custom":
                    return (startDate, endDate.HasValue ? endDate.Value.Date.AddDays(1).AddTicks(-1) : null);
                case "this_month":
                default:
                    var start = new DateTime(now.Year, now.Month, 1);
                    return (start, start.AddMonths(1).AddTicks(-1));
            }
        }

        private string EscapeCsv(string val)
        {
            if (val.Contains(",") || val.Contains("\"") || val.Contains("\n") || val.Contains("\r"))
            {
                return $"\"{val.Replace("\"", "\"\"")}\"";
            }
            return val;
        }
    }
}
