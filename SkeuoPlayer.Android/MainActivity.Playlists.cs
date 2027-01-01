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
    private void ToggleFavoritePath(string path)
    {
        if (_settings == null || string.IsNullOrWhiteSpace(path)) return;
        if (_settings.Favorites.Contains(path)) _settings.Favorites.Remove(path);
        else _settings.Favorites.Add(path);
        try { _settings.Save(); } catch { }
        RefreshFavoriteTint();
        _libraryPage?.Refresh();
        SyncLibraryPlayback();
    }

    private void SavePlaylists()
    {
        try { PlaylistStore.Save(FilesDir?.AbsolutePath, _playlists); } catch { }
    }

    private List<TrackInfo> ResolvePlaylistTracks(CustomPlaylist playlist)
    {
        var result = new List<TrackInfo>();
        if (playlist == null) return result;
        var byPath = new Dictionary<string, TrackInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (var track in _tracks)
        {
            if (track == null || string.IsNullOrWhiteSpace(track.FilePath)) continue;
            byPath[track.FilePath] = track;
        }
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string path in playlist.Paths)
        {
            if (string.IsNullOrWhiteSpace(path) || !seen.Add(path)) continue;
            if (byPath.TryGetValue(path, out var track)) result.Add(track);
        }
        return result;
    }

    private string ResolveTrackFileName(TrackInfo track)
    {
        string path = track.FilePath ?? string.Empty;
        if (path.Length > 0 && _trackFileNameCache.TryGetValue(path, out string? cached))
            return cached;
        string name = string.IsNullOrWhiteSpace(track.FileName) ? string.Empty : track.FileName!.Trim();
        if (name.Length == 0 && path.StartsWith("content://", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var uri = global::Android.Net.Uri.Parse(path);
                if (uri != null && ContentResolver != null)
                {
                    var cursor = ContentResolver.Query(uri,
                        new[] { global::Android.Provider.OpenableColumns.DisplayName }, null, null, null);
                    if (cursor != null)
                    {
                        try
                        {
                            if (cursor.MoveToFirst())
                            {
                                int idx = cursor.GetColumnIndex(global::Android.Provider.OpenableColumns.DisplayName);
                                if (idx >= 0)
                                {
                                    string? value = cursor.GetString(idx);
                                    if (!string.IsNullOrWhiteSpace(value)) name = value!.Trim();
                                }
                            }
                        }
                        finally
                        {
                            try { cursor.Close(); } catch { }
                        }
                    }
                }
            }
            catch
            {
            }
            if (string.IsNullOrWhiteSpace(name))
            {
                try
                {
                    var uri = global::Android.Net.Uri.Parse(path);
                    string? seg = uri?.LastPathSegment;
                    if (!string.IsNullOrWhiteSpace(seg))
                    {
                        string decoded = global::System.Net.WebUtility.UrlDecode(seg);
                        decoded = decoded.Replace('\\', '/');
                        int slash = decoded.LastIndexOf('/');
                        if (slash >= 0) decoded = decoded.Substring(slash + 1);
                        if (decoded.Contains('.') && !IsAllDigits(decoded)) name = decoded;
                    }
                }
                catch
                {
                }
            }
            if (string.IsNullOrWhiteSpace(name)) name = track.DisplayTitle;
        }
        else if (name.Length == 0)
        {
            try { name = System.IO.Path.GetFileName(global::System.Net.WebUtility.UrlDecode(path)); }
            catch { name = System.IO.Path.GetFileName(path) ?? string.Empty; }
        }
        name = PlaylistDocument.CleanField(name);
        if (track.FilePath != null && track.FilePath.Length > 0)
        {
            if (_trackFileNameCache.Count > 20000) _trackFileNameCache.Clear();
            _trackFileNameCache[track.FilePath] = name;
        }
        return name;
    }

    private static bool IsAllDigits(string value)
    {
        if (string.IsNullOrEmpty(value)) return false;
        for (int i = 0; i < value.Length; i++)
        {
            if (!char.IsDigit(value[i])) return false;
        }
        return true;
    }

    private PlaylistDocumentTrack ToDocumentTrack(TrackInfo track)
    {
        return new PlaylistDocumentTrack
        {
            Title = PlaylistDocument.CleanField(track.DisplayTitle),
            Artist = PlaylistDocument.CleanField(track.Artist ?? string.Empty),
            Album = PlaylistDocument.CleanField(track.Album ?? string.Empty),
            DurationMs = Math.Max(0, track.DurationMs),
            FileName = ResolveTrackFileName(track)
        };
    }

    private string ComputePlaylistHash(IList<TrackInfo> tracks)
    {
        var docTracks = new List<PlaylistDocumentTrack>();
        if (tracks != null)
        {
            foreach (var track in tracks)
            {
                if (track != null) docTracks.Add(ToDocumentTrack(track));
            }
        }
        return PlaylistDocument.ComputeSha256(PlaylistDocument.BuildBody(docTracks));
    }

    private void UpdatePlaylistHash(CustomPlaylist playlist)
    {
        if (playlist == null || string.IsNullOrWhiteSpace(playlist.Id)) return;
        if (string.Equals(playlist.Id, PlaylistsPage.GuessPlaylistId, StringComparison.OrdinalIgnoreCase)) return;
        try
        {
            string hash = ComputePlaylistHash(ResolvePlaylistTracks(playlist));
            PlaylistExportStore.SetHash(FilesDir?.AbsolutePath, playlist.Id, hash);
        }
        catch
        {
        }
    }

    private static string BuildPlaylistExportFileName(string? playlistName)
    {
        string raw = PlaylistDocument.CleanHeaderValue(playlistName);
        if (string.IsNullOrWhiteSpace(raw)) raw = "playlist";
        var sb = new StringBuilder();
        foreach (char c in raw)
        {
            if (char.IsControl(c) || c == '/' || c == '\\' || c == ':' || c == '*' ||
                c == '?' || c == '"' || c == '<' || c == '>' || c == '|')
                sb.Append('_');
            else
                sb.Append(c);
        }
        string clean = sb.ToString().Trim().TrimEnd('.');
        if (clean.Length > 60) clean = clean.Substring(0, 60).Trim();
        if (clean.Length == 0) clean = "playlist";
        return clean + ".m3u";
    }

    private void OpenPlaylistExport(CustomPlaylist playlist)
    {
        if (playlist == null || string.IsNullOrWhiteSpace(playlist.Id)) return;
        if (string.Equals(playlist.Id, PlaylistsPage.GuessPlaylistId, StringComparison.OrdinalIgnoreCase)) return;
        try
        {
            var tracks = ResolvePlaylistTracks(playlist);
            string text = PlaylistTextParser.BuildM3u(playlist.Name, tracks);
            _pendingExportPlaylistId = playlist.Id;
            _pendingExportHash = string.Empty;
            _pendingExportBytes = Encoding.UTF8.GetBytes(text);
            var intent = new Intent(Intent.ActionCreateDocument);
            intent.AddCategory(Intent.CategoryOpenable);
            intent.SetType("audio/x-mpegurl");
            intent.PutExtra(Intent.ExtraTitle, BuildPlaylistExportFileName(playlist.Name));
            StartActivityForResult(intent, ReqExportPlaylist);
        }
        catch
        {
            ClearPendingPlaylistExport();
            ShowToast(I18n.PlaylistExportFailed());
        }
    }

    private void ClearPendingPlaylistExport()
    {
        _pendingExportPlaylistId = null;
        _pendingExportHash = null;
        _pendingExportBytes = null;
    }

    private void FinishPlaylistExport(global::Android.Net.Uri uri)
    {
        try
        {
            byte[]? bytes = _pendingExportBytes;
            string? id = _pendingExportPlaylistId;
            string? hash = _pendingExportHash;
            if (bytes == null || string.IsNullOrWhiteSpace(id))
                throw new Exception();
            System.IO.Stream? output = null;
            try { output = ContentResolver?.OpenOutputStream(uri, "wt"); } catch { }
            if (output == null) output = ContentResolver?.OpenOutputStream(uri, "w");
            if (output == null) throw new Exception();
            using (output)
            {
                output.Write(bytes, 0, bytes.Length);
                output.Flush();
            }
            if (!string.IsNullOrWhiteSpace(hash))
                PlaylistExportStore.SetHash(FilesDir?.AbsolutePath, id!, hash!);
            ClearPendingPlaylistExport();
            ShowToast(I18n.PlaylistExported());
        }
        catch
        {
            ClearPendingPlaylistExport();
            ShowToast(I18n.PlaylistExportFailed());
        }
    }

    private void OpenLogExportPicker()
    {
        try
        {
            var header = new StringBuilder();
            header.AppendLine("App: Skeuo Player 1.0");
            header.AppendLine($"Device: {Build.Model} ({Build.Product})");
            header.AppendLine($"SDK: {Build.VERSION.SdkInt}");
            header.AppendLine("---");
            _pendingLogBytes = Encoding.UTF8.GetBytes(header + AppLog.Export());
            var intent = new Intent(Intent.ActionCreateDocument);
            intent.AddCategory(Intent.CategoryOpenable);
            intent.SetType("text/plain");
            intent.PutExtra(Intent.ExtraTitle, $"skeuo_logs_{DateTime.Now:yyyyMMdd_HHmmss}.txt");
            StartActivityForResult(intent, ReqExportLogs);
        }
        catch
        {
            _pendingLogBytes = null;
            ShowToast(I18n.LogsExportFailed());
        }
    }

    private void FinishLogExport(global::Android.Net.Uri uri)
    {
        try
        {
            byte[]? bytes = _pendingLogBytes;
            if (bytes == null) throw new Exception();
            System.IO.Stream? output = null;
            try { output = ContentResolver?.OpenOutputStream(uri, "wt"); } catch { }
            if (output == null) output = ContentResolver?.OpenOutputStream(uri, "w");
            if (output == null) throw new Exception();
            using (output)
            {
                output.Write(bytes, 0, bytes.Length);
                output.Flush();
            }
            _pendingLogBytes = null;
            ShowToast(I18n.LogsExported());
        }
        catch
        {
            _pendingLogBytes = null;
            ShowToast(I18n.LogsExportFailed());
        }
    }

    private void OpenPlaylistImportPicker()
    {
        try
        {
            var intent = new Intent(Intent.ActionOpenDocument);
            intent.AddCategory(Intent.CategoryOpenable);
            intent.SetType("*/*");
            StartActivityForResult(intent, ReqImportPlaylist);
        }
        catch
        {
            ShowToast(I18n.PlaylistImportFailed());
        }
    }

    private string MakeUniquePlaylistName(string? raw)
    {
        string name = PlaylistDocument.CleanHeaderValue(raw);
        if (name.Length == 0) name = I18n.ImportedPlaylistDefaultName();
        if (name.Length > 80) name = name.Substring(0, 80).Trim();
        if (name.Length == 0) name = I18n.ImportedPlaylistDefaultName();
        if (!PlaylistNameExists(name, null)) return name;
        for (int i = 2; i < 10000; i++)
        {
            string candidate = name + " (" + i.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")";
            if (!PlaylistNameExists(candidate, null)) return candidate;
        }
        return name + " " + DateTime.UtcNow.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private void ImportPlaylistFromUri(global::Android.Net.Uri uri)
    {
        try
        {
            const int maxBytes = 8 * 1024 * 1024;
            byte[] data;
            using (var input = ContentResolver?.OpenInputStream(uri))
            {
                if (input == null) throw new Exception();
                using var ms = new System.IO.MemoryStream();
                byte[] buffer = new byte[16384];
                int read;
                int total = 0;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    total += read;
                    if (total > maxBytes)
                    {
                        ShowToast(I18n.PlaylistImportTooLarge());
                        return;
                    }
                    ms.Write(buffer, 0, read);
                }
                data = ms.ToArray();
            }
            string text = Encoding.UTF8.GetString(data).TrimStart('\uFEFF');
            var doc = PlaylistDocument.Parse(text, out string _);
            List<PlaylistDocumentTrack> importTracks;
            string importName;
            bool verified = false;
            if (doc != null)
            {
                importTracks = doc.Tracks;
                importName = doc.Name;
                string? localHash = null;
                if (!string.IsNullOrWhiteSpace(doc.Id))
                    localHash = PlaylistExportStore.GetHash(FilesDir?.AbsolutePath, doc.Id);
                bool localMatches = string.IsNullOrWhiteSpace(localHash) ||
                                    string.Equals(localHash, doc.ComputedSha256, StringComparison.OrdinalIgnoreCase);
                verified = doc.HashMatched && doc.CountMatched && localMatches;
            }
            else
            {
                importTracks = PlaylistTextParser.ParseCommon(text, out importName);
                if (importTracks.Count == 0)
                {
                    ShowToast(I18n.PlaylistImportFormatError());
                    return;
                }
            }
            var match = PlaylistImportMatcher.Match(this, _tracks, importTracks);
            string savedName = string.Empty;
            if (match.Paths.Count > 0)
            {
                string uniqueName = MakeUniquePlaylistName(importName);
                var playlist = new CustomPlaylist
                {
                    Id = PlaylistStore.NewId(),
                    Name = uniqueName,
                    CreatedUtcTicks = DateTime.UtcNow.Ticks
                };
                playlist.Paths.AddRange(match.Paths);
                foreach (var p in match.Paths)
                    playlist.AddedTimes[p] = DateTime.UtcNow.Ticks;
                _playlists.Add(playlist);
                SavePlaylists();
                UpdatePlaylistHash(playlist);
                RefreshPlaylistPages();
                savedName = uniqueName;
            }
            var sb = new StringBuilder();
            sb.AppendLine(verified ? I18n.PlaylistImportVerified() : I18n.PlaylistImportChanged());
            sb.AppendLine(I18n.PlaylistImportStats(match.Paths.Count, match.NotFound));
            if (match.Paths.Count == 0)
                sb.AppendLine(I18n.PlaylistImportNoTracks());
            else if (!string.IsNullOrWhiteSpace(savedName))
                sb.AppendLine(I18n.PlaylistImportSavedAs(savedName));
            var dialog = new AlertDialog.Builder(this)
                .SetTitle(I18n.PlaylistImportResultTitle())
                .SetMessage(sb.ToString().TrimEnd())
                .SetPositiveButton(I18n.Pick(), (_, _) => { })
                .Create();
            ShowDialogWithFont(dialog);
        }
        catch
        {
            ShowToast(I18n.PlaylistImportFailed());
        }
    }

    private void RefreshPlaylistPages()
    {
        if (IsPlaylistsVisible) _playlistsPage?.Bind(_tracks, _playlists, _theme?.Palette, BuildGuessTracks());
        if (IsAlbumsVisible) _albumsPage?.Bind(_tracks, _theme?.Palette);
        if (IsArtistsVisible)
        {
            _artistsPage!.CurrentPath = _controller?.CurrentTrack?.FilePath;
            _artistsPage.Bind(_tracks, _theme?.Palette);
        }
    }

    private List<TrackInfo> BuildGuessTracks()
    {
        var result = new List<TrackInfo>();
        if (_settings == null || _settings.Incognito) return result;
        var byPath = new Dictionary<string, TrackInfo>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < _tracks.Count; i++)
        {
            var t = _tracks[i];
            if (t == null || string.IsNullOrWhiteSpace(t.FilePath)) continue;
            byPath[t.FilePath] = t;
        }
        var top = ListeningStore.GetTopPaths(_settings.GuessLimit);
        for (int i = 0; i < top.Count; i++)
        {
            if (byPath.TryGetValue(top[i], out var track)) result.Add(track);
        }
        return result;
    }

    private void ClearRecentPlays()
    {
        try { ListeningStore.ClearRecent(); } catch { }
        _libraryPage?.Refresh();
        SyncLibraryPlayback();
    }

    private void ClearGuessTracks()
    {
        var dialog = new AlertDialog.Builder(this)
            .SetMessage(I18n.ClearGuessConfirm())
            .SetPositiveButton(I18n.Pick(), (_, _) =>
            {
                try { ListeningStore.ClearStats(); } catch { }
                RefreshPlaylistPages();
                _libraryPage?.Refresh();
            })
            .SetNegativeButton(I18n.Cancel(), (_, _) => { })
            .Create();
        ShowDialogWithFont(dialog);
    }

    private void SyncListeningSettings()
    {
        if (_settings == null) return;
        try
        {
            ListeningStore.Configure(FilesDir?.AbsolutePath, _settings.RecentLimit, _settings.GuessLimit, _settings.Incognito);
            PlaybackHost.ResetListenSegmentClock();
        }
        catch { }
        RefreshPlaylistPages();
        _libraryPage?.Refresh();
        SyncLibraryPlayback();
    }

    private static bool AddPathToPlaylist(CustomPlaylist playlist, string path)
    {
        foreach (var existing in playlist.Paths)
        {
            if (string.Equals(existing, path, StringComparison.OrdinalIgnoreCase)) return false;
        }
        playlist.Paths.Add(path);
        playlist.AddedTimes[path] = DateTime.UtcNow.Ticks;
        return true;
    }

    private static void RemovePathFromPlaylist(CustomPlaylist playlist, string path)
    {
        playlist.Paths.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        playlist.AddedTimes.Remove(path);
    }

    private bool PlaylistNameExists(string name, CustomPlaylist? exclude)
    {
        foreach (var existing in _playlists)
        {
            if (existing == null) continue;
            if (exclude != null && ReferenceEquals(existing, exclude)) continue;
            if (string.Equals((existing.Name ?? string.Empty).Trim(), name, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private void PromptPlaylistName(string title, string current, Action<string> onDone, CustomPlaylist? exclude = null)
    {
        var input = new EditText(this) { Text = current };
        var palInput = _theme?.Palette;
        input.SetTextColor(PC(palInput?.TextPrimary ?? RgbaColor.FromRgb(245, 245, 247)));
        input.SetHintTextColor(PC(palInput?.TextMuted ?? RgbaColor.FromRgb(118, 122, 130)));
        var dialog = new AlertDialog.Builder(this)
            .SetTitle(title)
            .SetView(input)
            .SetPositiveButton(I18n.Pick(), (_, _) =>
            {
                var name = (input.Text ?? string.Empty).Trim();
                if (name.Length == 0) return;
                if (PlaylistNameExists(name, exclude))
                {
                    ShowToast(I18n.PlaylistNameDuplicate());
                    PromptPlaylistName(title, name, onDone, exclude);
                    return;
                }
                onDone(name);
            })
            .SetNegativeButton(I18n.Cancel(), (_, _) => { })
            .Create();
        ShowDialogWithFont(dialog);
    }

    private void CreatePlaylistRequested()
    {
        PromptPlaylistName(I18n.NewPlaylist(), string.Empty, name =>
        {
            var playlist = new CustomPlaylist
            {
                Id = PlaylistStore.NewId(),
                Name = name,
                CreatedUtcTicks = DateTime.UtcNow.Ticks
            };
            _playlists.Add(playlist);
            SavePlaylists();
            UpdatePlaylistHash(playlist);
            RefreshPlaylistPages();
        });
    }

    private void RenamePlaylistRequested(CustomPlaylist playlist)
    {
        if (playlist == null || string.Equals(playlist.Id, PlaylistsPage.GuessPlaylistId, StringComparison.OrdinalIgnoreCase)) return;
        PromptPlaylistName(I18n.RenamePlaylist(), playlist.Name, name =>
        {
            playlist.Name = name;
            SavePlaylists();
            RefreshPlaylistPages();
        }, playlist);
    }

    private void DeletePlaylistRequested(CustomPlaylist playlist)
    {
        if (playlist == null || string.Equals(playlist.Id, PlaylistsPage.GuessPlaylistId, StringComparison.OrdinalIgnoreCase)) return;
        var dialog = new AlertDialog.Builder(this)
            .SetMessage(I18n.DeletePlaylistConfirm())
            .SetPositiveButton(I18n.DeletePlaylist(), (_, _) =>
            {
                _playlists.Remove(playlist);
                PlaylistExportStore.Remove(FilesDir?.AbsolutePath, playlist.Id);
                SavePlaylists();
                RefreshPlaylistPages();
            })
            .SetNegativeButton(I18n.Cancel(), (_, _) => { })
            .Create();
        ShowDialogWithFont(dialog);
    }

    private void RemoveTrackFromPlaylist(CustomPlaylist playlist, string path)
    {
        if (playlist == null || string.IsNullOrWhiteSpace(path)) return;
        if (string.Equals(playlist.Id, PlaylistsPage.GuessPlaylistId, StringComparison.OrdinalIgnoreCase)) return;
        RemovePathFromPlaylist(playlist, path);
        SavePlaylists();
        UpdatePlaylistHash(playlist);
        RefreshPlaylistPages();
    }

    private void ShowPlaylistMenu(CustomPlaylist playlist)
    {
        if (playlist == null || string.Equals(playlist.Id, PlaylistsPage.GuessPlaylistId, StringComparison.OrdinalIgnoreCase)) return;
        string[] labels = { I18n.RenamePlaylist(), I18n.ExportPlaylist(), I18n.DeletePlaylist() };
        var dialog = new AlertDialog.Builder(this)
            .SetItems(labels, (_, e) =>
            {
                if (e.Which == 0) RenamePlaylistRequested(playlist);
                else if (e.Which == 1) OpenPlaylistExport(playlist);
                else DeletePlaylistRequested(playlist);
            })
            .Create();
        ShowDialogWithFont(dialog);
    }

    private void AddTracksToPlaylistRequested(CustomPlaylist playlist)
    {
        if (playlist == null || string.Equals(playlist.Id, PlaylistsPage.GuessPlaylistId, StringComparison.OrdinalIgnoreCase)) return;
        var candidates = new List<TrackInfo>();
        foreach (var track in _tracks)
        {
            if (track == null || string.IsNullOrWhiteSpace(track.FilePath)) continue;
            candidates.Add(track);
        }
        if (candidates.Count == 0) return;
        var selected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var existing in playlist.Paths)
        {
            if (!string.IsNullOrWhiteSpace(existing)) selected.Add(existing);
        }
        var root = new LinearLayout(this) { Orientation = global::Android.Widget.Orientation.Vertical };
        root.SetPadding(Idp(16), Idp(12), Idp(16), Idp(8));
        var search = new EditText(this)
        {
            Hint = I18n.SearchHint(),
            TextSize = 14f
        };
        search.SetSingleLine(true);
        var palSearch = _theme?.Palette;
        search.SetTextColor(PC(palSearch?.TextPrimary ?? RgbaColor.FromRgb(245, 245, 247)));
        search.SetHintTextColor(PC(palSearch?.TextMuted ?? RgbaColor.FromRgb(118, 122, 130)));
        var searchParams = new LinearLayout.LayoutParams(LinearLayout.LayoutParams.MatchParent, Idp(42))
        {
            BottomMargin = Idp(8)
        };
        root.AddView(search, searchParams);
        var list = new ListView(this) { ChoiceMode = ChoiceMode.None };
        var adapter = new TrackPickerAdapter(this, candidates, selected);
        list.Adapter = adapter;
        search.TextChanged += (_, _) => adapter.Filter(search.Text ?? string.Empty);
        root.AddView(list, new LinearLayout.LayoutParams(LinearLayout.LayoutParams.MatchParent, Idp(360)));
        var dialog = new AlertDialog.Builder(this)
            .SetTitle(I18n.AddTracks())
            .SetView(root)
            .SetPositiveButton(I18n.Pick(), (_, _) =>
            {
                bool changed = false;
                foreach (var track in candidates)
                {
                    string path = track.FilePath;
                    bool has = PlaylistHasPath(playlist, path);
                    bool isSel = selected.Contains(path);
                    if (isSel && !has)
                    {
                        AddPathToPlaylist(playlist, path);
                        changed = true;
                    }
                    else if (!isSel && has)
                    {
                        RemovePathFromPlaylist(playlist, path);
                        changed = true;
                    }
                }
                if (!changed) return;
                SavePlaylists();
                UpdatePlaylistHash(playlist);
                RefreshPlaylistPages();
            })
            .SetNegativeButton(I18n.Cancel(), (_, _) => { })
            .Create();
        ShowDialogWithFont(dialog);
    }

    private sealed class TrackPickerAdapter : BaseAdapter
    {
        private readonly MainActivity _owner;
        private readonly List<TrackInfo> _all;
        private readonly HashSet<string> _selected;
        private List<TrackInfo> _visible;
        private string _keyword = string.Empty;
        public TrackPickerAdapter(MainActivity owner, List<TrackInfo> all, HashSet<string> selected)
        {
            _owner = owner;
            _all = all;
            _selected = selected;
            _visible = new List<TrackInfo>(all);
        }
        public void Filter(string keyword)
        {
            _keyword = (keyword ?? string.Empty).Trim();
            _visible = _all.Where(Matches).ToList();
            NotifyDataSetChanged();
        }
        private bool Matches(TrackInfo track)
        {
            if (_keyword.Length == 0) return true;
            return Contains(track.DisplayTitle, _keyword)
                || Contains(track.DisplayArtist, _keyword)
                || Contains(track.Album, _keyword);
        }
        private static bool Contains(string? text, string keyword) =>
            (text ?? string.Empty).IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0;
        public override int Count => _visible.Count;
        public override Java.Lang.Object? GetItem(int position) => Java.Lang.Integer.ValueOf(position);
        public override long GetItemId(int position) => position;
        public override View GetView(int position, View? convertView, ViewGroup? parent)
        {
            var track = _visible[position];
            var row = new LinearLayout(_owner) { Orientation = global::Android.Widget.Orientation.Horizontal };
            row.SetGravity(GravityFlags.CenterVertical);
            row.SetPadding(_owner.Idp(4), _owner.Idp(8), _owner.Idp(4), _owner.Idp(8));
            row.Clickable = true;
            var check = new CheckBox(_owner) { Checked = _selected.Contains(track.FilePath) };
            check.Clickable = false;
            row.AddView(check, new LinearLayout.LayoutParams(_owner.Idp(36), _owner.Idp(36)));
            var pal = _owner._theme?.Palette;
            var primary = pal?.TextPrimary ?? RgbaColor.FromRgb(245, 245, 247);
            var secondary = pal?.TextSecondary ?? RgbaColor.FromRgb(170, 173, 180);
            var texts = new LinearLayout(_owner) { Orientation = global::Android.Widget.Orientation.Vertical };
            var title = new TextView(_owner) { TextSize = 14f };
            title.Text = track.DisplayTitle;
            title.SetMaxLines(1);
            title.SetTextColor(PC(primary));
            title.Tag = "skeuo-keep";
            texts.AddView(title, new LinearLayout.LayoutParams(LinearLayout.LayoutParams.MatchParent, LinearLayout.LayoutParams.WrapContent));
            string artist = track.DisplayArtist;
            if (!string.IsNullOrWhiteSpace(artist))
            {
                var sub = new TextView(_owner) { TextSize = 12f };
                sub.Text = artist;
                sub.SetMaxLines(1);
                sub.SetTextColor(PC(secondary));
                sub.Tag = "skeuo-keep";
                texts.AddView(sub, new LinearLayout.LayoutParams(LinearLayout.LayoutParams.MatchParent, LinearLayout.LayoutParams.WrapContent));
            }
            row.AddView(texts, new LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WrapContent, 1f));
            row.Click += (_, _) =>
            {
                if (!_selected.Remove(track.FilePath)) _selected.Add(track.FilePath);
                check.Checked = _selected.Contains(track.FilePath);
                NotifyDataSetChanged();
            };
            return row;
        }
    }

    private static bool PlaylistHasPath(CustomPlaylist playlist, string path)
    {
        foreach (var existing in playlist.Paths)
        {
            if (string.Equals(existing, path, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    private void AddTrackToPlaylistRequested(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        var names = new List<string>();
        for (int i = 0; i < _playlists.Count; i++)
        {
            var pl = _playlists[i];
            if (pl == null) { names.Add(string.Empty); continue; }
            string label = pl.Name ?? string.Empty;
            if (PlaylistHasPath(pl, path)) label += "  ✓";
            names.Add(label);
        }
        names.Add(I18n.NewPlaylist());
        var dialog = new AlertDialog.Builder(this)
            .SetTitle(I18n.AddToPlaylist())
            .SetItems(names.ToArray(), (_, e) =>
            {
                if (e.Which < _playlists.Count)
                {
                    var playlist = _playlists[e.Which];
                    if (playlist == null) return;
                    if (!AddPathToPlaylist(playlist, path))
                    {
                        ShowToast(I18n.AlreadyInPlaylist());
                        return;
                    }
                    SavePlaylists();
                    UpdatePlaylistHash(playlist);
                    RefreshPlaylistPages();
                    ShowToast(I18n.AddedToPlaylist());
                    return;
                }
                PromptPlaylistName(I18n.NewPlaylist(), string.Empty, name =>
                {
                    var playlist = new CustomPlaylist
                    {
                        Id = PlaylistStore.NewId(),
                        Name = name,
                        CreatedUtcTicks = DateTime.UtcNow.Ticks
                    };
                    AddPathToPlaylist(playlist, path);
                    _playlists.Add(playlist);
                    SavePlaylists();
                    UpdatePlaylistHash(playlist);
                    RefreshPlaylistPages();
                    ShowToast(I18n.AddedToPlaylist());
                });
            })
            .Create();
        ShowDialogWithFont(dialog);
    }

    private TrackInfo? FindTrackByPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        for (int i = 0; i < _tracks.Count; i++)
        {
            var t = _tracks[i];
            if (t != null && string.Equals(t.FilePath, path, StringComparison.OrdinalIgnoreCase)) return t;
        }
        return null;
    }

    private string TrackPrettyName(TrackInfo track, string path)
    {
        if (track != null && !string.IsNullOrWhiteSpace(track.FileName)) return track.FileName;
        string name = System.IO.Path.GetFileName(path);
        return string.IsNullOrWhiteSpace(name) ? path : name;
    }

    private void ShowTrackActions(string? path, bool inPlaylist)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        var track = FindTrackByPath(path) ?? new TrackInfo
        {
            FilePath = path,
            FileName = System.IO.Path.GetFileName(path)
        };
        var labels = new List<string>();
        int idxDetail = labels.Count;
        labels.Add(I18n.TrackDetails());
        int idxAdd = -1;
        if (!inPlaylist)
        {
            idxAdd = labels.Count;
            labels.Add(I18n.AddToPlaylist());
        }
        int idxShare = labels.Count;
        labels.Add(I18n.ShareSourceFile());
        int idxDelete = labels.Count;
        labels.Add(I18n.DeleteTrack());
        string target = track.FilePath;
        var dialog = new AlertDialog.Builder(this)
            .SetTitle(track.DisplayTitle)
            .SetItems(labels.ToArray(), (_, e) =>
            {
                int which = e.Which;
                if (which == idxDetail) OpenDetail(target);
                else if (which == idxAdd) AddTrackToPlaylistRequested(target);
                else if (which == idxShare) ShareTrack(target);
                else if (which == idxDelete) ConfirmDeleteTrack(target);
            })
            .Create();
        ShowDialogWithFont(dialog);
    }

    private sealed class DialogShowAction : Java.Lang.Object, IDialogInterfaceOnShowListener
    {
        private readonly Action<AlertDialog> _action;
        public DialogShowAction(Action<AlertDialog> action) { _action = action; }
        public void OnShow(IDialogInterface? dialog)
        {
            if (dialog is AlertDialog shown)
            {
                try { _action(shown); } catch { }
            }
        }
    }

    private sealed class ViewClickAction : Java.Lang.Object, View.IOnClickListener
    {
        private readonly Action<View?> _action;
        public ViewClickAction(Action<View?> action) { _action = action; }
        public void OnClick(View? v) => _action(v);
    }

    private static string NewDeleteCode()
    {
        int value;
        try
        {
            var bytes = new byte[4];
            System.Security.Cryptography.RandomNumberGenerator.Fill(bytes);
            value = (bytes[0] | (bytes[1] << 8) | (bytes[2] << 16) | (bytes[3] << 24)) & 0x7FFFFFFF;
        }
        catch
        {
            value = global::System.Environment.TickCount & 0x7FFFFFFF;
        }
        return (value % 10000).ToString("0000");
    }

    private void ConfirmDeleteTrack(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        var track = FindTrackByPath(path);
        if (track == null) return;
        string name = TrackPrettyName(track, path);
        if (_settings?.DeleteNeedsCode == true)
        {
            string code = NewDeleteCode();
            var input = new EditText(this)
            {
                InputType = global::Android.Text.InputTypes.ClassNumber,
                Hint = I18n.DeleteCodeHint()
            };
            input.SetSingleLine(true);
            input.SetFilters(new global::Android.Text.IInputFilter[]
            {
                new global::Android.Text.InputFilterLengthFilter(4)
            });
            input.Gravity = GravityFlags.Center;
            input.SetTextSize(global::Android.Util.ComplexUnitType.Sp, 22f);
            var palInput = _theme?.Palette;
            input.SetTextColor(PC(palInput?.TextPrimary ?? RgbaColor.FromRgb(245, 245, 247)));
            input.SetHintTextColor(PC(palInput?.TextMuted ?? RgbaColor.FromRgb(118, 122, 130)));
            string target = path;
            var guarded = new AlertDialog.Builder(this)
                .SetTitle(I18n.DeleteTrack())
                .SetMessage(I18n.DeleteTrackCodeMessage(name, code))
                .SetView(input)
                .SetPositiveButton(I18n.DeleteTrack(), (_, _) => { })
                .SetNegativeButton(I18n.Cancel(), (_, _) => { })
                .Create();
            guarded.SetOnShowListener(new DialogShowAction(shown =>
            {
                var button = shown.GetButton((int)DialogButtonType.Positive);
                if (button == null) return;
                button.SetOnClickListener(new ViewClickAction(_ =>
                {
                    string typed = (input.Text ?? string.Empty).Trim();
                    if (!string.Equals(typed, code, StringComparison.Ordinal))
                    {
                        ShowToast(I18n.DeleteCodeBad());
                        input.Text = string.Empty;
                        return;
                    }
                    try { shown.Dismiss(); } catch { }
                    PerformDeleteTrack(target);
                }));
            }));
            ShowDialogWithFont(guarded);
            return;
        }
        string plainTarget = path;
        var confirm = new AlertDialog.Builder(this)
            .SetTitle(I18n.DeleteTrack())
            .SetMessage(I18n.DeleteTrackConfirm(name))
            .SetPositiveButton(I18n.DeleteTrack(), (_, _) => PerformDeleteTrack(plainTarget))
            .SetNegativeButton(I18n.Cancel(), (_, _) => { })
            .Create();
        ShowDialogWithFont(confirm);
    }

    private void PerformDeleteTrack(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        if (Build.VERSION.SdkInt <= BuildVersionCodes.P
            && CheckSelfPermission(PermWrite) != Permission.Granted)
        {
            _pendingDeletePath = path;
            try
            {
                RequestPermissions(new[] { PermWrite }, ReqDeleteTrack);
                return;
            }
            catch
            {
                _pendingDeletePath = null;
            }
        }
        DeleteTrackNow(path);
    }

    private void DeleteTrackNow(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        if (string.Equals(CurrentTrackPath(), path, StringComparison.OrdinalIgnoreCase))
        {
            try { _controller?.Stop(); } catch { }
        }
        var outcome = AudioFileDeleter.Delete(this, path, out var consent);
        if (outcome == AudioDeleteOutcome.Deleted)
        {
            AfterTrackDeleted(path);
            return;
        }
        if (outcome == AudioDeleteOutcome.NeedConsent && consent != null)
        {
            try
            {
                _pendingDeletePath = path;
                StartIntentSenderForResult(consent, ReqDeleteTrack, null,
                    (ActivityFlags)0, (ActivityFlags)0, 0);
                return;
            }
            catch
            {
                _pendingDeletePath = null;
            }
        }
        if (outcome == AudioDeleteOutcome.NeedTree)
        {
            PromptTreeForDelete(path);
            return;
        }
        ShowToast(I18n.DeleteFailed());
    }

    private void PromptTreeForDelete(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        var dialog = new AlertDialog.Builder(this)
            .SetTitle(I18n.DeleteTrack())
            .SetMessage(I18n.DeleteNeedFolderAccess())
            .SetPositiveButton(I18n.DeleteGrantFolder(), (_, _) => StartTreeForDelete(path))
            .SetNegativeButton(I18n.Cancel(), (_, _) => { })
            .Create();
        ShowDialogWithFont(dialog);
    }

    private void StartTreeForDelete(string path)
    {
        try
        {
            _pendingDeletePath = path;
            var intent = new Intent(Intent.ActionOpenDocumentTree);
            intent.AddFlags(ActivityFlags.GrantReadUriPermission
                | ActivityFlags.GrantWriteUriPermission
                | ActivityFlags.GrantPersistableUriPermission
                | ActivityFlags.GrantPrefixUriPermission);
            StartActivityForResult(intent, ReqTreeForDelete);
        }
        catch
        {
            _pendingDeletePath = null;
            ShowToast(I18n.DeleteFailed());
        }
    }

    private void AfterTrackDeleted(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        bool wasCurrent = string.Equals(CurrentTrackPath(), path, StringComparison.OrdinalIgnoreCase);
        int removedIndex = _controller?.CurrentIndex ?? -1;
        for (int i = _tracks.Count - 1; i >= 0; i--)
        {
            var t = _tracks[i];
            if (t != null && string.Equals(t.FilePath, path, StringComparison.OrdinalIgnoreCase))
                _tracks.RemoveAt(i);
        }
        if (_safTracks != null)
        {
            for (int i = _safTracks.Count - 1; i >= 0; i--)
            {
                var cached = _safTracks[i];
                if (cached != null && string.Equals(cached.FilePath, path, StringComparison.OrdinalIgnoreCase))
                    _safTracks.RemoveAt(i);
            }
        }
        if (!wasCurrent && _controller != null)
        {
            try { _controller.RebaseIndex(CurrentTrackPath() ?? string.Empty); } catch { }
            try { _controller.RefreshShuffleTracking(); } catch { }
        }
        bool settingsChanged = wasCurrent;
        if (wasCurrent && _controller != null)
        {
            try
            {
                _controller.Stop();
                _controller.ResetPlaylist(_tracks);
                _controller.RefreshShuffleTracking();
                if (_tracks.Count > 0)
                {
                    int next = Math.Max(0, Math.Min(removedIndex, _tracks.Count - 1));
                    _controller.PlayAt(next);
                }
                else
                {
                    _controller.RebaseIndex(string.Empty);
                }
            }
            catch { }
        }
        if (_settings != null)
        {
            for (int i = _settings.Favorites.Count - 1; i >= 0; i--)
            {
                if (string.Equals(_settings.Favorites[i], path, StringComparison.OrdinalIgnoreCase))
                {
                    _settings.Favorites.RemoveAt(i);
                    settingsChanged = true;
                }
            }
            if (string.Equals(_settings.LastTrackPath, path, StringComparison.OrdinalIgnoreCase))
            {
                _settings.LastTrackPath = string.Empty;
                _settings.LastPositionMs = 0;
                _settings.LastWasPlaying = false;
                settingsChanged = true;
            }
            if (settingsChanged)
            {
                try { _settings.Save(); } catch { }
            }
        }
        bool playlistChanged = false;
        for (int i = 0; i < _playlists.Count; i++)
        {
            var playlist = _playlists[i];
            if (playlist == null) continue;
            int before = playlist.Paths.Count;
            RemovePathFromPlaylist(playlist, path);
            if (playlist.Paths.Count != before)
            {
                playlistChanged = true;
                UpdatePlaylistHash(playlist);
            }
        }
        if (playlistChanged) SavePlaylists();
        RefreshAfterTrackDeleted();
        ShowToast(I18n.DeleteDone());
    }

    private void RefreshAfterTrackDeleted()
    {
        if (_countLabel != null)
        {
            int total = _controller?.Playlist.Count ?? 0;
            _countLabel.Text = total > 0
                ? $"{Math.Max(0, (_controller?.CurrentIndex ?? -1) + 1)}/{total}"
                : $"0/{_tracks.Count}";
        }
        SyncLibraryPlayback();
        if (IsLibraryVisible) _libraryPage?.Refresh();
        RefreshPlaylistPages();
        if (IsSettingsVisible) _settingsPage?.RefreshLibraryInfo(FolderDisplayText(), _tracks.Count);
        _aboutPage?.RefreshDynamic();
        _onboardingView?.RefreshDynamic();
    }

    private void ShareTrack(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            if (!AudioFileDeleter.Exists(this, path))
            {
                ShowToast(I18n.ShareFailed());
                return;
            }
            var track = FindTrackByPath(path);
            string title = track != null
                ? track.DisplayTitle
                : System.IO.Path.GetFileNameWithoutExtension(path);
            string fileName = track != null && !string.IsNullOrWhiteSpace(track.FileName)
                ? track.FileName
                : System.IO.Path.GetFileName(path);
            if (string.IsNullOrWhiteSpace(fileName)) fileName = "audio";
            global::Android.Net.Uri uri = ShareFileProvider.BuildUri(path, fileName);
            string mime = ShareFileProvider.MimeOf(fileName);
            if (string.Equals(mime, "audio/*", StringComparison.Ordinal))
                mime = ShareFileProvider.MimeOf(path);
            if (string.Equals(mime, "audio/*", StringComparison.Ordinal)
                && path.StartsWith("content://", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    var resolved = ContentResolver?.GetType(global::Android.Net.Uri.Parse(path)!);
                    if (!string.IsNullOrWhiteSpace(resolved)) mime = resolved!;
                }
                catch { }
            }
            var send = new Intent(Intent.ActionSend);
            send.SetType(mime);
            send.PutExtra(Intent.ExtraStream, uri);
            send.PutExtra(Intent.ExtraSubject, fileName);
            send.PutExtra(Intent.ExtraText, title);
            try { send.ClipData = ClipData.NewRawUri(fileName, uri); } catch { }
            send.AddFlags(ActivityFlags.GrantReadUriPermission);
            StartActivity(Intent.CreateChooser(send, I18n.ShareSourceFile()));
        }
        catch
        {
            ShowToast(I18n.ShareFailed());
        }
    }

    private string? CurrentTrackPath()
    {
        return _controller?.CurrentTrack?.FilePath;
    }

    private void ToggleFavorite()
    {
        var path = CurrentTrackPath();
        if (path == null || _settings == null) return;
        if (_settings.Favorites.Contains(path)) _settings.Favorites.Remove(path);
        else _settings.Favorites.Add(path);
        try { _settings.Save(); } catch { }
        RefreshFavoriteTint();
    }

    private void AddCurrentTrackToPlaylist()
    {
        var path = CurrentTrackPath();
        if (string.IsNullOrWhiteSpace(path)) return;
        AddTrackToPlaylistRequested(path);
    }

}
