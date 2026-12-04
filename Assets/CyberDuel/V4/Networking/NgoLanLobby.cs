using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace CyberDuel.V4
{
    public sealed class NgoLanLobby : ILanLobby
    {
        private const string Channel = "CyberDuel.V4.Lan";
        private const int MaxMessageBytes = 5500;
        private const byte Protocol = 3;
        private static readonly UTF8Encoding WireEncoding = new(false, true);
        private enum MessageKind { Lobby, Ready, Snapshot, Intent, Done }

        [Serializable]
        private sealed class Message
        {
            public MessageKind kind;
            public string alias;
            public bool ghost, expert, ready;
            public OperationKind operation;
            public OperationIntent intent;
            public OperationState state;
        }

        private NetworkManager manager;
        private NetworkOperation round;
        private ulong? peer;
        private ushort port;
        private string endpoint;
        private bool welcomed, localDone, peerDone, transportFailed, stopping;
        private double nextSnapshot, joinDeadline;
        private OperationPhase lastPhase;
        private RoundStage lastStage;

        public bool Active => manager != null || round != null;
        public bool IsHost { get; private set; }
        public bool Connected => BothPresent;
        public bool BothPresent => IsHost ? welcomed && peer.HasValue : welcomed;
        public bool LocalReady { get; private set; }
        public bool PeerReady { get; private set; }
        public bool LocalGhost { get; private set; }
        public bool Expert { get; private set; }
        public OperationKind SelectedOperation { get; private set; }
        public string LocalAlias { get; private set; }
        public string PeerAlias { get; private set; }
        public string Status { get; private set; } = "LAN disponible · conexión por IPv4";
        public IOperationSession Operation => localDone ? null : round;
        public IReadOnlyList<LanAdvert> Rooms => Array.Empty<LanAdvert>();
        public event Action Changed;
        public event Action Started;

        public bool Host(bool ghost, bool expert, string alias, ushort port, OperationKind kind = OperationKind.Delivery)
        {
            if (Active) return false;
            if (!ValidAlias(alias) || port == 0) return Fail("Alias o puerto LAN no válido.");
            if (!Enum.IsDefined(typeof(OperationKind), kind)) return Fail("Operación desconocida.");
            SelectedOperation = kind;
            Setup(true, ghost, expert, alias, "127.0.0.1", port);
            manager.NetworkConfig.ConnectionApproval = true;
            manager.ConnectionApprovalCallback = Approve;
            if (!manager.StartHost() || transportFailed)
                return Fail($"No se pudo escuchar en UDP {port}. Comprueba si el puerto está ocupado.");
            RegisterMessages();
            Report($"Esperando rival · puerto UDP {port}");
            return true;
        }

        public bool Join(bool ghost, string alias, string ip, ushort port)
        {
            if (Active) return false;
            if (!ValidAlias(alias) || port == 0) return Fail("Alias o puerto LAN no válido.");
            if (!IPAddress.TryParse(ip, out var address) || address.AddressFamily != AddressFamily.InterNetwork ||
                !string.Equals(ip, address.ToString(), StringComparison.Ordinal) ||
                address.Equals(IPAddress.Any) || address.Equals(IPAddress.Broadcast))
                return Fail("Escribe una dirección IPv4 válida, por ejemplo 192.168.1.20.");
            Setup(false, ghost, false, alias, ip, port);
            manager.NetworkConfig.ConnectionApproval = true;
            byte[] name = Encoding.UTF8.GetBytes(alias);
            var payload = new byte[name.Length + 2];
            payload[0] = Protocol;
            payload[1] = ghost ? (byte)1 : (byte)0;
            Array.Copy(name, 0, payload, 2, name.Length);
            manager.NetworkConfig.ConnectionData = payload;
            if (!manager.StartClient() || transportFailed)
                return Fail($"No se pudo iniciar la conexión a {endpoint}.");
            RegisterMessages();
            joinDeadline = Time.realtimeSinceStartupAsDouble + 10;
            Report($"Conectando a {endpoint}…");
            return true;
        }

        private void Setup(bool host, bool ghost, bool expert, string alias, string ip, ushort listenPort)
        {
            IsHost = host;
            LocalGhost = ghost;
            Expert = expert;
            LocalAlias = alias;
            port = listenPort;
            endpoint = $"{ip}:{port}";
            var gameObject = new GameObject("Cyber Duel LAN");
            var transport = gameObject.AddComponent<UnityTransport>();
            transport.SetConnectionData(ip, port, host ? "0.0.0.0" : ip);
            manager = gameObject.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                EnableSceneManagement = false,
                ProtocolVersion = Protocol,
                PlayerPrefab = null
            };
            manager.OnClientConnectedCallback += OnConnected;
            manager.OnClientDisconnectCallback += OnDisconnected;
            manager.OnTransportFailure += OnTransportFailure;
        }

        private void RegisterMessages() => manager.CustomMessagingManager.RegisterNamedMessageHandler(Channel, Receive);

        private static bool ValidAlias(string alias)
        {
            if (alias == null || alias.Length < 2 || alias.Length > 20 || alias.Trim() != alias) return false;
            foreach (char c in alias)
                if (char.IsControl(c)) return false;
            return true;
        }

        private void Approve(NetworkManager.ConnectionApprovalRequest request,
            NetworkManager.ConnectionApprovalResponse response)
        {
            response.CreatePlayerObject = false;
            if (request.ClientNetworkId == NetworkManager.ServerClientId)
            {
                response.Approved = true;
                return;
            }

            byte[] data = request.Payload;
            if (peer.HasValue || round != null)
                response.Reason = "Sala llena. Solo admite dos jugadores.";
            else if (data == null || data.Length < 4 || data.Length > 82 || data[0] != Protocol || data[1] > 1)
                response.Reason = "Versión de sala o credencial incompatible.";
            else if ((data[1] == 1) == LocalGhost)
                response.Reason = "Elige la facción contraria a la del anfitrión.";
            else
            {
                try
                {
                    string alias = new UTF8Encoding(false, true).GetString(data, 2, data.Length - 2);
                    if (ValidAlias(alias))
                    {
                        peer = request.ClientNetworkId;
                        PeerAlias = alias;
                        response.Approved = true;
                        return;
                    }
                }
                catch (DecoderFallbackException) { }
                response.Reason = "Alias del visitante no válido.";
            }
            response.Approved = false;
        }

        private void OnConnected(ulong id)
        {
            if (!IsHost || id != peer) return;
            welcomed = true;
            PublishLobby();
            Report("Sala de espera · confirma cuando estés preparado");
        }

        private void OnDisconnected(ulong id)
        {
            if (stopping || manager == null) return;
            if (IsHost)
            {
                if (id != peer) return;
                peer = null;
                welcomed = false;
                PeerReady = LocalReady = false;
                PeerAlias = null;
                if (round != null && !localDone && round.State.roundStage == RoundStage.Playing)
                {
                    round.PeerLeft();
                    Report("El rival perdió la conexión.");
                }
                else if (round != null) Fail("El rival salió de la partida.");
                else Report($"El rival salió · esperando en UDP {port}");
                return;
            }

            string reason = manager.DisconnectReason;
            if (round?.State.phase == OperationPhase.Finished && !localDone)
            {
                CloseLink();
                Report("El anfitrión salió después del resultado.");
                return;
            }
            Fail(!string.IsNullOrWhiteSpace(reason) ? reason :
                welcomed ? "Se perdió la conexión con el anfitrión." :
                $"Sin respuesta de {endpoint}. Revisa la IP, el puerto y la red.");
        }

        private void OnTransportFailure() => transportFailed = true;

        public void SetReady(bool ready)
        {
            if (!BothPresent || round != null) return;
            if (IsHost)
            {
                LocalReady = ready;
                UpdateLobby();
            }
            else
            {
                LocalReady = ready;
                Send(NetworkManager.ServerClientId, new Message { kind = MessageKind.Ready, ready = ready });
                Changed?.Invoke();
            }
        }

        private void UpdateLobby()
        {
            PublishLobby();
            Changed?.Invoke();
            if (!LocalReady || !PeerReady || round != null || !BothPresent) return;
            round = NetworkOperation.Host(LocalGhost, Expert, Guid.NewGuid().GetHashCode(), ReleaseRound,
                briefing: true, kind: SelectedOperation);
            PublishSnapshot();
            Started?.Invoke();
        }

        private void PublishLobby()
        {
            if (peer.HasValue)
                Send(peer.Value, new Message { kind = MessageKind.Lobby, alias = LocalAlias, ghost = LocalGhost,
                    expert = Expert, ready = LocalReady, operation = SelectedOperation });
        }

        private void PublishSnapshot()
        {
            if (!peer.HasValue) return;
            var state = round.State;
            Send(peer.Value, new Message { kind = MessageKind.Snapshot, state = state.ForViewer(!LocalGhost) });
            lastPhase = state.phase;
            lastStage = state.roundStage;
            nextSnapshot = Time.realtimeSinceStartupAsDouble + .1;
        }

        private void Send(ulong destination, Message message)
        {
            if (manager == null || !manager.IsListening) return;
            byte[] payload = WireEncoding.GetBytes(JsonUtility.ToJson(message));
            if (payload.Length > MaxMessageBytes) return;
            using var writer = new FastBufferWriter(sizeof(int) + payload.Length, Allocator.Temp);
            writer.WriteValueSafe(payload.Length);
            writer.WriteBytesSafe(payload);
            manager.CustomMessagingManager.SendNamedMessage(Channel, destination, writer,
                NetworkDelivery.ReliableFragmentedSequenced);
        }

        private void Receive(ulong sender, FastBufferReader reader)
        {
            if (IsHost ? !BothPresent || sender != peer : sender != NetworkManager.ServerClientId) return;
            int available = reader.Length - reader.Position;
            if (available < sizeof(int) || available > sizeof(int) + MaxMessageBytes) return;
            Message message;
            try
            {
                reader.ReadValueSafe(out int length);
                if (length <= 0 || length > MaxMessageBytes || available != sizeof(int) + length) return;
                var payload = new byte[length];
                reader.ReadBytesSafe(ref payload, length);
                message = JsonUtility.FromJson<Message>(WireEncoding.GetString(payload));
            }
            catch (Exception ex) when (ex is OverflowException || ex is ArgumentException) { return; }
            if (message == null) return;

            if (IsHost)
            {
                if (message.kind == MessageKind.Ready && round == null)
                {
                    PeerReady = message.ready;
                    UpdateLobby();
                }
                else if (message.kind == MessageKind.Intent && !peerDone && round != null)
                {
                    round.ApplyPeerIntent(message.intent);
                    if (round.State.phase != lastPhase || round.State.roundStage != lastStage) PublishSnapshot();
                }
            }
            else if (message.kind == MessageKind.Lobby && round == null && ValidAlias(message.alias) &&
                message.ghost != LocalGhost && Enum.IsDefined(typeof(OperationKind), message.operation))
            {
                welcomed = true;
                PeerAlias = message.alias;
                Expert = message.expert;
                SelectedOperation = message.operation;
                PeerReady = message.ready;
                Report("Sala de espera · confirma cuando estés preparado");
            }
            else if (message.kind == MessageKind.Snapshot && welcomed && message.state?.kind == SelectedOperation)
            {
                if (round == null)
                {
                    try
                    {
                        round = NetworkOperation.Client(LocalGhost, message.state, intent =>
                            Send(NetworkManager.ServerClientId, new Message { kind = MessageKind.Intent, intent = intent }),
                            ReleaseRound);
                    }
                    catch (ArgumentException) { Fail("El anfitrión envió un estado incompatible."); return; }
                    Started?.Invoke();
                }
                else round.ApplyHostSnapshot(message.state);
            }

            if (message.kind == MessageKind.Done && round?.State.phase == OperationPhase.Finished)
            {
                peerDone = true;
                if (localDone) Cancel();
            }
        }

        public void Tick()
        {
            if (transportFailed)
            {
                Fail("Unity Transport notificó un fallo de red.");
                return;
            }
            double now = Time.realtimeSinceStartupAsDouble;
            if (manager != null && !IsHost && !welcomed && now >= joinDeadline)
            {
                Fail($"Tiempo de espera agotado al conectar a {endpoint}.");
                return;
            }
            if (!IsHost || round == null) return;
            round.Tick();
            if (round.State.phase != lastPhase || round.State.roundStage != lastStage ||
                (round.State.phase != OperationPhase.Finished && now >= nextSnapshot))
                PublishSnapshot();
        }

        private void ReleaseRound()
        {
            if (stopping) return;
            localDone = true;
            if (manager != null && BothPresent)
                Send(IsHost ? peer.Value : NetworkManager.ServerClientId, new Message { kind = MessageKind.Done });
            if (peerDone || manager == null || !BothPresent) Cancel();
            else Report("Resultado registrado · esperando que el rival vuelva al escritorio.");
        }

        private void CloseLink()
        {
            if (manager != null)
            {
                var old = manager;
                manager = null;
                old.OnClientConnectedCallback -= OnConnected;
                old.OnClientDisconnectCallback -= OnDisconnected;
                old.OnTransportFailure -= OnTransportFailure;
                if (Application.isPlaying && (old.IsListening || old.ShutdownInProgress))
                {
                    // NGO drains its queue and releases Unity Transport before either component is destroyed.
                    old.OnClientStopped += DestroyAfterStop;
                    old.OnServerStopped += DestroyAfterStop;
                    old.Shutdown();
                }
                else if (Application.isPlaying) UnityEngine.Object.Destroy(old.gameObject);
                else UnityEngine.Object.DestroyImmediate(old.gameObject);

                void DestroyAfterStop(bool wasHost)
                {
                    old.OnClientStopped -= DestroyAfterStop;
                    old.OnServerStopped -= DestroyAfterStop;
                    UnityEngine.Object.Destroy(old.gameObject);
                }
            }
            transportFailed = welcomed = false;
            peer = null;
            PeerAlias = null;
        }

        private bool Fail(string message)
        {
            Dispose();
            Report(message);
            return false;
        }

        private void Report(string message)
        {
            Status = message;
            Changed?.Invoke();
        }

        public void Discover() => Report("Conéctate con la IPv4 y el puerto del anfitrión.");
        public void Cancel() => Fail("Sala LAN cerrada.");

        public void Dispose()
        {
            if (stopping) return;
            stopping = true;
            CloseLink();
            var oldRound = round;
            round = null;
            oldRound?.Dispose();
            localDone = peerDone = LocalReady = PeerReady = IsHost = false;
            stopping = false;
        }
    }
}
