using EnbNext.RetailMath;

namespace EnbNext.Net7.Retail;

// The fields, their order, the order they are made and registered in and their first values are those retail's own constructors gave when they were
// run. The offsets are retail's.

/// <summary>A ship (types 0 and 1). Vtable 00B0094C, 0x3D98 bytes, constructor 006F66E0.</summary>
public unsafe struct EnbShipAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0xA0</summary>
    public EnbAuxDataString Name;
    /// <summary>+0x128</summary>
    public EnbAuxDataString Owner;
    /// <summary>+0x1B0</summary>
    public EnbAuxDataString Title;
    /// <summary>+0x238</summary>
    public EnbAuxDataString Rank;
    /// <summary>+0x2C0</summary>
    public EnbAuxDataInterpolatedFloat EnergyPercent;
    /// <summary>+0x510</summary>
    public EnbAuxDataValue<float> MaxEnergyPower;
    /// <summary>+0x598</summary>
    public EnbAuxDataInterpolatedFloat ShieldPercent;
    /// <summary>+0x7E8</summary>
    public EnbAuxDataValue<float> MaxShieldPower;
    /// <summary>+0x870</summary>
    public EnbAuxDataValue<float> HullPoints;
    /// <summary>+0x8F8</summary>
    public EnbAuxDataValue<float> MaxHullPoints;
    /// <summary>+0x980</summary>
    public EnbAuxDataValue<float> MaxTiltRate;
    /// <summary>+0xA08</summary>
    public EnbAuxDataValue<float> MaxTurnRate;
    /// <summary>+0xA90</summary>
    public EnbAuxDataValue<float> MaxTiltAngle;
    /// <summary>+0xB18</summary>
    public EnbAuxDataValue<float> MaxSpeed;
    /// <summary>+0xBA0</summary>
    public EnbAuxDataValue<float> MinSpeed;
    /// <summary>+0xC28</summary>
    public EnbAuxDataValue<float> Acceleration;
    /// <summary>+0xCB0</summary>
    public EnbAuxDataValue<byte> LockSpeed;
    /// <summary>+0xD38</summary>
    public EnbAuxDataValue<byte> LockOrient;
    /// <summary>+0xDC0</summary>
    public EnbAuxDataValue<byte> AutoLevel;
    /// <summary>+0xE48</summary>
    public EnbAuxDataValue<byte> IsCloaked;
    /// <summary>+0xED0</summary>
    public EnbAuxDataValue<byte> IsCountermeasureActive;
    /// <summary>+0xF58</summary>
    public EnbAuxDataValue<byte> IsIncapacitated;
    /// <summary>+0xFE0</summary>
    public EnbAuxDataValue<byte> IsOrganic;
    /// <summary>+0x1068</summary>
    public EnbAuxDataValue<byte> IsInPVP;
    /// <summary>+0x10F0</summary>
    public EnbAuxDataValue<byte> IsAutoFollowing;
    /// <summary>+0x1178</summary>
    public EnbAuxDataValue<byte> IsRescueBeaconActive;
    /// <summary>+0x1200</summary>
    public EnbAuxDataValue<int> CombatLevel;
    /// <summary>+0x1288</summary>
    public EnbAuxDataValue<int> TargetGameID;
    /// <summary>+0x1310</summary>
    public EnbAuxDataString TargetThreat;
    /// <summary>+0x1398</summary>
    public EnbAuxDataString TargetThreatSound;
    /// <summary>+0x1420</summary>
    public EnbAuxDataValue<int> TargetThreatLevel;
    /// <summary>+0x14A8</summary>
    public EnbAuxDataValue<int> PrivateWarpState;
    /// <summary>+0x1530</summary>
    public EnbAuxDataValue<int> GlobalWarpState;
    /// <summary>+0x15B8</summary>
    public EnbAuxDataValue<int> WarpAvailable;
    /// <summary>+0x1640</summary>
    public EnbAuxDataTime WarpTriggerTime;
    /// <summary>+0x16D0</summary>
    public EnbShakeAuxData Shake;
    /// <summary>+0x1990</summary>
    public EnbInventoryAuxData Inventory;
    /// <summary>+0x2090</summary>
    public EnbAuxDataUInt64 TradeMoney;
    /// <summary>+0x2120, 4 of EnbAuxDataValue&lt;float&gt;</summary>
    public EnbAuxDataObject VisibleQuadrantDamagePercent;
    /// <summary>+0x21BC, 15 of EnbAuxDataValue&lt;EnbDamageVisual&gt;</summary>
    public EnbAuxDataObject DamageSpot;
    /// <summary>+0x2258, 10 of EnbAuxDataValue&lt;EnbDamageVisual&gt;</summary>
    public EnbAuxDataObject DamageLine;
    /// <summary>+0x22F4, 5 of EnbAuxDataValue&lt;EnbDamageVisual&gt;</summary>
    public EnbAuxDataObject DamageBlotch;
    /// <summary>+0x239C</summary>
    public EnbLegosAuxData Legos;
    /// <summary>+0x255C, 15 of EnbBuffAuxData</summary>
    public EnbAuxDataObject BuffArray;
    /// <summary>+0x25F8</summary>
    public EnbShipStatsAuxData BaseStats;
    /// <summary>+0x2E8C</summary>
    public EnbShipStatsAuxData CurrentStats;
    /// <summary>+0x3720</summary>
    public EnbAuxDataValue<int> EngineThrustState;
    /// <summary>+0x37A8</summary>
    public EnbAuxDataValue<int> EngineTrailType;
    /// <summary>+0x3830</summary>
    public EnbAuxDataString GuildName;
    /// <summary>+0x38B8</summary>
    public EnbAuxDataValue<EnbGuildRank> GuildRank;
    /// <summary>+0x3940</summary>
    public EnbAuxDataString GuildRankName;
    /// <summary>+0x39C8</summary>
    public EnbAuxDataValue<EnbAuxColour> SameGuildTagColor;
    /// <summary>+0x3A58</summary>
    public EnbAuxDataValue<EnbAuxColour> OtherGuildTagColor;
    /// <summary>+0x3AE8</summary>
    public EnbAuxDataString InterruptibleAbilityName;
    /// <summary>+0x3B70</summary>
    public EnbAuxDataValue<EnbInterruptState> InterruptState;
    /// <summary>+0x3BF8</summary>
    public EnbAuxDataTime InterruptibleActivationTime;
    /// <summary>+0x3C88</summary>
    public EnbAuxDataValue<float> InterruptProgress;
    /// <summary>+0x3D10</summary>
    public EnbAuxDataString FactionIdentifier;

    /// <summary>The constructor, and the tree finished.</summary>
    public static void Construct(EnbShipAuxData* self, uint objectId)
    {
        EnbAuxDataObject.Construct(&self->Object, objectId, EnbAuxDataNames.Ship);
        EnbAuxDataString.Construct(&self->Name, EnbAuxDataNames.Name, EnbAuxDataNames.TextDefault);
        EnbAuxDataString.Construct(&self->Owner, EnbAuxDataNames.Owner, EnbAuxDataNames.TextDefault);
        EnbAuxDataString.Construct(&self->Title, EnbAuxDataNames.Title, EnbInternedText.Empty);
        EnbAuxDataString.Construct(&self->Rank, EnbAuxDataNames.Rank, EnbInternedText.Empty);
        EnbAuxDataInterpolatedFloat.Construct(&self->EnergyPercent, EnbAuxDataNames.EnergyPercent);
        EnbAuxDataValue<float>.Construct(&self->MaxEnergyPower, EnbAuxDataNames.MaxEnergyPower, 0f);
        EnbAuxDataInterpolatedFloat.Construct(&self->ShieldPercent, EnbAuxDataNames.ShieldPercent);
        EnbAuxDataValue<float>.Construct(&self->MaxShieldPower, EnbAuxDataNames.MaxShieldPower, 0f);
        EnbAuxDataValue<float>.Construct(&self->HullPoints, EnbAuxDataNames.HullPoints, 0f);
        EnbAuxDataValue<float>.Construct(&self->MaxHullPoints, EnbAuxDataNames.MaxHullPoints, 0f);
        EnbAuxDataValue<float>.Construct(&self->MaxTiltRate, EnbAuxDataNames.MaxTiltRate, 0f);
        EnbAuxDataValue<float>.Construct(&self->MaxTurnRate, EnbAuxDataNames.MaxTurnRate, 0f);
        EnbAuxDataValue<float>.Construct(&self->MaxTiltAngle, EnbAuxDataNames.MaxTiltAngle, 0f);
        EnbAuxDataValue<float>.Construct(&self->MaxSpeed, EnbAuxDataNames.MaxSpeed, 0f);
        EnbAuxDataValue<float>.Construct(&self->MinSpeed, EnbAuxDataNames.MinSpeed, 0f);
        EnbAuxDataValue<float>.Construct(&self->Acceleration, EnbAuxDataNames.Acceleration, 0f);
        EnbAuxDataValue<byte>.Construct(&self->LockSpeed, EnbAuxDataNames.LockSpeed, 0);
        EnbAuxDataValue<byte>.Construct(&self->LockOrient, EnbAuxDataNames.LockOrient, 0);
        EnbAuxDataValue<byte>.Construct(&self->AutoLevel, EnbAuxDataNames.AutoLevel, 0);
        EnbAuxDataValue<byte>.Construct(&self->IsCloaked, EnbAuxDataNames.IsCloaked, 0);
        EnbAuxDataValue<byte>.Construct(&self->IsCountermeasureActive, EnbAuxDataNames.IsCountermeasureActive, 0);
        EnbAuxDataValue<byte>.Construct(&self->IsIncapacitated, EnbAuxDataNames.IsIncapacitated, 0);
        EnbAuxDataValue<byte>.Construct(&self->IsOrganic, EnbAuxDataNames.IsOrganic, 0);
        EnbAuxDataValue<byte>.Construct(&self->IsInPVP, EnbAuxDataNames.IsInPVP, 0);
        EnbAuxDataValue<byte>.Construct(&self->IsAutoFollowing, EnbAuxDataNames.IsAutoFollowing, 0);
        EnbAuxDataValue<byte>.Construct(&self->IsRescueBeaconActive, EnbAuxDataNames.IsRescueBeaconActive, 0);
        EnbAuxDataValue<int>.Construct(&self->CombatLevel, EnbAuxDataNames.CombatLevel, 0);
        EnbAuxDataValue<int>.Construct(&self->TargetGameID, EnbAuxDataNames.TargetGameID, 0);
        EnbAuxDataString.Construct(&self->TargetThreat, EnbAuxDataNames.TargetThreat, EnbInternedText.Empty);
        EnbAuxDataString.Construct(&self->TargetThreatSound, EnbAuxDataNames.TargetThreatSound, EnbInternedText.Empty);
        EnbAuxDataValue<int>.Construct(&self->TargetThreatLevel, EnbAuxDataNames.TargetThreatLevel, -1);
        EnbAuxDataValue<int>.Construct(&self->PrivateWarpState, EnbAuxDataNames.PrivateWarpState, 0);
        EnbAuxDataValue<int>.Construct(&self->GlobalWarpState, EnbAuxDataNames.GlobalWarpState, 0);
        EnbAuxDataValue<int>.Construct(&self->WarpAvailable, EnbAuxDataNames.WarpAvailable, 0);
        EnbAuxDataTime.Construct(&self->WarpTriggerTime, EnbAuxDataNames.WarpTriggerTime, 0);
        EnbShakeAuxData.Construct(&self->Shake, EnbAuxDataNames.Shake);
        EnbInventoryAuxData.Construct(&self->Inventory, EnbAuxDataNames.Inventory);
        EnbAuxDataUInt64.Construct(&self->TradeMoney, EnbAuxDataNames.TradeMoney, 0);
        EnbAuxDataArray.Construct(&self->VisibleQuadrantDamagePercent, EnbAuxDataNames.VisibleQuadrantDamagePercent, 4, 1f);
        EnbAuxDataArray.Construct(&self->DamageSpot, EnbAuxDataNames.DamageSpot, 15, EnbDamageVisual.None);
        EnbAuxDataArray.Construct(&self->DamageLine, EnbAuxDataNames.DamageLine, 10, EnbDamageVisual.None);
        EnbAuxDataArray.Construct(&self->DamageBlotch, EnbAuxDataNames.DamageBlotch, 5, EnbDamageVisual.None);
        EnbLegosAuxData.Construct(&self->Legos, EnbAuxDataNames.Legos);
        EnbAuxDataArray.ConstructObjects<EnbBuffAuxData>(&self->BuffArray, EnbAuxDataNames.BuffArray, 15, &EnbBuffAuxData.Construct);
        EnbShipStatsAuxData.Construct(&self->BaseStats, EnbAuxDataNames.BaseStats);
        EnbShipStatsAuxData.Construct(&self->CurrentStats, EnbAuxDataNames.CurrentStats);
        EnbAuxDataValue<int>.Construct(&self->EngineThrustState, EnbAuxDataNames.EngineThrustState, 0);
        EnbAuxDataValue<int>.Construct(&self->EngineTrailType, EnbAuxDataNames.EngineTrailType, 0);
        EnbAuxDataString.Construct(&self->GuildName, EnbAuxDataNames.GuildName, EnbInternedText.Empty);
        EnbAuxDataValue<EnbGuildRank>.Construct(&self->GuildRank, EnbAuxDataNames.GuildRank, (EnbGuildRank)(-1));
        EnbAuxDataString.Construct(&self->GuildRankName, EnbAuxDataNames.GuildRankName, EnbInternedText.Empty);
        EnbAuxDataValue<EnbAuxColour>.Construct(&self->SameGuildTagColor, EnbAuxDataNames.SameGuildTagColor, default);
        EnbAuxDataValue<EnbAuxColour>.Construct(&self->OtherGuildTagColor, EnbAuxDataNames.OtherGuildTagColor, default);
        EnbAuxDataString.Construct(&self->InterruptibleAbilityName, EnbAuxDataNames.InterruptibleAbilityName, EnbInternedText.Empty);
        EnbAuxDataValue<EnbInterruptState>.Construct(&self->InterruptState, EnbAuxDataNames.InterruptState, default);
        EnbAuxDataTime.Construct(&self->InterruptibleActivationTime, EnbAuxDataNames.InterruptibleActivationTime, 0);
        EnbAuxDataValue<float>.Construct(&self->InterruptProgress, EnbAuxDataNames.InterruptProgress, 0f);
        EnbAuxDataString.Construct(&self->FactionIdentifier, EnbAuxDataNames.FactionIdentifier, EnbInternedText.Empty);
        self->Object.Register(&self->Name.Property);
        self->Object.Register(&self->Owner.Property);
        self->Object.Register(&self->Title.Property);
        self->Object.Register(&self->Rank.Property);
        self->Object.Register(&self->EnergyPercent.Object.Property);
        self->Object.Register(&self->MaxEnergyPower.Property);
        self->Object.Register(&self->ShieldPercent.Object.Property);
        self->Object.Register(&self->MaxShieldPower.Property);
        self->Object.Register(&self->HullPoints.Property);
        self->Object.Register(&self->MaxHullPoints.Property);
        self->Object.Register(&self->MaxTiltRate.Property);
        self->Object.Register(&self->MaxTurnRate.Property);
        self->Object.Register(&self->MaxTiltAngle.Property);
        self->Object.Register(&self->MaxSpeed.Property);
        self->Object.Register(&self->MinSpeed.Property);
        self->Object.Register(&self->Acceleration.Property);
        self->Object.Register(&self->LockSpeed.Property);
        self->Object.Register(&self->LockOrient.Property);
        self->Object.Register(&self->AutoLevel.Property);
        self->Object.Register(&self->IsCloaked.Property);
        self->Object.Register(&self->IsCountermeasureActive.Property);
        self->Object.Register(&self->IsIncapacitated.Property);
        self->Object.Register(&self->IsOrganic.Property);
        self->Object.Register(&self->IsInPVP.Property);
        self->Object.Register(&self->IsAutoFollowing.Property);
        self->Object.Register(&self->IsRescueBeaconActive.Property);
        self->Object.Register(&self->CombatLevel.Property);
        self->Object.Register(&self->TargetGameID.Property);
        self->Object.Register(&self->TargetThreat.Property);
        self->Object.Register(&self->TargetThreatSound.Property);
        self->Object.Register(&self->TargetThreatLevel.Property);
        self->Object.Register(&self->PrivateWarpState.Property);
        self->Object.Register(&self->GlobalWarpState.Property);
        self->Object.Register(&self->WarpAvailable.Property);
        self->Object.Register(&self->WarpTriggerTime.Property);
        self->Object.Register(&self->Shake.Object.Property);
        self->Object.Register(&self->Inventory.Object.Property);
        self->Object.Register(&self->VisibleQuadrantDamagePercent.Property);
        self->Object.Register(&self->DamageSpot.Property);
        self->Object.Register(&self->DamageLine.Property);
        self->Object.Register(&self->DamageBlotch.Property);
        self->Object.Register(&self->Legos.Object.Property);
        self->Object.Register(&self->BuffArray.Property);
        self->Object.Register(&self->TradeMoney.Property);
        self->Object.Register(&self->BaseStats.Object.Property);
        self->Object.Register(&self->CurrentStats.Object.Property);
        self->Object.Register(&self->EngineThrustState.Property);
        self->Object.Register(&self->EngineTrailType.Property);
        self->Object.Register(&self->GuildName.Property);
        self->Object.Register(&self->GuildRank.Property);
        self->Object.Register(&self->GuildRankName.Property);
        self->Object.Register(&self->SameGuildTagColor.Property);
        self->Object.Register(&self->OtherGuildTagColor.Property);
        self->Object.Register(&self->InterruptibleAbilityName.Property);
        self->Object.Register(&self->InterruptState.Property);
        self->Object.Register(&self->InterruptibleActivationTime.Property);
        self->Object.Register(&self->InterruptProgress.Property);
        self->Object.Register(&self->FactionIdentifier.Property);
        self->Owner.Property.AccessMask = 0xCF;
        self->Title.Property.AccessMask = 0xCF;
        self->Rank.Property.AccessMask = 0xCF;
        self->EnergyPercent.Object.Property.AccessMask = 0xCF;
        self->MaxEnergyPower.Property.AccessMask = 0xCF;
        self->ShieldPercent.Object.Property.AccessMask = 0xCF;
        self->MaxShieldPower.Property.AccessMask = 0xCF;
        self->HullPoints.Property.AccessMask = 0xCF;
        self->MaxHullPoints.Property.AccessMask = 0xCF;
        self->MaxTiltRate.Property.AccessMask = 0xCF;
        self->MaxTurnRate.Property.AccessMask = 0xCF;
        self->MaxTiltAngle.Property.AccessMask = 0xCF;
        self->MaxSpeed.Property.AccessMask = 0xCF;
        self->MinSpeed.Property.AccessMask = 0xCF;
        self->Acceleration.Property.AccessMask = 0xCF;
        self->LockSpeed.Property.AccessMask = 0xCF;
        self->LockOrient.Property.AccessMask = 0xCF;
        self->IsCloaked.Property.AccessMask = 0xCF;
        self->IsCountermeasureActive.Property.AccessMask = 0xCF;
        self->IsIncapacitated.Property.AccessMask = 0xCF;
        self->IsOrganic.Property.AccessMask = 0xCF;
        self->IsInPVP.Property.AccessMask = 0xCF;
        self->IsAutoFollowing.Property.AccessMask = 0xCF;
        self->IsRescueBeaconActive.Property.AccessMask = 0xCF;
        self->CombatLevel.Property.AccessMask = 0xCF;
        self->TargetGameID.Property.AccessMask = 0xCF;
        self->TargetThreat.Property.AccessMask = 0xCF;
        self->TargetThreatSound.Property.AccessMask = 0xCF;
        self->TargetThreatLevel.Property.AccessMask = 0xCF;
        self->PrivateWarpState.Property.AccessMask = 0xCF;
        self->GlobalWarpState.Property.AccessMask = 0xCF;
        self->WarpAvailable.Property.AccessMask = 0xCF;
        self->WarpTriggerTime.Property.AccessMask = 0xCF;
        self->Shake.Object.Property.AccessMask = 0xCF;
        self->Inventory.Object.Property.AccessMask = 0xCF;
        self->Legos.Object.Property.AccessMask = 0xCF;
        self->BuffArray.Property.AccessMask = 0xCF;
        self->TradeMoney.Property.AccessMask = 0xCF;
        self->BaseStats.Object.Property.AccessMask = 0xCF;
        self->CurrentStats.Object.Property.AccessMask = 0xCF;
        self->EngineThrustState.Property.AccessMask = 0xCF;
        self->EngineTrailType.Property.AccessMask = 0xCF;
        self->GuildName.Property.AccessMask = 0xCF;
        self->GuildRank.Property.AccessMask = 0xCF;
        self->GuildRankName.Property.AccessMask = 0xCF;
        self->SameGuildTagColor.Property.AccessMask = 0xCF;
        self->OtherGuildTagColor.Property.AccessMask = 0xCF;
        self->InterruptibleAbilityName.Property.AccessMask = 0xCF;
        self->InterruptState.Property.AccessMask = 0xCF;
        self->InterruptibleActivationTime.Property.AccessMask = 0xCF;
        self->InterruptProgress.Property.AccessMask = 0xCF;
        self->FactionIdentifier.Property.AccessMask = 0xCF;
        self->Object.Property.Vt->FinalizeConstruction(&self->Object);
    }
}

