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
public sealed class AlbumsPage : FrameLayout
{
    public enum AlbumSort
    {
        Title,
        Count,
        Year
    }
    public event Action<List<TrackInfo>, int>? TrackSelected;
    public event Action<string>? TrackLongPressed;
    public event Action? BackRequested;
    private readonly LinearLayout _content;
    private readonly IconButton _backButton;
    private readonly TextView _titleView;
    private readonly TextView _sortTitle;
    private readonly TextView _sortCount;
    private readonly TextView _sortYear;
    private readonly IconButton _sortDirButton;
    private readonly LinearLayout _sortsBar;
    private readonly ListView _list;
    private readonly TextView _emptyView;
    private readonly List<Row> _rows = new List<Row>();
    private AlbumAdapter? _adapter;
    private List<TrackInfo> _tracks = new List<TrackInfo>();
    private List<AlbumGroup> _groups = new List<AlbumGroup>();
    private ThemePalette? _palette;
    private AlbumGroup? _openGroup;
    private AlbumSort _sort = AlbumSort.Title;
    private bool _descending;
    private bool _glassEnabled;
    private Bitmap? _glassBackdropBitmap;
    private ImageView? _glassBackdropImage;
    public string? CurrentPath { get; set; }
    private sealed class Row
    {
        public AlbumGroup? Group;
        public TrackInfo? Track;
        public int DisplayNumber;
        public bool IsDiscHeader;
        public int Disc;
    }
    private int _enrichGeneration;
    private sealed class AlbumGroup
    {
        public string Name = string.Empty;
        public string Artist = string.Empty;
        public int Year;
        public List<TrackInfo> Tracks = new List<TrackInfo>();
    }
    public AlbumsPage(Context context) : base(context)
    {
        Clickable = true;
        _content = new LinearLayout(context) { Orientation = global::Android.Widget.Orientation.Vertical };
        AddView(_content, new FrameLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));
        _glassBackdropImage = new ImageView(context)
        {
            Clickable = false
        };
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
        _sortTitle.Click += (_, _) => SetSort(AlbumSort.Title);
        sorts.AddView(_sortTitle, new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.WrapContent, Dp(30)) { RightMargin = Dp(6) });
        _sortCount = BuildChip(context, I18n.SortTrackCount());
        _sortCount.Click += (_, _) => SetSort(AlbumSort.Count);
        sorts.AddView(_sortCount, new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.WrapContent, Dp(30)) { RightMargin = Dp(6) });
        _sortYear = BuildChip(context, I18n.SortYear());
        _sortYear.Click += (_, _) => SetSort(AlbumSort.Year);
        sorts.AddView(_sortYear, new LinearLayout.LayoutParams(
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
        _enrichGeneration++;
        BuildGroups();
        _adapter ??= new AlbumAdapter(this, _rows);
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
        StyleChip(_sortTitle, _sort == AlbumSort.Title, accentCol, panel, textPri, textMut);
        StyleChip(_sortCount, _sort == AlbumSort.Count, accentCol, panel, textPri, textMut);
        StyleChip(_sortYear, _sort == AlbumSort.Year, accentCol, panel, textPri, textMut);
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
        _enrichGeneration++;
        Refresh();
        return true;
    }
    public void Refresh()
    {
        _rows.Clear();
        _sortTitle.Text = I18n.SortAZ();
        _sortCount.Text = I18n.SortTrackCount();
        _sortYear.Text = I18n.SortYear();
        if (_openGroup == null)
        {
            _sortsBar.Visibility = ViewStates.Visible;
            var ordered = new List<AlbumGroup>(_groups);
            switch (_sort)
            {
                case AlbumSort.Count:
                    ordered.Sort((a, b) =>
                    {
                        int r = b.Tracks.Count.CompareTo(a.Tracks.Count);
                        return r != 0 ? r : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                    });
                    break;
                case AlbumSort.Year:
                    ordered.Sort((a, b) =>
                    {
                        int r = b.Year.CompareTo(a.Year);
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
            _titleView.Text = I18n.AlbumsTitleWithCount(ordered.Count);
            _emptyView.Text = I18n.EmptyAlbums();
        }
        else
        {
            _sortsBar.Visibility = ViewStates.Gone;
            _openGroup.Tracks.Sort(CompareTracksByDiscAndTrack);
            if (_descending) _openGroup.Tracks.Reverse();
            bool multiDisc = false;
            foreach (var t in _openGroup.Tracks)
            {
                if (t != null && t.DiscNumber > 1) { multiDisc = true; break; }
            }
            var seenNumbers = new HashSet<int>();
            int positiveNumberCount = 0;
            foreach (var t in _openGroup.Tracks)
            {
                if (t == null) continue;
                if (t.TrackNumber > 0) { seenNumbers.Add(t.TrackNumber); positiveNumberCount++; }
            }
            bool numbersDegenerate = positiveNumberCount > 0 && seenNumbers.Count <= 1 && _openGroup.Tracks.Count > 1;
            int lastDisc = -1;
            int discSeq = 0;
            foreach (var track in _openGroup.Tracks)
            {
                if (track == null) continue;
                int disc = track.DiscNumber > 0 ? track.DiscNumber : 1;
                if (multiDisc && disc != lastDisc)
                {
                    lastDisc = disc;
                    discSeq = 0;
                    _rows.Add(new Row { Group = _openGroup, IsDiscHeader = true, Disc = disc });
                }
                discSeq++;
                int number = (!numbersDegenerate && track.TrackNumber > 0) ? track.TrackNumber : discSeq;
                _rows.Add(new Row { Group = _openGroup, Track = track, DisplayNumber = number });
            }
            _titleView.Text = _openGroup.Name;
            _emptyView.Text = I18n.EmptyAlbums();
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
        var byName = new Dictionary<string, AlbumGroup>(StringComparer.OrdinalIgnoreCase);
        foreach (var track in _tracks)
        {
            if (track == null || string.IsNullOrEmpty(track.FilePath)) continue;
            if (track.DurationMs > 0 && track.DurationMs < MediaLibrary.MinTrackDurationMs) continue;
            string rawName = string.IsNullOrWhiteSpace(track.Album) ? I18n.UnknownAlbum() : track.Album.Trim();
            if (!byName.TryGetValue(rawName, out var group))
            {
                group = new AlbumGroup { Name = rawName };
                byName[rawName] = group;
                _groups.Add(group);
            }
            group.Tracks.Add(track);
            if (string.IsNullOrWhiteSpace(group.Artist) && !string.IsNullOrWhiteSpace(track.DisplayArtist))
                group.Artist = track.DisplayArtist;
            if (track.Year > group.Year) group.Year = track.Year;
        }
        foreach (var group in _groups)
            group.Tracks.Sort(CompareTracksByDiscAndTrack);
    }
    private static int CompareTracksByDiscAndTrack(TrackInfo? a, TrackInfo? b)
    {
        if (ReferenceEquals(a, b)) return 0;
        if (a == null) return -1;
        if (b == null) return 1;
        int da = a.DiscNumber <= 0 ? 1 : a.DiscNumber;
        int db = b.DiscNumber <= 0 ? 1 : b.DiscNumber;
        int r = da.CompareTo(db);
        if (r != 0) return r;
        int ta = a.TrackNumber <= 0 ? int.MaxValue : a.TrackNumber;
        int tb = b.TrackNumber <= 0 ? int.MaxValue : b.TrackNumber;
        r = ta.CompareTo(tb);
        if (r != 0) return r;
        return string.Compare(a.DisplayTitle, b.DisplayTitle, StringComparison.OrdinalIgnoreCase);
    }
    private void HandleBack()
    {
        if (NavigateBack()) return;
        BackRequested?.Invoke();
    }
    private void SetSort(AlbumSort sort)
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
        if (row.IsDiscHeader && row.Track == null) return;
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
        RequestEnrichNumbers(_openGroup);
    }
    private void RequestEnrichNumbers(AlbumGroup? group)
    {
        if (group == null) return;
        bool missing = false;
        foreach (var t in group.Tracks)
        {
            if (t != null && t.TrackNumber <= 0) { missing = true; break; }
        }
        if (!missing) return;
        int gen = ++_enrichGeneration;
        var ctx = Context;
        var tracks = new List<TrackInfo>(group.Tracks);
        System.Threading.Tasks.Task.Run(() =>
        {
            int changed = 0;
            try { changed = MediaLibrary.EnrichTrackNumbers(ctx, tracks); } catch { }
            if (changed <= 0) return;
            var handler = new global::Android.OS.Handler(global::Android.OS.Looper.MainLooper!);
            handler.Post(() =>
            {
                try
                {
                    if (gen != _enrichGeneration) return;
                    if (!ReferenceEquals(_openGroup, group)) return;
                    Refresh();
                }
                catch { }
            });
        });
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
    private sealed class AlbumAdapter : BaseAdapter
    {
        private readonly AlbumsPage _owner;
        private readonly List<Row> _rows;
        public AlbumAdapter(AlbumsPage owner, List<Row> rows)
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
                holder.Title.Text = I18n.AlbumTrackTitle(
                    entry.Track.DiscNumber, entry.DisplayNumber, entry.Track.DisplayTitle, false);
                holder.Sub.Text = entry.Track.DisplayArtist;
                isCurrent = string.Equals(entry.Track.FilePath, _owner.CurrentPath, StringComparison.OrdinalIgnoreCase);
            }
            else if (entry.IsDiscHeader)
            {
                holder.Title.Text = I18n.AlbumDiscHeader(entry.Disc);
                holder.Sub.Text = string.Empty;
                holder.Sub.Visibility = ViewStates.Gone;
                isCurrent = false;
            }
            else
            {
                holder.Sub.Visibility = ViewStates.Visible;
                holder.Title.Text = entry.Group.Name;
                string artist = string.IsNullOrWhiteSpace(entry.Group.Artist) ? string.Empty : entry.Group.Artist + " · ";
                holder.Sub.Text = artist + I18n.AlbumInfo(entry.Group.Tracks.Count, entry.Group.Year);
            }
            if (entry.IsDiscHeader)
            {
                holder.Title.SetTextColor(Color.Argb(255, accent.R, accent.G, accent.B));
                holder.Sub.SetTextColor(Color.Argb(textSecondary.A, textSecondary.R, textSecondary.G, textSecondary.B));
                holder.AccentBar.SetBackgroundColor(Color.Transparent);
                return;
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
