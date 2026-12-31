using EnbNext.RetailMath;

namespace EnbNext.Net7.Retail;

// The fields, their order, the order they are made and registered in and their first values are those retail's own constructors gave when they were
// run. The offsets are retail's.

/// <summary>The local player's own data (client +0x12C0); its root is named "Hull" too. Vtable 00B03360, 0x1AB8 bytes, constructor 00752510.</summary>
public unsafe struct EnbLocalPlayerAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0xB0</summary>
    public EnbAuxDataUInt64 Money;
    /// <summary>+0x140</summary>
    public EnbAuxDataValue<int> XPDebt;
    /// <summary>+0x1C8, 96 of EnbItemAuxData</summary>
    public EnbAuxDataObject SecureInventory;
    /// <summary>+0x264, 128 of EnbItemAuxData</summary>
    public EnbAuxDataObject VendorInventory;
    /// <summary>+0x300, 1 of EnbItemAuxData</summary>
    public EnbAuxDataObject RewardInventory;
    /// <summary>+0x39C, 8 of EnbItemAuxData</summary>
    public EnbAuxDataObject OverflowInventory;
    /// <summary>+0x438</summary>
    public EnbRpgInfoAuxData RPGInfo;
    /// <summary>+0xD90</summary>
    public EnbAuxDataString CommunityEventFlags;
    /// <summary>+0xE18</summary>
    public EnbAuxDataValue<int> MusicID;
    /// <summary>+0xEA0, 12 of EnbMissionAuxData</summary>
    public EnbAuxDataObject Missions;
    /// <summary>+0xF3C</summary>
    public EnbReputationAuxData Reputation;
    /// <summary>+0x10FC</summary>
    public EnbAuxDataValue<int> PIPAvatarID;
    /// <summary>+0x1184</summary>
    public EnbAuxDataString RegistrationStarbase;
    /// <summary>+0x120C</summary>
    public EnbAuxDataString RegistrationStarbaseSector;
    /// <summary>+0x1294</summary>
    public EnbAuxDataString SectorName;
    /// <summary>+0x131C</summary>
    public EnbAuxDataValue<int> SectorNum;
    /// <summary>+0x13A4</summary>
    public EnbAuxDataValue<int> ClientSendUITriggers;
    /// <summary>+0x142C</summary>
    public EnbGroupInfoAuxData GroupInfo;

    /// <summary>The constructor, and the tree finished as a container is (004A40B0).</summary>
    public static void Construct(EnbLocalPlayerAuxData* self, uint objectId)
    {
        EnbAuxDataContainer.Construct(&self->Object, objectId);
        EnbAuxDataUInt64.Construct(&self->Money, EnbAuxDataNames.Money, 0);
        EnbAuxDataValue<int>.Construct(&self->XPDebt, EnbAuxDataNames.XPDebt, 0);
        EnbAuxDataArray.ConstructObjects<EnbItemAuxData>(&self->SecureInventory, EnbAuxDataNames.SecureInventory, 96, &EnbItemAuxData.Construct);
        EnbAuxDataArray.ConstructObjects<EnbItemAuxData>(&self->VendorInventory, EnbAuxDataNames.VendorInventory, 128, &EnbItemAuxData.Construct);
        EnbAuxDataArray.ConstructObjects<EnbItemAuxData>(&self->RewardInventory, EnbAuxDataNames.RewardInventory, 1, &EnbItemAuxData.Construct);
        EnbAuxDataArray.ConstructObjects<EnbItemAuxData>(&self->OverflowInventory, EnbAuxDataNames.OverflowInventory, 8, &EnbItemAuxData.Construct);
        EnbRpgInfoAuxData.Construct(&self->RPGInfo, EnbAuxDataNames.RPGInfo);
        EnbAuxDataString.Construct(&self->CommunityEventFlags, EnbAuxDataNames.CommunityEventFlags, EnbInternedText.Empty);
        EnbAuxDataValue<int>.Construct(&self->MusicID, EnbAuxDataNames.MusicID, -1);
        EnbAuxDataArray.ConstructObjects<EnbMissionAuxData>(&self->Missions, EnbAuxDataNames.Missions, 12, &EnbMissionAuxData.Construct);
        EnbReputationAuxData.Construct(&self->Reputation, EnbAuxDataNames.Reputation);
        EnbAuxDataValue<int>.Construct(&self->PIPAvatarID, EnbAuxDataNames.PIPAvatarID, -1);
        EnbAuxDataString.Construct(&self->RegistrationStarbase, EnbAuxDataNames.RegistrationStarbase, EnbInternedText.Empty);
        EnbAuxDataString.Construct(&self->RegistrationStarbaseSector, EnbAuxDataNames.RegistrationStarbaseSector, EnbInternedText.Empty);
        EnbAuxDataString.Construct(&self->SectorName, EnbAuxDataNames.SectorName, EnbInternedText.Empty);
        EnbAuxDataValue<int>.Construct(&self->SectorNum, EnbAuxDataNames.SectorNum, 0);
        EnbAuxDataValue<int>.Construct(&self->ClientSendUITriggers, EnbAuxDataNames.ClientSendUITriggers, 0);
        EnbGroupInfoAuxData.Construct(&self->GroupInfo, EnbAuxDataNames.GroupInfo);
        self->Object.Register(&self->Money.Property);
        self->Object.Register(&self->XPDebt.Property);
        self->Object.Register(&self->SecureInventory.Property);
        self->Object.Register(&self->VendorInventory.Property);
        self->Object.Register(&self->RewardInventory.Property);
        self->Object.Register(&self->OverflowInventory.Property);
        self->Object.Register(&self->RPGInfo.Object.Property);
        self->Object.Register(&self->CommunityEventFlags.Property);
        self->Object.Register(&self->MusicID.Property);
        self->Object.Register(&self->Missions.Property);
        self->Object.Register(&self->Reputation.Object.Property);
        self->Object.Register(&self->PIPAvatarID.Property);
        self->Object.Register(&self->RegistrationStarbase.Property);
        self->Object.Register(&self->RegistrationStarbaseSector.Property);
        self->Object.Register(&self->SectorName.Property);
        self->Object.Register(&self->SectorNum.Property);
        self->Object.Register(&self->ClientSendUITriggers.Property);
        self->Object.Register(&self->GroupInfo.Object.Property);
        self->Object.Property.Vt->FinalizeConstruction(&self->Object);
    }
}

