namespace EnbNext.Engine;

/// <summary>The C runtime's qsort as the client links it: SortArrayWithComparator 00A29387(base, num, width, compare)
/// with its short sort 00A294DB and swap 00A29529. Elements are moved whole, as the byte swap moves them.</summary>
public static class EnbCrtQsort
{
    /// <summary>00A29387: num below 2 (unsigned) or width 0 -> nothing. lo = 0, hi = num - 1, an explicit stack of 30
    /// pairs. A range of 8 or fewer elements -> the short sort. Else the middle (lo + size / 2) swapped to lo; loguy
    /// moves up while not past hi and compare(loguy, lo) &lt;= 0, higuy down while above lo and compare(higuy, lo) &gt;= 0;
    /// while higuy is not below loguy they are swapped; then lo swapped with higuy. When (higuy - lo) * width - 1 is
    /// below (hi - loguy) * width: (loguy, hi) pushed when loguy &lt; hi, and with lo + 1 &lt; higuy hi = higuy - 1 and on;
    /// else (lo, higuy - 1) pushed when lo + 1 &lt; higuy, and with loguy &lt; hi lo = loguy and on. Then the next pushed
    /// range, until none is left.</summary>
    public static void Sort<T>(Span<T> a, int width, Func<T, T, int> compare)
    {
        if ((uint)a.Length < 2u || width == 0) return;
        Span<int> loStack = stackalloc int[30];
        Span<int> hiStack = stackalloc int[30];
        int sp = 0;
        int lo = 0, hi = a.Length - 1;
        while (true)
        {
            int size = hi - lo + 1;
            if (size <= 8)
            {
                ShortSort(a, lo, hi, compare);
            }
            else
            {
                Swap(a, lo + size / 2, lo);
                int loguy = lo, higuy = hi + 1;
                while (true)
                {
                    do loguy++; while (loguy <= hi && compare(a[loguy], a[lo]) <= 0);
                    do higuy--; while (higuy > lo && compare(a[higuy], a[lo]) >= 0);
                    if (higuy < loguy) break;
                    Swap(a, loguy, higuy);
                }
                Swap(a, lo, higuy);
                if ((higuy - lo) * width - 1 < (hi - loguy) * width)
                {
                    if (loguy < hi)
                    {
                        loStack[sp] = loguy; hiStack[sp] = hi; sp++;
                    }
                    if (lo + 1 < higuy)
                    {
                        hi = higuy - 1;
                        continue;
                    }
                }
                else
                {
                    if (lo + 1 < higuy)
                    {
                        loStack[sp] = lo; hiStack[sp] = higuy - 1; sp++;
                    }
                    if (loguy < hi)
                    {
                        lo = loguy;
                        continue;
                    }
                }
            }
            sp--;
            if (sp < 0) return;
            lo = loStack[sp];
            hi = hiStack[sp];
        }
    }

    /// <summary>00A294DB(lo, hi, width, compare): while hi is above lo, the largest from lo to hi (a later one replaces
    /// it only when compare(later, largest) &gt; 0) swapped with hi, and hi one down.</summary>
    public static void ShortSort<T>(Span<T> a, int lo, int hi, Func<T, T, int> compare)
    {
        for (; lo < hi; hi--)
        {
            int max = lo;
            for (int p = lo + 1; p <= hi; p++)
                if (compare(a[p], a[max]) > 0) max = p;
            Swap(a, max, hi);
        }
    }

    /// <summary>00A29529(a, b, width): nothing when a is b, else the bytes exchanged.</summary>
    private static void Swap<T>(Span<T> a, int i, int j)
    {
        if (i == j) return;
        (a[i], a[j]) = (a[j], a[i]);
    }
}
