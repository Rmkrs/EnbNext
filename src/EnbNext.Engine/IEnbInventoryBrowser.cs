namespace EnbNext.Engine;

internal interface IEnbInventoryBrowser:IDisposable {
 bool IsVisible {get;set;} EnbUiRect Bounds {get;set;}
 event Action<string>? Failed;event Action? PageLoaded,CloseRequested;
 /// <summary>A request the page makes to the game (a page address on EnbInventoryUi.PageRequestHost; never loaded).</summary>
 event Action<Uri>? Requested;
 /// <summary>An error of the page's own scripts; nobody but the log hears of it.</summary>
 event Action<string>? Complained {add{} remove{}}
 /// <summary>Runs a script in the page.</summary>
 void Script(string code);
 /// <summary>The windows of the game that lie over the page, in the units of its place: it is not there under them.</summary>
 IReadOnlyList<EnbUiRect> Covered {set{}}
 /// <summary>The page was pressed since this was asked last.</summary>
 bool TakePressed()=>false;
}
