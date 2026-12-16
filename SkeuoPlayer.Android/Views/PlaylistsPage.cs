using System;
using System.Collections.Generic;
using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Util;
using Android.Views;
using Android.Widget;
using SkeuoPlayer.Core.Model;
using SkeuoPlayer.Core.Theme;

namespace SkeuoPlayer.Android.Views;

public sealed class PlaylistsPage : FrameLayout
{
    public enum PlaylistSort
    {
        Title,
        Created
    }

    public event Action<List<TrackInfo>, int>? TrackSelected;
    public event Action? BackRequested;
    public event Action? CreateRequested;
    public event Action<CustomPlaylist, string>? RemoveTrackRequested;
    public event Action<CustomPlaylist>? AddTracksRequested;
    public event Action<CustomPlaylist>? PlaylistLongPressed;

    private readonly LinearLayout _content;
    private readonly IconButton _backButton;
    private readonly TextView _titleView;
    private readonly TextView _createButton;
    private readonly TextView _addTracksButton;
    private readonly TextView _sortTitle;
    private readonly TextView _sortCreated;
    private readonly ListView _list;
    private readonly TextView _emptyView;

    private readonly List<Row> _rows = new List<Row>();
    private TrackAdapter? _adapter;

    private List<TrackInfo> _tracks = new List<TrackInfo>();
    private List<CustomPlaylist> _playlists = new List<CustomPlaylist>();
    private ThemePalette? _palette;

    private string? _openPlaylistId;
    private PlaylistSort _sort = PlaylistSort.Title;
    private bool _glassEnabled;

    private sealed class Row
    {
        public CustomPlaylist? Playlist;
        public TrackInfo? Track;
    }

    public PlaylistsPage(Context context) : base(context)
    {
        Clickable = true;

        _content = new LinearLayout(context) { Orientation = global::Android.Widget.Orientation.Vertical };
        AddView(_content, new FrameLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));

        var header = new LinearLayout(context) { Orientation = global::Android.Widget.Orientation.Horizontal };
        header.SetGravity(GravityFlags.CenterVertical);
        header.SetPadding(Dp(12), Dp(10), Dp(16), Dp(6));

        _backButton = new IconButton(context);
        _backButton.SetIcon(IconKind.Back);
        _backButton.StrokePx = Dp(1.6f);
        _backButton.Click += (_, _) => HandleBack();
        header.AddView(_backButton, new LinearLayout.LayoutParams(Dp(40), Dp(40)));

