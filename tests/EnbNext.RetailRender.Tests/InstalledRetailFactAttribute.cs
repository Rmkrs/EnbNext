namespace EnbNext.RetailRender.Tests;

/// <summary>A test that reads the installed Earth &amp; Beyond; skipped where it is not installed.</summary>
public sealed class InstalledRetailFactAttribute : FactAttribute
{
    public InstalledRetailFactAttribute()
    {
        Skip = Net7.Tests.EnbTestInstallation.Without;
    }
}