/// <summary>The player's levels and skills. Vtable 00B03474, a part of its owner's block, constructor 00752E60.</summary>
public unsafe struct EnbRpgInfoAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0x9C</summary>
    public EnbAuxDataValue<EnbPlayerRace> Race;
    /// <summary>+0x124</summary>
    public EnbAuxDataValue<EnbPlayerProfession> Profession;
    /// <summary>+0x1AC, 64 of EnbSkillAuxData</summary>
    public EnbAuxDataObject Skills;
    /// <summary>+0x248, 170 of EnbSkillAbilityAuxData</summary>
    public EnbAuxDataObject SkillAbilities;
    /// <summary>+0x2E4</summary>
    public EnbAuxDataValue<int> SkillPoints;
    /// <summary>+0x36C</summary>
    public EnbAuxDataValue<int> TotalSkillPoints;
    /// <summary>+0x3F4</summary>
    public EnbAuxDataValue<float> CombatExp;
    /// <summary>+0x47C</summary>
    public EnbAuxDataValue<int> CombatLevel;
    /// <summary>+0x504</summary>
    public EnbAuxDataValue<float> TradeExp;
    /// <summary>+0x58C</summary>
    public EnbAuxDataValue<int> TradeLevel;
    /// <summary>+0x614</summary>
    public EnbAuxDataValue<float> ExploreExp;
    /// <summary>+0x69C</summary>
    public EnbAuxDataValue<int> ExploreLevel;
    /// <summary>+0x724</summary>
    public EnbAuxDataValue<int> HullUpgradeLevel;
    /// <summary>+0x7B0</summary>
    public EnbAuxDataTime SkillPowerupStart;
    /// <summary>+0x840</summary>
    public EnbAuxDataTime SkillPowerupEnd;
    /// <summary>+0x8D0</summary>
    public EnbAuxDataValue<int> SkillPowerupAbilityNumber;

    /// <summary>The constructor.</summary>
    public static void Construct(EnbRpgInfoAuxData* self, byte* name)
    {
        EnbAuxDataObject.ConstructPart(&self->Object, name);
        EnbAuxDataValue<EnbPlayerRace>.Construct(&self->Race, EnbAuxDataNames.Race, default);
        EnbAuxDataValue<EnbPlayerProfession>.Construct(&self->Profession, EnbAuxDataNames.Profession, default);
        EnbAuxDataArray.ConstructObjects<EnbSkillAuxData>(&self->Skills, EnbAuxDataNames.Skills, 64, &EnbSkillAuxData.Construct);
        EnbAuxDataArray.ConstructObjects<EnbSkillAbilityAuxData>(&self->SkillAbilities, EnbAuxDataNames.SkillAbilities, 170, &EnbSkillAbilityAuxData.Construct);
        EnbAuxDataValue<int>.Construct(&self->SkillPoints, EnbAuxDataNames.SkillPoints, 0);
        EnbAuxDataValue<int>.Construct(&self->TotalSkillPoints, EnbAuxDataNames.TotalSkillPoints, 0);
        EnbAuxDataValue<float>.Construct(&self->CombatExp, EnbAuxDataNames.CombatExp, 0f);
        EnbAuxDataValue<int>.Construct(&self->CombatLevel, EnbAuxDataNames.CombatLevel, 0);
        EnbAuxDataValue<float>.Construct(&self->TradeExp, EnbAuxDataNames.TradeExp, 0f);
        EnbAuxDataValue<int>.Construct(&self->TradeLevel, EnbAuxDataNames.TradeLevel, 0);
        EnbAuxDataValue<float>.Construct(&self->ExploreExp, EnbAuxDataNames.ExploreExp, 0f);
        EnbAuxDataValue<int>.Construct(&self->ExploreLevel, EnbAuxDataNames.ExploreLevel, 0);
        EnbAuxDataValue<int>.Construct(&self->HullUpgradeLevel, EnbAuxDataNames.HullUpgradeLevel, 0);
        EnbAuxDataTime.Construct(&self->SkillPowerupStart, EnbAuxDataNames.SkillPowerupStart, 0);
        EnbAuxDataTime.Construct(&self->SkillPowerupEnd, EnbAuxDataNames.SkillPowerupEnd, 0);
        EnbAuxDataValue<int>.Construct(&self->SkillPowerupAbilityNumber, EnbAuxDataNames.SkillPowerupAbilityNumber, 0);
        self->Object.Register(&self->Race.Property);
        self->Object.Register(&self->Profession.Property);
        self->Object.Register(&self->Skills.Property);
        self->Object.Register(&self->SkillAbilities.Property);
        self->Object.Register(&self->SkillPoints.Property);
        self->Object.Register(&self->TotalSkillPoints.Property);
        self->Object.Register(&self->CombatExp.Property);
        self->Object.Register(&self->CombatLevel.Property);
        self->Object.Register(&self->TradeExp.Property);
        self->Object.Register(&self->TradeLevel.Property);
        self->Object.Register(&self->ExploreExp.Property);
        self->Object.Register(&self->ExploreLevel.Property);
        self->Object.Register(&self->HullUpgradeLevel.Property);
        self->Object.Register(&self->SkillPowerupStart.Property);
        self->Object.Register(&self->SkillPowerupEnd.Property);
        self->Object.Register(&self->SkillPowerupAbilityNumber.Property);
    }
}

