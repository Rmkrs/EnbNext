namespace EnbNext.Rendering;

/// <summary>
/// Exact current-retail pseudo-random stream used by Mode10 texture mappers.
/// client.exe seeds the mapper-owned 624-word generator at 00932140 with
/// 0x1105 and consumes it through 009D0410/009D0580. The generator is the
/// original 32-bit MT19937 recurrence/tempering with the retail 69069 seed
/// expansion and a 2^-32 floating conversion.
/// </summary>
public sealed class EnbW3dRetailMapperRandomSource
{

    public const uint CurrentRetailSeed = 0x00001105u;
    public const uint ZeroSeedFallback = 0x00001117u;

    private const int StateCount = 624;
    private const int PeriodOffset = 397;
    private const uint MatrixA = 0x9908B0DFu;

    private readonly object _gate = new();
    private readonly uint[] _state = new uint[StateCount];
    private int _index;

    public EnbW3dRetailMapperRandomSource(uint seed = CurrentRetailSeed)
        => Reseed(seed);

    public void Reseed(uint seed)
    {
        lock (_gate)
        {
            uint value = seed == 0u ? ZeroSeedFallback : seed;
            _state[0] = value;
            for (int i = 1; i < StateCount; i++)
            {
                value = unchecked(value * 69069u);
                _state[i] = value;
            }
            _index = StateCount;
        }
    }

    public uint NextUInt32()
    {
        lock (_gate)
            return NextUInt32Core();
    }

    private uint NextUInt32Core()
    {
        if (_index >= StateCount)
            Twist();

        uint value = _state[_index++];
        value ^= value >> 11;
        value ^= (value << 7) & 0x9D2C5680u;
        value ^= (value << 15) & 0xEFC60000u;
        value ^= value >> 18;
        return value;
    }

    private void Twist()
    {
        for (int i = 0; i < StateCount - PeriodOffset; i++)
        {
            uint combined = (_state[i] & 0x80000000u) | (_state[i + 1] & 0x7FFFFFFFu);
            _state[i] = _state[i + PeriodOffset] ^ (combined >> 1) ^ ((combined & 1u) == 0u ? 0u : MatrixA);
        }

        for (int i = StateCount - PeriodOffset; i < StateCount - 1; i++)
        {
            uint combined = (_state[i] & 0x80000000u) | (_state[i + 1] & 0x7FFFFFFFu);
            _state[i] = _state[i + (PeriodOffset - StateCount)] ^ (combined >> 1) ^ ((combined & 1u) == 0u ? 0u : MatrixA);
        }

        uint finalCombined = (_state[StateCount - 1] & 0x80000000u) | (_state[0] & 0x7FFFFFFFu);
        _state[StateCount - 1] = _state[PeriodOffset - 1] ^ (finalCombined >> 1) ^ ((finalCombined & 1u) == 0u ? 0u : MatrixA);
        _index = 0;
    }
}
