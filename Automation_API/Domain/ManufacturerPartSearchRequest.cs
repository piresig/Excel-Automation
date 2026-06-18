namespace Automation_API.Domain
{
    public class ManufacturerPartSearchRequest
    {
        public int SlotIndex { get; set; }
        public string SearchText { get; set; }
        public string Manufacturer { get; set; }
        public string ClassificationPath { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
        public string TechnicalCode { get; set; }
        public string DisplayName { get; set; }
        public string Voltage { get; set; }
        public string Current { get; set; }

        public ManufacturerPartSearchRequest()
        {
            SearchText = string.Empty;
            Manufacturer = string.Empty;
            ClassificationPath = string.Empty;
            TechnicalCode = string.Empty;
            DisplayName = string.Empty;
            Voltage = string.Empty;
            Current = string.Empty;
        }
    }
}