/// <summary>A skill. Vtable 00B03638, 0x470 bytes, constructor 00753520.</summary>
public unsafe struct EnbSkillAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0x9C</summary>
    public EnbAuxDataValue<int> Level;
    /// <summary>+0x124</summary>
    public EnbAuxDataValue<int> RecycleTime;
    /// <summary>+0x1B0</summary>
    public EnbAuxDataTime LastActivation;
    /// <summary>+0x240</summary>
    public EnbAuxDataValue<EnbSkillAvailability> Availability;
    /// <summary>+0x2D4</summary>
    public EnbAuxDataValue<int> QuestOnlyLevels;
    /// <summary>+0x35C</summary>
    public EnbAuxDataValue<int> MaxSkillLevels;
    /// <summary>+0x3E4</summary>
    public EnbAuxDataString Affiliations;

    /// <summary>The constructor.</summary>
    public static void Construct(EnbSkillAuxData* self, byte* name)
    {
        EnbAuxDataObject.ConstructPart(&self->Object, name);
        EnbAuxDataValue<int>.Construct(&self->Level, EnbAuxDataNames.Level, 0);
        EnbAuxDataValue<int>.Construct(&self->RecycleTime, EnbAuxDataNames.RecycleTime, 0);
        EnbAuxDataTime.Construct(&self->LastActivation, EnbAuxDataNames.LastActivation, 0);
        EnbAuxDataValue<EnbSkillAvailability>.Construct(&self->Availability, EnbAuxDataNames.Availability, default);
        EnbAuxDataValue<int>.Construct(&self->QuestOnlyLevels, EnbAuxDataNames.QuestOnlyLevels, 0);
        EnbAuxDataValue<int>.Construct(&self->MaxSkillLevels, EnbAuxDataNames.MaxSkillLevels, 0);
        EnbAuxDataString.Construct(&self->Affiliations, EnbAuxDataNames.Affiliations, EnbInternedText.Empty);
        self->Object.Register(&self->Level.Property);
        self->Object.Register(&self->RecycleTime.Property);
        self->Object.Register(&self->LastActivation.Property);
        self->Object.Register(&self->Availability.Property);
        self->Object.Register(&self->QuestOnlyLevels.Property);
        self->Object.Register(&self->MaxSkillLevels.Property);
        self->Object.Register(&self->Affiliations.Property);
    }
}

