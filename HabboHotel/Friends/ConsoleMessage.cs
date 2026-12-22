namespace Plus.HabboHotel.Friends;

/// <summary>What a console message shows: text, or a Habbicon. A Habbicon keeps its ":name:" text for the staff log.</summary>
public readonly record struct ConsoleContent(string Text, int HabbiconId = 0)
{
    public bool IsHabbicon => HabbiconId > 0;
}

/// <summary>A logged console message as the client receives it. The id is the console log id, so the client can page older messages.</summary>
public sealed record ConsoleMessage(int Id, int SenderId, string SenderName, string SenderFigure, ConsoleContent Content, int SecondsAgo);
