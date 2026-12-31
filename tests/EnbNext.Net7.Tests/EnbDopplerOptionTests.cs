using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

/// <summary>The player's option for the Doppler effect reaches the sound (00C404F8: 0051461D writes it, 009F7EFD and 009F84C5 read it).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbDopplerOptionTests
{
    [InstalledRetailFact(windowsOnly: true)]
    public void TheOptionReachesTheSound() => EnbSClientSequenceTests.With(rig =>
    {
        bool before = EnbSound3D.IsDopplerOn;
        EnbSound3D.IsDopplerOn = false;
        var client = EnbSClientSequenceTests.Start(rig, new EnbSClient());
        try
        {
            client.IsLoading = false;
            client.SetMode(0);
            var option = client.Options!.FindBoolean("Doppler_Enabled"u8);
            Assert.Equal(1, option->Value);     // on when nobody has chosen
            EnbSClientSequenceTests.Run(client, rig, 1);
            Assert.True(EnbSound3D.IsDopplerOn);
            for (int i = 0; i < 2; i++)
            {
                option->Value = 0;
                ((IEnbInterfaceClient)client).TakeGraphicsOptions();       // as the page of the options does
                Assert.False(EnbSound3D.IsDopplerOn);
                option->Value = 1;
                ((IEnbInterfaceClient)client).TakeGraphicsOptions();
                Assert.True(EnbSound3D.IsDopplerOn);
            }
        }
        finally
        {
            EnbSClientSequenceTests.End(client);
            EnbSound3D.IsDopplerOn = before;
        }
    });
}
