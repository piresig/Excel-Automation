using System.Collections.Generic;

namespace Automation_API.Domain
{
    public class RstDetectionAuditRequest
    {
        public string Mode { get; set; }
        public int MacroId { get; set; }
        public string MacroName { get; set; }
        public string DrawingPath { get; set; }
        public string PageDwgPath { get; set; }
        public string ApplicationDataFolder { get; set; }
        public bool IncludeOverlayDxf { get; set; }
    }

    public class RstDetectionAuditResult
    {
        public bool Success { get; set; }
        public string Mode { get; set; }
        public int MacroId { get; set; }
        public string MacroName { get; set; }
        public string ApplicationDataFolder { get; set; }
        public string SourceDrawingPath { get; set; }
        public string DxfPath { get; set; }
        public string AuditDxfPath { get; set; }
        public string SvgDataUrl { get; set; }
        public string Message { get; set; }
        public int MarkerCount { get; set; }
        public int AcceptedMarkerCount { get; set; }
        public int SegmentCount { get; set; }
        public int TextEntityCount { get; set; }
        public string EntityTypeSummary { get; set; }
        public List<RstDetectionMarker> Markers { get; set; }
        public List<string> Warnings { get; set; }
        public List<string> Logs { get; set; }

        public RstDetectionAuditResult()
        {
            Markers = new List<RstDetectionMarker>();
            Warnings = new List<string>();
            Logs = new List<string>();
        }
    }

    public class RstDetectionMarker
    {
        public string Phase { get; set; }
        public string Text { get; set; }
        public string NormalizedText { get; set; }
        public string EntityType { get; set; }
        public string Layer { get; set; }
        public string BlockName { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public double Rotation { get; set; }
        public double Confidence { get; set; }
        public bool Accepted { get; set; }
        public string Reason { get; set; }
        public double NearestSegmentDistance { get; set; }
        public string NearestSegmentOrientation { get; set; }
    }
}
