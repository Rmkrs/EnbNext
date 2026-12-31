namespace EnbNext.RetailRender;

/// <summary>The file factory at *PTR_00BC77DC, as 0091D220 calls it.</summary>
public interface IEnbFileFactory
{
    /// <summary>vt+4 Get_File(name).</summary>
    IEnbFileClass? GetFile(string name);
    /// <summary>vt+8 Return_File(file).</summary>
    void ReturnFile(IEnbFileClass file);
}