/// <summary>How a ship is shaken. Vtable 00B00CD8, a part of its owner's block, constructor 006F66E0.</summary>
public unsafe struct EnbShakeAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0xA0</summary>
    public EnbAuxDataValue<float> ForceX;
    /// <summary>+0x128</summary>
    public EnbAuxDataValue<float> ForceY;
    /// <summary>+0x1B0</summary>
    public EnbAuxDataValue<float> ForceZ;
    /// <summary>+0x238</summary>
    public EnbAuxDataValue<float> Damage;

    /// <summary>The constructor.</summary>
    public static void Construct(EnbShakeAuxData* self, byte* name)
    {
        EnbAuxDataObject.ConstructPart(&self->Object, name);
        EnbAuxDataValue<float>.Construct(&self->ForceX, EnbAuxDataNames.ForceX, 0f);
        EnbAuxDataValue<float>.Construct(&self->ForceY, EnbAuxDataNames.ForceY, 0f);
        EnbAuxDataValue<float>.Construct(&self->ForceZ, EnbAuxDataNames.ForceZ, 0f);
        EnbAuxDataValue<float>.Construct(&self->Damage, EnbAuxDataNames.Damage, 0f);
        self->Object.Register(&self->ForceX.Property);
        self->Object.Register(&self->ForceY.Property);
        self->Object.Register(&self->ForceZ.Property);
        self->Object.Register(&self->Damage.Property);
    }
}

