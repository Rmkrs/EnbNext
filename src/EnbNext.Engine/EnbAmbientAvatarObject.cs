using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Something that somebody of a station does by himself (0x2C bytes): a movement of the body, and for some a thing that hangs on it while he does.</summary>
public struct EnbAmbientAction
{
    /// <summary>+0: the number of the movement.</summary>
    public int Number;
    /// <summary>+4, +8: the draws at which it is this one, both included.</summary>
    public int From, To;
    /// <summary>+0xC, +0x1C: the model of the thing and its animation; without one of them there is no thing.</summary>
    public EnbHeapString Model, Animation;
}

/// <summary>Somebody of a station who walks about by himself (0x3E4 bytes, table 00B04808 over 00B044D0: its own are the destructor and the frame; avatar.cpp 0078A910..0078BEA0). starbase_ambient.ini says what he
/// does (00642740). When he has been idle for his time he goes to another of his places or does one of his actions. A managed object as every person is; his lists are blocks of the retail heap.</summary>
public sealed unsafe class EnbAmbientAvatarObject : EnbClientAvatarObject
{
    /// <summary>The kind (+0x384) that acts by itself.</summary>
    public const int ActsByItself = 3;
    private const uint AmbientFile = 0x00B9CE74;       // avatar.cpp

    private EnbHeapVector<EnbAmbientAction> _actions;       // +0x388
    private EnbHeapVector<EnbMatrix3D> _before;             // +0x398: where he goes before each place
    private EnbHeapVector<EnbMatrix3D> _places;             // +0x3A8
    private bool _hasBefore;            // +0x3BA
    private int _highest;               // +0x3C0: the highest draw of an action
    private int _least = 5, _most = 15; // +0x3C4, +0x3C8: seconds
    private int _walks = 33, _acts = 67;        // +0x3CC, +0x3D0: how often the one and the other
    private float _time;                // +0x3D4
    private float _waits = 1f;          // +0x3D8
    private EnbRenderObjClass? _thing;  // +0x3DC
    private EnbHAnimClass? _thingMoves; // +0x3E0

    /// <summary>+0x384</summary>
    public readonly int Kind;
    /// <summary>+0x3B8: he does nothing by himself for now.</summary>
    public bool IsHeld { get; internal set; }
    /// <summary>+0x3B9 (00642740): from one place to another he comes by those between.</summary>
    public bool IsSequential { get; set; }
    /// <summary>+0x3BC: the number of his place.</summary>
    public int Place { get; private set; }

    /// <summary>0078A910(kind, data, map) (RET 0xC).</summary>
    public EnbAmbientAvatarObject(int kind, EnbClientAvatarData data, EnbEnvironmentMap? map) : base(data, 1, 0, map)
    {
        Kind = kind;
        _actions.Construct();
        _before.Construct();
        _places.Construct();
    }

    internal ReadOnlySpan<EnbAmbientAction> Actions => _actions.Entries;
    internal EnbRenderObjClass? Thing => _thing;
    /// <summary>+0x3BB: he has done nothing yet.</summary>
    internal bool IsFirst { get; private set; } = true;
    internal (float Time, float Waits) Clock => (_time, _waits);

    /// <summary>vt+4 0078AA50 -> 0078AA80.</summary>
    protected override void Destruct()
    {
        DropThing();
        _actions.Clear(&DestructAction);
        _places.Clear();
        _places.Destruct();
        _before.Destruct();
        _actions.Destruct(&DestructAction);
        base.Destruct();
    }

    /// <summary>0078AD20(number, from, to, model, animation) (RET 0x14).</summary>
    public void AddAction(int number, int from, int to, byte* model, byte* animation)
    {
        var action = new EnbAmbientAction { Number = number, From = from, To = to };
        action.Model.Construct();
        action.Animation.Construct();
        if (model != null) action.Model.Assign(model);
        if (animation != null) action.Animation.Assign(animation);
        _actions.Append(&action, &CopyAction, &DestructAction);
        if (_highest < to) _highest = to;
        DestructAction(&action);
    }

    private static void CopyAction(EnbAmbientAction* to, EnbAmbientAction* from)
    {
        (to->Number, to->From, to->To) = (from->Number, from->From, from->To);
        to->Model.ConstructCopy(in from->Model);
        to->Animation.ConstructCopy(in from->Animation);
    }

    // 0078AF80
    private static void DestructAction(EnbAmbientAction* action)
    {
        action->Animation.Destruct();
        action->Model.Destruct();
    }

    /// <summary>0078B010(place) (RET 4): where he goes before the next place that is added.</summary>
    public void AddPlaceBefore(in EnbMatrix3D place)
    {
        _before.Append(place);
        _hasBefore = true;
    }

    /// <summary>0078B290(place) (RET 4)</summary>
    public void AddPlace(in EnbMatrix3D place) => _places.Append(place);

