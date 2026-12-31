using System.Globalization;
using System.Numerics;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What one of the two lines under the target's picture tells (+0x44 of a line; the labels are 00B82040, the cases 005BD87C, raw). 7, 8, 9 and 14 have a label but no value, so a click
/// goes past them.</summary>
public enum EnbTargetReadout
{
    None = 0, Name = 1, TurnTo = 2, Distance = 3, ArrivalTime = 4, Direction = 5, SameDirection = 6, Shield = 10, MaxShield = 11, ShieldPercent = 12, Velocity = 13
}

/// <summary>The scanner's display of the player's target (0x188 bytes, vtable 00AF3758 on the base's 00AF3544; ui_mfd.cpp 005BB720..005BECF0): the picture of the target or what can be mined
/// from it (<see cref="EnbTargetMonitor"/>, one after the other by a click), the gauges of its energy, shield and hull, and two lines of text, each of which goes to the next kind by a click and
/// to the one before by the right button. The scanner (<see cref="EnbScannerWindow"/>) stands on it; retail makes no other. The base's other child, the display of the player's own ship
/// (005BE4F0), is made by nobody, so the two are one class here. Type: +0x188.</summary>
public unsafe class EnbTargetDisplay : EnbInterfaceWindow
{
    /// <summary>00B82160: ui_mfd.cpp.</summary>
    private const uint File = 0x00B82160;
    private const int LastField = 14;
    private const double Degrees = 57.29577791868204; // 00AF3630

    private sealed class Listener(EnbTargetDisplay owner) : EnbObjectUpdateListener
    {
        // vt+4 005BBB00: vt+0x88 with no object.
        protected override void ObjectRemoved(EnbClientGameObject obj) => owner.SetTarget(null);
    }

    /// <summary>One of the two lines (0x48 bytes).</summary>
    public sealed class Line
    {
        /// <summary>+0..+0x3F: what it shows now, the bits of a number or a text.</summary>
        internal readonly byte[] Shown00 = new byte[0x40];
        /// <summary>+0x40.</summary>
        public EnbInterfaceTextElementRenderObj? Text40 { get; internal set; }
        /// <summary>+0x44.</summary>
        public EnbTargetReadout Field44 { get; internal set; }

        internal int Bits
        {
            get => BitConverter.ToInt32(Shown00, 0);
            set => BitConverter.TryWriteBytes(Shown00, value);
        }
    }

    // 0x10 bytes on the stack in retail: the player, the target, the value and what it is. The text is the caller's.
    private struct Value
    {
        public const int IsText = 1, IsInt = 4, IsFloat = 8, IsDistance = 0x10, IsTime = 0x20, IsTurn = 0x40;
        public int Kind;
        public int Int;
        public float Float;
        public EnbHeapString Text;
    }

    /// <summary>+0x84, +0x8C.</summary>
    private readonly Listener _listener84;
    /// <summary>+0x88: the target, not counted.</summary>
    public EnbClientGameObject? Target88 { get; private set; }
    /// <summary>+0xA0: the scanner's model, counted.</summary>
    public EnbRenderObjClass? ModelA0 { get; private set; }
    /// <summary>+0xA4.</summary>
    internal EnbRenderLayer LayerA4 = new();
    /// <summary>+0xC8.</summary>
    public EnbShipHealthGauges? GaugesC8 { get; private set; }
    /// <summary>+0xCC: the pictures; the first one is none.</summary>
    private readonly EnbStdVector<EnbTargetMonitor> _monitorsCC = new();
    /// <summary>+0xDC: the picture has to be put into the scene again at the next step. Nothing found in client.exe sets it: the constructor and the step (005BC977) alone write it.</summary>
    public bool ShowAgainDC;
    /// <summary>+0xE0: which picture.</summary>
    public int PageE0 { get; private set; }
    /// <summary>+0xE8, +0x130.</summary>
    private readonly Line[] _linesE8 = [new Line(), new Line()];
    /// <summary>+0x17C..+0x184: on the picture, on the first line, on the second.</summary>
    public EnbUiButtonGadget? Picture17C { get; private set; }
    public EnbUiButtonGadget? First180 { get; private set; }
    public EnbUiButtonGadget? Second184 { get; private set; }

