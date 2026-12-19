using System;
using System.Collections.Generic;
using System.Text;

namespace SkeuoPlayer.Android.Audio;

public static class AppLog
{
    private const int MaxEntries = 800;
    private static readonly object _lock = new();
    private static readonly List<string> _entries = new();
    private static string _backend = "unknown";

    public static void SetBackend(string backend)
    {
        lock (_lock) { _backend = string.IsNullOrWhiteSpace(backend) ? "unknown" : backend; }
    }

    public static string Backend
    {
        get { lock (_lock) { return _backend; } }
    }

    public static void Info(string tag, string message) => Record("INFO", tag, message);

    public static void Warn(string tag, string message) => Record("WARN", tag, message);

    public static void Error(string tag, string message) => Record("ERROR", tag, message);

    private static void Record(string level, string tag, string message)
    {
        try
        {
            string line = $"[{DateTime.Now:HH:mm:ss.fff}] [{level}] [{tag}] {message}";
            lock (_lock)
            {
                _entries.Add(line);
                while (_entries.Count > MaxEntries) _entries.RemoveAt(0);
            }
        }
        catch
        {
        }
    }

    public static string Export()
    {
        var sb = new StringBuilder();
        sb.AppendLine("Skeuo Player diagnostic log");
        sb.AppendLine($"Export time: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"Current backend: {Backend}");
        sb.AppendLine("---");
        lock (_lock)
        {
            foreach (var entry in _entries) sb.AppendLine(entry);
        }
        return sb.ToString();
    }
}