/// <summary>An ability of a skill. Vtable 00B036EC, 0x454 bytes, constructor 007538B0.</summary>
public unsafe struct EnbSkillAbilityAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0x9C</summary>
    public EnbAuxDataValue<byte> HasAbility;
    /// <summary>+0x124</summary>
    public EnbAuxDataValue<EnbAbilityUsage> Usage;
    /// <summary>+0x1AC</summary>
    public EnbAuxDataValue<EnbAbilityTargets> Targets;
    /// <summary>+0x234</summary>
    public EnbAuxDataValue<int> Range;
    /// <summary>+0x2BC</summary>
    public EnbAuxDataValue<int> Radius;
    /// <summary>+0x344</summary>
    public EnbAuxDataValue<EnbAbilityValidity> Validity;
    /// <summary>+0x3CC</summary>
    public EnbAuxDataValue<byte> CanBeUsedWhileIncapacitated;

    /// <summary>The constructor.</summary>
    public static void Construct(EnbSkillAbilityAuxData* self, byte* name)
    {
        EnbAuxDataObject.ConstructPart(&self->Object, name);
        EnbAuxDataValue<byte>.Construct(&self->HasAbility, EnbAuxDataNames.HasAbility, 0);
        EnbAuxDataValue<EnbAbilityUsage>.Construct(&self->Usage, EnbAuxDataNames.Usage, default);
        EnbAuxDataValue<EnbAbilityTargets>.Construct(&self->Targets, EnbAuxDataNames.Targets, default);
        EnbAuxDataValue<int>.Construct(&self->Range, EnbAuxDataNames.Range, 0);
        EnbAuxDataValue<int>.Construct(&self->Radius, EnbAuxDataNames.Radius, 0);
        EnbAuxDataValue<EnbAbilityValidity>.Construct(&self->Validity, EnbAuxDataNames.Validity, default);
        EnbAuxDataValue<byte>.Construct(&self->CanBeUsedWhileIncapacitated, EnbAuxDataNames.CanBeUsedWhileIncapacitated, 0);
        self->Object.Register(&self->HasAbility.Property);
        self->Object.Register(&self->Usage.Property);
        self->Object.Register(&self->Targets.Property);
        self->Object.Register(&self->Range.Property);
        self->Object.Register(&self->Radius.Property);
        self->Object.Register(&self->Validity.Property);
        self->Object.Register(&self->CanBeUsedWhileIncapacitated.Property);
    }
}

