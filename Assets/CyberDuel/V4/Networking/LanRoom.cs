using System;
using System.Collections.Generic;
using UnityEngine;

namespace CyberDuel.V4
{
    public sealed class LanAdvert
    {
        public string Address { get; }
        public ushort Port { get; }
        public string Alias { get; }
        public bool Ghost { get; }
        public bool Expert { get; }

        public LanAdvert(string address, ushort port, string alias, bool ghost, bool expert)
        {
            Address = address;
            Port = port;
            Alias = alias;
            Ghost = ghost;
            Expert = expert;
        }
    }

    // A transport owns its sockets and reports status changes on Unity's main thread.
    public interface ILanLobby : IDisposable
    {
        bool Active { get; }
        bool IsHost { get; }
        bool Connected { get; }
        bool BothPresent { get; }
        bool LocalReady { get; }
        bool PeerReady { get; }
        bool LocalGhost { get; }
        bool Expert { get; }
        OperationKind SelectedOperation { get; }
        string LocalAlias { get; }
        string PeerAlias { get; }
        string Status { get; }
        IOperationSession Operation { get; }
        IReadOnlyList<LanAdvert> Rooms { get; }
        event Action Changed;
        event Action Started;
        bool Host(bool ghost, bool expert, string alias, ushort port, OperationKind kind = OperationKind.Delivery);
        bool Join(bool ghost, string alias, string ip, ushort port);
        void SetReady(bool ready);
        void Discover();
        void Cancel();
        void Tick();
    }

    public sealed class LanRoom : MonoBehaviour
    {
        public static Func<ILanLobby> CreateTransport { private get; set; } = () => new NgoLanLobby();
        private ILanLobby lobby;
        public bool Available => CreateTransport != null;
        public bool Active => lobby?.Active == true;
        public bool IsHost => lobby?.IsHost == true;
        public bool Connected => lobby?.Connected == true;
        public bool BothPresent => lobby?.BothPresent == true;
        public bool LocalReady => lobby?.LocalReady == true;
        public bool PeerReady => lobby?.PeerReady == true;
        public bool LocalGhost => lobby?.LocalGhost == true;
        public bool Expert => lobby?.Expert == true;
        public OperationKind SelectedOperation => lobby?.SelectedOperation ?? OperationKind.Delivery;
        public string LocalAlias => lobby?.LocalAlias;
        public string PeerAlias => lobby?.PeerAlias;
        public bool Playing => Operation != null;
        public string Status => lobby?.Status ?? (Available ? "LAN disponible" : "Transporte LAN pendiente");
        public IOperationSession Operation => lobby?.Operation;
        public IReadOnlyList<LanAdvert> Rooms => lobby?.Rooms ?? Array.Empty<LanAdvert>();
        public event Action Changed;
        public event Action Started;

        private ILanLobby Transport()
        {
            if (lobby != null || !Available) return lobby;
            lobby = CreateTransport();
            lobby.Changed += NotifyChanged;
            lobby.Started += NotifyStarted;
            return lobby;
        }

        public bool Host(bool ghost, bool expert, string alias, ushort port = 7777,
            OperationKind kind = OperationKind.Delivery) => Transport()?.Host(ghost, expert, alias, port, kind) == true;

        public bool Join(bool ghost, string alias, string ip, ushort port = 7777)
            => Transport()?.Join(ghost, alias, ip, port) == true;

        public void Discover() => Transport()?.Discover();
        public void Cancel() => lobby?.Cancel();
        public void SetReady(bool ready) => lobby?.SetReady(ready);
        private void Update() => lobby?.Tick();
        private void NotifyChanged() => Changed?.Invoke();
        private void NotifyStarted() => Started?.Invoke();

        private void OnDestroy()
        {
            if (lobby == null) return;
            lobby.Changed -= NotifyChanged;
            lobby.Started -= NotifyStarted;
            lobby.Dispose();
            lobby = null;
        }
    }
}