/// <summary>What is in and on a ship. Vtable 00B00C7C, a part of its owner's block, constructor 00751BE0.</summary>
public unsafe struct EnbInventoryAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0x9C</summary>
    public EnbAuxDataValue<int> CargoSpace;
    /// <summary>+0x124</summary>
    public EnbAuxDataString EquipMountModel;
    /// <summary>+0x1AC, 20 of EnbAuxDataValue&lt;EnbShipMount&gt;</summary>
    public EnbAuxDataObject Mounts;
    /// <summary>+0x248, 20 of EnbAuxDataString</summary>
    public EnbAuxDataObject MountBoneNames;
    /// <summary>+0x2E4</summary>
    public EnbAuxDataValue<int> FutureWeapons;
    /// <summary>+0x36C</summary>
    public EnbAuxDataValue<int> FutureDevices;
    /// <summary>+0x3F4, 40 of EnbItemAuxData</summary>
    public EnbAuxDataObject Cargo;
    /// <summary>+0x490, 20 of EnbEquippedItemAuxData</summary>
    public EnbAuxDataObject Equipped;
    /// <summary>+0x52C, 20 of EnbItemAuxData</summary>
    public EnbAuxDataObject Ammo;
    /// <summary>+0x5C8, 1 of EnbItemAuxData</summary>
    public EnbAuxDataObject Hull;
    /// <summary>+0x664, 6 of EnbItemAuxData</summary>
    public EnbAuxDataObject PlayerTrade;

    /// <summary>The constructor.</summary>
    public static void Construct(EnbInventoryAuxData* self, byte* name)
    {
        EnbAuxDataObject.ConstructPart(&self->Object, name);
        EnbAuxDataValue<int>.Construct(&self->CargoSpace, EnbAuxDataNames.CargoSpace, 0);
        EnbAuxDataString.Construct(&self->EquipMountModel, EnbAuxDataNames.EquipMountModel, EnbInternedText.Empty);
        EnbAuxDataArray.Construct(&self->Mounts, EnbAuxDataNames.Mounts, 20, EnbShipMount.None);
        EnbAuxDataArray.ConstructStrings(&self->MountBoneNames, EnbAuxDataNames.MountBoneNames, 20, EnbInternedText.Empty);
        EnbAuxDataValue<int>.Construct(&self->FutureWeapons, EnbAuxDataNames.FutureWeapons, 0);
        EnbAuxDataValue<int>.Construct(&self->FutureDevices, EnbAuxDataNames.FutureDevices, 0);
        EnbAuxDataArray.ConstructObjects<EnbItemAuxData>(&self->Cargo, EnbAuxDataNames.Cargo, 40, &EnbItemAuxData.Construct);
        EnbAuxDataArray.ConstructObjects<EnbEquippedItemAuxData>(&self->Equipped, EnbAuxDataNames.Equipped, 20, &EnbEquippedItemAuxData.Construct);
        EnbAuxDataArray.ConstructObjects<EnbItemAuxData>(&self->Ammo, EnbAuxDataNames.Ammo, 20, &EnbItemAuxData.Construct);
        EnbAuxDataArray.ConstructObjects<EnbItemAuxData>(&self->Hull, EnbAuxDataNames.Hull, 1, &EnbItemAuxData.Construct);
        EnbAuxDataArray.ConstructObjects<EnbItemAuxData>(&self->PlayerTrade, EnbAuxDataNames.PlayerTrade, 6, &EnbItemAuxData.Construct);
        self->Object.Register(&self->CargoSpace.Property);
        self->Object.Register(&self->EquipMountModel.Property);
        self->Object.Register(&self->Mounts.Property);
        self->Object.Register(&self->MountBoneNames.Property);
        self->Object.Register(&self->FutureWeapons.Property);
        self->Object.Register(&self->FutureDevices.Property);
        self->Object.Register(&self->Cargo.Property);
        self->Object.Register(&self->Equipped.Property);
        self->Object.Register(&self->Ammo.Property);
        self->Object.Register(&self->Hull.Property);
        self->Object.Register(&self->PlayerTrade.Property);
    }
}

