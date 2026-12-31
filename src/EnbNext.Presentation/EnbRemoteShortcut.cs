namespace EnbNext.Presentation;

// Explicit interprocess presentation: no remote inventory or mutable game owner crosses it.
public sealed record EnbRemoteShortcut(int Slot,string Name,string Tooltip,string? Icon,float Red,float Green,float Blue,bool Usable,bool Cooling,bool Active)
{
    public int RangeFrame {get;init;}=-1;
    public float RangeAngle {get;init;}
}
// Here: in the same sector, so its shortcuts can be pressed. Online: the client is there, wherever it is.
public sealed record EnbRemoteShortcutMember(uint Avatar,string Key,string Name,bool Here,EnbRemoteShortcut[] Slots,int[] Bindings)
{
    public bool Online {get;init;}=true;
}
