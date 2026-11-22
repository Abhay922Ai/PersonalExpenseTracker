using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PersonalExpenseTracker.Data;
using PersonalExpenseTracker.Models;
using PersonalExpenseTracker.ViewModels;

namespace PersonalExpenseTracker.Controllers
{
    public class BudgetController : Controller
    {
        private readonly DbConnection _dbConnection;

        public BudgetController(DbConnection dbConnection)
        {
            _dbConnection = dbConnection;
        }

        public IActionResult Index(int? month, int? year)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            int targetMonth = month ?? DateTime.Now.Month;
            int targetYear = year ?? DateTime.Now.Year;

            ViewBag.SelectedMonth = targetMonth;
            ViewBag.SelectedYear = targetYear;

            List<BudgetViewModel> budgetList = new List<BudgetViewModel>();

            using SqlConnection connection = _dbConnection.GetConnection();
            connection.Open();

            // 1. Fetch Budgets for user and target month/year
            string budgetQuery = @"
                SELECT BudgetId, UserId, Category, MonthlyLimit, Month, Year
                FROM Budgets
                WHERE UserId = @UserId AND Month = @Month AND Year = @Year
                ORDER BY Category ASC";

            using (SqlCommand cmd = new SqlCommand(budgetQuery, connection))
            {
                cmd.Parameters.AddWithValue("@UserId", userId.Value);
                cmd.Parameters.AddWithValue("@Month", targetMonth);
                cmd.Parameters.AddWithValue("@Year", targetYear);

                using SqlDataReader reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    budgetList.Add(new BudgetViewModel
                    {
                        BudgetId = Convert.ToInt32(reader["BudgetId"]),
                        Category = reader["Category"].ToString() ?? "",
                        MonthlyLimit = Convert.ToDecimal(reader["MonthlyLimit"]),
                        Month = Convert.ToInt32(reader["Month"]),
                        Year = Convert.ToInt32(reader["Year"])
                    });
                }
            }

            // 2. Fetch actual expenses spent for each category in that month/year
            string expenseQuery = @"
                SELECT Category, SUM(Amount) AS TotalSpent
                FROM Expenses
                WHERE UserId = @UserId 
                  AND MONTH(ExpenseDate) = @Month 
                  AND YEAR(ExpenseDate) = @Year
                GROUP BY Category";

            Dictionary<string, decimal> spentByCategory = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);

            using (SqlCommand cmd = new SqlCommand(expenseQuery, connection))
            {
                cmd.Parameters.AddWithValue("@UserId", userId.Value);
                cmd.Parameters.AddWithValue("@Month", targetMonth);
                cmd.Parameters.AddWithValue("@Year", targetYear);

                using SqlDataReader reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    string cat = reader["Category"].ToString() ?? "";
                    decimal total = Convert.ToDecimal(reader["TotalSpent"]);
                    spentByCategory[cat] = total;
                }
            }

            // Match spent amounts to budgets
            foreach (var b in budgetList)
            {
                if (spentByCategory.TryGetValue(b.Category, out decimal spent))
                {
                    b.CurrentSpent = spent;
                }
            }

            return View(budgetList);
        }

        [HttpGet]
        public IActionResult Add()
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            return View(new BudgetViewModel
            {
                Month = DateTime.Now.Month,
                Year = DateTime.Now.Year
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Add(BudgetViewModel model)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            using SqlConnection connection = _dbConnection.GetConnection();
            connection.Open();

            // Check if budget already exists for this category, month, and year
            string checkQuery = @"
                SELECT COUNT(*) FROM Budgets 
                WHERE UserId = @UserId AND Category = @Category AND Month = @Month AND Year = @Year";

            using (SqlCommand checkCmd = new SqlCommand(checkQuery, connection))
            {
                checkCmd.Parameters.AddWithValue("@UserId", userId.Value);
                checkCmd.Parameters.AddWithValue("@Category", model.Category);
                checkCmd.Parameters.AddWithValue("@Month", model.Month);
                checkCmd.Parameters.AddWithValue("@Year", model.Year);

                int exists = Convert.ToInt32(checkCmd.ExecuteScalar());
                if (exists > 0)
                {
                    ModelState.AddModelError("Category", $"A budget for '{model.Category}' already exists for this month. You can edit it instead.");
                    return View(model);
                }
            }

            string insertQuery = @"
                INSERT INTO Budgets (UserId, Category, MonthlyLimit, Month, Year, CreatedAt)
                VALUES (@UserId, @Category, @MonthlyLimit, @Month, @Year, GETDATE())";

            using (SqlCommand cmd = new SqlCommand(insertQuery, connection))
            {
                cmd.Parameters.AddWithValue("@UserId", userId.Value);
                cmd.Parameters.AddWithValue("@Category", model.Category);
                cmd.Parameters.AddWithValue("@MonthlyLimit", model.MonthlyLimit);
                cmd.Parameters.AddWithValue("@Month", model.Month);
                cmd.Parameters.AddWithValue("@Year", model.Year);

                cmd.ExecuteNonQuery();
            }

            return RedirectToAction("Index", new { month = model.Month, year = model.Year });
        }

        [HttpGet]
        public IActionResult Edit(int id)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            using SqlConnection connection = _dbConnection.GetConnection();
            connection.Open();

            string query = "SELECT BudgetId, Category, MonthlyLimit, Month, Year FROM Budgets WHERE BudgetId = @Id AND UserId = @UserId";
            using SqlCommand cmd = new SqlCommand(query, connection);
            cmd.Parameters.AddWithValue("@Id", id);
            cmd.Parameters.AddWithValue("@UserId", userId.Value);

            using SqlDataReader reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                var model = new BudgetViewModel
                {
                    BudgetId = Convert.ToInt32(reader["BudgetId"]),
                    Category = reader["Category"].ToString() ?? "",
                    MonthlyLimit = Convert.ToDecimal(reader["MonthlyLimit"]),
                    Month = Convert.ToInt32(reader["Month"]),
                    Year = Convert.ToInt32(reader["Year"])
                };
                return View(model);
            }

            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Edit(BudgetViewModel model)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            using SqlConnection connection = _dbConnection.GetConnection();
            connection.Open();

            string updateQuery = @"
                UPDATE Budgets
                SET Category = @Category, MonthlyLimit = @MonthlyLimit, Month = @Month, Year = @Year
                WHERE BudgetId = @BudgetId AND UserId = @UserId";

            using (SqlCommand cmd = new SqlCommand(updateQuery, connection))
            {
                cmd.Parameters.AddWithValue("@BudgetId", model.BudgetId);
                cmd.Parameters.AddWithValue("@UserId", userId.Value);
                cmd.Parameters.AddWithValue("@Category", model.Category);
                cmd.Parameters.AddWithValue("@MonthlyLimit", model.MonthlyLimit);
                cmd.Parameters.AddWithValue("@Month", model.Month);
                cmd.Parameters.AddWithValue("@Year", model.Year);

                cmd.ExecuteNonQuery();
            }

            return RedirectToAction("Index", new { month = model.Month, year = model.Year });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Delete(int id, int month, int year)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            using SqlConnection connection = _dbConnection.GetConnection();
            connection.Open();

            string query = "DELETE FROM Budgets WHERE BudgetId = @Id AND UserId = @UserId";
            using SqlCommand cmd = new SqlCommand(query, connection);
            cmd.Parameters.AddWithValue("@Id", id);
            cmd.Parameters.AddWithValue("@UserId", userId.Value);
            cmd.ExecuteNonQuery();

            return RedirectToAction("Index", new { month, year });
        }
    }
}
