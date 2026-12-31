// The code and the tables of EnbMp3Layer3 are NLayer's (https://github.com/naudio/NLayer), moved to one block of memory. Its licence:
//
// MIT License
//
// Copyright (c) 2018 Mark Heath, Andrew Ward & Contributors
//
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
//
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.
//
// Portions of that code are courtesy of Fluendo, S.A., under the same licence: Copyright <2005-2012> Fluendo S.A.

namespace EnbNext.Engine;

// Layer III: LayerIIIDecoder, LayerDecoderBase, Huffman and BitReservoir. Where NLayer throws, the frame gets a fault here and is left out.
internal unsafe partial struct EnbMp3Layer3
{
    private const int SBLIMIT = 32, SSLIMIT = 18, Values = SBLIMIT * SSLIMIT;
    private const float INV_SQRT_2 = 7.071067811865474617150084668537e-01f;
    private const float sqrt32 = 0.8660254037844385965883020617184229195117950439453125f;

    private enum Fault { None, Bad, End }

    // ---- What the head of the frame says, by granule and channel. ----

    private void ReadSideInfo()
    {
        bool first = _frame.IsVersion1;
        _channels = _frame.Channels;
        _mainDataBegin = ReadBits(first ? 9 : 8);
        ReadBits(first ? _channels == 1 ? 5 : 3 : _channels);     // private bits
        if (first)
        {
            for (int ch = 0; ch < _channels; ch++)
            {
                for (int i = 0; i < 4; i++) _scfsi[ch][i] = ReadBits(1);
            }
        }
        for (int gr = 0; gr < (first ? 2 : 1); gr++)
        {
            for (int ch = 0; ch < _channels; ch++) ReadSideInfo(gr, ch, first);
        }
    }

    private void ReadSideInfo(int gr, int ch, bool first)
    {
        _part23Length[gr][ch] = ReadBits(12);
        _bigValues[gr][ch] = ReadBits(9);
        _globalGain[gr][ch] = EnbMp3Layer3Tables.Gain[ReadBits(8)];
        _scalefacCompress[gr][ch] = ReadBits(first ? 4 : 9);
        _blockSplitFlag[gr][ch] = ReadBits(1) == 1;
        if (_blockSplitFlag[gr][ch])
        {
            _blockType[gr][ch] = ReadBits(2);
            _mixedBlockFlag[gr][ch] = ReadBits(1) == 1;
            _tableSelect[gr][ch][0] = ReadBits(5);
            _tableSelect[gr][ch][1] = ReadBits(5);
            _tableSelect[gr][ch][2] = 0;
            _regionAddress1[gr][ch] = _blockType[gr][ch] == 2 && !_mixedBlockFlag[gr][ch] ? 8 : 7;
            _regionAddress2[gr][ch] = 20 - _regionAddress1[gr][ch];
            for (int i = 0; i < 3; i++) _subblockGain[gr][ch][i] = ReadBits(3) * -2f;
        }
        else
        {
            for (int i = 0; i < 3; i++) _tableSelect[gr][ch][i] = ReadBits(5);
            _regionAddress1[gr][ch] = ReadBits(4);
            _regionAddress2[gr][ch] = ReadBits(3);
            _blockType[gr][ch] = 0;
            _subblockGain[gr][ch] = default;
        }
        if (first) _preflag[gr][ch] = ReadBits(1);
        _scalefacScale[gr][ch] = .5f * (1f + ReadBits(1));
        _count1TableSelect[gr][ch] = ReadBits(1);
    }

    // ---- The frame. ----

    /// <summary>The frame in the two channel buffers; how many values each has. 0 when the bits it goes on with are not there.</summary>
    private int DecodeLayer3()
    {
        ReadSideInfo();
        if (_fault != Fault.None || !AddBits(_mainDataBegin) || _fault != Fault.None) return 0;
        PrepTables();
        int offset = 0;
        for (int gr = 0; gr < (_frame.IsVersion1 ? 2 : 1); gr++)
        {
            for (int ch = 0; ch < _channels; ch++)
            {
                int bits = _frame.IsVersion1 ? ReadScalefactors(gr, ch) : ReadLsfScalefactors(gr, ch, _frame.ModeExtension);
                if (_fault != Fault.None) return 0;
                ReadSamples(bits, gr, ch);
                if (_fault != Fault.None) return 0;
            }
            Stereo(gr, !_frame.IsVersion1);
            for (int ch = 0; ch < _channels; ch++)
            {
                Span<float> buf = _samples[ch];
                int blockType = _blockType[gr][ch];
                bool mixed = _blockSplitFlag[gr][ch] && _mixedBlockFlag[gr][ch], isShort = _blockSplitFlag[gr][ch] && blockType == 2;
                if (isShort) Reorder(buf, mixed);
                if (!isShort || mixed) AntiAlias(buf, isShort);
                ApplyHybrid(buf, ch, blockType, mixed);
                for (int sb = 1; sb < SBLIMIT; sb += 2)
                {
                    for (int ss = 1; ss < SSLIMIT; ss += 2) buf[sb * SSLIMIT + ss] = -buf[sb * SSLIMIT + ss];   // frequency inversion
                }
                Span<float> to = _channel0, band = _polyPhase;
                if (ch == 1) to = _channel1;
                for (int ss = 0; ss < SSLIMIT; ss++)
                {
                    for (int sb = 0; sb < SBLIMIT; sb++) band[sb] = buf[sb * SSLIMIT + ss];
                    InversePolyPhase(ch, band);
                    band.CopyTo(to[(offset + ss * SBLIMIT)..]);
                }
            }
            offset += Values;
        }
        return offset;
    }

