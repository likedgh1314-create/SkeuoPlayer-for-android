using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Android.OS;

namespace SkeuoPlayer.Android.Audio;

internal static class ListeningStore
{
    private const string Header = "SKLST1";
    private const char Sep = '\t';
    private static readonly object _lock = new object();
    private static readonly List<string> _recent = new List<string>();
    private static readonly Dictionary<string, long> _stats = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
    private static string? _dir;
    private static bool _loaded;
    private static bool _incognito;
    private static int _recentLimit = 100;
    private static int _guessLimit = 10;
    private static Handler? _handler;
    private static Action? _saveAction;
    private static bool _savePending;

    private static string FilePath(string dir) => Path.Combine(dir, "SkeuoPlayer", "listening.txt");

    public static void Initialize(string? dir, int recentLimit, int guessLimit, bool incognito)
    {
        lock (_lock)
        {
            if (!string.IsNullOrWhiteSpace(dir)) _dir = dir;
            _recentLimit = Math.Max(1, Math.Min(10000, recentLimit));
            _guessLimit = Math.Max(1, Math.Min(10000, guessLimit));

            if (!_loaded)
            {
                LoadLocked();
                _loaded = true;
            }

            bool wasIncognito = _incognito;
            _incognito = incognito;

            bool cleared = false;
            if (incognito && (!wasIncognito || _recent.Count > 0 || _stats.Count > 0))
            {
                _recent.Clear();
                _stats.Clear();
                cleared = true;
            }

            bool trimmed = TrimRecentLocked();
            if (cleared) SaveNowLocked();
            else if (trimmed) ScheduleSaveLocked();
        }
    }

    private static void LoadLocked()
    {
        _recent.Clear();
        _stats.Clear();
        if (string.IsNullOrWhiteSpace(_dir)) return;

        try
        {
            string path = FilePath(_dir!);
            if (!File.Exists(path)) return;
            string[] lines = File.ReadAllLines(path, Encoding.UTF8);
            if (lines.Length < 1 || !string.Equals(lines[0].Trim(), Header, StringComparison.Ordinal)) return;

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 1; i < lines.Length; i++)
            {
                string line = lines[i];
                if (string.IsNullOrWhiteSpace(line)) continue;
                string[] f = line.Split(Sep);
                if (f.Length >= 2 && f[0] == "R")
                {
                    string p = f[1];
                    if (!string.IsNullOrWhiteSpace(p) && seen.Add(p)) _recent.Add(p);
                }
                else if (f.Length >= 3 && f[0] == "S")
                {
                    if (long.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long ms) && ms > 0 && !string.IsNullOrWhiteSpace(f[2]))
                    {
                        string p = f[2];
                        if (_stats.TryGetValue(p, out long old)) _stats[p] = old + ms;
                        else _stats[p] = ms;
                    }
                }
            }
        }
        catch
        {
            _recent.Clear();
            _stats.Clear();
        }
    }

    private static bool TrimRecentLocked()
    {
        int remove = _recent.Count - _recentLimit;
        if (remove <= 0) return false;
        _recent.RemoveRange(_recentLimit, remove);
        return true;
    }

    public static void Configure(string? dir, int recentLimit, int guessLimit, bool incognito)
    {
        Initialize(dir, recentLimit, guessLimit, incognito);
    }

    public static bool Incognito
    {
        get { lock (_lock) return _incognito; }
    }

    public static void RecordTrackStart(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        lock (_lock)
        {
            if (_incognito) return;
            string p = path!;
            for (int i = _recent.Count - 1; i >= 0; i--)
            {
                if (string.Equals(_recent[i], p, StringComparison.OrdinalIgnoreCase))
                    _recent.RemoveAt(i);
            }
            _recent.Insert(0, p);
            TrimRecentLocked();
            ScheduleSaveLocked();
        }
    }

    public static void AddPlayTime(string? path, long deltaMs)
    {
        if (string.IsNullOrWhiteSpace(path) || deltaMs <= 0) return;
        lock (_lock)
        {
            if (_incognito) return;
            string p = path!;
            if (_stats.TryGetValue(p, out long old)) _stats[p] = old + deltaMs;
            else _stats[p] = deltaMs;
            ScheduleSaveLocked();
        }
    }

    public static List<string> GetRecent()
    {
        lock (_lock)
        {
            int limit = Math.Max(1, _recentLimit);
            int n = Math.Min(limit, _recent.Count);
            return _recent.GetRange(0, n);
        }
    }

    public static List<string> GetTopPaths(int limit)
    {
        lock (_lock)
        {
            int n = Math.Max(1, Math.Min(limit, 10000));
            var entries = new List<KeyValuePair<string, long>>(_stats);
            entries.Sort((a, b) =>
            {
                int r = b.Value.CompareTo(a.Value);
                return r != 0 ? r : string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase);
            });
            var result = new List<string>();
            for (int i = 0; i < entries.Count && result.Count < n; i++)
            {
                if (entries[i].Value > 0) result.Add(entries[i].Key);
            }
            return result;
        }
    }

    public static void ClearRecent()
    {
        lock (_lock)
        {
            if (_recent.Count == 0) return;
            _recent.Clear();
            SaveNowLocked();
        }
    }

    public static void ClearStats()
    {
        lock (_lock)
        {
            if (_stats.Count == 0) return;
            _stats.Clear();
            SaveNowLocked();
        }
    }

    public static void ClearAll()
    {
        lock (_lock)
        {
            _recent.Clear();
            _stats.Clear();
            SaveNowLocked();
        }
    }

    public static void FlushToDisk()
    {
        lock (_lock)
        {
            try { _handler?.RemoveCallbacks(_saveAction!); } catch { }
            _savePending = false;
            SaveNowLocked();
        }
    }

    private static void ScheduleSaveLocked()
    {
        if (_savePending) return;
        if (Looper.MainLooper == null) { SaveNowLocked(); return; }
        _savePending = true;
        if (_handler == null)
        {
            _handler = new Handler(Looper.MainLooper!);
            _saveAction = () =>
            {
                lock (_lock)
                {
                    _savePending = false;
                    SaveNowLocked();
                }
            };
        }
        try { _handler.PostDelayed(_saveAction!, 4000); }
        catch
        {
            _savePending = false;
            SaveNowLocked();
        }
    }

    private static void SaveNowLocked()
    {
        if (string.IsNullOrWhiteSpace(_dir)) return;
        try
        {
            string path = FilePath(_dir!);
            string? folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder))
                Directory.CreateDirectory(folder);

            var sb = new StringBuilder();
            sb.Append(Header).Append('\n');
            for (int i = 0; i < _recent.Count; i++)
            {
                string p = Clean(_recent[i]);
                if (p.Length > 0) sb.Append("R").Append(Sep).Append(p).Append('\n');
            }
            foreach (var kv in _stats)
            {
                if (kv.Value <= 0 || string.IsNullOrWhiteSpace(kv.Key)) continue;
                string p = Clean(kv.Key);
                if (p.Length == 0) continue;
                sb.Append("S").Append(Sep)
                  .Append(kv.Value.ToString(CultureInfo.InvariantCulture)).Append(Sep)
                  .Append(p).Append('\n');
            }

            string tmp = path + ".tmp";
            File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
            File.Move(tmp, path, true);
        }
        catch { }
    }

    private static string Clean(string? s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        return s!.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');
    }
}
