using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mirror;
using UnityEngine;
using Zatod.Heroes;
using Zatod.Combat;
namespace Zatod.Networking
{
    [DefaultExecutionOrder(-210)]
    [RequireComponent(typeof(TelepathyTransport))]
    public sealed partial class ZatodConnection : MonoBehaviour
    {
        public string Address="127.0.0.1";
        public string DevelopmentProfile="default";
        public ushort Port=7788;
        public bool IsServer {get;private set;}
        public bool AutoUltimate {get;set;}
        public bool Connected=>!IsServer && NetworkClient.isConnected;
        public string Status {get;private set;}="Connect to a Zatod server.";
        public ZatodAccountSnapshot Snapshot {get;private set;}
        double accountReceivedAt;
        public long ServerNow=>(Snapshot?.ServerTime??0)+(long)Math.Max(0,Time.realtimeSinceStartupAsDouble-accountReceivedAt);
        public ZatodBattleSimulation Battle {get;private set;}
        public ZatodReplay LastReplay {get;private set;}
        public IReadOnlyList<string> PendingCampaignLoot {get;private set;}=Array.Empty<string>();
        public int Team {get;private set;}
        public event Action Changed;
        public event Action MatchStarted;
        public event Action FrameReceived;
        public event Action ReplayReceived;
        readonly Dictionary<int,Incoming> uploads=new Dictionary<int,Incoming>();
        Incoming download;
        HeroCatalog catalog;
        HeroCatalog clientCatalog;
        SummonCatalog summonCatalog, clientSummonCatalog;
        public SummonCatalog ClientSummonCatalog => clientSummonCatalog ??= SummonDataJson.Load(ClientCatalog);
        public HeroCatalog ClientCatalog=>clientCatalog??=HeroDataJson.LoadBundledCatalog();
        const string FreePvpMismatch="PvP roster differs from the server. Use matching builds.";
        public string FreePvpBlockReason=>Snapshot?.FreePvpHeroIds?.Count>0 &&
            (string.IsNullOrEmpty(Snapshot.FreePvpRosterKey) || Snapshot.FreePvpRosterKey!=ClientCatalog.FreePvp.CompatibilityKey)
            ?FreePvpMismatch:null;
        CampaignCatalog campaign;
        ProgressionCatalog progression;double nextEconomySync;
        readonly Dictionary<int,ZatodPlayerSession> sessions=new Dictionary<int,ZatodPlayerSession>();
        PlayerDatabaseStore playerStore;
        readonly Dictionary<string,ZatodReplay> archives=new Dictionary<string,ZatodReplay>(StringComparer.Ordinal);
        string archiveDirectory;
        readonly List<int> queue=new List<int>();
        readonly List<RealtimeRoom> rooms=new List<RealtimeRoom>();
        readonly HashSet<int> intents=new HashSet<int>();
        readonly HashSet<int> sentIntents=new HashSet<int>();
        float elapsed;
        bool submitted;
        const int Chunk=8192;
        sealed class Incoming {public string Id,Kind;public int Length,Next;public MemoryStream Bytes=new MemoryStream();public double Started;}
        sealed class RealtimeRoom
        {
            public int Left,Right;
            public ZatodBattleSimulation Simulation;
            public double NextTime;
            public Dictionary<int,ZatodOperation> Operations=new Dictionary<int,ZatodOperation>();
        }
        public static string Argument(string key,string fallback)
        {var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,key);if(i<0 && key.StartsWith("--zatod-",StringComparison.Ordinal))i=Array.IndexOf(args,key.Replace("--zatod-","--crystal-"));return i>=0 && i+1<args.Length?args[i+1]:fallback;}
        public static bool HasArgument(string key)=>Environment.GetCommandLineArgs().Contains(key) || key.StartsWith("--zatod-",StringComparison.Ordinal) && Environment.GetCommandLineArgs().Contains(key.Replace("--zatod-","--crystal-"));
        void Start()
        {
            Application.runInBackground=true;
            if(ushort.TryParse(Argument("--zatod-port",Port.ToString()),out var port))Port=port;
            var transport=GetComponent<TelepathyTransport>();transport.port=Port;Transport.active=transport;
            IsServer=HasArgument("--zatod-server");
#if UNITY_SERVER
            IsServer=true;
#endif
            Address=Argument("--server",Address);
            if(IsServer)StartServer();
            InitializeLan();
            if(!IsServer && HasArgument("--zatod-smoke"))gameObject.AddComponent<ZatodSmokeClient>();
        }
        void SetStatus(string value){Status=value;Changed?.Invoke();}
        public void Connect()
        {
            if(IsServer || NetworkClient.active)return;
            NetworkClient.RegisterHandler<ZatodPacket>(OnClientPacket,false);RegisterWorldClient();
            // Connect may be called again in the same app launch after a disconnect.
            NetworkClient.OnConnectedEvent-=OnConnected;
            NetworkClient.OnDisconnectedEvent-=OnDisconnected;
            NetworkClient.OnErrorEvent-=OnError;
            NetworkClient.OnConnectedEvent+=OnConnected;
            NetworkClient.OnDisconnectedEvent+=OnDisconnected;
            NetworkClient.OnErrorEvent+=OnError;
            Snapshot=null;download=null;
            NetworkClient.Connect(Address);SetStatus("Connecting to "+Address+":"+Port);
        }
        void OnConnected(){Request(new ZatodRequest{Command=requestedRegistration?"register":"login",A=requestedName,B=requestedPassword});requestedPassword=null;}
        void OnDisconnected(){ReleaseBattleAssets();FindingPvp=false;StopLogin();Snapshot=null;LastReplay=null;ItemOperationBusy=false;ClearClientWorld();Battle=null;PendingCampaignLoot=Array.Empty<string>();SetStatus(loginFailure??"Disconnected. Log in again to load your saved progress.");}
        void OnError(TransportError error,string reason){SetStatus(error+": "+reason);}
        public void Disconnect(){if(!IsServer)NetworkClient.Disconnect();}
        public void Request(ZatodRequest request)
        {
            if(!Connected)return;Send(null,"request",request);
        }
        public void Campaign(string stageId,IEnumerable<string> heroes)=>Request(new ZatodRequest{Command="campaign",A=stageId,Heroes=heroes.ToArray()});
        public void Arena(IEnumerable<string> heroes)=>Request(new ZatodRequest{Command="arena",Heroes=heroes.ToArray()});
        public void FindPvp(IEnumerable<string> heroes)
        {
            if(!Connected || FindingPvp || Battle!=null && !Battle.Finished)return;
            if(FreePvpBlockReason is string reason){SetStatus("Error: "+reason);return;}
            var request=new ZatodRequest{Command="queue",Heroes=heroes.ToArray(),
                FreePvpRosterKey=Snapshot?.FreePvpHeroIds?.Count>0?ClientCatalog.FreePvp.CompatibilityKey:null};
            FindingPvp=true;Request(request);Changed?.Invoke();
        }
        public void Cancel()
        {
            ReleaseBattleAssets();FindingPvp=false;Request(new ZatodRequest{Command="cancel"});Battle=null;PendingCampaignLoot=Array.Empty<string>();intents.Clear();submitted=false;Changed?.Invoke();
        }
        public void AddItemByItemId(string itemId,int amount=1)=>Request(new ZatodRequest{Command="item",A=itemId,Number=amount});
        public Zatod.Presentation.ZatodBattleAssets PreparedAssets{get;private set;}
        void ReleaseBattleAssets(){PreparedAssets?.Dispose();PreparedAssets=null;}
        public bool ItemOperationBusy {get;private set;}
        public string PendingItemOperationId {get;private set;}
        ZatodRequest pendingItemOperation;
        string pendingItemOperationAccount;
        public void Equip(string heroId,string slotId,string guid)=>SendItemOperation(new ZatodRequest{Command="equip",A=heroId,B=slotId,C=guid});
        public void Craft(string recipeId)=>SendItemOperation(new ZatodRequest{Command="craft",A=recipeId});
        public void InventoryAction(string command,string target,int level,string signature)=>SendItemOperation(new ZatodRequest{Command=command,A=target,B=signature,Number=level});
        void SendItemOperation(ZatodRequest request)
        {
            if(!Connected||Snapshot==null||ItemOperationBusy)return;request.OperationId=Guid.NewGuid().ToString("D");pendingItemOperation=request;pendingItemOperationAccount=Snapshot.Username;PendingItemOperationId=request.OperationId;ItemOperationBusy=true;Request(request);SetStatus("Updating items...");
        }
        public void RetryItemOperation(){if(Connected && pendingItemOperation!=null){ItemOperationBusy=true;Request(pendingItemOperation);}}
        public void UpgradeSkill(string heroId,string slotId,int count=1)
        {
            var hero=Snapshot?.Account?.HeroDesk.SingleOrDefault(h=>h.HeroInstanceId==heroId);
            var skill=hero?.Skills.SingleOrDefault(s=>s.SlotId==slotId);if(skill==null)return;
            SendItemOperation(new ZatodRequest{Command="skill_up",A=heroId,B=slotId,Number=count,ExpectedLevel=skill.Level,ExpectedRevision=Snapshot.Account.Revision});
        }
        public void QuickEquip(string heroId)
        {if(Snapshot!=null)SendItemOperation(new ZatodRequest{Command="quick_equip",A=heroId,ExpectedRevision=Snapshot.Account.Revision});}
        public void Promote(string heroId)
        {if(Snapshot!=null)SendItemOperation(new ZatodRequest{Command="promote",A=heroId,ExpectedRevision=Snapshot.Account.Revision});}
        public void SummonRoll(int count) => SendItemOperation(new ZatodRequest { Command = "summon_roll", Number = count, B = ClientSummonCatalog.Key });
        public void BuySummonTickets(int count) => SendItemOperation(new ZatodRequest { Command = "summon_buy", Number = count, B = ClientSummonCatalog.Key });
        public void SaveSummonWishes(string[] heroes) => SendItemOperation(new ZatodRequest { Command = "summon_wish", Heroes = heroes, B = ClientSummonCatalog.Key });
        public void DevLevel(string heroId,int level)=>Request(new ZatodRequest{Command="level",A=heroId,Number=level});
        public void SaveFormation(IEnumerable<string> heroes)=>Request(new ZatodRequest{Command="formation",Heroes=heroes.ToArray()});
        public bool UltimatePending(int actorId)=>intents.Contains(actorId) || sentIntents.Contains(actorId) || Battle?.UltimateRequested(actorId)==true;
        public bool Ultimate(int actorId)
        {
            if(Battle==null || UltimatePending(actorId) || !Battle.CanActivateUltimate(actorId,Team))return false;
            return Battle.Mode==ZatodMode.RealtimePvp?intents.Add(actorId):Battle.RequestUltimate(actorId);
        }
        public void SubmitCampaign()
        {
            if(Battle==null || !Battle.Finished || submitted)return;
            submitted=true;Send(null,"claim",Battle.Replay());SetStatus("Server is validating the complete input log...");
        }
        void Update()
        {
            if(IsServer){UpdateRooms();UpdateWorldServer();UpdateEconomyServer();return;}
            UpdateGuestLogin();
            if(Battle==null || Battle.Finished || Battle.Mode==ZatodMode.RealtimePvp)return;
            elapsed+=Time.unscaledDeltaTime;
            int budget=16;
            while(elapsed>=ZatodBattleSimulation.StepSeconds && !Battle.Finished && budget-->0)
            {elapsed-=(float)ZatodBattleSimulation.StepSeconds;if(AutoUltimate && Battle.Mode==ZatodMode.Campaign)foreach(var actor in Battle.Frame().Units.Where(u=>u.Team==Team && u.Alive))Battle.RequestUltimate(actor.EntityId);Battle.Step();FrameReceived?.Invoke();}
            if(Battle.Finished && !submitted)SubmitCampaign();
        }
        void OnClientPacket(ZatodPacket packet)
        {
            try
            {
                var bytes=Assemble(ref download,packet);if(bytes==null)return;
                switch(packet.kind)
                {
                    case "account":accountReceivedAt=Time.realtimeSinceStartupAsDouble;Snapshot=ReplayArchive.DecodePayload<ZatodAccountSnapshot>(bytes);FinishLogin();if(pendingItemOperation!=null && Snapshot.Account.ItemOperations!=null && (Snapshot.Account.ItemOperations.Any(o=>o.OperationId==PendingItemOperationId) || (Snapshot.Account.NormalSummon?.Operations?.Any(o=>o.OperationId==PendingItemOperationId)??false))){ItemOperationBusy=false;pendingItemOperation=null;}else if(pendingItemOperation!=null && !ItemOperationBusy)RetryItemOperation();SetStatus("Connected. Progress is saved on the server.");break;
                    case "start":FindingPvp=false;
                        var start=ReplayArchive.DecodePayload<ZatodStart>(bytes);ReleaseBattleAssets();
                        SetStatus("Preparing battle assets...");
                        try{PreparedAssets=Zatod.Presentation.ZatodBattleAssets.Prepare(start.Match);}catch{Cancel();throw;}
                        Battle=new ZatodBattleSimulation(start.Match);Team=start.Team;elapsed=0;submitted=false;intents.Clear();sentIntents.Clear();LastReplay=null;
                        PendingCampaignLoot=start.Match.Mode==ZatodMode.Campaign?(start.LootItems??new List<string>()).AsReadOnly():Array.Empty<string>();
                        SetStatus(start.Match.Mode+" Â· "+start.Match.BattleId);MatchStarted?.Invoke();FrameReceived?.Invoke();
                        if(start.Match.Mode==ZatodMode.RealtimePvp)SendOperation(1);break;
                    case "tick":
                        var tick=ReplayArchive.DecodePayload<ZatodTick>(bytes);
                        if(Battle==null || Battle.BattleId!=tick.BattleId || tick.Tick!=Battle.CurrentTick+1)throw new InvalidDataException("Realtime tick sequence mismatch.");
                        foreach(var input in tick.Inputs)Battle.QueueInput(input);Battle.Step();sentIntents.Clear();
                        if(Battle.Frame().Digest!=tick.Digest)throw new InvalidDataException("Realtime simulation digest mismatch.");
                        FrameReceived?.Invoke();if(!Battle.Finished)SendOperation(tick.Tick+1);break;
                    case "replay":LastReplay=ReplayArchive.DecodePayload<ZatodReplay>(bytes);SetStatus("Validated replay: winner "+LastReplay.Winner+", stars "+LastReplay.Stars);ReplayReceived?.Invoke();break;
                    case "notice":SetStatus(ReplayArchive.DecodePayload<ZatodNotice>(bytes).Text);break;
                    case "abort":FindingPvp=false;Battle=null;SetStatus(ReplayArchive.DecodePayload<ZatodNotice>(bytes).Text);break;
                    case "error":
                        var rejection=ReplayArchive.DecodePayload<ZatodNotice>(bytes);
                        if(Snapshot==null){loginFailure="Error: "+rejection.Text;StopLogin();NetworkClient.Disconnect();SetStatus(loginFailure);break;}
                        FindingPvp=rejection.PvpQueued;submitted=false;ItemOperationBusy=false;pendingItemOperation=null;
                        SetStatus("Error: "+rejection.Text);break;
                    default:throw new InvalidDataException("Unknown Crystal message.");
                }
            }
            catch(Exception error){Debug.LogError("[ZatodClient] "+error);Battle=null;SetStatus(error.Message);}
        }
        void SendOperation(int tick)
        {
            Send(null,"operation",new ZatodOperation{BattleId=Battle.BattleId,Tick=tick,Actors=intents.OrderBy(x=>x).ToList()});
            sentIntents.UnionWith(intents);intents.Clear();
        }
        static byte[] Assemble(ref Incoming incoming,ZatodPacket packet)
        {
            if(packet.bytes==null || packet.bytes.Length<1 || packet.bytes.Length>Chunk || packet.length<1 || packet.length>ReplayArchive.MaxCompressedBytes || packet.id==null || packet.id.Length>40 || packet.kind==null || packet.kind.Length>20)throw new InvalidDataException("Invalid packet bounds.");
            if(packet.index==0){if(incoming!=null)throw new InvalidDataException("Overlapping transfer.");incoming=new Incoming{Id=packet.id,Kind=packet.kind,Length=packet.length,Started=NetworkTime.time};}
            if(incoming==null || incoming.Id!=packet.id || incoming.Kind!=packet.kind || incoming.Length!=packet.length || incoming.Next++!=packet.index || NetworkTime.time-incoming.Started>30 || incoming.Bytes.Length+packet.bytes.Length>incoming.Length)throw new InvalidDataException("Invalid packet sequence.");
            incoming.Bytes.Write(packet.bytes,0,packet.bytes.Length);
            if(incoming.Bytes.Length<incoming.Length)return null;
            var result=incoming.Bytes.ToArray();incoming.Bytes.Dispose();incoming=null;return result;
        }
        static void Send<T>(NetworkConnectionToClient connection,string kind,T value)
        {
            byte[] bytes=ReplayArchive.EncodePayload(value);if(bytes.Length>ReplayArchive.MaxCompressedBytes)throw new InvalidDataException("Payload too large.");
            string id=Guid.NewGuid().ToString("N");
            for(int offset=0,index=0;offset<bytes.Length;offset+=Chunk,index++)
            {
                var part=new byte[Math.Min(Chunk,bytes.Length-offset)];Buffer.BlockCopy(bytes,offset,part,0,part.Length);
                var packet=new ZatodPacket{id=id,kind=kind,index=index,length=bytes.Length,bytes=part};
                if(connection==null)NetworkClient.Send(packet);else connection.Send(packet);
            }
        }
        void OnDestroy()
        {
            lanDiscovery?.StopDiscovery();
            if(IsServer){NetworkServer.OnDisconnectedEvent-=ServerDisconnected;NetworkServer.Shutdown();}
            else{NetworkClient.OnConnectedEvent-=OnConnected;NetworkClient.OnDisconnectedEvent-=OnDisconnected;NetworkClient.OnErrorEvent-=OnError;if(NetworkClient.active)NetworkClient.Disconnect();}
        }
    }
}
