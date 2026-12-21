using System.Collections.Generic;
namespace SkeuoPlayer.Core.Theme;
public static partial class LangPack
{
    private const int KeyCount = 206;
    private static readonly string[] Order =
    {
        "AppTitle", "UnknownArtist", "LanguageTooltip", "OpenFolderTooltip", "PickImageTooltip", "AutoColorTooltip", "ThemeTooltip", "CassetteModeTooltip",
        "PlaylistDrawerTooltip", "DrawerTitle", "FavTooltip", "VolumeTooltip", "FolderDialogDescription", "ScanningStatus", "ScanFailedTitle", "NoSupportedFilesStatus",
        "NoSupportedFilesMsg", "InfoTitle", "PickImageTitle", "ImageFilter", "EmptyStageHint", "SettingsTitle", "SectionLibrary", "SectionAppearance",
        "SectionPlayback", "SectionAbout", "MusicFolder", "FolderUnset", "Pick", "RescanLibrary", "RescanShort", "ScanningState",
        "FolderOnlyNeedFolder", "GlassToggle", "GlassSub", "WidgetAnimationRow", "WidgetAnimationSub", "AutoAccent", "AutoAccentSub", "ThemeRow",
        "ThemeSystem", "ThemeLight", "ThemeDark", "PlayModeRow", "ModeRepeatAll", "ModeRepeatOne", "ModeShuffle", "LanguageRow",
        "CloseButton", "AboutUrlLabel", "AboutEntry", "AboutEntrySub", "AboutPermissions", "AboutCopyright", "ExportLogsButton", "LogsExported",
        "LogsExportFailed", "LibraryTitleFavorites", "LibraryTitleHires", "SortLabel", "SortDuration", "SortYear", "EmptyFavorites", "EmptyHires",
        "NotPlaying", "NotificationPlaying", "ActionPrev", "ActionToggle", "ActionNext", "NotificationChannelName", "NotificationChannelDesc", "ActionPlay",
        "ActionPause", "ActionStop", "PlaylistsTitle", "AlbumsTitle", "AddTracks", "PlaylistNameDuplicate", "SortCreated", "SortTrackCount",
        "NewPlaylist", "RenamePlaylist", "DeletePlaylist", "AddToPlaylist", "PlaylistNameHint", "EmptyPlaylists", "EmptyPlaylistTracks", "EmptyAlbums",
        "UnknownAlbum", "DeletePlaylistConfirm", "RemoveFromPlaylist", "LibraryTitleAll", "EmptyAll", "BatteryRow", "BatterySub", "BatteryOpen",
        "SearchHint", "SearchHistoryLabel", "SearchClearHistory", "SearchNoResult", "ModeCycleAction", "FolderOnlyRow", "FolderOnlySub", "AddFolder",
        "RemoveFolder", "FolderEmpty", "SleepRow", "SleepSub", "Sleep15", "Sleep30", "SleepCustom", "SleepOff",
        "Cancel", "SleepOffState", "SleepCustomTitle", "SleepCustomHint", "SleepCustomBad", "SoundEffectsOption", "SoundEffectsSub", "SoundEffectsUnavailable",
        "LibraryTitleRecent", "RecentClear", "EmptyRecent", "EmptyRecentIncognito", "SectionListening", "IncognitoRow", "IncognitoSub", "IncognitoOnToast",
        "RecentLimitRow", "GuessLimitRow", "LimitSetButton", "RecentLimitTitle", "GuessLimitTitle", "LimitBad", "GuessYouLike", "ClearGuess",
        "ClearGuessConfirm", "EmptyGuessTracks", "StoragePermissionTitle", "StoragePermissionMessage", "StoragePermissionGoSettings", "HideStatusBarRow", "HideStatusBarSub", "FontRow",
        "FontCurrentSystem", "FontPick", "FontReset", "FontInvalid", "FontTooLarge", "FontPickFailed", "FontApplied", "FontResetDone",
        "ExportPlaylist", "ImportPlaylist", "PlaylistExported", "PlaylistExportFailed", "PlaylistImportResultTitle", "PlaylistImportFormatError", "PlaylistImportTooLarge", "PlaylistImportFailed",
        "PlaylistImportVerified", "PlaylistImportChanged", "PlaylistImportNoTracks", "ImportedPlaylistDefaultName", "GestureSwitchRow", "GestureSwitchSub", "GestureUp", "GestureDown",
        "GestureLeft", "GestureRight", "GestureActionTitle", "GestureActionNone", "GestureActionPrevious", "GestureActionNext", "GestureActionTogglePlay", "GestureActionOpenLibrary",
        "GestureActionOpenPlaylists", "GestureActionOpenAlbums", "GestureActionOpenSettings",
        "QueueTitle", "PlayNext", "AddToQueue", "RemoveFromQueue", "MoveUp", "MoveDown", "ArtistsTitle", "EmptyArtists", "EmptyQueue", "TrackDetails", "DetailArtist", "DetailAlbum", "DetailAlbumArtist", "DetailComposer", "DetailGenre", "DetailYear", "DetailTrackDisc", "DetailFormat", "DetailSpec", "DetailDuration", "DetailFileSize", "DetailFilePath", "SortArtist", "SortAlbum", "ModeStopAfter", "StayInListRow", "StayInListSub",
    };
    private static readonly Dictionary<string, int> Index = BuildIndex();
    private static readonly Dictionary<string, string[]> Packs = LoadPacks();
    private static Dictionary<string, int> BuildIndex()
    {
        var map = new Dictionary<string, int>(Order.Length);
        for (int i = 0; i < Order.Length; i++) map[Order[i]] = i;
        return map;
    }
    private static Dictionary<string, string[]> LoadPacks()
    {
        var packs = new Dictionary<string, string[]>(32);
        FillData(packs);
        return packs;
    }
    private static void Add(Dictionary<string, string[]> packs, string code, string block)
    {
        try
        {
            var raw = block.Replace("\r", string.Empty).Split('\n');
            int end = raw.Length;
            while (end > 0 && raw[end - 1].Trim().Length == 0) end--;
            if (end != KeyCount) return;
            var values = new string[KeyCount];
            for (int i = 0; i < KeyCount; i++)
            {
                string v = raw[i].Replace("\\n", "\n").Trim();
                values[i] = v.Length == 0 ? string.Empty : v;
            }
            packs[code] = values;
        }
        catch
        {
        }
    }
    public static string T(string code, string key)
    {
        if (string.IsNullOrEmpty(code) || code == "en") return null;
        if (!Packs.TryGetValue(code, out var values)) return null;
        if (!Index.TryGetValue(key, out int i)) return null;
        if (i >= values.Length) return null;
        string v = values[i];
        return string.IsNullOrEmpty(v) ? null : v;
    }
}
