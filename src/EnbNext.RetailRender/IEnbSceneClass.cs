namespace EnbNext.RetailRender;

/// <summary>SceneClass: the slots RenderObjClass calls (vt+0x0C from 00942140, vt+0x10 from 00942160) and the register
/// pair (vt+0x3C / vt+0x40) the light's scene slots call.</summary>
public interface IEnbSceneClass
{
    /// <summary>The inline add every scene user writes: +0x04 + 1 (every scene derives from RefCountClass 00AE7FB0).</summary>
    void AddRef();
    /// <summary>The inline release: +0x04 - 1, and at 0 vt+0 (Delete_This).</summary>
    void ReleaseRef();

    /// <summary>Scene vt+0x0C.</summary>
    void AddRenderObject(EnbRenderObjClass obj);
    /// <summary>Scene vt+0x10.</summary>
    void RemoveRenderObject(EnbRenderObjClass obj);
    /// <summary>Scene vt+0x3C Register(obj, type).</summary>
    void Register(object obj, int type);
    /// <summary>Scene vt+0x40 Unregister(obj, type).</summary>
    void Unregister(object obj, int type);

    /// <summary>vt+0x44 Compute_Point_Visibility(rinfo, point), as the default dazzle visibility handler 0096EC80 calls it
    /// on the dazzle's scene. Every retail scene vtable has SimpleSceneClass's 00966010 there (00B120FC, the game scene
    /// bases 00AEA790 / 00B03D3C, the lit scene 00B03E4C, 00AFF1F4 of the UI view 006DA4D0; SceneObjectCtor 009659B0 writes
    /// 00B120FC with no base vtable in between), so the slot has no base body: every scene implements it
    /// (EnbSimpleSceneClass).</summary>
    float ComputePointVisibility(ref EnbRenderInfoClass rinfo, System.Numerics.Vector3 point);
}
