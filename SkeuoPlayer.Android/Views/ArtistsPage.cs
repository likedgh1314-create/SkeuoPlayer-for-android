using System;
using System.Collections.Generic;
using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Util;
using Android.Views;
using Android.Widget;
using SkeuoPlayer.Android.Audio;
using SkeuoPlayer.Core.Model;
using SkeuoPlayer.Core.Theme;
namespace SkeuoPlayer.Android.Views;
public sealed class ArtistsPage : FrameLayout
{
    public enum ArtistSort
    {
        Title,
        Count
    }
    public event Action<List<TrackInfo>, int>? TrackSelected;
    public event Action<string>? TrackLongPressed;
    public event Action? BackRequested;
    private readonly LinearLayout _content;
    private readonly IconButton _backButton;
    private readonly TextView _titleView;
    private readonly TextView _sortTitle;
    private readonly TextView _sortCount;
    private readonly IconButton _sortDirButton;
    private readonly LinearLayout _sortsBar;
    private readonly ListView _list;
    private readonly TextView _emptyView;
    private readonly List<Row> _rows = new List<Row>();
    private ArtistAdapter? _adapter;
    private List<TrackInfo> _tracks = new List<TrackInfo>();
    private List<ArtistGroup> _groups = new List<ArtistGroup>();
    private ThemePalette? _palette;
    private ArtistGroup? _openGroup;
    private ArtistSort _sort = ArtistSort.Title;
    private bool _descending;
    private bool _glassEnabled;
    private Bitmap? _glassBackdropBitmap;
    private ImageView? _glassBackdropImage;
    public string? CurrentPath { get; set; }
    private sealed class Row
    {
        public ArtistGroup? Group;
        public TrackInfo? Track;
    }
    private sealed class ArtistGroup
    {
        public string Name = string.Empty;
        public List<TrackInfo> Tracks = new List<TrackInfo>();
        public int Year;
    }
    public ArtistsPage(Context context) : base(context)
    {
        Clickable = true;
        _content = new LinearLayout(context) { Orientation = global::Android.Widget.Orientation.Vertical };
        AddView(_content, new FrameLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));
        _glassBackdropImage = new ImageView(context) { Clickable = false };
        _glassBackdropImage?.SetScaleType(ImageView.ScaleType.CenterCrop);
        AddView(_glassBackdropImage, 0, new FrameLayout.LayoutParams(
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
        _content.AddView(header);
        var sorts = new LinearLayout(context) { Orientation = global::Android.Widget.Orientation.Horizontal };
        _sortsBar = sorts;
        sorts.SetGravity(GravityFlags.CenterVertical);
        sorts.SetPadding(Dp(16), Dp(8), Dp(16), Dp(8));
        _sortTitle = BuildChip(context, I18n.SortAZ());
        _sortTitle.Click += (_, _) => SetSort(ArtistSort.Title);
        sorts.AddView(_sortTitle, new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.WrapContent, Dp(30)) { RightMargin = Dp(6) });
        _sortCount = BuildChip(context, I18n.SortTrackCount());
        _sortCount.Click += (_, _) => SetSort(ArtistSort.Count);
        sorts.AddView(_sortCount, new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.WrapContent, Dp(30)));
        _sortDirButton = new IconButton(context);
        _sortDirButton.SetIcon(IconKind.SortAsc);
        _sortDirButton.StrokePx = Dp(1.5f);
        _sortDirButton.Click += (_, _) => ToggleDescending();
        sorts.AddView(_sortDirButton, new LinearLayout.LayoutParams(Dp(32), Dp(32)) { LeftMargin = Dp(6) });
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
    public Bitmap? GlassBackdropBitmap
    {
        set
        {
            _glassBackdropBitmap = value;
            ApplyPalette(_palette);
        }
    }
    public void ApplyTopInset(int statusBarHeightPx)
    {
        _content.SetPadding(0, Math.Max(0, statusBarHeightPx), 0, 0);
    }
    public void Bind(List<TrackInfo> tracks, ThemePalette? palette)
    {
        _tracks = tracks ?? new List<TrackInfo>();
        _palette = palette;
        _descending = ListSortState.LoadDescending();
        _openGroup = null;
        BuildGroups();
        _adapter ??= new ArtistAdapter(this, _rows);
        if (!ReferenceEquals(_list.Adapter, _adapter)) _list.Adapter = _adapter;
        ApplyPalette(palette);
        Refresh();
    }
    public void Relocalize() => Refresh();
    public void ApplyPalette(ThemePalette? palette)
    {
        _palette = palette;
        var bg = palette?.WindowBg ?? RgbaColor.FromRgb(18, 18, 20);
        bool dark = palette?.IsDark ?? true;
        var textPrimary = palette?.TextPrimary ?? RgbaColor.FromRgb(236, 236, 240);
        var textMuted = palette?.TextMuted ?? RgbaColor.FromRgb(140, 140, 148);
        var accent = palette?.Accent ?? RgbaColor.FromRgb(224, 168, 74);
        if (_glassEnabled && _glassBackdropBitmap != null)
        {
            if (SkeuoPlayer.Android.Glass.AndroidGlassEngine.UsesSystemBlur)
            {
                _glassBackdropImage!.SetImageBitmap(_glassBackdropBitmap);
                SkeuoPlayer.Android.Glass.AndroidGlassEngine.ConfigureDisplayView(_glassBackdropImage);
                Background = null;
                _glassBackdropImage.Visibility = ViewStates.Visible;
            }
            else
            {
                var backdrop = new BitmapDrawable(Resources, _glassBackdropBitmap);
                backdrop.Paint!.FilterBitmap = true;
                backdrop.Paint!.AntiAlias = true;
                Background = backdrop;
                if (_glassBackdropImage != null) _glassBackdropImage.Visibility = ViewStates.Gone;
            }
        }
        else
        {
            if (_glassBackdropImage != null) _glassBackdropImage.Visibility = ViewStates.Gone;
            Background = null;
            SetBackgroundColor(Color.Argb(_glassEnabled ? (dark ? 168 : 204) : 250, bg.R, bg.G, bg.B));
        }
        _titleView.SetTextColor(Color.Argb(textPrimary.A, textPrimary.R, textPrimary.G, textPrimary.B));
        _backButton.SetTint(Color.Argb(textPrimary.A, textPrimary.R, textPrimary.G, textPrimary.B));
        _emptyView.SetTextColor(Color.Argb(textMuted.A, textMuted.R, textMuted.G, textMuted.B));
        Color accentCol = Color.Argb(accent.A, accent.R, accent.G, accent.B);
        Color textPri = Color.Argb(textPrimary.A, textPrimary.R, textPrimary.G, textPrimary.B);
        Color textMut = Color.Argb(textMuted.A, textMuted.R, textMuted.G, textMuted.B);
        Color panel = Color.Argb(255, Math.Min(255, bg.R + 14), Math.Min(255, bg.G + 14), Math.Min(255, bg.B + 14));
        StyleChip(_sortTitle, _sort == ArtistSort.Title, accentCol, panel, textPri, textMut);
        StyleChip(_sortCount, _sort == ArtistSort.Count, accentCol, panel, textPri, textMut);
        _sortDirButton.SetTint(accentCol);
        _sortDirButton.SetIcon(_descending ? IconKind.SortDesc : IconKind.SortAsc);
        _list.SetBackgroundColor(Color.Transparent);
        _adapter?.NotifyDataSetChanged();
    }
    public void NavigateToRoot()
    {
        _openGroup = null;
    }
    public bool NavigateBack()
    {
        if (_openGroup == null) return false;
        _openGroup = null;
        Refresh();
        return true;
    }
    public void Refresh()
    {
        _rows.Clear();
        _sortTitle.Text = I18n.SortAZ();
        _sortCount.Text = I18n.SortTrackCount();
        if (_openGroup == null)
        {
            _sortsBar.Visibility = ViewStates.Visible;
            var ordered = new List<ArtistGroup>(_groups);
            switch (_sort)
            {
                case ArtistSort.Count:
                    ordered.Sort((a, b) =>
                    {
                        int r = b.Tracks.Count.CompareTo(a.Tracks.Count);
                        return r != 0 ? r : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                    });
                    break;
                default:
                    ordered.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
                    break;
            }
            if (_descending) ordered.Reverse();
            foreach (var group in ordered)
                _rows.Add(new Row { Group = group });
            _titleView.Text = I18n.ArtistsTitle();
            _emptyView.Text = I18n.EmptyArtists();
        }
        else
        {
            _sortsBar.Visibility = ViewStates.Gone;
            _openGroup.Tracks.Sort((a, b) => string.Compare(a?.DisplayTitle, b?.DisplayTitle, StringComparison.OrdinalIgnoreCase));
            if (_descending) _openGroup.Tracks.Reverse();
            foreach (var track in _openGroup.Tracks)
            {
                if (track != null) _rows.Add(new Row { Group = _openGroup, Track = track });
            }
            _titleView.Text = _openGroup.Name;
            _emptyView.Text = I18n.EmptyArtists();
        }
        bool empty = _rows.Count == 0;
        _emptyView.Visibility = empty ? ViewStates.Visible : ViewStates.Gone;
        _list.Visibility = empty ? ViewStates.Gone : ViewStates.Visible;
        ApplyPalette(_palette);
        _adapter?.NotifyDataSetChanged();
    }
    private void BuildGroups()
    {
        _groups.Clear();
        var byName = new Dictionary<string, ArtistGroup>(StringComparer.OrdinalIgnoreCase);
        foreach (var track in _tracks)
        {
            if (track == null || string.IsNullOrEmpty(track.FilePath)) continue;
            if (track.DurationMs > 0 && track.DurationMs < MediaLibrary.MinTrackDurationMs) continue;
            string rawName = track.DisplayArtist ?? I18n.UnknownArtist();
            if (!byName.TryGetValue(rawName, out var group))
            {
                group = new ArtistGroup { Name = rawName };
                byName[rawName] = group;
                _groups.Add(group);
            }
            group.Tracks.Add(track);
            if (track.Year > group.Year) group.Year = track.Year;
        }
        foreach (var group in _groups)
            group.Tracks.Sort((a, b) => string.Compare(a?.DisplayTitle, b?.DisplayTitle, StringComparison.OrdinalIgnoreCase));
    }
    private void HandleBack()
    {
        if (NavigateBack()) return;
        BackRequested?.Invoke();
    }
    private void SetSort(ArtistSort sort)
    {
        if (_sort == sort) return;
        _sort = sort;
        Refresh();
    }
    private void ToggleDescending()
    {
        _descending = !_descending;
        ListSortState.Store(_descending);
        Refresh();
    }
    private void OnRowClick(int position)
    {
        if (position < 0 || position >= _rows.Count) return;
        var row = _rows[position];
        if (row.Group == null) return;
        if (row.Track != null)
        {
            var queue = row.Group.Tracks;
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
        _openGroup = row.Group;
        Refresh();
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
        PressTricks.Attach(tv);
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
            gd.SetColor(Color.Argb(_glassEnabled ? 136 : 120, panel.R, panel.G, panel.B));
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
        public TextView AccentBar = null!;
        public EventHandler<View.LongClickEventArgs>? LongClickHandler;
        public int Position;
    }
    private sealed class ArtistAdapter : BaseAdapter
    {
        private readonly ArtistsPage _owner;
        private readonly List<Row> _rows;
        public ArtistAdapter(ArtistsPage owner, List<Row> rows)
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
                AttachPressFeedback(row, ctx);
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
                row.Tag = holder;
                view = row;
            }
            BindRow(holder, position);
            holder.Position = position;
            view.Click -= RowClick;
            view.Click += RowClick;
            view.LongClick -= holder.LongClickHandler;
            holder.LongClickHandler = (_, e) =>
            {
                if (holder.Position < 0 || holder.Position >= _rows.Count) return;
                var entry = _rows[holder.Position];
                if (entry.Track == null) return;
                e.Handled = true;
                _owner.TrackLongPressed?.Invoke(entry.Track.FilePath);
            };
            view.LongClick += holder.LongClickHandler;
            SkeuoPlayer.Android.AppFont.ApplyTree(view);
            return view;
        }
        private void RowClick(object? sender, EventArgs e)
        {
            if (sender is LinearLayout row && row.Tag is RowHolder holder)
                _owner.OnRowClick(holder.Position);
        }
        private static void AttachPressFeedback(View row, Context ctx)
        {
            try
            {
                var tv = new TypedValue();
                if (ctx.Theme.ResolveAttribute(global::Android.Resource.Attribute.SelectableItemBackground, tv, true) && tv.ResourceId != 0)
                    row.SetBackgroundResource(tv.ResourceId);
            }
            catch { }
        }
        private void BindRow(RowHolder holder, int position)
        {
            if (position < 0 || position >= _rows.Count) return;
            var entry = _rows[position];
            var pal = _owner._palette;
            var textPrimary = pal?.TextPrimary ?? RgbaColor.FromRgb(236, 236, 240);
            var textSecondary = pal?.TextSecondary ?? RgbaColor.FromRgb(186, 186, 194);
            var accent = pal?.Accent ?? RgbaColor.FromRgb(224, 168, 74);
            bool isCurrent = false;
            if (entry.Group == null) return;
            if (entry.Track != null)
            {
                holder.Sub.Visibility = ViewStates.Visible;
                holder.Title.Text = entry.Track.DisplayTitle;
                holder.Sub.Text = entry.Track.Album;
                isCurrent = string.Equals(entry.Track.FilePath, _owner.CurrentPath, StringComparison.OrdinalIgnoreCase);
            }
            else
            {
                holder.Sub.Visibility = ViewStates.Visible;
                holder.Title.Text = entry.Group.Name;
                int count = entry.Group.Tracks.Count;
                holder.Sub.Text = entry.Group.Year > 0
                    ? $"{count} · {entry.Group.Year}"
                    : count.ToString();
            }
            holder.Title.SetTextColor(isCurrent
                ? Color.Argb(255, accent.R, accent.G, accent.B)
                : Color.Argb(textPrimary.A, textPrimary.R, textPrimary.G, textPrimary.B));
            holder.Sub.SetTextColor(Color.Argb(textSecondary.A, textSecondary.R, textSecondary.G, textSecondary.B));
            holder.AccentBar.SetBackgroundColor(isCurrent
                ? Color.Argb(255, accent.R, accent.G, accent.B)
                : Color.Transparent);
        }
    }
}
