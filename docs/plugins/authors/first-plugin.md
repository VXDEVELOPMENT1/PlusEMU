# Your first plugin

At the end of this page you have a plugin that says hello, its tests pass, and it runs in your hotel.

## What you need

- The .NET SDK 11.0.100 or a later patch. Check it with `dotnet --version`.
- A copy of the PlusEMU repository.
- A Plus emulator to load the plugin into, with access to its server console.

## 1. Make the packages

A plugin uses three packages: `Plus.Plugin.Sdk` to build, `Plus.Plugin.Testing` to test, and `Plus.Plugin.Templates` for `dotnet new`. Until they are on NuGet.org, you make them from the repository into a folder of your own.

1. Get the repository and make the three packages into the folder `~/plus-packages`:

   ```sh
   git clone https://github.com/plus-emulator/PlusEMU.git
   cd PlusEMU
   scripts/pack-plugin-packages.sh ~/plus-packages
   ```

2. Install the template from its package:

   ```sh
   dotnet new install ~/plus-packages/Plus.Plugin.Templates.1.6.0.nupkg
   ```

## 2. Make the plugin

1. Go to the folder where you keep your projects, and make a plugin named `Greeter`:

   ```sh
   dotnet new plus-plugin -n Greeter
   ```

2. Tell NuGet about the package folder for this plugin only. This changes nothing else on your machine:

   ```sh
   cd Greeter
   dotnet new nugetconfig
   dotnet nuget add source ~/plus-packages --name plus-local --configfile nuget.config
   ```

When the packages are on NuGet.org, `dotnet new install Plus.Plugin.Templates` replaces step 1, and step 2.2 is not needed.

NuGet keeps a copy of each package version that it used once. When you make the packages again with the same version, delete the old copies first: `rm -rf ~/.nuget/packages/plus.plugin.sdk ~/.nuget/packages/plus.plugin.testing`.

Use only letters and digits in the name. The plugin id is the name in lower case, here `greeter`.

You get this:

```
Greeter/
  Greeter.slnx
  Greeter/                  the plugin
    Greeter.csproj
    plugin.json             the manifest
    GreeterPlugin.cs        the entry class, settings and texts
    HelloCommand.cs         the command :hello
    WelcomeHandler.cs       a welcome at login
  Greeter.Tests/            the tests, with the fake hotel
    Greeter.Tests.csproj
    GreeterTests.cs
```

## 3. Build and test

```sh
dotnet build
dotnet test
```

The build writes the plugin to `Greeter/bin/Debug/net11.0/greeter.dll`. The tests run the plugin in the fake hotel, without a server. All three tests pass.

## 4. Load the plugin

1. Copy `greeter.dll` into the `plugins` folder of the emulator. The folder is the `Directory` value in the `Plugins` part of `Config/config.json`. By default it is the folder `plugins` in the folder that the emulator runs in. The DLL holds its manifest, so you copy only this one file.
2. Start the emulator. If it runs already, type `plugins reload` in its server console. The emulator then reads the folder again.
3. Type `plugins list` in the server console. You see a line like this:

   ```
   greeter  1.0.0  Active
   ```

4. Log in to the hotel. The plugin shows a notification bubble "Welcome to the hotel" with your name. Go into a room and type `:hello`.

When the state is not `Active`, type `plugins info greeter`. The page [When a plugin fails](failures.md) explains what you see.

## The code of the template

The entry class is the one class that derives from `PluginBase`. The settings and texts classes have values that the owner can change:

<!-- sample: templates/plus-plugin/MyPlugin/MyPluginPlugin.cs -->
```csharp
using Plus.Plugin;

namespace MyPlugin;

public sealed class MyPluginPlugin : PluginBase;

[Settings]
public sealed class MyPluginSettings
{
    public bool WelcomeOnLogin { get; set; } = true;
}

[Texts]
public sealed class MyPluginTexts
{
    public string Welcome { get; set; } = "Welcome to the hotel, {player}!";
    public string Hello { get; set; } = "Hello, {player}!";
}
```

The command `:hello` whispers a text to the player:

<!-- sample: templates/plus-plugin/MyPlugin/HelloCommand.cs -->
```csharp
using Plus.Plugin;

namespace MyPlugin;

[Command("hello", Description = "Says hello to you")]
public sealed class HelloCommand(ITexts<MyPluginTexts> texts) : ICommand
{
    public ValueTask ExecuteAsync(CommandContext context)
    {
        context.Reply(texts.Value.Hello.Format(new { player = context.Player.Name }));

        return ValueTask.CompletedTask;
    }
}
```

The handler of the login event shows the welcome in a notification bubble. A whisper needs a room, and at login the player is in no room yet, so the hotel would drop it:

<!-- sample: templates/plus-plugin/MyPlugin/WelcomeHandler.cs -->
```csharp
using Plus.Plugin;

namespace MyPlugin;

public sealed class WelcomeHandler(ISettings<MyPluginSettings> settings, ITexts<MyPluginTexts> texts) : IEventHandler<PlayerLoggedIn>
{
    public async ValueTask HandleAsync(PlayerLoggedIn e, EventContext context)
    {
        if (settings.Value.WelcomeOnLogin) {
            await e.Player.BubbleAsync(texts.Value.Welcome.Format(new { player = e.Player.Name }));
        }
    }
}
```

The template files use the name `MyPlugin`. `dotnet new` replaces it with your name, and `myplugin` with your id.

## Next steps

- Change the texts and run the tests again.
- Read [How plugin code runs](how-code-runs.md) before you write a handler of your own.
