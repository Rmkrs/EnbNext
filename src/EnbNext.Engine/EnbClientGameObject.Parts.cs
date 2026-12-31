using EnbNext.Engine.Packets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The parts the packet 0xB4 gives an object, beside those of its "Legos" (co.cpp).</summary>
public unsafe partial class EnbClientGameObject
{
    /// <summary>+0xB8: where each part of the last such packet hangs; none before the first.</summary>
    public EnbStdVector<EnbStdVector<string>>? PartChains0B8 { get; private set; }

    /// <summary>006FEF70(packet): the parts of the packet before go, the last one first, and those of this one come, each as a Lego of kind 1 on the bone its name leads to; then the lamps and
    /// what else the ship shows are made anew (006FCB70). An object without a client is reported (0x8EC) and only keeps the names. A part whose asset makes no picture is left out; retail hands
    /// the controller a null there and reads through it. Not as in retail: the engines are those of <see cref="EngineFor"/>.</summary>
    public void SetParts(EnbHeapVector<EnbSubPart>* parts)
    {
        var controller = AttachmentController as EnbLegoNode;
        if (PartChains0B8 is { } old)
        {
            for (int i = controller is null ? 0 : old.Count; i > 0; i--) controller!.RemoveChild(old[i - 1])?.Release();
            old.Erase(0, old.Count);
            _sentParts.Clear();
        }

        if (Client is null) ReportAssertionFailure?.Invoke(0x00B82004, CoFile, 0x8EC);
        for (var part = parts->First; part != parts->Last; part++)
        {
            var chain = new EnbStdVector<string>();
            EnbLegoFactory.ParseChain(chain, part->Name.CStr());
            (PartChains0B8 ??= new EnbStdVector<EnbStdVector<string>>()).PushBack(chain);
            _sentParts.Add((int)part->Value);
        }

        FindUpgrade();      // an engine can stand before the wing
        for (int i = 0; i < _sentParts.Count; i++)
        {
            var chain = PartChains0B8![i];
            if (controller is null || Client is null || EnbLegoFactory.CreateLego(chain, 1, EngineFor(_sentParts[i]), Client, 1f) is not { } lego) continue;
            TakeOutOfBudget(chain, lego);
            controller.AddChild(lego);
            lego.Release();
        }

        InitializeShipVisuals();
    }
}
