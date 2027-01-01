using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Content.Res;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Util;
using Android.Views;
using Android.Views.InputMethods;
using Android.Widget;
using Android.Window;
using SkeuoPlayer.Android.Audio;
using SkeuoPlayer.Android.Glass;
using SkeuoPlayer.Android.Views;
using SkeuoPlayer.Core.Abstractions;
using SkeuoPlayer.Core.Logic;
using SkeuoPlayer.Core.Model;
using SkeuoPlayer.Core.Theme;
using LayoutOrientation = global::Android.Widget.Orientation;
namespace SkeuoPlayer.Android;
public partial class MainActivity : Activity
{
    private bool HasMountedSource() => _settings?.MountedFolders.Count > 0;

    private void OnLibraryChanged()
    {
        if (IsFinishing || IsDestroyed) return;
        try
        {
            if (_settings?.FolderModeOnly ?? false) LoadFolderModeLibrary();
            else ReloadFromDatabase(false);
        }
        catch { }
    }

    private static string BuildSafSignature(IList<string> mounted)
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < mounted.Count; i++)
        {
            string f = mounted[i];
            if (string.IsNullOrWhiteSpace(f)) continue;
            if (!f.StartsWith("content://", StringComparison.OrdinalIgnoreCase)) continue;
            sb.Append(f.TrimEnd('/')).Append('\n');
        }
        return sb.ToString();
    }

    private List<TrackInfo> ScanSafTrees(IList<string> mounted)
    {
        var list = new List<TrackInfo>();
        for (int i = 0; i < mounted.Count; i++)
        {
            string folder = mounted[i];
            if (string.IsNullOrWhiteSpace(folder)) continue;
            if (!folder.StartsWith("content://", StringComparison.OrdinalIgnoreCase)) continue;
            try
            {
                var treeUri = global::Android.Net.Uri.Parse(folder);
                if (treeUri == null) continue;
                list.AddRange(MediaLibrary.ScanTree(this, treeUri));
            }
            catch { }
        }
        for (int i = 0; i < list.Count; i++)
        {
            var t = list[i];
            try { MediaLibrary.ApplyFileNameTrackNumber(t); } catch { }
            if (t.CoverBytes != null && t.CoverBytes.Length > 256 * 1024)
            {
                try { t.CoverBytes = MediaLibrary.NormalizeCover(t.CoverBytes); } catch { }
            }
        }
        try { MediaLibrary.EnrichMissingMetadata(this, list); } catch { }
        return list;
    }

    private void LoadLibrary(bool forceScan = false)
    {
        bool folderOnly = _settings?.FolderModeOnly ?? false;
        if (folderOnly)
        {
            if (HasAudioPermission) MusicInfoProvider.CallSyncMediaStoreAudio(this);
            LoadFolderModeLibrary();
            return;
        }
        bool hasMounted = _settings?.MountedFolders.Count > 0;
        if (!HasAudioPermission && !hasMounted)
        {
            if (_tracks.Count == 0) ReloadFromDatabase(false);
            return;
        }
        if (forceScan)
        {
            _settingsPage?.SetScanning(true);
            _safSignature = string.Empty;
            _safTracks = null;
            _artAttempted.Clear();
            MusicInfoProvider.ForceFullResync(this, count =>
            {
                if (IsFinishing || IsDestroyed) return;
                _settingsPage?.SetScanning(false);
                ShowToast(I18n.ScanComplete(count));
            });
        }
        else
        {
            MusicInfoProvider.CallSyncMediaStoreAudio(this);
        }
        ReloadFromDatabase(forceScan);
    }

    private void ReloadFromDatabase(bool forceTreeScan)
    {
        var mounted = _settings?.MountedFolders ?? new List<string>();
        string sig = BuildSafSignature(mounted);
        int generation = ++_reloadGeneration;
        System.Threading.Tasks.Task.Run((System.Action)(() =>
        {
            List<TrackInfo> dbRows;
            try { dbRows = MusicInfoProvider.QueryAll(this); }
            catch { dbRows = new List<TrackInfo>(); }
            if (dbRows.Count == 0 && HasAudioPermission)
            {
                try
                {
                    var direct = MediaLibrary.ScanMediaStore(this);
                    if (direct.Count > 0) dbRows = direct;
                }
                catch { }
            }
            var collected = new List<TrackInfo>(dbRows.Count + 32);
            collected.AddRange(dbRows);
            if (sig.Length > 0)
            {
                List<TrackInfo>? trees;
                if (!forceTreeScan && _safTracks != null && string.Equals(_safSignature, sig, StringComparison.Ordinal))
                    trees = _safTracks;
                else
                    trees = ScanSafTrees(mounted);
                if (trees != null)
                {
                    _safTracks = trees;
                    _safSignature = sig;
                    collected.AddRange(trees);
                }
            }
            else
            {
                _safTracks = null;
                _safSignature = string.Empty;
            }
            RunOnUiThread(() =>
            {
                if (generation != _reloadGeneration) return;
                if (IsFinishing || IsDestroyed) return;
                ApplyLibrary(collected);
            });
        }));
    }

    private void ApplyLibrary(List<TrackInfo> collected)
    {
        ReplaceTracks(collected);
        if (_tracks.Count == 0) RefreshLibraryAfterClear();
        StartAlbumArtPass();
        TryPlayPendingOpen();
    }

    private void LoadFolderModeLibrary()
    {
        var mounted = _settings?.MountedFolders?.ToList() ?? new List<string>();
        int generation = ++_reloadGeneration;
        if (mounted.Count == 0)
        {
            ApplyLibrary(new List<TrackInfo>());
            return;
        }
        _settingsPage?.SetScanning(true);
        System.Threading.Tasks.Task.Run((System.Action)(() =>
        {
            var collected = new List<TrackInfo>();
            try
            {
                for (int i = 0; i < mounted.Count; i++)
                {
                    if (generation != _reloadGeneration) return;
                    string folder = mounted[i];
                    if (string.IsNullOrWhiteSpace(folder)) continue;
                    try
                    {
                        if (folder.StartsWith("content://", StringComparison.OrdinalIgnoreCase))
                        {
                            var treeUri = global::Android.Net.Uri.Parse(folder);
                            if (treeUri != null) collected.AddRange(MediaLibrary.ScanTree(this, treeUri));
                        }
                        else
                        {
                            var part = MusicInfoProvider.QueryFolder(this, folder);
                            if (part.Count == 0) part = new LibraryManager().ScanFolder(folder);
                            collected.AddRange(part);
                        }
                    }
                    catch { }
                }
                for (int i = 0; i < collected.Count; i++)
                {
                    if (generation != _reloadGeneration) return;
                    var t = collected[i];
                    try { MediaLibrary.ApplyFileNameTrackNumber(t); } catch { }
                    if (t.CoverBytes != null && t.CoverBytes.Length > 256 * 1024)
                    {
                        try { t.CoverBytes = MediaLibrary.NormalizeCover(t.CoverBytes); } catch { }
                    }
                }
                try { MediaLibrary.EnrichMissingMetadata(this, collected); } catch { }
            }
            catch { }
            RunOnUiThread(() =>
            {
                if (generation != _reloadGeneration) return;
                if (IsFinishing || IsDestroyed) return;
                _settingsPage?.SetScanning(false);
                ApplyLibrary(collected);
            });
        }));
    }

    private void ReplaceTracks(List<TrackInfo> collected)
    {
        var cur = _controller?.CurrentTrack;
        string? curPath = cur?.FilePath;
        if (cur != null) _restoreApplied = true;
        _tracks.Clear();
        _controller?.ResetPlaylist(_tracks);
        _controller?.RebaseIndex(curPath);
        MergeTracks(collected, persist: true);
        if (string.IsNullOrWhiteSpace(curPath) || cur == null || _controller == null) return;
        bool curPresent = false;
        for (int i = 0; i < _tracks.Count; i++)
        {
            if (string.Equals(_tracks[i].FilePath, curPath, StringComparison.OrdinalIgnoreCase))
            {
                curPresent = true;
                break;
            }
        }
        if (!curPresent)
        {
            if (!MediaLibrary.IsExcludedTrack(cur))
            {
                _tracks.Add(cur);
            }
            else
            {
                _controller.Stop();
                _controller.ResetPlaylist(_tracks);
                _controller.RebaseIndex(string.Empty);
                return;
            }
        }
        _controller.ResetPlaylist(_tracks);
        _controller.RebaseIndex(curPath);
        if (_controller.CurrentIndex >= 0)
        {
            RestorePlaybackView();
            var nowTrack = _controller.CurrentTrack;
            if (nowTrack != null)
            {
                long dur = _controller.TotalDurationMs > 0 ? _controller.TotalDurationMs : nowTrack.DurationMs;
                PlaybackKeepAliveService.UpdateNowPlaying(
                    nowTrack.DisplayTitle, nowTrack.DisplayArtist, nowTrack.Album, dur, nowTrack.CoverBytes);
            }
        }
    }

    private void StartAlbumArtPass()
    {
        if (_tracks.Count == 0) return;
        var snapshot = _tracks.ToArray();
        HashSet<long> attempted;
        try { attempted = MusicInfoProvider.GetAttemptedAlbumIds(this); }
        catch { attempted = new HashSet<long>(); }
        var pending = new List<TrackInfo>();
        for (int i = 0; i < snapshot.Length; i++)
        {
            var t = snapshot[i];
            if (t == null || t.MediaStoreAlbumId <= 0) continue;
            if (t.CoverBytes != null && t.CoverBytes.Length > 0) continue;
            if (attempted.Contains(t.MediaStoreAlbumId) || _artAttempted.Contains(t.MediaStoreAlbumId)) continue;
            _artAttempted.Add(t.MediaStoreAlbumId);
            pending.Add(t);
            if (pending.Count >= MediaLibrary.AlbumArtBudget) break;
        }
        if (pending.Count == 0) return;
        System.Threading.Tasks.Task.Run((System.Action)(() =>
        {
            try { MediaLibrary.FillAlbumArt(this, pending, MediaLibrary.AlbumArtBudget); } catch { }
            try { MusicInfoProvider.SaveAlbumArt(this, pending); } catch { }
            var fetched = new Dictionary<long, byte[]>();
            for (int i = 0; i < pending.Count; i++)
            {
                var t = pending[i];
                if (t.CoverBytes != null && t.CoverBytes.Length > 0 && t.MediaStoreAlbumId > 0)
                    fetched[t.MediaStoreAlbumId] = t.CoverBytes;
            }
            if (fetched.Count > 0)
            {
                for (int i = 0; i < snapshot.Length; i++)
                {
                    var t = snapshot[i];
                    if (t == null || t.MediaStoreAlbumId <= 0) continue;
                    if (t.CoverBytes != null && t.CoverBytes.Length > 0) continue;
                    if (fetched.TryGetValue(t.MediaStoreAlbumId, out byte[]? art) && art != null && art.Length > 0)
                        t.CoverBytes = art;
                }
            }
            RunOnUiThread(() =>
            {
                if (UiGone) return;
                if (IsLibraryVisible) _libraryPage?.Refresh();
                if (_stage?.Track != null && (_stage.Cover == null) &&
                    (_stage.Track.CoverBytes != null && _stage.Track.CoverBytes.Length > 0))
                {
                    _stage.Cover = DecodeCover(_stage.Track.CoverBytes);
                    _stage.Invalidate();
                }
            });
        }));
    }

    private void MergeTracks(List<TrackInfo> collected, bool persist)
    {
        var seenPath = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var byKey = new Dictionary<string, List<TrackInfo>>();
        foreach (var t in _tracks)
        {
            if (string.IsNullOrWhiteSpace(t.FilePath)) continue;
            seenPath.Add(t.FilePath);
            AddToKeyIndex(byKey, t);
        }
        foreach (var t in collected)
        {
            if (string.IsNullOrWhiteSpace(t.FilePath)) continue;
            if (MediaLibrary.IsExcludedTrack(t)) continue;
            if (!seenPath.Add(t.FilePath)) continue;
            var existing = FindDuplicate(byKey, t);
            if (existing != null)
            {
                MergeMetadata(existing, t);
                continue;
            }
            _tracks.Add(t);
            AddToKeyIndex(byKey, t);
        }
        CollapseDuplicates(byKey);
        if (_countLabel != null) _countLabel.Text = $"0/{_tracks.Count}";
        string playingPath = CurrentTrackPath() ?? string.Empty;
        if (playingPath.Length > 0) _controller?.RebaseIndex(playingPath);
        _controller?.RefreshShuffleTracking();
        if (persist) LcdSpectrumCache.PrecomputeLibrary(_tracks);
        if ((_controller?.CurrentIndex ?? -1) >= 0) RestorePlaybackView();
        else TryRestoreLastState();
        if (IsLibraryVisible) _libraryPage?.Refresh();
        if (IsSettingsVisible) _settingsPage?.RefreshLibraryInfo(FolderDisplayText(), _tracks.Count);
        _aboutPage?.RefreshDynamic();
        _onboardingView?.RefreshDynamic();
        if (IsAboutVisible) _aboutPage?.RefreshDynamic();
        _onboardingView?.RefreshDynamic();
        if (persist && _tracks.Count > 0 && _controller?.CurrentIndex < 0)
            PlaybackKeepAliveService.UpdateNowPlaying(
                _tracks[0].DisplayTitle, _tracks[0].DisplayArtist, _tracks[0].Album,
                _tracks[0].DurationMs, _tracks[0].CoverBytes);
    }

    private static string TrackStem(TrackInfo t)
    {
        var n = System.IO.Path.GetFileNameWithoutExtension(t.FileName);
        if (string.IsNullOrWhiteSpace(n)) n = System.IO.Path.GetFileNameWithoutExtension(t.FilePath ?? string.Empty);
        return (n ?? string.Empty).Trim().ToLowerInvariant();
    }

    private static bool IsFilenameFallback(TrackInfo t)
    {
        if (string.IsNullOrWhiteSpace(t.Title)) return true;
        return string.Equals(t.Title.Trim(), TrackStem(t), StringComparison.OrdinalIgnoreCase);
    }

    private static bool SameSong(TrackInfo a, TrackInfo b)
    {
        if (!string.Equals(TrackStem(a), TrackStem(b), StringComparison.OrdinalIgnoreCase)) return false;
        if (a.DurationMs > 0 && b.DurationMs > 0 && Math.Abs(a.DurationMs - b.DurationMs) > 2000) return false;
        if (a.FileSizeBytes > 0 && b.FileSizeBytes > 0 && a.FileSizeBytes != b.FileSizeBytes) return false;
        string albumA = TrackInfo.NormalizeField(a.Album);
        string albumB = TrackInfo.NormalizeField(b.Album);
        if (albumA.Length > 0 && albumB.Length > 0
            && !string.Equals(albumA, albumB, StringComparison.OrdinalIgnoreCase)) return false;
        string artistA = TrackInfo.NormalizeField(a.Artist);
        string artistB = TrackInfo.NormalizeField(b.Artist);
        if (artistA.Length > 0 && artistB.Length > 0
            && !string.Equals(artistA, artistB, StringComparison.OrdinalIgnoreCase)) return false;
        return true;
    }

    private static void AddToKeyIndex(Dictionary<string, List<TrackInfo>> byKey, TrackInfo t)
    {
        var key = TrackStem(t);
        if (key.Length == 0) return;
        if (!byKey.TryGetValue(key, out var list))
        {
            list = new List<TrackInfo>();
            byKey[key] = list;
        }
        list.Add(t);
    }

    private static TrackInfo? FindDuplicate(Dictionary<string, List<TrackInfo>> byKey, TrackInfo t)
    {
        var key = TrackStem(t);
        if (key.Length == 0 || !byKey.TryGetValue(key, out var list)) return null;
        foreach (var candidate in list)
        {
            if (ReferenceEquals(candidate, t)) continue;
            if (SameSong(candidate, t)) return candidate;
        }
        return null;
    }

    private static int MetadataScore(TrackInfo t)
    {
        int score = 0;
        if (!string.IsNullOrEmpty(TrackInfo.NormalizeField(t.Artist))) score++;
        if (!string.IsNullOrEmpty(TrackInfo.NormalizeField(t.Album))) score++;
        if (!string.IsNullOrEmpty(TrackInfo.NormalizeField(t.AlbumArtist))) score++;
        if (!string.IsNullOrEmpty(TrackInfo.NormalizeField(t.Title)) && !IsFilenameFallback(t)) score++;
        if (t.CoverBytes != null && t.CoverBytes.Length > 0) score++;
        return score;
    }

    private static void MergeMetadata(TrackInfo target, TrackInfo other)
    {
        if (string.IsNullOrEmpty(TrackInfo.NormalizeField(target.Artist)) &&
            !string.IsNullOrEmpty(TrackInfo.NormalizeField(other.Artist)))
            target.Artist = other.Artist;
        if (string.IsNullOrEmpty(TrackInfo.NormalizeField(target.AlbumArtist)) &&
            !string.IsNullOrEmpty(TrackInfo.NormalizeField(other.AlbumArtist)))
            target.AlbumArtist = other.AlbumArtist;
        if (string.IsNullOrEmpty(TrackInfo.NormalizeField(target.Composer)) &&
            !string.IsNullOrEmpty(TrackInfo.NormalizeField(other.Composer)))
            target.Composer = other.Composer;
        if (string.IsNullOrEmpty(TrackInfo.NormalizeField(target.Album)) &&
            !string.IsNullOrEmpty(TrackInfo.NormalizeField(other.Album)))
            target.Album = other.Album;
        if (IsFilenameFallback(target) && !IsFilenameFallback(other))
            target.Title = other.Title;
        else if (string.IsNullOrEmpty(TrackInfo.NormalizeField(target.Title)) &&
                 !string.IsNullOrEmpty(TrackInfo.NormalizeField(other.Title)))
            target.Title = other.Title;
        if (target.Year <= 0 && other.Year > 0) target.Year = other.Year;
        if (target.CoverBytes == null && other.CoverBytes != null && other.CoverBytes.Length > 0)
            target.CoverBytes = other.CoverBytes;
    }

    private void CollapseDuplicates(Dictionary<string, List<TrackInfo>> byKey)
    {
        var remove = new HashSet<TrackInfo>();
        foreach (var kv in byKey)
        {
            if (kv.Value.Count < 2) continue;
            TrackInfo best = kv.Value[0];
            foreach (var t in kv.Value)
            {
                if (MetadataScore(t) > MetadataScore(best)) best = t;
            }
            foreach (var t in kv.Value)
            {
                if (ReferenceEquals(t, best)) continue;
                MergeMetadata(best, t);
                remove.Add(t);
            }
        }
        if (remove.Count == 0) return;
        _tracks.RemoveAll(remove.Contains);
    }

    private void RefreshLibraryAfterClear()
    {
        if (_countLabel != null) _countLabel.Text = $"0/{_tracks.Count}";
        if (IsLibraryVisible) _libraryPage?.Refresh();
        if (IsSettingsVisible) _settingsPage?.RefreshLibraryInfo(FolderDisplayText(), _tracks.Count);
        _aboutPage?.RefreshDynamic();
        _onboardingView?.RefreshDynamic();
        if (IsAboutVisible) _aboutPage?.RefreshDynamic();
        _onboardingView?.RefreshDynamic();
    }

    private static string FolderName(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        try
        {
            var uri = global::Android.Net.Uri.Parse(raw);
            string? seg = uri?.LastPathSegment;
            if (!string.IsNullOrWhiteSpace(seg))
                return global::System.Net.WebUtility.UrlDecode(seg!);
        }
        catch
        {
        }
        return raw;
    }

}