    /// <summary>Another place, or a frame that was left out: the state of the synthesis is zero again.</summary>
    private void Reset()
    {
        _synBuf = default;
        _bufOffset = default;
        _overlap = default;
        ResetReservoir();
    }

    // ---- The bits of the frames, which reach over into the next ones: BitReservoir. ----

    private const int Room = 8192;

    private void ResetReservoir()
    {
        _start = _bitsLeft = 0;
        _end = -1;                     // also when the ring is full to its last byte
        _hasData = false;
    }

    /// <summary>The rest of the frame, and the start so many bytes before it. False when those are not there.</summary>
    private bool AddBits(int overlap)
    {
        int originalEnd = _end;
        for (int slots = _frame.Length - (_frame.HasCrc ? 6 : 4) - _frame.SideBytes; slots > 0; slots--)
        {
            _bits[++_end] = (byte)ReadBits(8);
            if (_end == Room - 1) _end = -1;
        }
        bool wasEmpty = !_hasData;
        _hasData = true;
        _bitsLeft = 8;
        if (wasEmpty) return overlap == 0;
        if ((originalEnd + 1 - _start + Room) % Room >= overlap)
        {
            _start = (originalEnd + 1 - overlap + Room) % Room;
            return true;
        }
        _start = (originalEnd + overlap) % Room;
        return false;
    }

    /// <summary>0 and a fault when there are not so many. After a fault nothing is read.</summary>
    private int GetBits(int count)
    {
        if (_fault != Fault.None) return 0;
        int bits = TryPeekBits(count, out int got);
        if (got < count) { _fault = Fault.Bad; return 0; }
        SkipBits(count);
        return bits;
    }

    private bool Get1Bit()
    {
        if (_fault != Fault.None) return false;
        if (_bitsLeft == 0) { _fault = Fault.Bad; return false; }
        _bitsLeft--;
        _bitsRead++;
        bool bit = (_bits[_start] >> _bitsLeft & 1) != 0;
        if (_bitsLeft == 0 && (_start = (_start + 1) % Room) != _end + 1) _bitsLeft = 8;
        return bit;
    }

    private int TryPeekBits(int count, out int got)
    {
        got = 0;
        if (_bitsLeft == 0 || count == 0) return 0;
        int bits = _bits[_start];
        if (count < _bitsLeft)
        {
            got = count;
            return bits >> _bitsLeft - count & (1 << count) - 1;
        }
        bits &= (1 << _bitsLeft) - 1;
        count -= _bitsLeft;
        got = _bitsLeft;
        for (int at = _start; count > 0;)
        {
            if ((at = (at + 1) % Room) == _end + 1) break;
            int n = Math.Min(count, 8);
            bits = bits << n | _bits[at] >> (8 - n) % 8;
            count -= n;
            got += n;
        }
        return bits;
    }

    private void SkipBits(int count)
    {
        if (count <= 0) return;
        int available = _bitsLeft > 0 ? (_end + Room - _start) % Room * 8 + _bitsLeft : 0;
        if (count > available) { _fault = Fault.Bad; return; }
        int offset = 8 - _bitsLeft + count;
        _start = (offset / 8 + _start) % Room;
        _bitsLeft = 8 - offset % 8;
        _bitsRead += count;
    }

    private void RewindBits(int count)
    {
        _bitsLeft += count;
        _bitsRead -= count;
        while (_bitsLeft > 8)
        {
            _start--;
            _bitsLeft -= 8;
        }
        while (_start < 0) _start += Room;
    }

    // ---- Huffman. ----

    private int DecodeSymbol(int table)
    {
        int at = table switch
        {
            > 31 => table - 17,
            >= 24 => 14,
            > 16 => 13,
            > 13 => table - 3,
            > 3 => table - 2,
            _ => table - 1,
        };
        EnbMp3Layer3Tables.Code[] codes = EnbMp3Layer3Tables.Codes[at];
        int longest = codes[^1].Length;
        int bits = TryPeekBits(longest, out int got);
        if (got < longest) bits <<= longest - got;
        foreach (ref readonly EnbMp3Layer3Tables.Code code in codes.AsSpan())
        {
            if (code.Length > got) break;
            if ((bits & code.Mask) != code.Bits) continue;
            SkipBits(code.Length);
            return code.Value;
        }
        return 0;
    }

    private void DecodePair(int table, out float x, out float y)
    {
        x = y = 0;
        if (table is 0 or 4 or 14) return;
        int value = DecodeSymbol(table), linBits = EnbMp3Layer3Tables.LinBits[table];
        x = Signed(value >> 4, linBits);
        y = Signed(value & 15, linBits);
    }

    private float Signed(int value, int linBits)
    {
        if (linBits > 0 && value == 15) value += GetBits(linBits);
        float power = EnbMp3Layer3Tables.Powers[value];
        return value != 0 && Get1Bit() ? -power : power;
    }

    private void DecodeFour(int table, out float v, out float w, out float x, out float y)
    {
        int value = DecodeSymbol(table);
        v = (value & 8) != 0 ? Get1Bit() ? -1f : 1f : 0f;
        w = (value & 4) != 0 ? Get1Bit() ? -1f : 1f : 0f;
        x = (value & 2) != 0 ? Get1Bit() ? -1f : 1f : 0f;
        y = (value & 1) != 0 ? Get1Bit() ? -1f : 1f : 0f;
    }

    // ---- The bands of the rate. ----

