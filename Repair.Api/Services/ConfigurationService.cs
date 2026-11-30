using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Repair.Models.Settings;
using Repair.Persistence.Services;

namespace Repair.Api.Services;

/// <summary>
/// Handles application configuration loading and file creation.
/// </summary>
public class ConfigurationService(Assembly resourceAssembly) : DatabaseConfigurationService
{
    public const string REPORT_DATA_SECTION = "ReportData";
    private const string APP_SETTINGS_FILE = "appsettings.json";
    private const string README_FILE = "README.md";

    /// <summary>
    /// Builds and returns the application configuration from the local app data folder.
    /// </summary>
    public IConfiguration BuildConfiguration()
    {
        IConfigurationBuilder configBuilder = new ConfigurationBuilder();

        configBuilder.AddEnvironmentVariables();

        if (!IsRunningInCi())
        {
            EnsureAppSettingsFileExists();
            CopyReadmeFile();

            string fullAppFilePath = Path.Combine(GetApplicationDataPath(), APP_SETTINGS_FILE);

            configBuilder.AddJsonFile(fullAppFilePath, false, true);
        }

        return configBuilder.Build();
    }

    private void CopyReadmeFile()
    {
        using Stream? stream = resourceAssembly.GetManifestResourceStream(README_FILE);

        if (stream is null)
        {
            return;
        }

        string readmePath = Path.Combine(GetApplicationDataPath(), README_FILE);

        Directory.CreateDirectory(GetApplicationDataPath());

        using FileStream fileStream = File.Create(readmePath);
        stream.CopyTo(fileStream);
    }

    private bool IsRunningInCi()
    {
        return string.Equals(Environment.GetEnvironmentVariable("CI"), "true", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Ensures the appsettings file exists and contains required sections.
    /// </summary>
    private void EnsureAppSettingsFileExists()
    {
        string fullAppFilePath = Path.Combine(GetApplicationDataPath(), APP_SETTINGS_FILE);

        if (!File.Exists(fullAppFilePath))
        {
            CreateFile(fullAppFilePath, CreateDefaultAppSettings());
            return;
        }

        EnsureReportDataSectionExists(fullAppFilePath);
    }

    private object CreateDefaultAppSettings()
    {
        return new
        {
            ReportData = new ReportDataSettings(),
        };
    }

    private void EnsureReportDataSectionExists(string fullAppFilePath)
    {
        string json = File.ReadAllText(fullAppFilePath);

        Dictionary<string, JsonElement>? appSettings =
            JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json);

        if (appSettings?.ContainsKey(REPORT_DATA_SECTION) == true)
        {
            return;
        }

        Dictionary<string, object> updatedSettings = appSettings?.ToDictionary(x => x.Key, x => (object) x.Value) ?? [];

        updatedSettings[REPORT_DATA_SECTION] = new ReportDataSettings();

        CreateFile(fullAppFilePath, updatedSettings);
    }

    /// <summary>
    /// Creates a JSON file with the supplied template content.
    /// </summary>
    private void CreateFile(string path, object template)
    {
        string templateContent = JsonSerializer.Serialize(template, new JsonSerializerOptions
        {
            WriteIndented = true,
        });

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, templateContent);
    }
}
