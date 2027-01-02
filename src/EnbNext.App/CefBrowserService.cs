using System.Runtime.InteropServices;
using EnbNext.Host.Sdl;
using EnbNext.Presentation;
using SDL;
using EnbNext.Rendering.OpenGL;
namespace EnbNext.App;

internal sealed unsafe class CefBrowserService : IDisposable
{
    private readonly SdlGameWindow window;
    private readonly SdlBrowserSnapshots layers;
    private readonly Action<Action> post;
    private CefBrowserSurface? first;
    /// <summary>A page takes the keys: the host lets go of all that is held in the game (EnbHostMessages.LetGo).</summary>
    internal Action? FocusTaken;
    /// <summary>The text of the keys starts and stops with a page. False: the window has it for good, and a page leaves it alone.</summary>
    internal bool OwnsText{get;init;}=true;
    internal BrowserPageInput MakeInput()=>new(()=>FocusTaken?.Invoke(),OwnsText?SetText:null);
    private void SetText(bool on){if(on)SDL.SDL3.SDL_StartTextInput(window.Window);else SDL.SDL3.SDL_StopTextInput(window.Window);}
    /// <summary>The page that has the pointer when it is there with these buttons down.</summary>
    internal CefBrowserSurface? Under(float x,float y,uint held){for(var p=first;p is not null;p=p.Next)if(p.IsUnder(x,y,held))return p;return null;}
    /// <summary>No page is seen, and none has the mouse or the keys; each is there again as it was when this ends.</summary>
    internal bool Hidden{get;set{if(field==value)return;field=value;for(var p=first;p is not null;p=p.Next)p.Seen();}}
    private bool initialized;
    /// <summary>The browser's files on their way, or there; null before the first page, and again when the browser could not start: the next page tries anew.</summary>
    private CefBrowserFiles? files;
    /// <summary>For tests: what is done before the browser starts, on a thread of its own.</summary>
    internal Action<CancellationToken>? Load{get;init;}
    /// <summary>The browser does not run yet: a page that is made now is on its way.</summary>
    internal bool Starts=>!initialized;
    /// <summary>A page that was on its way is made: for which server, and how long it took.</summary>
    internal Action<string,string>? Made;
    /// <summary>Where the browser lies.</summary>
    internal string Root{get;init;}=Path.Combine(AppContext.BaseDirectory,"cef");
    private FileStream? cacheLease;
    private static bool resolverInstalled;
    internal CefBrowserService(SdlGameWindow window,SdlBrowserSnapshots layers,Action<Action> post){this.window=window;this.layers=layers;this.post=post;}
    internal CefBrowserSurface Create(Uri uri,string profile,string query,bool silent=false,bool clear=false)
    {
        var page=new CefBrowserSurface(this,window,layers,post,uri,profile,query,silent,clear);
        if(initialized)page.Make();else files??=new CefBrowserFiles(Load??(end=>CefBrowserFiles.Load(Root,end)));
        layers.Add(page);page.Next=first;first=page;return page;
    }
    /// <summary>The files are there: the browser starts, and the pages that waited are made. Without one that waits it does not start.</summary>
    private void Begin(CefBrowserFiles done)
    {
        bool waits=false;for(var p=first;p is not null;p=p.Next)waits|=p.Waits;
        if(!waits&&done.Fault is null)return;
        files=null;
        string? why=null;long since=System.Diagnostics.Stopwatch.GetTimestamp();
        try{if(done.Fault is {} fault)throw new InvalidOperationException("The browser runtime could not be initialized.",fault);Start();}
        catch(InvalidOperationException fault){why=Reason(fault);}
        string took=FormattableString.Invariant($"loading took {done.Took.TotalMilliseconds:0} ms, starting {System.Diagnostics.Stopwatch.GetElapsedTime(since).TotalMilliseconds:0} ms");
        for(var p=first;p is not null;p=p.Next)
        {
            if(!p.Waits)continue;
            if(why is null)try{p.Make();Made?.Invoke(p.Host,FormattableString.Invariant($"made {p.Age.TotalMilliseconds:0} ms after it was asked for; ")+took);continue;}catch(InvalidOperationException fault){p.Fail(Reason(fault));continue;}
            p.Fail(why);
        }
    }
    private static string Reason(Exception fault){string why="not made: "+fault.Message;for(var inner=fault.InnerException;inner is not null;inner=inner.InnerException)why+=" "+inner.Message;return why;}
    private void Start()
    {
            try
            {
            string root=Root;
            if(!resolverInstalled){NativeLibrary.SetDllImportResolver(typeof(CefNative).Assembly,(name,_,_)=>name=="EnbNext.Cef"?NativeLibrary.Load(Path.Combine(root,OperatingSystem.IsWindows()?"EnbNext.Cef.dll":"libEnbNext.Cef.so")):0);resolverInstalled=true;}
            string cache;
            for(int slot=0;;slot++){cache=EnbNext.Installation.EnbOwnPlaces.Of("Cef","client-"+slot);MakeOwn(Path.GetDirectoryName(cache)!);MakeOwn(cache);try{cacheLease=new FileStream(Path.Combine(cache,"owner.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);break;}catch(IOException ex) when((ex.HResult&65535) is 11 or 32 or 33){}}
            if(CefNative.enb_cef_initialize(Path.Combine(root,OperatingSystem.IsWindows()?"EnbNext.CefHelper.exe":"EnbNext.CefHelper"),root,cache,EnbCefSwitches.Lines)==0)throw new InvalidOperationException("CEF initialization failed");
            initialized=true;
            }
            catch(Exception ex) when(ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException or System.ComponentModel.Win32Exception or IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                cacheLease?.Dispose();cacheLease=null;
                throw new InvalidOperationException("The browser runtime could not be initialized.",ex);
            }
    }
    /// <summary>The cookies and stores of the pages lie in it: on Linux it is open to the player alone, also when it was there already. On Windows it lies in his own files, which are his alone.</summary>
    internal static void MakeOwn(string folder)
    {
        const UnixFileMode Player=UnixFileMode.UserRead|UnixFileMode.UserWrite|UnixFileMode.UserExecute;
        if(OperatingSystem.IsWindows()){Directory.CreateDirectory(folder);return;}
        Directory.CreateDirectory(folder,Player);
        if(File.GetUnixFileMode(folder)!=Player)File.SetUnixFileMode(folder,Player);
    }
    internal void Pump(){if(initialized)CefNative.enb_cef_pump();else if(files is {Done:true} done)Begin(done);CefBrowserSurface? previous=null;for(var p=first;p is not null;){var next=p.Next;if(p.Retire()){if(previous is null)first=next;else previous.Next=next;}else previous=p;p=next;}}
    internal bool Handle(SDL_Event e){for(var p=first;p is not null;p=p.Next)if(p.Handle(e))return true;return false;}
    public void Dispose(){if(!Close(TimeSpan.FromSeconds(10)))throw new TimeoutException("CEF close did not drain");}
    /// <summary>The pages go and the browser ends. False: a page has not closed in that time, and the browser is left as it is.</summary>
    internal bool Close(TimeSpan limit)
    {
        // Without waiting for it: a page that is on its way just goes.
        files?.Leave();files=null;
        for(var p=first;p is not null;p=p.Next)p.Dispose();
        long since=Environment.TickCount64;
        while(first is not null)
        {
            Pump();if(first is null)break;
            if(Environment.TickCount64-since>=limit.TotalMilliseconds)return false;
            Thread.Sleep(1);
        }
        if(initialized){CefNative.enb_cef_shutdown();initialized=false;}
        cacheLease?.Dispose();cacheLease=null;return true;
    }
}

internal sealed unsafe class CefBrowserSurface:IEnbInventoryBrowser,ISdlBrowserLayer
{
    internal CefBrowserSurface? Next;
    private readonly SdlGameWindow window;private readonly SdlBrowserSnapshots layers;private readonly Action<Action> post;
    private readonly Uri address;private readonly string query;private readonly CefNative.Event callback;private readonly CefNative.Resolve resolve;
    private readonly string profile;private readonly bool silent,clear;private readonly long since=System.Diagnostics.Stopwatch.GetTimestamp();
    // 0 while the page is on its way: its place, whether it is to be seen and where it is to go are kept until it is made, and it has neither the mouse nor the keys.
    private nint page;private Uri? went;private bool failed;
    private readonly CefBrowserService owner;private bool disposed,wanted,composing,hovered;private bool visible=>wanted&&page!=0&&!owner.Hidden;private readonly BrowserPageInput input;private readonly BrowserPageView view=new();private EnbUiRect bounds=>view.Bounds;private bool pressed;
    internal readonly TaskCompletionSource Ready=new(TaskCreationOptions.RunContinuationsAsynchronously);
    public event Action<string>? Failed;
    public event Action? PageLoaded,CloseRequested,EscapeRequested;
    /// <summary>The surface was disposed (its browser is closing).</summary>
    internal event Action? Closed;
    internal CefBrowserSurface(CefBrowserService owner,SdlGameWindow window,SdlBrowserSnapshots layers,Action<Action> post,Uri uri,string profile,string query,bool silent,bool clear)
    {
        this.owner=owner;this.window=window;this.layers=layers;this.post=post;address=uri;this.query=query;this.profile=profile;this.silent=silent;this.clear=clear;input=owner.MakeInput();
        if(!BrowserPageRules.MayOpen(uri))throw new ArgumentException("The browser opens pages of the web only");
        callback=OnEvent;resolve=name=>window.ProcAddress(name);
    }
    internal bool Waits=>page==0&&!disposed&&!failed;
    internal string Host=>address.Host;
    internal TimeSpan Age=>System.Diagnostics.Stopwatch.GetElapsedTime(since);
    /// <summary>It cannot be made. The window is told in the next turn, as of every other fault of a page.</summary>
    internal void Fail(string why){failed=true;Deliver(2,why,null);}
    /// <summary>The browser runs: the page is made in it, at its place.</summary>
    internal void Make()
    {
        page=CefNative.enb_cef_create((went??EnbNext.Net7.Net7StationBrowser.AppendQuery(address,query)).AbsoluteUri,Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(profile))),callback,0,resolve,window.NativeHandle,silent?1:0,clear?1:0);
        if(page==0)throw new InvalidOperationException("CEF browser creation failed");if(begins.Length>0)CefNative.enb_cef_begins(page,begins);Place();
    }
    private int OnEvent(nint tag,int kind,nint text)
    {
        if(disposed)return kind is 4 or 5?1:0;
        // What the scripts of a page write can be what the player has typed there: nobody reads it. Only the line of BrowserPageSteps is known again, where it is asked for.
        if(kind==7){if(counts&&BrowserPageSteps.Read(Marshal.PtrToStringUTF8(text)) is {} line)steps.Hear(line.Key,line.Others);return 0;}
        string value=Marshal.PtrToStringUTF8(text)??"";
        if(kind is 4 or 5)
        {
            switch(BrowserPageRules.Decide(kind,value,address,query,out var target))
            {
                case BrowserPageRules.Verdict.Loads:return 0;
                case BrowserPageRules.Verdict.Asks:Deliver(RequestEvent,null,target);return 1;
                case BrowserPageRules.Verdict.Navigates:Deliver(NavigateEvent,target!.AbsoluteUri,null);return 1;
                default:return 1;
            }
        }
        Deliver(kind,value,null);return 0;
    }
    // The page's events reach the window in their order through one queue and one kept delivery: an event makes no
    // callback object of its own.
    private const int RequestEvent=-1,NavigateEvent=-2;
    private readonly Queue<(int Kind,string? Value,Uri? Uri)> events=new();
    private Action? deliver;
    private void Deliver(int kind,string? value,Uri? uri)
    {
        lock(events){events.Enqueue((kind,value,uri));if(events.Count==1)post(deliver??=DeliverQueued);}
    }
    private void DeliverQueued()
    {
        while(true)
        {
            (int Kind,string? Value,Uri? Uri) next;
            lock(events){if(!events.TryDequeue(out next))return;}
            if(disposed)continue;
            switch(next.Kind)
            {
                case RequestEvent:Requested?.Invoke(next.Uri!);break;
                case NavigateEvent:CefNative.enb_cef_navigate(page,next.Value!);break;
                case 1:Ready.TrySetResult();if(counts)Script(BrowserPageSteps.Code);PageLoaded?.Invoke();break;
                case 2:Ready.TrySetException(new IOException(next.Value));Failed?.Invoke(next.Value!);break;
                case 3:CloseRequested?.Invoke();break;
                case 6:Shape=int.TryParse(next.Value,out int shape)?shape:0;break;
            }
        }
    }
    /// <summary>Loads the address again (after the page failed to load).</summary>
    public event Action<Uri>? Requested;
    /// <summary>Runs a script in the page.</summary>
    public void Script(string code){if(!disposed&&page!=0)CefNative.enb_cef_script(page,code);}
    private string begins="";
    public string Begins{set{begins=value;if(!disposed&&page!=0)CefNative.enb_cef_begins(page,value);}}
    public void Go(Uri uri){if(!BrowserPageRules.MayOpen(uri))throw new ArgumentException("The browser opens pages of the web only");if(disposed)return;if(page==0)went=uri;else CefNative.enb_cef_navigate(page,uri.AbsoluteUri);}
    private readonly BrowserPageSteps steps=new();private bool counts;
    public bool CountsSteps{set=>counts=value;}
    public int Step=>steps.Now;
    public void Back()=>Script("history.back()");
    public EnbUiRect Bounds{get=>bounds;set{view.Bounds=value;Place();}}
    /// <summary>The windows of the game that lie over the page: it is neither drawn nor pressed there.</summary>
    public IReadOnlyList<EnbUiRect> Covered{set=>view.Covered=value;}
    /// <summary>The page was pressed since this was asked last.</summary>
    public bool TakePressed(){bool was=pressed;pressed=false;return was;}
    /// <summary>The pointer the page wants, as the browser counts them (cef_cursor_type_t).</summary>
    internal int Shape{get;private set;}
    internal bool IsUnder(float x,float y,uint held)=>!disposed&&visible&&input.Moves(view.Contains(x,y),held);
    public bool IsVisible{get=>wanted;set{wanted=value;Seen();}}
    internal void Seen(){Place();if(!visible)Focus(false);}
    private void Place(){if(!disposed&&page!=0)CefNative.enb_cef_place(page,Math.Max(1,(int)Math.Round(bounds.Width)),Math.Max(1,(int)Math.Round(bounds.Height)),(float)window.Scale,visible?1:0);}
    private void Focus(bool value){input.Focus(value);if(page!=0)CefNative.enb_cef_focus(page,value?1:0);if(!value){if(composing&&page!=0)CefNative.enb_cef_ime(page,"",0,0,0);composing=false;}}
    public void Draw(EnbGlApi gl,EnbOpenGlUiCompositor compositor,int framebuffer,int width,int height,double scale)
    {
        if(disposed)return;
        if(!visible)return;
        float s=(float)scale;
        for(int popup=0;popup<2;popup++)
        {
            if(CefNative.enb_cef_frame(page,popup,out var frame,out var rect)==0)continue;
            var target=popup==0?bounds:new EnbUiRect(bounds.X+rect.X,bounds.Y+rect.Y,rect.Width,rect.Height);
            foreach(var piece in view.Pieces)
                compositor.DrawPremultiplied(gl,framebuffer,width,height,frame.Texture,
                    new((float)target.X*s,(float)target.Y*s,(float)target.Right*s,(float)target.Bottom*s),new((float)piece.X*s,(float)piece.Y*s,(float)piece.Right*s,(float)piece.Bottom*s));
        }
    }
    public void ReleaseGpu(bool contextLost){if(!disposed&&page!=0)CefNative.enb_cef_release_gpu(page,contextLost?1:0);}
    public void Dispose(){if(disposed)return;Focus(false);disposed=true;layers.Remove(this);Ready.TrySetCanceled();if(page!=0)CefNative.enb_cef_close(page);Closed?.Invoke();}
    internal bool Retire(){if(!disposed)return false;if(page==0)return true;if(CefNative.enb_cef_closed(page)==0)return false;CefNative.enb_cef_release(page);page=0;GC.KeepAlive(callback);GC.KeepAlive(resolve);return true;}
    internal bool Handle(SDL_Event e)
    {
        if(disposed)return false;var type=(SDL_EventType)e.type;
        if(type is SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST or SDL_EventType.SDL_EVENT_WINDOW_MINIMIZED){Focus(false);return false;}
        if(!visible)return false;
        int modifiers=0;uint mod=(uint)(type is SDL_EventType.SDL_EVENT_KEY_DOWN or SDL_EventType.SDL_EVENT_KEY_UP?e.key.mod:SDL.SDL3.SDL_GetModState());if((mod&SDL.SDL3.SDL_KMOD_SHIFT)!=0)modifiers|=2;if((mod&SDL.SDL3.SDL_KMOD_CTRL)!=0)modifiers|=4;if((mod&SDL.SDL3.SDL_KMOD_ALT)!=0)modifiers|=8;
        if(type is SDL_EventType.SDL_EVENT_MOUSE_MOTION or SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN or SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP or SDL_EventType.SDL_EVENT_MOUSE_WHEEL)
        {
            double x=type==SDL_EventType.SDL_EVENT_MOUSE_MOTION?e.motion.x:type==SDL_EventType.SDL_EVENT_MOUSE_WHEEL?e.wheel.mouse_x:e.button.x;
            double y=type==SDL_EventType.SDL_EVENT_MOUSE_MOTION?e.motion.y:type==SDL_EventType.SDL_EVENT_MOUSE_WHEEL?e.wheel.mouse_y:e.button.y;
            bool inside=view.Contains(x,y);
            bool down=type==SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN;
            bool ours=down?input.Press(e.button.button,inside):type==SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP?input.Release(e.button.button):input.Moves(inside,type==SDL_EventType.SDL_EVENT_MOUSE_MOTION?(uint)e.motion.state:0);
            if(!ours){if(hovered){CefNative.enb_cef_mouse(page,0,(int)Math.Round(x-bounds.X),(int)Math.Round(y-bounds.Y),0,1,modifiers|input.Buttons);hovered=false;}if(down)Focus(false);return false;}hovered=inside;modifiers|=input.Buttons;
            int px=(int)Math.Round(x-bounds.X),py=(int)Math.Round(y-bounds.Y);
            if(type==SDL_EventType.SDL_EVENT_MOUSE_MOTION)CefNative.enb_cef_mouse(page,0,px,py,0,inside?0:1,modifiers);
            else if(type==SDL_EventType.SDL_EVENT_MOUSE_WHEEL)CefNative.enb_cef_mouse(page,2,px,py,(int)(e.wheel.x*120),(int)(e.wheel.y*120),modifiers);
            else{if(down){pressed=true;Focus(true);}CefNative.enb_cef_mouse(page,1,px,py,e.button.button==1?0:e.button.button==2?1:2,down?0:1,modifiers,Math.Max(1,(int)e.button.clicks));}
            return true;
        }
        if(!input.Focused)return false;
        if(type is SDL_EventType.SDL_EVENT_KEY_DOWN or SDL_EventType.SDL_EVENT_KEY_UP)
        {
            if(e.key.scancode==SDL_Scancode.SDL_SCANCODE_ESCAPE){if(type==SDL_EventType.SDL_EVENT_KEY_DOWN&&!e.key.repeat&&modifiers==0){if(EscapeRequested is {} escape)escape();else CloseRequested?.Invoke();}return true;}
            int key=SdlOptionsKeyboard.Code(e.key);if(key==0x100)key=13;CefNative.enb_cef_key(page,type==SDL_EventType.SDL_EVENT_KEY_UP?2:0,key,NativeKey(e.key,key,type==SDL_EventType.SDL_EVENT_KEY_UP),modifiers,0);return true;
        }
        if(type==SDL_EventType.SDL_EVENT_TEXT_EDITING&&e.edit.text!=null){string text=Marshal.PtrToStringUTF8((nint)e.edit.text)??"";composing=text.Length>0;int start=Utf16Offset(text,e.edit.start),end=Utf16Offset(text,e.edit.start+e.edit.length);CefNative.enb_cef_ime(page,text,start,end-start,0);return true;}
        if(type==SDL_EventType.SDL_EVENT_TEXT_INPUT&&e.text.text!=null){string text=Marshal.PtrToStringUTF8((nint)e.text.text)??"";if(composing){CefNative.enb_cef_ime(page,text,0,0,1);composing=false;}else foreach(char c in text)CefNative.enb_cef_key(page,3,c,0,modifiers,c);return true;}
        return false;
    }
    private static int Utf16Offset(string text,int codepoints){int result=0;foreach(var rune in text.EnumerateRunes()){if(codepoints--<=0)break;result+=rune.Utf16SequenceLength;}return result;}
    private static int NativeKey(SDL_KeyboardEvent key,int virtualKey,bool up)
    {
        if(!OperatingSystem.IsWindows())return (int)key.raw;
        uint scan=MapVirtualKeyW((uint)virtualKey,4);return 1|((int)(scan&255)<<16)|((scan&0xff00)!=0?1<<24:0)|(key.repeat?1<<30:0)|(up?unchecked((int)0xc0000000):0);
    }
    [DllImport("user32.dll")] private static extern uint MapVirtualKeyW(uint code,uint mapType);
}
