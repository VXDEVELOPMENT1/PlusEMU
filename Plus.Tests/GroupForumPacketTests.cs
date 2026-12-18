using System.Reflection;
using System.Text.Json;
using Dapper;
using Microsoft.Extensions.Logging.Abstractions;
using Plus.Communication.Packets;
using Plus.Communication.Packets.Incoming;
using Plus.Communication.Packets.Incoming.Groups.Forums;
using Plus.Communication.Packets.Outgoing;
using Plus.Communication.Packets.Outgoing.Groups.Forums;
using Plus.HabboHotel.Groups.Forums;
using Plus.HabboHotel.Moderation;
using Plus.HabboHotel.Permissions;
using Plus.HabboHotel.Rooms.Chat.Filter;
using Plus.HabboHotel.Users;
using Xunit;
using static Plus.Tests.HabbiconTestSupport;

namespace Plus.Tests
{
    public sealed class GroupForumPacketTests
    {
        private static readonly DateTimeOffset Now = new(2026, 10, 7, 12, 0, 0, TimeSpan.Zero);
        private static readonly GroupForumSnapshot Forum = new(10, "Forum", "Description", "badge", 3, 9, 5, 9, 7, "Last", 60,
            new(1, 1, 2, 2), "read", "post", "start", "moderate", true, false);
        private static readonly ForumThreadSnapshot Thread = new(20, 7, "Author", "Thread", true, false, 10, 3, 2, 9, 8, "Last", 5, 10, 9, "Mod", 2);
        private static readonly ForumMessageSnapshot Message = new(9, 2, 7, "Author", "figure", 10, "Content", 20, 9, "Mod", 2, 4);
        private static readonly object[] ForumFields = [10, "Forum", "Description", "badge", 3, 0, 9, 5, 9, 7, "Last", 60];
        private static readonly object[] ThreadFields = [20, 7, "Author", "Thread", true, false, 10, 3, 2, 9, 8, "Last", 5, (byte)10, 9, "Mod", 2];
        private static readonly object[] MessageFields = [9, 2, 7, "Author", "figure", 10, "Content", (byte)20, 9, "Mod", 2, 4];

        [Fact]
        public void EveryForumResponseMatchesTheOfficialParserFieldOrder()
        {
            Check(new ForumDataComposer(Forum), [.. ForumFields, 1, 1, 2, 2, "read", "post", "start", "moderate", "", true, false]);
            Check(new ForumsListDataComposer(new(2, 8, 3, [Forum with { Score = 4 }])), [2, 8, 3, 1, 10, "Forum", "", "badge", 3, 4, .. ForumFields[6..]]);
            Check(new ThreadsListDataComposer(new(10, 2, [Thread])), [10, 2, 1, .. ThreadFields]);
            Check(new ThreadDataComposer(new(10, 20, 3, [Message])), [10, 20, 3, 1, .. MessageFields]);
            Check(new ThreadCreatedComposer(10, Thread), [10, .. ThreadFields]);
            Check(new ThreadUpdatedComposer(10, Thread), [10, .. ThreadFields]);
            Check(new ThreadReplyComposer(10, 20, Message), [10, 20, .. MessageFields]);
            Check(new PostUpdatedComposer(10, 20, Message), [10, 20, .. MessageFields]);
            Check(new ForumsUnreadCountComposer(8), [8]);
        }

