namespace EnbNext.RetailRender.Tests;

/// <summary>A theory that reads the installed Earth &amp; Beyond; skipped where it is not installed.</summary>
public sealed class InstalledRetailTheoryAttribute : TheoryAttribute
{
    public InstalledRetailTheoryAttribute()
    {
        Skip = Net7.Tests.EnbTestInstallation.Without;
    }
}
