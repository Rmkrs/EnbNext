using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in retail: what the handler of a positional packet asks before it makes or updates a state. When the answer is true it was
/// reported and the object keeps the state it has.</summary>
public static unsafe class EnbPositionUpdateChecks
{
    private const uint BadCall = 0x00B6E944, File = 0x00B948B4;
    private const uint Hour = 3600000;

    internal static void Report() => EnbRetailReport.ReportAssertionFailure(BadCall, File, 0);

    /// <summary>Whether an update's time lies more than an hour ahead of the client's. A ship's key is moved to the time that is asked in steps
    /// of 100 ms, and in retail one damaged time takes up to 43 million of them in one frame. The compare has no sign, as all of retail's
    /// between these times (00711520, 007100E0). This looks ahead only; for a time long gone there is <see cref="TimeToStepFrom"/>. Before its
    /// first frame the client has no time to compare with and nothing is refused.</summary>
    public static bool RefusesTime(EnbClientBase client, uint updateTime)
    {
        if (client.FrameTime == 0 || updateTime <= client.FrameTime || updateTime - client.FrameTime <= Hour) return false;
        EnbRetailReport.ReportAssertionFailure(BadCall, File, 0);
        return true;
    }

    /// <summary>The time a ship's or a component's update (packets 3E, 46) is taken to be of: its own, but at most an hour before the client's. In retail
    /// the key steps on from any time to now, one step for every 100 ms, on the thread of the frame: about 12 ns a step in even flight and 120 in a turn,
    /// so 10 and 100 ms for an update of a day ago, and up to 2 s for a server that has run for weeks (measured). An hour is at most 36,000 steps. An
    /// object at rest stands in the same place after any number of steps, so for it this gives what retail gives; one that has moved for more than an
    /// hour without an update is not in the sector any more. The states without steps (a simple one, a planet's) keep their time: they are worked out
    /// from it at once.</summary>
    public static uint TimeToStepFrom(EnbClientBase client, uint updateTime)
        => client.FrameTime > Hour && updateTime < client.FrameTime - Hour ? client.FrameTime - Hour : updateTime;

    /// <summary>Whether an update's TimeOffset (+0x68) is more than an hour, either way. The ship is asked for the time less the offset, and it
    /// goes to a new offset at two ms for each ms of difference, so a damaged one makes the key step as a damaged time does.</summary>
    public static bool RefusesTimeOffset(int timeOffset)
    {
        if (timeOffset is >= -(int)Hour and <= (int)Hour) return false;
        EnbRetailReport.ReportAssertionFailure(BadCall, File, 0);
        return true;
    }

    /// <summary>Whether the object of the id may not get a state that asks the other one where it is, because that one asks it already, itself or
    /// through more objects. Some states do ask: a part that is pulled to an object (packet 0x46), an object that hangs on one, a planet
    /// that goes round one. In a ring they ask without end; retail hangs or dies there. Without an id (null) the state asks nobody.
    /// A planet and a component ask nobody for an id of 0; an object that hangs on another asks for the object 0 like for any other, and a damaged 0x04 makes one.
    /// <para>Every update that is blended in is asked before it is made, with null when its state asks nobody (0x08, 0x3E, a part that is not
    /// pulled). For without a ring too the questions can grow without bounds: a new transition keeps the state there was as its old side, and
    /// each side asks its own leader, so k updates in the time of the transition along a chain of d objects are about (k + 1)^d questions
    /// for one place, on the thread of the frame. Up to <see cref="MostQuestions"/>, no more than <see cref="MostDepth"/> of them in one another, nothing is changed. Above it the old side becomes a straight
    /// flight from the place, the orientation and the velocity the object is shown with now, so the new transition starts where it is. Those
    /// that ask this object get dearer with it, without an update of their own. First of all the old sides whose transition is over go, as the
    /// next question to the object lets them go (00712D60): they are never asked again. When it is not enough that this one gives up its old side, those
    /// that ask it and those that it asks do so in the same way, each that costs more than half the limit. Only when the chain itself is too
    /// long the link is refused.</para></summary>
    public static bool RefusesLink(EnbClientBase client, uint objectId, uint? linkedObjectId)
    {
        if (linkedObjectId is not null && Reaches(client, linkedObjectId, objectId, NextWalk()))
        {
            EnbRetailReport.ReportAssertionFailure(BadCall, File, 0);
            return true;
        }
        if (client.FindClientObjectByObjectId(objectId) is not { } obj) return false;
        uint walk = NextWalk();
        var state = obj.PositionState;
        // The kinds whose update goes over from the old state; any other state is replaced.
        bool blends = state != null && state->Vt->Kind(state) is 3 or 4 or 8 or 0xB;
        var old = blends ? QuestionsOf(client, state, walk) : default;
        var link = new Questions(1, false).Above(QuestionsOf(client, linkedObjectId, walk));
        if (MostWith(client, obj, Blended(blends, old, link), OldSides.Stay).AreFew)
        {
            if (linkedObjectId is not null) AddAsker(client, obj, linkedObjectId.Value);
            return false;
        }
        walk = NextWalk();
        LetGo(obj, client.FrameTime);
        old = blends ? QuestionsOf(client, state, walk, OldSides.OverGo) : default;
        link = new Questions(1, false).Above(QuestionsOf(client, linkedObjectId, walk, OldSides.OverGo));
        if (MostWith(client, obj, Blended(blends, old, link), OldSides.OverGo).AreFew)
        {
            if (linkedObjectId is not null) AddAsker(client, obj, linkedObjectId.Value);
            return false;
        }
        var least = Blended(blends, new Questions(1, false), link);
        bool enough = MostWith(client, obj, least, OldSides.Stay).AreFew;
        if (!enough)
        {
            link = new Questions(1, false).Above(QuestionsOf(client, linkedObjectId, NextWalk(), OldSides.LeadersWouldGo));
            least = Blended(blends, new Questions(1, false), link);
            if (linkedObjectId is not null && !MostWith(client, obj, least, OldSides.WouldGo).AreFew)
            {
                EnbRetailReport.ReportAssertionFailure(BadCall, File, 0);
                return true;
            }
        }
        if (old.Count > 1) FlyOn(state, client.FrameTime);
        if (!enough)
        {
            QuestionsOf(client, linkedObjectId, NextWalk(), OldSides.LeadersGo);
            MostWith(client, obj, least, OldSides.Go);
        }
        if (linkedObjectId is not null) AddAsker(client, obj, linkedObjectId.Value);
        return false;
    }

