using System;
using System.Collections.Generic;

namespace Automation_API.Domain
{
    public class SymbolPreviewDiagnosticResult
    {
        public bool Success { get; set; }
        public string SymbolCode { get; set; }
        public string ApplicationDataFolder { get; set; }
        public string BlockFolder { get; set; }
        public string ExpectedDwgPath { get; set; }
        public string SelectedDwgPath { get; set; }
        public bool DwgExists { get; set; }
        public long DwgFileSize { get; set; }
        public DateTime? DwgLastWriteTime { get; set; }
        public bool OdaAvailable { get; set; }
        public string OdaExecutablePath { get; set; }
        public string SelectedOdaPath { get; set; }
        public string OdaVersionOrProbeResult { get; set; }
        public string DxfOutputPath { get; set; }
        public bool DxfExists { get; set; }
        public long DxfFileSize { get; set; }
        public DateTime? DxfLastWriteTime { get; set; }
        public bool ConversionSuccess { get; set; }
        public long ConversionElapsedMs { get; set; }
        public string ConversionMessage { get; set; }
        public bool ReaderSuccess { get; set; }
        public long ReaderElapsedMs { get; set; }
        public int EntityCount { get; set; }
        public List<SymbolPreviewEntityTypeCount> EntityTypes { get; set; }
        public List<string> SampleEntities { get; set; }
        public BoundingBoxInfo BoundingBox { get; set; }
        public string GeometrySource { get; set; }
        public List<string> Warnings { get; set; }
        public List<string> Logs { get; set; }
        public string ErrorMessage { get; set; }

        public SymbolPreviewDiagnosticResult()
        {
            SymbolCode = string.Empty;
            ApplicationDataFolder = string.Empty;
            BlockFolder = string.Empty;
            ExpectedDwgPath = string.Empty;
            SelectedDwgPath = string.Empty;
            OdaExecutablePath = string.Empty;
            SelectedOdaPath = string.Empty;
            OdaVersionOrProbeResult = string.Empty;
            DxfOutputPath = string.Empty;
            ConversionMessage = string.Empty;
            EntityCount = -1;
            EntityTypes = new List<SymbolPreviewEntityTypeCount>();
            SampleEntities = new List<string>();
            BoundingBox = new BoundingBoxInfo();
            GeometrySource = string.Empty;
            Warnings = new List<string>();
            Logs = new List<string>();
            ErrorMessage = string.Empty;
        }
    }

    public class SymbolPreviewEntityTypeCount
    {
        public string Type { get; set; }
        public int Count { get; set; }
    }
}