    public ReadOnlySpan<Line> Lines => _linesE8;
    public ReadOnlySpan<EnbTargetMonitor> Monitors => _monitorsCC.AsSpan();

    /// <summary>005BE980(view, model, layer) (RET 0xC) with 005BB720(view, model, layer, 1) (RET 0x10; the look of its ini files is loaded: "fc_mfd.ini", and 005BF730 "fa_harvesting.ini").</summary>
    public EnbTargetDisplay(EnbUiView view, EnbRenderObjClass? model, in EnbRenderLayer layer) : this(view, model, in layer, 0x188) { }

    /// <summary>The same, for a derived class of retail's size <paramref name="size"/>.</summary>
    protected EnbTargetDisplay(EnbUiView view, EnbRenderObjClass? model, in EnbRenderLayer layer, uint size) : base(view, layer.Scene1C, size)
    {
        _listener84 = new Listener(this);
        LayerA4.Assign(in layer);
        if (model is not null)
        {
            ModelA0 = model;
            model.AddRef();
        }
        EnbInterfaceLayoutMap.Instance!.Load(EnbGameFiles.Factory, "fc_mfd.ini\0"u8);
        _monitorsCC.PushBack(new EnbTargetMonitor());
        EnbInterfaceLayoutMap.Instance.Load(EnbGameFiles.Factory, "fa_harvesting.ini\0"u8);
    }

    /// <summary>005BBF20(model) (RET 4): the model, for one that was made without; a second one is asserted (line 0xB8).</summary>
    protected void SetModel(EnbRenderObjClass? model)
    {
        if (ModelA0 is not null) EnbRetailReport.ReportAssertionFailure(0x00B72E5C, File, 0xB8);
        if (model is null) return;
        ModelA0 = model;
        model.AddRef();
    }

    /// <summary>vt+0 005BE9D0 -&gt; 005BC2E0: the pictures, the gauges, the lines, the model, the ini files, the layer, the base's.</summary>
    protected override void Destruct()
    {
        foreach (var monitor in _monitorsCC.AsSpan()) monitor.Destroy();
        GaugesC8?.Destroy();
        GaugesC8 = null;
        foreach (var line in _linesE8)
        {
            line.Text40?.ReleaseRef();
            line.Text40 = null;
        }
        ModelA0?.ReleaseRef();
        ModelA0 = null;
        EnbInterfaceLayoutMap.Instance!.Release(EnbGameFiles.Factory, "fc_mfd.ini\0"u8);
        EnbInterfaceLayoutMap.Instance.Release(EnbGameFiles.Factory, "fa_harvesting.ini\0"u8);
        _monitorsCC.Tidy();
        LayerA4.Release();
        _listener84.Listen(null);
        base.Destruct();
    }

