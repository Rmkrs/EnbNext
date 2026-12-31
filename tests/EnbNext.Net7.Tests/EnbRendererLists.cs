using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>What the mesh renderer holds on the retail heap for the models that are in its lists: their texture categories, their range records and the list of those. For a test that asks whether something is left: a model
/// comes into the lists when it is drawn for the first time, and when a container is full the next one goes into a new one (0097AE50), where its texture has a category of its own. So this goes up and down with what was drawn;
/// that it goes with the models is asked by EnbMeshComesAgainTests.</summary>
internal static unsafe class EnbRendererLists
{
    public static (uint Blocks, int Handles) Held()
    {
        uint blocks = 0;
        int handles = 0;
        var models = new HashSet<EnbMeshModelClass>();
        if (EnbWW3D.MeshRenderer is not { } renderer) return default;
        void Count(EnbFVFContainer container)
        {
            for (int pass = 0; pass < container.PassCount; pass++)
            {
                var list = container.CategoryList(pass);
                for (var node = list->Sentinel.Next; node != &list->Sentinel; node = node->Next)
                {
                    var category = (EnbTextureCategory*)node->Object;
                    blocks++;
                    handles += 1 + (category->Texture(0) is null ? 0 : 1) + (category->Texture(1) is null ? 0 : 1) + (category->VertexMaterial is null ? 0 : 1);
                    for (var at = category->RangeRecords.Sentinel.Next; at != &category->RangeRecords.Sentinel; at = at->Next)
                    {
                        blocks++;
                        handles++;
                        if (models.Add(((EnbRangeRecord*)at->Object)->Model)) blocks++;
                    }
                }
            }
        }

        for (int i = 0; i < renderer.FvfGroups.Count; i++)
            foreach (var container in renderer.FvfGroups[i]) Count(container);
        foreach (var container in renderer.SkinContainers) Count(container);
        return (blocks, handles);
    }
}