    // The objects that ask another one, for no object knows who asks it. Every link comes by here before it is made; one that asks nobody any
    // more, or is gone, is taken out by the next walk. Only an update of an object that is asked needs one: not that of a ship by itself, nor that of
    // one that hangs on another.
    private static void AddAsker(EnbClientBase client, EnbClientGameObject obj, uint linkedObjectId)
    {
        if (client.FindClientObjectByObjectId(linkedObjectId) is { } linked) linked.IsAsked = true;
        else client.AsksMissing = true;
        if (obj.IsAsker) return;
        obj.IsAsker = true;
        obj.NextAsker = client.FirstAsker;
        client.FirstAsker = obj;
    }

    /// <summary>An object goes out of the registry: it is no asker any more, and those that ask it ask one that is not there, until another comes
    /// under its id.</summary>
    internal static void Forget(EnbClientBase client, EnbClientGameObject obj)
    {
        client.AsksMissing |= obj.IsAsked;
        obj.IsAsked = false;
        if (!obj.IsAsker) return;
        obj.IsAsker = false;
        if (ReferenceEquals(client.FirstAsker, obj)) client.FirstAsker = obj.NextAsker;
        else
        {
            var before = client.FirstAsker!;
            while (!ReferenceEquals(before.NextAsker, obj)) before = before.NextAsker!;
            before.NextAsker = obj.NextAsker;
        }
        obj.NextAsker = null;
    }

    // What a walk does with the old sides: nothing; those that are over go, of every object; the old side of an object above half the limit goes: of one that
    // asks the one that is looked at, or of a leader.
    private enum OldSides { Stay, OverGo, WouldGo, Go, LeadersWouldGo, LeadersGo }

    /// <summary>The most states that may be asked for one place: a formation three deep with an 0x41 every second, whose first ship has four updates a second,
    /// comes to 1122 and stays on retail's path.</summary>
    public const int MostQuestions = 2000;

    /// <summary>The most states that may lie or ask in one another: each is asked from inside the one before it, on the stack of the thread of the frame, which
    /// has 1.5 MB. Measured for one state: a transition takes 368 bytes in optimized code, 1136 in that of a first call and 1280 in a debug build; an object
    /// that hangs on another 480, 624 and 816; a part that is pulled to another 896, 1520 and 1888, when it steps on. So 200 take a quarter of the stack at the
    /// most. A thousand updates that come in one moment lie that deep, and so does a chain of 200 objects; nothing the server sends in play does.</summary>
    public const int MostDepth = 200;

