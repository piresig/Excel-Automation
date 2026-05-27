using System;
using System.Collections.Generic;

namespace Automation_API.Domain
{
    public class MacroGeometry
    {
        public int MacroId { get; set; }
        public string MacroName { get; set; }

        public string MacroFolder { get; set; }
        public string DatabasePath { get; set; }

        public double MinX { get; set; }
        public double MinY { get; set; }
        public double MaxX { get; set; }
        public double MaxY { get; set; }

        public double Width { get { return MaxX - MinX; } }
        public double Height { get { return MaxY - MinY; } }

        public double CenterX { get { return MinX + Width / 2.0; } }
        public double CenterY { get { return MinY + Height / 2.0; } }

        public double? SourcePageGridWidth { get; set; }
        public double? SourcePageGridHeight { get; set; }

        public string LayoutCategory { get; set; }
        public string Source { get; set; }
    }

    public class MacroCacheEntry
    {
        public int MacroId { get; set; }
        public string MacroFolder { get; set; }
        public string DatabasePath { get; set; }

        public long DatabaseSize { get; set; }
        public DateTime DatabaseLastWriteTimeUtc { get; set; }

        public MacroGeometry Geometry { get; set; }
        public DateTime AnalyzedAtUtc { get; set; }
    }

    public class MacroGeometryResult
    {
        public bool Success { get; set; }
        public MacroGeometry Geometry { get; set; }
        public string Message { get; set; }
        public List<string> Warnings { get; set; }
        public List<string> Logs { get; set; }

        public string MacroHash { get; set; }
        public string MacroPath { get; set; }
        public string DrawingFile { get; set; }
        public DateTime AnalyzedAtUtc { get; set; }
        public string Source { get; set; }
        public InsertionBaseInfo InsertionBase { get; set; }
        public BoundingBoxInfo BoundingBox { get; set; }
        public OffsetFromInsertionInfo OffsetFromInsertion { get; set; }
        public PageLimitsInfo PageLimits { get; set; }
        public bool FromCache { get; set; }

        public MacroGeometryResult()
        {
            Warnings = new List<string>();
            Logs = new List<string>();
            InsertionBase = new InsertionBaseInfo();
            BoundingBox = new BoundingBoxInfo();
            OffsetFromInsertion = new OffsetFromInsertionInfo();
            PageLimits = new PageLimitsInfo();
            AnalyzedAtUtc = DateTime.UtcNow;
        }
    }

    public class InsertionBaseInfo
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }
        public string Source { get; set; }
        public bool IsKnown { get; set; }
    }

    public class BoundingBoxInfo
    {
        public double MinX { get; set; }
        public double MinY { get; set; }
        public double MaxX { get; set; }
        public double MaxY { get; set; }
        public double Width { get { return MaxX - MinX; } }
        public double Height { get { return MaxY - MinY; } }
        public string Source { get; set; }
        public bool IsKnown { get; set; }
    }

    public class OffsetFromInsertionInfo
    {
        public double MinX { get; set; }
        public double MinY { get; set; }
        public double MaxX { get; set; }
        public double MaxY { get; set; }
        public double CenterX { get; set; }
        public double CenterY { get; set; }
        public bool IsKnown { get; set; }
    }

    public class PageLimitsInfo
    {
        public double MinX { get; set; }
        public double MinY { get; set; }
        public double MaxX { get; set; }
        public double MaxY { get; set; }
        public double Width { get { return MaxX - MinX; } }
        public double Height { get { return MaxY - MinY; } }
        public string Source { get; set; }
        public bool IsKnown { get; set; }
    }
}
