using EnbNext.RetailMath;

namespace EnbNext.Net7.Retail;

// The fields, their order, the order they are made and registered in and their first values are those retail's own constructors gave when they were
// run. The offsets are retail's.

/// <summary>An item in a slot. Vtable 00B0111C, 0x5F8 bytes, constructor 006FA150.</summary>
public unsafe struct EnbItemAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0x9C</summary>
    public EnbAuxDataValue<int> ItemTemplateID;
    /// <summary>+0x124</summary>
    public EnbAuxDataValue<int> StackCount;
    /// <summary>+0x1B0</summary>
    public EnbAuxDataUInt64 Price;
    /// <summary>+0x240</summary>
    public EnbAuxDataValue<float> AveCost;
    /// <summary>+0x2C8</summary>
    public EnbAuxDataValue<float> Structure;
    /// <summary>+0x350</summary>
    public EnbAuxDataValue<float> Quality;
    /// <summary>+0x3D8</summary>
    public EnbAuxDataString InstanceInfo;
    /// <summary>+0x460</summary>
    public EnbAuxDataString InstanceActivatedEffectInfo;
    /// <summary>+0x4E8</summary>
    public EnbAuxDataString InstanceEquipEffectInfo;
    /// <summary>+0x570</summary>
    public EnbAuxDataString BuilderName;

    /// <summary>The constructor.</summary>
    public static void Construct(EnbItemAuxData* self, byte* name)
    {
        EnbAuxDataObject.ConstructPart(&self->Object, name);
        EnbAuxDataValue<int>.Construct(&self->ItemTemplateID, EnbAuxDataNames.ItemTemplateID, -1);
        EnbAuxDataValue<int>.Construct(&self->StackCount, EnbAuxDataNames.StackCount, 0);
        EnbAuxDataUInt64.Construct(&self->Price, EnbAuxDataNames.Price, ulong.MaxValue);
        EnbAuxDataValue<float>.Construct(&self->AveCost, EnbAuxDataNames.AveCost, 0f);
        EnbAuxDataValue<float>.Construct(&self->Structure, EnbAuxDataNames.Structure, -1f);
        EnbAuxDataValue<float>.Construct(&self->Quality, EnbAuxDataNames.Quality, -1f);
        EnbAuxDataString.Construct(&self->InstanceInfo, EnbAuxDataNames.InstanceInfo, EnbInternedText.Empty);
        EnbAuxDataString.Construct(&self->InstanceActivatedEffectInfo, EnbAuxDataNames.InstanceActivatedEffectInfo, EnbInternedText.Empty);
        EnbAuxDataString.Construct(&self->InstanceEquipEffectInfo, EnbAuxDataNames.InstanceEquipEffectInfo, EnbInternedText.Empty);
        EnbAuxDataString.Construct(&self->BuilderName, EnbAuxDataNames.BuilderName, EnbInternedText.Empty);
        self->Object.Register(&self->ItemTemplateID.Property);
        self->Object.Register(&self->StackCount.Property);
        self->Object.Register(&self->Price.Property);
        self->Object.Register(&self->AveCost.Property);
        self->Object.Register(&self->Structure.Property);
        self->Object.Register(&self->Quality.Property);
        self->Object.Register(&self->InstanceInfo.Property);
        self->Object.Register(&self->InstanceActivatedEffectInfo.Property);
        self->Object.Register(&self->InstanceEquipEffectInfo.Property);
        self->Object.Register(&self->BuilderName.Property);
    }
}

/// <summary>A planet (type 3). Vtable 00B00894, 0x128 bytes, constructor 006F6000.</summary>
public unsafe struct EnbPlanetAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0xA0</summary>
    public EnbAuxDataString Name;

    /// <summary>The constructor, and the tree finished.</summary>
    public static void Construct(EnbPlanetAuxData* self, uint objectId)
    {
        EnbAuxDataObject.Construct(&self->Object, objectId, EnbAuxDataNames.Planet);
        EnbAuxDataString.Construct(&self->Name, EnbAuxDataNames.Name, EnbInternedText.Empty);
        self->Object.Register(&self->Name.Property);
        self->Object.Property.Vt->FinalizeConstruction(&self->Object);
    }
}

