using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Co-op for 1 to 4 players: one player hosts their world (a listen server) and friends join with a code.
    /// Library: Netcode for GameObjects, used for its transport and named messages only (the world is built in code,
    /// so there are no networked prefabs). Join codes go through Unity Relay, so nobody has to open ports; when Relay
    /// is not set up for the project, hosting falls back to a direct IP address (same network, or a forwarded port 7777).
    ///
    /// The host owns the world (NetServer); a joined game shows it and sends requests (NetClient).
    /// Testing two games on one computer: -mptest host and -mptest client (Net/MultiplayerTest.cs, -mpslot 1 for a second pair beside them); -playerid name sets the id.
    /// </summary>
    public sealed class NetSession : MonoBehaviour
    {
        public static NetSession Instance { get; private set; }

        NetworkManager nm;
        UnityTransport transport;
        NetServer server;
        NetClient client;
        float joinDeadline;
        int sessionGeneration; // Stop invalidates any Relay operations still awaiting a reply.

        /// <summary>What friends type to join: a Relay join code, or this computer's IP address.</summary>
        public string JoinCode { get; private set; } = "";
        public bool UsingRelay { get; private set; }
        /// <summary>A line for the menu: "Connecting...", an error, or "".</summary>
        public string Status { get; private set; } = "";
        public bool Busy { get; private set; }

        bool backgroundBefore;

        void Awake() { Instance = this; backgroundBefore = Application.runInBackground; NetSim.ReadCommandLine(); }

        /// <summary>
        /// While a session runs, the game keeps going when its window is not in front (Unity pauses it otherwise): a host
        /// that clicks away would freeze the world for everyone, and two games on one computer could never both run.
        /// </summary>
        static void KeepRunning(bool on) { if (Instance != null) Application.runInBackground = on || Instance.backgroundBefore; }

        /// <summary>Stable id for this player (saved by the host with your inventory). "-playerid x" overrides it for testing.</summary>
        public static string PlayerId
        {
            get
            {
                var args = Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-playerid") return args[i + 1];
                string id = PlayerPrefs.GetString("Autonomia.PlayerId", "");
                if (id.Length == 0) { id = Guid.NewGuid().ToString("N"); PlayerPrefs.SetString("Autonomia.PlayerId", id); PlayerPrefs.Save(); }
                return id;
            }
        }

        public static string PlayerName
        {
            get => PlayerPrefs.GetString("Autonomia.PlayerName", "Player");
            set { PlayerPrefs.SetString("Autonomia.PlayerName", string.IsNullOrWhiteSpace(value) ? "Player" : value.Trim()); PlayerPrefs.Save(); }
        }

        void Ensure()
        {
            if (nm != null) return;
            var go = new GameObject("Network");
            DontDestroyOnLoad(go);
            transport = go.AddComponent<UnityTransport>();
            transport.MaxPayloadSize = 256 * 1024;   // the world arrives in pieces of 48 KB
            nm = go.AddComponent<NetworkManager>();
            nm.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                ConnectionApproval = true,
                EnableSceneManagement = false,
                PlayerPrefab = null,
                ClientConnectionBufferTimeout = 15,
            };
            nm.ConnectionApprovalCallback = Approve;
            nm.OnClientDisconnectCallback += OnDisconnect;
        }

        // ---- hosting ------------------------------------------------------------------------------

        /// <summary>Opens the world that is already loaded (GameManager.OpenWorld) to friends.</summary>
        public async void Host(bool tryRelay = true)
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.InGame || Net.Online || Busy) return;
            Ensure();
            Busy = true;
            Status = "Starting...";
            UsingRelay = false;
            int generation = sessionGeneration;
            if (tryRelay)
            {
                try
                {
                    await SignIn();
                    if (generation != sessionGeneration) return;
                    var alloc = await RelayService.Instance.CreateAllocationAsync(Net.MaxPlayers - 1);
                    if (generation != sessionGeneration) return;
                    var code = await RelayService.Instance.GetJoinCodeAsync(alloc.AllocationId);
                    if (generation != sessionGeneration) return;
                    JoinCode = code;
                    transport.SetRelayServerData(alloc.ToRelayServerData("dtls"));
                    UsingRelay = true;
                }
                catch (Exception e)
                {
                    if (generation != sessionGeneration) return;
                    Debug.LogWarning("[Net] Relay unavailable, hosting over IP instead: " + e.Message);
                }
            }
            if (!UsingRelay)
            {
                // The automatic test listens on this computer only (no firewall prompt); real hosting listens on the network.
                transport.SetConnectionData("127.0.0.1", Net.DefaultPort, MultiplayerTest.Mode != null ? "127.0.0.1" : "0.0.0.0");
                JoinCode = LocalAddress();
            }
            if (!gm.InGame) { Busy = false; Status = ""; return; }   // left the world while Relay was answering
            if (!nm.StartHost())
            {
                Busy = false;
                Status = "Could not start hosting (is port " + Net.DefaultPort + " in use?)";
                gm.ShowToast(Status);
                return;
            }
            Net.Role = NetRole.Host;
            if (gm.Paused) gm.SetPaused(true); // keep the menu open, resume the world for friends
            KeepRunning(true);
            server = new NetServer(nm);
            Busy = false;
            Status = "";
            gm.ShowToast(UsingRelay ? "Hosting. Join code: " + JoinCode : "Hosting on " + JoinCode + " (Relay not set up: same network only)");
            Debug.Log("[Net] hosting, " + (UsingRelay ? "relay code " : "IP ") + JoinCode);
        }

        void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            response.CreatePlayerObject = false;
            if (request.ClientNetworkId == nm.LocalClientId) { response.Approved = true; return; }   // the host itself
            string[] parts = Encoding.UTF8.GetString(request.Payload ?? new byte[0]).Split('|');
            if (parts.Length < 3 || parts[0] != Net.Version) { response.Approved = false; response.Reason = "Different game version"; return; }
            if (server == null || server.Count >= Net.MaxPlayers - 1) { response.Approved = false; response.Reason = "The world is full (4 players)"; return; }
            server.Expect(request.ClientNetworkId, parts[1], parts[2]);
            response.Approved = true;
        }

        // ---- joining ------------------------------------------------------------------------------

        /// <summary>Joins a friend's world by Relay join code or IP address ("192.168.1.20" or "host:port").</summary>
        public async void Join(string codeOrAddress)
        {
            var gm = GameManager.Instance;
            codeOrAddress = (codeOrAddress ?? "").Trim();
            if (gm == null || gm.InGame || Net.Online || Busy || codeOrAddress.Length == 0) return;
            Ensure();
            Busy = true;
            Status = "Connecting...";
            int generation = sessionGeneration;
            try
            {
                string host = codeOrAddress;
                ushort port = Net.DefaultPort;
                int colon = codeOrAddress.LastIndexOf(':');
                if (colon > 0 && ushort.TryParse(codeOrAddress.Substring(colon + 1), out var p)) { host = codeOrAddress.Substring(0, colon); port = p; }
                if (IPAddress.TryParse(host, out _) || host == "localhost")
                    transport.SetConnectionData(host == "localhost" ? "127.0.0.1" : host, port);
                else
                {
                    await SignIn();
                    if (generation != sessionGeneration) return;
                    var join = await RelayService.Instance.JoinAllocationAsync(codeOrAddress.ToUpperInvariant());
                    if (generation != sessionGeneration) return;
                    transport.SetRelayServerData(join.ToRelayServerData("dtls"));
                }
                nm.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes(Net.Version + "|" + PlayerId.Replace("|", "") + "|" + PlayerName.Replace("|", ""));
                Net.Role = NetRole.Client;
                KeepRunning(true);
                if (!nm.StartClient()) throw new Exception("could not start");
                client = new NetClient(nm);   // after StartClient: the message manager exists from then on
                joinDeadline = Time.unscaledTime + 20f;
                Status = "Joining world...";
            }
            catch (Exception e)
            {
                if (generation != sessionGeneration) return;
                Fail(e is RelayServiceException || e is ServicesInitializationException || e is AuthenticationException
                    ? "Join code not found, or Relay is not set up: " + e.Message
                    : "Could not join: " + e.Message);
            }
        }

        /// <summary>The joined world has arrived (NetClient): the menu can stop waiting.</summary>
        internal void Joined() { Busy = false; Status = ""; joinDeadline = 0f; }

        void Fail(string why)
        {
            Debug.LogWarning("[Net] " + why);
            Stop();
            Status = why;
        }

        void OnDisconnect(ulong id)
        {
            if (nm == null) return;
            if (Net.IsClient && (id == nm.LocalClientId || id == NetworkManager.ServerClientId))
            {
                string reason = string.IsNullOrEmpty(nm.DisconnectReason) ? "Lost the connection to the host" : nm.DisconnectReason;
                bool wasInWorld = GameManager.Instance != null && GameManager.Instance.InGame;
                Stop();
                if (wasInWorld) GameManager.Instance.SessionLost(reason);
                else Status = reason;
            }
            else server?.OnDisconnected(id);
        }

        /// <summary>Ends hosting or leaves (the host's world is saved by the caller first).</summary>
        public void Stop()
        {
            sessionGeneration++;
            joinDeadline = 0f;
            UsingRelay = false;
            server?.Stop();
            client?.Stop();
            server = null;
            client = null;
            if (nm != null && (nm.IsServer || nm.IsClient)) nm.Shutdown();
            VoxelWorld.RemoteViewers.Clear();
            WeatherSystem.Remote = null;
            Net.Role = NetRole.Offline;
            KeepRunning(false);
            NetSim.Clear();
            Busy = false;
            JoinCode = "";
            Status = "";
        }

        void Update()
        {
            NetSim.Flush();   // lag test: messages whose time has come
            server?.Tick();
            client?.Tick();
            if (joinDeadline > 0f && Time.unscaledTime > joinDeadline && Busy) { joinDeadline = 0f; Fail("The host did not answer"); }
        }

        void OnGUI()
        {
            server?.DrawNames();
            client?.DrawNames();
            // A reminder that the lag test is on, so it is never left on by mistake.
            if (NetSim.On && Net.Online)
            {
                GUI.color = new Color(1f, 0.8f, 0.3f);
                GUI.Label(new Rect(10f, Screen.height - 28f, 400f, 24f), NetSim.Label);
                GUI.color = Color.white;
            }
        }

        // ---- helpers ------------------------------------------------------------------------------

        static async Task SignIn()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized) await UnityServices.InitializeAsync();
            if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        /// <summary>This computer's address on the local network (what a friend on the same network types).</summary>
        static string LocalAddress()
        {
            try
            {
                using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, 0))
                {
                    s.Connect("8.8.8.8", 65530);   // no packet is sent: this only picks the outgoing network card
                    return ((IPEndPoint)s.LocalEndPoint).Address.ToString();
                }
            }
            catch { return "127.0.0.1"; }
        }
    }
}
