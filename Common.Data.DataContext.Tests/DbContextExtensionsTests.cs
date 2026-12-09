using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Common.Data.DataContext.Tests
{
    [TestFixture]
    public class DbContextExtensionsTests
    {
        private const string LocalDbServer = @"(localdb)\MSSQLLocalDB";

        private readonly List<string> _databasesToDrop = [];

        [TearDown]
        public void TearDown()
        {
            foreach (var dbName in _databasesToDrop)
                DropDatabaseIfExists(dbName);

            _databasesToDrop.Clear();
        }

        [Test]
        public async Task Given_NonRelationalProvider_When_EnsureSqlServerDatabaseCreatedAsyncIsCalled_Then_ReturnsWithoutError()
        {
            // Arrange
            using var context = new DbContext(new DbContextOptionsBuilder().UseInMemoryDatabase(nameof(Given_NonRelationalProvider_When_EnsureSqlServerDatabaseCreatedAsyncIsCalled_Then_ReturnsWithoutError)).Options);

            // Act & Assert - if the extension attempted to open a connection, this would throw
            // (InMemory has no real connection string); reaching completion proves the early return.
            await context.EnsureSqlServerDatabaseCreatedAsync();
        }

        [Test]
        public async Task Given_ConnectionStringWithoutInitialCatalog_When_EnsureSqlServerDatabaseCreatedAsyncIsCalled_Then_ReturnsWithoutConnecting()
        {
            // Arrange - relational provider, non-empty connection string, but no "Initial Catalog" specified
            // so the extracted database name is empty and the method must return before opening a connection.
            using var context = new DbContext(new DbContextOptionsBuilder()
                .UseSqlite($"Server={LocalDbServer};Integrated Security=true;")
                .Options);

            // Act & Assert - no LocalDB connection is actually attempted since the method returns early.
            await context.EnsureSqlServerDatabaseCreatedAsync();
        }

        [Test]
        public async Task Given_DatabaseDoesNotExist_When_EnsureSqlServerDatabaseCreatedAsyncIsCalled_Then_CreatesDatabase()
        {
            // Arrange
            var dbName = $"DbContextExtensionsTests_{Guid.NewGuid():N}";
            _databasesToDrop.Add(dbName);
            using var context = CreateContext(dbName);

            // Act
            await context.EnsureSqlServerDatabaseCreatedAsync();

            // Assert
            Assert.That(DatabaseExists(dbName), Is.True);
        }

        [Test]
        public async Task Given_DatabaseAlreadyExists_When_EnsureSqlServerDatabaseCreatedAsyncIsCalled_Then_DoesNotThrowAndLeavesDatabaseIntact()
        {
            // Arrange
            var dbName = $"DbContextExtensionsTests_{Guid.NewGuid():N}";
            _databasesToDrop.Add(dbName);
            using var firstContext = CreateContext(dbName);
            await firstContext.EnsureSqlServerDatabaseCreatedAsync();
            Assert.That(DatabaseExists(dbName), Is.True, "Precondition failed: database should already exist.");

            using var secondContext = CreateContext(dbName);

            // Act - the second call hits DatabaseExistsAsync's true branch and returns early.
            await secondContext.EnsureSqlServerDatabaseCreatedAsync();

            // Assert
            Assert.That(DatabaseExists(dbName), Is.True);
        }

        // Deliberately mismatches the configured EF provider (Sqlite) with a SQL Server/LocalDB connection
        // string: EnsureSqlServerDatabaseCreatedAsync only reads the raw connection-string text via
        // context.Database.GetConnectionString() - it never dispatches through the EF provider itself -
        // so this is sufficient to exercise the real Microsoft.Data.SqlClient code paths against LocalDB
        // without requiring the full Microsoft.EntityFrameworkCore.SqlServer provider package in this test project.
        private static DbContext CreateContext(string dbName) =>
            new(new DbContextOptionsBuilder()
                .UseSqlite($"Server={LocalDbServer};Integrated Security=true;Initial Catalog={dbName};")
                .Options);

        private static bool DatabaseExists(string dbName)
        {
            using var conn = new SqlConnection($"Server={LocalDbServer};Integrated Security=true;Initial Catalog=master;");
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT 1 FROM sys.databases WHERE name = @name";
            cmd.Parameters.AddWithValue("@name", dbName);
            return cmd.ExecuteScalar() is not null;
        }

        private static void DropDatabaseIfExists(string dbName)
        {
            using var conn = new SqlConnection($"Server={LocalDbServer};Integrated Security=true;Initial Catalog=master;");
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"DROP DATABASE IF EXISTS [{dbName.Replace("]", "]]")}]";
            cmd.ExecuteNonQuery();
        }
    }
}
