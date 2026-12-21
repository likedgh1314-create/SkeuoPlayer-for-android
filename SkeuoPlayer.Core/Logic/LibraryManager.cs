using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using SkeuoPlayer.Core.Metadata;
using SkeuoPlayer.Core.Model;
namespace SkeuoPlayer.Core.Logic
{
    public class LibraryManager
    {
        public List<TrackInfo> Tracks { get; } = new List<TrackInfo>();
        public string LastFolder { get; set; }
        public bool IncludeSubdirectories { get; set; } = true;
        private static readonly HashSet<string> Supported = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { ".mp3", ".wav", ".flac", ".m4a", ".aac", ".wma", ".ogg", ".oga", ".opus", ".ape", ".alac", ".wv" };
        public static bool IsSupported(string path) =>
            Supported.Contains(Path.GetExtension(path) ?? "");
        public List<TrackInfo> ScanFolder(string folder, IProgress<int> progress = null)
        {
            var results = new List<TrackInfo>();
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) return results;
            LastFolder = folder;
            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(folder, "*.*",
                    IncludeSubdirectories ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);
            }
            catch { return results; }
            int n = 0;
            foreach (var f in files)
            {
                if (!IsSupported(f)) continue;
                try { results.Add(MetadataReader.Read(f)); } catch { }
                n++;
                if ((n & 7) == 0) progress?.Report(n);
            }
            progress?.Report(n);
            results.Sort((a, b) => string.Compare(
                Path.GetFileName(a.FilePath), Path.GetFileName(b.FilePath),
                StringComparison.OrdinalIgnoreCase));
            Tracks.Clear();
            Tracks.AddRange(results);
            return results;
        }
    }
}