/// <summary>A component (type 4). Vtable 00B01610, 0x128 bytes, constructor 006FBDA0.</summary>
public unsafe struct EnbComponentAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0xA0</summary>
    public EnbAuxDataString Name;

    /// <summary>The constructor, and the tree finished.</summary>
    public static void Construct(EnbComponentAuxData* self, uint objectId)
    {
        EnbAuxDataObject.Construct(&self->Object, objectId, EnbAuxDataNames.Component);
        EnbAuxDataString.Construct(&self->Name, EnbAuxDataNames.Name, EnbInternedText.Empty);
        self->Object.Register(&self->Name.Property);
        self->Object.Property.Vt->FinalizeConstruction(&self->Object);
    }
}

/// <summary>A light (type 8). Vtable 00B00FB0, 0x478 bytes, constructor 006F9870.</summary>
public unsafe struct EnbLightAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0xA0</summary>
    public EnbAuxDataString Name;
    /// <summary>+0x128</summary>
    public EnbAuxDataValue<float> Intensity;
    /// <summary>+0x1B0</summary>
    public EnbAuxDataValue<EnbAuxColour> DiffuseRGB;
    /// <summary>+0x240</summary>
    public EnbAuxDataValue<EnbAuxColour> SpecularRGB;
    /// <summary>+0x2D0</summary>
    public EnbAuxDataValue<EnbAuxColour> AmbientRGB;
    /// <summary>+0x360</summary>
    public EnbAuxDataValue<EnbLightAttenuation> Attenuation;
    /// <summary>+0x3E8</summary>
    public EnbAuxDataValue<EnbAuxColour> AttenuationFactors;

    /// <summary>The constructor, and the tree finished.</summary>
    public static void Construct(EnbLightAuxData* self, uint objectId)
    {
        EnbAuxDataObject.Construct(&self->Object, objectId, EnbAuxDataNames.Light);
        EnbAuxDataString.Construct(&self->Name, EnbAuxDataNames.Name, EnbInternedText.Empty);
        EnbAuxDataValue<float>.Construct(&self->Intensity, EnbAuxDataNames.Intensity, 0f);
        EnbAuxDataValue<EnbAuxColour>.Construct(&self->DiffuseRGB, EnbAuxDataNames.DiffuseRGB, default);
        EnbAuxDataValue<EnbAuxColour>.Construct(&self->SpecularRGB, EnbAuxDataNames.SpecularRGB, default);
        EnbAuxDataValue<EnbAuxColour>.Construct(&self->AmbientRGB, EnbAuxDataNames.AmbientRGB, default);
        EnbAuxDataValue<EnbLightAttenuation>.Construct(&self->Attenuation, EnbAuxDataNames.Attenuation, default);
        EnbAuxDataValue<EnbAuxColour>.Construct(&self->AttenuationFactors, EnbAuxDataNames.AttenuationFactors, default);
        self->Object.Register(&self->Name.Property);
        self->Object.Register(&self->Intensity.Property);
        self->Object.Register(&self->DiffuseRGB.Property);
        self->Object.Register(&self->SpecularRGB.Property);
        self->Object.Register(&self->AmbientRGB.Property);
        self->Object.Register(&self->Attenuation.Property);
        self->Object.Register(&self->AttenuationFactors.Property);
        self->Object.Property.Vt->FinalizeConstruction(&self->Object);
    }
}

/// <summary>A stargate (type 0xB). Vtable 00B007DC, 0x128 bytes, constructor 006F6000.</summary>
public unsafe struct EnbStargateAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0xA0</summary>
    public EnbAuxDataString Name;

    /// <summary>The constructor, and the tree finished.</summary>
    public static void Construct(EnbStargateAuxData* self, uint objectId)
    {
        EnbAuxDataObject.Construct(&self->Object, objectId, EnbAuxDataNames.Stargate);
        EnbAuxDataString.Construct(&self->Name, EnbAuxDataNames.Name, EnbInternedText.Empty);
        self->Object.Register(&self->Name.Property);
        self->Object.Property.Vt->FinalizeConstruction(&self->Object);
    }
}

