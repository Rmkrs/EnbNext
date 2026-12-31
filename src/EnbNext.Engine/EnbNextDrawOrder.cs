using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What lies over what in the windows Next has of its own in a scene of the client: the login screen's own parts, the import of accounts and the groups. What is made there without a container has no static sort level, and is drawn in the walk of the
/// scene before every part that has one, so also before what it lies on.
/// <para>The rule is retail's: a text gets the level of its container, or the lowest of the container's parts, less one (006D5920); a mesh that stands on another the same by 004967F0. A higher level is drawn earlier, and each window has a layer of its
/// own, the later one over the earlier.</para></summary>
internal static class EnbNextDrawOrder
{
    /// <summary>The frame of a window, behind the buttons that lie on it ("FE01A.BUTTON_NAME": 15). The frame of a question has 3 (005875C0), for all that lies on it is made for it.</summary>
    public const int Frame = 20;

    /// <summary>It lies on that, and is drawn right behind it.</summary>
    public static void LayOn(EnbRenderObjClass what, EnbRenderObjClass? below)
    {
        if (below is not null && !EnbRenderObjFunctions.AdjustSortLevel(what, -1, below)) what.SetStaticSortLevel(1); // 006D5920: one that lies on 1 has 1
    }
}