        [Fact]
        public async Task AllRequestHandlersDecodeDistinctFieldsInOfficialOrder()
        {
            var calls = new List<(string Name, object?[] Args)>();
            var service = CatalogSnapshotTestSupport.Proxy<IGroupForumService>((name, args) => { calls.Add((name, args)); return null; });
            var (client, _) = Session(new Habbo { Id = 7, Access = UserAccess.Empty });
            var cases = new (IPacketEvent Handler, object[] Values, string Method)[] {
                (new GetForumStatsEvent(service), [10], "ShowForum"),
                (new GetForumsListDataEvent(service), [2, 3, 4], "ShowForums"),
                (new GetThreadsListDataEvent(service), [10, 3, 4], "ShowThreads"),
                (new GetThreadDataEvent(service), [10, 20, 3, 4], "ShowMessages"),
                (new GetForumThreadEvent(service), [10, 20], "ShowThread"),
                (new PostGroupContentEvent(service), [10, 20, "title text", "body text"], "Post"),
                (new DeleteGroupThreadEvent(service), [10, 20, 10], "ModerateThread"),
                (new DeleteGroupPostEvent(service), [10, 20, 30, 20], "ModerateMessage"),
                (new UpdateThreadEvent(service), [10, 20, true, false], "UpdateThread"),
                (new GetForumsUnreadCountEvent(service), [], "ShowUnread")
            };

            foreach (var (handler, values, method) in cases) {
                var packet = Incoming(values);
                await handler.Parse(client, packet);
                var call = calls[^1];
                Assert.Equal(method, call.Name);
                Assert.Same(client, call.Args[0]);
                Assert.Equal(values, call.Args[1..]);
                Assert.False(packet.HasDataRemaining());
            }

            var settings = Incoming(10, 1, 2, 3, 2);
            await new UpdateForumSettingsEvent(service).Parse(client, settings);
            Assert.Equal("UpdateSettings", calls[^1].Name);
            Assert.Equal(new ForumPermissions(1, 2, 3, 2), calls[^1].Args[2]);
            Assert.False(settings.HasDataRemaining());
            var markers = Incoming(2, 10, 31, false, 11, 32, true);
            await new UpdateForumReadMarkersEvent(service).Parse(client, markers);
            Assert.Equal("MarkRead", calls[^1].Name);
            Assert.Equal(new[] { new ForumReadMarker(10, 31, false), new ForumReadMarker(11, 32, true) }, Assert.IsType<ForumReadMarker[]>(calls[^1].Args[1]));
            Assert.False(markers.HasDataRemaining());
            var count = calls.Count;
            await new UpdateForumReadMarkersEvent(service).Parse(client, Incoming(101));
            await new UpdateForumReadMarkersEvent(service).Parse(client, Incoming(-1));
            Assert.Equal(count, calls.Count);
        }

        [Fact]
        public void ServiceUsesCapturedClockFiltersBeforeWriteAndPublishesOnlyItsCommittedSnapshot()
        {
            var (client, sent) = Session(new Habbo { Id = 7, Access = UserAccess.Empty });
            var filterCalls = new List<string>();
            var filter = CatalogSnapshotTestSupport.Proxy<IWordFilterManager>((name, args) =>
            {
                Assert.Equal("CheckMessage", name);
                filterCalls.Add((string)args[0]!);

                return ((string)args[0]!).Replace("bad", "***");
            });
            var store = CatalogSnapshotTestSupport.Proxy<IGroupForumStore>((name, args) =>
            {
                Assert.Equal("Post", name);
                Assert.Equal(new ForumViewer(7, false), args[0]);
                Assert.Equal(Now, args[5]);
                Assert.Equal("A *** title text", args[3]);
                Assert.Equal("A *** message body", args[4]);
                Assert.Empty(sent);

                return new ForumPostResult(Thread, Message, true);
            });
            var service = new GroupForumService(store, new FixedClock(), filter, null!, NullLogger<GroupForumService>.Instance);
            service.Post(client, 10, 0, "  A bad title text ", " A bad message body  ");
            Assert.Equal(new[] { "A bad title text", "A bad message body" }, filterCalls);
            Assert.Equal(ServerPacketHeader.ThreadCreatedComposer, Assert.Single(sent).Header);
            var expected = new RecordingPacket();
            new ThreadCreatedComposer(10, Thread).Compose(expected);
            var decode = new Plus.Communication.Flash.FlashIncomingPacket { Buffer = sent[0].Payload };
            Assert.Equal(10, decode.ReadInt());
            Assert.Equal(20, decode.ReadInt());
        }

