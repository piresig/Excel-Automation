using System.Collections.Generic;

namespace Automation_API.Domain
{
    public class ManufacturerPartLibraryResponse
    {
        public bool Success { get; set; }
        public List<ManufacturerPartSearchResult> Items { get; set; }
        public List<ManufacturerPartLibraryFacet> Manufacturers { get; set; }
        public List<ManufacturerPartLibraryFacet> Classifications { get; set; }
        public int TotalCount { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
        public long ElapsedMs { get; set; }
        public string Message { get; set; }

        public ManufacturerPartLibraryResponse()
        {
            Items = new List<ManufacturerPartSearchResult>();
            Manufacturers = new List<ManufacturerPartLibraryFacet>();
            Classifications = new List<ManufacturerPartLibraryFacet>();
            Message = string.Empty;
        }
    }
}
