using System.Text.Json;
using MySqlConnector;

namespace BC_RPS.Models;

public sealed class AppSettings
{
    public DatabaseSettings Database { get; set; } = new();
    public SerialSettings Serial { get; set; } = new();

    public static AppSettings Load(string? filePath = null)
    {
        var path = filePath ?? Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        if (!File.Exists(path))
        {
            return new AppSettings();
        }

        var json = File.ReadAllText(path);
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };

        return JsonSerializer.Deserialize<AppSettings>(json, options) ?? new AppSettings();
    }
}

public sealed class DatabaseSettings
{
    public string Server { get; set; } = "127.0.0.1";
    public uint Port { get; set; } = 3306;
    public string Database { get; set; } = "bc_rps_db";
    public string UserId { get; set; } = "root";
    public string Password { get; set; } = string.Empty;

    public string BuildConnectionString()
    {
        var builder = new MySqlConnectionStringBuilder
        {
            Server = Server,
            Port = Port,
            Database = Database,
            UserID = UserId,
            Password = Password,
            ConnectionTimeout = 5,
            DefaultCommandTimeout = 10,
            SslMode = MySqlSslMode.Preferred,
            CharacterSet = "utf8mb4"
        };

        return builder.ConnectionString;
    }
}

public sealed class SerialSettings
{
    public int DefaultBaudRate { get; set; } = 115200;
}
