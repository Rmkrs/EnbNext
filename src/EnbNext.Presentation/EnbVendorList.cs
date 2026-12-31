using System.Collections.Immutable;

namespace EnbNext.Presentation;

public static class EnbVendorList
{
    // Current client.exe 00BAE854; these captions are binary strings, not INI entries.
    public static readonly ImmutableArray<string> CategoryNames =
        ["Devices", "Weapon", "Shields", "Sensors", "Ejection", "Turrets", "Engines", "Reactors",
         "Controller", "Robots", "Ammo", "Equipable", "Activatable", "Goods", "Beam", "Missile",
         "Projectile", "Counter", "Override"];
}
