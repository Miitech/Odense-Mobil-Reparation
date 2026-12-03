using Microsoft.EntityFrameworkCore;

namespace Repair.Persistence.Services;

/// <summary>
///     Configures database options and the shared application data path.
/// </summary>
public class DatabaseConfigurationService
{
    private const string SHARED_ROOT_FOLDER_NAME = "Fang Software";
    private const string APP_FOLDER_NAME = "Odense Mobil Rep";
    private const string RELEASE_DATABASE_FILE_NAME = "repair.db";
    private const string DEBUG_DATABASE_FILE_NAME = "repair-dev.db";

    /// <summary>
    ///     Configures the database options.
    /// </summary>
    public void ConfigureDatabaseOptions(DbContextOptionsBuilder options)
    {
        Directory.CreateDirectory(GetApplicationDataPath());

        string databaseFileName = RELEASE_DATABASE_FILE_NAME;

#if DEBUG
        databaseFileName = DEBUG_DATABASE_FILE_NAME;
#endif

        string databasePath = Path.Combine(GetApplicationDataPath(), databaseFileName);

        options.UseSqlite($"Data Source={databasePath}");

#if DEBUG
        options.EnableSensitiveDataLogging();
        options.EnableDetailedErrors();
#endif
    }

    /// <summary>
    ///     Returns the application data path used for configuration files.
    /// </summary>
    public string GetApplicationDataPath()
    {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            SHARED_ROOT_FOLDER_NAME, APP_FOLDER_NAME);
    }
}
