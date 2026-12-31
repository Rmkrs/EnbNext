using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The container 004A3FF0 and what its vt+0x48 (004A40B0) leaves in the tree. The update policies it makes besides are the server's sending
/// side, which nothing in client.exe reaches. That the policy is named "*" cannot be tested without them: the names are split whatever it is called,
/// and the answer of the comparison is only used there.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbAuxDataPolicyTests
{
    private static EnbAuxDataObject* Tree(bool container)
    {
        var root = EnbRetailHeap.AllocateMemory<EnbAuxDataObject>();
        if (container) EnbAuxDataContainer.Construct(root, 0x55);
        else EnbAuxDataObject.Construct(root, 0x55, EnbInternedText.Intern("Hull"u8));
        return root;
    }

    [Fact]
    public void AContainerHasItsLookUpAndItsNamesSplitWhenItIsFinished()
    {
        foreach (bool container in (bool[])[true, false])
        {
            var root = Tree(container);
            var array = EnbRetailHeap.AllocateMemory<EnbAuxDataObject>();
            EnbAuxDataArray.Construct(array, EnbInternedText.Intern("Slots"u8), 3, 4);
            root->Register(&array->Property);
            root->Property.Vt->FinalizeConstruction(root);
            Assert.Equal((0x55u, 5, "Hull"), (root->ObjectId, root->SubtreeCount, new string((sbyte*)root->Property.Name.Text)));
            var last = array->Begin[2];
            Assert.Equal(("Hull.Slots.2", 4), (new string((sbyte*)last->FullName.Text), last->Index));
            // An object that is no container makes its look-up when somebody asks, and its names stay whole.
            Assert.Equal(container, root->Lookup != null);
            Assert.Equal(container ? (1, 2, 3) : (-1, -1, -1), (root->Property.FullName.Count, array->Property.FullName.Count, last->FullName.Count));
            if (container)
            {
                Assert.Equal("Slots", new string((sbyte*)last->FullName.Part(1)));
                Assert.Equal(5, root->Lookup->PropertyCount);
            }
            // The name a property was made with is never split.
            Assert.Equal((-1, -1), (last->Name.Count, root->Property.Name.Count));
            root->Property.Vt->Delete(&root->Property, 1);
            EnbRetailHeap.FreeMemory(array);
        }
    }
}