    private readonly ReadOnlySpan<int> BandsL => EnbMp3Layer3Tables.LongBands.Slice(_tableOf * 23, 23);
    private readonly ReadOnlySpan<int> BandsS => EnbMp3Layer3Tables.ShortBands.Slice(_tableOf * 14, 14);

    private void PrepTables()
    {
        if (_rate == _frame.SampleRate) return;
        _rate = _frame.SampleRate;
        _tableOf = _rate switch { 44100 => 0, 48000 => 1, 32000 => 2, 22050 => 3, 24000 => 4, 16000 => 5, 11025 => 6, 12000 => 7, _ => 8 };
        ReadOnlySpan<int> l = BandsL, s = BandsS;
        int cbL = 0, cbS = 0;
        for (int i = 0; i < Values; i++)
        {
            if (i == l[cbL + 1]) cbL++;
            if (i == s[cbS + 1] * 3) cbS++;
            _cbLookupL[i] = (byte)cbL;
            _cbLookupS[i] = (byte)cbS;
        }
        int at = 0;
        for (cbS = 0; cbS < 12; cbS++)
        {
            for (int window = 0; window < 3; window++)
            {
                for (int i = s[cbS]; i < s[cbS + 1]; i++) _cbwLookupS[at++] = (byte)window;
            }
        }
    }

    // ---- Scale factors. ----

    // Bands from .. to of one window, read or 0. A fault leaves the rest as it was.
    private int ReadFactors(int ch, int window, int from, int to, int bits)
    {
        for (int cb = from; cb < to; cb++) ReadFactor(ch, window, cb, bits);
        return bits * (to - from);
    }

    private void ReadFactor(int ch, int window, int cb, int bits)
    {
        int factor = bits > 0 ? GetBits(bits) : 0;
        if (_fault == Fault.None) _scalefac[ch][window][cb] = factor;
    }

    private int ReadScalefactors(int gr, int ch)
    {
        int slen0 = EnbMp3Layer3Tables.FactorBits[_scalefacCompress[gr][ch]], slen1 = EnbMp3Layer3Tables.FactorBits[16 + _scalefacCompress[gr][ch]];
        int bits = 0;
        if (_blockSplitFlag[gr][ch] && _blockType[gr][ch] == 2)
        {
            int cb = 0;
            if (slen0 > 0)
            {
                bits = slen0 * 18;
                if (_mixedBlockFlag[gr][ch])
                {
                    ReadFactors(ch, 3, 0, 8, slen0);        // the bands 0 to 7 of a long block, then 3 to 11 of a short one
                    cb = 3;
                    bits -= slen0;
                }
            }
            else ReadFactors(ch, 3, 0, 8, 0);
            bits += slen1 * 18;
            for (; cb < 12; cb++)
            {
                for (int window = 0; window < 3; window++) ReadFactor(ch, window, cb, cb < 6 ? slen0 : slen1);
            }
            return bits;
        }
        // The second granule can keep those of the first.
        if (gr == 0 || _scfsi[ch][0] == 0) bits += ReadFactors(ch, 3, 0, 6, slen0);
        if (gr == 0 || _scfsi[ch][1] == 0) bits += ReadFactors(ch, 3, 6, 11, slen0);
        if (gr == 0 || _scfsi[ch][2] == 0) bits += ReadFactors(ch, 3, 11, 16, slen1);
        if (gr == 0 || _scfsi[ch][3] == 0) bits += ReadFactors(ch, 3, 16, 21, slen1);
        return bits;
    }

    private int ReadLsfScalefactors(int gr, int ch, int chanModeExt)
    {
        int sfc = _scalefacCompress[gr][ch];
        int blockTypeNumber = _blockType[gr][ch] != 2 ? 0 : _mixedBlockFlag[gr][ch] ? 2 : 1;
        Span<int> slen = _lsfSlen;
        slen.Clear();
        int blockNumber = 0;
        if ((chanModeExt & 1) == 1 && ch == 1)
        {
            sfc >>= 1;
            if (sfc < 255) _preflag[gr][ch] = 0;
            if (sfc < 180)
            {
                slen[0] = sfc / 36;
                slen[1] = sfc % 36 / 6;
                slen[2] = sfc % 6;
                blockNumber = 3;
            }
            else if (sfc < 244)
            {
                slen[0] = (sfc - 180) % 64 >> 4;
                slen[1] = (sfc - 180) % 16 >> 2;
                slen[2] = (sfc - 180) % 4;
                blockNumber = 4;
            }
            else if (sfc < 255)
            {
                slen[0] = (sfc - 244) / 3;
                slen[1] = (sfc - 244) % 3;
                blockNumber = 5;
            }
        }
        else if (sfc < 400)
        {
            slen[0] = (sfc >> 4) / 5;
            slen[1] = (sfc >> 4) % 5;
            slen[2] = (sfc & 15) >> 2;
            slen[3] = sfc & 3;
            _preflag[gr][ch] = 0;
        }
        else if (sfc < 500)
        {
            slen[0] = (sfc - 400 >> 2) / 5;
            slen[1] = (sfc - 400 >> 2) % 5;
            slen[2] = sfc - 400 & 3;
            _preflag[gr][ch] = 0;
            blockNumber = 1;
        }
        else
        {
            slen[0] = (sfc - 500) / 3;
            slen[1] = (sfc - 500) % 3;
            _preflag[gr][ch] = 1;
            blockNumber = 2;
        }

        Span<int> buffer = _lsfScalefacBuf;
        buffer.Clear();
        ReadOnlySpan<int> count = EnbMp3Layer3Tables.BandCounts.Slice(blockNumber * 12 + blockTypeNumber * 4, 4);
        int k = 0, bits = 0;
        for (int i = 0; i < 4; i++)
        {
            if (slen[i] != 0)
            {
                for (int j = 0; j < count[i]; j++) buffer[k + j] = GetBits(slen[i]);
            }
            k += count[i];
            bits += slen[i] * count[i];
        }
        if (_fault != Fault.None) return 0;

        k = 0;
        int sfb = 0;
        if (_blockSplitFlag[gr][ch] && _blockType[gr][ch] == 2)
        {
            if (_mixedBlockFlag[gr][ch])
            {
                for (; sfb < 8; sfb++) _scalefac[ch][3][sfb] = buffer[k++];
                sfb = 3;
            }
            for (; sfb < 12; sfb++)
            {
                for (int window = 0; window < 3; window++) _scalefac[ch][window][sfb] = buffer[k++];
            }
            for (int window = 0; window < 3; window++) _scalefac[ch][window][12] = 0;
        }
        else
        {
            for (; sfb < 21; sfb++) _scalefac[ch][3][sfb] = buffer[k++];
            _scalefac[ch][3][22] = 0;
        }
        return bits;
    }

