using System.Reflection;

namespace EnbNext.RetailRender.Tests;

/// <summary>HLodClass vtable 00B1327C (+0x04..+0x164, continuing at 00B1337C): each traced slot's port is declared on the
/// class that owns that RVA in retail. Not ported yet: +0x04 delete 0098BDF0 (.NET), +0x54 Set_Position 0098DF00, +0xF0 /
/// +0xF4 0098D110 / 0098D1D0, +0x100 0098F1D0, +0x108 0098EA70, +0x140 / +0x144 decals, +0x164 Scale 0098EF60.</summary>
public sealed class EnbHLodVtableTests
{
    [Theory]
    [InlineData("+0x08 Clone 0098CF60", nameof(EnbHLodClass.Clone))]
    [InlineData("+0x20 GetNumPolys 0098DCA0", nameof(EnbHLodClass.GetNumPolys))]
    [InlineData("+0x24 Render 0098DD50", nameof(EnbHLodClass.Render))]
    [InlineData("+0x50 SetTransform 0098DEE0", nameof(EnbHLodClass.SetTransform))]
    [InlineData("+0x58 SetSceneField 0098DF20", nameof(EnbHLodClass.SetSceneField))]
    [InlineData("+0x5C ClearSceneField 0098DFA0", nameof(EnbHLodClass.ClearSceneField))]
    [InlineData("+0x60 GetNumSubObjects 0098E020", nameof(EnbHLodClass.GetNumSubObjects))]
    [InlineData("+0x64 GetSubObject 0098E050", nameof(EnbHLodClass.GetSubObject))]
    [InlineData("+0x6C RemoveSubObject 0098E0F0", nameof(EnbHLodClass.RemoveSubObject))]
    [InlineData("+0x84 AddSubObjectToBone 0098E4B0", nameof(EnbHLodClass.AddSubObjectToBone))]
    [InlineData("+0x90 UpdateSubObjectTransforms 0098F090", nameof(EnbHLodClass.UpdateSubObjectTransforms))]
    [InlineData("+0x104 PrepareLod 0098E9A0", nameof(EnbHLodClass.PrepareLod))]
    [InlineData("+0x10C IncrementLod 0098EB60", nameof(EnbHLodClass.IncrementLod))]
    [InlineData("+0x110 DecrementLod 0098EC30", nameof(EnbHLodClass.DecrementLod))]
    [InlineData("+0x114 GetCost 0098ECF0", nameof(EnbHLodClass.GetCost))]
    [InlineData("+0x118 GetValue 0098ED00", nameof(EnbHLodClass.GetValue))]
    [InlineData("+0x11C GetPostIncrementValue 0098ED10", nameof(EnbHLodClass.GetPostIncrementValue))]
    [InlineData("+0x120 SetLodLevel 0098ED30", nameof(EnbHLodClass.SetLodLevel))]
    [InlineData("+0x124 GetLodLevel 0098EE10", nameof(EnbHLodClass.GetLodLevel))]
    [InlineData("+0x128 GetLodCount 0098EE20", nameof(EnbHLodClass.GetLodCount))]
    [InlineData("+0x12C SetLodBias 0098D2F0", nameof(EnbHLodClass.SetLodBias))]
    [InlineData("+0x130 CalculateCostValueArrays 0098EE30", nameof(EnbHLodClass.CalculateCostValueArrays))]
    public void HlodOwnsItsSlot(string slot, string member) => AssertDeclaredOn(typeof(EnbHLodClass), member, slot);

    [Theory]
    [InlineData("+0x34 AddToScene 00942140", nameof(EnbRenderObjClass.AddToScene))]
    [InlineData("+0x38 RemoveFromScene 00942160", nameof(EnbRenderObjClass.RemoveFromScene))]
    public void TheBaseOwnsItsSlot(string slot, string member) => AssertDeclaredOn(typeof(EnbRenderObjClass), member, slot);

    [Theory]
    [InlineData("+0x10 GetName 00986140", nameof(EnbCompositeRenderObjClass.GetName))]
    [InlineData("+0x14 SetName 00986150", nameof(EnbCompositeRenderObjClass.SetName))]
    public void TheCompositeOwnsItsSlot(string slot, string member) => AssertDeclaredOn(typeof(EnbCompositeRenderObjClass), member, slot);

    private static void AssertDeclaredOn(Type owner, string member, string slot)
    {
        var methods = typeof(EnbHLodClass).GetMethods(BindingFlags.Public | BindingFlags.Instance).Where(m => m.Name == member).ToList();
        Assert.True(methods.Count > 0, $"{slot}: no {member}");
        Assert.Contains(methods, m => m.DeclaringType == owner);
    }
}
