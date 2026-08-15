using System.Net;
using System.Net.Sockets;

namespace ScenarioHost.Fixtures;

/// <summary>Keeps a listening TCP socket, a couple of connected TCP client/server pairs, and a bound UDP socket alive for !wsocket.</summary>
public sealed class SocketFixtures : IDisposable
{
    private readonly TcpListener _listener;
    private readonly List<TcpClient> _serverSideConnections = new();
    private readonly List<TcpClient> _clientSideConnections = new();
    private readonly Socket _udpSocket;
    private readonly Thread _acceptThread;
    private volatile bool _stopping;

    public int ListenerPort { get; }

    public SocketFixtures(int connectionCount = 3)
    {
        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();
        ListenerPort = ((IPEndPoint)_listener.LocalEndpoint).Port;

        _acceptThread = new Thread(AcceptLoop) { IsBackground = true, Name = "ScenarioHost.SocketAcceptLoop" };
        _acceptThread.Start();

        for (var i = 0; i < connectionCount; i++)
        {
            var client = new TcpClient();
            client.Connect(IPAddress.Loopback, ListenerPort);
            _clientSideConnections.Add(client);
        }

        _udpSocket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        _udpSocket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
    }

    private void AcceptLoop()
    {
        while (!_stopping)
        {
            try
            {
                var accepted = _listener.AcceptTcpClient();
                lock (_serverSideConnections)
                {
                    _serverSideConnections.Add(accepted);
                }
            }
            catch (SocketException)
            {
                return;
            }
            catch (ObjectDisposedException)
            {
                return;
            }
        }
    }

    public void Dispose()
    {
        _stopping = true;
        try
        {
            _listener.Stop();
        }
        catch
        {
            // best-effort teardown, dump has already been captured by this point
        }

        foreach (var client in _clientSideConnections)
        {
            client.Dispose();
        }

        lock (_serverSideConnections)
        {
            foreach (var client in _serverSideConnections)
            {
                client.Dispose();
            }
        }

        _udpSocket.Dispose();
    }
}
