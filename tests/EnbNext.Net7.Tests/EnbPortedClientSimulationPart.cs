using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The simulation's part of the ported client: the game objects are in the loop itself; here is what the sclient makes for them (00741180), and
/// what the interface asks each of them in a frame.</summary>
internal sealed unsafe class EnbPortedClientSimulationPart : EnbPortedClientPart
{
    private EnbHeapString _text;

    public override void Begin(EnbPortedClientWorld client)
    {
        // "proj_dec.ini" of nobody: its textures want a graphics card.
        client.DecalManager = new EnbProjectedDecalManager(EnbRetailIniDocument.Parse(""), EnbW3DAssetManager.Instance!);
        client.DecalDefinitions1334 = new EnbDecalDefinitionManager(EnbW3DAssetManager.Instance!, EnbClientGameObject.Files!);
        client.Galaxy12A0 = EnbRetailHeap.AllocateMemory<EnbGalaxyMapClient>();
        EnbGalaxyMapClient.Construct(client.Galaxy12A0, false);
        _text.Construct();
        client.LocalPlayer.Initialize(client.PlayerObjectId);
    }

    public override void View(EnbPortedClientWorld client)
    {
        for (var node = client.GameObjects.First; node != null; node = EnbClientRegistry<EnbClientGameObject>.Next(node))
        {
            var obj = node.NodeObject!;
            if (!obj.CanBeTargeted()) continue;
            obj.GetDisplayName(ref _text);
            obj.TakeChangedDisplayName(ref _text);
            obj.GetLevelText(ref _text);
            if (obj.HasGuild()) obj.GetGuildTag(ref _text);
            obj.HasGuildChanged();
        }
    }

    public override void End(EnbPortedClientWorld client)
    {
        _text.Destruct();
        client.LocalPlayer.Destroy();
        EnbGalaxyMapClient.Destruct(client.Galaxy12A0);
        EnbRetailHeap.FreeMemory(client.Galaxy12A0);
        client.Galaxy12A0 = null;
        client.DecalDefinitions1334!.Destroy();
        client.DecalDefinitions1334 = null;
        client.DecalManager!.Destroy();
        client.DecalManager = null;
    }
}
