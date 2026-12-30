namespace MoonwellEditor.MapScript;

/// <summary>
/// The C runtime's <c>qsort</c>, Microsoft's, with which World Editor lists a map's items and destructables by type. It does
/// not keep the order of those of one type, so only this very sort gives World Editor's. Checked against every map of the
/// install.
/// </summary>
internal static class CrtSort
{
    /// <summary>Sorts <paramref name="items"/> in place.</summary>
    public static void Sort<T>(T[] items, Comparison<T> compare)
    {
        void Swap(int a, int b) => (items[a], items[b]) = (items[b], items[a]);
        if (items.Length < 2)
        {
            return;
        }

        var stack = new Stack<(int Lo, int Hi)>();
        var (lo, hi) = (0, items.Length - 1);
        while (true)
        {
            var size = hi - lo + 1;
            if (size <= 8)
            {
                // Short runs: the largest to the end, again and again.
                for (var end = hi; end > lo; end--)
                {
                    var max = lo;
                    for (var i = lo + 1; i <= end; i++)
                    {
                        max = compare(items[i], items[max]) > 0 ? i : max;
                    }

                    Swap(max, end);
                }
            }
            else
            {
                var mid = lo + (size / 2);
                if (compare(items[lo], items[mid]) > 0)
                {
                    Swap(lo, mid);
                }

                if (compare(items[lo], items[hi]) > 0)
                {
                    Swap(lo, hi);
                }

                if (compare(items[mid], items[hi]) > 0)
                {
                    Swap(mid, hi);
                }

                var (up, down) = (lo, hi);
                while (true)
                {
                    if (mid > up)
                    {
                        do
                        {
                            up++;
                        }
                        while (up < mid && compare(items[up], items[mid]) <= 0);
                    }

                    if (mid <= up)
                    {
                        do
                        {
                            up++;
                        }
                        while (up <= hi && compare(items[up], items[mid]) <= 0);
                    }

                    do
                    {
                        down--;
                    }
                    while (down > mid && compare(items[down], items[mid]) > 0);

                    if (down < up)
                    {
                        break;
                    }

                    Swap(up, down);
                    if (mid == down)
                    {
                        mid = up;
                    }
                }

                down++;
                if (mid < down)
                {
                    do
                    {
                        down--;
                    }
                    while (down > mid && compare(items[down], items[mid]) == 0);
                }

                if (mid >= down)
                {
                    do
                    {
                        down--;
                    }
                    while (down > lo && compare(items[down], items[mid]) == 0);
                }

                if (down - lo >= hi - up)
                {
                    if (lo < down)
                    {
                        stack.Push((lo, down));
                    }

                    if (up < hi)
                    {
                        lo = up;
                        continue;
                    }
                }
                else
                {
                    if (up < hi)
                    {
                        stack.Push((up, hi));
                    }

                    if (lo < down)
                    {
                        hi = down;
                        continue;
                    }
                }
            }

            if (stack.Count == 0)
            {
                return;
            }

            (lo, hi) = stack.Pop();
        }
    }
}
