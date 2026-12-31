using EnbNext.Net7.Retail;

namespace EnbNext.Engine;

/// <summary>What the frame of a ship shows of its damage (co.cpp).</summary>
public unsafe partial class EnbClientGameObject
{
    /// <summary>+0x154: no sound of the damage before this time (006F2820: 0).</summary>
    public uint NextDamageSound { get; private set; }

    /// <summary>006FE1E0, types 0, 1 and 0x19 (raw), with a render object only. A player's ship that has a damaged part makes a sound every 6, 5 or 4
    /// seconds, by its worst part. Then the levels of the four quadrants and of the whole ship are taken from the tree: 1 for no damage, 2
    /// below a quarter, 3 below a half, else 4. Only what differs from the levels shown goes on, the rest as 0: to the parts of a player's
    /// ship (00810CF0), or the level of the whole to the blood of any other (008117D0).</summary>
    private void UpdateDamage()
    {
        if (_objectType is not (0 or 1 or 0x19)) return;
        if (_objectType == 1 && Client is { } player && NextDamageSound < player.Time10BC)
        {
            uint now = player.Time10BC;
            if (ShowsLevel(4)) DamageSound("Level_3_Ship_Damage"u8, unchecked(now + 4000));
            else if (ShowsLevel(3)) DamageSound("Level_2_Ship_Damage"u8, unchecked(now + 5000));
            else if (ShowsLevel(2)) DamageSound("Level_1_Ship_Damage"u8, unchecked(now + 6000));
        }

        float damage = IsOrganicNow() ? ShieldDamage() : HullDamage();
        Span<int> levels = stackalloc int[EnbDamageLevels.Count];
        levels.Clear();
        EnbAuxDataName name = default;
        name.Construct(EnbAuxDataNames.VisibleQuadrantDamagePercent);
        var quadrants = EnbAuxDataTrees.FindArray<float>(AuxDataTree, &name);
        bool any = false;
        for (int i = 0; i < levels.Length; i++)
        {
            int level = LevelOf(quadrants != null && quadrants->Property.State != 0 ? 1f - Unit(Element(quadrants, i)) : 0f);
            if (level == DamageLevels[i]) continue;
            levels[i] = level;
            any = true;
        }
        int whole = LevelOf(damage);
        if (whole == TractorLevel) whole = 0;
        if (!any && whole == 0) return;

        if (_objectType == 1)
            DamageEffectId = EnbShipUtils.UpdateDamageAndTractorEffects(RenderObject, levels, whole, Client, unchecked((int)_objectId), DamageEffectId);
        else
        {
            var client = (IEnbGameObjectFrameClient)Client!;
            bool onLand = false;
            switch (client.Mode)
            {
                case 0: break;
                case 1 or 5: onLand = true; break;
                default: ReportAssertionFailure?.Invoke(0x00B6E944, CoFile, 0x894); break;
            }
            DamageEffectId = EnbShipUtils.ApplyDamageVisualEffects(RenderObject, whole, BaseId, _objectId, IsOrganicNow(), onLand, client, DamageEffectId);
        }
        for (int i = 0; i < levels.Length; i++)
            if (levels[i] != 0) DamageLevels[i] = levels[i];
        if (whole != 0) TractorLevel = whole;
    }

    private bool ShowsLevel(int level) => ((ReadOnlySpan<int>)DamageLevels).Contains(level) || TractorLevel == level;

    private void DamageSound(ReadOnlySpan<byte> name, uint next)
    {
        MakeSound(name, 2, 1f);
        NextDamageSound = next;
    }

    private bool IsOrganicNow() => FindIsOrganic() is { State70: not 0, Value84: not 0 };

    // 006FE385: what an organic one has lost of its shield.
    private float ShieldDamage()
    {
        EnbAuxDataName name = default;
        name.Construct(EnbAuxDataNames.ShieldPercent);
        var shield = EnbAuxDataTrees.FindInterpolated(AuxDataTree, &name);
        float left = 1f;
        if (shield != null && shield->Object.Property.State != 0)
        {
            long now = Client!.Time10BC;
            // "time >= LastTime"
            if (now < shield->LastTime) ReportAssertionFailure?.Invoke(0x00B731C4, 0x00B82250, 0x36);
            left = shield->Ended || now == shield->LastTime ? shield->LastValue : shield->Evaluate(&now);
        }
        return Unit(1f - left);
    }

    // 006FE4A7: what any other has lost of its hull; nothing while one of the two numbers is not known.
    private float HullDamage()
    {
        EnbAuxDataName name = default;
        name.Construct(EnbAuxDataNames.HullPoints);
        var hull = EnbAuxDataTrees.FindValidValue<float>(AuxDataTree, &name);
        name = default;
        name.Construct(EnbAuxDataNames.MaxHullPoints);
        var most = EnbAuxDataTrees.FindValidValue<float>(AuxDataTree, &name);
        // C3 of the compare with 0: also a number that is none.
        if (hull == null || most == null || most->Value == 0f || float.IsNaN(most->Value)) return 0f;
        return 1f - Unit(hull->Value / most->Value);
    }

    // delta_array.h; an element that is not there is reported, and is whole here (retail reads on past the end).
    private static float Element(EnbAuxDataObject* array, int index)
    {
        if (index < array->End - array->Begin) return ((EnbAuxDataValue<float>*)array->Begin[index])->Value;
        ReportAssertionFailure?.Invoke(0x00B80078, 0x00B80094, 0x5D);
        return 1f;
    }

    // Below 0, or no number: 0; above 1: 1.
    private static float Unit(float value) => !(value >= 0f) ? 0f : value > 1f ? 1f : value;

    private static int LevelOf(float damage) => damage >= 0.5f ? 4 : damage >= 0.25f ? 3 : damage > 0f ? 2 : 1;
}
