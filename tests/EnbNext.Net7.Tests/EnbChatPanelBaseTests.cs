using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The base of the chat's windows and the menu of who can be answered (ui_chat_panel_base.cpp).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbChatPanelBaseTests
{
    /// <summary>The bare base with a model of the chat.</summary>
    private sealed class Panel(EnbSClient client) : EnbChatPanelBase(client, 0xA0)
    {
        public int Moves;
        public EnbUiButtonGadget? Button;
        public EnbWindowBackGadget? Back, Second;
        public override void Load()
        {
            if (!LoadModel("tsi05f\0"u8, default)) return;
            Button = AddButton("DEST_BOX", 5, default);
            Back = AddBack(true, new Vector3(1f, 2f, 0f));
        }
        public bool LoadWithTexts() => LoadModel("tsi05b\0"u8, "fa_tsi05b.ini\0"u8);
        public bool LoadNothing() => LoadModel("not_there\0"u8, default);
        public EnbUiButtonGadget? Add(string name) => AddButton(name, 6, default);
        public void AddSecond() => Second = AddBack(true, default);
        public EnbSliderGadget Slider() => AddSlider(9, true);
        protected override void OnMoved() => Moves++;
        public int Last98 => Value98;
        public void Set98() => Value98 = 3;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void It_has_its_model_with_its_gadgets_and_hangs_on_another() => Rig.With(rig =>
    {
        var client = new EnbChatLineWindowTests.Client();
        var view = new EnbChatLineWindowTests.View();
        view.InitializeClientViewRenderResources();
        rig.Said.Clear();
        void One(bool all)
        {
            var panel = new Panel(client);
            panel.Load();
            panel.SetView(view, false);
            Assert.Equal((1, 2, 1000, 0x55u), (panel.Objects58.Count, panel.Gadgets64.Count, panel.Back!.Sort0C, 0x55u));
            panel.Set98();
            panel.Open();
            Assert.Equal((0, true), (panel.Last98, panel.Model84!.PeekScene() is not null));
            panel.Close();
            var moved = new EnbBackMovedEvent();
            EnbSignalMap.Interface.Emit(panel.Back.SignalKey, panel.Back, ref moved);
            Assert.Equal(1, panel.Moves);
            if (all)
            {
                panel.AddSecond();
                Assert.Null(panel.Second);
                Assert.Null(panel.Add(""));
                Assert.Null(panel.Add("NO SUCH PART"));
                Assert.True(panel.Slider().PastEnd124);
                Assert.Equal(["141", "94", "97"], rig.Said);
                Assert.Equal(3, panel.Gadgets64.Count);
            }
            var other = rig.Assets.CreateRenderObj("tsi05f")!;
            panel.AttachTo(other, "vp0_tl");
            Assert.Equal((0, true), (panel.Objects58.Count, ReferenceEquals(other, panel.Model84.GetContainer())));
            if (all)
            {
                rig.Said.Clear();
                panel.DetachFrom(null);
                panel.AttachTo(null, "x");
                panel.AttachTo(other, "");
                Assert.Equal(["195", "179", "180"], rig.Said);
                Assert.Same(other, panel.Model84.GetContainer());
            }
            if (all)
            {
                panel.DetachFrom(other);
                Assert.Equal((1, true), (panel.Objects58.Count, panel.Model84.GetContainer() is null));
                panel.AttachTo(other, "vp0_tl");
            }
            var (model, back) = (panel.Model84, panel.Back.SignalKey);
            model.AddRef();
            panel.SetView(null, false);
            panel.Release();
            Assert.Equal((1, true, 0), (model.RefCount, model.GetContainer() is null, EnbSignalMap.Interface.SlotCount(back)));
            model.ReleaseRef();
            other.ReleaseRef();
            rig.Said.Clear();
        }
        One(true);
        One(false);
        (uint, uint) Now() => (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbSignalMap.Interface.Count);
        var before = Now();
        for (int i = 0; i < 100; i++) One(false);
        Assert.Equal(before, Now());
        // With a layout file the model has its texts, as long as the window is there.
        int texts = EnbAttachedTexts.Instance!.Count;
        var written = new Panel(client);
        rig.Said.Clear();
        written.LoadWithTexts();
        Assert.Equal((texts + 1, 0), (EnbAttachedTexts.Instance.Count, rig.Said.Count));
        written.Release();
        Assert.Equal(texts, EnbAttachedTexts.Instance.Count);
        rig.Said.Clear();
        var none = new Panel(client);
        Assert.False(none.LoadNothing());
        Assert.Contains("162", rig.Said);
        Assert.Null(none.Model84);
        none.Release();
        view.ReleaseClientViewRenderResources();
        view.Destroy();
    });

    /// <summary>As the window hears of a press.</summary>
    private static void Press(EnbUiView view, EnbGadget gadget)
    {
        EnbInputEvent e = default;
        gadget.OnEvent(ref e, 0f, 0f, 1);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void The_menu_has_the_names_it_is_given() => Rig.With(rig =>
    {
        var client = new EnbChatLineWindowTests.Client();
        var view = new EnbChatLineWindowTests.View();
        view.InitializeClientViewRenderResources();
        var sounds = new List<string>();
        var saved = EnbRslSoundSystem.LoadAudioResource;
        EnbRslSoundSystem.LoadAudioResource = (name, mode) => { sounds.Add(Encoding.Latin1.GetString(name) + " " + mode); return null; };
        var names = new EnbHeapString[5];
        for (int i = 0; i < 5; i++) fixed (byte* bytes = Encoding.ASCII.GetBytes("Somebody " + i + "\0")) names[i].Construct(bytes);
        rig.Said.Clear();
        void One(int count)
        {
            var menu = new EnbChatReplyMenu(client);
            menu.SetView(view, false);
            menu.SetNames(names.AsSpan(0, count));
            uint filled = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
            menu.SetNames(names.AsSpan(0, 5));
            menu.SetNames(names.AsSpan(0, count));
            Assert.Equal((count, count + 1, filled), (menu.Count, menu.Gadgets64.Count, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks()));
            Assert.Equal(0x55u, menu.Back90.EventMask10);
            menu.Open();
            Assert.True(menu.Open7C);
            float below = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                Assert.Equal("Somebody " + i, EnbInstalledInterfaceRig.TextOf(menu.GetText(i)));
                // Below each other, each in its frame, and a press on it is its own.
                ((EnbDynamicObjectGadget)menu.GetGadget(i)).Dynamic64!.GetBox30(out var box);
                var text = menu.GetText(i).GetBoundingBox();
                Assert.InRange(text.Center.Y, box.Center.Y - box.Extent.Y, box.Center.Y + box.Extent.Y);
                Assert.True(text.Center.Y < below, i + " " + text.Center.Y);
                below = text.Center.Y;
                Assert.Same(menu.GetGadget(i), EnbSymbolChatTests.FirstUnder(view, (box.Center.X + 320f) / 640f, (240f - box.Center.Y) / 480f));
                Assert.True(EnbSymbolChatTests.Press(view, menu.GetGadget(i)));
                Assert.Equal((i + 1, "fontclick.wav 2"), (menu.TakeChosen(), string.Join("|", sounds.Skip(1))));
                sounds.RemoveAt(1);
            }
            menu.SetNames(names.AsSpan(0, 1)); // not while it is open
            Assert.Equal(count, menu.Count);
            var middle = menu.Window88.GetMiddle();
            Assert.InRange(middle.X, -320f, -100f); // the mouse is at the upper left corner, and the menu stays on the screen
            Assert.InRange(middle.Y, 100f, 240f);
            Assert.Equal(-1001, menu.GetGadget(0).Sort0C);
            Assert.Equal(0, menu.TakeChosen());
            Assert.False(menu.OnAction(0));
            Assert.True(menu.OnAction(2));
            Assert.Equal((2, 0), (menu.TakeChosen(), menu.TakeChosen()));
            Assert.Equal(["fontclick.wav 2", "fontclick.wav 2"], sounds);
            sounds.Clear();
            if (count % 2 == 0) menu.Close();
            menu.SetView(null, false);
            menu.Release();
        }
        One(3);
        One(2);
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint before = heap->GetUsedBlocks();
        for (int i = 0; i < 100; i++) One(1 + i % 5);
        Assert.Equal(before, heap->GetUsedBlocks());
        Assert.Empty(rig.Said);
        foreach (ref var name in names.AsSpan()) name.Destruct();
        EnbRslSoundSystem.LoadAudioResource = saved;
        view.ReleaseClientViewRenderResources();
        view.Destroy();
    });
}
