using System;
using System.Collections.Generic;

namespace Automation_API.Domain
{
    public class CircuitConfiguration
    {
        public Guid Id { get; set; }
        public string MacroName { get; set; }
        public int MacroId { get; set; }
        public string MacroType { get; set; }
        public string CircuitIdentification { get; set; }
        public decimal LoadPower { get; set; }
        public string PowerUnit { get; set; }
        public string PhaseMode { get; set; }
        public decimal PowerFactor { get; set; }
        public decimal Voltage { get; set; }
        public decimal Current { get; set; }
        public string Manufacturer { get; set; }
        public string ManufacturerPartReference { get; set; }
        public string ComponentLibraryPath { get; set; }
        public string CircuitDescription { get; set; }
        public int PositionX { get; set; }
        public int PositionY { get; set; }
        public int PageMark { get; set; }
        public string PageTag { get; set; }
        public int PageFileType { get; set; }
        public string PageMode { get; set; }
        public string PageDescription { get; set; }
        public int BookMark { get; set; }
        public string BookDescription { get; set; }
        public double MacroWidth { get; set; }
        public double MacroHeight { get; set; }
        public double MacroMinX { get; set; }
        public double MacroMinY { get; set; }
        public double MacroMaxX { get; set; }
        public double MacroMaxY { get; set; }
        public string PlacementStrategy { get; set; }
        public string LayoutCategory { get; set; }
        public string PlacementSource { get; set; }
        public double SqlPlacementOffsetX { get; set; }
        public double SqlPlacementOffsetY { get; set; }
        public string SqlPlacementDiagnosticJson { get; set; }
        public string ImportStatus { get; set; }
        public int Quantity { get; set; }
        public string OverflowHandlingMode { get; set; }
        public List<SelectedPlacementPlanItem> SelectedPlacementPlan { get; set; }
        public string SelectedPlacementPlanVersion { get; set; }
        public string SelectedPlacementPlanGeneratedAt { get; set; }
        public List<MacroVariableAssignment> MacroVariables { get; set; }

        public CircuitConfiguration()
        {
            Id = Guid.NewGuid();
            MacroName = string.Empty;
            MacroType = string.Empty;
            CircuitIdentification = string.Empty;
            PowerUnit = "kW";
            PhaseMode = "tri";
            PowerFactor = 0.92m;
            Manufacturer = string.Empty;
            ManufacturerPartReference = string.Empty;
            ComponentLibraryPath = string.Empty;
            CircuitDescription = string.Empty;
            PageTag = string.Empty;
            PageMode = string.Empty;
            PageDescription = string.Empty;
            BookDescription = string.Empty;
            PlacementStrategy = string.Empty;
            LayoutCategory = string.Empty;
            PlacementSource = string.Empty;
            SqlPlacementDiagnosticJson = string.Empty;
            ImportStatus = "Pending";
            Quantity = 1;
            OverflowHandlingMode = "current";
            SelectedPlacementPlan = new List<SelectedPlacementPlanItem>();
            SelectedPlacementPlanVersion = string.Empty;
            SelectedPlacementPlanGeneratedAt = string.Empty;
            MacroVariables = new List<MacroVariableAssignment>();
        }
    }
}