    // ---- The values. ----

    private void ReadSamples(int sfBits, int gr, int ch)
    {
        ReadOnlySpan<int> bands = BandsL;
        bool isShort = _blockSplitFlag[gr][ch] && _blockType[gr][ch] == 2;
        int region1 = isShort ? 36 : bands[_regionAddress1[gr][ch] + 1];
        int region2 = isShort ? Values : bands[Math.Min(_regionAddress1[gr][ch] + _regionAddress2[gr][ch] + 2, 22)];
        long end = _bitsRead - sfBits + _part23Length[gr][ch];
        int pairs = _bigValues[gr][ch] * 2;
        if (pairs > Values) { _fault = Fault.Bad; return; }        // more than a granule has
        Span<float> to = _samples[ch];
        int idx = 0;
        for (int region = 0; region < 3; region++)
        {
            int limit = region == 0 ? Math.Min(pairs, region1) : region == 1 ? Math.Min(pairs, region2) : pairs;
            int table = _tableSelect[gr][ch][region];
            while (idx < limit)
            {
                DecodePair(table, out float x, out float y);
                to[idx] = Dequantize(idx, x, gr, ch); idx++;
                to[idx] = Dequantize(idx, y, gr, ch); idx++;
                if (_fault != Fault.None) return;
            }
        }
        while (end > _bitsRead && idx < Values - 3)
        {
            DecodeFour(_count1TableSelect[gr][ch] + 32, out float v, out float w, out float x, out float y);
            to[idx] = Dequantize(idx, v, gr, ch); idx++;
            to[idx] = Dequantize(idx, w, gr, ch); idx++;
            to[idx] = Dequantize(idx, x, gr, ch); idx++;
            to[idx] = Dequantize(idx, y, gr, ch); idx++;
            if (_fault != Fault.None) return;
        }
        if (_bitsRead > end)
        {
            RewindBits((int)(_bitsRead - end));     // one code too many
            idx = Math.Max(idx - 4, 0);
        }
        if (_bitsRead < end) SkipBits((int)(end - _bitsRead));
        if (idx < Values) to[idx..].Clear();
    }

    private float Dequantize(int idx, float value, int gr, int ch)
    {
        if (value == 0f) return 0f;
        int power;
        if (_blockSplitFlag[gr][ch] && _blockType[gr][ch] == 2 && !(_mixedBlockFlag[gr][ch] && idx < BandsL[8]))
        {
            int cb = _cbLookupS[idx], window = _cbwLookupS[idx];
            power = (int)(-2 * (_subblockGain[gr][ch][window] - _scalefacScale[gr][ch] * _scalefac[ch][window][cb]));
        }
        else
        {
            int cb = _cbLookupL[idx];
            power = (int)(2 * _scalefacScale[gr][ch] * (_scalefac[ch][3][cb] + _preflag[gr][ch] * EnbMp3Layer3Tables.Pretab[cb]));
        }
        ReadOnlySpan<float> powers = EnbMp3Layer3Tables.PowerOfTwo;
        if ((uint)power >= (uint)powers.Length) { _fault = Fault.Bad; return 0f; }
        return value * _globalGain[gr][ch] * powers[power];
    }

    // ---- Joint stereo. ----

