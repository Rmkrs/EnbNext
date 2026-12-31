namespace EnbNext.Assets;

/// <summary>Current retail's ordinary surface dimension and format selectors.
/// Capabilities and display state belong to the caller's device.</summary>
public static class EnbCurrentRetailTextureSurfaceRequirements
{

    /// <summary>009A0870's DDS source state, before the allocation shape cap.
    /// Its over-reduction branch retains request-1 as the actual shift.</summary>
    public static (uint MipLevels,uint Reduction) SelectDdsSourceMips(uint headerMipLevels,uint requestedReduction)
    {
        uint levels=headerMipLevels==0?1:headerMipLevels;
        uint reduction=requestedReduction;
        if(reduction<levels)levels-=reduction;
        else{levels=1;reduction=unchecked(reduction-1);}
        levels=levels<3?1:levels-2;
        return (levels,reduction);
    }
}
