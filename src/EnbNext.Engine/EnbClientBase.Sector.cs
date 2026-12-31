namespace EnbNext.Engine;

// What packet 0x42 (00737F00) says of the sector beside its size, with the values of ClientBaseCtor 00726100.
public unsafe partial class EnbClientBase
{
    /// <summary>+0x10EC, +0x10F0: the fog of the world.</summary>
    public float FogStart, FogEnd;
    /// <summary>+0x10F4: goes to 00513CD0 with every frame.</summary>
    public uint Value10F4;
    /// <summary>+0x10F8: the scene of the ships has the light of the orbits.</summary>
    public bool UsesOrbitalAmbient;
    /// <summary>+0x10F9, +0x10FC, +0x1100: the fog of that scene.</summary>
    public bool HasSceneFog;
    public float SceneFogStart = 10000f, SceneFogEnd = 10000f;
    /// <summary>+0x10FA: the order in which the parts of the picture are drawn.</summary>
    public bool Flag10FA;

    /// <summary>+0x1104, +0x1108, +0x110C, +0x1110, +0x1114: how far a ship tilts, whether it levels by itself, how fast it speeds up, and how a glide and a turn end. Nobody reads them, in retail neither: only 0072627A and
    /// the packet (00737FC8) name them.</summary>
    public float MaxTilt1104 = BitConverter.Int32BitsToSingle(0x3F9C61AA);
    public bool AutoLevel1108 = true;
    public float ImpulseRate110C, DecayVelocity1110 = 1f, DecaySpin1114 = 1f;

    /// <summary>+0x10: the client tells more: what a time packet brought is a line of the chat. False from 00726100; who sets it is not traced.</summary>
    public bool Talks10;

    /// <summary>+0x1134: the object of who one trades with; only the packet of the trade 00739DE0 writes it.</summary>
    public uint TradePartnerObjectId;
}
