using Microsoft.Data.SqlClient;

namespace PersonalExpenseTracker.Data
{
    public class DbConnection
    {
        private readonly string _connectionString;
        private static bool _schemaEnsured = false;
        private static readonly object _lock = new object();

        public DbConnection(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException(
                    "Database connection string 'DefaultConnection' was not found.");
        }

        public SqlConnection GetConnection()
        {
            var connection = new SqlConnection(_connectionString);
            EnsureSchema();
            return connection;
        }

        private void EnsureSchema()
        {
            if (_schemaEnsured) return;

            lock (_lock)
            {
                if (_schemaEnsured) return;

                try
                {
                    using var conn = new SqlConnection(_connectionString);
                    conn.Open();
                    string ddl = @"
                        IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = N'Budgets')
                        BEGIN
                            CREATE TABLE Budgets (
                                BudgetId INT IDENTITY(1,1) PRIMARY KEY,
                                UserId INT NOT NULL,
                                Category NVARCHAR(100) NOT NULL,
                                MonthlyLimit DECIMAL(18,2) NOT NULL,
                                Month INT NOT NULL,
                                Year INT NOT NULL,
                                CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
                                CONSTRAINT FK_Budgets_Users FOREIGN KEY (UserId) REFERENCES Users(UserId) ON DELETE CASCADE
                            );
                        END";
                    using var cmd = new SqlCommand(ddl, conn);
                    cmd.ExecuteNonQuery();
                    _schemaEnsured = true;
                }
                catch
                {
                    // If connection fails temporarily, retry on next call
                }
            }
        }
    }
}