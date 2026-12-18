using System.Text.Json;
using Dapper;
using Plus.Database;

namespace Plus.HabboHotel.Items.Wired.Ui;

/// <summary>The window of each UI furni as one row of <c>wired_item_configurations</c>, named by the furni's classname.</summary>
public sealed class DatabaseWiredUiWindowStore(IDatabase database) : IWiredUiWindowStore
{
    private const int SchemaVersion = 1;

    private static readonly JsonSerializerOptions Json = new() { RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true };

    public WiredUiWindow? Load(uint itemId)
    {
        using var connection = database.Connection();
        var json = connection.QuerySingleOrDefault<string>("SELECT configuration FROM wired_item_configurations WHERE item_id=@itemId AND schema_version=@SchemaVersion",
            new { itemId, SchemaVersion });

        try {
            return json is not null && JsonSerializer.Deserialize<StoredWindow>(json, Json) is { } stored ? new(itemId, stored.Group, stored.Title, stored.Content) : null;
        }
        catch (Exception error) when (error is JsonException or NotSupportedException) {
            return null;
        }
    }

    public void Save(WiredUiWindow window, string classname)
    {
        using var connection = database.Connection();
        connection.Execute("INSERT INTO wired_item_configurations (item_id, box_name, schema_version, configuration) VALUES (@Id, @Name, @Version, @Json) "
            + "ON DUPLICATE KEY UPDATE box_name=@Name, schema_version=@Version, configuration=@Json",
            new { Id = window.FurniId, Name = classname, Version = SchemaVersion, Json = JsonSerializer.Serialize(new StoredWindow(window.Group, window.Title, window.Content), Json) });
    }

    private sealed record StoredWindow(string Group, string Title, WiredUiContent Content);
}
