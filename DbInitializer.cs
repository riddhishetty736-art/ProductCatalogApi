using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace ProductCatalogApi.Data;

/// <summary>
/// Creates the database (if missing) and runs Sql/schema.sql so the project
/// works on a fresh machine without any manual database setup.
/// </summary>
public static class DbInitializer
{
    public static void Initialize(string connectionString, ILogger logger)
    {
        var builder = new SqlConnectionStringBuilder(connectionString);
        var databaseName = builder.InitialCatalog;

        CreateDatabaseIfMissing(builder, databaseName);
        RunSchemaScript(connectionString);

        logger.LogInformation("Database '{Database}' is ready.", databaseName);
    }

    private static void CreateDatabaseIfMissing(SqlConnectionStringBuilder builder, string databaseName)
    {
        // Connect to master first, because our own database may not exist yet.
        var masterBuilder = new SqlConnectionStringBuilder(builder.ConnectionString)
        {
            InitialCatalog = "master"
        };

        using var connection = new SqlConnection(masterBuilder.ConnectionString);
        connection.Open();

        // A database name cannot be a parameter in CREATE DATABASE, so QUOTENAME is used
        // to build the statement safely and the name itself is still passed as a parameter.
        const string sql = @"
            IF DB_ID(@name) IS NULL
            BEGIN
                DECLARE @stmt NVARCHAR(MAX) = N'CREATE DATABASE ' + QUOTENAME(@name);
                EXEC (@stmt);
            END";

        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@name", databaseName);
        command.ExecuteNonQuery();
    }

    private static void RunSchemaScript(string connectionString)
    {
        var scriptPath = Path.Combine(AppContext.BaseDirectory, "Sql", "schema.sql");
        if (!File.Exists(scriptPath))
        {
            throw new FileNotFoundException("Could not find the schema script.", scriptPath);
        }

        var script = File.ReadAllText(scriptPath);

        // "GO" is not T-SQL, it is a client-side batch separator, so we split on it ourselves.
        var batches = Regex.Split(script, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase);

        using var connection = new SqlConnection(connectionString);
        connection.Open();

        foreach (var batch in batches)
        {
            if (string.IsNullOrWhiteSpace(batch)) continue;

            using var command = new SqlCommand(batch, connection);
            command.ExecuteNonQuery();
        }
    }
}
