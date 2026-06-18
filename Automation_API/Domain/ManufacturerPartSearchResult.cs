using System.Collections.Generic;

namespace Automation_API.Domain
{
    public class ManufacturerPartSearchResult
    {
        public string Manufacturer { get; set; }
        public string Reference { get; set; }
        public string Description { get; set; }
        public string Classification { get; set; }
        public string ClassificationPath { get; set; }
        public string Source { get; set; }
        public int Score { get; set; }
        public List<string> ScoreReasons { get; set; }

        public ManufacturerPartSearchResult()
        {
            Manufacturer = string.Empty;
            Reference = string.Empty;
            Description = string.Empty;
            Classification = string.Empty;
            ClassificationPath = string.Empty;
            Source = "TEW_CATALOG";
            ScoreReasons = new List<string>();
        }
    }
}