/// <summary>An item that is mounted: the item and what it does. Vtable 00B01734, 0xA58 bytes, constructor 00702240.</summary>
public unsafe struct EnbEquippedItemAuxData
{
    /// <summary>+0: the item.</summary>
    public EnbItemAuxData Item;
    /// <summary>+0x5F8</summary>
    public EnbAuxDataTime ReadyTime;
    /// <summary>+0x688</summary>
    public EnbAuxDataValue<float> TargetRange;
    /// <summary>+0x710</summary>
    public EnbAuxDataValue<EnbItemState> ItemState;
    /// <summary>+0x798</summary>
    public EnbItemEffectsAuxData Effects;

    /// <summary>The constructor.</summary>
    public static void Construct(EnbEquippedItemAuxData* self, byte* name)
    {
        EnbItemAuxData.Construct(&self->Item, name);
        EnbAuxDataTime.Construct(&self->ReadyTime, EnbAuxDataNames.ReadyTime, 0);
        EnbAuxDataValue<float>.Construct(&self->TargetRange, EnbAuxDataNames.TargetRange, 0f);
        EnbAuxDataValue<EnbItemState>.Construct(&self->ItemState, EnbAuxDataNames.ItemState, default);
        EnbItemEffectsAuxData.Construct(&self->Effects, EnbAuxDataNames.Effects);
        self->Item.Object.Register(&self->ReadyTime.Property);
        self->Item.Object.Register(&self->TargetRange.Property);
        self->Item.Object.Register(&self->ItemState.Property);
        self->Item.Object.Register(&self->Effects.Object.Property);
    }
}

