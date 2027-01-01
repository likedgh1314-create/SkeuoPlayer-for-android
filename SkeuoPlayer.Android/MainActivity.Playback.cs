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
    private void BindPlaybackService()
    {
        if (_playbackBound) return;
        try
        {
            _playbackConnection ??= new PlaybackServiceConnection(this);
            var intent = new Intent(this, typeof(PlaybackKeepAliveService));
            _playbackBound = BindService(intent, _playbackConnection, Bind.AutoCreate);
        }
        catch
        {
            _playbackBound = false;
        }
    }

    private void OnPlaybackServiceConnected(IBinder? binder)
    {
        if (IsFinishing || IsDestroyed) return;
        if (binder is not PlaybackKeepAliveService.LocalBinder local) return;
        var controller = local.Controller;
        if (controller == null) return;
        _controller = controller;
        if (_settings != null)
        {
            try { _controller.Volume = _settings.Volume; } catch { }
        }
        try { PlaybackMediaSession.Mode = _controller.Mode; } catch { }
        if (_stage != null) _stage.Controller = _controller;
        WireControllerEvents();
        RestorePlaybackView();
        TryPlayPendingOpen();
        TryRestoreLastState();
    }

    private void OnPlaybackServiceDisconnected()
    {
    }

    private sealed class PlaybackServiceConnection : Java.Lang.Object, IServiceConnection
    {
        private readonly MainActivity _owner;
        public PlaybackServiceConnection(MainActivity owner) => _owner = owner;
        public void OnServiceConnected(ComponentName? name, IBinder? service)
        {
            _owner.OnPlaybackServiceConnected(service);
        }
        public void OnServiceDisconnected(ComponentName? name)
        {
            _owner.OnPlaybackServiceDisconnected();
        }
    }

    internal void PersistPlayMode(PlayMode mode)
    {
        if (_settings != null)
        {
            _settings.Mode = mode;
            try { _settings.Save(); } catch { }
        }
        _settingsPage?.SyncPlayMode(mode);
        UpdatePlayModeIcons();
    }

    private void SetPlayMode(PlayMode mode)
    {
        if (_controller == null) return;
        _controller.Mode = mode;
        PlaybackMediaSession.Mode = mode;
        PersistPlayMode(mode);
    }

    internal void ApplyExternalMode(PlayMode mode)
    {
        if (_controller == null) return;
        _controller.Mode = mode;
        PlaybackMediaSession.Mode = mode;
        try { PlaybackMediaSession.UpdateState(_controller.IsPlaying, _controller.GetCurrentPositionMs()); } catch { }
        PersistPlayMode(mode);
    }

    private void ToggleShuffle()
    {
        if (_controller == null) return;
        SetPlayMode(_controller.Mode == PlayMode.Shuffle ? PlayMode.RepeatAll : PlayMode.Shuffle);
    }

    private void ToggleRepeat()
    {
        if (_controller == null) return;
        var mode = _controller.Mode;
        SetPlayMode(mode == PlayMode.RepeatOne ? PlayMode.StopAfter
                 : mode == PlayMode.StopAfter ? PlayMode.RepeatAll
                 : PlayMode.RepeatOne);
    }

    private void UpdatePlayModeIcons()
    {
        var pal = _theme?.Palette;
        Color normal = PC(pal?.TextSecondary ?? RgbaColor.FromRgb(200, 200, 206));
        Color active = PC(pal?.Accent ?? RgbaColor.FromRgb(224, 124, 48));
        var mode = _controller?.Mode ?? (_settings?.Mode ?? PlayMode.RepeatAll);
        if (_repeatButton != null)
        {
            bool one = mode == PlayMode.RepeatOne;
            bool stopAfter = mode == PlayMode.StopAfter;
            _repeatButton.SetIcon(one ? IconKind.LoopOne
                                : stopAfter ? IconKind.LoopStop
                                : IconKind.LoopList);
            _repeatButton.SetTint(one || stopAfter ? active : normal);
        }
        if (_shuffleButton != null)
        {
            _shuffleButton.SetIcon(IconKind.ShuffleSony);
            _shuffleButton.SetTint(mode == PlayMode.Shuffle ? active : normal);
        }
    }

    private void WireControllerEvents()
    {
        if (_controller == null) return;
        UnwireControllerEvents();
        _hTrack = track => RunOnUiThread(() => { try { OnTrackChanged(track); } catch { } });
        _hPlay = playing => RunOnUiThread(() => { try { OnPlayStateChanged(playing); } catch { } });
        _hProgress = (pos, total) => RunOnUiThread(() => OnProgress(pos, total));
        _hError = msg => RunOnUiThread(() => { try { ShowPlaybackError(msg); } catch { } });
        _controller.TrackChanged += _hTrack;
        _controller.PlayStateChanged += _hPlay;
        _controller.ProgressChanged += _hProgress;
        _controller.PlaybackError += _hError;
    }

    private void UnwireControllerEvents()
    {
        if (_controller != null)
        {
            if (_hTrack != null) _controller.TrackChanged -= _hTrack;
            if (_hPlay != null) _controller.PlayStateChanged -= _hPlay;
            if (_hProgress != null) _controller.ProgressChanged -= _hProgress;
            if (_hError != null) _controller.PlaybackError -= _hError;
        }
        _hTrack = null;
        _hPlay = null;
        _hProgress = null;
        _hError = null;
    }

    private bool UiGone => IsFinishing || IsDestroyed;

    private void PersistTrackSwitch(TrackInfo track)
    {
        if (_settings == null || string.IsNullOrWhiteSpace(track.FilePath)) return;
        if (!string.IsNullOrEmpty(_restoreTrackPath)) return;
        _settings.LastTrackPath = track.FilePath;
        _settings.LastPositionMs = 0;
        _settings.LastWasPlaying = _controller?.IsPlaying ?? false;
        var saveTarget = _settings;
        _ = System.Threading.Tasks.Task.Run((System.Action)(() => { try { saveTarget.Save(); } catch { } }));
    }

    private void OnTrackChanged(TrackInfo track)
    {
        if (UiGone) return;
        PersistTrackSwitch(track);
        bool needProbe = track.SourceSampleRate <= 0
                         || track.DurationMs <= 0
                         || string.IsNullOrEmpty(track.SourceCodec)
                         || track.CoverBytes == null
                         || track.CoverBytes.Length == 0;
        if (needProbe)
        {
            var target = track;
            System.Threading.Tasks.Task.Run((System.Action)(() =>
            {
                var controller = _controller;
                if (controller == null || !ReferenceEquals(controller.CurrentTrack, target)) return;
                try
                {
                    FormatProbe.Fill(this, target);
                    try { MusicInfoProvider.UpdateTrackSpecs(this, target); } catch { }
                    if (controller.CurrentTrack == null || !ReferenceEquals(controller.CurrentTrack, target)) return;
                    if (target.CoverBytes == null || target.CoverBytes.Length == 0)
                    {
                        var embedded = ExtractEmbeddedCover(this, target.FilePath);
                        if (embedded != null && embedded.Length > 0)
                            target.CoverBytes = MediaLibrary.NormalizeCover(embedded);
                    }
                }
                catch { }
                RunOnUiThread(() =>
                {
                    if (UiGone) return;
                    if (!ReferenceEquals(_stage?.Track, target)) return;
                    try
                    {
                        _stage!.Cover = DecodeCover(target.CoverBytes);
                        _stage.Palette = _theme?.Palette;
                        _stage.Invalidate();
                        UpdateTrackInfo(target);
                        if (target.CoverBytes != null && target.CoverBytes.Length > 0)
                        {
                            long dur = _controller != null && _controller.TotalDurationMs > 0
                                ? _controller.TotalDurationMs
                                : target.DurationMs;
                            PlaybackKeepAliveService.UpdateNowPlaying(
                                target.DisplayTitle, target.DisplayArtist, target.Album, dur, target.CoverBytes);
                        }
                    }
                    catch { }
                });
            }));
        }
        var theme = _theme;
        bool autoAccent = _settings?.AutoCoverAccent ?? false;
        if (autoAccent && theme != null)
        {
            var coverAccent = ResolveAutoAccent(track.CoverBytes);
            if (coverAccent.HasValue)
            {
                theme.SetAccent(coverAccent.Value);
                ApplyPaletteToViews();
            }
        }
        var coverBytes = track.CoverBytes;
        var targetTrack = track;
        _lcdStage?.Refresh();
        LcdSpectrumCache.EnsureBuilt(track);
        if (_stage != null)
        {
            _stage.Track = track;
            if (coverBytes == null || coverBytes.Length == 0) _stage.Cover = null;
            _stage.Palette = _theme?.Palette;
            _stage.Invalidate();
        }
        int coverGen = ++_coverLoadGen;
        if (coverBytes != null && coverBytes.Length > 0)
        {
            _ = System.Threading.Tasks.Task.Run((System.Action)(() =>
            {
                try
                {
                    if (coverGen != _coverLoadGen) return;
                    System.Threading.Thread.Sleep(60);
                    if (coverGen != _coverLoadGen) return;
                    Bitmap? bmp = DecodeCover(coverBytes);
                    if (coverGen != _coverLoadGen) return;
                    RgbaColor? coverAccent = null;
                    if (autoAccent)
                        coverAccent = ResolveAutoAccent(coverBytes);
                    RunOnUiThread(() =>
                    {
                        try
                        {
                            if (UiGone) return;
                            if (coverGen != _coverLoadGen) return;
                            if (!ReferenceEquals(_controller?.CurrentTrack, targetTrack)) return;
                            if (_stage != null && ReferenceEquals(_stage.Track, targetTrack))
                            {
                                _stage.Cover = bmp;
                                _stage.Palette = _theme?.Palette;
                                _stage.Invalidate();
                            }
                            if (autoAccent && coverAccent.HasValue && _theme != null)
                            {
                                _theme.SetAccent(coverAccent.Value);
                                ApplyPaletteToViews();
                            }
                        }
                        catch { }
                    });
                }
                catch { }
            }));
        }
        UpdateTrackInfo(track);
        RefreshFavoriteTint();
        if (_albumsPage != null) _albumsPage.CurrentPath = track.FilePath;
        if (_artistsPage != null) _artistsPage.CurrentPath = track.FilePath;
        if (IsAlbumsVisible) _albumsPage?.Refresh();
        if (IsArtistsVisible) _artistsPage?.Refresh();
        if (IsLibraryVisible)
        {
            _libraryPage?.Refresh();
            SyncLibraryPlayback();
        }
        ApplyPendingRestore();
    }

    private void ApplyPendingRestore()
    {
        if (string.IsNullOrEmpty(_restoreTrackPath) || _controller == null) return;
        var cur = _controller.CurrentTrack;
        if (cur == null)
        {
            _restoreTrackPath = null;
            _restoreTries = 0;
            return;
        }
        if (!string.Equals(cur.FilePath, _restoreTrackPath, StringComparison.OrdinalIgnoreCase))
        {
            ScheduleRestoreRetry();
            return;
        }
        if (PlaybackHost.Player?.IsLoaded != true)
        {
            ScheduleRestoreRetry();
            return;
        }
        long pos = _restorePositionMs;
        long total = _controller.TotalDurationMs;
        if (total > 0 && pos > total - 1500)
            pos = Math.Max(0, total - 1500);
        if (pos > 0)
        {
            try { PlaybackHost.RequestSeek(pos); } catch { }
        }
        if (_seekBar != null)
        {
            int max = (int)Math.Max(0, total);
            if (_seekBar.Max != max) _seekBar.Max = max;
            _seekBar.Progress = (int)Math.Max(0, Math.Min(pos, max));
        }
        if (_curTime != null) _curTime.Text = FormatClock(pos);
        if (_totalTime != null) _totalTime.Text = FormatClock(total);
        if (_stage != null) _stage.ProgressFraction = total > 0 ? (float)pos / total : 0f;
        _restoreTrackPath = null;
        _restoreTries = 0;
        PersistPlaybackState(pos);
    }

    private void ScheduleRestoreRetry()
    {
        if (++_restoreTries > 40)
        {
            _restoreTries = 0;
            _restoreTrackPath = null;
            return;
        }
        _ui.PostDelayed(() => ApplyPendingRestore(), 120);
    }

    private void OnPlayStateChanged(bool playing)
    {
        if (UiGone) return;
        PersistPlaybackState();
        if (_stage != null)
        {
            _stage.IsPlaying = playing;
            _stage.Invalidate();
        }
        _lcdStage?.Refresh();
        if (_playButton != null)
            _playButton.SetIcon(playing ? IconKind.Pause : IconKind.Play);
        if (IsLibraryVisible)
        {
            if (playing) _libraryPage?.Refresh();
            SyncLibraryPlayback();
        }
        if (playing && IsPlaylistsVisible) RefreshPlaylistPages();
    }

    private void OnProgress(long pos, long total)
    {
        if (UiGone) return;
        if (!_uiVisible) return;
        if (!IsSeeking)
        {
            if (_seekBar != null)
            {
                int max = (int)Math.Max(0, total);
                if (_seekBar.Max != max) _seekBar.Max = max;
                _seekBar.Progress = (int)Math.Max(0, pos);
            }
            if (_curTime != null) _curTime.Text = FormatClock(pos);
            if (_stage != null)
                _stage.ProgressFraction = total > 0 ? (float)pos / total : 0f;
            _lcdStage?.Refresh();
        }
        if (_totalTime != null) _totalTime.Text = FormatClock(total);
        if (_countLabel != null && _controller != null)
        {
            int qi = _controller.CurrentIndex;
            int qn = _controller.Playlist.Count;
            if (qi >= 0 && qn > 0) _countLabel.Text = $"{qi + 1}/{qn}";
        }
        if (IsLibraryVisible) _libraryPage?.SyncProgress(pos, total);
    }

    private void SyncProgressUiNow()
    {
        if (_controller == null || UiGone) return;
        long pos = _controller.GetCurrentPositionMs();
        long total = _controller.TotalDurationMs;
        if (!IsSeeking)
        {
            if (_seekBar != null && total > 0)
            {
                int max = (int)Math.Max(0, total);
                if (_seekBar.Max != max) _seekBar.Max = max;
                _seekBar.Progress = (int)Math.Max(0, pos);
            }
            if (_curTime != null) _curTime.Text = FormatClock(pos);
            if (_stage != null)
                _stage.ProgressFraction = total > 0 ? (float)pos / total : 0f;
        }
        if (_totalTime != null) _totalTime.Text = FormatClock(total);
        if (_countLabel != null)
        {
            int qi = _controller.CurrentIndex;
            int qn = _controller.Playlist.Count;
            if (qi >= 0 && qn > 0) _countLabel.Text = $"{qi + 1}/{qn}";
        }
        if (_playButton != null)
            _playButton.SetIcon(_controller.IsPlaying ? IconKind.Pause : IconKind.Play);
        if (IsLibraryVisible)
        {
            _libraryPage?.SyncProgress(pos, total);
            SyncLibraryPlayback();
        }
    }

    private void SyncLibraryPlayback()
    {
        if (_libraryPage == null || _controller == null) return;
        var cur = _controller.CurrentTrack;
        _libraryPage.SyncPlayback(cur?.FilePath, cur?.DisplayTitle, _controller.IsPlaying);
    }

    private void ShowPlaybackError(string message)
    {
        if (UiGone || string.IsNullOrWhiteSpace(message)) return;
        long now = global::Android.OS.SystemClock.ElapsedRealtime();
        if (now - _lastErrorToastMs < 1500) return;
        _lastErrorToastMs = now;
        ShowToast(message, ToastLength.Long);
    }

    private void ShowToast(string message, ToastLength length = ToastLength.Short)
    {
        try { Toast.MakeText(this, message, length)?.Show(); } catch { }
    }

    private void PersistPlaybackState(long? positionOverrideMs = null)
    {
        if (_controller == null || _settings == null) return;
        if (!string.IsNullOrEmpty(_restoreTrackPath)) return;
        var track = _controller.CurrentTrack;
        if (track == null || string.IsNullOrWhiteSpace(track.FilePath)) return;
        _settings.LastTrackPath = track.FilePath;
        _settings.LastPositionMs = Math.Max(0, positionOverrideMs ?? _controller.GetCurrentPositionMs());
        _settings.LastWasPlaying = _controller.IsPlaying;
        try { _settings.Save(); } catch { }
    }

    private void TryRestoreLastState()
    {
        if (_restoreApplied || _settings == null || _controller == null) return;
        if (_controller.CurrentIndex >= 0) return;
        string path = _settings.LastTrackPath;
        if (string.IsNullOrWhiteSpace(path)) return;
        int idx = -1;
        for (int i = 0; i < _tracks.Count; i++)
        {
            if (string.Equals(_tracks[i].FilePath, path, StringComparison.OrdinalIgnoreCase)) { idx = i; break; }
        }
        if (idx < 0) return;
        _restoreApplied = true;
        _restoreTrackPath = path;
        _restorePositionMs = Math.Max(0, _settings.LastPositionMs);
        _restoreAutoPlay = _settings.LastWasPlaying;
        try { _controller.PlayAt(idx, _restoreAutoPlay); } catch { }
    }

    private void RestorePlaybackView()
    {
        if (_controller == null) return;
        var track = _controller.CurrentTrack;
        if (track == null) return;
        if (_stage != null)
        {
            _stage.Track = track;
            _stage.Cover = DecodeCover(track.CoverBytes);
            _stage.Palette = _theme?.Palette;
            _stage.IsPlaying = _controller.IsPlaying;
            _stage.Invalidate();
        }
        UpdateTrackInfo(track);
        RefreshFavoriteTint();
        if (_playButton != null)
            _playButton.SetIcon(_controller.IsPlaying ? IconKind.Pause : IconKind.Play);
        long pos = _controller.GetCurrentPositionMs();
        long total = _controller.TotalDurationMs;
        if (_seekBar != null && total > 0)
        {
            _seekBar.Max = (int)total;
            _seekBar.Progress = (int)Math.Max(0, pos);
        }
        if (_curTime != null) _curTime.Text = FormatClock(pos);
        if (_totalTime != null) _totalTime.Text = FormatClock(total);
        if (_countLabel != null)
            _countLabel.Text = $"{_controller.CurrentIndex + 1}/{_controller.Playlist.Count}";
        if (_stage != null) _stage.ProgressFraction = total > 0 ? (float)pos / total : 0f;
    }

    private void UpdateTrackInfo(TrackInfo track)
    {
        if (_titleView != null) _titleView.Text = track.DisplayTitle;
        if (_artistView != null) _artistView.Text = track.DisplayArtist;
        if (_albumView != null) _albumView.Text = string.IsNullOrWhiteSpace(track.Album) ? "—" : track.Album;
        string codec = track.Extension.TrimStart('.').ToUpperInvariant();
        string br = track.SourceBitrateKbps > 0 ? $" {track.SourceBitrateKbps}kbps" : "";
        if (_codecLabel != null)
        {
            _codecLabel.Text = $"{codec}{br}";
            _codecLabel.SetTextColor(track.IsHiRes
                ? Color.Argb(255, 214, 172, 66)
                : PC(_theme?.Palette.TextMuted ?? RgbaColor.FromRgb(150, 150, 156)));
        }
    }

    private void SeekRelative(int deltaMs)
    {
        if (_controller == null) return;
        long total = _controller.TotalDurationMs;
        long target = _controller.GetCurrentPositionMs() + deltaMs;
        if (target < 0) target = 0;
        if (total > 0 && target > total - 500) target = Math.Max(0, total - 500);
        try { PlaybackHost.RequestSeek(target); } catch { }
        _lcdStage?.Refresh();
    }

    private sealed class SeekListener : Java.Lang.Object, SeekBar.IOnSeekBarChangeListener
    {
        private readonly MainActivity _owner;
        public SeekListener(MainActivity owner) => _owner = owner;
        public void OnProgressChanged(SeekBar? seekBar, int progress, bool fromUser)
        {
            if (!fromUser || _owner._curTime == null) return;
            _owner._curTime.Text = FormatClock(progress);
        }
        public void OnStartTrackingTouch(SeekBar? seekBar)
        {
            _owner.IsSeeking = true;
        }
        public void OnStopTrackingTouch(SeekBar? seekBar)
        {
            int target = seekBar?.Progress ?? 0;
            _owner.IsSeeking = false;
            PlaybackHost.RequestSeek(target);
            _owner.PersistPlaybackState(target);
        }
    }

}
