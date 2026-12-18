using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Plus.Plugins;

/// <summary>A plugin file that Plus does not start, with the reason for the owner.</summary>
public sealed class PluginRejectedException : Exception
{
    public PluginRejectedException(string reason) : base(reason) { }
}

/// <summary>What a plugin says about itself in its plugin.json file.</summary>
public sealed partial record PluginManifest(string Id, string Name, string Version, IReadOnlyList<string> Authors, string Sdk, int Messages)
{
    /// <summary>The SDK version of this emulator. A plugin built for a newer one is refused.</summary>
    public const string HostSdk = "1.5";

    public const int LargestFile = 64 * 1024;

    private const int LongestName = 64;

    private static readonly HashSet<string> ReservedIds = ["plus", "admin", "core", "volt", "system"];

    public static PluginManifest Parse(ReadOnlySpan<byte> json)
    {
        if (json.Length > LargestFile) {
            throw new PluginRejectedException($"The plugin.json file is larger than {LargestFile / 1024} KB.");
        }

        JsonDocument document;

        try {
            var reader = new Utf8JsonReader(json, new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            document = JsonDocument.ParseValue(ref reader);
        }
        catch (JsonException) {
            throw new PluginRejectedException("The plugin.json file is not valid JSON.");
        }

        using (document) {
            try {
                return Read(document.RootElement);
            }
            catch (InvalidOperationException) {
                // A text value with bytes that are not valid text.
                throw new PluginRejectedException("The plugin.json file holds text that cannot be read.");
            }
        }
    }

    private static PluginManifest Read(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object) {
            throw new PluginRejectedException("The plugin.json file must hold one JSON object.");
        }

        var id = Text(root, "id");
        var name = Text(root, "name");
        var version = Text(root, "version");
        var sdk = Text(root, "sdk");

        if (!IdRule().IsMatch(id)) {
            throw new PluginRejectedException($"The id '{id}' is not allowed. An id has 3 to 24 lower-case letters and digits and starts with a letter.");
        }

        if (ReservedIds.Contains(id)) {
            throw new PluginRejectedException($"The id '{id}' is reserved.");
        }

        if (name.Length is 0 or > LongestName) {
            throw new PluginRejectedException($"The name must have 1 to {LongestName} characters.");
        }

        if (!VersionRule().IsMatch(version)) {
            throw new PluginRejectedException($"The version '{version}' is not a semantic version such as 1.2.0.");
        }

        RequireSdk(sdk);

        return new(id, name, version, ReadAuthors(root), sdk, ReadMessages(root));
    }

    private static string Text(JsonElement root, string field) =>
        root.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()!
            : throw new PluginRejectedException($"The plugin.json file needs a text value for '{field}'.");

    private static IReadOnlyList<string> ReadAuthors(JsonElement root)
    {
        if (!root.TryGetProperty("authors", out var authors)) {
            return [];
        }

        if (authors.ValueKind != JsonValueKind.Array || authors.EnumerateArray().Any(author => author.ValueKind != JsonValueKind.String)) {
            throw new PluginRejectedException("The value of 'authors' must be a list of names.");
        }

        return authors.EnumerateArray().Select(author => author.GetString()!).ToArray();
    }

    private static int ReadMessages(JsonElement root)
    {
        if (!root.TryGetProperty("messages", out var messages)) {
            return 0;
        }

        return messages.ValueKind == JsonValueKind.Number && messages.TryGetInt32(out var number) && number >= 0
            ? number
            : throw new PluginRejectedException("The value of 'messages' must be a whole number of 0 or more.");
    }

    private static void RequireSdk(string sdk)
    {
        if (!SdkRule().IsMatch(sdk)) {
            throw new PluginRejectedException($"The sdk version '{sdk}' must have two numbers, such as {HostSdk}.");
        }

        var wanted = System.Version.Parse(sdk);
        var host = System.Version.Parse(HostSdk);

        if (wanted > host) {
            throw new PluginRejectedException($"The plugin needs SDK {sdk}. This emulator has SDK {HostSdk}. Update the emulator.");
        }
    }

    [GeneratedRegex(@"^[a-z][a-z0-9]{2,23}\z")]
    private static partial Regex IdRule();

    [GeneratedRegex(@"^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?(\+[0-9A-Za-z.-]+)?\z")]
    private static partial Regex VersionRule();

    [GeneratedRegex(@"^\d{1,4}\.\d{1,4}\z")]
    private static partial Regex SdkRule();
}

/// <summary>The names that a plugin may give to the things it adds.</summary>
internal static partial class PluginNames
{
    /// <summary>True for a chat command name that a plugin may register.</summary>
    public static bool IsCommandName(string name) => CommandRule().IsMatch(name) && name != ListOfCommands;

    public const string CommandRuleText = "A command name has 1 to 32 lower-case letters, digits and underscores.";

    // The hotel answers ":commands" itself, with the list of commands.
    private const string ListOfCommands = "commands";

    [GeneratedRegex(@"^[a-z0-9_]{1,32}\z")]
    private static partial Regex CommandRule();
}

internal static class PluginManifestReader
{
    private const string ResourceName = "plugin.json";

    /// <summary>Reads the manifest from a plugin DLL as data. The DLL is never loaded as code.</summary>
    public static PluginManifest Read(string assemblyPath)
    {
        byte[] json;

        try {
            using var file = File.OpenRead(assemblyPath);
            using var image = new PEReader(file);
            json = ReadResource(image) ?? throw new PluginRejectedException($"The file has no {ResourceName}. Build the plugin with the Plus plugin SDK.");
        }
        catch (Exception e) when (e is BadImageFormatException or InvalidOperationException or IOException or UnauthorizedAccessException) {
            throw new PluginRejectedException("The file is not a .NET plugin that Plus can read.");
        }

        return PluginManifest.Parse(json);
    }

    private static byte[]? ReadResource(PEReader image)
    {
        if (!image.HasMetadata || image.PEHeaders.CorHeader is not { } header) {
            throw new BadImageFormatException();
        }

        var metadata = image.GetMetadataReader();

        foreach (var handle in metadata.ManifestResources) {
            var resource = metadata.GetManifestResource(handle);

            if (!resource.Implementation.IsNil || metadata.GetString(resource.Name) != ResourceName) {
                continue;
            }

            var reader = image.GetSectionData(header.ResourcesDirectory.RelativeVirtualAddress).GetReader();
            reader.Offset = checked((int)resource.Offset);
            var length = reader.ReadInt32();

            if (length < 0 || length > PluginManifest.LargestFile) {
                throw new PluginRejectedException($"The {ResourceName} file is larger than {PluginManifest.LargestFile / 1024} KB.");
            }

            return reader.ReadBytes(length);
        }

        return null;
    }
}
