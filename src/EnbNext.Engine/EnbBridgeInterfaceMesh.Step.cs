using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The frame of a window's mesh (ui_mesh.cpp): each of its rows (<see cref="Entries4C"/>) has one item at a time at work, taken from its front; those at work lie in
/// <see cref="List30"/>, and the animations among them pose the model together.</summary>
public sealed partial class EnbBridgeInterfaceMesh
{
    /// <summary>005B8B20: the model, counted.</summary>
    public EnbRenderObjClass? GetModel()
    {
        Model1C?.AddRef();
        return Model1C;
    }

    /// <summary>005BA2A0(row) (RET 4): nothing at work and nothing waiting in it. (The flag of a row whose item is at work can be off already: 005DD3C0.)</summary>
    public bool IsIdle(int entry)
    {
        if (Flags5C.Vector![entry] != 0 || Entries4C.Vector![entry]!.Head.Next is { Next: not null }) return false;
        for (var node = List30.Head.Next; node is { Next: not null }; node = node.Next)
            if (((EnbBridgeMeshMemberNode)node).Item0C!.Entry18 == entry) return false;
        return true;
    }

    /// <summary>005BA320(place, back) (RET 8): the animation at that place of the pose is at its last frame, or when it runs back at its first; or there is none (raw). Retail reads through one that has lost its animation.</summary>
    public bool IsAnimationOver(int index, bool back)
    {
        var entry = HAnimCombo2C!.Entries[index];
        if (entry?.Anim is null) return true;
        return back ? entry.Frame <= 0f : entry.Frame >= (float)(entry.Anim.GetNumFrames() - 1);
    }

    /// <summary>005B92D0(row) (thunk of 005B9410, RET 4; raw): when nothing of the row is at work, its items from the front on: one that is done at once (vt+4 false) is deleted; the
    /// first that is not goes to the front of <see cref="List30"/> and is the answer. A row of -1: none.</summary>
    private EnbBridgeMeshItem? StartNext(int entry)
    {
        if (entry == -1 || Flags5C.Vector![entry] != 0) return null;
        while (Entries4C.Vector![entry]!.Head.Next is EnbBridgeMeshMemberNode { Next: not null } node)
        {
            var item = node.Item0C;
            if (item!.Run())
            {
                Flags5C.Vector![entry] = 1;
                EnbIniListNode.LinkAfter(List30.Head, node);
                return item;
            }
            item.ScalarDeletingDestructor();
        }
        return null;
    }

    /// <summary>005B9410 (thunk of the windows' vt+0x60; raw), once a frame: each row that rests starts its next item; the pose is emptied, and every item at work makes its step
    /// (vt+8), an animation putting itself back into the pose. One that is over (false) is told so (vt+0xC) and deleted, and the next one of its row makes its step in the same
    /// frame. Then the pose goes to the model (vt+0x94), its weights made one, or the model has none (vt+0xA0).</summary>
    public void Step()
    {
        for (int i = 0; i < Count6C; i++) StartNext(i);
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        float seconds = (float)(uint)(dx8.TextureClock - dx8.PreviousTextureClock) * 0.001f;
        var pose = HAnimCombo2C!;
        if (pose.Count != 0) pose.ClearEntries();
        for (var node = List30.Head.Next is { Next: not null } first ? first : null; node is not null;)
        {
            var next = node.Next is { Next: not null } following ? following : null;
            var item = ((EnbBridgeMeshMemberNode)node).Item0C;
            while (item is not null)
            {
                int entry = item.Entry18;
                if (item.Slot08(seconds)) break;
                item.Slot0C();
                item.ScalarDeletingDestructor();
                item = StartNext(entry);
            }
            node = next;
        }
        if (pose.Count == 0)
        {
            Model1C!.SetAnimation();
            return;
        }
        pose.Normalize();
        Model1C!.SetAnimation(pose);
    }

    /// <summary>ClearUiMeshAnimationQueue 005B9830 (raw): every item at work is told that it is over, and deleted; its row rests.</summary>
    public void ClearOwnItems()
    {
        for (var node = List30.Head.Next is { Next: not null } first ? first : null; node is not null;)
        {
            var next = node.Next is { Next: not null } following ? following : null;
            var item = ((EnbBridgeMeshMemberNode)node).Item0C!;
            if (item.Entry18 != -1) Flags5C.Vector![item.Entry18] = 0;
            item.Slot0C();
            item.ScalarDeletingDestructor();
            node = next;
        }
    }
}
