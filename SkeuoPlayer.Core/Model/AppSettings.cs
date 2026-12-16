using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using SkeuoPlayer.Core.AudioEffect;

namespace SkeuoPlayer.Core.Model;

public sealed class AppSettings
{
    private static readonly object _fileLock = new object();

    public bool IsDark { get; set; } = true;
    public bool FollowSystemTheme { get; set; } = true;
    public bool AutoCoverAccent { get; set; } = false;
    public float Volume { get; set; } = 0.85f;
    public PlayMode Mode { get; set; } = PlayMode.RepeatAll;
    public bool CassetteMode { get; set; } = false;
    public string ThemeMode { get; set; } = "Default";
    public bool GlassEnabled { get; set; } = false;
    public AudioEffectMode EffectMode { get; set; } = AudioEffectMode.None;
    public string LastFolder { get; set; } = string.Empty;
    public bool FolderModeOnly { get; set; } = false;
    public AppLanguage Language { get; set; } = AppLanguage.ZhCn;
    public string LastTrackPath { get; set; } = string.Empty;
    public long LastPositionMs { get; set; }
    public bool LastWasPlaying { get; set; }
    public List<string> Favorites { get; } = new List<string>();

    public List<string> SearchHistory { get; } = new List<string>();

    public List<string> MountedFolders { get; } = new List<string>();

    public bool AboutSeen { get; set; }

    public const int MaxSearchHistory = 12;

