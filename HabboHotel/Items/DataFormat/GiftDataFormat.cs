using System.Collections.Immutable;

namespace Plus.HabboHotel.Items.DataFormat;

/// <summary>
/// A gift. It is stored as text with the char 5 as separator: recipient, message, sender id, content definition id, sprite id, box id, ribbon id,
/// then the sender name, the sender figure and the product code. Older gifts stop after the ribbon id.
/// The client gets a map of the message and the sender. The product code stays on the server, because the client reads that key as the
/// numeric furni type id and would lose the gift's name and icon.
/// </summary>
public sealed class GiftDataFormat : LegacyDataFormat
{
    private const char Separator = (char)5;

    public override FurniDataStructure StructureType => FurniDataStructure.Map;

    public ImmutableArray<KeyValuePair<string, string>> WireMap()
    {
        var fields = Data.Split(Separator);
        var map = ImmutableArray.CreateBuilder<KeyValuePair<string, string>>(5);

        map.Add(new("MESSAGE", fields.Length > 1 ? fields[1] : ""));
        map.Add(new("EXTRA_PARAM", ""));

        if (fields.Length > 8 && fields[8].Length > 0) {
            map.Add(new("PURCHASER_FIGURE", fields[8]));
        }

        map.Add(new("state", "0"));

        if (fields.Length > 7 && fields[7].Length > 0) {
            map.Add(new("PURCHASER_NAME", fields[7]));
        }

        return map.ToImmutable();
    }
}
