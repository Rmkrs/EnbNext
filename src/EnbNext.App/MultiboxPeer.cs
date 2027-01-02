using System.Buffers.Binary;
using EnbNext.Presentation;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO.Pipes;
using System.Text.Json;

namespace EnbNext.App;

internal sealed record MultiboxState(Guid Instance,string Server,Guid Account,uint Character,string Name,uint Avatar,
    Guid? LaunchGroup,bool Host,bool Leader,uint[] GroupMembers,string Sector,DiscordPresenceActivity? Presence,bool CombinePresence)
{
    public EnbMultiboxContext? Context {get;init;}
    public EnbNext.Presentation.EnbRemoteShortcut[] Shortcuts {get;init;}=[];
    public long ShortcutRevision {get;init;}
    public bool FollowTarget {get;init;}
    public bool FollowFire {get;init;}
    public EnbMultiboxContext? StationContext {get;init;}
    public bool FollowDock {get;init;}
    public bool FollowLaunch {get;init;}
    /// <summary>Focus mode layout this client knows; the highest revision among all clients wins.</summary>
    public MultiboxFocusLayout? Focus {get;init;}
    /// <summary>When the user last chose this client's My Characters panel; the latest claim shows it.</summary>
    public long PanelClaim {get;init;}
    /// <summary>Where this client stands in its station, and the spawn it arrived at.</summary>
    public MultiboxStationPose? StationPose {get;init;}
    public MultiboxStationSpawn? StationSpawn {get;init;}
    /// <summary>Next route planning: standing with The Red Dragon (Smuggler's Run), wormhole ranks, and whether this
    /// client opens and accepts the leader's auto pilot wormholes.</summary>
    public float? RedDragon {get;init;}
    public int CreateWormhole {get;init;}
    public int ExtendedWormhole {get;init;}
    public bool FollowWormhole {get;init;}
    /// <summary>This client can mine.</summary>
    public bool Mines {get;init;}
    /// <summary>In the group's formation (after a wormhole the leader waits for every follower to be in it).</summary>
    public bool InFormation {get;init;}
    /// <summary>This client's autopilot flies the route of the group.</summary>
    public bool OnRoute {get;init;}
    /// <summary>Its ship warps or gets ready for it.</summary>
    public bool Warps {get;init;}
    /// <summary>Next "Shared harvesting": what this follower knows of its targeted asteroid and its open harvest window.</summary>
    public MultiboxHarvest? Harvest {get;init;}
    /// <summary>Next "Reactor in group frame": this client's reactor in whole percent, while it shares it (in space).</summary>
    public int? Reactor {get;init;}
    /// <summary>Its ship has less energy than a warp needs. An older client does not say so.</summary>
    public bool ShortOfEnergy {get;init;}
    /// <summary>The identity a command of this action addresses: station launch uses the station context.</summary>
    public EnbMultiboxContext? ContextFor(string action)=>action=="launch"?StationContext:Context;
    public bool Follows(string action)=>action switch {"target"=>FollowTarget,"fire"=>FollowFire,"dock" or "land"=>FollowDock,"launch"=>FollowLaunch,_=>false};
}
/// <summary>Focus mode: Main fills the monitor area above a band of thumbnails of every other client.
/// NameSize is the text size of the thumbnails' character names (0: the default); HidesInterface: in space the thumbnails show no interface.</summary>
internal sealed record MultiboxFocusLayout(long Revision,bool On,Guid Main,int X,int Y,int Width,int Height,int NameSize=0,bool HidesInterface=false);
/// <summary>A follower's targeted asteroid: its contents as the target frame lists them, whether its Harvest button is
/// there, and its open harvest window (the asteroid and its items); its level of Prospect, whether something of the
/// asteroid goes into its hold, and the asteroid whose window the server has not closed yet. A client that does not tell
/// these has 0 and null.</summary>
internal sealed record MultiboxHarvest(uint Target,string[] Contents,uint Verb,uint? Open,MultiboxHarvestItem[] Items,int TechLevel,int Skill=0,bool? HasRoom=null,uint? Holds=null)
{
    public bool Same(MultiboxHarvest? other)=>other is not null&&Target==other.Target&&Verb==other.Verb&&Open==other.Open&&TechLevel==other.TechLevel&&Skill==other.Skill&&HasRoom==other.HasRoom&&Holds==other.Holds&&
        Contents.SequenceEqual(other.Contents)&&Items.SequenceEqual(other.Items);
}
internal sealed record MultiboxHarvestItem(int Slot,int TemplateId,string Name,uint Category,uint Subcategory,uint ItemType,int Level,int Icon,int Count,string Description,bool Fits=true);
internal sealed record MultiboxStationPose(uint Starbase,uint Room,float X,float Y,float Z,bool Run);
internal sealed record MultiboxStationSpawn(uint Starbase,int Index,int Max);
internal sealed record MultiboxMessage(int Version,string Kind,Guid Origin,Guid Input,string Action,MultiboxState? State,EnbMultiboxInput? Command=null,EnbMultiboxContext? Recipient=null)
{
    public long CombatSince {get;init;}=long.MinValue;
    public Guid CombatJournal {get;init;}
    public long CombatCursor {get;init;}
    public uint CombatTarget {get;init;}
    public uint CombatSector {get;init;}
    public EnbNext.Presentation.EnbCombatTarget CombatTargetLife {get;init;}
    public EnbNext.Presentation.EnbCombatBatch? Combat {get;init;}
    public bool Allows(MultiboxState? leader,EnbMultiboxContext? current,string server,EnbNext.Presentation.EnbMultiboxOptions options)
        => Version==MultiboxPeer.Version&&Kind=="command"&&Input!=Guid.Empty&&options.Enabled&&
            Command is {} input&&Recipient is {} recipient&&recipient==current&&
            input.Id==Input&&input.Action==Action&&
            Action switch {"target"=>options.FollowLeaderTarget,"fire"=>options.FollowLeaderFire,"dock" or "land"=>options.FollowLeaderDock,
                "launch"=>options.FollowLeaderLaunch,"shortcut"=>input.Target<12,"wormhole"=>options.FollowLeaderWormhole,"form"=>true,
                "harvest" or "harvestItem" or "harvestClose"=>options.SharedHarvest,_=>false}&&
            leader is {Leader:true}&&leader.Instance==Origin&&leader.ContextFor(Action)==input.Context&&
            leader.Server==server&&leader.GroupMembers.Contains(recipient.Avatar)&&
            input.Context.Sector==recipient.Sector;
}