        [Fact]
        public void ModerationAndSettingsAnswerWithTheChangeAndThenANotification()
        {
            var (client, sent) = Session(new Habbo { Id = 7, Access = UserAccess.Empty });
            var store = CatalogSnapshotTestSupport.Proxy<IGroupForumStore>((name, _) => name switch
            {
                "Settings" => Forum,
                "UpdateThread" => new ForumThreadChange(Thread, false, true),
                "ModerateThread" => Thread,
                "ModerateMessage" => Message,
                _ => throw new InvalidOperationException(name)
            });
            var service = new GroupForumService(store, new FixedClock(), null!, null!, NullLogger<GroupForumService>.Instance);

            service.UpdateSettings(client, 10, new(0, 1, 1, 2));
            service.UpdateThread(client, 10, 20, true, false);
            service.ModerateThread(client, 10, 20, 10);
            service.ModerateThread(client, 10, 20, 1);
            service.ModerateMessage(client, 10, 20, 9, 20);
            service.ModerateMessage(client, 10, 20, 9, 1);

            Assert.Equal(new object[]
            {
                "forums.forum_settings_updated", ServerPacketHeader.ForumDataComposer,
                ServerPacketHeader.ThreadUpdatedComposer, "forums.thread.unlocked", "forums.thread.pinned",
                ServerPacketHeader.ThreadUpdatedComposer, "forums.thread.hidden",
                ServerPacketHeader.ThreadUpdatedComposer, "forums.thread.restored",
                ServerPacketHeader.PostUpdatedComposer, "forums.message.hidden",
                ServerPacketHeader.PostUpdatedComposer, "forums.message.restored"
            }, sent.Select(packet => packet.Header == ServerPacketHeader.RoomNotificationComposer
                ? (object)Notification(packet.Payload)
                : packet.Header));
        }

        [Fact]
        public void MarkAsReadSendsNoAnswer()
        {
            var (client, sent) = Session(new Habbo { Id = 7, Access = UserAccess.Empty });
            var marked = 0;
            var store = CatalogSnapshotTestSupport.Proxy<IGroupForumStore>((name, _) =>
            {
                Assert.Equal("MarkRead", name);
                marked++;

                return null;
            });

            new GroupForumService(store, new FixedClock(), null!, null!, NullLogger<GroupForumService>.Instance).MarkRead(client, [new(10, 3, false)]);

            Assert.Equal(1, marked);
            Assert.Empty(sent);
        }

        [Fact]
        public async Task ReportsCallForHelpAboutTheThreadOrMessageAuthor()
        {
            Assert.Equal((3563u, 320u), (ClientPacketHeader.CallForHelpFromForumThreadEvent, ClientPacketHeader.CallForHelpFromForumMessageEvent));
            var (client, _) = Session(new Habbo { Id = 7, Access = UserAccess.Empty });
            var targets = new List<object?[]>();
            var store = CatalogSnapshotTestSupport.Proxy<IGroupForumStore>((name, args) =>
            {
                Assert.Equal("ReportTarget", name);
                targets.Add(args);

                return (int)args[3]! == 0 ? new ForumReportTarget(8, "Bob", "Thread title", 42) : new ForumReportTarget(9, "Eve", "Message body", 42);
            });
            var tickets = new List<SubmitTicketRequest>();
            var ticketService = CatalogSnapshotTestSupport.Proxy<IModeratorTicketService>((name, args) =>
            {
                Assert.Equal("Submit", name);
                tickets.Add((SubmitTicketRequest)args[1]!);

                return null;
            });
            var service = new GroupForumService(store, new FixedClock(), null!, ticketService, NullLogger<GroupForumService>.Instance);

            await new CallForHelpFromForumThreadEvent(service).Parse(client, Incoming(10, 20, 5, "rude thread", "", ""));
            await new CallForHelpFromForumMessageEvent(service).Parse(client, Incoming(10, 20, 3, 6, "rude message", "", ""));

            Assert.Equal(new[] { (10, 20, 0), (10, 20, 3) }, targets.Select(args => ((int)args[1]!, (int)args[2]!, (int)args[3]!)));
            Assert.Equal(new[] { ("rude thread", 5, 8, "Bob", 42, "Thread title"), ("rude message", 6, 9, "Eve", 42, "Message body") },
                tickets.Select(ticket => (ticket.Message, ticket.Category, ticket.ReportedUserId, ticket.ReportedName, ticket.ReportedRoomId, Assert.Single(ticket.Chats))));
        }