/// <summary>A starbase (type 0xC). Vtable 00B00838, 0x128 bytes, constructor 006F6000.</summary>
public unsafe struct EnbStarbaseAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0xA0</summary>
    public EnbAuxDataString Name;

    /// <summary>The constructor, and the tree finished.</summary>
    public static void Construct(EnbStarbaseAuxData* self, uint objectId)
    {
        EnbAuxDataObject.Construct(&self->Object, objectId, EnbAuxDataNames.Starbase);
        EnbAuxDataString.Construct(&self->Name, EnbAuxDataNames.Name, EnbInternedText.Empty);
        self->Object.Register(&self->Name.Property);
        self->Object.Property.Vt->FinalizeConstruction(&self->Object);
    }
}

/// <summary>A wreck (type 0x19). Vtable 00B008F0, 0x564 bytes, constructor 006F6000.</summary>
public unsafe struct EnbHulkAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0xA0</summary>
    public EnbAuxDataString Name;
    /// <summary>+0x128</summary>
    public EnbAuxDataString Owner;
    /// <summary>+0x1B0, 4 of EnbAuxDataValue&lt;float&gt;</summary>
    public EnbAuxDataObject VisibleQuadrantDamagePercent;
    /// <summary>+0x24C, 15 of EnbAuxDataValue&lt;EnbDamageVisual&gt;</summary>
    public EnbAuxDataObject DamageSpot;
    /// <summary>+0x2E8, 10 of EnbAuxDataValue&lt;EnbDamageVisual&gt;</summary>
    public EnbAuxDataObject DamageLine;
    /// <summary>+0x384, 5 of EnbAuxDataValue&lt;EnbDamageVisual&gt;</summary>
    public EnbAuxDataObject DamageBlotch;
    /// <summary>+0x42C, 20 of EnbItemAuxData</summary>
    public EnbAuxDataObject Equipped;
    /// <summary>+0x4C8, 40 of EnbItemAuxData</summary>
    public EnbAuxDataObject Cargo;

    /// <summary>The constructor, and the tree finished.</summary>
    public static void Construct(EnbHulkAuxData* self, uint objectId)
    {
        EnbAuxDataObject.Construct(&self->Object, objectId, EnbAuxDataNames.Hulk);
        EnbAuxDataString.Construct(&self->Name, EnbAuxDataNames.Name, EnbInternedText.Empty);
        EnbAuxDataString.Construct(&self->Owner, EnbAuxDataNames.Owner, EnbInternedText.Empty);
        EnbAuxDataArray.Construct(&self->VisibleQuadrantDamagePercent, EnbAuxDataNames.VisibleQuadrantDamagePercent, 4, 1f);
        EnbAuxDataArray.Construct(&self->DamageSpot, EnbAuxDataNames.DamageSpot, 15, EnbDamageVisual.None);
        EnbAuxDataArray.Construct(&self->DamageLine, EnbAuxDataNames.DamageLine, 10, EnbDamageVisual.None);
        EnbAuxDataArray.Construct(&self->DamageBlotch, EnbAuxDataNames.DamageBlotch, 5, EnbDamageVisual.None);
        EnbAuxDataArray.ConstructObjects<EnbItemAuxData>(&self->Equipped, EnbAuxDataNames.Equipped, 20, &EnbItemAuxData.Construct);
        EnbAuxDataArray.ConstructObjects<EnbItemAuxData>(&self->Cargo, EnbAuxDataNames.Cargo, 40, &EnbItemAuxData.Construct);
        self->Object.Register(&self->Name.Property);
        self->Object.Register(&self->Owner.Property);
        self->Object.Register(&self->VisibleQuadrantDamagePercent.Property);
        self->Object.Register(&self->DamageSpot.Property);
        self->Object.Register(&self->DamageLine.Property);
        self->Object.Register(&self->DamageBlotch.Property);
        self->Object.Register(&self->Equipped.Property);
        self->Object.Register(&self->Cargo.Property);
        self->Equipped.Property.AccessMask = 0xCF;
        self->Cargo.Property.AccessMask = 0xCF;
        self->Object.Property.Vt->FinalizeConstruction(&self->Object);
    }
}