    private void Stereo(int gr, bool lsf)
    {
        int extension = _frame.ModeExtension;
        if (_frame.ChannelMode != 1 || extension == 0) return;
        bool midSide = (extension & 2) != 0;
        if ((extension & 1) == 0)
        {
            ApplyMidSide(0, Values);
            return;
        }
        // Intensity stereo begins behind the last value of the right channel.
        ReadOnlySpan<int> l = BandsL, s = BandsS;
        Span<float> right = _samples[1];
        int last = right[..(Values - SBLIMIT)].LastIndexOfAnyExcept(0f);
        int lEnd = -1, sStart = -1;
        if (_blockSplitFlag[gr][0] && _blockType[gr][0] == 2)
        {
            if (_mixedBlockFlag[gr][0])
            {
                if (last < l[8]) lEnd = 8;
                sStart = 3;
            }
            else sStart = 0;
        }
        else lEnd = 21;

        int sfb = last > -1 ? _cbLookupL[last] + 1 : 0;
        if (sfb > 0 && sStart == -1 && midSide) ApplyMidSide(0, l[sfb]);
        for (; sfb < lEnd; sfb++) ApplyIntensity(l[sfb], l[sfb + 1] - l[sfb], _scalefac[1][3][sfb], gr, midSide, lsf);
        if (sStart < 0)
        {
            ApplyIntensity(l[21], Values - l[21], _scalefac[1][3][20], gr, midSide, lsf);
            return;
        }

        // Each window of a short block has its own last value.
        Span<int> sSfb = [-1, -1, -1];
        int window = 3;
        sfb = 12;
        if (last > -1)
        {
            sfb = _cbLookupS[last];
            window = _cbwLookupS[last];
            sSfb[window] = sfb;
        }
        for (window--; sfb >= sStart && window >= 0; window--)
        {
            int width = s[sfb + 1] - s[sfb], i = s[sfb] * 3 + width * (window + 1);
            while (--width >= -1 && --i >= 0)
            {
                if (right[i] == 0f) continue;
                sSfb[window] = sfb;
                break;
            }
        }
        for (sfb = sStart; sfb < 12; sfb++)
        {
            int width = s[sfb + 1] - s[sfb], i = s[sfb] * 3;
            for (window = 0; window < 3; window++, i += width)
            {
                if (sfb > sSfb[window]) ApplyIntensity(i, width, _scalefac[1][window][sfb], gr, midSide, lsf);
                else if (midSide) ApplyMidSide(i, width);
            }
        }
        int final = s[13] - s[12];
        for (window = 0; window < 3; window++) ApplyIntensity(s[11] * 3 + final * window, final, _scalefac[1][window][11], gr, midSide, lsf);
    }

    // The place 7 and those above it say that the band has none.
    private void ApplyIntensity(int i, int count, int place, int gr, bool midSide, bool lsf)
    {
        if (place >= 7)
        {
            if (midSide) ApplyMidSide(i, count);
            return;
        }
        int scale = _scalefacCompress[gr][0] % 2 * 64;
        float ratio0 = lsf ? EnbMp3Layer3Tables.LsfRatio[scale + place] : EnbMp3Layer3Tables.IntensityRatio[place];
        float ratio1 = lsf ? EnbMp3Layer3Tables.LsfRatio[scale + 32 + place] : EnbMp3Layer3Tables.IntensityRatio[7 + place];
        Span<float> left = _samples[0], right = _samples[1];
        for (; count > 0; count--, i++)
        {
            right[i] = left[i] * ratio1;
            left[i] *= ratio0;
        }
    }

    private void ApplyMidSide(int i, int count)
    {
        Span<float> left = _samples[0], right = _samples[1];
        for (; count > 0; count--, i++)
        {
            float a = left[i], b = right[i];
            left[i] = (a + b) * 0.707106781f;
            right[i] = (a - b) * 0.707106781f;
        }
    }

    // ---- Reorder and anti-alias. ----

    private void Reorder(Span<float> buf, bool mixed)
    {
        ReadOnlySpan<int> s = BandsS;
        Span<float> to = _reorderBuf;
        if (mixed) buf[..(SSLIMIT * 2)].CopyTo(to);
        for (int sfb = mixed ? 3 : 0; sfb < 13; sfb++)
        {
            int start = s[sfb] * 3, lines = s[sfb + 1] - s[sfb];
            for (int window = 0; window < 3; window++)
            {
                for (int i = 0; i < lines; i++) to[start + window + i * 3] = buf[start + window * lines + i];
            }
        }
        to[..Values].CopyTo(buf);
    }

    private static void AntiAlias(Span<float> buf, bool mixed)
    {
        ReadOnlySpan<float> scs = EnbMp3Layer3Tables.Scs, sca = EnbMp3Layer3Tables.Sca;
        for (int sb = 1; sb <= (mixed ? 1 : SBLIMIT - 1); sb++)
        {
            for (int ss = 0; ss < 8; ss++)
            {
                int up = sb * SSLIMIT - 1 - ss, down = sb * SSLIMIT + ss;
                float bu = buf[up], bd = buf[down];
                buf[up] = bu * scs[ss] - bd * sca[ss];
                buf[down] = bd * scs[ss] + bu * sca[ss];
            }
        }
    }

    // ---- The hybrid synthesis (from Fluendo's): HybridMDCT. ----

    private void ApplyHybrid(Span<float> fsIn, int channel, int blockType, bool doMixed)
    {
        int turn = _previous[channel];
        Span<float> previous = _overlap[channel][turn], next = _overlap[channel][1 - turn];
        _previous[channel] = 1 - turn;
        int start = 0;
        if (doMixed)
        {
            LongImpl(fsIn, 0, 2, next, 0);           // the first two subbands of a mixed block are long
            start = 2;
        }
        if (blockType == 2) ShortImpl(fsIn, start, next);
        else LongImpl(fsIn, start, SBLIMIT, next, blockType);
        for (int i = 0; i < Values; i++) fsIn[i] += previous[i];
    }

    private void LongImpl(Span<float> fsIn, int sbStart, int sbLimit, Span<float> next, int blockType)
    {
        ReadOnlySpan<float> win = EnbMp3Layer3Tables.Windows[blockType];
        Span<float> result = _imdctResult;
        for (int ofs = sbStart * SSLIMIT; ofs < sbLimit * SSLIMIT; ofs += SSLIMIT)
        {
            fsIn[ofs..(ofs + SSLIMIT)].CopyTo(_imdctTemp);
            LongIMDCT(_imdctTemp, result);
            for (int i = 0; i < SSLIMIT; i++)
            {
                fsIn[ofs + i] = result[i] * win[i];
                next[ofs + i] = result[SSLIMIT + i] * win[SSLIMIT + i];
            }
        }
    }

