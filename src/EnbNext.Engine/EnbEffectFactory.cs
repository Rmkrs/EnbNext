using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The values CreateEffectFromDefinition 006E9490 has read from its definition when it reaches the class
/// switch (its stack frame at 006E9A15): the class (EBX), the scaled RObjScale (+0x20 frame slot), the RObjHSV plus the
/// offset (ESP+0x38..), the start (+0x354), the duration (EDI) and the cycle time.</summary>
public struct EnbEffectDefinitionLoad
{
    /// <summary>EffectClass by the name table 00B92E30 (-1 for none).</summary>
    public int EffectClass;
    /// <summary>RObjScale (1.0) * scale, one FMUL stored as a float.</summary>
    public float Scale;
    /// <summary>RObjHSV (&quot;%f,%f,%f&quot;, 0 where not scanned) plus the offset, per component.</summary>
    public float Hsv0, Hsv1, Hsv2;
    /// <summary>The start: the argument plus the StartDelay (and the linked delays) in milliseconds.</summary>
    public uint Start;
    /// <summary>The duration: the argument, 0xFFFFFFFF for INFINITE, or the definition's in milliseconds.</summary>
    public uint Duration;
    /// <summary>CycleTime in milliseconds.</summary>
    public uint Cycle;
    /// <summary>1.0f / speedup (the frame's +0x18 float).</summary>
    public float Inv;
}

/// <summary>Effect creation from effect.ini (CreateEffectFromDefinition 006E9490, eff_o.cpp 00B92F90), in the Engine.</summary>
public static class EnbEffectFactory
{
    /// <summary>EffectDefinitionIni 00BE6CB0, built once (the flag 00BE6CA8 bit 0, IniDocumentCtor 009C7C60; its exit
    /// handler 006EA5C0 is registered with atexit 00A25F00).</summary>
    public static EnbIniClass EffectDefinitionIni;

    /// <summary>The file factory IniDocumentLoadFile reads effect.ini through (PTR_00BC77DC): EnbGameFiles unless
    /// set.</summary>
    public static IEnbFileFactory? FileFactory;

    /// <summary>LogErrorMessage 0040862A(&quot;A/V Effects&quot; 00B92FBC, &quot;&quot;, eff_o.cpp, line, format, ...): the address of the format and its first argument.</summary>
    internal static void LogErrorMessage(int line, uint format, EnbReportArgument argument) => EnbRetailReport.LogErrorMessage(0x00B92FBC, 0x00BDA908, 0x00B92F90, line, format, argument);

    /// <summary>The class names of 00B92E30, 0-ended, as 009CB2E0 compares them.</summary>
    public static readonly byte[][] EffectClassNames =
    [
        "RObjLookAtEffect"u8.ToArray(), "RObjEffect"u8.ToArray(), "WarpEffect"u8.ToArray(), "LineEffect"u8.ToArray(),
        "StraightSeekEffect"u8.ToArray(), "SpiralSeekEffect"u8.ToArray(), "SplineRandomSeekEffect"u8.ToArray(),
        "LinearRandomSeekEffect"u8.ToArray(), "SoundEffect"u8.ToArray(), "PassEffect"u8.ToArray(), "AttachEffect"u8.ToArray(),
        "RenderStateEffect"u8.ToArray(), "ParticleJetEffect"u8.ToArray(),
    ];