/// <summary>A mission. Vtable 00B03748, 0xAE0 bytes, constructor 00753DF0.</summary>
public unsafe struct EnbMissionAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0x9C</summary>
    public EnbAuxDataValue<int> ID;
    /// <summary>+0x124</summary>
    public EnbAuxDataString Name;
    /// <summary>+0x1AC</summary>
    public EnbAuxDataString Summary;
    /// <summary>+0x234</summary>
    public EnbAuxDataString Reward;
    /// <summary>+0x2BC</summary>
    public EnbAuxDataString FailureConsequence;
    /// <summary>+0x344</summary>
    public EnbAuxDataString IssuingFaction;
    /// <summary>+0x3CC</summary>
    public EnbAuxDataValue<byte> IsTimed;
    /// <summary>+0x458</summary>
    public EnbAuxDataTime ExpirationTime;
    /// <summary>+0x4E8</summary>
    public EnbAuxDataValue<int> StartTime;
    /// <summary>+0x570</summary>
    public EnbAuxDataValue<byte> IsForfeitable;
    /// <summary>+0x5F8</summary>
    public EnbAuxDataValue<byte> IsComplete;
    /// <summary>+0x680</summary>
    public EnbAuxDataValue<byte> IsFailed;
    /// <summary>+0x708</summary>
    public EnbAuxDataValue<byte> IsExpired;
    /// <summary>+0x790</summary>
    public EnbAuxDataValue<byte> IsFullyVisible;
    /// <summary>+0x818</summary>
    public EnbAuxDataValue<int> StageCount;
    /// <summary>+0x8A0</summary>
    public EnbAuxDataValue<int> Stage;
    /// <summary>+0x928, 20 of EnbMissionStageAuxData</summary>
    public EnbAuxDataObject Stages;
    /// <summary>+0x9C8</summary>
    public EnbAuxDataTime StageExpirationTime;
    /// <summary>+0xA58</summary>
    public EnbAuxDataValue<byte> HasGivenNewMissionMessage;

    /// <summary>The constructor.</summary>
    public static void Construct(EnbMissionAuxData* self, byte* name)
    {
        EnbAuxDataObject.ConstructPart(&self->Object, name);
        EnbAuxDataValue<int>.Construct(&self->ID, EnbAuxDataNames.ID, -1);
        EnbAuxDataString.Construct(&self->Name, EnbAuxDataNames.Name, EnbInternedText.Empty);
        EnbAuxDataString.Construct(&self->Summary, EnbAuxDataNames.Summary, EnbInternedText.Empty);
        EnbAuxDataString.Construct(&self->Reward, EnbAuxDataNames.Reward, EnbInternedText.Empty);
        EnbAuxDataString.Construct(&self->FailureConsequence, EnbAuxDataNames.FailureConsequence, EnbInternedText.Empty);
        EnbAuxDataString.Construct(&self->IssuingFaction, EnbAuxDataNames.IssuingFaction, EnbInternedText.Empty);
        EnbAuxDataValue<byte>.Construct(&self->IsTimed, EnbAuxDataNames.IsTimed, 1);
        EnbAuxDataTime.Construct(&self->ExpirationTime, EnbAuxDataNames.ExpirationTime, 0);
        EnbAuxDataValue<int>.Construct(&self->StartTime, EnbAuxDataNames.StartTime, 0);
        EnbAuxDataValue<byte>.Construct(&self->IsForfeitable, EnbAuxDataNames.IsForfeitable, 1);
        EnbAuxDataValue<byte>.Construct(&self->IsComplete, EnbAuxDataNames.IsComplete, 0);
        EnbAuxDataValue<byte>.Construct(&self->IsFailed, EnbAuxDataNames.IsFailed, 0);
        EnbAuxDataValue<byte>.Construct(&self->IsExpired, EnbAuxDataNames.IsExpired, 0);
        EnbAuxDataValue<byte>.Construct(&self->IsFullyVisible, EnbAuxDataNames.IsFullyVisible, 0);
        EnbAuxDataValue<int>.Construct(&self->StageCount, EnbAuxDataNames.StageCount, 1);
        EnbAuxDataValue<int>.Construct(&self->Stage, EnbAuxDataNames.Stage, 1);
        EnbAuxDataArray.ConstructObjects<EnbMissionStageAuxData>(&self->Stages, EnbAuxDataNames.Stages, 20, &EnbMissionStageAuxData.Construct);
        EnbAuxDataTime.Construct(&self->StageExpirationTime, EnbAuxDataNames.StageExpirationTime, 0);
        EnbAuxDataValue<byte>.Construct(&self->HasGivenNewMissionMessage, EnbAuxDataNames.HasGivenNewMissionMessage, 0);
        self->Object.Register(&self->ID.Property);
        self->Object.Register(&self->Name.Property);
        self->Object.Register(&self->Summary.Property);
        self->Object.Register(&self->Reward.Property);
        self->Object.Register(&self->FailureConsequence.Property);
        self->Object.Register(&self->IssuingFaction.Property);
        self->Object.Register(&self->IsTimed.Property);
        self->Object.Register(&self->ExpirationTime.Property);
        self->Object.Register(&self->StartTime.Property);
        self->Object.Register(&self->IsForfeitable.Property);
        self->Object.Register(&self->IsComplete.Property);
        self->Object.Register(&self->IsFailed.Property);
        self->Object.Register(&self->IsExpired.Property);
        self->Object.Register(&self->IsFullyVisible.Property);
        self->Object.Register(&self->StageCount.Property);
        self->Object.Register(&self->Stage.Property);
        self->Object.Register(&self->Stages.Property);
        self->Object.Register(&self->StageExpirationTime.Property);
        self->Object.Register(&self->HasGivenNewMissionMessage.Property);
    }
}

