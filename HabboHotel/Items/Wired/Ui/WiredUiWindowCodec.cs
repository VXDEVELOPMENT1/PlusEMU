using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Plus.HabboHotel.GameClients;

namespace Plus.HabboHotel.Items.Wired.Ui;

/// <summary>The start of a data block: the furni, the type the client sent, the Window Group and the title.</summary>
public readonly record struct WiredUiHeader(uint FurniId, short Type, string Group, string Title)
{
    public WiredUiWindow Window(WiredUiContent content) => new(FurniId, Group, Title, content);
}

/// <summary>The window data block of the UI furni configuration, save and show packets.</summary>
public static class WiredUiWindowCodec
{
    public static void Write(IOutgoingPacket packet, WiredUiWindow window)
    {
        packet.WriteUInteger(BuildersClubItemIds.ToWire(window.FurniId));
        packet.WriteShort((short)window.Type);
        packet.WriteString(window.Group);
        packet.WriteString(window.Title);

        switch (window.Content) {
            case WiredUiNotification notification:
                packet.WriteString(notification.Body);
                packet.WriteString(notification.Primary);
                break;
            case WiredUiWarning warning:
                packet.WriteString(warning.Body);
                packet.WriteString(warning.Primary);
                packet.WriteBoolean(warning.Secondary != null);

                if (warning.Secondary != null) {
                    packet.WriteString(warning.Secondary);
                }

                break;
            case WiredUiConfirmation confirmation:
                packet.WriteString(confirmation.Body);
                packet.WriteString(confirmation.Primary);
                packet.WriteString(confirmation.Secondary);
                break;
            case WiredUiKeyboard keyboard:
                packet.WriteInteger(keyboard.Keys.Length);

                foreach (var key in keyboard.Keys) {
                    packet.WriteInteger(key);
                }

                packet.WriteBoolean(keyboard.BindWasd);
                packet.WriteBoolean(keyboard.Repeat);
                break;
            case WiredUiCutscene cutscene:
                packet.WriteString(cutscene.Id);
                packet.WriteInteger(cutscene.Options.Length);

                foreach (var option in cutscene.Options) {
                    packet.WriteString(option.Id);
                    packet.WriteString(option.Text);
                }

                break;
        }
    }

    /// <summary>Reads the part of a data block that every type has. False when the packet is too short.</summary>
    public static bool TryReadHeader(IIncomingPacket packet, out WiredUiHeader header)
    {
        try {
            header = new(BuildersClubItemIds.FromWire(packet.ReadUInt()), packet.ReadShort(), packet.ReadString(), packet.ReadString());

            return true;
        }
        catch (Exception error) when (error is ArgumentException or IndexOutOfRangeException or EndOfStreamException) {
            header = default;

            return false;
        }
    }

    /// <summary>Reads the rest of a data block in the layout of <paramref name="type"/>. False when the packet does not hold that layout.</summary>
    public static bool TryReadContent(IIncomingPacket packet, WiredUiWindowType type, [NotNullWhen(true)] out WiredUiContent? content)
    {
        try {
            content = ReadContent(packet, type);
        }
        catch (Exception error) when (error is ArgumentException or IndexOutOfRangeException or EndOfStreamException) {
            content = null;
        }

        return content != null;
    }

    private static WiredUiContent? ReadContent(IIncomingPacket packet, WiredUiWindowType type)
    {
        switch (type) {
            case WiredUiWindowType.Notification:
                return new WiredUiNotification(packet.ReadString(), packet.ReadString());
            case WiredUiWindowType.Warning:
                var body = packet.ReadString();
                var primary = packet.ReadString();

                return new WiredUiWarning(body, primary, packet.ReadBool() ? packet.ReadString() : null);
            case WiredUiWindowType.Confirmation:
                return new WiredUiConfirmation(packet.ReadString(), packet.ReadString(), packet.ReadString());
            case WiredUiWindowType.Keyboard:
                var count = packet.ReadInt();

                if (count is < 0 or > WiredUiRules.MaxKeyEntries) {
                    return null;
                }

                var keys = new int[count];

                for (var index = 0; index < count; index++) {
                    keys[index] = packet.ReadInt();
                }

                return new WiredUiKeyboard([.. keys], packet.ReadBool(), packet.ReadBool());
            case WiredUiWindowType.Cutscene:
                var id = packet.ReadString();
                var options = ImmutableArray.CreateBuilder<WiredUiCutsceneOption>();
                var remaining = packet.ReadInt();

                if (remaining < 0) {
                    return null;
                }

                for (; remaining > 0; remaining--) {
                    options.Add(new(packet.ReadString(), packet.ReadString()));
                }

                return new WiredUiCutscene(id, options.ToImmutable());
            default:
                return null;
        }
    }
}