    /// <summary>CreateEffectFromDefinition 006E9490(definition, id, duration, start, client, scale, offset, speedup, link, forceDuration) (cdecl
    /// lines 1-408), in the asm order. The definition load (<see cref="LoadDefinition"/>, false -&gt; null); the class switch: 0 -&gt; 006EA5E0
    /// (<see cref="EnbRenderObjectEffect.CreateFromDefinition"/>) with (ini, section, id, start, duration, cycle, client, the scaled scale, the
    /// HSV + offset); 1..12 are here (006EA830 .. 006EC950; 3 also takes the speedup, 8 and 11 no scale and HSV): 1..9 ported, the rest throw
    /// until they land; another class -&gt; null. Null -&gt; ReportAssertionFailure(&quot;0&quot; 00B6E944, line 0x4B9), LogErrorMessage(line
    /// 0x4BA, &quot;Failed to create effect %d&quot) and null. Then +0x68 = scale, +0x6C..+0x74 = the offset, +0x78 = the speedup; +0x7C bit
    /// 0x20 = PassDurationToStartLink, 0x40 = OffsetDurationPassedToStartLink; +0x54 = StartLinkID, +0x58 = NextLinkID (-1); +0x64 =
    /// StartLinkDelay * 1000 truncated (class 3: then the qword * inv truncated). SFX (IniGetString 0x100) nonempty: TriggerSFXMinElapsedTime /
    /// MaxElapsedTime (1.0) * 1000 truncated, TriggerSFXRadius (-1.0), SFX2D; 006E7330; +0x34 = a copy of the name; radius below 0 (or
    /// unordered) -&gt; bit 8 cleared, else bit 8 with +0x40 / +0x44 the times, +0x3C = radius * radius, +0x48 = the client's +0x10BC (read
    /// without a test); bit 0x10 = SFX2D. Then vt+0x10 nonzero: TrackSource (when its entry exists) -&gt; bit 0x80; bit 0x100 = INFINITE
    /// duration or GoAwayWhenSourceDoes; return. Else vt+0x14 nonzero: TrackSource -&gt; 0x80 and TrackTarget -&gt; 0x100 (each when its entry
    /// exists), 0x200 = INFINITE or GoAwayWhenSourceDoes, 0x400 = INFINITE or GoAwayWhenTargetDoes, 0x800 = UnaryStartLinkToTarget, 0x1000 =
    /// UnaryNextLinkToTarget. The INFINITE tests come first (the lookups after them only run without it).</summary>
    public static EnbEffectBase? CreateEffectFromDefinition(int definitionId, uint id, uint duration, uint start,
        IEnbGameObjectClient? client, float scale, ReadOnlySpan<float> offset, float speedup, int link, bool forceDefinitionDuration)
    {
        Span<byte> section = stackalloc byte[0x100];
        if (!LoadDefinition(definitionId, duration, start, scale, offset, ref speedup, link, forceDefinitionDuration, section, out var d))
            return null;
        var ini = EffectDefinitionIni;
        // The RObjHSV + offset at ESP+0x38 (a stack array in retail) the class constructors read.
        ReadOnlySpan<float> hsv = [d.Hsv0, d.Hsv1, d.Hsv2];
        EnbEffectBase? e;
        switch (d.EffectClass)
        {
            case 0:
                e = EnbRenderObjectEffect.CreateFromDefinition(ini, section, id, d.Start, d.Duration, d.Cycle, client, d.Scale, hsv);
                break;
            case 1:
                e = EnbRObjEffect.CreateFromDefinition(ini, section, id, d.Start, d.Duration, d.Cycle, client, d.Scale, hsv);
                break;
            case 2:
                e = EnbWarpEffect.CreateFromDefinition(ini, section, id, d.Start, d.Duration, d.Cycle, client, d.Scale, hsv);
                break;
            case 3:
                e = EnbLineEffectObject.CreateFromDefinition(ini, section, id, d.Start, d.Duration, d.Cycle, client, d.Scale, hsv, speedup);
                break;
            case 4:
                e = EnbStraightSeekEffect.CreateFromDefinition(ini, section, id, d.Start, d.Duration, d.Cycle, client, d.Scale, hsv);
                break;
            case 5:
                e = EnbSpiralSeekEffect.CreateFromDefinition(ini, section, id, d.Start, d.Duration, d.Cycle, client, d.Scale, hsv);
                break;
            case 6:
                e = EnbSplineRandomSeekEffect.CreateFromDefinition(ini, section, id, d.Start, d.Duration, d.Cycle, client, d.Scale, hsv);
                break;
            case 7:
                e = EnbLinearRandomSeekEffect.CreateFromDefinition(ini, section, id, d.Start, d.Duration, d.Cycle, client, d.Scale, hsv);
                break;
            case 8:
                e = EnbSoundEffect.CreateFromDefinition(id, d.Start, d.Duration, d.Cycle, client);
                break;
            case 9:
                e = EnbPassEffect.CreateFromDefinition(ini, section, id, d.Start, d.Duration, d.Cycle, client, d.Scale, hsv);
                break;
            case 10:
                e = EnbAttachEffectObject.CreateFromDefinition(ini, section, id, d.Start, d.Duration, d.Cycle, client, d.Scale, hsv);
                break;
            case 11:
                e = EnbRenderStateEffect.CreateFromDefinition(ini, section, id, d.Start, d.Duration, d.Cycle, client);
                break;
            case 12:
                e = EnbParticleJetEffect.CreateFromDefinition(ini, section, id, d.Start, d.Duration, d.Cycle, client, d.Scale, hsv);
                break;
            default:
                e = null;
                break;
        }
        if (e is null)
        {
            EnbClientGameObject.ReportAssertionFailure?.Invoke(0x00B6E944, 0x00B92F90, 0x4B9);
            LogErrorMessage(0x4BA, 0x00B931F0, unchecked((uint)definitionId));       // "Failed to create effect %d"
            return null;
        }
        e.Float68 = scale;
        e.Float6C = offset[0];
        e.Float70 = offset[1];
        e.Float74 = offset[2];
        e.Float78 = speedup;
        bool passDuration = ini.GetBool(section, "PassDurationToStartLink"u8, false);
        bool offsetDuration = ini.GetBool(section, "OffsetDurationPassedToStartLink"u8, false);
        e.Flags = passDuration ? e.Flags | 0x20u : e.Flags & 0xFFFFFFDFu;
        e.Flags = offsetDuration ? e.Flags | 0x40u : e.Flags & 0xFFFFFFBFu;
        e.Int54 = ini.GetInt(section, "StartLinkID"u8, -1);
        e.Int58 = ini.GetInt(section, "NextLinkID"u8, -1);
        uint linkDelay = (uint)EnbX87.Ftol(ini.GetFloat(section, "StartLinkDelay"u8, 0f) * 1000f);
        if (d.EffectClass == 3) linkDelay = (uint)EnbX87.Ftol(EnbX87.MulU32(linkDelay, d.Inv));
        e.Word64 = linkDelay;
        Span<byte> sfx = stackalloc byte[0x100];
        ini.GetString(section, "SFX"u8, ""u8, sfx);
        if (sfx[0] != 0)
        {
            float minElapsed = ini.GetFloat(section, "TriggerSFXMinElapsedTime"u8, 1f);
            float maxElapsed = ini.GetFloat(section, "TriggerSFXMaxElapsedTime"u8, 1f);
            float radius = ini.GetFloat(section, "TriggerSFXRadius"u8, -1f);
            uint minMs = (uint)EnbX87.Ftol(minElapsed * 1000f);
            uint maxMs = (uint)EnbX87.Ftol(maxElapsed * 1000f);
            bool sfx2d = ini.GetBool(section, "SFX2D"u8, false);
            e.ReleaseSound();
            e.Sfx.Assign(sfx[..EnbIniClass.StrLen(sfx)]);
            if (!(radius >= 0f))
                e.Flags &= 0xFFFFFFF7u;
            else
            {
                e.Flags |= 8u;
                e.SfxMinElapsed = minMs;
                e.SfxMaxElapsed = maxMs;
                e.SfxRadiusSquared = radius * radius;
                e.SfxTime = (e.Client!).Time10BC;
            }
            e.Flags = sfx2d ? e.Flags | 0x10u : e.Flags & 0xFFFFFFEFu;
        }
        bool infinite = d.Duration == 0xFFFFFFFFu;
        if (e.Slot10() is not null)
        {
            if (ini.FindEntry(section, "TrackSource"u8) is not null)
                e.Flags = ini.GetBool(section, "TrackSource"u8, false) ? e.Flags | 0x80u : e.Flags & 0xFFFFFF7Fu;
            if (!infinite && !ini.GetBool(section, "GoAwayWhenSourceDoes"u8, false))
                e.Flags &= 0xFFFFFEFFu;
            else
                e.Flags |= 0x100u;
            return e;
        }
        if (e.Slot14() is not null)
        {
            if (ini.FindEntry(section, "TrackSource"u8) is not null)
                e.Flags = ini.GetBool(section, "TrackSource"u8, false) ? e.Flags | 0x80u : e.Flags & 0xFFFFFF7Fu;
            if (ini.FindEntry(section, "TrackTarget"u8) is not null)
                e.Flags = ini.GetBool(section, "TrackTarget"u8, false) ? e.Flags | 0x100u : e.Flags & 0xFFFFFEFFu;
            e.Flags = infinite || ini.GetBool(section, "GoAwayWhenSourceDoes"u8, false) ? e.Flags | 0x200u : e.Flags & 0xFFFFFDFFu;
            e.Flags = infinite || ini.GetBool(section, "GoAwayWhenTargetDoes"u8, false) ? e.Flags | 0x400u : e.Flags & 0xFFFFFBFFu;
            e.Flags = ini.GetBool(section, "UnaryStartLinkToTarget"u8, false) ? e.Flags | 0x800u : e.Flags & 0xFFFFF7FFu;
            e.Flags = ini.GetBool(section, "UnaryNextLinkToTarget"u8, false) ? e.Flags | 0x1000u : e.Flags & 0xFFFFEFFFu;
        }
        return e;
    }