/// <summary>A stage of a mission. Vtable 00B037A4, 0x1AC bytes, constructor 00753DF0.</summary>
public unsafe struct EnbMissionStageAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0x9C</summary>
    public EnbAuxDataString Text;
    /// <summary>+0x124</summary>
    public EnbAuxDataValue<byte> IsTimed;

    /// <summary>The constructor.</summary>
    public static void Construct(EnbMissionStageAuxData* self, byte* name)
    {
        EnbAuxDataObject.ConstructPart(&self->Object, name);
        EnbAuxDataString.Construct(&self->Text, EnbAuxDataNames.Text, EnbInternedText.Empty);
        EnbAuxDataValue<byte>.Construct(&self->IsTimed, EnbAuxDataNames.IsTimed, 0);
        self->Object.Register(&self->Text.Property);
        self->Object.Register(&self->IsTimed.Property);
    }
}

/// <summary>What the factions think of the player. Vtable 00B033BC, a part of its owner's block, constructor 00752510.</summary>
public unsafe struct EnbReputationAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0x9C, 32 of EnbFactionAuxData</summary>
    public EnbAuxDataObject Faction;
    /// <summary>+0x138</summary>
    public EnbAuxDataString Affiliation;

    /// <summary>The constructor.</summary>
    public static void Construct(EnbReputationAuxData* self, byte* name)
    {
        EnbAuxDataObject.ConstructPart(&self->Object, name);
        EnbAuxDataArray.ConstructObjects<EnbFactionAuxData>(&self->Faction, EnbAuxDataNames.Faction, 32, &EnbFactionAuxData.Construct);
        EnbAuxDataString.Construct(&self->Affiliation, EnbAuxDataNames.Affiliation, EnbInternedText.Empty);
        self->Object.Register(&self->Faction.Property);
        self->Object.Register(&self->Affiliation.Property);
    }
}

