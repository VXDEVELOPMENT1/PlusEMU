# The manifest

The manifest is the file `plugin.json` next to the project file of the plugin. It names the plugin. The build puts it into the DLL, so the owner copies only the DLL. A project without `plugin.json` does not build.

<!-- sample: docs/plugins/authors/samples/Guide/plugin.json -->
```json
{
  "id": "guide",
  "name": "Guide",
  "version": "1.0.0",
  "authors": ["Plus"],
  "sdk": "1.4",
  "messages": 1
}
```

## The fields

| Field | Needed | Rule |
|---|---|---|
| `id` | yes | 3 to 24 lower-case letters and digits. It starts with a letter. `plus`, `admin`, `core`, `volt` and `system` are not allowed. |
| `name` | yes | 1 to 64 characters. The owner sees it in `plugins list`. |
| `version` | yes | A semantic version, such as `1.2.0`. |
| `sdk` | yes | The SDK version that you built against, such as `1.6`. The emulator refuses a plugin that needs a newer SDK. |
| `authors` | no | A list of names. |
| `messages` | no | A whole number for a plugin with a client part. See [Messages to the client part](client-messages.md). |

## The id

The id names everything that the plugin adds to the hotel:

- Its tables are `plg_<id>_<name>` in the database.
- Its settings and texts are stored as `plugin.<id>.<name>`.
- Its own permission keys start with `<id>.`, such as `guide.give`.
- Its RCON commands and its messages start with `<id>.`.

Two plugins cannot have the same id. Do not change the id of a plugin that is in use: the hotel then sees a new plugin, with no tables and no settings.

## The name of the DLL

Give the DLL the name of the id. Set it in the project file:

```xml
<AssemblyName>guide</AssemblyName>
```

## The project file

A plugin project is a normal class library with one package:

<!-- sample: templates/plus-plugin/MyPlugin/MyPlugin.csproj -->
```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <TargetFramework>net11.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <!-- The DLL has the name of the plugin id. -->
    <AssemblyName>myplugin</AssemblyName>
    <RootNamespace>MyPlugin</RootNamespace>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Plus.Plugin.Sdk" Version="1.6.0" />
  </ItemGroup>

</Project>
```

The package does three things on its own:

- It puts `plugin.json` into the DLL, and stops the build when the file is missing.
- It switches on `EnableDynamicLoading`, which a plugin needs.
- It keeps the SDK DLL out of the build output. The emulator brings its own copy of the SDK.

A plugin can use other NuGet packages. Copy their DLLs together with the plugin DLL into a folder of the same name, for example `plugins/guide/guide.dll`.
