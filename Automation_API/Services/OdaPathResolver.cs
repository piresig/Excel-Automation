using System;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Automation_API.Services
{
    public class OdaPathResolver
    {
        public string Resolve()
        {
            string assemblyFolder = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            string[] directCandidates =
            {
                Path.Combine(assemblyFolder ?? string.Empty, "ODA", "ODAFileConverter.exe"),
                Path.Combine(Directory.GetCurrentDirectory(), "ODA", "ODAFileConverter.exe"),
                @"C:\AUTOMATIONS\Excel Automation\Automation_API\ODA\ODAFileConverter.exe"
            };

            foreach (string candidate in directCandidates)
            {
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }

            string odaRoot = @"C:\Program Files\ODA";
            if (!Directory.Exists(odaRoot))
            {
                return null;
            }

            try
            {
                return Directory.GetFiles(odaRoot, "ODAFileConverter.exe", SearchOption.AllDirectories)
                    .OrderByDescending(File.GetLastWriteTimeUtc)
                    .FirstOrDefault();
            }
            catch
            {
                return null;
            }
        }
    }
}
