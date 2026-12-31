namespace EnbNext.Presentation;

public static class EnbRetailDialogText
{
    //004F9D90 with the default004F9BF0 flags and cursor index0 used by00588DC0.
    public static string[] Wrap(string text, float limit, Func<char, float> advance)
        => WrapCore(text, limit, advance, true, true);

    private static string[] WrapCore(string text, float limit, Func<char, float> advance, bool escapedNewline, bool trimFinalLine)
        => WrapCore(text, limit, advance, escapedNewline, trimFinalLine, true, 0, out _, out _,out _);

    private static string[] WrapCore(string text, float limit, Func<char, float> advance, bool escapedNewline,
        bool trimFinalLine, bool trimWrappedLines, int caret, out int row, out int column,out int explicitBreaks)
    {
        row = column = explicitBreaks = 0;
        int nul = text.IndexOf('\0');
        if (nul >= 0) text = text[..nul];
        if (text.Length == 0) return [];
        var lines = new List<string>();
        char[] buffer = new char[text.Length + 3];
        int read = 0, write = 0;
        float width = 0;
        while (read < text.Length)
        {
            if (read == caret) { row = lines.Count; column = write; }
            char c = text[read];
            float nextWidth = width + advance(c);
            int newline = 0;
            if (limit <= 0 || nextWidth <= limit)
            {
                if ((escapedNewline && c == '\\' && read + 1 < text.Length && text[read + 1] == 'n') ||
                    (c == '\r' && read + 1 < text.Length && text[read + 1] == '\n')) newline = 2;
                else if (c == '\n') newline = 1;
                else { buffer[write++] = c; read++; width = nextWidth; continue; }
            }
            else
            {
                int oldWrite = write;
                while (write > 0 && buffer[write] != ' ') { write--; read--; }
                if (write > 0)
                {
                    buffer[write + 1] = '\0';
                    read++;
                }
                else
                {
                    if (oldWrite == 0) return [text];
                    read += oldWrite;
                    write = oldWrite;
                }
            }
            if (newline != 0)
            {
                explicitBreaks++;
                for (int i = 0; i < newline; i++) buffer[write++] = ' ';
                read += newline;
            }
            int end = Array.IndexOf(buffer, '\0');
            string wrapped = new(buffer, 0, end < 0 ? buffer.Length : end);
            lines.Add(trimWrappedLines ? wrapped.TrimEnd(' ') : wrapped);
            Array.Clear(buffer);
            write = 0; width = 0;
        }
        if (read <= caret) { row = lines.Count; column = write; }
        if (write != 0)
        {
            string last = new string(buffer, 0, write);
            if (trimFinalLine) last = last.TrimEnd(' ');
            if (last.Length != 0) lines.Add(last);
        }
        while (lines.Count - 1 > row && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
        while (lines.Count <= row) lines.Add("");
        return lines.ToArray();
    }
}
