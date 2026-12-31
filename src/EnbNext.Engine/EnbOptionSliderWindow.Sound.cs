namespace EnbNext.Engine;

/// <summary>Not in the original client: "Mute audio in background" on the page of the sound, on the first row that has no slider of retail's. Only "Ok" keeps it, as the switch above it. Without Next's own beside the client the page is retail's.</summary>
public sealed unsafe partial class EnbOptionSliderWindow
{
    internal const int Mutes = 0x22;
    private EnbCheckGadget? _mutes;
    internal EnbCheckGadget? MuteSwitch => _mutes;
    internal EnbInterfaceTextElementRenderObj? MuteWord { get; private set; }

    private void LoadMute()
    {
        if (_whatA0 != Sound || Sclient.OwnOptions is null) return;
        var model = Model84!;
        var check = EnbOwnParts.BoxOf(model, "check00");
        float text = model.GetBoneTransform(model.GetBoneIndex("text00")).M14 - check.Center.X, y = model.GetBoneTransform(model.GetBoneIndex("slider_03_min")).M24 - check.Center.Y;
        var part = EnbOwnParts.Copy(model, "check00", 0f, y);
        _own.Add(part);
        Objects58.Add(part, null);
        _mutes = new EnbCheckGadget(part, EnbButtonGadget.DimsHeld | EnbButtonGadget.DimsOff);
        Gadgets64.Add(_mutes, Mutes, View48);
        _mutes.SetSort(-1);
        var word = MuteWord = EnbOwnParts.Word(model, "text00_opt04a\0"u8, "text01_opt04a\0"u8, "Mute audio in background");
        word.SetStaticSortLevel(EnbAttachedTexts.Instance!.Get("ok_opt04a\0"u8, model).GetStaticSortLevel());
        _own.Add(word);
        Objects58.Add(word, null);
        EnbOwnParts.Put(word, check.Center.X + text, check.Center.Y + y);
    }

    private void OpenMute() => _mutes?.SetOn(Sclient.OwnOptions!.Kept.Quality.MuteBackgroundAudio);

    private void KeepMute()
    {
        if (_mutes is not { } mutes || Sclient.OwnOptions is not { } own || own.Kept.Quality.MuteBackgroundAudio == mutes.On64) return;
        own.Keep(own.Kept with { Quality = own.Kept.Quality with { MuteBackgroundAudio = mutes.On64 } });
    }
}