/// <summary>A faction. Vtable 00B03B14, 0x234 bytes, constructor 00758210.</summary>
public unsafe struct EnbFactionAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0x9C</summary>
    public EnbAuxDataString Name;
    /// <summary>+0x124</summary>
    public EnbAuxDataValue<float> Reaction;
    /// <summary>+0x1AC</summary>
    public EnbAuxDataValue<int> Order;

    /// <summary>The constructor.</summary>
    public static void Construct(EnbFactionAuxData* self, byte* name)
    {
        EnbAuxDataObject.ConstructPart(&self->Object, name);
        EnbAuxDataString.Construct(&self->Name, EnbAuxDataNames.Name, EnbInternedText.Empty);
        EnbAuxDataValue<float>.Construct(&self->Reaction, EnbAuxDataNames.Reaction, 0f);
        EnbAuxDataValue<int>.Construct(&self->Order, EnbAuxDataNames.Order, 0);
        self->Object.Register(&self->Name.Property);
        self->Object.Register(&self->Reaction.Property);
        self->Object.Register(&self->Order.Property);
    }
}

/// <summary>The player's group. Vtable 00B038B8, a part of its owner's block, constructor 007548D0.</summary>
public unsafe struct EnbGroupInfoAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0x9C</summary>
    public EnbAuxDataValue<byte> IsGroupLeader;
    /// <summary>+0x124</summary>
    public EnbAuxDataValue<byte> LookingForGroup;
    /// <summary>+0x1AC</summary>
    public EnbAuxDataValue<byte> AllowGroupInvite;
    /// <summary>+0x234</summary>
    public EnbAuxDataValue<byte> ShowNonCombatActivities;
    /// <summary>+0x2BC</summary>
    public EnbAuxDataValue<byte> ForceAutoSplit;
    /// <summary>+0x344</summary>
    public EnbAuxDataValue<byte> RestrictedLootingRights;
    /// <summary>+0x3CC</summary>
    public EnbAuxDataValue<byte> AutoReleaseLootingRestrictions;
    /// <summary>+0x454</summary>
    public EnbAuxDataString FormationName;
    /// <summary>+0x4DC</summary>
    public EnbAuxDataValue<EnbGroupFormation> Formation;
    /// <summary>+0x564</summary>
    public EnbAuxDataValue<int> Position;
    /// <summary>+0x5EC, 5 of EnbGroupMemberAuxData</summary>
    public EnbAuxDataObject Members;

    /// <summary>The constructor.</summary>
    public static void Construct(EnbGroupInfoAuxData* self, byte* name)
    {
        EnbAuxDataObject.ConstructPart(&self->Object, name);
        EnbAuxDataValue<byte>.Construct(&self->IsGroupLeader, EnbAuxDataNames.IsGroupLeader, 0);
        EnbAuxDataValue<byte>.Construct(&self->LookingForGroup, EnbAuxDataNames.LookingForGroup, 1);
        EnbAuxDataValue<byte>.Construct(&self->AllowGroupInvite, EnbAuxDataNames.AllowGroupInvite, 1);
        EnbAuxDataValue<byte>.Construct(&self->ShowNonCombatActivities, EnbAuxDataNames.ShowNonCombatActivities, 1);
        EnbAuxDataValue<byte>.Construct(&self->ForceAutoSplit, EnbAuxDataNames.ForceAutoSplit, 1);
        EnbAuxDataValue<byte>.Construct(&self->RestrictedLootingRights, EnbAuxDataNames.RestrictedLootingRights, 1);
        EnbAuxDataValue<byte>.Construct(&self->AutoReleaseLootingRestrictions, EnbAuxDataNames.AutoReleaseLootingRestrictions, 1);
        EnbAuxDataString.Construct(&self->FormationName, EnbAuxDataNames.FormationName, EnbInternedText.Empty);
        EnbAuxDataValue<EnbGroupFormation>.Construct(&self->Formation, EnbAuxDataNames.Formation, default);
        EnbAuxDataValue<int>.Construct(&self->Position, EnbAuxDataNames.Position, -1);
        EnbAuxDataArray.ConstructObjects<EnbGroupMemberAuxData>(&self->Members, EnbAuxDataNames.Members, 5, &EnbGroupMemberAuxData.Construct);
        self->Object.Register(&self->IsGroupLeader.Property);
        self->Object.Register(&self->LookingForGroup.Property);
        self->Object.Register(&self->AllowGroupInvite.Property);
        self->Object.Register(&self->ShowNonCombatActivities.Property);
        self->Object.Register(&self->ForceAutoSplit.Property);
        self->Object.Register(&self->RestrictedLootingRights.Property);
        self->Object.Register(&self->AutoReleaseLootingRestrictions.Property);
        self->Object.Register(&self->FormationName.Property);
        self->Object.Register(&self->Formation.Property);
        self->Object.Register(&self->Position.Property);
        self->Object.Register(&self->Members.Property);
    }
}

