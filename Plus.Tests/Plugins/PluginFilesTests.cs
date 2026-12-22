using System.Text;
using Plus.Plugins;
using Xunit;

namespace Plus.Tests.Plugins;

public sealed class PluginFilesTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("plus-plugin-files-").FullName;

    private static string TestPlugin(string id) => Path.Combine(AppContext.BaseDirectory, "testplugins", id + ".dll");

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private static PluginManifest Parse(string json) => PluginManifest.Parse(Encoding.UTF8.GetBytes(json));

    private static string Manifest(string id = "levels", string version = "1.2.0", string sdk = "1.0", string name = "Level System") =>
        $$"""{ "id": "{{id}}", "name": "{{name}}", "version": "{{version}}", "authors": ["Example Author"], "sdk": "{{sdk}}" }""";

    [Fact]
    public void AManifestGivesItsValues()
    {
        var manifest = Parse("""{ "id": "levels", "name": "Level System", "version": "1.2.0-beta.1", "authors": ["A", "B"], "sdk": "1.0", "messages": 3, "later": true }""");

        Assert.Equal("levels", manifest.Id);
        Assert.Equal("Level System", manifest.Name);
        Assert.Equal("1.2.0-beta.1", manifest.Version);
        Assert.Equal(new[] { "A", "B" }, manifest.Authors);
        Assert.Equal("1.0", manifest.Sdk);
        Assert.Equal(3, manifest.Messages);
    }

    [Fact]
    public void AManifestWithoutAMessagesNumberHasZero() => Assert.Equal(0, Parse(Manifest()).Messages);

    [Theory]
    [InlineData("ab")]
    [InlineData("Levels")]
    [InlineData("1levels")]
    [InlineData("level-system")]
    [InlineData("level_system")]
    [InlineData("averyveryverylongpluginidx")]
    [InlineData("")]
    public void AnIdThatBreaksTheRuleIsRefused(string id) =>
        Assert.Contains("id", Assert.Throws<PluginRejectedException>(() => Parse(Manifest(id: id))).Message);

    [Theory]
    [InlineData("plus")]
    [InlineData("admin")]
    [InlineData("core")]
    [InlineData("volt")]
    [InlineData("system")]
    public void AReservedIdIsRefused(string id) =>
        Assert.Contains("reserved", Assert.Throws<PluginRejectedException>(() => Parse(Manifest(id: id))).Message);

    [Theory]
    [InlineData("1")]
    [InlineData("1.2")]
    [InlineData("v1.2.3")]
    [InlineData("1.2.x")]
    public void AVersionThatIsNotSemanticIsRefused(string version) =>
        Assert.Contains("version", Assert.Throws<PluginRejectedException>(() => Parse(Manifest(version: version))).Message);

    [Theory]
    [InlineData("1.7")]
    [InlineData("2.0")]
    public void APluginBuiltForANewerSdkIsRefusedWithBothVersions(string sdk)
    {
        var message = Assert.Throws<PluginRejectedException>(() => Parse(Manifest(sdk: sdk))).Message;

        Assert.Contains(sdk, message);
        Assert.Contains(PluginManifest.HostSdk, message);
    }

    [Theory]
    [InlineData("1.0")]
    [InlineData("1.1")]
    [InlineData("1.2")]
    [InlineData("1.3")]
    [InlineData("1.4")]
    [InlineData("1.5")]
    [InlineData("1.6")]
    public void APluginBuiltForSdk1Point6OrOlderLoads(string sdk) => Assert.Equal(sdk, Parse(Manifest(sdk: sdk)).Sdk);

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("""{ "id": "levels" }""")]
    [InlineData("""{ "id": 5, "name": "x", "version": "1.0.0", "authors": [], "sdk": "1.0" }""")]
    [InlineData("""{ "id": "levels", "name": "", "version": "1.0.0", "authors": [], "sdk": "1.0" }""")]
    [InlineData("""{ "id": "levels", "name": "x", "version": "1.0.0", "authors": [], "sdk": "one" }""")]
    public void ABrokenManifestIsRefused(string json) => Assert.Throws<PluginRejectedException>(() => Parse(json));

    [Fact]
    public void AManifestAboveTheSizeLimitIsRefused() =>
        Assert.Throws<PluginRejectedException>(() => PluginManifest.Parse(new byte[PluginManifest.LargestFile + 1]));

    [Fact]
    public void TheManifestIsReadFromAPluginFileWithoutLoadingIt()
    {
        var manifest = PluginManifestReader.Read(TestPlugin("echo"));

        Assert.Equal("echo", manifest.Id);
        Assert.Equal("1.2.3", manifest.Version);
        Assert.DoesNotContain(AppDomain.CurrentDomain.GetAssemblies(), assembly => assembly.GetName().Name == "echo");
    }

    [Fact]
    public void AFileThatIsNotADotNetAssemblyIsRefused()
    {
        var file = Path.Combine(_root, "notes.dll");
        File.WriteAllText(file, "this is not a plugin");

        Assert.Throws<PluginRejectedException>(() => PluginManifestReader.Read(file));
    }

    [Fact]
    public void AnAssemblyWithoutAManifestIsRefused()
    {
        var message = Assert.Throws<PluginRejectedException>(() => PluginManifestReader.Read(typeof(PluginManifest).Assembly.Location)).Message;

        Assert.Contains("plugin.json", message);
    }

    [Fact]
    public void TheFolderGivesSingleFilesAndFoldersAndSkipsTheRest()
    {
        File.Copy(TestPlugin("echo"), Path.Combine(_root, "echo.dll"));
        Directory.CreateDirectory(Path.Combine(_root, "faulty"));
        File.Copy(TestPlugin("faulty"), Path.Combine(_root, "faulty", "faulty.dll"));
        File.WriteAllText(Path.Combine(_root, "faulty", "helper.dll"), "a library the plugin brings");
        File.WriteAllText(Path.Combine(_root, "readme.txt"), "not a plugin");
        File.WriteAllText(Path.Combine(_root, "state.json"), "{}");
        Directory.CreateDirectory(Path.Combine(_root, ".staging", "echo"));
        File.Copy(TestPlugin("echo"), Path.Combine(_root, ".staging", "echo", "echo.dll"));

        var found = PluginDiscovery.Scan(_root);

        Assert.Equal(new[] { "echo", "faulty" }, found.Select(candidate => candidate.Manifest?.Id).Order());
        Assert.All(found, candidate => Assert.Null(candidate.Rejection));
        Assert.Equal(Path.Combine(_root, "faulty", "faulty.dll"), found.Single(candidate => candidate.Manifest!.Id == "faulty").AssemblyPath);
        Assert.Equal(Path.Combine(_root, "faulty"), found.Single(candidate => candidate.Manifest!.Id == "faulty").Path);
    }

    [Fact]
    public void AFolderWithoutADllOfItsOwnNameIsRejectedWithAReason()
    {
        Directory.CreateDirectory(Path.Combine(_root, "wardrobe"));
        File.Copy(TestPlugin("echo"), Path.Combine(_root, "wardrobe", "other.dll"));

        var candidate = Assert.Single(PluginDiscovery.Scan(_root));

        Assert.Null(candidate.Manifest);
        Assert.Contains("wardrobe.dll", candidate.Rejection);
    }

    [Fact]
    public void ABrokenFileIsRejectedAndTheOthersAreStillFound()
    {
        File.WriteAllText(Path.Combine(_root, "broken.dll"), "junk");
        File.Copy(TestPlugin("echo"), Path.Combine(_root, "echo.dll"));

        var found = PluginDiscovery.Scan(_root);

        Assert.Equal(2, found.Count);
        Assert.NotNull(found.Single(candidate => candidate.Path.EndsWith("broken.dll")).Rejection);
        Assert.Equal("echo", found.Single(candidate => candidate.Path.EndsWith("echo.dll")).Manifest?.Id);
    }

    [Fact]
    public void TheSecondPluginWithTheSameIdIsRejected()
    {
        File.Copy(TestPlugin("echo"), Path.Combine(_root, "a-echo.dll"));
        File.Copy(TestPlugin("echo"), Path.Combine(_root, "b-echo.dll"));

        var found = PluginDiscovery.Scan(_root);

        Assert.Null(found.Single(candidate => candidate.Path.EndsWith("a-echo.dll")).Rejection);
        Assert.Contains("a-echo.dll", found.Single(candidate => candidate.Path.EndsWith("b-echo.dll")).Rejection);
    }

    [Fact]
    public void AMissingFolderHasNoPlugins() => Assert.Empty(PluginDiscovery.Scan(Path.Combine(_root, "missing")));

    [Fact]
    public void TheStagedCopyStaysWhenTheOwnerReplacesTheFile()
    {
        var source = Path.Combine(_root, "echo.dll");
        File.Copy(TestPlugin("echo"), source);
        var staging = new PluginStaging(Path.Combine(_root, ".staging"));
        var candidate = Assert.Single(PluginDiscovery.Scan(_root));

        var staged = staging.Stage(candidate);
        var bytes = File.ReadAllBytes(staged);
        File.Copy(TestPlugin("faulty"), source, overwrite: true);

        Assert.NotEqual(source, staged);
        Assert.Equal(bytes, File.ReadAllBytes(staged));
        Assert.True(File.Exists(staging.Stage(candidate)));
    }

    [Fact]
    public void TheSameFilesGiveTheSameCopyAndChangedFilesGiveANewOne()
    {
        var source = Path.Combine(_root, "echo.dll");
        File.Copy(TestPlugin("echo"), source);
        var staging = new PluginStaging(Path.Combine(_root, ".staging"));

        var first = staging.Stage(Assert.Single(PluginDiscovery.Scan(_root)));
        var second = staging.Stage(Assert.Single(PluginDiscovery.Scan(_root)));
        File.AppendAllText(Path.Combine(_root, "echo.dll"), "changed");
        var changed = staging.Stage(new(source, source, PluginManifestReader.Read(first), null));

        Assert.Equal(first, second);
        Assert.NotEqual(first, changed);
        Assert.True(File.Exists(first));
    }

    [Fact]
    public void AFolderPluginIsStagedWithTheFilesItBrings()
    {
        var folder = Path.Combine(_root, "faulty");
        Directory.CreateDirectory(Path.Combine(folder, "data"));
        File.Copy(TestPlugin("faulty"), Path.Combine(folder, "faulty.dll"));
        File.WriteAllText(Path.Combine(folder, "helper.dll"), "library");
        File.WriteAllText(Path.Combine(folder, "data", "table.txt"), "nested");

        var staged = new PluginStaging(Path.Combine(_root, ".staging")).Stage(Assert.Single(PluginDiscovery.Scan(_root)));

        Assert.Equal("faulty.dll", Path.GetFileName(staged));
        Assert.Equal("library", File.ReadAllText(Path.Combine(Path.GetDirectoryName(staged)!, "helper.dll")));
        Assert.Equal("nested", File.ReadAllText(Path.Combine(Path.GetDirectoryName(staged)!, "data", "table.txt")));
    }

    [Fact]
    public void PruningDeletesTheCopiesThatAreNotInUse()
    {
        var source = Path.Combine(_root, "echo.dll");
        File.Copy(TestPlugin("echo"), source);
        var staging = new PluginStaging(Path.Combine(_root, ".staging"));
        var old = staging.Stage(Assert.Single(PluginDiscovery.Scan(_root)));
        File.AppendAllText(source, "changed");
        var current = staging.Stage(new(source, source, PluginManifestReader.Read(old), null));

        staging.Prune([current]);

        Assert.False(File.Exists(old));
        Assert.True(File.Exists(current));
    }

    [Fact]
    public void TheOwnerChoicesAreReadBackAsWritten()
    {
        var file = new PluginStateFile(Path.Combine(_root, "state.json"));

        file.Write(new(new HashSet<string> { "levels" }, new HashSet<string> { "wardrobe", "ball" }));
        file.Write(new(new HashSet<string> { "levels", "echo" }, new HashSet<string> { "ball" }));
        var choices = new PluginStateFile(Path.Combine(_root, "state.json")).Read();

        Assert.Equal(new[] { "echo", "levels" }, choices.Disabled.Order());
        Assert.Equal(new[] { "ball" }, choices.RunAlone);
        Assert.Equal(new[] { "state.json" }, Directory.GetFiles(_root).Select(Path.GetFileName));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{ broken")]
    [InlineData("""{ "disabled": 5 }""")]
    public void AMissingOrBrokenChoicesFileGivesNoChoices(string? content)
    {
        var path = Path.Combine(_root, "state.json");

        if (content != null) {
            File.WriteAllText(path, content);
        }

        var choices = new PluginStateFile(path).Read();

        Assert.Empty(choices.Disabled);
        Assert.Empty(choices.RunAlone);
    }
}
