namespace EnbNext.Net7.Tests;
public sealed class ReplaySamplingHistoryTests
{
    [Fact]
    public void StationaryCameraSmoothingHasCadenceDependentFloatQuantization()
    {
        var target=new System.Numerics.Vector3(861.09f,54202.95f,95.94f);
        System.Numerics.Vector3 Settle(int dt)
        {
            var position=target+new System.Numerics.Vector3(0,100,0);
            var orientation=System.Numerics.Quaternion.Identity;
            for(int time=0;time<20000;time+=dt)
                (position,orientation)=EnbNext.Rendering.EnbRetailCameraSmoothing.Update(
                    position,orientation,target,orientation,dt);
            return position;
        }
        var a=Settle(8);var b=Settle(16);
        int ulps=Math.Abs(BitConverter.SingleToInt32Bits(a.Y)-BitConverter.SingleToInt32Bits(b.Y));
        Assert.True(ulps>4,$"A four-ULP replay camera gate cannot represent normal smoothing: {ulps} ULPs");
        // At positive integral-millisecond updates alpha >= .001. Float
        // rounding can stop an axis up to half an ULP / alpha from its target.
        float ulp=MathF.BitIncrement(target.Y)-target.Y;
        Assert.InRange(MathF.Abs(a.Y-target.Y),0,ulp*500);
        Assert.InRange(MathF.Abs(b.Y-target.Y),0,ulp*500);
    }
}
