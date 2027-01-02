using EnbNext.Net7.Retail;
using EnbNext.Presentation;

namespace EnbNext.Engine;

/// <summary>Not in the original client: what the player changed of the labels, icons and wrecks in space (<see cref="EnbSClient.OwnLabels"/>). As it is made nothing is other than in retail.</summary>
public sealed class EnbNextLabels
{
    /// <summary>"Always show labels": what is in the picture keeps its name, with the level before it, its guild and how far it is.</summary>
    public bool AlwaysShown { get; set; }

    /// <summary>For which kinds (<see cref="EnbObjectLabels"/>).</summary>
    public int Kinds { get; set; } = EnbObjectLabels.All;

    /// <summary>The Modern UI is there: what follows is for it alone, and the label of who attacks the player has the colour he has anyway, and breathes.</summary>
    public bool IsModern { get; internal set; }

    /// <summary>The strip at the edge of the screen is off, and what would lie on it is not shown.</summary>
    public bool HidesStrip { get; set; }

    /// <summary>The kinds whose icon goes while their label is there.</summary>
    public int HiddenIcons { get; set; }

    /// <summary>"Hide corpses in space".</summary>
    public bool HidesCorpses { get; set; }

    /// <summary>"Hide harvestables you cannot mine".</summary>
    public bool HidesHarvestables { get; set; }

    /// <summary>The player can mine, or one of his own in the group can; so too while nobody knows it.</summary>
    public bool CanMine { get; internal set; } = true;

    /// <summary>"Attacker names": the name of who hits the player, under the first number of his damage.</summary>
    public bool AttackerNames { get; set; }

    // Who hit the player, and when the last of his numbers goes.
    private readonly List<(uint From, uint Until)> _hits = [];

    /// <summary>Somebody hit the player, and none of his numbers is there any more.</summary>
    internal bool IsFirstHitOf(uint from, uint now, uint lasts)
    {
        bool first = true;
        for (int i = _hits.Count - 1; i >= 0; i--)
        {
            bool gone = unchecked((int)(_hits[i].Until - now)) <= 0;
            if (!gone && _hits[i].From != from) continue;
            first &= gone;
            _hits.RemoveAt(i);
        }

        _hits.Add((from, now + lasts));
        return first;
    }

    internal bool IsStripHidden => IsModern && HidesStrip;

    /// <summary>It is not seen in space.</summary>
    internal bool Hides(EnbClientGameObject obj) => IsModern && HidesCorpses && obj.ObjectType == EnbOwnContact.Corpse || HidesEverywhere(obj);

    /// <summary>Nor is it in the list "Local", and no target key comes to it: the player can do nothing with it. A wreck that is not seen can be looted from the list.</summary>
    internal bool HidesEverywhere(EnbClientGameObject obj) => IsModern && HidesHarvestables && !CanMine && obj.IsHarvestable();

    /// <summary>It has its label all the time. The player's own ship never does.</summary>
    internal bool Labels(EnbClientGameObject obj, bool inPicture)
        => AlwaysShown && inPicture && obj != (obj.Client as EnbClientBase)?.GetPlayerObject() && EnbObjectLabels.Shows(Kinds, KindOf(obj));

    /// <summary>Of one that <see cref="Labels"/> has.</summary>
    internal bool HidesIcon(EnbClientGameObject obj) => IsModern && HiddenIcons != 0 && EnbObjectLabels.Shows(HiddenIcons, KindOf(obj));

    internal bool Breathes(EnbClientGameObject obj) => IsModern && obj.Relationship.IsAttacking != 0;

    internal static unsafe int KindOf(EnbClientGameObject obj)
        => EnbObjectLabels.Classify(obj.ObjectType, (uint)obj.Relationship.Reaction, obj.Relationship.IsAttacking != 0, EnbNavigationData.FindOrCreate(obj.Address, false) != null);

    /// <summary>Where a breath of 1.8 seconds is: 0 at rest, 1 at its fullest.</summary>
    internal static float BreathAt(uint time) => .5f - .5f * MathF.Cos(MathF.Tau * (time % 1800) / 1800f);
}

public unsafe partial class EnbSClient
{
    /// <summary>Null: all as in retail.</summary>
    public EnbNextLabels? OwnLabels { get; set; }
}

public unsafe partial class EnbClientGameObject
{
    internal bool IsHiddenByNext { get; private set; }

    /// <summary>Each frame while it is hidden, for it can get another model.</summary>
    internal void HideByNext(bool on)
    {
        IsHiddenByNext = on;
        if (RenderObject is { } model && model.IsHidden() != on) model.SetHidden(on);
    }
}