/// <summary>A decoration (types 0x22, 0x25 and 0x29). Vtable 00B01064, 0x238 bytes, constructor 006F9C30.</summary>
public unsafe struct EnbDecorationAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0xA0</summary>
    public EnbAuxDataString Name;
    /// <summary>+0x128</summary>
    public EnbAuxDataValue<byte> AppearsInRadar;
    /// <summary>+0x1B0</summary>
    public EnbAuxDataValue<float> RadarRange;

    /// <summary>The constructor, and the tree finished.</summary>
    public static void Construct(EnbDecorationAuxData* self, uint objectId)
    {
        EnbAuxDataObject.Construct(&self->Object, objectId, EnbAuxDataNames.Decoration);
        EnbAuxDataString.Construct(&self->Name, EnbAuxDataNames.Name, EnbInternedText.Empty);
        EnbAuxDataValue<byte>.Construct(&self->AppearsInRadar, EnbAuxDataNames.AppearsInRadar, 0);
        EnbAuxDataValue<float>.Construct(&self->RadarRange, EnbAuxDataNames.RadarRange, 0f);
        self->Object.Register(&self->Name.Property);
        self->Object.Register(&self->AppearsInRadar.Property);
        self->Object.Register(&self->RadarRange.Property);
        self->Object.Property.Vt->FinalizeConstruction(&self->Object);
    }
}

/// <summary>What can be mined (type 0x26). Vtable 00B010C0, 0x2D4 bytes, constructor 006F9ED0.</summary>
public unsafe struct EnbHarvestableAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0xA0</summary>
    public EnbAuxDataString Name;
    /// <summary>+0x128, 40 of EnbItemAuxData</summary>
    public EnbAuxDataObject HarvestableResources;
    /// <summary>+0x1C4</summary>
    public EnbAuxDataValue<float> PercentFull;
    /// <summary>+0x24C</summary>
    public EnbAuxDataValue<int> TechLevel;

    /// <summary>The constructor, and the tree finished.</summary>
    public static void Construct(EnbHarvestableAuxData* self, uint objectId)
    {
        EnbAuxDataObject.Construct(&self->Object, objectId, EnbAuxDataNames.Harvestable);
        EnbAuxDataString.Construct(&self->Name, EnbAuxDataNames.Name, EnbAuxDataNames.TextHarvestable);
        EnbAuxDataArray.ConstructObjects<EnbItemAuxData>(&self->HarvestableResources, EnbAuxDataNames.HarvestableResources, 40, &EnbItemAuxData.Construct);
        EnbAuxDataValue<float>.Construct(&self->PercentFull, EnbAuxDataNames.PercentFull, 1f);
        EnbAuxDataValue<int>.Construct(&self->TechLevel, EnbAuxDataNames.TechLevel, -1);
        self->Object.Register(&self->Name.Property);
        self->Object.Register(&self->HarvestableResources.Property);
        self->Object.Register(&self->PercentFull.Property);
        self->Object.Register(&self->TechLevel.Property);
        self->Object.Property.Vt->FinalizeConstruction(&self->Object);
    }
}

