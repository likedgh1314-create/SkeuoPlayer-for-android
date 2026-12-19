namespace SkeuoPlayer.Core.Model;

public sealed class AboutDynamicInfo
{
    public int SdkInt { get; set; } = 24;

    public bool AudioPermissionGranted { get; set; }

    public bool NotificationsEnabled { get; set; }

    public bool BatteryOptimizationIgnored { get; set; }

    public int TrackCount { get; set; }

    public int MountedFolderCount { get; set; }

    public bool FolderModeOnly { get; set; }

    public bool GestureEnabled { get; set; }

    public int GestureBindings { get; set; }

    public bool GlassEnabled { get; set; }

    public bool HideStatusBar { get; set; }

    public bool AutoCoverAccent { get; set; }

    public bool Incognito { get; set; }

    public bool CustomFontActive { get; set; }

    public string CustomFontName { get; set; } = string.Empty;

    public int RecentLimit { get; set; } = 100;

    public int GuessLimit { get; set; } = 10;

    public PlayerThemeMode ThemeMode { get; set; }

    public bool IsDark { get; set; } = true;

    public bool FollowSystemTheme { get; set; } = true;
}