    // The three windows of each subband overlap in the two blocks.
    private void ShortImpl(Span<float> fsIn, int sbStart, Span<float> next)
    {
        Span<float> temp = _imdctTemp, result = _imdctResult;
        for (int ofs = sbStart * SSLIMIT; ofs < Values; ofs += SSLIMIT)
        {
            for (int i = 0; i < 3; i++)
            {
                for (int j = 0; j < 6; j++) temp[i * 6 + j] = fsIn[ofs + i + j * 3];
            }
            fsIn[ofs..(ofs + 6)].Clear();
            ShortIMDCT(temp, 0, result);
            result[..12].CopyTo(fsIn[(ofs + 6)..]);
            ShortIMDCT(temp, 6, result);
            for (int i = 0; i < 6; i++) fsIn[ofs + i + 12] += result[i];
            result[6..12].CopyTo(next[ofs..]);
            ShortIMDCT(temp, 12, result);
            for (int i = 0; i < 6; i++) next[ofs + i] += result[i];
            result[6..12].CopyTo(next[(ofs + 6)..]);
            next[(ofs + 12)..(ofs + 18)].Clear();
        }
    }

    private void LongIMDCT(Span<float> invec, Span<float> outvec)
    {
        int i;
        Span<float> H = _longImdct_H, h = _longImdct_h, even = _longImdct_even, odd = _longImdct_odd, even_idct = _longImdct_evenIdct, odd_idct = _longImdct_oddIdct;

        for (i = 0; i < 17; i++)
            H[i] = invec[i] + invec[i + 1];

        even[0] = invec[0];
        odd[0] = H[0];
        var idx = 0;
        for (i = 1; i < 9; i++, idx += 2)
        {
            even[i] = H[idx + 1];
            odd[i] = H[idx] + H[idx + 2];
        }

        imdct_9pt(even, even_idct);
        imdct_9pt(odd, odd_idct);

        for (i = 0; i < 9; i++)
        {
            odd_idct[i] *= ICOS36_A(i);
            h[i] = (even_idct[i] + odd_idct[i]) * ICOS72_A(i);
        }
        for ( /* i = 9 */ ; i < 18; i++)
        {
            h[i] = (even_idct[17 - i] - odd_idct[17 - i]) * ICOS72_A(i);
        }

        /* Rearrange the 18 values from the IDCT to the output vector */
        outvec[0] = h[9];
        outvec[1] = h[10];
        outvec[2] = h[11];
        outvec[3] = h[12];
        outvec[4] = h[13];
        outvec[5] = h[14];
        outvec[6] = h[15];
        outvec[7] = h[16];
        outvec[8] = h[17];

        outvec[9] = -h[17];
        outvec[10] = -h[16];
        outvec[11] = -h[15];
        outvec[12] = -h[14];
        outvec[13] = -h[13];
        outvec[14] = -h[12];
        outvec[15] = -h[11];
        outvec[16] = -h[10];
        outvec[17] = -h[9];

        outvec[35] = outvec[18] = -h[8];
        outvec[34] = outvec[19] = -h[7];
        outvec[33] = outvec[20] = -h[6];
        outvec[32] = outvec[21] = -h[5];
        outvec[31] = outvec[22] = -h[4];
        outvec[30] = outvec[23] = -h[3];
        outvec[29] = outvec[24] = -h[2];
        outvec[28] = outvec[25] = -h[1];
        outvec[27] = outvec[26] = -h[0];
    }

    private static float ICOS72_A(int i)
    {
        return EnbMp3Layer3Tables.Icos72[2 * i];
    }

    private static float ICOS36_A(int i)
    {
        return EnbMp3Layer3Tables.Icos72[4 * i + 1];
    }

    private void imdct_9pt(Span<float> invec, Span<float> outvec)
    {
        int i;
        Span<float> even_idct = _imdct9pt_even_idct, odd_idct = _imdct9pt_odd_idct;
        float t0, t1, t2;

        /* BEGIN 5 Point IMDCT */
        t0 = invec[6] / 2.0f + invec[0];
        t1 = invec[0] - invec[6];
        t2 = invec[2] - invec[4] - invec[8];

        even_idct[0] = t0 + invec[2] * 0.939692621f
            + invec[4] * 0.766044443f + invec[8] * 0.173648178f;

        even_idct[1] = t2 / 2.0f + t1;
        even_idct[2] = t0 - invec[2] * 0.173648178f
            - invec[4] * 0.939692621f + invec[8] * 0.766044443f;

        even_idct[3] = t0 - invec[2] * 0.766044443f
            + invec[4] * 0.173648178f - invec[8] * 0.939692621f;

        even_idct[4] = t1 - t2;
        /* END 5 Point IMDCT */

        /* BEGIN 4 Point IMDCT */
        {
            float odd1, odd2;
            odd1 = invec[1] + invec[3];
            odd2 = invec[3] + invec[5];
            t0 = (invec[5] + invec[7]) * 0.5f + invec[1];

            odd_idct[0] = t0 + odd1 * 0.939692621f + odd2 * 0.766044443f;
            odd_idct[1] = (invec[1] - invec[5]) * 1.5f - invec[7];
            odd_idct[2] = t0 - odd1 * 0.173648178f - odd2 * 0.939692621f;
            odd_idct[3] = t0 - odd1 * 0.766044443f + odd2 * 0.173648178f;
        }
        /* END 4 Point IMDCT */

        /* Adjust for non power of 2 IDCT */
        odd_idct[0] += invec[7] * 0.173648178f;
        odd_idct[1] -= invec[7] * 0.5f;
        odd_idct[2] += invec[7] * 0.766044443f;
        odd_idct[3] -= invec[7] * 0.939692621f;

        /* Post-Twiddle */
        odd_idct[0] *= 0.5f / 0.984807753f;
        odd_idct[1] *= 0.5f / 0.866025404f;
        odd_idct[2] *= 0.5f / 0.64278761f;
        odd_idct[3] *= 0.5f / 0.342020143f;

        for (i = 0; i < 4; i++)
        {
            outvec[i] = even_idct[i] + odd_idct[i];
        }
        outvec[4] = even_idct[4];
        /* Mirror into the other half of the vector */
        for (i = 5; i < 9; i++)
        {
            outvec[i] = even_idct[8 - i] - odd_idct[8 - i];
        }
    }