        [Fact]
        public void StaffPrivilegeIsTheExistingAclAndClosedOrMalformedPostsNeverReachTheStore()
        {
            var user = new Habbo { Id = 7, Access = UserAccess.Create([], [new(PermissionKeys.ModerationTool, false), new(PermissionKeys.ChatFilterBypass, false)]) };
            var (client, sent) = Session(user);
            var calls = 0;
            var store = CatalogSnapshotTestSupport.Proxy<IGroupForumStore>((name, args) =>
            {
                calls++;
                Assert.Equal(new ForumViewer(7, true), args[0]);

                return Forum;
            });
            var filter = CatalogSnapshotTestSupport.Proxy<IWordFilterManager>((_, _) => throw new InvalidOperationException("unused filter"));
            var service = new GroupForumService(store, new FixedClock(), filter, null!, NullLogger<GroupForumService>.Instance);
            service.ShowForum(client, 10);
            Assert.Equal(1, calls);
            service.Post(client, 10, 0, "short", "Valid message body");
            service.Post(client, 10, 0, "Valid title text", new string('x', 4001));
            Assert.Equal(1, calls);
            user.Persistence = CatalogSnapshotTestSupport.Proxy<IUserPersistenceService>((_, _) => null);
            user.Save();
            sent.Clear();
            service.ShowForum(client, 10);
            service.Post(client, 10, 0, "Valid title text", "Valid message body");
            Assert.Equal(1, calls);
            Assert.Empty(sent);
        }

        [Fact]
        public void DisposedSessionCannotReadPostOrModerateEvenWhileItRetainsItsClient()
        {
            var user = new Habbo { Id = 7, Access = UserAccess.Empty };
            var (client, sent) = Session(user);
            user.Dispose();
            Assert.Same(client, user.Client);
            var store = CatalogSnapshotTestSupport.Proxy<IGroupForumStore>((_, _) => throw new InvalidOperationException("closed session must not reach store"));
            var filter = CatalogSnapshotTestSupport.Proxy<IWordFilterManager>((_, _) => throw new InvalidOperationException("closed session must not filter"));
            var service = new GroupForumService(store, new FixedClock(), filter, null!, NullLogger<GroupForumService>.Instance);
            service.ShowForum(client, 10);
            service.ShowForums(client, 0, 0, 20);
            service.ShowThreads(client, 10, 0, 20);
            service.ShowThread(client, 10, 20);
            service.ShowMessages(client, 10, 20, 0, 20);
            service.Post(client, 10, 0, "Valid title text", "Valid message body");
            service.UpdateSettings(client, 10, new(0, 0, 0, 2));
            service.UpdateThread(client, 10, 20, true, true);
            service.ModerateThread(client, 10, 20, 10);
            service.ModerateMessage(client, 10, 20, 30, 10);
            service.MarkRead(client, [new(10, 30, false)]);
            service.ShowUnread(client);
            Assert.Empty(sent);
        }

        [Fact]
        public void DisposingTheSessionDuringTheStoreOperationSuppressesItsLateResponse()
        {
            var user = new Habbo { Id = 7, Access = UserAccess.Empty };
            var (client, sent) = Session(user);
            var store = CatalogSnapshotTestSupport.Proxy<IGroupForumStore>((name, _) =>
            {
                Assert.Equal("Forum", name);
                user.Dispose();

                return Forum;
            });
            var service = new GroupForumService(store, new FixedClock(), null!, null!, NullLogger<GroupForumService>.Instance);
            service.ShowForum(client, 10);
            Assert.True(user.AccessClosed);
            Assert.Same(client, user.Client);
            Assert.Empty(sent);
        }

        [Fact]
        public void ForeignSessionRetainingTheSameHabboCannotIssueForumRequests()
        {
            var user = new Habbo { Id = 7, Access = UserAccess.Empty };
            var (foreign, sent) = Session(user);
            var (current, _) = Session(user);
            Assert.Same(current, user.Client);
            var store = CatalogSnapshotTestSupport.Proxy<IGroupForumStore>((_, _) => throw new InvalidOperationException("foreign session must not reach store"));
            var service = new GroupForumService(store, new FixedClock(), null!, null!, NullLogger<GroupForumService>.Instance);
            service.ShowForum(foreign, 10);
            service.Post(foreign, 10, 0, "Valid title text", "Valid message body");
            service.ModerateMessage(foreign, 10, 20, 30, 10);
            Assert.Empty(sent);
        }

