using System;
using System.Collections.Generic;
using System.Linq;

namespace RimWorldAccess.Shell
{
    /// <summary>The two headings over and beside one text field, as indexes into the caller's label list, or -1 for a field in no grid.</summary>
    public struct FieldGridHeadings
    {
        public int Row;
        public int Column;
    }

    /// <summary>
    /// Recognises a small table of text fields with its headings along the top and down the left side.
    /// Each heading names a whole row or column, so attaching the nearest label to each field, as the
    /// other caption rules do, leaves most of the fields sharing a name or having none.
    /// </summary>
    public static class FieldGrid
    {
        /// <summary>
        /// Index-aligned with <paramref name="fields"/>. A grid needs at least two rows of the same two
        /// or more columns, and a heading for every row and column; anything less keeps its own captions.
        /// </summary>
        public static FieldGridHeadings[] Compute(IReadOnlyList<LineBox> fields, IReadOnlyList<LineBox> labels)
        {
            var headings = new FieldGridHeadings[fields.Count];
            for (int i = 0; i < headings.Length; i++)
            {
                headings[i] = new FieldGridHeadings { Row = -1, Column = -1 };
            }

            List<List<int>> lines = LinesOf(fields);
            for (int first = 0; first < lines.Count;)
            {
                int end = first + 1;
                while (end < lines.Count && Continues(fields, lines[end - 1], lines[end]))
                {
                    end++;
                }
                if (end - first >= 2 && lines[first].Count >= 2)
                {
                    NameGrid(fields, labels, lines.GetRange(first, end - first), headings);
                }
                first = end;
            }
            return headings;
        }

        private static List<List<int>> LinesOf(IReadOnlyList<LineBox> fields)
        {
            var lines = new List<List<int>>();
            foreach (int i in Enumerable.Range(0, fields.Count).OrderBy(i => fields[i].Y))
            {
                List<int> last = lines.LastOrDefault();
                if (last != null && fields[i].OnLineOf(fields[last[0]]))
                {
                    last.Add(i);
                }
                else
                {
                    lines.Add(new List<int> { i });
                }
            }
            foreach (List<int> line in lines)
            {
                line.Sort((a, b) => fields[a].X.CompareTo(fields[b].X));
            }
            return lines;
        }

        /// <summary>The lower line repeats the upper one's columns less than a field's height below it.</summary>
        private static bool Continues(IReadOnlyList<LineBox> fields, List<int> upper, List<int> lower)
        {
            if (upper.Count != lower.Count || fields[lower[0]].Y - fields[upper[0]].YMax > fields[upper[0]].Height)
            {
                return false;
            }
            for (int c = 0; c < upper.Count; c++)
            {
                LineBox above = fields[upper[c]];
                LineBox below = fields[lower[c]];
                if (Math.Abs(above.X - below.X) > LineBox.EdgeSlack || Math.Abs(above.XMax - below.XMax) > LineBox.EdgeSlack)
                {
                    return false;
                }
            }
            return true;
        }

        private static void NameGrid(IReadOnlyList<LineBox> fields, IReadOnlyList<LineBox> labels,
            List<List<int>> lines, FieldGridHeadings[] headings)
        {
            int[] columns = lines[0].Select(field => HeadingAbove(fields[field], labels)).ToArray();
            int[] rows = lines.Select(line => HeadingBeside(fields[line[0]], labels)).ToArray();
            if (columns.Contains(-1) || rows.Contains(-1)
                || columns.Distinct().Count() < columns.Length || rows.Distinct().Count() < rows.Length)
            {
                return;
            }
            for (int r = 0; r < lines.Count; r++)
            {
                for (int c = 0; c < columns.Length; c++)
                {
                    headings[lines[r][c]] = new FieldGridHeadings { Row = rows[r], Column = columns[c] };
                }
            }
        }

        private static int HeadingAbove(LineBox field, IReadOnlyList<LineBox> labels)
        {
            for (int i = 0; i < labels.Count; i++)
            {
                LineBox label = labels[i];
                float gap = field.Y - label.YMax;
                if (gap >= -LineBox.EdgeSlack && gap < field.Height / 2f
                    && label.CenterX >= field.X && label.CenterX <= field.XMax
                    && label.Width <= field.Width + 2f * LineBox.EdgeSlack)
                {
                    return i;
                }
            }
            return -1;
        }

        private static int HeadingBeside(LineBox field, IReadOnlyList<LineBox> labels)
        {
            int nearest = -1;
            for (int i = 0; i < labels.Count; i++)
            {
                if (labels[i].OnLineOf(field) && labels[i].XMax <= field.X + LineBox.EdgeSlack
                    && (nearest < 0 || labels[i].XMax > labels[nearest].XMax))
                {
                    nearest = i;
                }
            }
            return nearest;
        }
    }
}
