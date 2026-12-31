namespace EnbNext.Assets;

public sealed record EnbRetailControlDefinition(string Action, string Text, string Context, string? FixedKey,
    string PswPrimary, string PswAlternate, string FpsPrimary, string FpsAlternate);