    /// <summary>vt+0x54 005BEA00 with 005BBF70 (raw): the lines, the three buttons, the gauges, no target; then the target's own picture and what can be mined. No model is asserted (line
    /// 0xC2); then there is nothing to make here (retail reads through the null). A button's part that the model lacks is asserted (line 0xDB), and that button left out.</summary>
    public override void Load()
    {
        if (ModelA0 is not { } model)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B821B8, File, 0xC2);
            return;
        }
        _linesE8[0].Text40 = new EnbInterfaceTextElementRenderObj("MFD_INFO_VALUE_00\0"u8, model, null);
        _linesE8[1].Text40 = new EnbInterfaceTextElementRenderObj("MFD_INFO_VALUE_01\0"u8, model, null);
        Picture17C = Make(model, 1, "SCANNER_CLICK", "SCANNER_CLICK\0"u8, 0x1055);
        Picture17C?.SetSort(1);
        First180 = Make(model, 2, "INFO00_CLICK", "INFO00_CLICK\0"u8, 0x55);
        Second184 = Make(model, 3, "INFO01_CLICK", "INFO01_CLICK\0"u8, 0x55);
        GaugesC8 = new EnbShipHealthGauges(model, in LayerA4, this, -1);
        Apply(null);
        _monitorsCC.PushBack(new EnbTargetSceneMonitor(this));
        _monitorsCC.PushBack(new EnbTargetContextMonitor(this));
    }

    private EnbUiButtonGadget? Make(EnbRenderObjClass model, int id, string part, ReadOnlySpan<byte> key, uint events)
    {
        if (model.GetSubObjectByName(part) is not { } robj)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B78C78, File, 0xDB);
            return null;
        }
        var button = new EnbUiButtonGadget(robj, in LayerA4, events, 0);
        button.SetLocalizedTooltip("UI_MFD\0"u8, key);
        robj.ReleaseRef();
        Gadgets64.Add(button, id, View48);
        return button;
    }

    /// <summary>vt+0x58 005BC510.</summary>
    public override void Open()
    {
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            OpenBase();
            PageE0 = 0;
            NextPage();
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x5C 005BC5A0.</summary>
    public override void Close()
    {
        CloseBase();
        _monitorsCC[PageE0].Hide();
        PageE0 = 0;
    }

    /// <summary>vt+0x60 005BC940 (raw).</summary>
    public override void Step()
    {
        var monitor = _monitorsCC[PageE0];
        if (ShowAgainDC)
        {
            monitor.Hide();
            monitor.Show();
            ShowAgainDC = false;
        }
        GaugesC8?.Step();
        monitor.Step();
        foreach (var line in _linesE8) Update(line, false);
    }

    /// <summary>vt+0x88 005BC9E0(object) (RET 4): the same one: nothing.</summary>
    public virtual void SetTarget(EnbClientGameObject? target)
    {
        if (target == Target88) return;
        if (target is not null) EnbBridgeInterfaceMesh.PlaySound("targety1.wav\0"u8);
        Apply(target);
    }

    // The rest of 005BC9E0; 005BBF70 comes here with -1, which is no object and never the same.
    private void Apply(EnbClientGameObject? target)
    {
        if (Open7C) _monitorsCC[PageE0].Hide();
        Target88 = target;
        _listener84.Listen(target);
        GaugesC8?.SetTarget(target);
        SetFirstReadouts();
        foreach (var monitor in _monitorsCC.AsSpan()) monitor.SetTarget(target);
        PageE0 = 0;
        if (Open7C) NextPage();
    }

    /// <summary>vt+0x90 005BECF0: the name and the distance, for what flies, floats or stands; for all others the lines are empty.</summary>
    private void SetFirstReadouts()
    {
        bool known = Target88?.ObjectType is <= 4 or (>= 9 and <= 12) or 0x19 or 0x25 or 0x26;
        SetField(_linesE8[0], known ? EnbTargetReadout.Name : EnbTargetReadout.None);
        SetField(_linesE8[1], known ? EnbTargetReadout.Distance : EnbTargetReadout.None);
    }

    /// <summary>Not in the original client: nobody sees it, so nothing is drawn on its glass. The target is in its scene all the same, for the Modern UI draws that (<see cref="EnbTargetSceneMonitor"/>).</summary>
    internal bool IsUnseen { get; private protected set; }

    private protected void ShowFirstPage()
    {
        _monitorsCC[PageE0].Hide();
        PageE0 = 0;
        NextPage();
    }

    /// <summary>ActivateNextAvailableMultiFunctionPage 005BCB30 (raw): the next picture that has something to show; the one there is when no other has; the empty first one when that has nothing
    /// either.</summary>
    private void NextPage()
    {
        _monitorsCC[PageE0].Hide();
        if (IsUnseen)
        {
            // The target itself or nothing: the other pictures are for the glass.
            PageE0 = 0;
            for (int i = 0; i < _monitorsCC.Count; i++) if (_monitorsCC[i] is EnbTargetSceneMonitor { IsAvailable: true }) PageE0 = i;
            _monitorsCC[PageE0].Show();
            return;
        }
        int start = PageE0;
        do
        {
            if (++PageE0 >= _monitorsCC.Count) PageE0 = 0;
        }
        while (PageE0 != start && !_monitorsCC[PageE0].IsAvailable);
        if (!_monitorsCC[PageE0].IsAvailable) PageE0 = 0;
        var sort = new EnbLocalInterfaceSort(this);
        try { _monitorsCC[PageE0].Show(); }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x68 HandleMultiFunctionDisplayCommand 005BC5E0(id) (RET 4): 1 the picture: the next one, with the right button no target any more (no client or no targeting is reported,
    /// lines 0x142 and 0x145); 2 and 3 the lines.</summary>
    public override bool OnAction(int id)
    {
        if (id is < 1 or > 3) return false;
        if (Target88 is null) return true;
        bool back = (EnbGadget.EventFlags >> 4 & 1) != 0;
        EnbBridgeInterfaceMesh.PlaySound("TextClick01.wav\0"u8);
        if (id != 1)
        {
            Turn(_linesE8[id - 2], back);
            return true;
        }
        if (!back)
        {
            NextPage();
            return true;
        }
        if (Client40?.GetSClient() is not { } client) EnbRetailReport.ReportFailIfTriggered(0x00B766B4, File, 0x142);
        else if (!client.ClearTarget12A4()) EnbRetailReport.ReportFailIfTriggered(0x00B7F900, File, 0x145);
        return true;
    }

    /// <summary>005BCC60(line) and 005BCD20(line) (inline in 005BC5E0): the next kind, or the one before, that has a value now. Without a player's object none has, and retail looks for ever;
    /// here the line stays.</summary>
    private void Turn(Line line, bool back)
    {
        int field = (int)line.Field44 + (back ? -1 : 1);
        var value = new Value();
        value.Text.Construct();
        for (int tries = 0; ; tries++)
        {
            Evaluate((EnbTargetReadout)field, ref value);
            if (value.Kind != 0) break;
            if (tries > LastField + 2)
            {
                value.Text.Destruct();
                return;
            }
            if (!back)
            {
                if (field > LastField) field = -1;
                field++;
            }
            else
            {
                if (field < 0) field = LastField + 1;
                field--;
            }
        }
        value.Text.Destruct();
        SetField(line, (EnbTargetReadout)field);
    }

    /// <summary>005BCDE0(line, field) (RET 8).</summary>
    private void SetField(Line line, EnbTargetReadout field)
    {
        line.Field44 = field;
        line.Bits = -1;
        line.Text40!.SetHidden(field == EnbTargetReadout.None);
        line.Text40.SetTextWidgetText(" \0"u8, 0);
        Update(line, true);
    }

    /// <summary>UpdateMultiFunctionReadoutText 005BCE50(line, always) (RET 8; raw): its label and its value, when the value is another one than it shows. A kind that has no value now leaves what is
    /// there.</summary>
    private void Update(Line line, bool always)
    {
        var value = new Value();
        value.Text.Construct();
        Evaluate(line.Field44, ref value);
        Span<byte> room = stackalloc byte[0x60];
        var text = new Writer(room);
        text.Add(Label(line.Field44));
        bool changed;
        if ((value.Kind & Value.IsInt) != 0)
        {
            changed = always || line.Bits != value.Int;
            text.Add(value.Int);
            if (changed) line.Bits = value.Int;
        }
        else if ((value.Kind & Value.IsFloat) != 0)
        {
            changed = always || !Same(line, value.Float);
            text.Add(value.Float, 0, 3);
            if (changed) line.Bits = BitConverter.SingleToInt32Bits(value.Float);
        }
        else if ((value.Kind & Value.IsDistance) != 0)
        {
            changed = always || !Same(line, value.Float);
            text.AddWay(value.Float);
            if (changed) line.Bits = BitConverter.SingleToInt32Bits(value.Float);
        }
        else if ((value.Kind & Value.IsTime) != 0)
        {
            changed = always || line.Bits != value.Int;
            if (changed) line.Bits = value.Int;
            text.AddTime(value.Int);
        }
        else if ((value.Kind & Value.IsTurn) != 0)
        {
            changed = always || line.Bits != value.Int;
            if (changed) line.Bits = value.Int;
            text.Add(value.Int > 0 ? " "u8 : "< "u8);
            text.Add(Math.Abs(value.Int));
            text.Add(value.Int < 0 ? " "u8 : " >"u8);
        }
        else if ((value.Kind & Value.IsText) != 0)
        {
            // strncpy of 0x3F, twice; the compare is with the whole text.
            var name = value.Text.Span;
            var shown = line.Shown00.AsSpan(0, line.Shown00.AsSpan().IndexOf((byte)0) is var end && end < 0 ? 0x40 : end);
            changed = always || !shown.SequenceEqual(name);
            if (name.Length > 0x3F) name = name[..0x3F];
            if (changed)
            {
                line.Shown00.AsSpan().Clear();
                name.CopyTo(line.Shown00);
            }
            text.Add(name);
        }
        else changed = false;
        value.Text.Destruct();
        if (changed) line.Text40!.SetTextWidgetText(text.Whole, 0);
    }

    /// <summary>For Next's own frame of the target: the distance or the time until the ship is there, as a line says it, wherever the two lines stand; empty while there is none.</summary>
    internal ReadOnlySpan<byte> Write(EnbTargetReadout field, Span<byte> room)
    {
        var value = new Value();
        value.Text.Construct();
        Evaluate(field, ref value);
        value.Text.Destruct();
        if ((value.Kind & (Value.IsDistance | Value.IsTime)) == 0) return default;
        var text = new Writer(room);
        text.Add(Label(field));
        if ((value.Kind & Value.IsDistance) != 0) text.AddWay(value.Float);
        else text.AddTime(value.Int);
        return text.Whole[..^1];
    }

    // C3 of the compare: also a value that is no number, or a line that shows none yet (its bits are -1), so such a line gets its first text only from SetField.
    private static bool Same(Line line, float value)
    {
        float shown = BitConverter.Int32BitsToSingle(line.Bits);
        return shown == value || float.IsNaN(shown) || float.IsNaN(value);
    }

    private static ReadOnlySpan<byte> Label(EnbTargetReadout field) => field switch
    {
        EnbTargetReadout.TurnTo => "Turn To: "u8,
        EnbTargetReadout.Distance => "Dist: "u8,
        EnbTargetReadout.ArrivalTime => "ETA: "u8,
        EnbTargetReadout.Direction => "Dir: "u8,
        EnbTargetReadout.SameDirection => "Same Dir: "u8,
        EnbTargetReadout.Shield => "SP Cur: "u8,
        EnbTargetReadout.MaxShield => "SP Max: "u8,
        EnbTargetReadout.ShieldPercent => "SP %: "u8,
        EnbTargetReadout.Velocity => "Vel: "u8,
        _ => default
    };

    private ref struct Writer(Span<byte> room)
    {
        private readonly Span<byte> _room = room;
        private int _length;
        public readonly ReadOnlySpan<byte> Whole
        {
            get
            {
                _room[_length] = 0;
                return _room[..(_length + 1)];
            }
        }
        public void Add(scoped ReadOnlySpan<byte> text)
        {
            if (text.Length > _room.Length - 1 - _length) text = text[..(_room.Length - 1 - _length)];
            text.CopyTo(_room[_length..]);
            _length += text.Length;
        }
        public void AddWay(float way)
        {
            Add(way * 0.001f, 2, 0);
            Add("k"u8);
        }
        public void AddTime(int seconds)
        {
            int minutes = seconds / 60;
            if (seconds == -1) Add("???"u8);
            else if (minutes >= 60) Add("+1hr"u8);
            else
            {
                if (minutes != 0)
                {
                    Add(minutes);
                    Add("m"u8);
                }
                Add(minutes == 0 ? seconds : seconds % 60);
                Add("s"u8);
            }
        }
        public void Add(int number)
        {
            Span<byte> digits = stackalloc byte[12];
            number.TryFormat(digits, out int count, default, CultureInfo.InvariantCulture);
            Add(digits[..count]);
        }
        /// <summary>%[width].[decimals]f. A number of the server's that is as long as a line is cut.</summary>
        public void Add(float number, int decimals, int width)
        {
            Span<byte> digits = stackalloc byte[64];
            ((double)number).TryFormat(digits, out int count, decimals == 0 ? "F0" : "F2", CultureInfo.InvariantCulture);
            for (int i = count; i < width; i++) Add(" "u8);
            Add(digits[..count]);
        }
    }

    /// <summary>EvaluateMultiFunctionReadoutField 005BD540(field, value) (RET 8; raw). The player here is his object (vt+0x28, +0x112C), not the ship +0x1130. No player or no target: nothing.</summary>
    private void Evaluate(EnbTargetReadout field, ref Value value)
    {
        value.Kind = 0;
        if (Client40?.GetPlayerObject() is not { } player || Target88 is not { } target) return;
        switch (field)
        {
            case EnbTargetReadout.Name: // 005BD9A0
                if (target.AuxDataTree == null) return;
                target.GetDisplayName(ref value.Text);
                if (value.Text.Length != 0) value.Kind = Value.IsText;
                return;
            case EnbTargetReadout.TurnTo:
            {
                if (target == player) return;
                Vector3 to = target.GetPosition(), from = player.GetPosition();
                float x = to.X - from.X, y = to.Y - from.Y;
                float turn = (float)((double)(float)Math.Atan2(x, y) * Degrees) - (DirectionOf(player) - 180);
                value.Int = (int)EnbX87.Ftol(turn + 1440f) % 360 - 180;
                value.Kind = Value.IsTurn;
                return;
            }
            case EnbTargetReadout.Distance:
                if (target == player) return;
                value.Float = EnbClientDistance.BetweenSurfaces(target, player);
                value.Kind = Value.IsDistance;
                return;
            case EnbTargetReadout.ArrivalTime: // 005BDC20 (raw)
            {
                if (target == player) return;
                value.Int = -1;
                value.Kind = Value.IsTime;
                float way = Length(target.GetPosition() - player.GetPosition());
                way -= player.GetDistanceRadius() + target.GetDistanceRadius();
                if (!(way >= 0f)) way = 0f;
                // Retail adds these squares in another order than the others.
                var velocity = player.GetVelocity();
                float speed = MathF.Sqrt(velocity.X * velocity.X + velocity.Y * velocity.Y + velocity.Z * velocity.Z);
                if (speed >= 0.001) value.Int = (int)EnbX87.Ftol(way / speed * 0.001f);
                return;
            }
            case EnbTargetReadout.Direction:
                value.Int = DirectionOf(target);
                value.Kind = Value.IsInt;
                return;
            case EnbTargetReadout.SameDirection:
                if (target == player) return;
                value.Int = (DirectionOf(target) - DirectionOf(player) + 540) % 360 - 180;
                value.Kind = Value.IsTurn;
                return;
            case EnbTargetReadout.Shield:
            {
                if (!TryGetMaxShield(target, out float most) || !TryGetShield(target, out float part)) return;
                value.Float = (int)EnbX87.Ftol(most) * part;
                value.Kind = Value.IsFloat;
                return;
            }
            case EnbTargetReadout.MaxShield:
                if (!TryGetMaxShield(target, out float whole)) return;
                value.Int = (int)EnbX87.Ftol(whole);
                value.Kind = Value.IsInt;
                return;
            case EnbTargetReadout.ShieldPercent:
                if (!TryGetShield(target, out float percent)) return;
                value.Int = (int)EnbX87.Ftol(percent * 100f);
                value.Kind = Value.IsInt;
                return;
            case EnbTargetReadout.Velocity:
                value.Int = (int)EnbX87.Ftol(Length(target.GetVelocity()) * 1000f);
                value.Kind = Value.IsInt;
                return;
        }
    }

    private static float Length(Vector3 v) => MathF.Sqrt(v.Y * v.Y + v.Z * v.Z + v.X * v.X);

    /// <summary>PopulateCurrentDirectionDegrees 005BDD80 (raw): where its nose points, 0..359.</summary>
    private static int DirectionOf(EnbClientGameObject obj)
    {
        var at = obj.GetTransform28(true);
        return (int)EnbX87.Ftol((float)((float)(Math.Atan2(at.M11, at.M21) * Degrees) + 360.0)) % 360;
    }

    // 005BE330 (raw)
    private static bool TryGetMaxShield(EnbClientGameObject target, out float value)
    {
        value = 0f;
        EnbAuxDataName key = default;
        key.Construct(EnbAuxDataNames.MaxShieldPower);
        var found = EnbAuxDataTrees.FindValidValue<float>(target.AuxDataTree, &key);
        if (found == null) return false;
        value = found->Value;
        return true;
    }

    // 005BE120 (raw)
    private static bool TryGetShield(EnbClientGameObject target, out float value)
        => EnbShipHealthGauges.TryGetFraction(target.AuxDataTree, EnbAuxDataNames.ShieldPercent, target.Client!.Time10BC, out value);
}
