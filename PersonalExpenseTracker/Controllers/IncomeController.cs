using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PersonalExpenseTracker.Data;
using PersonalExpenseTracker.Models;
using PersonalExpenseTracker.ViewModels;

namespace PersonalExpenseTracker.Controllers
{
    public class IncomeController : Controller
    {
        private readonly DbConnection _dbConnection;

        public IncomeController(DbConnection dbConnection)
        {
            _dbConnection = dbConnection;
        }

        public IActionResult Index(string? search = null, string? source = null, DateTime? startDate = null, DateTime? endDate = null, decimal? minAmount = null, decimal? maxAmount = null)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");

            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            List<Income> incomes = new List<Income>();
            List<string> sources = new List<string>();

            using SqlConnection connection = _dbConnection.GetConnection();
            connection.Open();

            // Fetch distinct sources for dropdown filter
            string srcQuery = "SELECT DISTINCT Source FROM Income WHERE UserId = @UserId ORDER BY Source";
            using (SqlCommand srcCmd = new SqlCommand(srcQuery, connection))
            {
                srcCmd.Parameters.AddWithValue("@UserId", userId.Value);
                using SqlDataReader srcReader = srcCmd.ExecuteReader();
                while (srcReader.Read())
                {
                    sources.Add(srcReader["Source"].ToString() ?? "");
                }
            }

            // Build dynamic search query
            var query = @"
                SELECT IncomeId, UserId, Source, Amount, IncomeDate, Description
                FROM Income
                WHERE UserId = @UserId";

            if (!string.IsNullOrWhiteSpace(search))
            {
                query += " AND (Source LIKE @Search OR Description LIKE @Search)";
            }

            if (!string.IsNullOrWhiteSpace(source))
            {
                query += " AND Source = @Source";
            }

            if (startDate.HasValue)
            {
                query += " AND IncomeDate >= @StartDate";
            }

            if (endDate.HasValue)
            {
                query += " AND IncomeDate <= @EndDate";
            }

            if (minAmount.HasValue)
            {
                query += " AND Amount >= @MinAmount";
            }

            if (maxAmount.HasValue)
            {
                query += " AND Amount <= @MaxAmount";
            }

            query += " ORDER BY IncomeDate DESC, IncomeId DESC";

            using SqlCommand command = new SqlCommand(query, connection);
            command.Parameters.AddWithValue("@UserId", userId.Value);

            if (!string.IsNullOrWhiteSpace(search))
                command.Parameters.AddWithValue("@Search", $"%{search.Trim()}%");

            if (!string.IsNullOrWhiteSpace(source))
                command.Parameters.AddWithValue("@Source", source);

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
                incomes.Add(new Income
                {
                    IncomeId = Convert.ToInt32(reader["IncomeId"]),
                    UserId = Convert.ToInt32(reader["UserId"]),
                    Source = reader["Source"].ToString() ?? "",
                    Amount = Convert.ToDecimal(reader["Amount"]),
                    IncomeDate = Convert.ToDateTime(reader["IncomeDate"]),
                    Description = reader["Description"] == DBNull.Value
                        ? null
                        : reader["Description"].ToString()
                });
            }

            ViewBag.Sources = sources;
            ViewBag.Search = search;
            ViewBag.SelectedSource = source;
            ViewBag.StartDate = startDate?.ToString("yyyy-MM-dd");
            ViewBag.EndDate = endDate?.ToString("yyyy-MM-dd");
            ViewBag.MinAmount = minAmount;
            ViewBag.MaxAmount = maxAmount;
            ViewBag.TotalFilteredAmount = incomes.Sum(i => i.Amount);
            ViewBag.HasFilter = !string.IsNullOrWhiteSpace(search) || !string.IsNullOrWhiteSpace(source) || startDate.HasValue || endDate.HasValue || minAmount.HasValue || maxAmount.HasValue;

            return View(incomes);
        }

        [HttpGet]
        public IActionResult Add()
        {
            int? userId = HttpContext.Session.GetInt32("UserId");

            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            return View(new IncomeViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Add(IncomeViewModel model)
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
                INSERT INTO Income
                (UserId, Source, Amount, IncomeDate, Description)
                VALUES
                (@UserId, @Source, @Amount, @IncomeDate, @Description)";

            using SqlCommand command = new SqlCommand(query, connection);

            command.Parameters.AddWithValue("@UserId", userId.Value);
            command.Parameters.AddWithValue("@Source", model.Source);
            command.Parameters.AddWithValue("@Amount", model.Amount);
            command.Parameters.AddWithValue("@IncomeDate", model.IncomeDate);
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

            string query = "DELETE FROM Income WHERE IncomeId = @IncomeId AND UserId = @UserId";

            using SqlCommand command = new SqlCommand(query, connection);
            command.Parameters.AddWithValue("@IncomeId", id);
            command.Parameters.AddWithValue("@UserId", userId.Value);

            command.ExecuteNonQuery();

            return RedirectToAction("Index");
        }
    }
}
