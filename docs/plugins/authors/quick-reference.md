# Quick reference

The most used commands, names and rules on one page. Each line links to the page with the details.

## Commands

| What | Command |
|---|---|
| Make the packages (until they are on NuGet.org) | `scripts/pack-plugin-packages.sh ~/plus-packages` |
| Install the template | `dotnet new install ~/plus-packages/Plus.Plugin.Templates.1.6.0.nupkg` |
| Make a plugin | `dotnet new plus-plugin -n Greeter` |
| Build, with the [build checks](build-checks.md) as errors | `dotnet build -warnaserror` |
| Test in the [fake hotel](testing.md) | `dotnet test` |
| Load it in the hotel | copy `greeter.dll` to `plugins/`, then `plugins reload` in the server console |

## The plugin id

- 3 to 24 lower-case letters and digits. It starts with a letter. No hyphen.
- Not `plus`, `admin`, `core`, `volt` or `system`.
- The server part and the client part of one plugin use the same id.
- The id starts every name that the plugin adds: `<id>.<word>` for permission keys, messages, RCON commands and once-only keys, `--<id>-<word>` for the theme values of its client part.

## The three kinds of add-on

| | Theme | Client plugin (Volt) | Server plugin |
|---|---|---|---|
| Manifest | `theme.json` | `plugin.json` | `plugin.json` |
| Version field | `contract`: the version of the theme contract | `api`: the version of the client API | `sdk`: the version of this SDK |
| Messages between the parts | - | made from `messages.json` | `[Message]` records, written to `messages.json` |
| Placeholders in texts | - | `%name%` | `{name}`, filled by `Format(new { name })` |
| Stop an action | - | a client hook | `e.Cancel(reason)` in a [hook](hooks.md) |
| Order of hooks | - | `order` | `[HookOptions(Order = n)]`, lower runs first |

The three version fields have different names on purpose: each one names the contract that its kind is built against.

## The attributes and interfaces you use most

| To | Use | Page |
|---|---|---|
| Add a chat command | `[Command("name")]` and `ICommand` or `ICommand<TArguments>` | [Commands](commands.md) |
| React to something that happened | `IEventHandler<TEvent>` | [Events](events.md) |
| Stop or change an action | `IHook<THook>` | [Hooks](hooks.md) |
| Keep data per player | `[PlayerData("name")]` on a class, read with `player.Data<T>()` | [Storage](storage.md) |
| Keep other data | `[Table("name")]` and `IStorage` | [Storage](storage.md) |
| Let the owner set values | `[Settings]` and `ISettings<T>` | [Settings and texts](settings-and-texts.md) |
| Let the owner change texts | `[Texts]` and `ITexts<T>`, with `{name}` placeholders | [Settings and texts](settings-and-texts.md) |
| Declare a permission key | `[PermissionKey]` on a `const string` field | [Permission keys](permission-keys.md) |
| List the commands a player may use | `await player.CommandsAsync()` | [Commands](commands.md#the-commands-a-player-may-use) |
| Give a reward once | `IPlayerActions` with a `OnceKey` | [Giving and taking](rewards.md) |
| Fill a room with avatars without an account | `await rooms.AddTemporaryAvatarsAsync(roomId, avatars)` | [The rooms API](rooms.md#temporary-avatars) |
| Show an effect on an avatar in its room | `await players.Actions.ShowEffectAsync(player, effectId)`, 0 takes it off | [Giving and taking](rewards.md#show-an-effect-in-the-room) |
| Read the time | `TimeProvider` | [How plugin code runs](how-code-runs.md#the-time) |
| Work again and again | `[Schedule("hh:mm:ss")]` and `IScheduledJob` | [Scheduled jobs](scheduled-jobs.md) |
| Talk with the client part | `[Message]` records, `IClientMessages`, `IMessageHandler<T>`, `IRequest<TAnswer>` and `IRequestHandler<TRequest, TAnswer>` | [Messages to the client part](client-messages.md) |
| Answer a website | `[RconCommand("id.name")]` and `IRconCommand` | [RCON commands](rcon-commands.md) |

## One message, both sides

The server part declares a request and answers it. The client part asks with the same name, and its types come from `messages.json`:

<!-- sample: docs/plugins/authors/samples/Guide/Messages.cs#infostand -->
```csharp
/// <summary>The client part asks for the points of the player whose info stand is open.</summary>
[Message("guide.points_of")]
public sealed record PointsOfRequest(PlayerId Player) : IRequest<PointsOf>;

public sealed record PointsOf(long Points);

public sealed class InfoStandPoints(IStorage storage) : IRequestHandler<PointsOfRequest, PointsOf>
{
    public async ValueTask<PointsOf> HandleAsync(PointsOfRequest request, MessageContext context) =>
        new((await storage.Table<PointsRow>().GetAsync(request.Player))?.Points ?? 0);
}
```

```ts
const answer = await volt.messages.request(messages.pointsOf, { player: avatar.userId }); // answer.points
```

## Limits

The time limits and sizes are on [Limits](limits.md). The two that matter most: a hook has 2 ms and makes no calls, and a message from a client part has at most 8 KB of JSON.
