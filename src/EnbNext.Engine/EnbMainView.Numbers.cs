using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

public sealed partial class EnbMainView
{
    private EnbSimpleSceneClass? _numbers;

    /// <summary>Not in the original client, which has them in <see cref="EnbUiView.Scene24"/>, over every window: the numbers of the damage in the Modern UI. They lie over space and what always stands on the screen, and under the windows.</summary>
    internal EnbSimpleSceneClass NumbersUnderWindows
    {
        get
        {
            if (_numbers is null)
            {
                _numbers = new EnbSimpleSceneClass();
                _numbers.SetFogEnable(false);
            }

            return _numbers;
        }
    }

    internal override void DrawUnderWindows()
    {
        if (_numbers is { RenderList.IsEmpty: false }) EnbWW3D.RenderScene(_numbers, Camera28!, false, false, Vector3.Zero);
    }

    private void ReleaseNumbers()
    {
        _numbers?.ReleaseRef();
        _numbers = null;
    }
}