        [Fact]
        public void ReplacingTheClientDuringAStoreReadSuppressesTheOldSessionResponse()
        {
            var user = new Habbo { Id = 7, Access = UserAccess.Empty };
            var (old, sent) = Session(user);
            var (replacement, _) = HabbiconTestSupport.Client(user);
            Assert.Same(old, user.Client);
            var store = CatalogSnapshotTestSupport.Proxy<IGroupForumStore>((_, _) =>
            {
                user.Client = replacement;

                return Forum;
            });
            var service = new GroupForumService(store, new FixedClock(), null!, null!, NullLogger<GroupForumService>.Instance);
            service.ShowForum(old, 10);
            Assert.False(user.AccessClosed);
            Assert.Same(replacement, user.Client);
            Assert.Empty(sent);
        }

        private static string Notification(byte[] payload)
        {
            var reader = new Plus.Communication.Flash.FlashIncomingPacket { Buffer = payload };
            var type = reader.ReadString();
            Assert.Equal(0, reader.ReadInt());

            return type;
        }

        [GroupForumDatabaseFact]
        public async Task PublicPacketPathPostsAndReadsTheCommittedNativeForumAndHidesFailedWrites()
        {
            using var fixture = new GroupForumDatabaseTests.Fixture();
            var (client, sent) = Session(new Habbo { Id = 1, Access = UserAccess.Empty });
            var filter = CatalogSnapshotTestSupport.Proxy<IWordFilterManager>((_, args) => args[0]);
            var service = new GroupForumService(fixture.Store, new FixedClock(), filter, null!, NullLogger<GroupForumService>.Instance);
            await new GetForumStatsEvent(service).Parse(client, Incoming(10));
            Assert.Equal(ServerPacketHeader.ForumDataComposer, Assert.Single(sent).Header);
            sent.Clear();
            await new PostGroupContentEvent(service).Parse(client, Incoming(10, 0, "Public exact title", "Public distinct body"));
            Assert.Equal(ServerPacketHeader.ThreadCreatedComposer, Assert.Single(sent).Header);
            var thread = Assert.Single(fixture.Store.Threads(new(1, false), 10, 0, 20, Now)!.Threads);
            Assert.Equal("Public exact title", thread.Title);
            Assert.Equal("Public distinct body", fixture.Store.Messages(new(1, false), 10, thread.Id, 0, 20, Now)!.Messages[0].Body);
            sent.Clear();
            await new GetThreadDataEvent(service).Parse(client, Incoming(10, thread.Id, 0, 20));
            Assert.Equal(ServerPacketHeader.ThreadDataComposer, Assert.Single(sent).Header);
            sent.Clear();
            await new PostGroupContentEvent(service).Parse(client, Incoming(10, thread.Id, "", "Cooldown denied body"));
            Assert.Empty(sent);
            Assert.Equal(1, fixture.Store.Forum(new(1, false), 10, Now)!.Messages);
            sent.Clear();
            await new UpdateForumReadMarkersEvent(service).Parse(client, Incoming(1, 10, 1, false));
            Assert.Empty(sent);
            Assert.Equal(0, fixture.Store.Unread(new(1, false)));
        }

        [GroupForumDatabaseFact]
        public async Task FailedNativePostPublishesNothingAndLeavesNoThreadOrCooldown()
        {
            using var fixture = new GroupForumDatabaseTests.Fixture();
            fixture.Connection.Execute("CREATE TRIGGER reject_forum_post BEFORE INSERT ON group_forum_messages FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='fixture failure'");
            var (client, sent) = Session(new Habbo { Id = 1, Access = UserAccess.Empty });
            var filter = CatalogSnapshotTestSupport.Proxy<IWordFilterManager>((_, args) => args[0]);
            var service = new GroupForumService(fixture.Store, new FixedClock(), filter, null!, NullLogger<GroupForumService>.Instance);
            await new PostGroupContentEvent(service).Parse(client, Incoming(10, 0, "Rejected exact title", "Rejected exact body"));
            Assert.Empty(sent);
            Assert.Empty(fixture.Store.Threads(new(1, false), 10, 0, 20, Now)!.Threads);
            Assert.Equal(0, fixture.Connection.ExecuteScalar<int>("SELECT COUNT(*) FROM group_forum_post_limits"));
        }