        _titleView = new TextView(context) { TextSize = 21f };
        _titleView.Typeface = Typeface.DefaultBold;
        var titleParams = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)
        {
            LeftMargin = Dp(10)
        };
        header.AddView(_titleView, titleParams);

        _createButton = new TextView(context)
        {
            Text = "+",
            TextSize = 24f,
            Gravity = GravityFlags.Center,
            Clickable = true
        };
        _createButton.Click += (_, _) => CreateRequested?.Invoke();
        header.AddView(_createButton, new LinearLayout.LayoutParams(Dp(38), Dp(38)));

        _addTracksButton = new TextView(context)
        {
            TextSize = 13f,
            Gravity = GravityFlags.Center,
            Clickable = true,
            Visibility = ViewStates.Gone
        };
        _addTracksButton.SetPadding(Dp(8), 0, Dp(4), 0);
        _addTracksButton.Click += (_, _) =>
        {
            var open = FindPlaylist(_openPlaylistId);
            if (open != null) AddTracksRequested?.Invoke(open);
        };
        header.AddView(_addTracksButton, new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.WrapContent, Dp(38)));

        _content.AddView(header);

        var sorts = new LinearLayout(context) { Orientation = global::Android.Widget.Orientation.Horizontal };
        sorts.SetGravity(GravityFlags.CenterVertical);
        sorts.SetPadding(Dp(16), Dp(8), Dp(16), Dp(8));

        _sortTitle = BuildChip(context, I18n.SortAZ());
        _sortTitle.Click += (_, _) => SetSort(PlaylistSort.Title);
        sorts.AddView(_sortTitle, new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.WrapContent, Dp(30)) { RightMargin = Dp(6) });

        _sortCreated = BuildChip(context, I18n.SortCreated());
        _sortCreated.Click += (_, _) => SetSort(PlaylistSort.Created);
        sorts.AddView(_sortCreated, new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.WrapContent, Dp(30)));

        _content.AddView(sorts);

        var holder = new FrameLayout(context);
        _list = new ListView(context) { Divider = null };
        holder.AddView(_list, new FrameLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));

        _emptyView = new TextView(context) { TextSize = 13f, Gravity = GravityFlags.Center, Visibility = ViewStates.Gone };
        holder.AddView(_emptyView, new FrameLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));

        _content.AddView(holder, new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, 0, 1f));

        ApplyPalette(null);
    }

    public bool GlassEnabled
    {
        get => _glassEnabled;
        set
        {
            if (_glassEnabled == value) return;
            _glassEnabled = value;
            ApplyPalette(_palette);
        }
    }

    public void ApplyTopInset(int statusBarHeightPx)
    {
        if (statusBarHeightPx <= 0) return;
        _content.SetPadding(0, statusBarHeightPx, 0, 0);
    }

    public void Bind(List<TrackInfo> tracks, List<CustomPlaylist> playlists, ThemePalette? palette)
    {
        _tracks = tracks ?? new List<TrackInfo>();
        _playlists = playlists ?? new List<CustomPlaylist>();
        _palette = palette;

        if (_openPlaylistId != null && FindPlaylist(_openPlaylistId) == null)
            _openPlaylistId = null;

        _adapter ??= new TrackAdapter(this, _rows);
        if (!ReferenceEquals(_list.Adapter, _adapter)) _list.Adapter = _adapter;

        ApplyPalette(palette);
        Refresh();
    }

    public void Relocalize() => Refresh();

    public void ApplyPalette(ThemePalette? palette)
    {
        _palette = palette;
        var bg = palette?.WindowBg ?? RgbaColor.FromRgb(18, 18, 20);
        var textPrimary = palette?.TextPrimary ?? RgbaColor.FromRgb(236, 236, 240);
        var textSecondary = palette?.TextSecondary ?? RgbaColor.FromRgb(186, 186, 194);
        var textMuted = palette?.TextMuted ?? RgbaColor.FromRgb(140, 140, 148);
        var accent = palette?.Accent ?? RgbaColor.FromRgb(224, 168, 74);

        SetBackgroundColor(Color.Argb(_glassEnabled ? 218 : 250, bg.R, bg.G, bg.B));

        _titleView.SetTextColor(Color.Argb(textPrimary.A, textPrimary.R, textPrimary.G, textPrimary.B));
        _backButton.SetTint(Color.Argb(textPrimary.A, textPrimary.R, textPrimary.G, textPrimary.B));
        _createButton.SetTextColor(Color.Argb(accent.A, accent.R, accent.G, accent.B));
        _addTracksButton.SetTextColor(Color.Argb(accent.A, accent.R, accent.G, accent.B));
        _emptyView.SetTextColor(Color.Argb(textMuted.A, textMuted.R, textMuted.G, textMuted.B));

        Color accentCol = Color.Argb(accent.A, accent.R, accent.G, accent.B);
        Color textPri = Color.Argb(textPrimary.A, textPrimary.R, textPrimary.G, textPrimary.B);
        Color textMut = Color.Argb(textMuted.A, textMuted.R, textMuted.G, textMuted.B);
        Color panel = Color.Argb(255, Math.Min(255, bg.R + 14), Math.Min(255, bg.G + 14), Math.Min(255, bg.B + 14));

        StyleChip(_sortTitle, _sort == PlaylistSort.Title, accentCol, panel, textPri, textMut);
        StyleChip(_sortCreated, _sort == PlaylistSort.Created, accentCol, panel, textPri, textMut);

        _list.SetBackgroundColor(Color.Transparent);
        _adapter?.NotifyDataSetChanged();
    }

    public void NavigateToRoot()
    {
        _openPlaylistId = null;
    }

    public bool NavigateBack()
    {
        if (_openPlaylistId == null) return false;
        _openPlaylistId = null;
        Refresh();
        return true;
    }

    public void Refresh()
    {
        _rows.Clear();
        _sortTitle.Text = I18n.SortAZ();
        _sortCreated.Text = I18n.SortCreated();
        _addTracksButton.Text = I18n.AddTracks();

        if (_openPlaylistId == null)
        {
            var ordered = new List<CustomPlaylist>(_playlists);
            switch (_sort)
            {
                case PlaylistSort.Created:
                    ordered.Sort((a, b) => b.CreatedUtcTicks.CompareTo(a.CreatedUtcTicks));
                    break;
                default:
                    ordered.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
                    break;
            }

            foreach (var pl in ordered)
                _rows.Add(new Row { Playlist = pl });

            _titleView.Text = I18n.PlaylistsTitleWithCount(ordered.Count);
            _emptyView.Text = I18n.EmptyPlaylists();
            _createButton.Visibility = ViewStates.Visible;
            _addTracksButton.Visibility = ViewStates.Gone;
        }
        else
        {
            var open = FindPlaylist(_openPlaylistId);
            if (open == null)
            {
                _openPlaylistId = null;
                Refresh();
                return;
            }

            foreach (var track in Resolve(open))
                _rows.Add(new Row { Playlist = open, Track = track });

            _titleView.Text = string.IsNullOrWhiteSpace(open.Name) ? I18n.PlaylistsTitle() : open.Name;
            _emptyView.Text = I18n.EmptyPlaylistTracks();
            _createButton.Visibility = ViewStates.Gone;
            _addTracksButton.Visibility = ViewStates.Visible;
        }

        bool empty = _rows.Count == 0;
        _emptyView.Visibility = empty ? ViewStates.Visible : ViewStates.Gone;
        _list.Visibility = empty ? ViewStates.Gone : ViewStates.Visible;

        ApplyPalette(_palette);
        _adapter?.NotifyDataSetChanged();
    }

    private void HandleBack()
    {
        if (NavigateBack()) return;
        BackRequested?.Invoke();
    }

    private void SetSort(PlaylistSort sort)
    {
        if (_sort == sort) return;
        _sort = sort;
        Refresh();
    }

    private CustomPlaylist? FindPlaylist(string? id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        foreach (var pl in _playlists)
        {
            if (string.Equals(pl.Id, id, StringComparison.OrdinalIgnoreCase)) return pl;
        }
        return null;
    }

    internal List<TrackInfo> Resolve(CustomPlaylist pl)
    {
        var result = new List<TrackInfo>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in pl.Paths)
        {
            if (string.IsNullOrWhiteSpace(path) || !seen.Add(path)) continue;
            var track = FindTrack(path);
            if (track != null) result.Add(track);
        }
        return result;
    }

    private TrackInfo? FindTrack(string path)
    {
        foreach (var track in _tracks)
        {
            if (track != null && string.Equals(track.FilePath, path, StringComparison.OrdinalIgnoreCase))
                return track;
        }
        return null;
    }

    private void OnRowClick(int position)
    {
        if (position < 0 || position >= _rows.Count) return;
        var row = _rows[position];

        if (row.Playlist == null) return;

        if (row.Track != null)
        {
            var queue = Resolve(row.Playlist);
            int idx = -1;
            for (int i = 0; i < queue.Count; i++)
            {
                if (string.Equals(queue[i].FilePath, row.Track.FilePath, StringComparison.OrdinalIgnoreCase))
                {
                    idx = i;
                    break;
                }
            }
            if (idx < 0) idx = 0;
            TrackSelected?.Invoke(queue, idx);
            return;
        }

        _openPlaylistId = row.Playlist.Id;
        Refresh();
    }

    private void OnLongPress(Row row)
    {
        if (row.Playlist != null && row.Track == null)
            PlaylistLongPressed?.Invoke(row.Playlist);
    }

    private TextView BuildChip(Context context, string text)
    {
        var tv = new TextView(context)
        {
            TextSize = 13f,
            Gravity = GravityFlags.Center,
            Text = text,
            Clickable = true
        };
        tv.SetMaxLines(1);
        return tv;
    }

    private void StyleChip(TextView chip, bool selected, Color accent, Color panel,
                           Color textPrimary, Color textMuted)
    {
        var gd = new GradientDrawable();
        gd.SetCornerRadius(Dp(19));
        if (selected)
        {
            gd.SetColor(Color.Argb(255, accent.R, accent.G, accent.B));
            chip.SetTextColor(Color.Argb(255, 28, 22, 14));
        }
        else
        {
            gd.SetColor(Color.Argb(120, panel.R, panel.G, panel.B));
            gd.SetStroke(Math.Max(1, Dp(1)), Color.Argb(60, textMuted.R, textMuted.G, textMuted.B));
            chip.SetTextColor(Color.Argb(textMuted.A, textMuted.R, textMuted.G, textMuted.B));
        }
        chip.Background = gd;
        chip.SetPadding(Dp(14), 0, Dp(14), 0);
    }

    private int Dp(float dp) =>
        (int)TypedValue.ApplyDimension(ComplexUnitType.Dip, dp, Resources!.DisplayMetrics);

    private sealed class RowHolder : Java.Lang.Object
    {
        public TextView Title = null!;
        public TextView Sub = null!;
        public TextView Remove = null!;
        public TextView AccentBar = null!;
        public EventHandler? RemoveHandler;
        public Row? Row;
        public int Position;
    }

    private sealed class TrackAdapter : BaseAdapter
    {
        private readonly PlaylistsPage _owner;
        private readonly List<Row> _rows;

        public TrackAdapter(PlaylistsPage owner, List<Row> rows)
        {
            _owner = owner;
            _rows = rows;
        }

        public override int Count => _rows.Count;

        public override Java.Lang.Object? GetItem(int position) => Java.Lang.Integer.ValueOf(position);

        public override long GetItemId(int position) => position;

        public override View GetView(int position, View? convertView, ViewGroup? parent)
        {
            var ctx = _owner.Context!;
            View view;
            RowHolder holder;

            if (convertView is LinearLayout existing && existing.Tag is RowHolder h)
            {
                view = existing;
                holder = h;
            }
            else
            {
                var row = new LinearLayout(ctx) { Orientation = global::Android.Widget.Orientation.Horizontal };
                row.SetGravity(GravityFlags.CenterVertical);
                row.SetPadding(_owner.Dp(10), _owner.Dp(11), _owner.Dp(14), _owner.Dp(11));

                holder = new RowHolder();

                holder.AccentBar = new TextView(ctx);
                row.AddView(holder.AccentBar, new LinearLayout.LayoutParams(_owner.Dp(3), _owner.Dp(38)));

                var textCol = new LinearLayout(ctx) { Orientation = global::Android.Widget.Orientation.Vertical };
                var textParams = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)
                {
                    LeftMargin = _owner.Dp(10)
                };
                row.AddView(textCol, textParams);

                holder.Title = new TextView(ctx) { TextSize = 15f };
                holder.Title.SetMaxLines(1);
                holder.Title.Ellipsize = global::Android.Text.TextUtils.TruncateAt.End;
                textCol.AddView(holder.Title);

                holder.Sub = new TextView(ctx) { TextSize = 11f };
                holder.Sub.SetMaxLines(1);
                holder.Sub.Ellipsize = global::Android.Text.TextUtils.TruncateAt.End;
                var subParams = new LinearLayout.LayoutParams(
                    ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
                {
                    TopMargin = _owner.Dp(2)
                };
                textCol.AddView(holder.Sub, subParams);

                holder.Remove = new TextView(ctx)
                {
                    Text = "×",
                    TextSize = 20f,
                    Gravity = GravityFlags.Center,
                    Clickable = true
                };
                row.AddView(holder.Remove, new LinearLayout.LayoutParams(_owner.Dp(34), _owner.Dp(34)));

                row.Tag = holder;
                view = row;
            }

            BindRow(holder, position);
            holder.Row = _rows[position];
            holder.Position = position;
            view.Click -= RowClick;
            view.Click += RowClick;
            view.LongClick -= RowLongClick;
            view.LongClick += RowLongClick;
            return view;
        }

        private void RowClick(object? sender, EventArgs e)
        {
            if (sender is LinearLayout row && row.Tag is RowHolder holder)
                _owner.OnRowClick(holder.Position);
        }

        private void RowLongClick(object? sender, View.LongClickEventArgs e)
        {
            e.Handled = true;
            if (sender is LinearLayout row && row.Tag is RowHolder holder && holder.Row != null)
                _owner.OnLongPress(holder.Row);
        }

        private void BindRow(RowHolder holder, int position)
        {
            if (position < 0 || position >= _rows.Count) return;
            var entry = _rows[position];
            var pal = _owner._palette;
            var textPrimary = pal?.TextPrimary ?? RgbaColor.FromRgb(236, 236, 240);
            var textSecondary = pal?.TextSecondary ?? RgbaColor.FromRgb(186, 186, 194);
            var textMuted = pal?.TextMuted ?? RgbaColor.FromRgb(140, 140, 148);
            var accent = pal?.Accent ?? RgbaColor.FromRgb(224, 168, 74);

            if (entry.Playlist != null && entry.Track == null)
            {
                holder.Title.Text = string.IsNullOrWhiteSpace(entry.Playlist.Name) ? I18n.PlaylistsTitle() : entry.Playlist.Name;
                holder.Sub.Text = I18n.TrackCount(_owner.Resolve(entry.Playlist).Count);
                holder.Remove.Visibility = ViewStates.Gone;
                holder.AccentBar.SetBackgroundColor(Color.Transparent);
            }
            else
            {
                var track = entry.Track!;
                holder.Title.Text = track.DisplayTitle;
                holder.Sub.Text = $"{track.DisplayArtist} · {track.Album}";
                holder.Remove.Visibility = ViewStates.Visible;
                holder.Remove.SetTextColor(Color.Argb(textMuted.A, textMuted.R, textMuted.G, textMuted.B));

                holder.Remove.Click -= holder.RemoveHandler;
                string path = track.FilePath;
                CustomPlaylist pl = entry.Playlist!;
                holder.RemoveHandler = (_, _) => _owner.RemoveTrackRequested?.Invoke(pl, path);
                holder.Remove.Click += holder.RemoveHandler;
            }

            holder.Title.SetTextColor(Color.Argb(textPrimary.A, textPrimary.R, textPrimary.G, textPrimary.B));
            holder.Sub.SetTextColor(Color.Argb(textSecondary.A, textSecondary.R, textSecondary.G, textSecondary.B));
            _ = accent;
        }
    }
}
