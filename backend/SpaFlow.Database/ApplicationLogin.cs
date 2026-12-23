using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace SpaFlow.Database;

/// <summary>The SQL login the API signs in with. It gets the spaflow_api role and nothing else.</summary>
public static partial class ApplicationLogin
{
    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_]{0,99}$")]
    private static partial Regex SafeName();

    public static void Ensure(string connectionString, string name, string password)
    {
        if (!SafeName().IsMatch(name))
            throw new ArgumentException("The login name may contain only letters, digits and underscores.");
        if (password.Length is < 12 or > 120)
            throw new ArgumentException("The login password must be 12 to 120 characters.");

        using var connection = new SqlConnection(connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        // CREATE LOGIN takes no parameters, so the statement is built in SQL, where QUOTENAME escapes both values.
        command.CommandText = """
            DECLARE @login NVARCHAR(130) = QUOTENAME(@name), @secret NVARCHAR(260) = QUOTENAME(@password, '''');
            DECLARE @sql NVARCHAR(MAX) =
                CASE WHEN SUSER_ID(@name) IS NULL THEN N'CREATE LOGIN ' ELSE N'ALTER LOGIN ' END
                + @login + N' WITH PASSWORD = ' + @secret + N';';
            IF USER_ID(@name) IS NULL SET @sql += N'CREATE USER ' + @login + N' FOR LOGIN ' + @login + N';';
            SET @sql += N'ALTER ROLE spaflow_api ADD MEMBER ' + @login + N';';
            EXEC sys.sp_executesql @sql;
            """;
        command.Parameters.AddWithValue("@name", name);
        command.Parameters.AddWithValue("@password", password);
        command.ExecuteNonQuery();
    }
}