    private static void Fail(uint expression, int line) => EnbClientGameObject.ReportFailIfTriggered?.Invoke(expression, 0x00B92F90, line);

    /// <summary>&quot;EFFECT-%d&quot; (00B92350) through FormatStringToBuffer 00A266DA into a C string buffer.</summary>
    public static void FormatSection(Span<byte> buffer, int id)
    {
        buffer.Clear();
        "EFFECT-"u8.CopyTo(buffer);
        id.TryFormat(buffer[7..], out _, default, System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>004A3810(text, &amp;h, &amp;s, &amp;v) (cdecl): sscanf &quot;%f,%f,%f&quot; (00B726A8); each converted float written, the
    /// rest left; true when all three convert.</summary>
    public static bool ScanHsv(ReadOnlySpan<byte> text, ref float h, ref float s, ref float v)
    {
        var scan = EnbCrtFloatScan.Installed;
        int n = EnbIniClass.StrLen(text);
        if (scan.ScanFloat(text, 0, out uint b0, out int at) != 1) return false;
        h = BitConverter.UInt32BitsToSingle(b0);
        if (at >= n || text[at] != (byte)',') return false;
        if (scan.ScanFloat(text, at + 1, out uint b1, out at) != 1) return false;
        s = BitConverter.UInt32BitsToSingle(b1);
        if (at >= n || text[at] != (byte)',') return false;
        if (scan.ScanFloat(text, at + 1, out uint b2, out _) != 1) return false;
        v = BitConverter.UInt32BitsToSingle(b2);
        return true;
    }

    /// <summary>The definition load of CreateEffectFromDefinition 006E9490 (006E9490..006E9A15), in the asm order. speedup &lt;= 0 (or
    /// unordered) -&gt; ReportFailIfTriggered(&quot;speedup &lt;= 0.0f&quot; line 0x3B6) and 1.0f; inv = 1.0f / speedup (a float). The document
    /// built once and, while it has no section (009C7B10), loaded from effect.ini. Section &quot;EFFECT-%d&quot; of the definition id; no
    /// section, or no EffectClass entry (009C8FD0) -&gt; LogErrorMessage (line 0x3C0, &quot;Missing or invalid effect entry %d&quot) and false.
    /// Scale = RObjScale (1.0) * scale. RObjHSV (IniGetString, 0xFF bytes): nonempty -&gt; 004A3810 into the zeroed HSV; HSV + offset per
    /// component. StartDelay (0.0; below 0 or unordered -&gt; 0) * 1000 truncated (__ftol) added to the start. EffectClass by 00B92E30 (-1).
    /// Duration: with no duration given or forced: Duration (IniGetString, 0xFE bytes) equal to &quot;INFINITE&quot; 00B933A4 (strcmp) -&gt;
    /// 0xFFFFFFFF. Otherwise a given duration stays; none: with a link id below 0 the Duration (0.0; &lt;= 0 -&gt; the assert
    /// &quot;f_client_duration &lt;= 0.0f&quot; line 0x3F5, the log &quot;Client &amp; server duration are 0 for effect %d&quot; and 1.0f) *
    /// 1000 truncated, for class 3 then (that as an unsigned qword) * inv truncated; with a link id: the linked walk from it (each
    /// &quot;EFFECT-%d&quot; its class, delay += its StartDelay, DurationLinkedEffectUseStartLink / UseNextLink, StartLinkID / NextLinkID;
    /// use-start with a start link &gt;= 0: delay += StartLinkDelay, go to it; else use-next with a next link &gt;= 0: delay += its Duration (*
    /// inv for class 3), go to it), the last one's Duration as above (line 0x41B, &quot;Both server duration for effect %d and client duration
    /// of it's linked effect %d are 0&quot) with its class, and the start += delay * 1000 truncated. CycleTime (0.0), * inv for class 3, * 1000
    /// truncated.</summary>
    public static bool LoadDefinition(int definitionId, uint duration, uint start, float scale, ReadOnlySpan<float> offset,
        ref float speedup, int link, bool forceDefinitionDuration, Span<byte> section, out EnbEffectDefinitionLoad d)
    {
        d = default;
        if (!(speedup > 0f))
        {
            Fail(0x00B93404, 0x3B6);
            speedup = 1f;
        }
        float inv = 1f / speedup;
        d.Inv = inv;
        if (EffectDefinitionIni.IsNull) EffectDefinitionIni = new EnbIniClass();
        var ini = EffectDefinitionIni;
        if (!ini.IsLoaded)
        {
            var files = FileFactory ?? EnbGameFiles.Factory;
            ini.LoadFile(files, "effect.ini");
        }
        FormatSection(section, definitionId);
        if (ini.FindSection(section) is null || ini.FindEntry(section, "EffectClass"u8) is null)
        {
            LogErrorMessage(0x3C0, 0x00B930D4, unchecked((uint)definitionId));       // "Missing or invalid effect entry %d"
            return false;
        }
        float robjScale = ini.GetFloat(section, "RObjScale"u8, 1f);
        float h = 0f, s = 0f, v = 0f;
        Span<byte> text = stackalloc byte[0x100];
        ini.GetString(section, "RObjHSV"u8, ""u8, text[..0xFF]);
        if (EnbIniClass.StrLen(text) != 0) ScanHsv(text, ref h, ref s, ref v);
        d.Scale = robjScale * scale;
        d.Hsv0 = h + offset[0];
        d.Hsv1 = s + offset[1];
        d.Hsv2 = v + offset[2];
        float delay = ini.GetFloat(section, "StartDelay"u8, 0f);
        if (!(delay >= 0f)) delay = 0f;
        uint begin = unchecked(start + (uint)EnbX87.Ftol(delay * 1000f));
        int cls = ini.GetEnum(section, "EffectClass"u8, -1, EffectClassNames);
        d.EffectClass = cls;
        bool infinite = false;
        if (duration == 0 || forceDefinitionDuration)
        {
            Span<byte> durationText = stackalloc byte[0x100];
            ini.GetString(section, "Duration"u8, ""u8, durationText[..0xFE]);
            if (durationText[..EnbIniClass.StrLen(durationText)].SequenceEqual("INFINITE"u8))
            {
                duration = 0xFFFFFFFFu;
                infinite = true;
            }
        }
        if (!infinite && duration == 0)
        {
            if (link < 0)
            {
                float seconds = ini.GetFloat(section, "Duration"u8, 0f);
                if (!(seconds > 0f))
                {
                    Fail(0x00B93384, 0x3F5);
                    LogErrorMessage(0x3F5, 0x00B9334C, unchecked((uint)definitionId));       // "Client & server duration are 0 for effect %d"
                    seconds = 1f;
                }
                duration = (uint)EnbX87.Ftol(seconds * 1000f);
                if (cls == 3) duration = (uint)EnbX87.Ftol(EnbX87.MulU32(duration, inv));
            }
            else
            {
                float linked = 0f;
                Span<byte> name = stackalloc byte[0x100];
                int linkClass;
                while (true)
                {
                    FormatSection(name, link);
                    linkClass = ini.GetEnum(name, "EffectClass"u8, -1, EffectClassNames);
                    linked = ini.GetFloat(name, "StartDelay"u8, 0f) + linked;
                    bool useStart = ini.GetBool(name, "DurationLinkedEffectUseStartLink"u8, false);
                    bool useNext = ini.GetBool(name, "DurationLinkedEffectUseNextLink"u8, false);
                    int startLink = ini.GetInt(name, "StartLinkID"u8, -1);
                    int nextLink = ini.GetInt(name, "NextLinkID"u8, -1);
                    if (useStart && startLink >= 0)
                    {
                        linked = ini.GetFloat(name, "StartLinkDelay"u8, 0f) + linked;
                        link = startLink;
                        continue;
                    }
                    if (useNext && nextLink >= 0)
                    {
                        float next = ini.GetFloat(name, "Duration"u8, 0f);
                        if (linkClass == 3) next *= inv;
                        linked = next + linked;
                        link = nextLink;
                        continue;
                    }
                    break;
                }
                float seconds = ini.GetFloat(name, "Duration"u8, 0f);
                if (!(seconds > 0f))
                {
                    Fail(0x00B93384, 0x41B);
                    LogErrorMessage(0x41B, 0x00B93260, unchecked((uint)definitionId));       // "Both server duration for effect %d and client duration of it's linked effect %d are 0"
                    seconds = 1f;
                }
                duration = (uint)EnbX87.Ftol(seconds * 1000f);
                if (linkClass == 3) duration = (uint)EnbX87.Ftol(EnbX87.MulU32(duration, inv));
                begin = unchecked(begin + (uint)EnbX87.Ftol(linked * 1000f));
            }
        }
        d.Start = begin;
        d.Duration = duration;
        float cycle = ini.GetFloat(section, "CycleTime"u8, 0f);
        if (cls == 3) cycle *= inv;
        d.Cycle = (uint)EnbX87.Ftol(cycle * 1000f);
        return true;
    }
}
