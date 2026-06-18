namespace Automation_API.Domain
{
    public class BusWireCandidate
    {
        public string Id { get; set; }
        public double X1 { get; set; }
        public double Y1 { get; set; }
        public double X2 { get; set; }
        public double Y2 { get; set; }
        public double Length { get; set; }
        public double TotalSegmentLength { get; set; }
        public int SegmentCount { get; set; }
        public double Angle { get; set; }
        public string Layer { get; set; }
        public string Color { get; set; }
        public string LineType { get; set; }
        public string NearbyText { get; set; }
        public string GuessedPhase { get; set; }
        public double Confidence { get; set; }
        public string Source { get; set; }

        public BusWireCandidate()
        {
            Id = string.Empty;
            Layer = string.Empty;
            Color = string.Empty;
            LineType = string.Empty;
            NearbyText = string.Empty;
            GuessedPhase = string.Empty;
            Source = string.Empty;
        }
    }
}