    /// <summary>How many states one question to a state asks, whether the object that is looked at is among them, and whether any other object
    /// is; and how deep they lie in one another.</summary>
    internal readonly record struct Questions(int Count, bool AsksIt, bool AsksAny = false, int Depth = 1)
    {
        /// <summary>Two that are asked one after the other.</summary>
        public static Questions operator +(Questions a, Questions b) => new(Sum(a.Count, b.Count), a.AsksIt || b.AsksIt, a.AsksAny || b.AsksAny, Math.Max(a.Depth, b.Depth));
        /// <summary>One that asks the others while it is asked.</summary>
        public Questions Above(Questions asked) => this + asked with { Depth = asked.Depth + 1 };
        public bool AreFew => Count <= MostQuestions && Depth <= MostDepth;
        public bool AreMoreThanHalf => Count > MostQuestions / 2 || Depth > MostDepth / 2;
    }

    // What the object costs with the update: a transition from the old state when its kind goes over from it, else the new state alone.
    private static Questions Blended(bool blends, Questions old, Questions link)
    {
        if (!blends) return link;
        var sides = old + link;
        return sides with { Depth = sides.Depth + 1 };
    }

    // It can double with every object, so it stops far above the limit.
    private static int Sum(int a, int b) => Math.Min(a + b, 1 << 24);

    // The most a question to the object or to one that asks it would cost, when the object itself costs this much.
    private static Questions MostWith(EnbClientBase client, EnbClientGameObject obj, Questions own, OldSides oldSides)
    {
        uint walk = NextWalk();
        obj.LinkWalk = walk;
        obj.LinkFound = own with { AsksIt = true, AsksAny = true };
        var most = own;
        if (!obj.IsAsked && !client.AsksMissing) return most;
        s_missing = false;
        bool isAsked = false;
        EnbClientGameObject? before = null;
        for (var asker = client.FirstAsker; asker is not null;)
        {
            var next = asker.NextAsker;
            bool there = ReferenceEquals(client.GameObjects.Find(asker.ObjectId)?.NodeObject, asker);
            var questions = there ? QuestionsOf(client, asker, walk, oldSides) : default;
            if (questions.AsksIt) most = most with { Count = Math.Max(most.Count, questions.Count), Depth = Math.Max(most.Depth, questions.Depth) };
            isAsked |= questions.AsksIt && !ReferenceEquals(asker, obj);
            // What would go has not gone yet: the asker stays one, so that the walk that lets its old side go comes by it.
            if (questions.AsksAny || oldSides == OldSides.WouldGo) before = asker;
            else
            {
                if (before is null) client.FirstAsker = next;
                else before.NextAsker = next;
                asker.NextAsker = null;
                asker.IsAsker = false;
            }
            asker = next;
        }
        if (oldSides == OldSides.WouldGo) return most;
        obj.IsAsked = isAsked;
        client.AsksMissing = s_missing;
        return most;
    }

    private static Questions QuestionsOf(EnbClientBase client, uint? asked, uint walk, OldSides oldSides = OldSides.Stay)
    {
        if (asked is not { } id) return default;
        if (client.GameObjects.Find(id)?.NodeObject is not { } obj)
        {
            s_missing = true;
            return default;
        }
        obj.IsAsked = true;
        return QuestionsOf(client, obj, walk, oldSides);
    }

    // A walk came to an object that is not there: when it comes, it is asked, and nobody has told it.
    private static bool s_missing;

    // An object is worked out once in a walk. There is no ring, for every link was asked for when it was made.
    private static Questions QuestionsOf(EnbClientBase client, EnbClientGameObject obj, uint walk, OldSides oldSides = OldSides.Stay)
    {
        if (obj.LinkWalk == walk) return obj.LinkFound;
        obj.LinkWalk = walk;
        obj.LinkFound = default;
        if (oldSides == OldSides.OverGo) LetGo(obj, client.FrameTime);
        var questions = QuestionsOf(client, obj.PositionState, walk, oldSides);
        if (oldSides > OldSides.OverGo && (questions.AsksIt || oldSides >= OldSides.LeadersWouldGo) && questions.AreMoreThanHalf
            && EndOf(obj.PositionState) is var end && end != null)
        {
            if (oldSides is OldSides.WouldGo or OldSides.LeadersWouldGo) questions = Blended(true, new Questions(1, false), QuestionsOf(client, end, walk, oldSides));
            else
            {
                GiveUpOldSide(obj.PositionState, client.FrameTime);
                questions = QuestionsOf(client, obj.PositionState, walk, oldSides);
            }
        }
        obj.LinkFound = questions;
        return questions;
    }

