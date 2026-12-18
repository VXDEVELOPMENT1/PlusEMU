using Microsoft.Extensions.Options;
using NetCoreServer;
using Microsoft.Extensions.Logging;
using Plus.Communication.Abstractions;
using Plus.Communication.Flash;
using Plus.Communication.Packets;
using Plus.Communication.Revisions;
using Plus.HabboHotel.GameClients;

namespace Plus.Communication.Nitro;

public class NitroServerConfiguration : IGameServerOptions
{
    public string Name { get; set; } = "Nitro";
    public int Port { get; set; }
    public string Hostname { get; set; } = "127.0.0.1";
    public IEnumerable<string>? TrustedProxies { get; set; }
    public int MaxConnectionsPerIp { get; set; } = 20;
}

public interface INitroServer : IGameServer { }

public class NitroServer : WebsocketGameServer<NitroServerConfiguration>, INitroServer
{
    public NitroServer(IOptions<NitroServerConfiguration> options, NitroClientFactory clientFactory, IPacketManager packetManager,
        IEnumerable<IIncomingPacketInjector> incomingInjectors, IEnumerable<IOutgoingPacketInjector> outgoingInjectors, ILogger<NitroServer> logger)
        : base(options, clientFactory, packetManager, incomingInjectors, outgoingInjectors, logger) { }
}


public class NitroClientFactory : IGameClientFactory<WsSessionProxy, WsServer>
{
    private readonly FlashPacketFactory _packetFactory;
    private readonly IRevisionsCache _revisionsCache;
    private readonly ILogger<GameClient> _logger;
    private readonly TimeProvider _clock;

    public NitroClientFactory(FlashPacketFactory packetFactory, IRevisionsCache revisionsCache, ILogger<GameClient> logger, TimeProvider clock)
    {
        _packetFactory = packetFactory;
        _revisionsCache = revisionsCache;
        _logger = logger;
        _clock = clock;
    }

    public WsSessionProxy Create(WsServer server)
    {
        var flashClient = new FlashGameClient((NitroServer)server, _packetFactory, _logger)
        { Revision = _revisionsCache.InternalRevision, Clock = _clock };
        var wsSession = new WsSessionProxy((NitroServer)server, flashClient, _logger, ((NitroServer)server).Admission, _clock);

        return wsSession;
    }
}
