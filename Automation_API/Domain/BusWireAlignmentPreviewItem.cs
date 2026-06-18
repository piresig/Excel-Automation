namespace Automation_API.Domain
{
    public class BusWireAlignmentPreviewItem
    {
        public string Kind { get; set; }
        public string Label { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
        public string Color { get; set; }

        public BusWireAlignmentPreviewItem()
        {
            Kind = string.Empty;
            Label = string.Empty;
            Color = string.Empty;
        }
    }
}
