namespace EnbNext.Engine;

internal interface IEnbInventoryBrowser:IDisposable {
 bool IsVisible {get;set;} EnbUiRect Bounds {get;set;}
 event Action<string>? Failed;event Action? PageLoaded,CloseRequested;
 /// <summary>A request the page makes to the game (a page address on EnbInventoryUi.PageRequestHost; never loaded).</summary>
 event Action<Uri>? Requested;
 /// <summary>Runs a script in the page.</summary>
 void Script(string code);
 /// <summary>What runs in each page that is loaded from now on, before anything of it is seen; empty: nothing.</summary>
 string Begins {set{}}
 /// <summary>Goes on to another address in the same page. When only what is behind the # is another one, the page stays and is told by the browser; PageLoaded does not come then.</summary>
 void Go(Uri address);
 /// <summary>Whether it is to know which page of its history is shown (Step).</summary>
 bool CountsSteps {set{}}
 /// <summary>Which of the pages it went through is shown, in the order in which they were first seen; 0 the first, before which there is none.</summary>
 int Step=>0;
 /// <summary>To the page before this one.</summary>
 void Back(){}
 /// <summary>The windows of the game that lie over the page, in the units of its place: it is not there under them.</summary>
 IReadOnlyList<EnbUiRect> Covered {set{}}
 /// <summary>The page was pressed since this was asked last.</summary>
 bool TakePressed()=>false;
}
