namespace Automation_API.Domain
{
    public class UserConfigurations
    {
        public string ApplicationDataFolder { get; set; }

        public bool UseFullPageAutomatically { get; set; }
        public bool UseCustomUsableArea { get; set; }

        public double UsableMinX { get; set; }
        public double UsableMinY { get; set; }
        public double UsableMaxX { get; set; }
        public double UsableMaxY { get; set; }
        public double UsableWidth { get; set; }
        public double UsableHeight { get; set; }

        public double MarginX { get; set; }
        public double MarginY { get; set; }

        public double GapX { get; set; }
        public double GapY { get; set; }

        public double CalibrationOffsetX { get; set; }
        public double CalibrationOffsetY { get; set; }

        public string DefaultSchematicTitleBlock { get; set; }

        public static UserConfigurations CreateDefault()
        {
            return new UserConfigurations
            {
                ApplicationDataFolder = string.Empty,
                UseFullPageAutomatically = true,
                UseCustomUsableArea = false,
                UsableMinX = 0,
                UsableMinY = 40,
                UsableMaxX = 400,
                UsableMaxY = 280,
                UsableWidth = 400,
                UsableHeight = 240,
                MarginX = 10,
                MarginY = 10,
                GapX = 20,
                GapY = 20,
                CalibrationOffsetX = 0,
                CalibrationOffsetY = 0,
                DefaultSchematicTitleBlock = string.Empty
            };
        }
    }

    public class UserPlacementConfiguration
    {
        public string ApplicationDataFolder { get; set; }
        public bool UseFullPageAutomatically { get; set; }
        public bool UseCustomUsableArea { get; set; }
        public double UsableMinX { get; set; }
        public double UsableMinY { get; set; }
        public double UsableMaxX { get; set; }
        public double UsableMaxY { get; set; }
        public string DefaultSchematicTitleBlock { get; set; }
    }
}