/// <summary>The use of a mounted item. Vtable 00B01790, a part of its owner's block, constructor 00702240.</summary>
public unsafe struct EnbItemEffectsAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0x9C</summary>
    public EnbAuxDataValue<float> Range;
    /// <summary>+0x124</summary>
    public EnbAuxDataValue<EnbAbilityUsage> Usage;
    /// <summary>+0x1AC</summary>
    public EnbAuxDataValue<EnbAbilityTargets> Targets;
    /// <summary>+0x234</summary>
    public EnbAuxDataValue<EnbAbilityValidity> Validity;

    /// <summary>The constructor.</summary>
    public static void Construct(EnbItemEffectsAuxData* self, byte* name)
    {
        EnbAuxDataObject.ConstructPart(&self->Object, name);
        EnbAuxDataValue<float>.Construct(&self->Range, EnbAuxDataNames.Range, 0f);
        EnbAuxDataValue<EnbAbilityUsage>.Construct(&self->Usage, EnbAuxDataNames.Usage, default);
        EnbAuxDataValue<EnbAbilityTargets>.Construct(&self->Targets, EnbAuxDataNames.Targets, default);
        EnbAuxDataValue<EnbAbilityValidity>.Construct(&self->Validity, EnbAuxDataNames.Validity, (EnbAbilityValidity)0x100);
        self->Object.Register(&self->Range.Property);
        self->Object.Register(&self->Usage.Property);
        self->Object.Register(&self->Targets.Property);
        self->Object.Register(&self->Validity.Property);
    }
}

