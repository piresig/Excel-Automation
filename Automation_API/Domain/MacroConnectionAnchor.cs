namespace Automation_API.Domain
{
    public class MacroConnectionAnchor
    {
        public string Name { get; set; }
        public string Phase { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public string Source { get; set; }
        public double Confidence { get; set; }

        public MacroConnectionAnchor()
        {
            Name = string.Empty;
            Phase = string.Empty;
            Source = string.Empty;
        }
    }
}
