namespace EnbNext.RetailRender.Tests;

/// <summary>The tests that swap the walled statics (EnbW3DAssetManager.Instance, EnbRenderStateFactory.Global) run alone:
/// the TrianglePlaneScratch collection's installed loads set EnbW3DAssetManager.Instance too, and the RSL state
/// constructors read it, so the two collections must not run side by side.</summary>
[CollectionDefinition("RetailRenderStatics", DisableParallelization = true)]
public sealed class RetailRenderStaticsCollection;
