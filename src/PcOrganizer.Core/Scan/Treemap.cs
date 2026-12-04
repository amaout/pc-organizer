namespace PcOrganizer.Core.Scan;

public readonly record struct TreemapRect<T>(T Item, double X, double Y, double Width, double Height);

/// <summary>Algorithme « squarified » (Bruls, Huizing, van Wijk) : des rectangles les plus carrés possible.</summary>
public static class Treemap
{
    public static List<TreemapRect<T>> Layout<T>(IReadOnlyList<(T Item, double Value)> items, double x, double y, double width, double height)
    {
        var result = new List<TreemapRect<T>>();
        var list = items.Where(i => i.Value > 0).OrderByDescending(i => i.Value).ToList();
        if (list.Count == 0 || width <= 0 || height <= 0) return result;

        double total = list.Sum(i => i.Value);
        double scale = width * height / total;
        var scaled = list.Select(i => (i.Item, Area: i.Value * scale)).ToList();

        var row = new List<(T Item, double Area)>();
        double rx = x, ry = y, rw = width, rh = height;
        int index = 0;
        while (index < scaled.Count)
        {
            double side = Math.Min(rw, rh);
            var candidate = scaled[index];
            if (row.Count == 0 || Worst(row, side) >= Worst(row.Append(candidate).ToList(), side))
            {
                row.Add(candidate);
                index++;
            }
            else
            {
                Place(row, ref rx, ref ry, ref rw, ref rh, result);
                row.Clear();
            }
        }
        if (row.Count > 0) Place(row, ref rx, ref ry, ref rw, ref rh, result);
        return result;
    }

    private static double Worst<T>(List<(T Item, double Area)> row, double side)
    {
        double sum = row.Sum(r => r.Area);
        double max = row.Max(r => r.Area);
        double min = row.Min(r => r.Area);
        double s2 = side * side;
        double sum2 = sum * sum;
        return Math.Max(s2 * max / sum2, sum2 / (s2 * min));
    }

    private static void Place<T>(List<(T Item, double Area)> row, ref double x, ref double y, ref double w, ref double h, List<TreemapRect<T>> output)
    {
        double sum = row.Sum(r => r.Area);
        if (w >= h)
        {
            // colonne à gauche
            double colWidth = h > 0 ? sum / h : 0;
            double cy = y;
            foreach (var r in row)
            {
                double rhh = colWidth > 0 ? r.Area / colWidth : 0;
                output.Add(new TreemapRect<T>(r.Item, x, cy, colWidth, rhh));
                cy += rhh;
            }
            x += colWidth;
            w -= colWidth;
        }
        else
        {
            // ligne en haut
            double rowHeight = w > 0 ? sum / w : 0;
            double cx = x;
            foreach (var r in row)
            {
                double rww = rowHeight > 0 ? r.Area / rowHeight : 0;
                output.Add(new TreemapRect<T>(r.Item, cx, y, rww, rowHeight));
                cx += rww;
            }
            y += rowHeight;
            h -= rowHeight;
        }
    }
}