// Each opted-in process owns one current-user pipe. Discovery never establishes membership:
// a successful versioned exchange with a live endpoint does.
internal sealed partial class MultiboxPeer : IAsyncDisposable
{
    internal const int Version=4,MaximumMessage=65536;
    private readonly string directory,endpoint;
    private readonly CancellationTokenSource stop=new();
    private readonly ConcurrentQueue<MultiboxMessage> incoming=new();
    private readonly Task listener,discovery;
    private MultiboxState current;
    private MultiboxState[] peers=[];
    private readonly HashSet<(Guid,Guid)> consumed=[];
    private readonly Queue<(Guid,Guid)> consumption=[];
    public MultiboxState[] Peers=>Volatile.Read(ref peers);
    public Guid Instance=>current.Instance;
    public MultiboxPeer(string directory,MultiboxState state)
    {
        this.directory=directory;current=state;
        Directory.CreateDirectory(directory);
        if(!OperatingSystem.IsWindows())File.SetUnixFileMode(directory,UnixFileMode.UserRead|UnixFileMode.UserWrite|UnixFileMode.UserExecute);
        endpoint=Path.Combine(directory,state.Instance.ToString("N")+".peer");
        listener=Task.Run(ListenAsync);discovery=Task.Run(DiscoverAsync);
    }
    public void Publish(MultiboxState state)
    {
        if(state.Instance!=Instance)throw new ArgumentException("Instance cannot change.");var old=Volatile.Read(ref current);
        bool sameShortcuts=old.Shortcuts.AsSpan().SequenceEqual(state.Shortcuts);
        long revision=old.ShortcutRevision+(old.Context!=state.Context||!sameShortcuts?1:0);
        // A caller that states the current revision (ShortcutRevision) is published as it is when the shortcuts are unchanged;
        // equal shortcuts in a new array take the published array, so an otherwise equal state compares equal below.
        var next=revision==state.ShortcutRevision&&(!sameShortcuts||ReferenceEquals(old.Shortcuts,state.Shortcuts))?state
            :state with {ShortcutRevision=revision,Shortcuts=sameShortcuts?old.Shortcuts:state.Shortcuts};
        // An equal state keeps the published object, so its framed state reply is not made again.
        if(!next.Equals(old))Volatile.Write(ref current,next);
    }
    public void PublishFocus(MultiboxFocusLayout? layout){var old=Volatile.Read(ref current);Volatile.Write(ref current,old with {Focus=layout});}
    public bool TryReceive(out MultiboxMessage? message)=>incoming.TryDequeue(out message);
    private MultiboxState? PeerOf(Guid instance)
    {
        foreach(var p in Peers)if(p.Instance==instance)return p;
        return null;
    }
    private string Pipe(Guid id)=>"EnbNext-multibox-"+id.ToString("N");
    private async Task ListenAsync()
    {
        try
        {
            // The next instance is created as soon as a connection is accepted. On
            // Unix a named pipe is a domain socket whose listener lives only while
            // an instance exists; a client queued while one request is handled
            // would otherwise be dropped when that instance is disposed.
            // Each peer keeps its connections open, so there are instances per peer besides the waiting one.
            NamedPipeServerStream NewServer()=>new(Pipe(Instance),PipeDirection.InOut,NamedPipeServerStream.MaxAllowedServerInstances,PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
            NamedPipeServerStream? waiting=null;
            try
            {
            for(int failed=0;!stop.IsCancellationRequested;)
            {
                try
                {
                    waiting??=NewServer();
                    if(!File.Exists(endpoint))await File.WriteAllTextAsync(endpoint,Environment.ProcessId.ToString()+":"+Process.GetCurrentProcess().StartTime.ToUniversalTime().Ticks,stop.Token);
                    await waiting.WaitForConnectionAsync(stop.Token);
                    var server=waiting;waiting=null;
                    try{waiting=NewServer();}
                    finally{_=ServeAsync(server);}
                    failed=0;
                }
                catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
                {
                    // One that hung up before it was waited for (on a busy PC an asker gives up after half a second) breaks
                    // that instance alone: the next one waits at once. What goes on failing is tried again a little later.
                    if(waiting is not null)await waiting.DisposeAsync();
                    waiting=null;
                    if(++failed>1)await Task.Delay(Math.Min(failed*10,1000),stop.Token);
                }
            }
            }
            finally{if(waiting is not null)await waiting.DisposeAsync();}
        }
        catch(OperationCanceledException){}
        finally{try{File.Delete(endpoint);}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}}
    }
    /// <summary>A peer's connection: its messages are answered in order until the peer closes it, this client stops, or
    /// a message is invalid. The peer keeps it (state requests once a second, commands, combat reads), so waiting for
    /// the next message has no deadline; a message once begun must arrive whole within 2 s.</summary>
    private async Task ServeAsync(NamedPipeServerStream server)
    {
        var deadline=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
        byte[] length=new byte[4],buffer=new byte[256];byte[]? asked=null;
        try
        {
            while(true)
            {
                await server.ReadExactlyAsync(length,stop.Token);int size=BinaryPrimitives.ReadInt32LittleEndian(length);
                if(size<1||size>MaximumMessage)return;
                if(buffer.Length<size)buffer=new byte[size];
                if(!deadline.TryReset()){deadline.Dispose();deadline=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);}
                deadline.CancelAfter(TimeSpan.FromSeconds(2));
                await server.ReadExactlyAsync(buffer.AsMemory(0,size),deadline.Token);
                // The asker's state request never changes: once read, the same bytes are that same request.
                if(asked is not null&&buffer.AsSpan(0,size).SequenceEqual(asked))
                {await server.WriteAsync(StateReply(),deadline.Token);await server.FlushAsync(deadline.Token);continue;}
                var request=JsonSerializer.Deserialize<MultiboxMessage>(buffer.AsSpan(0,size));
                if(request is null||request.Version!=Version||request.Origin==Guid.Empty||request.Origin==Instance)return;
                if(request.Kind=="state")
                {
                    asked=buffer.AsSpan(0,size).ToArray();
                    await server.WriteAsync(StateReply(),deadline.Token);await server.FlushAsync(deadline.Token);
                }
                else if(request.Kind=="combat")
                {
                    // A refused read is answered without a batch, so the asker need not wait for its deadline.
                    MultiboxMessage reply;
                    if(CombatRead is {} read&&PeerOf(request.Origin) is {} requester&&requester.Server==current.Server&&requester.GroupMembers.Contains(current.Avatar)&&current.GroupMembers.Contains(requester.Avatar))
                        lock(combatGate)reply=new(Version,"combat",Instance,Guid.Empty,"",null){Combat=read(request.CombatJournal,request.CombatCursor,request.CombatSince),CombatTargetLife=current.Context?.Sector==request.CombatSector?CombatTargetLife?.Invoke(request.CombatTarget)??default:default};
                    else reply=new(Version,"combat",Instance,Guid.Empty,"",null);
                    await WriteAsync(server,reply,deadline.Token);
                }
                else if(request.Kind=="feedback" && request.State is {} feedback && feedback.Instance==request.Origin)AcceptShortcutFeedback(feedback);
                else if(request.Kind=="announce" && request.State is {} announced && announced.Instance==request.Origin)AcceptAnnouncedState(announced);
                else if(request.Kind is "command" or "event" && request.Input!=Guid.Empty && PeerOf(request.Origin) is not null && incoming.Count<128)
                {
                    var key=(request.Origin,request.Input);
                    lock(consumed)if(consumed.Add(key)){consumption.Enqueue(key);if(consumption.Count>1024)consumed.Remove(consumption.Dequeue());incoming.Enqueue(request);}
                }
            }
        }
        catch(Exception ex) when(ex is IOException or JsonException or OperationCanceledException or ObjectDisposedException){}
        finally{deadline.Dispose();await server.DisposeAsync();}
    }
    // Each peer's connections are served on their own tasks; combat reads are answered one at a time, as one listener did.
    private readonly object combatGate=new();
    // Discovery's state connection to each peer, kept from round to round (only the discovery task uses them).
    private readonly Dictionary<Guid,NamedPipeClientStream> stateClients=[];
    private readonly List<Guid> goneClients=[];
    private CancellationTokenSource? askDeadline;
    private async Task DiscoverAsync()
    {
        try
        {
            while(!stop.IsCancellationRequested)
            {
                try{await DiscoverOnceAsync();}
                catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidOperationException){} // this round only: who is known stays, the next one looks again
                await Task.Delay(1000,stop.Token);
            }
        }
        catch(OperationCanceledException){}
        finally
        {
            foreach(var process in endpointProcesses.Values)process.Dispose();endpointProcesses.Clear();
            foreach(var client in stateClients.Values)await client.DisposeAsync();stateClients.Clear();
            await PruneLinksAsync(true);
            askDeadline?.Dispose();
        }
    }
    // So many rounds one another a peer whose process runs may leave without an answer in time before it counts as gone:
    // on a busy PC half a second is soon over, and who is not known is neither asked nor heard.
    internal const int Silences=3;
    private readonly Dictionary<Guid,int> silent=[];
    private async Task DiscoverOnceAsync()
    {
                var found=discovered;found.Clear();seenEndpoints.Clear();seenPeers.Clear();
                foreach(string file in Directory.EnumerateFiles(directory,"*.peer"))
                {
                    if(!Guid.TryParseExact(Path.GetFileNameWithoutExtension(file.AsSpan()),"N",out var id)||id==Instance)continue;
                    seenEndpoints.Add(file);
                    if(!EndpointAlive(file))continue;
                    seenPeers.Add(id);
                    if(await AskStateAsync(id) is {} state){silent.Remove(id);found.Add(state);}
                    else if(silent.GetValueOrDefault(id) is var times&&times<Silences&&PeerOf(id) is {} quiet){silent[id]=times+1;found.Add(quiet);}
                }
                lock(peerFeedbackGate)
                {
                    var known=peers;var next=MergeDiscovered(known,found);
                    if(!ReferenceEquals(next,known))Volatile.Write(ref peers,next);
                }
                found.Clear();
                foreach(var id in lastStates.Keys)if(!seenPeers.Contains(id))lastStates.Remove(id);
                foreach(var id in silent.Keys)if(!seenPeers.Contains(id))silent.Remove(id);
                goneClients.Clear();
                foreach(var id in stateClients.Keys)if(!seenPeers.Contains(id))goneClients.Add(id);
                foreach(var id in goneClients)if(stateClients.Remove(id,out var gone))await gone.DisposeAsync();
                await PruneLinksAsync();
                // Endpoints whose files are gone let their process go.
                foreach(var (path,process) in endpointProcesses)
                    if(!seenEndpoints.Contains(path)){process.Dispose();endpointProcesses.Remove(path);}
    }
    /// <summary>One state request to a peer over its kept connection (connected when there is none). A kept
    /// connection the peer has closed or let go quiet is opened again once; a failure on a new one waits for the next round.</summary>
    private async Task<MultiboxState?> AskStateAsync(Guid id)
    {
        for(int attempt=0;;attempt++)
        {
            bool kept=stateClients.TryGetValue(id,out var client);
            try
            {
                if(askDeadline is null||!askDeadline.TryReset()){askDeadline?.Dispose();askDeadline=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);}
                askDeadline.CancelAfter(TimeSpan.FromMilliseconds(500));var token=askDeadline.Token;
                if(client is null)
                {
                    client=new NamedPipeClientStream(".",Pipe(id),PipeDirection.InOut,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
                    stateClients[id]=client;
                    await client.ConnectAsync(token);
                }
                // The state request never changes: it is framed once.
                await client.WriteAsync(stateRequest??=Framed(new(Version,"state",Instance,Guid.Empty,"",null)),token);await client.FlushAsync(token);
                return await ReadDiscoveredStateAsync(client,id,token);
            }
            catch(Exception ex) when(ex is IOException or JsonException or OperationCanceledException or InvalidDataException or TimeoutException or UnauthorizedAccessException)
            {
                if(stateClients.Remove(id,out var broken))await broken.DisposeAsync();
                if(stop.IsCancellationRequested)throw;
                if(!kept||attempt>0)return null;
            }
        }
    }
    // The framed reply to a state request, made again only when the published state is another object: every peer
    // asks once a second. The listener and the kept state connections share it, so it is swapped whole.
    private sealed record StateFrame(MultiboxState State,byte[] Framed);
    private StateFrame? stateReply;
    private byte[] StateReply()
    {
        var state=Volatile.Read(ref current);
        var frame=Volatile.Read(ref stateReply);
        if(frame is null||!ReferenceEquals(frame.State,state))Volatile.Write(ref stateReply,frame=new(state,Framed(new(Version,"state",Instance,Guid.Empty,"",state))));
        return frame.Framed;
    }
    // Discovery's own storage, kept from round to round (only the discovery task uses it).
    private byte[]? stateRequest;
    private readonly HashSet<Guid> seenPeers=[];
    // Each peer's last state reply as sent and as read: a reply with the same bytes is that same state, so it is not
    // deserialized again (a quiet peer answers the same every second).
    private readonly Dictionary<Guid,(byte[] Payload,MultiboxState State)> lastStates=[];
    private async Task<MultiboxState?> ReadDiscoveredStateAsync(Stream stream,Guid id,CancellationToken token)
    {
        byte[] buffer=System.Buffers.ArrayPool<byte>.Shared.Rent(4);
        try
        {
            await stream.ReadExactlyAsync(buffer.AsMemory(0,4),token);int length=BinaryPrimitives.ReadInt32LittleEndian(buffer);
            if(length<1||length>MaximumMessage)throw new InvalidDataException("Invalid local message size.");
            if(buffer.Length<length){System.Buffers.ArrayPool<byte>.Shared.Return(buffer);buffer=System.Buffers.ArrayPool<byte>.Shared.Rent(length);}
            await stream.ReadExactlyAsync(buffer.AsMemory(0,length),token);
            return DiscoveredState(buffer,length,id);
        }
        finally{System.Buffers.ArrayPool<byte>.Shared.Return(buffer);}
    }
    private MultiboxState? DiscoveredState(byte[] buffer,int length,Guid id)
    {
        var payload=buffer.AsSpan(0,length);
        if(lastStates.TryGetValue(id,out var last)&&payload.SequenceEqual(last.Payload))return last.State;
        var reply=JsonSerializer.Deserialize<MultiboxMessage>(payload)??throw new InvalidDataException("Empty local message.");
        if(reply.Version==Version&&reply.Kind=="state"&&reply.Origin==id&&reply.State is {} state&&state.Instance==id&&state.GroupMembers is not null&&state.Name is not null&&state.Server is not null&&state.Sector is not null)
        {lastStates[id]=(payload.ToArray(),state);return state;}
        lastStates.Remove(id);return null;
    }
    private static byte[] Framed(MultiboxMessage message)
    {
        var payload=Serialized(message);
        var framed=new byte[payload.Length+4];BinaryPrimitives.WriteInt32LittleEndian(framed,payload.Length);payload.CopyTo(framed.AsSpan(4));
        return framed;
    }
    // A message's UTF-8 JSON (the bytes SerializeToUtf8Bytes makes) written into this thread's kept buffer: valid until
    // the thread serializes again, so callers copy it into their frame before awaiting anything.
    [ThreadStatic] private static System.Buffers.ArrayBufferWriter<byte>? t_messageBuffer;
    [ThreadStatic] private static Utf8JsonWriter? t_messageWriter;
    private static ReadOnlySpan<byte> Serialized(MultiboxMessage message)
    {
        var buffer=t_messageBuffer??=new(256);buffer.ResetWrittenCount();
        var writer=t_messageWriter;
        if(writer is null)t_messageWriter=writer=new Utf8JsonWriter(buffer);else writer.Reset(buffer);
        JsonSerializer.Serialize(writer,message);writer.Flush();
        if(buffer.WrittenCount>MaximumMessage)throw new InvalidDataException("Local message is too large.");
        return buffer.WrittenSpan;
    }
    private readonly List<MultiboxState> discovered=[];
    private readonly HashSet<string> seenEndpoints=new(StringComparer.Ordinal);
    // The process behind each live endpoint, found once: later rounds ask only whether it has exited, instead of
    // reading the endpoint file and opening the process again every second.
    private readonly Dictionary<string,Process> endpointProcesses=new(StringComparer.Ordinal);
    private bool EndpointAlive(string path)
    {
        if(endpointProcesses.TryGetValue(path,out var known))
        {
            try{if(!known.HasExited)return true;}
            catch(Exception ex) when(ex is InvalidOperationException or System.ComponentModel.Win32Exception){}
            known.Dispose();endpointProcesses.Remove(path);return false;
        }
        Process? process=null;
        try
        {
            var fields=File.ReadAllText(path).Split(':');
            if(fields.Length!=2||!int.TryParse(fields[0],out int pid)||!long.TryParse(fields[1],out long started))return false;
            process=Process.GetProcessById(pid);
            if(process.StartTime.ToUniversalTime().Ticks==started&&!process.HasExited){endpointProcesses[path]=process;process=null;return true;}
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception){}
        finally{process?.Dispose();}
        return false;
    }
    private sealed record PresenceLeasePath(string Directory,string Path);
    private static PresenceLeasePath? presenceLeasePath;
    // A lease another client holds is asked for every few seconds: on Windows the refused open is answered by
    // CreateFileW's invalid handle (the same exclusive open FileStream makes) instead of a thrown sharing violation.
    internal static FileStream? TryAcquirePresenceLease(string directory)
    {
        var lease=Volatile.Read(ref presenceLeasePath);
        if(lease is null||lease.Directory!=directory)
            Volatile.Write(ref presenceLeasePath,lease=new(directory,Path.Combine(directory,"presence.owner")));
        if(OperatingSystem.IsWindows())
        {
            var handle=CreateFileW(lease.Path,0xC0000000,0,IntPtr.Zero,4,0x80,IntPtr.Zero);
            if(handle.IsInvalid){handle.Dispose();return null;}
            return new(handle,FileAccess.ReadWrite);
        }
        try{return new(lease.Path,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){return null;}
    }
    [System.Runtime.InteropServices.DllImport("kernel32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,SetLastError=true,ExactSpelling=true)]
    private static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFileW(string name,uint access,uint share,IntPtr security,
        uint disposition,uint flags,IntPtr template);
    // A changed layout reaches the other clients now instead of at their next discovery round.
    public async Task AnnounceAsync()
    {
        var state=Volatile.Read(ref current);
        foreach(var peer in Peers)
            try{await ExchangeAsync(peer.Instance,new(Version,"announce",Instance,Guid.Empty,"",state),false,TimeSpan.FromMilliseconds(500));}
            catch(Exception ex) when(ex is IOException or OperationCanceledException or TimeoutException or JsonException or InvalidDataException or ObjectDisposedException){}
    }
    private void AcceptAnnouncedState(MultiboxState state)
    {
        lock(peerFeedbackGate)
        {
            var list=Volatile.Read(ref peers);int index=-1;for(int i=0;i<list.Length;i++)if(list[i].Instance==state.Instance){index=i;break;}if(index<0)return;
            var copy=(MultiboxState[])list.Clone();copy[index]=MergeShortcutFeedback(state,list[index]);Volatile.Write(ref peers,copy);
        }
    }
    public async Task SendAsync(Guid destination,string kind,Guid input,string action,CancellationToken token=default,EnbMultiboxInput? command=null,EnbMultiboxContext? recipient=null)
    {
        if(kind is not ("command" or "event")||input==Guid.Empty||PeerOf(destination) is null)return;
        await ExchangeAsync(destination,new(Version,kind,Instance,input,action,null,command,recipient),false,TimeSpan.FromSeconds(2),token);
    }
    // Each peer's connection for commands, events, announcements, shortcut feedback and combat reads, kept from message
    // to message; one exchange at a time uses it.
    private sealed class PeerLink
    {
        public readonly SemaphoreSlim Gate=new(1,1);
        public NamedPipeClientStream? Pipe;
        public CancellationTokenSource? Deadline;
        public bool Closed;
    }
    private readonly Dictionary<Guid,PeerLink> links=[];
    private readonly List<Guid> goneLinks=[];
    /// <summary>One message to a peer over its kept connection (connected when there is none), and its reply when one
    /// is asked. A kept connection the peer has closed is opened again once; a failure throws.</summary>
    private async Task<MultiboxMessage?> ExchangeAsync(Guid peer,MultiboxMessage message,bool reply,TimeSpan timeout,CancellationToken token=default)
    {
        PeerLink? link;
        while(true)
        {
            lock(links)if(!links.TryGetValue(peer,out link))links[peer]=link=new();
            await link.Gate.WaitAsync(stop.Token);
            if(!link.Closed)break;
            link.Gate.Release();
        }
        try
        {
            for(int attempt=0;;attempt++)
            {
                bool kept=link.Pipe is not null;
                if(link.Deadline is null||!link.Deadline.TryReset()){link.Deadline?.Dispose();link.Deadline=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);}
                var deadline=link.Deadline;deadline.CancelAfter(timeout);
                using var caller=token.CanBeCanceled?token.UnsafeRegister(static s=>((CancellationTokenSource)s!).Cancel(),deadline):default;
                try
                {
                    if(link.Pipe is null)
                    {
                        link.Pipe=new NamedPipeClientStream(".",Pipe(peer),PipeDirection.InOut,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
                        await link.Pipe.ConnectAsync(deadline.Token);
                    }
                    await WriteAsync(link.Pipe,message,deadline.Token);
                    return reply?await ReadAsync(link.Pipe,deadline.Token):null;
                }
                catch(Exception ex) when(ex is IOException or JsonException or OperationCanceledException or InvalidDataException or TimeoutException or ObjectDisposedException)
                {
                    var broken=link.Pipe;link.Pipe=null;if(broken is not null)await broken.DisposeAsync();
                    if(stop.IsCancellationRequested||token.IsCancellationRequested||!kept||attempt>0)throw;
                }
            }
        }
        finally{link.Gate.Release();}
    }
    // Connections to peers discovery no longer sees are closed (one in use is left for the next round); a sender that
    // already held a closed link takes a new one.
    private async Task PruneLinksAsync(bool all=false)
    {
        goneLinks.Clear();
        lock(links)foreach(var id in links.Keys)if(all||!seenPeers.Contains(id))goneLinks.Add(id);
        foreach(var id in goneLinks)
        {
            PeerLink? link;
            lock(links)if(!links.TryGetValue(id,out link))continue;
            if(all)await link.Gate.WaitAsync();else if(!link.Gate.Wait(0))continue;
            lock(links)links.Remove(id);
            try{link.Closed=true;if(link.Pipe is {} pipe){link.Pipe=null;await pipe.DisposeAsync();}link.Deadline?.Dispose();link.Deadline=null;}
            finally{link.Gate.Release();}
        }
        goneLinks.Clear();
    }
    internal static async Task WriteAsync(Stream stream,MultiboxMessage message,CancellationToken token)
    {
        // The length prefix and the payload go out in one rented buffer; the payload is serialized into the thread's
        // kept buffer and copied there before the write is awaited.
        byte[] framed=RentFramed(message,out int size);
        try
        {
            await stream.WriteAsync(framed.AsMemory(0,size),token);await stream.FlushAsync(token);
        }
        finally{System.Buffers.ArrayPool<byte>.Shared.Return(framed);}
    }
    private static byte[] RentFramed(MultiboxMessage message,out int size)
    {
        var payload=Serialized(message);
        byte[] framed=System.Buffers.ArrayPool<byte>.Shared.Rent(payload.Length+4);
        BinaryPrimitives.WriteInt32LittleEndian(framed,payload.Length);payload.CopyTo(framed.AsSpan(4));
        size=payload.Length+4;
        return framed;
    }
    internal static async Task<MultiboxMessage> ReadAsync(Stream stream,CancellationToken token)
    {
        // The length prefix and the payload are read into rented buffers and deserialized from there.
        byte[] buffer=System.Buffers.ArrayPool<byte>.Shared.Rent(4);
        try
        {
            await stream.ReadExactlyAsync(buffer.AsMemory(0,4),token);int length=BinaryPrimitives.ReadInt32LittleEndian(buffer);
            if(length<1||length>MaximumMessage)throw new InvalidDataException("Invalid local message size.");
            if(buffer.Length<length){System.Buffers.ArrayPool<byte>.Shared.Return(buffer);buffer=System.Buffers.ArrayPool<byte>.Shared.Rent(length);}
            await stream.ReadExactlyAsync(buffer.AsMemory(0,length),token);
            return JsonSerializer.Deserialize<MultiboxMessage>(buffer.AsSpan(0,length))??throw new InvalidDataException("Empty local message.");
        }
        finally{System.Buffers.ArrayPool<byte>.Shared.Return(buffer);}
    }
    public async ValueTask DisposeAsync()
    {stop.Cancel();await Task.WhenAll(listener,discovery);stop.Dispose();}
}