/// <summary>A manufacturing lab (type 0x27). Vtable 00B01178, 0xC58 bytes, constructor 006FA6F0.</summary>
public unsafe struct EnbManufacturingLabAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0xA0</summary>
    public EnbAuxDataString Name;
    /// <summary>+0x128</summary>
    public EnbAuxDataValue<EnbManufactureMode> Mode;
    /// <summary>+0x1B0</summary>
    public EnbAuxDataValue<EnbManufactureValidity> Validity;
    /// <summary>+0x238</summary>
    public EnbAuxDataString FailureMessage;
    /// <summary>+0x2C0</summary>
    public EnbAuxDataValue<EnbManufactureDifficulty> Difficulty;
    /// <summary>+0x348, 2 of EnbItemAuxData</summary>
    public EnbAuxDataObject ManufactureTarget;
    /// <summary>+0x3E4, 6 of EnbItemAuxData</summary>
    public EnbAuxDataObject ManufactureComponents;
    /// <summary>+0x480, 1 of EnbItemAuxData</summary>
    public EnbAuxDataObject ManufactureOverride;
    /// <summary>+0x520</summary>
    public EnbAuxDataUInt64 NegotiatedCost;
    /// <summary>+0x5B0</summary>
    public EnbAuxDataUInt64 BaseCost;
    /// <summary>+0x640, 2 of EnbPrimaryCategoryAuxData</summary>
    public EnbAuxDataObject PrimaryCategories;
    /// <summary>+0x6DC, 500 of EnbFormulaAuxData</summary>
    public EnbAuxDataObject KnownFormula;
    /// <summary>+0x778, 15 of EnbFormulaAuxData</summary>
    public EnbAuxDataObject PreviousAttempts;
    /// <summary>+0x814</summary>
    public EnbAuxDataValue<EnbItemCategory> CurrentItemCategory;
    /// <summary>+0x89C</summary>
    public EnbAuxDataValue<float> SuccessProbability;
    /// <summary>+0x924</summary>
    public EnbAuxDataValue<float> CriticalSuccessProbability;
    /// <summary>+0x9AC</summary>
    public EnbAuxDataValue<float> ExpectedQuality;
    /// <summary>+0xA34</summary>
    public EnbAuxDataValue<float> MinimumQuality;
    /// <summary>+0xABC</summary>
    public EnbAuxDataValue<float> MaximumQuality;
    /// <summary>+0xB44</summary>
    public EnbAuxDataValue<uint> AdditionalIterations;
    /// <summary>+0xBCC</summary>
    public EnbAuxDataValue<uint> TechLevelFilterBitfield;

    /// <summary>The constructor, and the tree finished.</summary>
    public static void Construct(EnbManufacturingLabAuxData* self, uint objectId)
    {
        EnbAuxDataObject.Construct(&self->Object, objectId, EnbAuxDataNames.ManufacturingLab);
        EnbAuxDataString.Construct(&self->Name, EnbAuxDataNames.Name, EnbAuxDataNames.TextManufacturingLab);
        EnbAuxDataValue<EnbManufactureMode>.Construct(&self->Mode, EnbAuxDataNames.Mode, (EnbManufactureMode)1);
        EnbAuxDataValue<EnbManufactureValidity>.Construct(&self->Validity, EnbAuxDataNames.Validity, default);
        EnbAuxDataString.Construct(&self->FailureMessage, EnbAuxDataNames.FailureMessage, EnbInternedText.Empty);
        EnbAuxDataValue<EnbManufactureDifficulty>.Construct(&self->Difficulty, EnbAuxDataNames.Difficulty, (EnbManufactureDifficulty)6);
        EnbAuxDataArray.ConstructObjects<EnbItemAuxData>(&self->ManufactureTarget, EnbAuxDataNames.ManufactureTarget, 2, &EnbItemAuxData.Construct);
        EnbAuxDataArray.ConstructObjects<EnbItemAuxData>(&self->ManufactureComponents, EnbAuxDataNames.ManufactureComponents, 6, &EnbItemAuxData.Construct);
        EnbAuxDataArray.ConstructObjects<EnbItemAuxData>(&self->ManufactureOverride, EnbAuxDataNames.ManufactureOverride, 1, &EnbItemAuxData.Construct);
        EnbAuxDataUInt64.Construct(&self->NegotiatedCost, EnbAuxDataNames.NegotiatedCost, 0);
        EnbAuxDataUInt64.Construct(&self->BaseCost, EnbAuxDataNames.BaseCost, 0);
        EnbAuxDataArray.ConstructObjects<EnbPrimaryCategoryAuxData>(&self->PrimaryCategories, EnbAuxDataNames.PrimaryCategories, 2, &EnbPrimaryCategoryAuxData.Construct);
        EnbAuxDataArray.ConstructObjects<EnbFormulaAuxData>(&self->KnownFormula, EnbAuxDataNames.KnownFormula, 500, &EnbFormulaAuxData.Construct);
        EnbAuxDataArray.ConstructObjects<EnbFormulaAuxData>(&self->PreviousAttempts, EnbAuxDataNames.PreviousAttempts, 15, &EnbFormulaAuxData.Construct);
        EnbAuxDataValue<EnbItemCategory>.Construct(&self->CurrentItemCategory, EnbAuxDataNames.CurrentItemCategory, (EnbItemCategory)(-1));
        EnbAuxDataValue<float>.Construct(&self->SuccessProbability, EnbAuxDataNames.SuccessProbability, 1f);
        EnbAuxDataValue<float>.Construct(&self->CriticalSuccessProbability, EnbAuxDataNames.CriticalSuccessProbability, 0f);
        EnbAuxDataValue<float>.Construct(&self->ExpectedQuality, EnbAuxDataNames.ExpectedQuality, 1f);
        EnbAuxDataValue<float>.Construct(&self->MinimumQuality, EnbAuxDataNames.MinimumQuality, 1f);
        EnbAuxDataValue<float>.Construct(&self->MaximumQuality, EnbAuxDataNames.MaximumQuality, 1f);
        EnbAuxDataValue<uint>.Construct(&self->AdditionalIterations, EnbAuxDataNames.AdditionalIterations, 0x0u);
        EnbAuxDataValue<uint>.Construct(&self->TechLevelFilterBitfield, EnbAuxDataNames.TechLevelFilterBitfield, 0x1FFu);
        self->Object.Register(&self->Name.Property);
        self->Object.Register(&self->Mode.Property);
        self->Object.Register(&self->Validity.Property);
        self->Object.Register(&self->FailureMessage.Property);
        self->Object.Register(&self->Difficulty.Property);
        self->Object.Register(&self->ManufactureTarget.Property);
        self->Object.Register(&self->ManufactureComponents.Property);
        self->Object.Register(&self->ManufactureOverride.Property);
        self->Object.Register(&self->NegotiatedCost.Property);
        self->Object.Register(&self->BaseCost.Property);
        self->Object.Register(&self->PrimaryCategories.Property);
        self->Object.Register(&self->KnownFormula.Property);
        self->Object.Register(&self->PreviousAttempts.Property);
        self->Object.Register(&self->CurrentItemCategory.Property);
        self->Object.Register(&self->SuccessProbability.Property);
        self->Object.Register(&self->CriticalSuccessProbability.Property);
        self->Object.Register(&self->ExpectedQuality.Property);
        self->Object.Register(&self->MinimumQuality.Property);
        self->Object.Register(&self->MaximumQuality.Property);
        self->Object.Register(&self->AdditionalIterations.Property);
        self->Object.Register(&self->TechLevelFilterBitfield.Property);
        self->Object.Property.Vt->FinalizeConstruction(&self->Object);
    }
}

