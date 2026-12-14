using Microsoft.Data.Sqlite;

namespace TaleGraph.Infrastructure;

internal static class ProjectCoverStorage
{
    public const int MaxBytes = 8 * 1024 * 1024;

    public static byte[]? Read(string path)
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false,
            DefaultTimeout = 1,
        };

        using var connection = new SqliteConnection(connectionString.ToString());
        try
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT CASE WHEN length(CoverImage) BETWEEN 1 AND $maxBytes THEN CoverImage END
                FROM Projects ORDER BY Id LIMIT 1
                """;
            command.Parameters.AddWithValue("$maxBytes", MaxBytes);
            return command.ExecuteScalar() as byte[];
        }
        catch (SqliteException)
        {
            // A recent file may be missing, locked, or predate the cover migration.
            return null;
        }
    }
}
