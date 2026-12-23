using SpaFlow.Database;

var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__SpaFlow");
if (string.IsNullOrWhiteSpace(connectionString))
{
    Console.Error.WriteLine("Set the ConnectionStrings__SpaFlow environment variable.");
    return 1;
}

DatabaseMigrator.Migrate(connectionString);

// Used by the containers: the API then runs without administrator rights.
var loginPassword = Environment.GetEnvironmentVariable("SPAFLOW_APP_LOGIN_PASSWORD");
if (!string.IsNullOrWhiteSpace(loginPassword))
    ApplicationLogin.Ensure(connectionString, "spaflow_app", loginPassword);

if (args.Contains("seed"))
{
    var password = Environment.GetEnvironmentVariable("SPAFLOW_SEED_PASSWORD");
    if (string.IsNullOrWhiteSpace(password))
    {
        Console.Error.WriteLine("Set the SPAFLOW_SEED_PASSWORD environment variable to seed demo accounts.");
        return 1;
    }

    DevelopmentSeed.Run(connectionString, password);
}

return 0;
