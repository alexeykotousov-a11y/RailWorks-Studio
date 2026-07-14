namespace RailWorksStudio.App;

public sealed record CommercialRibbonUxProfile(
    string Version,
    int RibbonHeight,
    int PrimaryCommandCount,
    int TabCount,
    bool PreservesLegacyCommands,
    bool UsesContextualEnablement);

public sealed class CommercialRibbonSimplificationService
{
    public CommercialRibbonUxProfile CreateProfile() => new(
        Version: "RC36.0",
        RibbonHeight: 82,
        PrimaryCommandCount: 5,
        TabCount: 7,
        PreservesLegacyCommands: true,
        UsesContextualEnablement: true);
}
