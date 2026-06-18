using System.Collections.Generic;

namespace Automation_API.Domain
{
    public class MacroSvgPreviewResult
    {
        public bool Success { get; set; }
        public int MacroId { get; set; }
        public string MacroName { get; set; }
        public string ResolvedMacroPath { get; set; }
        public string ResolvedDrawingPath { get; set; }
        public string FileType { get; set; }
        public string DxfPath { get; set; }
        public string SvgPath { get; set; }
        public string SvgFragment { get; set; }
        public string SvgDataUrl { get; set; }
        public BoundingBoxInfo BoundingBox { get; set; }
        public double InsertionBaseX { get; set; }
        public double InsertionBaseY { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
        public string RenderViewBox { get; set; }
        public int RenderedEntityCount { get; set; }
        public int InsertCount { get; set; }
        public int ExpandedInsertCount { get; set; }
        public int InternalBlockExpandedCount { get; set; }
        public int ExternalBlockResolvedCount { get; set; }
        public int UnresolvedInsertCount { get; set; }
        public List<string> SkippedEntityTypes { get; set; }
        public List<string> SkippedInsertNames { get; set; }
        public List<string> Warnings { get; set; }
        public string ErrorMessage { get; set; }
        public long ElapsedMs { get; set; }

        public MacroSvgPreviewResult()
        {
            MacroName = string.Empty;
            ResolvedMacroPath = string.Empty;
            ResolvedDrawingPath = string.Empty;
            FileType = string.Empty;
            DxfPath = string.Empty;
            SvgPath = string.Empty;
            SvgFragment = string.Empty;
            SvgDataUrl = string.Empty;
            RenderViewBox = string.Empty;
            BoundingBox = new BoundingBoxInfo();
            SkippedEntityTypes = new List<string>();
            SkippedInsertNames = new List<string>();
            Warnings = new List<string>();
            ErrorMessage = string.Empty;
        }
    }
}
