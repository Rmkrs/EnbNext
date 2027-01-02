using System.Buffers.Text;
using EnbNext.Net7.Retail;

namespace EnbNext.Engine;

/// <summary>When a level that goes up and down has fallen to a limit: once for each fall, and again only when it was clearly above it in between.</summary>
internal struct EnbFallingLevel
{
    /// <summary>So many points above the limit it has to be before another fall counts; at a full one in any case.</summary>
    public const int Rise = 10;

    private bool _known, _ready;

    /// <summary>The level now, in percent. True: it has just fallen to the limit. The first level that is seen is no fall.</summary>
    public bool FallsTo(int limit, int level)
    {
        if (level > limit)
        {
            if (!_known || level >= Math.Min(100, limit + Rise)) _ready = true;
            _known = true;
            return false;
        }

        bool fell = _ready;
        (_known, _ready) = (true, false);
        return fell;
    }
}

/// <summary>Not in the original client: the player's group reads in its chat when his reactor has fallen to the level he has chosen. Only in a fight, for a warp drains it too, only in a group, and never more than one line within <see cref="Pause"/>.</summary>
internal sealed unsafe class EnbNextReactor(EnbSClient client, EnbNextCombat combat)
{
    /// <summary>The time between two lines, and how long a fight goes on behind its last hit (milliseconds).</summary>
    internal const long Pause = 30_000, Fight = 10_000;

    private const int GroupChat = 1;

    private EnbFallingLevel _level;
    private long _told = long.MinValue;
    private int _limit;

    /// <summary>Once a frame.</summary>
    public void Step(Presentation.EnbMultiboxOptions options)
    {
        if (!options.ReactorMessage || options.ReactorMessageLevel != _limit) (_level, _limit) = (default, options.ReactorMessage ? options.ReactorMessageLevel : 0);
        if (_limit == 0 || client.IsLoading || client.GetShipObject() is not { } ship || ship.AuxDataTree == null) return;
        if (client.IsPlayerIncapacitated())
        {
            // Its reactor is told as 0 then, and low when it is towed or repaired: no fall of a fight.
            _level = default;
            return;
        }

        if (!EnbShipHealthGauges.TryGetFraction(ship.AuxDataTree, EnbAuxDataNames.EnergyPercent, client.FrameTime, out float part) || !float.IsFinite(part)) return;
        int level = (int)MathF.Round(Math.Clamp(part, 0f, 1f) * 100f);
        if (!_level.FallsTo(_limit, level)) return;
        long now = combat.Clock();
        if (_told != long.MinValue && now - _told < Pause || !client.IsInGroup() || !combat.IsFighting(Fight)) return;
        _told = now;
        Say(level);
    }

    private void Say(int level)
    {
        Span<byte> line = stackalloc byte[32];
        "My reactor is at "u8.CopyTo(line);
        int length = "My reactor is at "u8.Length;
        Utf8Formatter.TryFormat(level, line[length..], out int digits);
        "%.\0"u8.CopyTo(line[(length + digits)..]);
        fixed (byte* text = line) ((IEnbInterfaceClient)client).SendLine(text, GroupChat, null);
    }
}
