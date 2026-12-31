using System.Numerics;

namespace EnbNext.Net7.Tests;

/// <summary>The colours of the chat when nothing is chosen (007F1AD0), in the order of 00765010.</summary>
internal static class EnbTestChatColours
{
    public static readonly Vector3[] Defaults =
    [
        new(.31f,1,0), new(.9f,.9f,.9f), new(1,.6f,0), new(.99f,.33f,.99f),
        new(.8f,.2f,.8f), new(.31f,1,0), new(.31f,1,0), new(1,.6f,0),
        new(.7f,.7f,1), new(1,.1f,.3f), new(.33f,.99f,.99f), new(.5f,.5f,1),
        new(.5f,1,.5f), new(1,1,1), new(.8f,.8f,.8f), new(.9f,.9f,.5f),
        new(.9f,.9f,.9f), new(.99f,.33f,.33f), new(.9f,.9f,.9f), new(.9f,.9f,.9f),
        new(.9f,.9f,.9f), new(.99f,.33f,.33f), new(.9f,.9f,.9f), new(.33f,.99f,.99f)
    ];
}
