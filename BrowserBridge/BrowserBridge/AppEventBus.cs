using System.Collections.Concurrent;
using System.Text.Json;
using System.Threading.Channels;

namespace HomeDockServer
{
    public sealed record BusEventMessage(string Event, string PayloadJson);

    public sealed class AppEventBus
    {
        private sealed class ClientSession
        {
            public string ClientId { get; }
            public Channel<BusEventMessage> Channel { get; }

            public ClientSession(string clientId)
            {
                ClientId = clientId;
                Channel = System.Threading.Channels.Channel.CreateUnbounded<BusEventMessage>();
            }
        }

        private readonly ConcurrentDictionary<string, ClientSession> _clients = new(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<string, List<Func<string, Task>>> _serverHandlers = new(StringComparer.OrdinalIgnoreCase);

        private ConcurrentDictionary<string, byte>? _pendingClients;
        private TaskCompletionSource<bool>? _allConfirmedTcs;
        private readonly object _waitLock = new();

        public int ConnectedClientsCount => _clients.Count;

        public (string ClientId, ChannelReader<BusEventMessage> Reader) ConnectClient()
        {
            string clientId = Guid.NewGuid().ToString("N");
            var session = new ClientSession(clientId);
            _clients[clientId] = session;

            string initPayload = JsonSerializer.Serialize(new { clientId });
            session.Channel.Writer.TryWrite(new BusEventMessage("bus:connected", initPayload));

            return (clientId, session.Channel.Reader);
        }

        public void DisconnectClient(string clientId)
        {
            if (_clients.TryRemove(clientId, out var session))
                session.Channel.Writer.TryComplete();

            ConfirmClientReady(clientId);
        }

        public void On(string eventName, Func<string, Task> handler)
        {
            var list = _serverHandlers.GetOrAdd(eventName, _ => new List<Func<string, Task>>());
            lock (list)
            {
                list.Add(handler);
            }
        }

        public async Task PublishAsync(string eventName, object? payload = null)
        {
            string payloadJson = payload switch
            {
                null => "{}",
                string s => s,
                _ => JsonSerializer.Serialize(payload)
            };

            var msg = new BusEventMessage(eventName, payloadJson);
            foreach (var session in _clients.Values)
            {
                session.Channel.Writer.TryWrite(msg);
            }

            if (_serverHandlers.TryGetValue(eventName, out var handlers))
            {
                List<Func<string, Task>> snapshot;
                lock (handlers)
                {
                    snapshot = handlers.ToList();
                }

                foreach (var h in snapshot)
                {
                    try { await h(payloadJson); } catch { }
                }
            }
        }

        public async Task ReceiveFromClientAsync(string eventName, string? clientId, string payloadJson)
        {
            if (string.Equals(eventName, "app:shutdown-ready", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(clientId))
            {
                ConfirmClientReady(clientId);
            }

            if (_serverHandlers.TryGetValue(eventName, out var handlers))
            {
                List<Func<string, Task>> snapshot;
                lock (handlers)
                {
                    snapshot = handlers.ToList();
                }

                foreach (var h in snapshot)
                {
                    try { await h(payloadJson); } catch { }
                }
            }
        }

        public async Task BroadcastAndWaitAllAsync(string eventName, object? payload = null, int timeoutMs = 4000)
        {
            Task? waitTask = null;

            lock (_waitLock)
            {
                var activeIds = _clients.Keys.ToList();
                if (activeIds.Count > 0)
                {
                    _pendingClients = new ConcurrentDictionary<string, byte>(
                        activeIds.Select(id => new KeyValuePair<string, byte>(id, 0)),
                        StringComparer.OrdinalIgnoreCase);

                    _allConfirmedTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    waitTask = _allConfirmedTcs.Task;
                }
            }

            await PublishAsync(eventName, payload);

            if (waitTask != null)
            {
                await Task.WhenAny(waitTask, Task.Delay(timeoutMs));
            }
        }

        public void ConfirmClientReady(string clientId)
        {
            lock (_waitLock)
            {
                if (_pendingClients == null || _allConfirmedTcs == null)
                    return;

                _pendingClients.TryRemove(clientId, out _);
                if (_pendingClients.IsEmpty)
                {
                    _allConfirmedTcs.TrySetResult(true);
                }
            }
        }
    }
}
