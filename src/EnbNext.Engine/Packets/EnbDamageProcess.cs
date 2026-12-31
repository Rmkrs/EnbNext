using System.Globalization;
using System.Numerics;
using System.Text.Unicode;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine.Packets;

/// <summary>What the cockpit (MainView +0x1D0) does with the damage the player takes (CockpitQueueIncomingDamageFeedback 00583DC0): the texts rise from the bar of the shield, or with emp from
/// that of the reactor, and a critical hit (3) has a sound. It takes over the counts of both texts.</summary>
public interface IEnbDamageFeedback
{
    void QueueIncomingDamage(EnbInterfaceTextElementRenderObj text, EnbInterfaceTextElementRenderObj? header, int inflicted, bool emp);
}

/// <summary>Process_Packet of 0x64, the damage.</summary>
internal static unsafe class EnbDamageProcess
{
    private const int Critical = 3, Emp = 4;
    private const uint Lasts = 2000;

    /// <summary>ProcessDamagePacket 00738970: a number, and a word above it for a critical hit or an EMP. What hits the player goes to the cockpit, what the player hits hangs on the
    /// victim for two seconds. Not as in retail: the texts go when nobody takes them (the packet is about others, or there is no cockpit); retail never lets go of those.</summary>
    public static bool Damage(EnbPacket* packet, object to)
    {
        var self = (EnbDamagePacket*)packet;
        var client = (EnbClientBase)to;
        (client as EnbSClient)?.HearHit(self);
        if (client.GetPlayerObject() is not { } player)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7FAD4, EnbPacketProcess.File, 0x6B4);
            return true;
        }
        var sclient = (IEnbPacketSClient)client.GetSClient()!;
        if (sclient.MainView1354 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B966C0, EnbPacketProcess.File, 0x6BF);
            return true;
        }
        int me = (int)player.ObjectId;
        int damage = (int)EnbX87.Ftol(self->Damage + 0.5f), modifier = (int)EnbX87.Ftol(self->Modifier);
        Span<byte> number = stackalloc byte[0x40];
        int length;
        if (modifier > 0) Utf8.TryWrite(number, CultureInfo.InvariantCulture, $"{damage} (+{modifier})\0", out length);
        else if (modifier < 0) Utf8.TryWrite(number, CultureInfo.InvariantCulture, $"{damage} ({modifier})\0", out length);
        else Utf8.TryWrite(number, CultureInfo.InvariantCulture, $"{damage}\0", out length);
        var style = self->Type switch
        {
            0 or 1 or 3 when self->Inflicted == Critical => "VictimDamageCritical\0"u8,
            2 => "VictimDamagePlasma\0"u8,
            Emp => "VictimDamageEMP\0"u8,
            5 => "VictimDamageChemical\0"u8,
            _ => "VictimDamageNormal\0"u8,
        };
        var text = new EnbInterfaceTextElementRenderObj(style, null, number[..length]);
        EnbInterfaceTextElementRenderObj? header = null;
        if (self->Inflicted == Critical) header = new(self->Victim == me ? "PlayerCriticalDamageHeader\0"u8 : "VictimCriticalDamageHeader\0"u8, null, "Critical!\0"u8);
        else if (self->Type == Emp) header = new(self->Victim == me ? "PlayerEMPHeader\0"u8 : "VictimEMPHeader\0"u8, null, "EMP\0"u8);

        if (self->Victim == me)
        {
            if (sclient.OwnLabels is { IsModern: true } labels) RiseAtShip(client, sclient, self, text, header, style, labels);
            else if (sclient.DamageFeedback is { } cockpit)
            {
                cockpit.QueueIncomingDamage(text, header, self->Inflicted, self->Type == Emp);
                return true;
            }
        }
        else if (self->Source == me)
        {
            Attach(client, sclient, text, 0f, 0.1f, (uint)self->Victim);
            if (header != null) Attach(client, sclient, header, 0f, 0.2f, (uint)self->Victim);
        }
        text.ReleaseRef();
        header?.ReleaseRef();
        return true;
    }

    // Next's own. In the Modern UI there is no cockpit with bars to rise from: they hang on the player's ship as his own hits hang on their victim, those of the shield on the left and those of the reactor on the right, where retail has its two bars.
    private const float Aside = .06f, NameSize = .75f;

    private static void RiseAtShip(EnbClientBase client, IEnbPacketSClient sclient, EnbDamagePacket* hit, EnbInterfaceTextElementRenderObj text, EnbInterfaceTextElementRenderObj? header, ReadOnlySpan<byte> style, EnbNextLabels labels)
    {
        float side = hit->Type == Emp ? Aside : -Aside;
        PlaceByHalves(text);
        uint me = (uint)hit->Victim, from = (uint)hit->Source;
        Attach(client, sclient, text, side, .1f, me);
        if (header is not null)
        {
            PlaceByHalves(header);
            Attach(client, sclient, header, side, .2f, me);
            EnbCockpitWindow.HearCritical(hit->Inflicted);
        }

        bool first = labels.IsFirstHitOf(from, client.FrameTime, Lasts);
        if (!first || !labels.AttackerNames || from == me || client.FindClientObjectByObjectId(from) is not { IsNamed: true } attacker) return;
        EnbHeapString name = default;
        name.Construct();
        attacker.GetDisplayName(ref name);
        var who = new EnbInterfaceTextElementRenderObj(style, null, new ReadOnlySpan<byte>(name.CStr(), (int)name.Length + 1));
        name.Destruct();
        who.FontScale *= NameSize; // not its scale: the effects of the style change that
        PlaceByHalves(who);
        // Right under the number, half the height of each; the screen is 240 to each side.
        Attach(client, sclient, who, side, .1f - text.GetCharacterSize().Y * (1f + NameSize) / 2f / 240f, me);
        who.ReleaseRef();
    }

    // The Offset of a style is in screens of 640 x 480, made for the bars of the cockpit; here a place is in halves of the picture, and that of the words of the player's would be far above it.
    private static void PlaceByHalves(EnbInterfaceTextElementRenderObj text) => text.Position470 = text.Position47C = new Vector3(text.Style.F34, text.Style.F38, 0f);

    private static void Attach(EnbClientBase client, IEnbPacketSClient sclient, EnbInterfaceTextElementRenderObj text, float side, float up, uint victim)
    {
        if (EnbOwnInterface.IsHidden) return; // Not in the original client: nothing of the interface is seen now
        text.SetReferenceResolution(320f, 240f);
        uint id = (uint)-(int)sclient.TakeOwnEffectId();
        var effect = new EnbAttachedTextEffect(client, id, client.FrameTime, Lasts, 0, text, new Vector2(side, up), Vector3.Zero);
        effect.SetSourceObjectId(victim);
        sclient.AddEffectOverInterface(effect);
    }
}