    public void RememberSearch(string keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword)) return;
        string k = keyword.Trim();
        if (k.Length == 0 || k.Length > 60) return;

        for (int i = SearchHistory.Count - 1; i >= 0; i--)
        {
            if (string.Equals(SearchHistory[i], k, StringComparison.OrdinalIgnoreCase))
                SearchHistory.RemoveAt(i);
        }
        SearchHistory.Insert(0, k);
        while (SearchHistory.Count > MaxSearchHistory)
            SearchHistory.RemoveAt(SearchHistory.Count - 1);
    }

    public void AddMountedFolder(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return;
        string f = folder.Trim();
        foreach (var existing in MountedFolders)
        {
            if (string.Equals(existing, f, StringComparison.OrdinalIgnoreCase)) return;
        }
        MountedFolders.Add(f);
    }

    public void RemoveMountedFolder(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return;
        for (int i = MountedFolders.Count - 1; i >= 0; i--)
        {
            if (string.Equals(MountedFolders[i], folder, StringComparison.OrdinalIgnoreCase))
                MountedFolders.RemoveAt(i);
        }
    }

    public static string SettingsDirectory { get; set; }

    private static string GetSettingsFilePath()
    {
        string dir = !string.IsNullOrWhiteSpace(SettingsDirectory)
            ? SettingsDirectory
            : Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Path.Combine(dir, "SkeuoPlayer", "settings.txt");
    }

    public static AppSettings Load()
    {
        lock (_fileLock)
        {
            var s = new AppSettings();
            string path = GetSettingsFilePath();
            if (!File.Exists(path)) return s;

            try
            {
                string text = File.ReadAllText(path, Encoding.UTF8);
                string[] lines = text.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries);
                var favSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var folderSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (string rawLine in lines)
                {
                    string line = rawLine.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;

                    string key = line.Substring(0, eq).Trim();
                    string val = line.Substring(eq + 1);

                    switch (key)
                    {
                        case "IsDark":
                            if (bool.TryParse(val, out bool bDark)) s.IsDark = bDark;
                            break;
                        case "FollowSystemTheme":
                            if (bool.TryParse(val, out bool bFollow)) s.FollowSystemTheme = bFollow;
                            break;
                        case "AutoCoverAccent":
                            if (bool.TryParse(val, out bool bAuto)) s.AutoCoverAccent = bAuto;
                            break;
                        case "Volume":
                            if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out float vol))
                                s.Volume = Math.Max(0f, Math.Min(1f, vol));
                            break;
                        case "Mode":
                            if (Enum.TryParse(val, true, out PlayMode pm)) s.Mode = pm;
                            break;
                        case "CassetteMode":
                            if (bool.TryParse(val, out bool bCass)) s.CassetteMode = bCass;
                            break;
                        case "ThemeMode":
                            if (Enum.TryParse(val, true, out PlayerThemeMode tm)) s.ThemeMode = tm.ToString();
                            break;
                        case "GlassEnabled":
                            if (bool.TryParse(val, out bool bGlass)) s.GlassEnabled = bGlass;
                            break;
                        case "EffectMode":
                            if (Enum.TryParse(val, true, out AudioEffectMode em)) s.EffectMode = em;
                            break;
                        case "LastFolder":
                            s.LastFolder = val;
                            break;
                        case "FolderModeOnly":
                            if (bool.TryParse(val, out bool fmo)) s.FolderModeOnly = fmo;
                            break;
                        case "Language":
                            if (Enum.TryParse(val, true, out AppLanguage lang)) s.Language = lang;
                            break;
                        case "LastTrack":
                            s.LastTrackPath = val;
                            break;
                        case "LastPositionMs":
                            if (long.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out long pos))
                                s.LastPositionMs = Math.Max(0, pos);
                            break;
                        case "LastPlaying":
                            if (bool.TryParse(val, out bool lastPlay)) s.LastWasPlaying = lastPlay;
                            break;
                        case "AboutSeen":
                            if (bool.TryParse(val, out bool aboutSeen)) s.AboutSeen = aboutSeen;
                            break;
                        case "MountedFolder":
                            string mf = val.Trim();
                            if (mf.Length > 0 && folderSeen.Add(mf)) s.MountedFolders.Add(mf);
                            break;
                        case "Favorite":
                            string f = val.Trim();
                            if (f.Length > 0 && favSeen.Add(f))
                                s.Favorites.Add(f);
                            break;
                        case "Search":
                            string kw = val.Trim();
                            if (kw.Length > 0 && s.SearchHistory.Count < MaxSearchHistory)
                                s.SearchHistory.Add(kw);
                            break;
                    }
                }

                if (s.MountedFolders.Count == 0 && !string.IsNullOrWhiteSpace(s.LastFolder))
                    s.MountedFolders.Add(s.LastFolder.Trim());
            }
            catch { }

            return s;
        }
    }

    public void Save()
    {
        lock (_fileLock)
        {
            try
            {
                string path = GetSettingsFilePath();
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                var sb = new StringBuilder();
                sb.Append("IsDark=").Append(IsDark ? "true" : "false").Append('\n');
                sb.Append("FollowSystemTheme=").Append(FollowSystemTheme ? "true" : "false").Append('\n');
                sb.Append("AutoCoverAccent=").Append(AutoCoverAccent ? "true" : "false").Append('\n');
                sb.Append("Volume=").Append(Volume.ToString("0.####", CultureInfo.InvariantCulture)).Append('\n');
                sb.Append("Mode=").Append(Mode.ToString()).Append('\n');
                sb.Append("CassetteMode=").Append(CassetteMode ? "true" : "false").Append('\n');
                sb.Append("ThemeMode=").Append(ThemeMode ?? "Default").Append('\n');
                sb.Append("GlassEnabled=").Append(GlassEnabled ? "true" : "false").Append('\n');
                sb.Append("EffectMode=").Append(EffectMode.ToString()).Append('\n');
                sb.Append("LastFolder=").Append(LastFolder ?? string.Empty).Append('\n');
                sb.Append("FolderModeOnly=").Append(FolderModeOnly ? "true" : "false").Append('\n');
                sb.Append("Language=").Append(Language.ToString()).Append('\n');
                sb.Append("LastTrack=").Append(LastTrackPath ?? string.Empty).Append('\n');
                sb.Append("LastPositionMs=").Append(LastPositionMs.ToString(CultureInfo.InvariantCulture)).Append('\n');
                sb.Append("LastPlaying=").Append(LastWasPlaying ? "true" : "false").Append('\n');
                sb.Append("AboutSeen=").Append(AboutSeen ? "true" : "false").Append('\n');

                var folderSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string f in MountedFolders)
                {
                    if (string.IsNullOrWhiteSpace(f)) continue;
                    string trimmed = f.Trim();
                    if (folderSeen.Add(trimmed))
                        sb.Append("MountedFolder=").Append(trimmed.Replace('\n', ' ').Replace('\r', ' ')).Append('\n');
                }

                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string f in Favorites)
                {
                    if (string.IsNullOrWhiteSpace(f)) continue;
                    string trimmed = f.Trim();
                    if (seen.Add(trimmed))
                        sb.Append("Favorite=").Append(trimmed).Append('\n');
                }

                foreach (string k in SearchHistory)
                {
                    if (string.IsNullOrWhiteSpace(k)) continue;
                    sb.Append("Search=").Append(k.Trim().Replace('\n', ' ').Replace('\r', ' ')).Append('\n');
                }

                var utf8Bom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
                File.WriteAllText(path, sb.ToString(), utf8Bom);
            }
            catch { }
        }
    }
}
