namespace EnbNext.RetailRender;

/// <summary>The object RenderObjClass +0x88 points at, as the scene walk 009661C0 calls it (its type and vtable are not
/// traced): hook vt+4 before the object's Render (true lets Render run), hook vt+8 after.</summary>
public interface IEnbRenderHook
{
    /// <summary>Hook vt+4(obj, rinfo): true lets the walk call the object's Render.</summary>
    bool PreRender(EnbRenderObjClass obj, ref EnbRenderInfoClass rinfo);
    /// <summary>Hook vt+8(obj, rinfo), always after.</summary>
    void PostRender(EnbRenderObjClass obj, ref EnbRenderInfoClass rinfo);
    /// <summary>Hook vt+0(1): its deleting destructor, called by the render object's destructor 00941390.</summary>
    void Delete();
}
