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
    private FileStream? cacheLease;
    private static bool resolverInstalled;
    internal CefBrowserService(SdlGameWindow window,SdlBrowserSnapshots layers,Action<Action> post){this.window=window;this.layers=layers;this.post=post;}
    internal CefBrowserSurface Create(Uri uri,string profile,string query,bool silent=false)
    {
        if(!initialized)
        {
            try
            {
            string root=Path.Combine(AppContext.BaseDirectory,"cef");
            if(OperatingSystem.IsWindows())
            {
                if(LoadLibraryExW(Path.Combine(root,"libcef.dll"),0,0x1100)==0)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
                NativeLibrary.Load(Path.Combine(root,"EnbNext.Cef.dll"));
            }
            else {NativeLibrary.Load(Path.Combine(root,"libcef.so"));NativeLibrary.Load(Path.Combine(root,"libEnbNext.Cef.so"));}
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
        var page=new CefBrowserSurface(this,window,layers,post,uri,profile,query,silent){Next=first};first=page;return page;
    }
    /// <summary>The cookies and stores of the pages lie in it: on Linux it is open to the player alone, also when it was there already. On Windows it lies in his own files, which are his alone.</summary>
    internal static void MakeOwn(string folder)
    {
        const UnixFileMode Player=UnixFileMode.UserRead|UnixFileMode.UserWrite|UnixFileMode.UserExecute;
        if(OperatingSystem.IsWindows()){Directory.CreateDirectory(folder);return;}
        Directory.CreateDirectory(folder,Player);
        if(File.GetUnixFileMode(folder)!=Player)File.SetUnixFileMode(folder,Player);
    }
    internal void Pump(){if(!initialized)return;CefNative.enb_cef_pump();CefBrowserSurface? previous=null;for(var p=first;p is not null;){var next=p.Next;if(p.Retire()){if(previous is null)first=next;else previous.Next=next;}else previous=p;p=next;}}
    internal bool Handle(SDL_Event e){for(var p=first;p is not null;p=p.Next)if(p.Handle(e))return true;return false;}
    public void Dispose(){if(!Close(TimeSpan.FromSeconds(10)))throw new TimeoutException("CEF close did not drain");}
    /// <summary>The pages go and the browser ends. False: a page has not closed in that time, and the browser is left as it is.</summary>
    internal bool Close(TimeSpan limit)
    {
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
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] private static extern nint LoadLibraryExW(string path,nint file,uint flags);
}

internal sealed unsafe class CefBrowserSurface:IEnbInventoryBrowser,ISdlBrowserLayer
{
    internal CefBrowserSurface? Next;
    private readonly SdlGameWindow window;private readonly SdlBrowserSnapshots layers;private readonly Action<Action> post;
    private readonly Uri address;private readonly string query;private readonly CefNative.Event callback;private readonly CefNative.Resolve resolve;
    private nint page;private readonly CefBrowserService owner;private bool disposed,wanted,composing,hovered;private bool visible=>wanted&&!owner.Hidden;private readonly BrowserPageInput input;private readonly BrowserPageView view=new();private EnbUiRect bounds=>view.Bounds;private bool pressed;
    internal readonly TaskCompletionSource Ready=new(TaskCreationOptions.RunContinuationsAsynchronously);
    public event Action<string>? Failed;
    public event Action? PageLoaded,CloseRequested,EscapeRequested;
    /// <summary>The surface was disposed (its browser is closing).</summary>
    internal event Action? Closed;
    internal CefBrowserSurface(CefBrowserService owner,SdlGameWindow window,SdlBrowserSnapshots layers,Action<Action> post,Uri uri,string profile,string query,bool silent)
    {
        this.owner=owner;this.window=window;this.layers=layers;this.post=post;address=uri;this.query=query;input=owner.MakeInput();
        if(!BrowserPageRules.MayOpen(uri))throw new ArgumentException("The browser opens pages of the web only");
        callback=OnEvent;resolve=window.ProcAddress;
        page=CefNative.enb_cef_create(EnbNext.Net7.Net7StationBrowser.AppendQuery(uri,query).AbsoluteUri,Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(profile))),callback,0,resolve,window.NativeHandle,silent?1:0);
        if(page==0)throw new InvalidOperationException("CEF browser creation failed");layers.Add(this);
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
    public void Go(Uri uri){if(!BrowserPageRules.MayOpen(uri))throw new ArgumentException("The browser opens pages of the web only");if(!disposed&&page!=0)CefNative.enb_cef_navigate(page,uri.AbsoluteUri);}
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
    private void Place(){if(!disposed)CefNative.enb_cef_place(page,Math.Max(1,(int)Math.Round(bounds.Width)),Math.Max(1,(int)Math.Round(bounds.Height)),(float)window.Scale,visible?1:0);}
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
    public void ReleaseGpu(bool contextLost){if(!disposed)CefNative.enb_cef_release_gpu(page,contextLost?1:0);}
    public void Dispose(){if(disposed)return;Focus(false);disposed=true;layers.Remove(this);Ready.TrySetCanceled();CefNative.enb_cef_close(page);Closed?.Invoke();}
    internal bool Retire(){if(!disposed||CefNative.enb_cef_closed(page)==0)return false;CefNative.enb_cef_release(page);page=0;GC.KeepAlive(callback);GC.KeepAlive(resolve);return true;}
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