/// <summary>A primary item category of a lab. Vtable 00B01444, 0x1C0 bytes, constructor 006FB1E0.</summary>
public unsafe struct EnbPrimaryCategoryAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0x9C</summary>
    public EnbAuxDataString Name;
    /// <summary>+0x124, 5 of EnbCategoryAuxData</summary>
    public EnbAuxDataObject Categories;

    /// <summary>The constructor.</summary>
    public static void Construct(EnbPrimaryCategoryAuxData* self, byte* name)
    {
        EnbAuxDataObject.ConstructPart(&self->Object, name);
        EnbAuxDataString.Construct(&self->Name, EnbAuxDataNames.Name, EnbInternedText.Empty);
        EnbAuxDataArray.ConstructObjects<EnbCategoryAuxData>(&self->Categories, EnbAuxDataNames.Categories, 5, &EnbCategoryAuxData.Construct);
        self->Object.Register(&self->Name.Property);
        self->Object.Register(&self->Categories.Property);
    }
}

/// <summary>An item category of a lab. Vtable 00B014A0, 0x248 bytes, constructor 006FB1E0.</summary>
public unsafe struct EnbCategoryAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0x9C</summary>
    public EnbAuxDataString Name;
    /// <summary>+0x124</summary>
    public EnbAuxDataValue<int> ID;
    /// <summary>+0x1AC, 5 of EnbSubcategoryAuxData</summary>
    public EnbAuxDataObject Subcategories;

    /// <summary>The constructor.</summary>
    public static void Construct(EnbCategoryAuxData* self, byte* name)
    {
        EnbAuxDataObject.ConstructPart(&self->Object, name);
        EnbAuxDataString.Construct(&self->Name, EnbAuxDataNames.Name, EnbInternedText.Empty);
        EnbAuxDataValue<int>.Construct(&self->ID, EnbAuxDataNames.ID, -1);
        EnbAuxDataArray.ConstructObjects<EnbSubcategoryAuxData>(&self->Subcategories, EnbAuxDataNames.Subcategories, 5, &EnbSubcategoryAuxData.Construct);
        self->Object.Register(&self->Name.Property);
        self->Object.Register(&self->Subcategories.Property);
        self->Object.Register(&self->ID.Property);
    }
}

