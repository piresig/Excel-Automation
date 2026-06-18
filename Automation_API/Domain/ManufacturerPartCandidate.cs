namespace Automation_API.Domain
{
    public class ManufacturerPartCandidate
    {
        public string Manufacturer { get; set; }
        public string Reference { get; set; }
        public string Description { get; set; }
        public string Classification { get; set; }
        public string ClassificationPath { get; set; }
        public string Category { get; set; }
        public string Source { get; set; }
        public double? RatedCurrent { get; set; }
        public double? RatedVoltage { get; set; }
        public string CoilVoltage { get; set; }
        public string UtilizationCategory { get; set; }
        public string Poles { get; set; }
        public string ExtraDataJson { get; set; }

        public ManufacturerPartCandidate()
        {
            Manufacturer = string.Empty;
            Reference = string.Empty;
            Description = string.Empty;
            Classification = string.Empty;
            ClassificationPath = string.Empty;
            Category = string.Empty;
            Source = "tew_catalog";
            CoilVoltage = string.Empty;
            UtilizationCategory = string.Empty;
            Poles = string.Empty;
            ExtraDataJson = string.Empty;
        }
    }
}
