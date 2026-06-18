using System.Collections.Generic;

namespace Automation_API.Domain
{
    public class PageDrawingPathResolveResult
    {
        public bool Success { get; set; }
        public int PageId { get; set; }
        public string PageName { get; set; }
        public string PageTag { get; set; }
        public string ResolvedPath { get; set; }
        public string FileType { get; set; }
        public string Source { get; set; }
        public List<string> Candidates { get; set; }
        public List<string> Warnings { get; set; }
        public string ErrorMessage { get; set; }
        public long ElapsedMs { get; set; }

        public PageDrawingPathResolveResult()
        {
            PageName = string.Empty;
            PageTag = string.Empty;
            ResolvedPath = string.Empty;
            FileType = string.Empty;
            Source = string.Empty;
            Candidates = new List<string>();
            Warnings = new List<string>();
            ErrorMessage = string.Empty;
        }
    }
}
