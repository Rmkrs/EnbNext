using System.Runtime.CompilerServices;
using EnbNext.Engine;
using EnbNext.Net7.Retail;

namespace EnbNext.Net7.Tests;

/// <summary>Gives an object made without a client the tree of a ship (+0x88), which 006F2820 makes by its type.</summary>
internal static unsafe class EnbTestShipTree
{
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_AuxDataTree")]
    private static extern void Set(EnbClientGameObject obj, EnbAuxDataObject* tree);

    public static EnbShipAuxData* Ship(EnbClientGameObject obj)
    {
        if (obj.AuxDataTree == null) Set(obj, EnbAuxDataTrees.CreateByType(0, 1));
        return (EnbShipAuxData*)obj.AuxDataTree;
    }

    public static void Organic(EnbClientGameObject obj, uint state, byte value)
    {
        var ship = Ship(obj);
        (ship->IsOrganic.Property.State, ship->IsOrganic.Value) = (state, value);
    }

    public static void Thrust(EnbClientGameObject obj, uint state, int value)
    {
        var ship = Ship(obj);
        (ship->EngineThrustState.Property.State, ship->EngineThrustState.Value) = (state, value);
    }
}
