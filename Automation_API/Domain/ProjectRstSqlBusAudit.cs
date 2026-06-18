using System.Collections.Generic;

namespace Automation_API.Domain
{
    public class ProjectRstSqlBusAuditRequest
    {
        public int ProjectId { get; set; }
        public int PageFileId { get; set; }
        public string PageFileIdSource { get; set; }
        public int PageMark { get; set; }
        public int PageFileType { get; set; }
        public string PageDwgPath { get; set; }
        public string PageName { get; set; }
        public string PageTag { get; set; }
        public List<string> TargetPhases { get; set; }
    }

    public class ProjectRstSqlBusAuditResult
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public string Source { get; set; }
        public string DatabaseName { get; set; }
        public int ProjectId { get; set; }
        public int PageFileId { get; set; }
        public string PageFileIdSource { get; set; }
        public int PageMark { get; set; }
        public int PageFileType { get; set; }
        public string PageDwgPath { get; set; }
        public bool SqlConnectionAvailable { get; set; }
        public bool TablesAvailable { get; set; }
        public int TotalRows { get; set; }
        public string SvgDataUrl { get; set; }
        public string SchemaSummary { get; set; }
        public long ElapsedMs { get; set; }
        public List<ProjectRstSqlPhaseSummary> Phases { get; set; }
        public List<ProjectRstSqlLineSegment> Segments { get; set; }
        public List<string> Warnings { get; set; }
        public List<string> Logs { get; set; }

        public ProjectRstSqlBusAuditResult()
        {
            Source = "sql-server";
            PageFileIdSource = string.Empty;
            Phases = new List<ProjectRstSqlPhaseSummary>();
            Segments = new List<ProjectRstSqlLineSegment>();
            Warnings = new List<string>();
            Logs = new List<string>();
        }
    }

    public class ProjectRstSqlPhaseSummary
    {
        public string Phase { get; set; }
        public int EquipotentialId { get; set; }
        public string Color { get; set; }
        public string SectionOrGauge { get; set; }
        public int SegmentCount { get; set; }
        public int HorizontalCount { get; set; }
        public int VerticalCount { get; set; }
        public string LinkTypeName { get; set; }
        public double MainHorizontalY { get; set; }
        public double MainHorizontalXMin { get; set; }
        public double MainHorizontalXMax { get; set; }
        public bool HasMainHorizontal { get; set; }
    }

    public class ProjectRstSqlLineSegment
    {
        public int LineId { get; set; }
        public int PageFileId { get; set; }
        public int MesId { get; set; }
        public string Handle { get; set; }
        public double StartX { get; set; }
        public double StartY { get; set; }
        public double EndX { get; set; }
        public double EndY { get; set; }
        public int LinkTypeId { get; set; }
        public int EquipotentialId { get; set; }
        public string Phase { get; set; }
        public string Color { get; set; }
        public string SectionOrGauge { get; set; }
        public string LinkTypeName { get; set; }
        public string WireText { get; set; }
        public bool IsHorizontal { get; set; }
        public bool IsVertical { get; set; }
        public double Length { get; set; }
    }
}