    /// <summary>0078B530(least, most, walks, acts) (RET 0x10): the seconds between two things, and how often he goes and how often he acts.</summary>
    public void SetHabits(int least, int most, int walks, int acts) => (_least, _most, _walks, _acts) = (least, most, walks, acts);

    /// <summary>0078B570(goes on) (RET 4): he does things by himself, or not; what he holds is gone either way.</summary>
    public void SetGoesOn(bool on)
    {
        IsHeld = !on;
        DropThing();
    }

    /// <summary>0078B610: his time begins anew.</summary>
    public void BeginToWait() => (_time, _waits) = (0f, EnbGameRandom.Bdbb84.Pick(_least, _most));

    /// <summary>vt+0x1C4 0078ACE0</summary>
    public override void AnimateFrame()
    {
        if (F204 == 0) return;
        if (Kind == ActsByItself) ActByHimself();
        base.AnimateFrame();
    }

    /// <summary>0078B660 (raw): when he has been idle for his time he goes or acts.</summary>
    internal void ActByHimself()
    {
        if (F220 == 0 || IsHeld) return;
        DropThing();
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        _time = EnbX87.MulU32(dx8.TextureClock - dx8.PreviousTextureClock, 0.001f) + _time;
        if (!(_time > _waits)) return;
        int draw = EnbGameRandom.Bdbb84.Pick(0, _acts + _walks);
        if (draw > _walks && (!IsFirst || _walks <= 0)) Act();
        else if (_hasBefore) WalkByWay();
        else WalkStraight();
        _time = 0f;
        IsFirst = false;
        _waits = EnbGameRandom.Bdbb84.Pick(_least, _most);
    }

    // Any place; the first time the second one, or the last when there are fewer.
    private int NextPlace()
    {
        int last = _places.Count - 1, next = EnbGameRandom.Bdbb84.Pick(0, last);
        return !IsFirst ? next : last > 1 ? 1 : last;
    }

    // 0078BA20 (raw)
    private void WalkStraight()
    {
        int next = NextPlace(), at = Place;
        if (at == next) return;
        if (!IsSequential) AddToWay(in _places[next], true);
        else if (next > at)
            for (at++; at <= next; at++) AddToWay(in _places[at], false);
        else
            for (at--; at >= next; at--) AddToWay(in _places[at], false);
        Place = next;
    }

    // 0078B810: with a point before each place. When there are more of them than places he goes straight, and then, as in retail, once more this way. Not as in retail: with fewer it reads behind their list, and has no report of it; here that is
    // reported, without a text and without a line, and he stands still.
    private void WalkByWay()
    {
        if (_before.Count < _places.Count)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00BDA908, AmbientFile, 0);
            return;
        }

        if (_before.Count != _places.Count) WalkStraight();
        int next = NextPlace(), at = Place;
        if (at == next) return;
        if (!IsSequential)
        {
            AddToWay(in _before[next], true);
            AddToWay(in _places[next], true);
        }
        else
        {
            int step = next > at ? 1 : -1;
            do
            {
                at += step;
                AddToWay(in _before[at], false);
            }
            while (at != next);
            AddToWay(in _places[next], false);
        }

        Place = next;
    }

    // 0078BB60 (raw): the action whose draws it is, none when it is nobody's.
    private void Act()
    {
        int draw = EnbGameRandom.Bdbb84.Pick(0, _highest), i = 0, count = _actions.Count;
        while (i < count && (draw < _actions[i].From || draw > _actions[i].To)) i++;
        if (i >= count) return;
        ref readonly var action = ref _actions[i];
        LoadSkeletonAnimation(action.Number);
        if (action.Model.Length != 0 && action.Animation.Length != 0)
        {
            Span<char> model = stackalloc char[(int)action.Model.Length], animation = stackalloc char[(int)action.Animation.Length];
            Encoding.Latin1.GetChars(action.Model.Span, model);
            Encoding.Latin1.GetChars(action.Animation.Span, animation);
            var thing = EnbW3DAssetManager.Instance!.CreateRenderObj(model);
            _thing?.ReleaseRef();
            _thing = thing;
            F2BC!.AddSubObject(thing!);
            var moves = EnbW3DAssetManager.Instance.GetHAnim(animation);
            _thingMoves?.ReleaseRef();
            _thingMoves = moves;
            thing!.SetAnimation(moves, 0f, 2);
        }

        BeginFace();
        F208 = 1;
        F220 = 0;
    }

    // 0078BEA0, inlined in five places
    private void DropThing()
    {
        if (_thing is not null)
        {
            _thing.SetAnimation();
            _thing.RemoveFromScene();
            _thing.ReleaseRef();
            _thing = null;
        }

        _thingMoves?.ReleaseRef();
        _thingMoves = null;
    }
}
