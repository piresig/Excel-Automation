using System.Collections.Generic;

namespace Automation_API.Domain
{
    public class SymbolPreviewResult
    {
        public bool Success { get; set; }
        public string SymbolCode { get; set; }
        public string DwgPath { get; set; }
        public string SelectedDwgPath { get; set; }
        public string SelectedOdaPath { get; set; }
        public string DxfPath { get; set; }
        public string SvgPath { get; set; }
        public string SvgDataUrl { get; set; }
        public string WebViewUrl { get; set; }
        public BoundingBoxInfo BoundingBox { get; set; }
        public int EntityCount { get; set; }
        public int RenderedEntityCount { get; set; }
        public int SkippedEntityCount { get; set; }
        public List<string> SkippedEntityTypes { get; set; }
        public List<string> RenderedEntityTypes { get; set; }
        public List<string> Warnings { get; set; }
        public string ErrorMessage { get; set; }

        public SymbolPreviewResult()
        {
            SymbolCode = string.Empty;
            DwgPath = string.Empty;
            SelectedDwgPath = string.Empty;
            SelectedOdaPath = string.Empty;
            DxfPath = string.Empty;
            SvgPath = string.Empty;
            SvgDataUrl = string.Empty;
            WebViewUrl = string.Empty;
            BoundingBox = new BoundingBoxInfo();
            EntityCount = -1;
            SkippedEntityTypes = new List<string>();
            RenderedEntityTypes = new List<string>();
            Warnings = new List<string>();
            ErrorMessage = string.Empty;
        }
    }
}
