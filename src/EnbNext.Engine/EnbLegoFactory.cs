using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The Lego creation helpers of client_lego_impl.cpp the Legos AuxData handler 00732880 uses: 00729770 (a base
/// asset's render object), 007294D0 (a Lego node by its kind), 00729E00 (the node over a render object), and the bone
/// name chain parse 00843970 with its split 004FC2F0.</summary>
public static class EnbLegoFactory
{
    /// <summary>The chain separator 00843970 splits by (PTR_DAT_00BAECD4 -> \"/\" 00B6E654).</summary>
    public const string ChainSeparator = "/";

    /// <summary>00729770(out, client, asset id, scale) (cdecl): the static default DAT_00BE7D18 / DAT_00BE7D1C is (-1,
    /// none) (its first use sets it and registers 00729970 -> 00729740, which only releases +4). An id above 0:
    /// CreateClientBaseAssetRenderObject 006F5140(id, client, scale, zero hsv); made -> (id, it) holding the creation
    /// reference; none -> the default. An id of 0 or below -> the default.</summary>
    public static (int Id, EnbRenderObjClass? RenderObject) CreateAssetRenderObject(IEnbGameObjectClient? client, int assetId,
        float scale)
    {
        if (assetId > 0)
        {
            var robj = EnbBaseAssetRenderObjectFactory.CreateClientBaseAssetRenderObject(assetId, client as IEnbBaseAssetClient,
                scale, [0f, 0f, 0f]);
            return robj is null ? (-1, null) : (assetId, robj);
        }
        return (-1, null);
    }

    /// <summary>007294D0(out, chain, kind, asset id, client, scale) (cdecl): kind 1 or 2: 00729770(client, id, scale); no
    /// render object or an id below 1 -> none (the render object's reference released); else 00729E00(chain, kind, id, it) and
    /// the render object's reference released. Kind 3: 007294D0 with kind 2. Any other kind: none.</summary>
    public static EnbLegoNode? CreateLego(EnbBoneChainView chain, int kind, int assetId, IEnbGameObjectClient? client,
        float scale)
    {
        switch (kind)
        {
            case 1:
            case 2:
                var (id, robj) = CreateAssetRenderObject(client, assetId, scale);
                if (robj is null || id < 1)
                {
                    robj?.ReleaseRef();
                    return null;
                }
                var node = MakeLego(chain, kind, id, robj);
                robj.ReleaseRef();
                return node;
            case 3:
                return CreateLego(chain, 2, assetId, client, scale);
            default:
                return null;
        }
    }

    /// <summary>00729E00(out, chain, kind, id, render object) (cdecl): an id below 0 -> ReportFailIfTriggered(\"asset_id
    /// &lt; 0\" 00B950F0, 00B950AC, 0x59) and none. Else a 0xA0 node 00729FC0(chain, kind) held (0072E090 stores it
    /// without a reference: the constructor's one; a failed allocation is \"!lego\" 00B950E8, 0x5C), its vt+0x20
    /// (0072A7C0)(id, render object), returned with that one reference.</summary>
    public static EnbLegoNode? MakeLego(EnbBoneChainView chain, int kind, int assetId, EnbRenderObjClass? robj)
    {
        if (assetId < 0)
        {
            EnbLegoNode.ReportFailIfTriggered?.Invoke(0x00B950F0, 0x00B950AC, 0x59);
            return null;
        }
        var node = new EnbLegoNode(chain, kind);
        node.SetRenderObject(assetId, robj);
        return node;
    }

    /// <summary>00843970(text) (the bone name chain from its text): the chain empty (one not empty: \"BoneNameChain
    /// empty\" 0xAF, never with a new one); text equal to the shared \"\" DAT_00BF359C (008436D0 makes it from 00BDA908;
    /// the same bytes and length) -> empty; else 004FC2F0(chain, text, \"/\"). Its one caller (00732880) copies the result
    /// into the controller's chain (00843E80) and frees it: the port fills that chain directly (retail's container, no
    /// temporary).</summary>
    public static unsafe void ParseChain(EnbStdVector<string> chain, byte* text)
        => ParseChain(chain, System.Text.Encoding.Latin1.GetString(System.Runtime.InteropServices.MemoryMarshal.CreateReadOnlySpanFromNullTerminated(text)));

    /// <summary>The same with a text that is a string already.</summary>
    public static void ParseChain(EnbStdVector<string> chain, string text)
    {
        chain.Erase(0, chain.Count);
        if (text.Length == 0) return;
        Split(chain, text, ChainSeparator);
    }

    /// <summary>004FC2F0(out, text, separator) (cdecl): out emptied (004FC7C0); with text: from p = 0, the separator found
    /// from p (004E2C00) -> none: the rest (004C39B0(p, npos)) appended, done; at p: an empty name (\"\" 00BDA908)
    /// appended; else the text from p to it; p = it + the separator's length, until p is the text's length (a separator at
    /// the end appends nothing more).</summary>
    public static void Split(EnbStdVector<string> output, string text, string separator)
    {
        output.Erase(0, output.Count);
        if (text.Length == 0) return;
        int p = 0;
        do
        {
            int at = text.IndexOf(separator, p, StringComparison.Ordinal);
            if (at < 0)
            {
                output.PushBack(text.Substring(p));
                return;
            }
            output.PushBack(at == p ? "" : text.Substring(p, at - p));
            p = separator.Length + at;
        } while (p != text.Length);
    }
}
