using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The picture of the group's formation (0x34 bytes, 00592910..00593180): one of four models, and in it a ship on each place somebody flies in; the player's own is the large one. It is a part of the group's window, on whose
/// bone it hangs. Managed: all it holds are counted render objects. Not called: 005929E0, whose lines stand in the window's destructor. Type: +0x34.</summary>
internal sealed unsafe class EnbFormationPicture
{
    internal const int Places = 6;

    private readonly EnbSClient _sclient;
    /// <summary>+4: the model, counted; none while the player's tree has no valid "GroupInfo".</summary>
    internal EnbRenderObjClass? Model04 { get; private set; }
    /// <summary>+8: the ships by their place, counted. (+0x20..+0x28 are set to 0 and never read.)</summary>
    private readonly EnbRenderObjClass?[] _ships08 = new EnbRenderObjClass?[Places];
    /// <summary>+0x2C: the ship that flashes, -1 none; +0x30: for how many seconds yet.</summary>
    internal int Flashing2C { get; private set; } = -1;
    private float _left30;

    internal EnbRenderObjClass? Ship(int place) => _ships08[place];

    /// <summary>00592910(window) (RET 4).</summary>
    internal EnbFormationPicture(EnbSClient sclient)
    {
        _sclient = sclient;
        Refresh();
    }

    /// <summary>00592BB0.</summary>
    internal void Clear()
    {
        for (int i = 0; i < Places; i++)
        {
            if (_ships08[i] is not { } ship) continue;
            Model04?.RemoveSubObject(ship);
            ship.ReleaseRef();
            _ships08[i] = null;
        }
        if (Model04 is { } model)
        {
            model.RemoveFromScene();
            model.ReleaseRef();
            Model04 = null;
        }
        Flashing2C = -1;
        _left30 = 0f;
    }

    /// <summary>00592C50 (raw): as the group flies now. Before the player has a tree the empty picture, hidden. A name of a formation that is none of the three has the empty picture too, and no ships. Not as in retail: a model that is
    /// missing, and a place of 6 and above, are left out.</summary>
    internal void Refresh()
    {
        Clear();
        var assets = EnbW3DAssetManager.Instance!;
        if (_sclient.LocalPlayer.Player == null)
        {
            Model04 = assets.CreateRenderObj("tsi03a_form0"); // 00B7F6EC
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(Model04, true);
            Model04?.SetHidden(true);
            return;
        }
        var group = _sclient.FindGroup();
        if (group == null) return;
        int form = 0;
        if (group->Formation.Value != 0)
        {
            var name = EnbGadget.TextOf(group->FormationName.Value);
            if (System.Text.Ascii.EqualsIgnoreCase(name, "Slot Back"u8)) form = 1; // 00B7F6E0
            else if (System.Text.Ascii.EqualsIgnoreCase(name, "Block"u8)) form = 2; // 00B7F6D8
            else if (System.Text.Ascii.EqualsIgnoreCase(name, "Pipe"u8)) form = 3; // 00B7F6D0
        }
        Model04 = assets.CreateRenderObj(form switch { 1 => "tsi03a_form1", 2 => "tsi03a_form2", 3 => "tsi03a_form3", _ => "tsi03a_form0" }); // 00B7F6C0
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(Model04, true);
        if (form == 0) return;
        AddShip(group->Position.Value, "tsi03a_ShipLrg"); // 00B7F6AC
        for (int i = 0; i < group->Members.End - group->Members.Begin; i++) AddShip(((EnbGroupMemberAuxData*)group->Members.Begin[i])->Position.Value, "tsi03a_ShipSml"); // 00B7F688
    }

    // In line, twice.
    private void AddShip(int place, string model)
    {
        if ((uint)place >= Places || Model04 is null || EnbW3DAssetManager.Instance!.CreateRenderObj(model) is not { } ship) return;
        _ships08[place]?.ReleaseRef();
        _ships08[place] = ship;
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(ship, false);
        SetPlain(place);
        // 00B7F69C
        Model04.AddSubObjectToBone(ship, place switch { 0 => "ship_bone00", 1 => "ship_bone01", 2 => "ship_bone02", 3 => "ship_bone03", 4 => "ship_bone04", _ => "ship_bone05" });
    }

    // The ship on the first place, the leader's, is orange.
    private void SetPlain(int place)
    {
        if (place == 0) EnbEffectMaterials.SetEmissiveRecursive(_ships08[0], 1f, 0.6f, 0f);
        else EnbEffectMaterials.SetEmissiveRecursive(_ships08[place], 1f, 1f, 1f);
    }

    /// <summary>00593180(place) (RET 4): that ship flashes for two seconds, and no other.</summary>
    internal void Flash(int place)
    {
        if ((uint)place >= Places || _ships08[place] is null) return;
        if (Flashing2C >= 0 && _ships08[Flashing2C] is not null) SetPlain(Flashing2C);
        Flashing2C = place;
        _left30 = 2f;
    }

    /// <summary>00592A80 (raw), once a frame: red, from full to none in each second.</summary>
    internal void Step()
    {
        int place = Flashing2C;
        if ((uint)place >= Places || _ships08[place] is null || !(_left30 > 0f)) return;
        _left30 -= EnbGroupWindow.FrameSeconds();
        if (_left30 < 0f)
        {
            SetPlain(place);
            _left30 = 0f;
            Flashing2C = -1;
            return;
        }
        EnbEffectMaterials.SetEmissiveRecursive(_ships08[place], _left30 - (int)EnbX87.Ftol(_left30), 0f, 0f);
    }
}
