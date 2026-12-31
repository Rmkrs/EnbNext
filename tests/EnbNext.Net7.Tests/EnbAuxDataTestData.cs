using System.Text;

namespace EnbNext.Net7.Tests;

/// <summary>The data of a 0x1B as a server can write them: the form with three lists (the values that change, and two empty ones). A text has its length before it.</summary>
internal static class EnbAuxDataTestData
{
    /// <summary>The number of a value in the tree of a ship.</summary>
    internal const int EngineThrustState = 1921, FirstBuffType = 1349, FirstBuffStays = 1351;

    internal static byte[] Of(params (int Property, object Value)[] values)
    {
        using var to = new MemoryStream();
        using var writer = new BinaryWriter(to);
        writer.Write((byte)0);
        writer.Write(values.Length);
        foreach (var (property, value) in values)
        {
            writer.Write(property);
            switch (value)
            {
                case int number: writer.Write(number); break;
                case float number: writer.Write(number); break;
                case byte number: writer.Write(number); break;
                case string text:
                    writer.Write((ushort)text.Length);
                    writer.Write(Encoding.Latin1.GetBytes(text));
                    break;
                default: throw new ArgumentException(value.GetType().Name);
            }
        }

        writer.Write(0L);
        return to.ToArray();
    }
}