/// <summary>An item subcategory of a lab. Vtable 00B01BE8, 0x234 bytes, constructor 007045F0.</summary>
public unsafe struct EnbSubcategoryAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0x9C</summary>
    public EnbAuxDataString Name;
    /// <summary>+0x124</summary>
    public EnbAuxDataValue<EnbItemCategory> ID;
    /// <summary>+0x1AC</summary>
    public EnbAuxDataValue<byte> Visible;

    /// <summary>The constructor.</summary>
    public static void Construct(EnbSubcategoryAuxData* self, byte* name)
    {
        EnbAuxDataObject.ConstructPart(&self->Object, name);
        EnbAuxDataString.Construct(&self->Name, EnbAuxDataNames.Name, EnbInternedText.Empty);
        EnbAuxDataValue<EnbItemCategory>.Construct(&self->ID, EnbAuxDataNames.ID, (EnbItemCategory)(-1));
        EnbAuxDataValue<byte>.Construct(&self->Visible, EnbAuxDataNames.Visible, 0);
        self->Object.Register(&self->Name.Property);
        self->Object.Register(&self->ID.Property);
        self->Object.Register(&self->Visible.Property);
    }
}

/// <summary>A formula of a lab. Vtable 00B015B4, 0x234 bytes, constructor 006FB760.</summary>
public unsafe struct EnbFormulaAuxData
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0x9C</summary>
    public EnbAuxDataString ItemName;
    /// <summary>+0x124</summary>
    public EnbAuxDataValue<int> ItemID;
    /// <summary>+0x1AC</summary>
    public EnbAuxDataValue<int> TechLevel;

    /// <summary>The constructor.</summary>
    public static void Construct(EnbFormulaAuxData* self, byte* name)
    {
        EnbAuxDataObject.ConstructPart(&self->Object, name);
        EnbAuxDataString.Construct(&self->ItemName, EnbAuxDataNames.ItemName, EnbInternedText.Empty);
        EnbAuxDataValue<int>.Construct(&self->ItemID, EnbAuxDataNames.ItemID, -1);
        EnbAuxDataValue<int>.Construct(&self->TechLevel, EnbAuxDataNames.TechLevel, 0);
        self->Object.Register(&self->ItemName.Property);
        self->Object.Register(&self->ItemID.Property);
        self->Object.Register(&self->TechLevel.Property);
    }
}
