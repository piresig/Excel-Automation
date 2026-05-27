using System;

namespace Automation_API.Domain
{
    public class ProjectConfiguration
    {
        public string Name { get; set; }
        public decimal CommandVoltage { get; set; }
        public decimal PowerVoltage { get; set; }
        public DateTime UpdatedAt { get; set; }

        public ProjectConfiguration()
        {
            Name = "Padrao";
            UpdatedAt = DateTime.Now;
        }
    }
}