        [Fact]
        public void EveryForumSymbolResolvesToItsCurrentHeaderWithoutCollisions()
        {
            var incoming = new Dictionary<string, uint>
            {
                [nameof(GetForumStatsEvent)] = ClientPacketHeader.GetForumStatsEvent,
                [nameof(GetForumsListDataEvent)] = ClientPacketHeader.GetForumsListDataEvent,
                [nameof(GetThreadsListDataEvent)] = ClientPacketHeader.GetThreadsListDataEvent,
                [nameof(GetThreadDataEvent)] = ClientPacketHeader.GetThreadDataEvent,
                [nameof(GetForumThreadEvent)] = ClientPacketHeader.GetForumThreadEvent,
                [nameof(PostGroupContentEvent)] = ClientPacketHeader.PostGroupContentEvent,
                [nameof(DeleteGroupThreadEvent)] = ClientPacketHeader.DeleteGroupThreadEvent,
                [nameof(DeleteGroupPostEvent)] = ClientPacketHeader.DeleteGroupPostEvent,
                [nameof(UpdateThreadEvent)] = ClientPacketHeader.UpdateThreadEvent,
                [nameof(UpdateForumSettingsEvent)] = ClientPacketHeader.UpdateForumSettingsEvent,
                [nameof(UpdateForumReadMarkersEvent)] = ClientPacketHeader.UpdateForumReadMarkersEvent,
                [nameof(GetForumsUnreadCountEvent)] = ClientPacketHeader.GetForumsUnreadCountEvent
            };
            var outgoing = new Dictionary<string, uint>
            {
                [nameof(ForumDataComposer)] = ServerPacketHeader.ForumDataComposer,
                [nameof(ForumsListDataComposer)] = ServerPacketHeader.ForumsListDataComposer,
                [nameof(ThreadsListDataComposer)] = ServerPacketHeader.ThreadsListDataComposer,
                [nameof(ThreadDataComposer)] = ServerPacketHeader.ThreadDataComposer,
                [nameof(ThreadCreatedComposer)] = ServerPacketHeader.ThreadCreatedComposer,
                [nameof(ThreadUpdatedComposer)] = ServerPacketHeader.ThreadUpdatedComposer,
                [nameof(ThreadReplyComposer)] = ServerPacketHeader.ThreadReplyComposer,
                [nameof(PostUpdatedComposer)] = ServerPacketHeader.PostUpdatedComposer,
                [nameof(ForumsUnreadCountComposer)] = ServerPacketHeader.ForumsUnreadCountComposer
            };

            foreach (var (type, headers) in new[] { (typeof(ClientPacketHeader), incoming), (typeof(ServerPacketHeader), outgoing) }) {
                var ids = type.GetFields(BindingFlags.Public | BindingFlags.Static).Select(field => (uint)field.GetRawConstantValue()!).Where(id => id > 0).ToArray();
                Assert.Equal(ids.Length, ids.Distinct().Count());
                Assert.All(headers.Keys, name => Assert.NotNull(type.GetField(name)));
            }

            {
                using var json = HabbiconPacketTests.CurrentRevisionTable();
                var revision = new Plus.Communication.Revisions.RevisionsCache().InternalRevision;

                foreach (var (key, headers, type) in new[] { ("IncomingHeaders", incoming, typeof(ClientPacketHeader)), ("OutgoingHeaders", outgoing, typeof(ServerPacketHeader)) }) {
                    foreach (var (name, header) in headers) {
                        var expected = header;
                        var wire = json.RootElement.GetProperty(key).GetProperty(name).GetUInt32();

                        Assert.Equal(expected, wire);

                        if (key == "IncomingHeaders") {
                            Assert.Equal((uint)type.GetField(name)!.GetRawConstantValue()!, revision.IncomingIdToInternalIdMapping[wire]);
                        }
                        else {
                            Assert.Equal(wire, revision.InternalIdToOutgoingIdMapping[(uint)type.GetField(name)!.GetRawConstantValue()!]);
                        }
                    }
                }
            }
        }

        private static (Plus.Communication.Flash.FlashGameClient Client, List<(uint Header, byte[] Payload)> Sent) Session(Habbo user)
        {
            var session = HabbiconTestSupport.Client(user);
            user.Client = session.Client;

            return session;
        }

        private static void Check(IServerPacket composer, object[] expected)
        {
            var packet = new RecordingPacket();
            composer.Compose(packet);
            Assert.Equal(expected, packet.Writes);
        }

        private sealed class FixedClock : TimeProvider
        {
            public override DateTimeOffset GetUtcNow() => Now;
        }
    }
}
