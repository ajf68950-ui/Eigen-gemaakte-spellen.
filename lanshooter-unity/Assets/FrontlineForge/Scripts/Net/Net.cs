using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace FF
{
    /// <summary>
    /// Het enige bestand dat Netcode for GameObjects kent. Netcode zorgt voor
    /// verbinden, toelaten (connection approval) en UDP-transport op poort 8832.
    /// Alle spelberichten gaan als eigen "named messages" (byte-pakketjes), net
    /// als de RPC's/snapshots in de Godot-versie. Zo hoeven we geen
    /// NetworkObject-prefabs te registreren en blijft alles in code.
    ///
    /// Server-authoritative voor alles wat telt (teams, wapens, schade, kills);
    /// de client stuurt zijn eigen positie (LAN, server controleert snelheid).
    /// </summary>
    public class Net : MonoBehaviour
    {
        public static Net I { get; private set; }

        const string ToServer = "ff.s";
        const string ToClient = "ff.c";

        NetworkManager _nm;
        UnityTransport _utp;

        public bool IsServer => _nm != null && _nm.IsServer;
        public bool IsClient => _nm != null && _nm.IsClient;
        public bool IsHost => IsServer && IsClient;
        public bool Running => _nm != null && (_nm.IsServer || _nm.IsClient);
        public ulong LocalId => _nm != null ? _nm.LocalClientId : 0;
        public ushort Port { get; private set; } = Msg.DefaultPort;

        /// <summary>Server: bericht van client (afzender, pakket).</summary>
        public event Action<ulong, PacketReader> ServerReceived;
        /// <summary>Client: bericht van de server.</summary>
        public event Action<PacketReader> ClientReceived;
        public event Action<ulong, ConnectInfo> ServerClientJoined;
        public event Action<ulong> ServerClientLeft;
        public event Action ClientConnected;
        public event Action<string> ClientDisconnected;

        /// <summary>Wat een client meestuurt bij het verbinden.</summary>
        public class ConnectInfo
        {
            public string Name = "Speler";
            public bool Spectator;
            public string TeamNameWish = "";
            public string Character = "";
            public string Version = "";

            public byte[] ToBytes()
            {
                var w = new PacketWriter(0).I(Msg.ProtocolVersion).Str(Name).B(Spectator).Str(TeamNameWish).Str(Character).Str(Settings.Version);
                return w.ToArray();
            }

            public static ConnectInfo FromBytes(byte[] data, out int protocol)
            {
                protocol = -1;
                var ci = new ConnectInfo();
                try
                {
                    var r = new PacketReader(data);
                    protocol = r.I();
                    ci.Name = Settings.Clean(r.Str(), 20, "Speler");
                    ci.Spectator = r.B();
                    ci.TeamNameWish = Settings.Clean(r.Str(), 20, "");
                    ci.Character = CharacterData.Decode(r.Str()).Encode();
                    ci.Version = r.Str();
                }
                catch (Exception) { protocol = -1; }
                return ci;
            }
        }

        readonly Dictionary<ulong, ConnectInfo> _pending = new Dictionary<ulong, ConnectInfo>();
        ConnectInfo _hostInfo;
        /// <summary>Server: hoeveel spelers er nu zijn (gezet door ServerGame), voor "server vol".</summary>
        public Func<int> CountPlayers;

        public static Net Create()
        {
            if (I != null) return I;
            var go = new GameObject("Net");
            DontDestroyOnLoad(go);
            I = go.AddComponent<Net>();
            return I;
        }

        void EnsureManager()
        {
            if (_nm != null) return;
            _utp = gameObject.AddComponent<UnityTransport>();
            _nm = gameObject.AddComponent<NetworkManager>();
            _nm.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = _utp,
                ConnectionApproval = true,
                EnableSceneManagement = false,   // maps bouwen we zelf in code
                TickRate = 30,
                ClientConnectionBufferTimeout = 10,
            };
            _nm.ConnectionApprovalCallback = Approve;
            _nm.OnClientConnectedCallback += OnConnected;
            _nm.OnClientDisconnectCallback += OnDisconnected;
        }

        // ------------------------------------------------------------ starten / stoppen

        public bool StartServer(ushort port)
        {
            EnsureManager();
            Port = port;
            _utp.SetConnectionData("0.0.0.0", port, "0.0.0.0");
            if (!_nm.StartServer()) return false;
            RegisterHandlers();
            Debug.Log($"[Net] Server luistert op UDP {port}");
            return true;
        }

        /// <summary>Server en speler in één (Spelen-knop). Vrienden kunnen meedoen op dit IP.</summary>
        public bool StartHost(ushort port, ConnectInfo me)
        {
            EnsureManager();
            Port = port;
            _utp.SetConnectionData("0.0.0.0", port, "0.0.0.0");
            _nm.NetworkConfig.ConnectionData = me.ToBytes();
            _hostInfo = me;
            if (!_nm.StartHost()) return false;
            RegisterHandlers();
            return true;
        }

        public bool StartClient(string address, ushort port, ConnectInfo me)
        {
            EnsureManager();
            Port = port;
            string ip = Resolve(address);
            if (ip == null) return false;
            _utp.SetConnectionData(ip, port);
            _nm.NetworkConfig.ConnectionData = me.ToBytes();
            if (!_nm.StartClient()) return false;
            RegisterHandlers();
            return true;
        }

        public void Stop()
        {
            if (_nm != null && (_nm.IsServer || _nm.IsClient)) _nm.Shutdown();
            _pending.Clear();
            _hostInfo = null;
        }

        static string Resolve(string address)
        {
            address = (address ?? "").Trim();
            if (address == "" || address == "localhost") return "127.0.0.1";
            if (IPAddress.TryParse(address, out var parsed) && parsed.AddressFamily == AddressFamily.InterNetwork)
                return address;
            try
            {
                foreach (var a in Dns.GetHostAddresses(address))
                    if (a.AddressFamily == AddressFamily.InterNetwork) return a.ToString();
            }
            catch (Exception e) { Debug.LogWarning("[Net] Adres niet gevonden: " + e.Message); }
            return null;
        }

        void RegisterHandlers()
        {
            var cm = _nm.CustomMessagingManager;
            if (_nm.IsServer) cm.RegisterNamedMessageHandler(ToServer, OnServerMessage);
            if (_nm.IsClient) cm.RegisterNamedMessageHandler(ToClient, OnClientMessage);
        }

        // ------------------------------------------------------------ verbinden

        void Approve(NetworkManager.ConnectionApprovalRequest req, NetworkManager.ConnectionApprovalResponse resp)
        {
            var info = ConnectInfo.FromBytes(req.Payload, out int protocol);
            resp.CreatePlayerObject = false;
            resp.Pending = false;
            if (protocol != Msg.ProtocolVersion)
            {
                resp.Approved = false;
                resp.Reason = "Andere versie van het spel (server " + Settings.Version + ").";
                return;
            }
            int count = CountPlayers != null ? CountPlayers() : _pending.Count;
            if (count >= Msg.MaxClients)
            {
                resp.Approved = false;
                resp.Reason = "Server is vol.";
                return;
            }
            _pending[req.ClientNetworkId] = info;
            resp.Approved = true;
        }

        void OnConnected(ulong id)
        {
            if (_nm.IsServer)
            {
                if (!_pending.TryGetValue(id, out var info))
                    info = (id == _nm.LocalClientId && _hostInfo != null) ? _hostInfo : new ConnectInfo();
                _pending.Remove(id);
                ServerClientJoined?.Invoke(id, info);
            }
            if (_nm.IsClient && id == _nm.LocalClientId) ClientConnected?.Invoke();
        }

        void OnDisconnected(ulong id)
        {
            if (_nm.IsServer && id != NetworkManager.ServerClientId)
            {
                _pending.Remove(id);
                ServerClientLeft?.Invoke(id);
            }
            if (!_nm.IsServer && (id == _nm.LocalClientId || id == NetworkManager.ServerClientId))
            {
                string reason = _nm.DisconnectReason;
                ClientDisconnected?.Invoke(string.IsNullOrEmpty(reason) ? "Verbinding met de server verbroken." : reason);
            }
        }

        public void Kick(ulong id, string reason)
        {
            if (IsServer && id != NetworkManager.ServerClientId) _nm.DisconnectClient(id, reason);
        }

        /// <summary>Ping in ms (server: naar een client, client: naar de server).</summary>
        public int Rtt(ulong id)
        {
            if (_nm == null || _utp == null || !Running) return 0;
            if (IsHost && id == LocalId) return 0;
            try { return (int)_utp.GetCurrentRtt(IsServer ? id : NetworkManager.ServerClientId); }
            catch (Exception) { return 0; }
        }

        // ------------------------------------------------------------ versturen

        public void SendToServer(PacketWriter p, bool reliable = true)
        {
            if (!Running) return;
            if (IsServer)
            {
                // Host: bericht direct afleveren, niet over het netwerk.
                ServerReceived?.Invoke(LocalId, new PacketReader(p.ToArray()));
                return;
            }
            Send(ToServer, NetworkManager.ServerClientId, p.ToArray(), reliable);
        }

        public void SendToClient(ulong id, PacketWriter p, bool reliable = true)
        {
            if (!IsServer) return;
            SendBytesToClient(id, p.ToArray(), reliable);
        }

        public void SendToAll(PacketWriter p, bool reliable = true, ulong except = ulong.MaxValue)
        {
            if (!IsServer) return;
            var data = p.ToArray();
            foreach (var id in _nm.ConnectedClientsIds)
                if (id != except) SendBytesToClient(id, data, reliable);
        }

        void SendBytesToClient(ulong id, byte[] data, bool reliable)
        {
            if (IsHost && id == LocalId)
            {
                ClientReceived?.Invoke(new PacketReader(data));
                return;
            }
            Send(ToClient, id, data, reliable);
        }

        void Send(string channel, ulong target, byte[] data, bool reliable)
        {
            var delivery = reliable ? NetworkDelivery.ReliableSequenced : NetworkDelivery.UnreliableSequenced;
            if (reliable && data.Length > 1100) delivery = NetworkDelivery.ReliableFragmentedSequenced;
            using (var w = new FastBufferWriter(data.Length + 16, Allocator.Temp))
            {
                w.WriteValueSafe(data);
                try { _nm.CustomMessagingManager.SendNamedMessage(channel, target, w, delivery); }
                catch (Exception e) { Debug.LogWarning("[Net] Versturen mislukt: " + e.Message); }
            }
        }

        // ------------------------------------------------------------ ontvangen

        void OnServerMessage(ulong sender, FastBufferReader reader)
        {
            reader.ReadValueSafe(out byte[] data);
            if (data == null || data.Length == 0) return;
            try { ServerReceived?.Invoke(sender, new PacketReader(data)); }
            catch (Exception e) { Debug.LogWarning($"[Net] Fout in bericht van {sender}: {e.Message}"); }
        }

        void OnClientMessage(ulong sender, FastBufferReader reader)
        {
            reader.ReadValueSafe(out byte[] data);
            if (data == null || data.Length == 0) return;
            try { ClientReceived?.Invoke(new PacketReader(data)); }
            catch (Exception e) { Debug.LogWarning("[Net] Fout in serverbericht: " + e); }
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }
    }
}