/// <summary>The parts a ship's model is built of. Vtable 00B00B68, a part of its owner's block, constructor 006F66E0.</summary>
public unsafe struct EnbLegosAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0x9C</summary>
    public EnbAuxDataValue<float> Scale;
    /// <summary>+0x124, 18 of EnbAttachmentAuxData</summary>
    public EnbAuxDataObject Attachments;

    /// <summary>The constructor.</summary>
    public static void Construct(EnbLegosAuxData* self, byte* name)
    {
        EnbAuxDataObject.ConstructPart(&self->Object, name);
        EnbAuxDataValue<float>.Construct(&self->Scale, EnbAuxDataNames.Scale, 1f);
        EnbAuxDataArray.ConstructObjects<EnbAttachmentAuxData>(&self->Attachments, EnbAuxDataNames.Attachments, 18, &EnbAttachmentAuxData.Construct);
        self->Object.Register(&self->Scale.Property);
        self->Object.Register(&self->Attachments.Property);
    }
}

/// <summary>A part on a bone of the ship's model. Vtable 00B01680, 0x2BC bytes, constructor 007014B0.</summary>
public unsafe struct EnbAttachmentAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0x9C</summary>
    public EnbAuxDataString BoneName;
    /// <summary>+0x124</summary>
    public EnbAuxDataValue<int> Type;
    /// <summary>+0x1AC</summary>
    public EnbAuxDataValue<int> Assets;
    /// <summary>+0x234</summary>
    public EnbAuxDataString Data;

    /// <summary>The constructor.</summary>
    public static void Construct(EnbAttachmentAuxData* self, byte* name)
    {
        EnbAuxDataObject.ConstructPart(&self->Object, name);
        EnbAuxDataString.Construct(&self->BoneName, EnbAuxDataNames.BoneName, EnbInternedText.Empty);
        EnbAuxDataValue<int>.Construct(&self->Type, EnbAuxDataNames.Type, 0);
        EnbAuxDataValue<int>.Construct(&self->Assets, EnbAuxDataNames.Assets, 0);
        EnbAuxDataString.Construct(&self->Data, EnbAuxDataNames.Data, EnbInternedText.Empty);
        self->Object.Register(&self->BoneName.Property);
        self->Object.Register(&self->Type.Property);
        self->Object.Register(&self->Assets.Property);
        self->Object.Register(&self->Data.Property);
    }
}