/// <summary>A member of the group. Vtable 00B039C8, 0x2BC bytes, constructor 00754DB0.</summary>
public unsafe struct EnbGroupMemberAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0x9C</summary>
    public EnbAuxDataString Name;
    /// <summary>+0x124</summary>
    public EnbAuxDataValue<int> GameID;
    /// <summary>+0x1AC</summary>
    public EnbAuxDataValue<EnbGroupFormation> Formation;
    /// <summary>+0x234</summary>
    public EnbAuxDataValue<int> Position;

    /// <summary>The constructor.</summary>
    public static void Construct(EnbGroupMemberAuxData* self, byte* name)
    {
        EnbAuxDataObject.ConstructPart(&self->Object, name);
        EnbAuxDataString.Construct(&self->Name, EnbAuxDataNames.Name, EnbInternedText.Empty);
        EnbAuxDataValue<int>.Construct(&self->GameID, EnbAuxDataNames.GameID, 0);
        EnbAuxDataValue<EnbGroupFormation>.Construct(&self->Formation, EnbAuxDataNames.Formation, default);
        EnbAuxDataValue<int>.Construct(&self->Position, EnbAuxDataNames.Position, -1);
        self->Object.Register(&self->Name.Property);
        self->Object.Register(&self->GameID.Property);
        self->Object.Register(&self->Formation.Property);
        self->Object.Register(&self->Position.Property);
    }
}

/// <summary>The hull the player owns (client +0x12C8, one entry). Vtable 00B03304, 0xADC bytes, constructor 007518A0.</summary>
public unsafe struct EnbPlayerVarAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0xAC</summary>
    public EnbAuxDataString Name;
    /// <summary>+0x134</summary>
    public EnbAuxDataString Owner;
    /// <summary>+0x1BC</summary>
    public EnbInventoryAuxData Inventory;
    /// <summary>+0x8BC</summary>
    public EnbAuxDataValue<int> HullIndex;
    /// <summary>+0x944</summary>
    public EnbAuxDataValue<int> BaseAsset;
    /// <summary>+0x9CC</summary>
    public EnbAuxDataValue<int> ExchangeCost;
    /// <summary>+0xA54</summary>
    public EnbAuxDataValue<EnbPlayerVarStatus> Status;

    /// <summary>The constructor, and the tree finished as a container is (004A40B0).</summary>
    public static void Construct(EnbPlayerVarAuxData* self, uint objectId)
    {
        EnbAuxDataContainer.Construct(&self->Object, objectId);
        EnbAuxDataString.Construct(&self->Name, EnbAuxDataNames.Name, EnbInternedText.Empty);
        EnbAuxDataString.Construct(&self->Owner, EnbAuxDataNames.Owner, EnbInternedText.Empty);
        EnbInventoryAuxData.Construct(&self->Inventory, EnbAuxDataNames.Inventory);
        EnbAuxDataValue<int>.Construct(&self->HullIndex, EnbAuxDataNames.HullIndex, 0);
        EnbAuxDataValue<int>.Construct(&self->BaseAsset, EnbAuxDataNames.BaseAsset, 0);
        EnbAuxDataValue<int>.Construct(&self->ExchangeCost, EnbAuxDataNames.ExchangeCost, 0);
        EnbAuxDataValue<EnbPlayerVarStatus>.Construct(&self->Status, EnbAuxDataNames.Status, default);
        self->Object.Register(&self->Name.Property);
        self->Object.Register(&self->Owner.Property);
        self->Object.Register(&self->Inventory.Object.Property);
        self->Object.Register(&self->HullIndex.Property);
        self->Object.Register(&self->BaseAsset.Property);
        self->Object.Register(&self->ExchangeCost.Property);
        self->Object.Register(&self->Status.Property);
        self->Object.Property.Vt->FinalizeConstruction(&self->Object);
    }
}
