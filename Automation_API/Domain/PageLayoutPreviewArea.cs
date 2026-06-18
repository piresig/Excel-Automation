namespace Automation_API.Domain
{
    public class PageLayoutPreviewArea
    {
        public double MinX { get; set; }
        public double MinY { get; set; }
        public double MaxX { get; set; }
        public double MaxY { get; set; }
        public double Width { get { return MaxX - MinX; } }
        public double Height { get { return MaxY - MinY; } }
        public string Source { get; set; }

        public PageLayoutPreviewArea()
        {
            Source = string.Empty;
        }
    }
}