/// <summary>A buff. Vtable 00B01E60, 0x368 bytes, constructor 00707040.</summary>
public unsafe struct EnbBuffAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0x9C</summary>
    public EnbAuxDataString BuffType;
    /// <summary>+0x124</summary>
    public EnbAuxDataString ScrubTypeName;
    /// <summary>+0x1AC</summary>
    public EnbAuxDataValue<byte> IsPermanent;
    /// <summary>+0x238</summary>
    public EnbAuxDataTime BuffRemovalTime;
    /// <summary>+0x2C8, 5 of EnbBuffElementAuxData</summary>
    public EnbAuxDataObject Elements;

    /// <summary>The constructor.</summary>
    public static void Construct(EnbBuffAuxData* self, byte* name)
    {
        EnbAuxDataObject.ConstructPart(&self->Object, name);
        EnbAuxDataString.Construct(&self->BuffType, EnbAuxDataNames.BuffType, EnbInternedText.Empty);
        EnbAuxDataString.Construct(&self->ScrubTypeName, EnbAuxDataNames.ScrubTypeName, EnbInternedText.Empty);
        EnbAuxDataValue<byte>.Construct(&self->IsPermanent, EnbAuxDataNames.IsPermanent, 0);
        EnbAuxDataTime.Construct(&self->BuffRemovalTime, EnbAuxDataNames.BuffRemovalTime, 0);
        EnbAuxDataArray.ConstructObjects<EnbBuffElementAuxData>(&self->Elements, EnbAuxDataNames.Elements, 5, &EnbBuffElementAuxData.Construct);
        self->Object.Register(&self->BuffType.Property);
        self->Object.Register(&self->ScrubTypeName.Property);
        self->Object.Register(&self->IsPermanent.Property);
        self->Object.Register(&self->BuffRemovalTime.Property);
        self->Object.Register(&self->Elements.Property);
    }
}

/// <summary>One effect of a buff. Vtable 00B01F74, 0x350 bytes, constructor 00707430.</summary>
public unsafe struct EnbBuffElementAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0x9C</summary>
    public EnbAuxDataString SourceEntity;
    /// <summary>+0x124</summary>
    public EnbAuxDataString SourceObject;
    /// <summary>+0x1AC</summary>
    public EnbAuxDataValue<int> Magnitude;
    /// <summary>+0x234</summary>
    public EnbAuxDataValue<byte> IsActive;
    /// <summary>+0x2C0</summary>
    public EnbAuxDataTime ExpirationTime;

    /// <summary>The constructor.</summary>
    public static void Construct(EnbBuffElementAuxData* self, byte* name)
    {
        EnbAuxDataObject.ConstructPart(&self->Object, name);
        EnbAuxDataString.Construct(&self->SourceEntity, EnbAuxDataNames.SourceEntity, EnbInternedText.Empty);
        EnbAuxDataString.Construct(&self->SourceObject, EnbAuxDataNames.SourceObject, EnbInternedText.Empty);
        EnbAuxDataValue<int>.Construct(&self->Magnitude, EnbAuxDataNames.Magnitude, 0);
        EnbAuxDataValue<byte>.Construct(&self->IsActive, EnbAuxDataNames.IsActive, 0);
        EnbAuxDataTime.Construct(&self->ExpirationTime, EnbAuxDataNames.ExpirationTime, 0);
        self->Object.Register(&self->SourceEntity.Property);
        self->Object.Register(&self->SourceObject.Property);
        self->Object.Register(&self->Magnitude.Property);
        self->Object.Register(&self->IsActive.Property);
        self->Object.Register(&self->ExpirationTime.Property);
    }
}