    private static Questions QuestionsOf(EnbClientBase client, EnbPositionState* state, uint walk, OldSides oldSides = OldSides.Stay)
    {
        if (state == null) return default;
        if (state->Vt->KeepsPrevious(state)) return new Questions(1, false).Above(QuestionsOf(client, state->Vt->GetPrevious(state), walk, oldSides));
        return state->Vt->Kind(state) is 3 or 4 or 5 or 8 or 0xB ? QuestionsOf(client, ((EnbOwnedPositionState*)state)->State, walk, oldSides) : new(1, false);
    }

    // A transition is the sum of its sides, also one that asks them only once.
    private static Questions QuestionsOf(EnbClientBase client, EnbSpatialState* node, uint walk, OldSides oldSides = OldSides.Stay)
    {
        if (node == null) return default;
        if (node->Vt == EnbSpatialTransition.Table || node->Vt == EnbFixedSpatialTransition.Table)
            return Blended(true, QuestionsOf(client, ((EnbSpatialTransition*)node)->Start, walk, oldSides), QuestionsOf(client, ((EnbSpatialTransition*)node)->End, walk, oldSides));
        if (node->Vt == EnbCubicSpatialTransition.Table)
            return Blended(true, QuestionsOf(client, ((EnbCubicSpatialTransition*)node)->Start, walk, oldSides), QuestionsOf(client, ((EnbCubicSpatialTransition*)node)->End, walk, oldSides));
        uint? leader = LeaderOf(node);
        return new Questions(1, false, leader is not null).Above(QuestionsOf(client, leader, walk, oldSides));
    }

    // The object a state asks where it is: the one place that says so. 0 is none for the first two alone, as each of them tests it (00713670, 007140E0; 00714410 has no test).
    private static uint? LeaderOf(EnbSpatialState* node)
    {
        if (node->Vt == EnbKeyframedSpatialState.ComponentTable) return NoneFor0(((EnbComponentKey*)((EnbKeyframedSpatialState*)node)->Current)->PulledToObjectId);
        if (node->Vt == EnbPlanetSpatialState.Table) return NoneFor0(((EnbPlanetSpatialState*)node)->OrbitedObjectId);
        return node->Vt == EnbParentRelativeSpatialState.Table ? ((EnbParentRelativeSpatialState*)node)->ParentObjectId : null;
    }

    /// <summary>For the updates of a planet and of a component, whose 0 is no object.</summary>
    public static uint? NoneFor0(uint id) => id == 0 ? null : id;

    // The time the picture of this frame asks for (007156F0, 00716CA0): less the ship's offset.
    private static uint ShownTime(EnbPositionState* state, uint time)
    {
        var ship = (EnbShipPositionState*)state;
        return state->Vt->Kind(state) is 4 or 8 ? time - (uint)ship->Vt->GetTimeOffset(ship, time) : time;
    }

    // What the object's own question of this frame does first.
    private static void LetGo(EnbClientGameObject obj, uint time)
    {
        var state = obj.PositionState;
        if (state != null && state->Vt->Kind(state) is 3 or 4 or 5 or 8 or 0xB && ((EnbOwnedPositionState*)state)->State != null)
            EnbOwnedPositionState.Resolve((EnbOwnedPositionState*)state, ShownTime(state, time));
    }

    private static EnbSpatialState* FlightFrom(EnbSpatialState* node, uint shown)
    {
        var data = new EnbSimplePositionalData { Time = shown };
        node->Vt->Sample(node, shown, &data.Position, &data.Orientation, &data.Velocity, null, null, false);
        return EnbSimpleSpatialState.New(&data);
    }

    // The whole state goes, for a new transition comes behind it.
    private static void FlyOn(EnbPositionState* state, uint time)
    {
        uint shown = ShownTime(state, time);
        var owned = (EnbOwnedPositionState*)state;
        var node = EnbOwnedPositionState.Resolve(owned, shown);
        owned->State = FlightFrom(node, shown);
        EnbSpatialState.Delete(node);
        // The player's newest movement was inside; without one the ship is steered as one that hangs on another.
        if (state->Vt->Kind(state) == 4) ((EnbLocalPlayerPositionState*)state)->Newest = null;
    }

    // The end of the transition an object is in, or null.
    private static EnbSpatialState* EndOf(EnbPositionState* state)
    {
        if (state == null || state->Vt->Kind(state) is not (3 or 4 or 8 or 0xB)) return null;
        var node = ((EnbOwnedPositionState*)state)->State;
        if (node == null) return null;
        if (node->Vt == EnbCubicSpatialTransition.Table) return ((EnbCubicSpatialTransition*)node)->End;
        return node->Vt == EnbSpatialTransition.Table || node->Vt == EnbFixedSpatialTransition.Table ? ((EnbSpatialTransition*)node)->End : null;
    }