    private void ShortIMDCT(Span<float> invec, int inIdx, Span<float> outvec)
    {
        int i;
        Span<float> H = _shortImdct_H, h = _shortImdct_h, even_idct = _shortImdct_evenIdct, odd_idct = _shortImdct_oddIdct;
        float t0, t1, t2;

        /* Preprocess the input to the two 3-point IDCT's */
        var idx = inIdx;
        for (i = 1; i < 6; i++)
        {
            H[i] = invec[idx];
            H[i] += invec[++idx];
        }

        /* 3-point IMDCT */
        t0 = H[4] / 2.0f + invec[inIdx];
        t1 = H[2] * sqrt32;
        even_idct[0] = t0 + t1;
        even_idct[1] = invec[inIdx] - H[4];
        even_idct[2] = t0 - t1;
        /* END 3-point IMDCT */

        /* 3-point IMDCT */
        t2 = H[3] + H[5];

        t0 = (t2) / 2.0f + H[1];
        t1 = (H[1] + H[3]) * sqrt32;
        odd_idct[0] = t0 + t1;
        odd_idct[1] = H[1] - t2;
        odd_idct[2] = t0 - t1;
        /* END 3-point IMDCT */

        /* Post-Twiddle */
        odd_idct[0] *= 0.51763809f;
        odd_idct[1] *= 0.707106781f;
        odd_idct[2] *= 1.931851653f;

        h[0] = (even_idct[0] + odd_idct[0]) * 0.50431448f;
        h[1] = (even_idct[1] + odd_idct[1]) * 0.5411961f;
        h[2] = (even_idct[2] + odd_idct[2]) * 0.630236207f;

        h[3] = (even_idct[2] - odd_idct[2]) * 0.821339816f;
        h[4] = (even_idct[1] - odd_idct[1]) * 1.306562965f;
        h[5] = (even_idct[0] - odd_idct[0]) * 3.830648788f;

        /* Rearrange the 6 values from the IDCT to the output vector */
        outvec[0] = h[3] * EnbMp3Layer3Tables.Windows[2][0];
        outvec[1] = h[4] * EnbMp3Layer3Tables.Windows[2][1];
        outvec[2] = h[5] * EnbMp3Layer3Tables.Windows[2][2];
        outvec[3] = -h[5] * EnbMp3Layer3Tables.Windows[2][3];
        outvec[4] = -h[4] * EnbMp3Layer3Tables.Windows[2][4];
        outvec[5] = -h[3] * EnbMp3Layer3Tables.Windows[2][5];
        outvec[6] = -h[2] * EnbMp3Layer3Tables.Windows[2][6];
        outvec[7] = -h[1] * EnbMp3Layer3Tables.Windows[2][7];
        outvec[8] = -h[0] * EnbMp3Layer3Tables.Windows[2][8];
        outvec[9] = -h[0] * EnbMp3Layer3Tables.Windows[2][9];
        outvec[10] = -h[1] * EnbMp3Layer3Tables.Windows[2][10];
        outvec[11] = -h[2] * EnbMp3Layer3Tables.Windows[2][11];
    }

    // ---- The synthesis: LayerDecoderBase. ----

    private void InversePolyPhase(int channel, Span<float> data)
    {
        int k = _bufOffset[channel] - 32 & 511;
        _bufOffset[channel] = k;
        Span<float> synBuf = _synBuf[channel];
        DCT32(data, synBuf, k);
        BuildUVec(ippuv, synBuf, k);
        DewindowOutput(ippuv, data);
    }

    private void DCT32(Span<float> _in, Span<float> _out, int k)
    {
        ReadOnlySpan<float> cos = EnbMp3Layer3Tables.Cos64;
        int i;

        for (i = 0; i < 16; i++)
        {
            ei32[i] = _in[i] + _in[31 - i];
            oi32[i] = (_in[i] - _in[31 - i]) * cos[2 * i];
        }

        DCT16(ei32, eo32);
        DCT16(oi32, oo32);

        for (i = 0; i < 15; i++)
        {
            _out[2 * i + k] = eo32[i];
            _out[2 * i + 1 + k] = oo32[i] + oo32[i + 1];
        }
        _out[30 + k] = eo32[15];
        _out[31 + k] = oo32[15];
    }

