using System.Collections.Generic;

namespace Automation_API.Domain
{
    public class PageLayoutPreviewPage
    {
        public int PageNumber { get; set; }
        public string Description { get; set; }
        public string SvgDataUrl { get; set; }
        public string SvgPath { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
        public PageLayoutPreviewArea UsableArea { get; set; }
        public List<PageLayoutPreviewItem> Items { get; set; }

        public PageLayoutPreviewPage()
        {
            Description = string.Empty;
            SvgDataUrl = string.Empty;
            SvgPath = string.Empty;
            UsableArea = new PageLayoutPreviewArea();
            Items = new List<PageLayoutPreviewItem>();
        }
    }
}