    // From where it is shown now to the same end, there at the same time. The player's newest movement is that end or none.
    private static void GiveUpOldSide(EnbPositionState* state, uint time)
    {
        uint shown = ShownTime(state, time);
        var node = EnbOwnedPositionState.Resolve((EnbOwnedPositionState*)state, shown);
        var end = EndOf(state);
        if (end == null) return;
        var start = FlightFrom(node, shown);
        uint endTime;
        if (node->Vt == EnbCubicSpatialTransition.Table)
        {
            endTime = ((EnbCubicSpatialTransition*)node)->EndTime;
            ((EnbCubicSpatialTransition*)node)->End = null;
        }
        else
        {
            endTime = ((EnbSpatialTransition*)node)->EndTime;
            ((EnbSpatialTransition*)node)->End = null;
        }
        ((EnbOwnedPositionState*)state)->State = EnbSpatialTransition.New(start, end, shown, endTime);
        EnbSpatialState.Delete(node);
    }

    /// <summary>The most objects that may hang on each other in one chain: the walks over what an object carries go as deep.</summary>
    public const int MostMounts = 64;

    /// <summary>Whether an object may not be mounted on another (packet 4A, <see cref="EnbClientGameObject.MoveOnto"/>): because it is that object or carries it,
    /// itself or through more objects, or because the chain would be longer than <see cref="MostMounts"/>. Retail's 00725610 has no check; in a
    /// ring the removal of either object (00725120) and the radius of mounted objects (00725C60) go round until the stack is full, and the
    /// process dies; in a long chain they go as deep.</summary>
    public static bool RefusesMount(EnbClientGameObject mount, EnbClientGameObject mounted)
    {
        // Every object has one carrier at most, so the way up is one line.
        int above = 0;
        for (EnbClientGameObject? at = mount; at is not null && !ReferenceEquals(at, mounted) && above < MostMounts; at = at.Carrier, above++)
            if (at.Carrier is null && Fits(mounted, MostMounts - above - 1)) return false;
        EnbRetailReport.ReportAssertionFailure(BadCall, File, 0);
        return true;
    }

    // Whether the object and what hangs on it are at most so many deep.
    private static bool Fits(EnbClientGameObject obj, int room)
    {
        if (room <= 0) return false;
        for (int i = 0; i < obj.Mounts.Count; i++)
            if (obj.Mounts[i].Mounted is { } next && !Fits(next, room - 1)) return false;
        return true;
    }

    // Every walk has its own number, so that the objects need no clearing after it.
    private static uint s_walks;
    internal static uint NextWalk() => Interlocked.Increment(ref s_walks);

    // Every link there is was asked for when it was made, so there is no ring yet and this ends. An object is looked at once in a walk: both
    // sides of a transition can hang on the same one.
    private static bool Reaches(EnbClientBase client, uint? link, uint objectId, uint walk)
    {
        if (link is not { } from) return false;
        if (from == objectId) return true;
        if (client.GameObjects.Find(from)?.NodeObject is not { } obj || obj.LinkWalk == walk) return false;
        obj.LinkWalk = walk;
        return Reaches(client, obj.PositionState, objectId, walk);
    }

    private static bool Reaches(EnbClientBase client, EnbPositionState* state, uint objectId, uint walk)
    {
        if (state == null) return false;
        if (state->Vt->KeepsPrevious(state) && Reaches(client, state->Vt->GetPrevious(state), objectId, walk)) return true;
        return state->Vt->Kind(state) is 3 or 4 or 5 or 8 or 0xB && Reaches(client, ((EnbOwnedPositionState*)state)->State, objectId, walk);
    }

    private static bool Reaches(EnbClientBase client, EnbSpatialState* node, uint objectId, uint walk)
    {
        if (node == null) return false;
        if (node->Vt == EnbSpatialTransition.Table || node->Vt == EnbFixedSpatialTransition.Table)
            return Reaches(client, ((EnbSpatialTransition*)node)->Start, objectId, walk) || Reaches(client, ((EnbSpatialTransition*)node)->End, objectId, walk);
        if (node->Vt == EnbCubicSpatialTransition.Table)
            return Reaches(client, ((EnbCubicSpatialTransition*)node)->Start, objectId, walk) || Reaches(client, ((EnbCubicSpatialTransition*)node)->End, objectId, walk);
        return Reaches(client, LeaderOf(node), objectId, walk);
    }
}
