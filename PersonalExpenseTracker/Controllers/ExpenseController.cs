using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PersonalExpenseTracker.Data;
using PersonalExpenseTracker.Models;
using PersonalExpenseTracker.ViewModels;

namespace PersonalExpenseTracker.Controllers
{
    public class ExpenseController : Controller
    {
        private readonly DbConnection _dbConnection;

        public ExpenseController(DbConnection dbConnection)
        {
            _dbConnection = dbConnection;
        }

        public IActionResult Index(string? search = null, string? category = null, DateTime? startDate = null, DateTime? endDate = null, decimal? minAmount = null, decimal? maxAmount = null)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");

            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            List<Expense> expenses = new List<Expense>();
            List<string> categories = new List<string>();

            using SqlConnection connection = _dbConnection.GetConnection();
            connection.Open();

            // Fetch distinct categories for the filter dropdown
            string catQuery = "SELECT DISTINCT Category FROM Expenses WHERE UserId = @UserId ORDER BY Category";
            using (SqlCommand catCmd = new SqlCommand(catQuery, connection))
            {
                catCmd.Parameters.AddWithValue("@UserId", userId.Value);
                using SqlDataReader catReader = catCmd.ExecuteReader();
                while (catReader.Read())
                {
                    categories.Add(catReader["Category"].ToString() ?? "");
                }
            }

            // Build dynamic query
            var query = @"
                SELECT ExpenseId, UserId, Category, Amount, ExpenseDate, Description
                FROM Expenses
                WHERE UserId = @UserId";

            if (!string.IsNullOrWhiteSpace(search))
            {
                query += " AND (Category LIKE @Search OR Description LIKE @Search)";
            }

            if (!string.IsNullOrWhiteSpace(category))
            {
                query += " AND Category = @Category";
            }

            if (startDate.HasValue)
            {
                query += " AND ExpenseDate >= @StartDate";
            }

            if (endDate.HasValue)
            {
                query += " AND ExpenseDate <= @EndDate";
            }

            if (minAmount.HasValue)
            {
                query += " AND Amount >= @MinAmount";
            }

            if (maxAmount.HasValue)
            {
                query += " AND Amount <= @MaxAmount";
            }

            query += " ORDER BY ExpenseDate DESC, ExpenseId DESC";

            using SqlCommand command = new SqlCommand(query, connection);
            command.Parameters.AddWithValue("@UserId", userId.Value);

            if (!string.IsNullOrWhiteSpace(search))
                command.Parameters.AddWithValue("@Search", $"%{search.Trim()}%");

            if (!string.IsNullOrWhiteSpace(category))
                command.Parameters.AddWithValue("@Category", category);

            if (startDate.HasValue)
                command.Parameters.AddWithValue("@StartDate", startDate.Value);

            if (endDate.HasValue)
                command.Parameters.AddWithValue("@EndDate", endDate.Value.Date.AddDays(1).AddTicks(-1));

            if (minAmount.HasValue)
                command.Parameters.AddWithValue("@MinAmount", minAmount.Value);

            if (maxAmount.HasValue)
                command.Parameters.AddWithValue("@MaxAmount", maxAmount.Value);

            using SqlDataReader reader = command.ExecuteReader();

            while (reader.Read())
            {
                expenses.Add(new Expense
                {
                    ExpenseId = Convert.ToInt32(reader["ExpenseId"]),
                    UserId = Convert.ToInt32(reader["UserId"]),
                    Category = reader["Category"].ToString() ?? "",
                    Amount = Convert.ToDecimal(reader["Amount"]),
                    ExpenseDate = Convert.ToDateTime(reader["ExpenseDate"]),
                    Description = reader["Description"] == DBNull.Value
                        ? null
                        : reader["Description"].ToString()
                });
            }

            ViewBag.Categories = categories;
            ViewBag.Search = search;
            ViewBag.SelectedCategory = category;
            ViewBag.StartDate = startDate?.ToString("yyyy-MM-dd");
            ViewBag.EndDate = endDate?.ToString("yyyy-MM-dd");
            ViewBag.MinAmount = minAmount;
            ViewBag.MaxAmount = maxAmount;
            ViewBag.TotalFilteredAmount = expenses.Sum(e => e.Amount);
            ViewBag.HasFilter = !string.IsNullOrWhiteSpace(search) || !string.IsNullOrWhiteSpace(category) || startDate.HasValue || endDate.HasValue || minAmount.HasValue || maxAmount.HasValue;

            return View(expenses);
        }

        [HttpGet]
        public IActionResult Add()
        {
            int? userId = HttpContext.Session.GetInt32("UserId");

            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            return View(new ExpenseViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Add(ExpenseViewModel model)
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

            string query = @"
                INSERT INTO Expenses
                (UserId, Category, Amount, ExpenseDate, Description)
                VALUES
                (@UserId, @Category, @Amount, @ExpenseDate, @Description)";

            using SqlCommand command = new SqlCommand(query, connection);

            command.Parameters.AddWithValue("@UserId", userId.Value);
            command.Parameters.AddWithValue("@Category", model.Category);
            command.Parameters.AddWithValue("@Amount", model.Amount);
            command.Parameters.AddWithValue("@ExpenseDate", model.ExpenseDate);
            command.Parameters.AddWithValue("@Description",
                (object?)model.Description ?? DBNull.Value);

            command.ExecuteNonQuery();

            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Delete(int id)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");

            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            using SqlConnection connection = _dbConnection.GetConnection();
            connection.Open();

            string query = "DELETE FROM Expenses WHERE ExpenseId = @ExpenseId AND UserId = @UserId";

            using SqlCommand command = new SqlCommand(query, connection);
            command.Parameters.AddWithValue("@ExpenseId", id);
            command.Parameters.AddWithValue("@UserId", userId.Value);

            command.ExecuteNonQuery();

            return RedirectToAction("Index");
        }
    }
}