/// <summary>A ship's numbers: BaseStats and CurrentStats. Vtable 00B00AB0, a part of its owner's block, constructor 006F66E0.</summary>
public unsafe struct EnbShipStatsAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0x9C</summary>
    public EnbAuxDataValue<int> Defense;
    /// <summary>+0x124</summary>
    public EnbAuxDataValue<int> MissileDefense;
    /// <summary>+0x1AC</summary>
    public EnbAuxDataValue<int> Speed;
    /// <summary>+0x234</summary>
    public EnbAuxDataValue<int> WarpSpeed;
    /// <summary>+0x2BC</summary>
    public EnbAuxDataValue<int> WarpPowerLevel;
    /// <summary>+0x344</summary>
    public EnbAuxDataValue<int> TurnRate;
    /// <summary>+0x3CC</summary>
    public EnbAuxDataValue<int> ScanRange;
    /// <summary>+0x454</summary>
    public EnbAuxDataValue<int> Visibility;
    /// <summary>+0x4DC</summary>
    public EnbAuxDataValue<int> ResistImpact;
    /// <summary>+0x564</summary>
    public EnbAuxDataValue<int> ResistExplosive;
    /// <summary>+0x5EC</summary>
    public EnbAuxDataValue<int> ResistPlasma;
    /// <summary>+0x674</summary>
    public EnbAuxDataValue<int> ResistEnergy;
    /// <summary>+0x6FC</summary>
    public EnbAuxDataValue<int> ResistEMP;
    /// <summary>+0x784</summary>
    public EnbAuxDataValue<int> ResistChemical;
    /// <summary>+0x80C</summary>
    public EnbAuxDataValue<int> ResistPsionic;

    /// <summary>The constructor.</summary>
    public static void Construct(EnbShipStatsAuxData* self, byte* name)
    {
        EnbAuxDataObject.ConstructPart(&self->Object, name);
        EnbAuxDataValue<int>.Construct(&self->Defense, EnbAuxDataNames.Defense, 0);
        EnbAuxDataValue<int>.Construct(&self->MissileDefense, EnbAuxDataNames.MissileDefense, 0);
        EnbAuxDataValue<int>.Construct(&self->Speed, EnbAuxDataNames.Speed, 0);
        EnbAuxDataValue<int>.Construct(&self->WarpSpeed, EnbAuxDataNames.WarpSpeed, 0);
        EnbAuxDataValue<int>.Construct(&self->WarpPowerLevel, EnbAuxDataNames.WarpPowerLevel, 0);
        EnbAuxDataValue<int>.Construct(&self->TurnRate, EnbAuxDataNames.TurnRate, 0);
        EnbAuxDataValue<int>.Construct(&self->ScanRange, EnbAuxDataNames.ScanRange, 0);
        EnbAuxDataValue<int>.Construct(&self->Visibility, EnbAuxDataNames.Visibility, 0);
        EnbAuxDataValue<int>.Construct(&self->ResistImpact, EnbAuxDataNames.ResistImpact, 0);
        EnbAuxDataValue<int>.Construct(&self->ResistExplosive, EnbAuxDataNames.ResistExplosive, 0);
        EnbAuxDataValue<int>.Construct(&self->ResistPlasma, EnbAuxDataNames.ResistPlasma, 0);
        EnbAuxDataValue<int>.Construct(&self->ResistEnergy, EnbAuxDataNames.ResistEnergy, 0);
        EnbAuxDataValue<int>.Construct(&self->ResistEMP, EnbAuxDataNames.ResistEMP, 0);
        EnbAuxDataValue<int>.Construct(&self->ResistChemical, EnbAuxDataNames.ResistChemical, 0);
        EnbAuxDataValue<int>.Construct(&self->ResistPsionic, EnbAuxDataNames.ResistPsionic, 0);
        self->Object.Register(&self->Defense.Property);
        self->Object.Register(&self->MissileDefense.Property);
        self->Object.Register(&self->Speed.Property);
        self->Object.Register(&self->WarpSpeed.Property);
        self->Object.Register(&self->WarpPowerLevel.Property);
        self->Object.Register(&self->TurnRate.Property);
        self->Object.Register(&self->ScanRange.Property);
        self->Object.Register(&self->Visibility.Property);
        self->Object.Register(&self->ResistImpact.Property);
        self->Object.Register(&self->ResistExplosive.Property);
        self->Object.Register(&self->ResistPlasma.Property);
        self->Object.Register(&self->ResistEnergy.Property);
        self->Object.Register(&self->ResistEMP.Property);
        self->Object.Register(&self->ResistChemical.Property);
        self->Object.Register(&self->ResistPsionic.Property);
    }
}