    private void DCT16(Span<float> _in, Span<float> _out)
    {
        ReadOnlySpan<float> cos = EnbMp3Layer3Tables.Cos64;
        float a, b;

        a = _in[0]; b = _in[15];
        ei16[0] = a + b;
        oi16[0] = (a - b) * cos[1];
        a = _in[1]; b = _in[14];
        ei16[1] = a + b;
        oi16[1] = (a - b) * cos[5];
        a = _in[2]; b = _in[13];
        ei16[2] = a + b;
        oi16[2] = (a - b) * cos[9];
        a = _in[3]; b = _in[12];
        ei16[3] = a + b;
        oi16[3] = (a - b) * cos[13];
        a = _in[4]; b = _in[11];
        ei16[4] = a + b;
        oi16[4] = (a - b) * cos[17];
        a = _in[5]; b = _in[10];
        ei16[5] = a + b;
        oi16[5] = (a - b) * cos[21];
        a = _in[6]; b = _in[9];
        ei16[6] = a + b;
        oi16[6] = (a - b) * cos[25];
        a = _in[7]; b = _in[8];
        ei16[7] = a + b;
        oi16[7] = (a - b) * cos[29];

        DCT8(ei16, eo16);
        DCT8(oi16, oo16);

        _out[0] = eo16[0];
        _out[1] = oo16[0] + oo16[1];
        _out[2] = eo16[1];
        _out[3] = oo16[1] + oo16[2];
        _out[4] = eo16[2];
        _out[5] = oo16[2] + oo16[3];
        _out[6] = eo16[3];
        _out[7] = oo16[3] + oo16[4];
        _out[8] = eo16[4];
        _out[9] = oo16[4] + oo16[5];
        _out[10] = eo16[5];
        _out[11] = oo16[5] + oo16[6];
        _out[12] = eo16[6];
        _out[13] = oo16[6] + oo16[7];
        _out[14] = eo16[7];
        _out[15] = oo16[7];
    }

    private void DCT8(Span<float> _in, Span<float> _out)
    {
        ReadOnlySpan<float> cos = EnbMp3Layer3Tables.Cos64;
        /* Even indices */
        ei8[0] = _in[0] + _in[7];
        ei8[1] = _in[3] + _in[4];
        ei8[2] = _in[1] + _in[6];
        ei8[3] = _in[2] + _in[5];

        tmp8[0] = ei8[0] + ei8[1];
        tmp8[1] = ei8[2] + ei8[3];
        tmp8[2] = (ei8[0] - ei8[1]) * cos[7];
        tmp8[3] = (ei8[2] - ei8[3]) * cos[23];
        tmp8[4] = (float)((tmp8[2] - tmp8[3]) * INV_SQRT_2);

        _out[0] = tmp8[0] + tmp8[1];
        _out[2] = tmp8[2] + tmp8[3] + tmp8[4];
        _out[4] = (float)((tmp8[0] - tmp8[1]) * INV_SQRT_2);
        _out[6] = tmp8[4];

        /* Odd indices */
        oi8[0] = (_in[0] - _in[7]) * cos[3];
        oi8[1] = (_in[1] - _in[6]) * cos[11];
        oi8[2] = (_in[2] - _in[5]) * cos[19];
        oi8[3] = (_in[3] - _in[4]) * cos[27];

        tmp8[0] = oi8[0] + oi8[3];
        tmp8[1] = oi8[1] + oi8[2];
        tmp8[2] = (oi8[0] - oi8[3]) * cos[7];
        tmp8[3] = (oi8[1] - oi8[2]) * cos[23];
        tmp8[4] = tmp8[2] + tmp8[3];
        tmp8[5] = (float)((tmp8[2] - tmp8[3]) * INV_SQRT_2);

        oo8[0] = tmp8[0] + tmp8[1];
        oo8[1] = tmp8[4] + tmp8[5];
        oo8[2] = (float)((tmp8[0] - tmp8[1]) * INV_SQRT_2);
        oo8[3] = tmp8[5];

        _out[1] = oo8[0] + oo8[1];
        _out[3] = oo8[1] + oo8[2];
        _out[5] = oo8[2] + oo8[3];
        _out[7] = oo8[3];
    }

    private void BuildUVec(Span<float> u_vec, Span<float> cur_synbuf, int k)
    {
        int i, j, uvp = 0;

        for (j = 0; j < 8; j++)
        {
            for (i = 0; i < 16; i++)
            {
                /* Copy first 32 elements */
                u_vec[uvp + i] = cur_synbuf[k + i + 16];
                u_vec[uvp + i + 17] = -cur_synbuf[k + 31 - i];
            }

            /* k wraps at the synthesis buffer boundary  */
            k = (k + 32) & 511;

            for (i = 0; i < 16; i++)
            {
                /* Copy next 32 elements */
                u_vec[uvp + i + 32] = -cur_synbuf[k + 16 - i];
                u_vec[uvp + i + 48] = -cur_synbuf[k + i];
            }
            u_vec[uvp + 16] = 0;

            /* k wraps at the synthesis buffer boundary  */
            k = (k + 32) & 511;
            uvp += 64;
        }
    }

    private void DewindowOutput(Span<float> u_vec, Span<float> samples)
    {
        for (int i = 0; i < 512; i++)
        {
            u_vec[i] *= EnbMp3Layer3Tables.Dewindow[i];
        }

        for (int i = 0; i < 32; i++)
        {
            float sum = u_vec[i];
            sum += u_vec[i + (1 << 5)];
            sum += u_vec[i + (2 << 5)];
            sum += u_vec[i + (3 << 5)];
            sum += u_vec[i + (4 << 5)];
            sum += u_vec[i + (5 << 5)];
            sum += u_vec[i + (6 << 5)];
            sum += u_vec[i + (7 << 5)];
            sum += u_vec[i + (8 << 5)];
            sum += u_vec[i + (9 << 5)];
            sum += u_vec[i + (10 << 5)];
            sum += u_vec[i + (11 << 5)];
            sum += u_vec[i + (12 << 5)];
            sum += u_vec[i + (13 << 5)];
            sum += u_vec[i + (14 << 5)];
            sum += u_vec[i + (15 << 5)];
            u_vec[i] = sum;
        }

        for (int i = 0; i < 32; i++)
        {
            samples[i] = u_vec[i];
        }
    }
}
