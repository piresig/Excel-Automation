using System.Collections.Generic;

namespace Automation_API.Domain
{
    public class BusWireGroupCandidate
    {
        public string Id { get; set; }
        public List<BusWireCandidate> Wires { get; set; }
        public List<string> PhasesDetected { get; set; }
        public double AverageSpacing { get; set; }
        public List<double> YPositions { get; set; }
        public double XMin { get; set; }
        public double XMax { get; set; }
        public double Confidence { get; set; }
        public string Reason { get; set; }

        public BusWireGroupCandidate()
        {
            Id = string.Empty;
            Wires = new List<BusWireCandidate>();
            PhasesDetected = new List<string>();
            YPositions = new List<double>();
            Reason = string.Empty;
        }
    }
}
