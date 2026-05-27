using Automation_API.Domain;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Automation_API.Services
{
    public class DxfGeometryInfo
    {
        public InsertionBaseInfo InsertionBase { get; set; }
        public PageLimitsInfo PageLimits { get; set; }
        public List<string> Warnings { get; set; }

        public DxfGeometryInfo()
        {
            InsertionBase = new InsertionBaseInfo();
            PageLimits = new PageLimitsInfo();
            Warnings = new List<string>();
        }
    }

    public class DxfGeometryReader
    {
        public DxfGeometryInfo Read(string dxfPath)
        {
            DxfGeometryInfo info = new DxfGeometryInfo();
            if (string.IsNullOrWhiteSpace(dxfPath) || !File.Exists(dxfPath))
            {
                info.Warnings.Add("DXF file not found; insertion base and page limits could not be extracted.");
                return info;
            }

            string[] lines = File.ReadAllLines(dxfPath);
            for (int i = 0; i < lines.Length - 1; i++)
            {
                if (lines[i].Trim() != "9")
                {
                    continue;
                }

                string variable = lines[i + 1].Trim();
                if (variable == "$INSBASE")
                {
                    info.InsertionBase = ReadPoint3(lines, i + 2, "DXF:$INSBASE");
                }
                else if (variable == "$LIMMIN")
                {
                    Point2 min = ReadPoint2(lines, i + 2);
                    Point2 max = FindHeaderPoint(lines, "$LIMMAX");
                    ApplyLimits(info.PageLimits, min, max, "DXF:$LIMMIN/$LIMMAX");
                }
                else if (variable == "$EXTMIN" && !info.PageLimits.IsKnown)
                {
                    Point2 min = ReadPoint2(lines, i + 2);
                    Point2 max = FindHeaderPoint(lines, "$EXTMAX");
                    if (IsValidExtents(min, max))
                    {
                        ApplyLimits(info.PageLimits, min, max, "DXF:$EXTMIN/$EXTMAX");
                    }
                }
            }

            if (!info.InsertionBase.IsKnown)
            {
                info.Warnings.Add("$INSBASE not found in DXF.");
            }

            if (!info.PageLimits.IsKnown)
            {
                info.Warnings.Add("$LIMMIN/$LIMMAX or valid $EXTMIN/$EXTMAX not found in DXF.");
            }

            return info;
        }

        private static InsertionBaseInfo ReadPoint3(string[] lines, int start, string source)
        {
            Point3 point = new Point3();
            for (int i = start; i < lines.Length - 1; i += 2)
            {
                string code = lines[i].Trim();
                if (code == "9" || code == "0") break;
                double value;
                if (!double.TryParse(lines[i + 1].Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out value)) continue;
                if (code == "10") point.X = value;
                else if (code == "20") point.Y = value;
                else if (code == "30") point.Z = value;
            }

            return new InsertionBaseInfo { X = point.X, Y = point.Y, Z = point.Z, Source = source, IsKnown = true };
        }

        private static Point2 FindHeaderPoint(string[] lines, string variable)
        {
            for (int i = 0; i < lines.Length - 1; i++)
            {
                if (lines[i].Trim() == "9" && lines[i + 1].Trim() == variable)
                {
                    return ReadPoint2(lines, i + 2);
                }
            }

            return new Point2 { IsKnown = false };
        }

        private static Point2 ReadPoint2(string[] lines, int start)
        {
            Point2 point = new Point2 { IsKnown = true };
            for (int i = start; i < lines.Length - 1; i += 2)
            {
                string code = lines[i].Trim();
                if (code == "9" || code == "0") break;
                double value;
                if (!double.TryParse(lines[i + 1].Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out value)) continue;
                if (code == "10") point.X = value;
                else if (code == "20") point.Y = value;
            }

            return point;
        }

        private static void ApplyLimits(PageLimitsInfo limits, Point2 min, Point2 max, string source)
        {
            if (!min.IsKnown || !max.IsKnown)
            {
                return;
            }

            limits.MinX = min.X;
            limits.MinY = min.Y;
            limits.MaxX = max.X;
            limits.MaxY = max.Y;
            limits.Source = source;
            limits.IsKnown = limits.Width > 0 && limits.Height > 0;
        }

        private static bool IsValidExtents(Point2 min, Point2 max)
        {
            return min.IsKnown && max.IsKnown &&
                   Math.Abs(min.X) < 1.0E+19 &&
                   Math.Abs(min.Y) < 1.0E+19 &&
                   Math.Abs(max.X) < 1.0E+19 &&
                   Math.Abs(max.Y) < 1.0E+19;
        }

        private struct Point2
        {
            public double X;
            public double Y;
            public bool IsKnown;
        }

        private struct Point3
        {
            public double X;
            public double Y;
            public double Z;
        }
    }
}
