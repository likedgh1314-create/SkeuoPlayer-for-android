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
public sealed class LibraryPage : FrameLayout
{
    private const int MinDurationMs = 30000;
    public enum Category
    {
        All,
        Favorites,
        Recent,
        HiRes
    }
    public enum SortOrder
    {
        Title,
        Duration,
        Year,
        Artist,
        Album
    }
    private sealed class Row
    {
        public TrackInfo Track = null!;
    }
    private readonly IconButton _backButton;
    private readonly LinearLayout _content;
    private readonly TextView _titleView;
    private readonly TextView _countView;
    private readonly TextView _allTab;
    private readonly TextView _favTab;
    private readonly TextView _recentTab;
    private readonly TextView _hiresTab;
    private readonly LinearLayout _recentClearRow;
    private readonly TextView _recentClear;
    private readonly TextView _sortTitle;
    private readonly TextView _sortDuration;
    private readonly TextView _sortYear;
    private readonly TextView _sortArtist;
    private readonly TextView _sortAlbum;
    private readonly TextView _sortLabel;
    private readonly IconButton _sortDirButton;
    private readonly EditText _searchBox;
    private readonly TextView _searchClear;
    private readonly LinearLayout _historyBar;
    private readonly HorizontalScrollView _historyScroll;
    private readonly TextView _historyLabel;
    private readonly ListView _list;
    private readonly TextView _emptyView;
    private readonly MiniProgressBar _nowProgress;
    private readonly TextView _nowTitle;
    private readonly TextView _nowTime;
    private readonly IconButton _nowPlayButton;
    private readonly List<Row> _rows = new List<Row>();
    private TrackAdapter? _adapter;
    private readonly Action _debounceRefresh;
    private List<TrackInfo> _tracks = new List<TrackInfo>();
    private AppSettings? _settings;
    private ThemePalette? _palette;
    private Category _category = Category.All;
    private SortOrder _sort = SortOrder.Title;
    private bool _descending;
    private string? _currentPath;
    private string? _currentTitle;
    private bool _glassEnabled;
    private Bitmap? _glassBackdropBitmap;
    private ImageView? _glassBackdropImage;
    private string _keyword = string.Empty;
    public event Action<List<TrackInfo>, int>? TrackSelected;
    public event Action? BackRequested;
    public event Action<string>? FavoriteToggled;
    public event Action<string>? AddToPlaylistRequested;
    public event Action<string>? TrackLongPressed;
    public event Action? RecentClearRequested;
    public event Action? PlayPauseRequested;
    public LibraryPage(Context context) : base(context)
    {
        Clickable = true;
        _debounceRefresh = Refresh;
        var content = new LinearLayout(context) { Orientation = global::Android.Widget.Orientation.Vertical };
        _content = content;
        AddView(content, new FrameLayout.LayoutParams(
            global::Android.Views.ViewGroup.LayoutParams.MatchParent, global::Android.Views.ViewGroup.LayoutParams.MatchParent));
        _glassBackdropImage = new ImageView(context)
        {
            Clickable = false
        };
        _glassBackdropImage?.SetScaleType(ImageView.ScaleType.CenterCrop);
        AddView(_glassBackdropImage, 0, new FrameLayout.LayoutParams(
            global::Android.Views.ViewGroup.LayoutParams.MatchParent, global::Android.Views.ViewGroup.LayoutParams.MatchParent));
        var header = new LinearLayout(context) { Orientation = global::Android.Widget.Orientation.Horizontal };
        header.SetGravity(GravityFlags.CenterVertical);
        header.SetPadding(Dp(12), Dp(10), Dp(16), Dp(6));
        _backButton = new IconButton(context);
        _backButton.SetIcon(IconKind.Back);
        _backButton.StrokePx = Dp(1.6f);
        _backButton.Click += (_, _) => BackRequested?.Invoke();
        header.AddView(_backButton, new LinearLayout.LayoutParams(Dp(40), Dp(40)));
        _titleView = new TextView(context) { TextSize = 21f };
        _titleView.Typeface = Typeface.DefaultBold;
        var titleParams = new LinearLayout.LayoutParams(0, global::Android.Views.ViewGroup.LayoutParams.WrapContent, 1f);
        titleParams.LeftMargin = Dp(10);
        header.AddView(_titleView, titleParams);
        _countView = new TextView(context) { TextSize = 12f };
        _countView.Gravity = GravityFlags.CenterVertical | GravityFlags.Right;
        header.AddView(_countView, new LinearLayout.LayoutParams(
            global::Android.Views.ViewGroup.LayoutParams.WrapContent, global::Android.Views.ViewGroup.LayoutParams.WrapContent));
        content.AddView(header);
        var tabs = new LinearLayout(context) { Orientation = global::Android.Widget.Orientation.Horizontal };
        tabs.SetPadding(Dp(16), 0, Dp(16), 0);
        _allTab = BuildChip(context, I18n.LibraryTitleAll());
        _allTab.Click += (_, _) => SetCategory(Category.All);
        var allParams = new LinearLayout.LayoutParams(0, Dp(38), 1f);
        allParams.RightMargin = Dp(5);
        tabs.AddView(_allTab, allParams);
        _favTab = BuildChip(context, I18n.LibraryTitleFavorites());
        _favTab.Click += (_, _) => SetCategory(Category.Favorites);
        var favParams = new LinearLayout.LayoutParams(0, Dp(38), 1f);
        favParams.LeftMargin = Dp(5);
        favParams.RightMargin = Dp(5);
        tabs.AddView(_favTab, favParams);
        _recentTab = BuildChip(context, I18n.LibraryTitleRecent());
        _recentTab.Click += (_, _) => SetCategory(Category.Recent);
        var recentParams = new LinearLayout.LayoutParams(0, Dp(38), 1f);
        recentParams.LeftMargin = Dp(5);
        recentParams.RightMargin = Dp(5);
        tabs.AddView(_recentTab, recentParams);
        _hiresTab = BuildChip(context, I18n.LibraryTitleHires());
        _hiresTab.Click += (_, _) => SetCategory(Category.HiRes);
        var hiresParams = new LinearLayout.LayoutParams(0, Dp(38), 1f);
        hiresParams.LeftMargin = Dp(5);
        tabs.AddView(_hiresTab, hiresParams);
        content.AddView(tabs);
        var searchRow = new LinearLayout(context) { Orientation = global::Android.Widget.Orientation.Horizontal };
        searchRow.SetGravity(GravityFlags.CenterVertical);
        searchRow.SetPadding(Dp(16), Dp(10), Dp(16), 0);
        _searchBox = new EditText(context)
        {
            Hint = I18n.SearchHint(),
            TextSize = 14f
        };
        _searchBox.SetSingleLine(true);
        _searchBox.TextChanged += (_, _) => OnKeywordChanged(_searchBox.Text ?? string.Empty);
        _searchBox.EditorAction += (_, e) => CommitKeyword();
        searchRow.AddView(_searchBox, new LinearLayout.LayoutParams(0, Dp(42), 1f));
        _searchClear = new TextView(context)
        {
            Text = "\u00D7",
            TextSize = 18f,
            Gravity = GravityFlags.Center,
            Visibility = ViewStates.Gone
        };
        _searchClear.Clickable = true;
        _searchClear.Click += (_, _) => ClearKeyword();
        var clearParams = new LinearLayout.LayoutParams(Dp(38), Dp(38));
        clearParams.LeftMargin = Dp(4);
        searchRow.AddView(_searchClear, clearParams);
        content.AddView(searchRow);
        _historyBar = new LinearLayout(context) { Orientation = global::Android.Widget.Orientation.Horizontal };
        _historyBar.SetGravity(GravityFlags.CenterVertical);
        _historyBar.SetPadding(Dp(16), Dp(8), Dp(16), 0);
        _historyScroll = new HorizontalScrollView(context) { HorizontalScrollBarEnabled = false };
        _historyScroll.AddView(_historyBar, new FrameLayout.LayoutParams(
            global::Android.Views.ViewGroup.LayoutParams.WrapContent,
            global::Android.Views.ViewGroup.LayoutParams.WrapContent));
        _historyScroll.Visibility = ViewStates.Gone;
        content.AddView(_historyScroll);
        _historyLabel = new TextView(context) { TextSize = 11f };
        var sorts = new LinearLayout(context) { Orientation = global::Android.Widget.Orientation.Horizontal };
        sorts.SetGravity(GravityFlags.CenterVertical);
        sorts.SetPadding(Dp(16), Dp(10), Dp(16), Dp(8));
        var sortLabel = new TextView(context) { TextSize = 11f, Text = I18n.SortLabel() };
        _sortLabel = sortLabel;
        var sortLabelParams = new LinearLayout.LayoutParams(
            global::Android.Views.ViewGroup.LayoutParams.WrapContent, global::Android.Views.ViewGroup.LayoutParams.WrapContent);
        sortLabelParams.RightMargin = Dp(10);
        sorts.AddView(sortLabel, sortLabelParams);
        _sortTitle = BuildChip(context, I18n.SortAZ());
        _sortTitle.Click += (_, _) => SetSort(SortOrder.Title);
        var stParams = new LinearLayout.LayoutParams(global::Android.Views.ViewGroup.LayoutParams.WrapContent, Dp(30));
        stParams.RightMargin = Dp(6);
        sorts.AddView(_sortTitle, stParams);
        _sortDuration = BuildChip(context, I18n.SortDuration());
        _sortDuration.Click += (_, _) => SetSort(SortOrder.Duration);
        var sdParams = new LinearLayout.LayoutParams(global::Android.Views.ViewGroup.LayoutParams.WrapContent, Dp(30));
        sdParams.RightMargin = Dp(6);
        sorts.AddView(_sortDuration, sdParams);
        _sortYear = BuildChip(context, I18n.SortYear());
        _sortYear.Click += (_, _) => SetSort(SortOrder.Year);
        var syParams = new LinearLayout.LayoutParams(global::Android.Views.ViewGroup.LayoutParams.WrapContent, Dp(30));
        syParams.RightMargin = Dp(6);
        sorts.AddView(_sortYear, syParams);
        _sortArtist = BuildChip(context, I18n.SortArtist());
        _sortArtist.Click += (_, _) => SetSort(SortOrder.Artist);
        var saParams = new LinearLayout.LayoutParams(global::Android.Views.ViewGroup.LayoutParams.WrapContent, Dp(30));
        saParams.RightMargin = Dp(6);
        sorts.AddView(_sortArtist, saParams);
        _sortAlbum = BuildChip(context, I18n.SortAlbum());
        _sortAlbum.Click += (_, _) => SetSort(SortOrder.Album);
        sorts.AddView(_sortAlbum, new LinearLayout.LayoutParams(global::Android.Views.ViewGroup.LayoutParams.WrapContent, Dp(30)));
        _sortDirButton = new IconButton(context);
        _sortDirButton.SetIcon(IconKind.SortAsc);
        _sortDirButton.StrokePx = Dp(1.5f);
        _sortDirButton.Click += (_, _) => SetDescending(!_descending);
        var sortDirParams = new LinearLayout.LayoutParams(Dp(32), Dp(32));
        sortDirParams.LeftMargin = Dp(6);
        sorts.AddView(_sortDirButton, sortDirParams);
        var sortsScroll = new HorizontalScrollView(context) { HorizontalScrollBarEnabled = false };
        sortsScroll.AddView(sorts);
        content.AddView(sortsScroll);
        _recentClearRow = new LinearLayout(context) { Orientation = global::Android.Widget.Orientation.Horizontal };
        _recentClearRow.SetGravity(GravityFlags.CenterVertical | GravityFlags.Right);
        _recentClearRow.SetPadding(Dp(16), 0, Dp(16), Dp(8));
        _recentClearRow.Visibility = ViewStates.Gone;
        _recentClear = BuildChip(context, I18n.RecentClear());
        _recentClear.TextSize = 12f;
        _recentClear.Click += (_, _) => RecentClearRequested?.Invoke();
        _recentClearRow.AddView(_recentClear, new LinearLayout.LayoutParams(
            global::Android.Views.ViewGroup.LayoutParams.WrapContent, Dp(30)));
        content.AddView(_recentClearRow);
        var listHolder = new FrameLayout(context);
        _list = new ListView(context) { Divider = null };
        listHolder.AddView(_list, new FrameLayout.LayoutParams(
            global::Android.Views.ViewGroup.LayoutParams.MatchParent, global::Android.Views.ViewGroup.LayoutParams.MatchParent));
        _emptyView = new TextView(context)
        {
            TextSize = 13f,
            Gravity = GravityFlags.Center,
            Visibility = ViewStates.Gone
        };
        listHolder.AddView(_emptyView, new FrameLayout.LayoutParams(
            global::Android.Views.ViewGroup.LayoutParams.MatchParent, global::Android.Views.ViewGroup.LayoutParams.MatchParent));
        content.AddView(listHolder, new LinearLayout.LayoutParams(
            global::Android.Views.ViewGroup.LayoutParams.MatchParent, 0, 1f));
        var nowBar = new LinearLayout(context) { Orientation = global::Android.Widget.Orientation.Vertical };
        nowBar.SetPadding(Dp(16), Dp(10), Dp(16), Dp(14));
        var nowRow = new LinearLayout(context) { Orientation = global::Android.Widget.Orientation.Horizontal };
        nowRow.SetGravity(GravityFlags.CenterVertical);
        _nowTitle = new TextView(context) { TextSize = 13f };
        _nowTitle.SetMaxLines(1);
        _nowTitle.Ellipsize = global::Android.Text.TextUtils.TruncateAt.End;
        nowRow.AddView(_nowTitle, new LinearLayout.LayoutParams(0, global::Android.Views.ViewGroup.LayoutParams.WrapContent, 1f));
        _nowTime = new TextView(context) { TextSize = 11f };
        nowRow.AddView(_nowTime, new LinearLayout.LayoutParams(
            global::Android.Views.ViewGroup.LayoutParams.WrapContent, global::Android.Views.ViewGroup.LayoutParams.WrapContent));
        _nowPlayButton = new IconButton(context);
        _nowPlayButton.SetIcon(IconKind.Play);
        _nowPlayButton.StrokePx = Dp(1.6f);
        _nowPlayButton.Click += (_, _) => PlayPauseRequested?.Invoke();
        var nowPlayLp = new LinearLayout.LayoutParams(Dp(34), Dp(34));
        nowPlayLp.LeftMargin = Dp(10);
        nowRow.AddView(_nowPlayButton, nowPlayLp);
        nowBar.AddView(nowRow);
        _nowProgress = new MiniProgressBar(context);
        var progParams = new LinearLayout.LayoutParams(global::Android.Views.ViewGroup.LayoutParams.MatchParent, Dp(3));
        progParams.TopMargin = Dp(8);
        nowBar.AddView(_nowProgress, progParams);
        content.AddView(nowBar);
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
    public void Relocalize()
    {
        _allTab.Text = I18n.LibraryTitleAll();
        _favTab.Text = I18n.LibraryTitleFavorites();
        _recentTab.Text = I18n.LibraryTitleRecent();
        _recentClear.Text = I18n.RecentClear();
        _hiresTab.Text = I18n.LibraryTitleHires();
        _sortLabel.Text = I18n.SortLabel();
        _sortTitle.Text = I18n.SortAZ();
        _sortDuration.Text = I18n.SortDuration();
        _sortYear.Text = I18n.SortYear();
        _sortArtist.Text = I18n.SortArtist();
        _sortAlbum.Text = I18n.SortAlbum();
        RefreshSortDirIcon();
        _searchBox.Hint = I18n.SearchHint();
        Refresh();
    }
    public void Bind(List<TrackInfo> tracks, AppSettings? settings, ThemePalette? palette)
    {
        _tracks = tracks ?? new List<TrackInfo>();
        _settings = settings;
        _palette = palette;
        bool remember = settings?.RememberSortOrder == true;
        _descending = remember && settings!.LibrarySortDescending;
        if (!remember && settings != null) settings.LibrarySortDescending = false;
        _adapter ??= new TrackAdapter(this, _rows);
        if (!ReferenceEquals(_list.Adapter, _adapter)) _list.Adapter = _adapter;
        ApplyPalette(palette);
        Refresh();
    }
    public void ShowAll()
    {
        _category = Category.All;
        ClearKeyword();
    }
    public void ApplyPalette(ThemePalette? palette)
    {
        _palette = palette;
        var bg = palette?.WindowBg ?? RgbaColor.FromRgb(18, 18, 20);
        var textPrimary = palette?.TextPrimary ?? RgbaColor.FromRgb(236, 236, 240);
        var textSecondary = palette?.TextSecondary ?? RgbaColor.FromRgb(186, 186, 194);
        var textMuted = palette?.TextMuted ?? RgbaColor.FromRgb(140, 140, 148);
        var accent = palette?.Accent ?? RgbaColor.FromRgb(224, 168, 74);
        bool dark = palette?.IsDark ?? true;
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
        _countView.SetTextColor(Color.Argb(textMuted.A, textMuted.R, textMuted.G, textMuted.B));
        _backButton.SetTint(Color.Argb(textPrimary.A, textPrimary.R, textPrimary.G, textPrimary.B));
        Color accentCol = Color.Argb(accent.A, accent.R, accent.G, accent.B);
        Color textPri = Color.Argb(textPrimary.A, textPrimary.R, textPrimary.G, textPrimary.B);
        Color textSec = Color.Argb(textSecondary.A, textSecondary.R, textSecondary.G, textSecondary.B);
        Color textMut = Color.Argb(textMuted.A, textMuted.R, textMuted.G, textMuted.B);
        Color panel = Color.Argb(255,
            Math.Min(255, bg.R + 14), Math.Min(255, bg.G + 14), Math.Min(255, bg.B + 14));
        StyleChip(_allTab, _category == Category.All, accentCol, panel, textPri, textMut);
        StyleChip(_favTab, _category == Category.Favorites, accentCol, panel, textPri, textMut);
        StyleChip(_recentTab, _category == Category.Recent, accentCol, panel, textPri, textMut);
        StyleChip(_hiresTab, _category == Category.HiRes, accentCol, panel, textPri, textMut);
        StyleChip(_recentClear, false, accentCol, panel, textPri, textMut);
        StyleChip(_sortTitle, _sort == SortOrder.Title, accentCol, panel, textPri, textMut);
        StyleChip(_sortDuration, _sort == SortOrder.Duration, accentCol, panel, textPri, textMut);
        StyleChip(_sortYear, _sort == SortOrder.Year, accentCol, panel, textPri, textMut);
        StyleChip(_sortArtist, _sort == SortOrder.Artist, accentCol, panel, textPri, textMut);
        StyleChip(_sortAlbum, _sort == SortOrder.Album, accentCol, panel, textPri, textMut);
        _sortDirButton.SetTint(accentCol);
        _sortDirButton.SetIcon(_descending ? IconKind.SortDesc : IconKind.SortAsc);
        _emptyView.SetTextColor(textMut);
        var searchBg = new GradientDrawable();
        searchBg.SetCornerRadius(Dp(14));
        searchBg.SetColor(Color.Argb(_glassEnabled ? 136 : 170, panel.R, panel.G, panel.B));
        searchBg.SetStroke(Math.Max(1, Dp(1)), Color.Argb(60, textMut.R, textMut.G, textMut.B));
        _searchBox.Background = searchBg;
        _searchBox.SetTextColor(textPri);
        _searchBox.SetHintTextColor(Color.Argb(150, textMut.R, textMut.G, textMut.B));
        _searchBox.SetPadding(Dp(14), Dp(2), Dp(14), Dp(2));
        _searchClear.SetTextColor(textMut);
        _nowTitle.SetTextColor(textSec);
        _nowTime.SetTextColor(textMut);
        _nowPlayButton.SetTint(accentCol);
        _nowProgress.BarColor = accentCol;
        _nowProgress.TrackColor = Color.Argb(90, textMut.R, textMut.G, textMut.B);
        _list.SetBackgroundColor(Color.Transparent);
        _adapter?.NotifyDataSetChanged();
    }
    public void SyncPlayback(string? currentPath, string? currentTitle, bool playing)
    {
        _currentPath = currentPath;
        _currentTitle = currentTitle;
        string title = string.IsNullOrEmpty(currentTitle)
            ? string.Empty
            : (playing ? "▶  " : "Ⅱ  ") + currentTitle;
        _nowTitle.Text = string.IsNullOrEmpty(title) ? I18n.NotPlaying() : title;
        _nowPlayButton.SetIcon(playing ? IconKind.Pause : IconKind.Play);
        _adapter?.NotifyDataSetChanged();
    }
    public void SyncProgress(long positionMs, long totalMs)
    {
        _nowProgress.PositionMs = positionMs;
        _nowProgress.TotalMs = totalMs;
        _nowProgress.Invalidate();
        _nowTime.Text = $"{FormatClock(positionMs)} / {FormatClock(totalMs)}";
    }
    public void Refresh()
    {
        _rows.Clear();
        if (_category == Category.Recent)
        {
            if (_settings?.Incognito != true)
            {
                var byPath = new Dictionary<string, TrackInfo>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < _tracks.Count; i++)
                {
                    var t = _tracks[i];
                    if (t == null || string.IsNullOrEmpty(t.FilePath)) continue;
                    if (t.DurationMs > 0 && t.DurationMs < MinDurationMs) continue;
                    byPath[t.FilePath] = t;
                }
                var recent = ListeningStore.GetRecent();
                for (int i = 0; i < recent.Count; i++)
                {
                    if (!byPath.TryGetValue(recent[i], out var track)) continue;
                    if (_keyword.Length > 0 && !MatchKeyword(track, _keyword)) continue;
                    _rows.Add(new Row { Track = track });
                }
                if (_descending) _rows.Reverse();
            }
        }
        else
        {
            for (int i = 0; i < _tracks.Count; i++)
            {
                var t = _tracks[i];
                if (t == null || string.IsNullOrEmpty(t.FilePath)) continue;
                if (t.DurationMs > 0 && t.DurationMs < MinDurationMs) continue;
                if (_category == Category.Favorites)
                {
                    if (_settings?.Favorites.Contains(t.FilePath) != true) continue;
                }
                else if (_category == Category.HiRes)
                {
                    if (!t.IsHiRes) continue;
                }
                if (_keyword.Length > 0 && !MatchKeyword(t, _keyword)) continue;
                _rows.Add(new Row { Track = t });
            }
            SortRows();
        }
        _titleView.Text = _category switch
        {
            Category.Favorites => I18n.LibraryTitleFavorites(),
            Category.Recent => I18n.LibraryTitleRecent(),
            Category.HiRes => I18n.LibraryTitleHires(),
            _ => I18n.LibraryTitleAll()
        };
        _countView.Text = _keyword.Length > 0
            ? I18n.SearchResultCount(_rows.Count, _keyword)
            : I18n.TrackCount(_rows.Count);
        bool empty = _rows.Count == 0;
        _emptyView.Visibility = empty ? ViewStates.Visible : ViewStates.Gone;
        _list.Visibility = empty ? ViewStates.Gone : ViewStates.Visible;
        _emptyView.Text = _keyword.Length > 0
            ? I18n.SearchNoResult()
            : (_category switch
            {
                Category.Favorites => I18n.EmptyFavorites(),
                Category.Recent => _settings?.Incognito == true ? I18n.EmptyRecentIncognito() : I18n.EmptyRecent(),
                Category.HiRes => I18n.EmptyHires(),
                _ => I18n.EmptyAll()
            });
        _recentClearRow.Visibility = _category == Category.Recent ? ViewStates.Visible : ViewStates.Gone;
        _recentClear.Visibility = _category == Category.Recent && _rows.Count > 0 && _settings?.Incognito != true
            ? ViewStates.Visible : ViewStates.Gone;
        _searchClear.Visibility = _keyword.Length > 0 ? ViewStates.Visible : ViewStates.Gone;
        RenderHistory();
        ApplyPalette(_palette);
        _adapter?.NotifyDataSetChanged();
    }
    private void SortRows()
    {
        Comparison<Row> cmp;
        switch (_sort)
        {
            case SortOrder.Duration:
                cmp = (a, b) =>
                {
                    int da = a.Track.DurationMs;
                    int db = b.Track.DurationMs;
                    if (da <= 0 && db <= 0) return CompareTitle(a.Track, b.Track);
                    if (da <= 0) return 1;
                    if (db <= 0) return -1;
                    int r = da.CompareTo(db);
                    return r != 0 ? r : CompareTitle(a.Track, b.Track);
                };
                break;
            case SortOrder.Year:
                cmp = (a, b) =>
                {
                    int ya = a.Track.Year;
                    int yb = b.Track.Year;
                    if (ya <= 0 && yb <= 0) return CompareTitle(a.Track, b.Track);
                    if (ya <= 0) return 1;
                    if (yb <= 0) return -1;
                    int r = yb.CompareTo(ya);
                    return r != 0 ? r : CompareTitle(a.Track, b.Track);
                };
                break;
            case SortOrder.Artist:
                cmp = (a, b) =>
                {
                    int r = string.Compare(a.Track.DisplayArtist, b.Track.DisplayArtist, StringComparison.OrdinalIgnoreCase);
                    return r != 0 ? r : CompareTitle(a.Track, b.Track);
                };
                break;
            case SortOrder.Album:
                cmp = (a, b) =>
                {
                    int r = string.Compare(a.Track.Album, b.Track.Album, StringComparison.OrdinalIgnoreCase);
                    return r != 0 ? r : CompareTitle(a.Track, b.Track);
                };
                break;
            default:
                cmp = (a, b) => CompareTitle(a.Track, b.Track);
                break;
        }
        if (_descending)
            _rows.Sort((a, b) => -cmp(a, b));
        else
            _rows.Sort(cmp);
    }
    private static int CompareTitle(TrackInfo a, TrackInfo b)
    {
        int r = string.Compare(a.DisplayTitle, b.DisplayTitle, StringComparison.OrdinalIgnoreCase);
        if (r != 0) return r;
        return string.Compare(a.DisplayArtist, b.DisplayArtist, StringComparison.OrdinalIgnoreCase);
    }
    private void SetCategory(Category category)
    {
        if (_category == category) return;
        _category = category;
        Refresh();
    }
    private void SetSort(SortOrder sort)
    {
        if (_sort == sort) return;
        _sort = sort;
        Refresh();
    }
    private void RefreshSortDirIcon()
    {
        _sortDirButton.SetIcon(_descending ? IconKind.SortDesc : IconKind.SortAsc);
    }
    private void SetDescending(bool descending)
    {
        if (_descending == descending) return;
        _descending = descending;
        RefreshSortDirIcon();
        if (_settings != null)
        {
            if (_settings.RememberSortOrder)
            {
                _settings.LibrarySortDescending = descending;
                try { _settings.Save(); } catch { }
            }
            else
            {
                _settings.LibrarySortDescending = false;
            }
        }
        Refresh();
    }
    private static bool MatchKeyword(TrackInfo t, string keyword)
    {
        if (keyword.Length == 0) return true;
        if (Contains(t.DisplayTitle, keyword)) return true;
        if (Contains(t.DisplayArtist, keyword)) return true;
        if (Contains(t.Album, keyword)) return true;
        return false;
    }
    private static bool Contains(string? source, string keyword) =>
        !string.IsNullOrEmpty(source) &&
        source!.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0;
    private void OnKeywordChanged(string raw)
    {
        string kw = (raw ?? string.Empty).Trim();
        if (string.Equals(kw, _keyword, StringComparison.Ordinal)) return;
        _keyword = kw;
        ScheduleRefresh();
    }
    private const int SearchDebounceMs = 180;
    private void ScheduleRefresh()
    {
        try
        {
            RemoveCallbacks(_debounceRefresh);
            PostDelayed(_debounceRefresh, SearchDebounceMs);
        }
        catch
        {
            Refresh();
        }
    }
    private void CancelScheduledRefresh()
    {
        try { RemoveCallbacks(_debounceRefresh); } catch { }
    }
    private void CommitKeyword()
    {
        CancelScheduledRefresh();
        string kw = (_searchBox.Text ?? string.Empty).Trim();
        if (kw.Length == 0) return;
        SettingsRememberSearch(kw);
        _keyword = kw;
        Refresh();
    }
    private void SettingsRememberSearch(string kw)
    {
        if (_settings == null) return;
        try
        {
            _settings.RememberSearch(kw);
            _settings.Save();
        }
        catch { }
    }
    private void ClearKeyword()
    {
        CancelScheduledRefresh();
        if (_searchBox.Text != null && _searchBox.Text!.Length > 0) _searchBox.Text = string.Empty;
        _keyword = string.Empty;
        Refresh();
    }
    public void DismissSearchFocus()
    {
        try
        {
            if (_searchBox?.HasFocus == true) _searchBox.ClearFocus();
        }
        catch { }
    }
    private void ApplyHistoryKeyword(string keyword)
    {
        CancelScheduledRefresh();
        _keyword = keyword;
        if (!string.Equals(_searchBox.Text, keyword, StringComparison.Ordinal))
            _searchBox.Text = keyword;
        Refresh();
    }
    private void RenderHistory()
    {
        if (_historyScroll == null || _historyBar == null) return;
        bool show = _keyword.Length == 0 && (_settings?.SearchHistory.Count ?? 0) > 0;
        _historyScroll.Visibility = show ? ViewStates.Visible : ViewStates.Gone;
        if (!show) return;
        _historyBar.RemoveAllViews();
        var mute = _palette?.TextMuted ?? RgbaColor.FromRgb(140, 140, 148);
        var pri = _palette?.TextPrimary ?? RgbaColor.FromRgb(236, 236, 240);
        var acc = _palette?.Accent ?? RgbaColor.FromRgb(224, 168, 74);
        var bgc = _palette?.WindowBg ?? RgbaColor.FromRgb(18, 18, 20);
        Color accentCol = Color.Argb(255, acc.R, acc.G, acc.B);
        Color textPri = Color.Argb(255, pri.R, pri.G, pri.B);
        Color textMut = Color.Argb(255, mute.R, mute.G, mute.B);
        Color panel = Color.Argb(255,
            Math.Min(255, bgc.R + 16), Math.Min(255, bgc.G + 16), Math.Min(255, bgc.B + 16));
        _historyLabel.Text = I18n.SearchHistoryLabel();
        _historyLabel.SetTextColor(Color.Argb(mute.A, mute.R, mute.G, mute.B));
        var labelParams = new LinearLayout.LayoutParams(
            global::Android.Views.ViewGroup.LayoutParams.WrapContent,
            global::Android.Views.ViewGroup.LayoutParams.WrapContent);
        labelParams.RightMargin = Dp(10);
        _historyBar.AddView(_historyLabel, labelParams);
        var history = _settings?.SearchHistory;
        if (history == null) return;
        int limit = Math.Min(history.Count, 8);
        for (int i = 0; i < limit; i++)
        {
            string kw = history[i];
            var chip = BuildChip(Context!, kw);
            chip.TextSize = 12f;
            string captured = kw;
            chip.Click += (_, _) => ApplyHistoryKeyword(captured);
            var lp = new LinearLayout.LayoutParams(
                global::Android.Views.ViewGroup.LayoutParams.WrapContent, Dp(30));
            lp.RightMargin = Dp(6);
            _historyBar.AddView(chip, lp);
            StyleChip(chip, false, accentCol, panel, textPri, textMut);
        }
        var clear = BuildChip(Context!, I18n.SearchClearHistory());
        clear.TextSize = 12f;
        clear.Click += (_, _) =>
        {
            _settings?.SearchHistory.Clear();
            try { _settings?.Save(); } catch { }
            Refresh();
        };
        _historyBar.AddView(clear, new LinearLayout.LayoutParams(
            global::Android.Views.ViewGroup.LayoutParams.WrapContent, Dp(30)));
        StyleChip(clear, false, accentCol, panel, textPri, textMut);
        SkeuoPlayer.Android.AppFont.ApplyTree(_historyScroll);
    }
    private TextView BuildChip(Context context, string text)
    {
        var tv = new TextView(context)
        {
            TextSize = 13f,
            Gravity = GravityFlags.Center,
            Text = text
        };
        tv.SetMaxLines(1);
        tv.Clickable = true;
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
        chip.SetPadding(Dp(9), 0, Dp(9), 0);
    }
    private int Dp(float dp) =>
        (int)TypedValue.ApplyDimension(ComplexUnitType.Dip, dp, Resources!.DisplayMetrics);
    private static string FormatClock(long ms)
    {
        if (ms < 0) ms = 0;
        long totalSec = ms / 1000;
        return $"{totalSec / 60:00}:{totalSec % 60:00}";
    }
    private sealed class RowHolder : Java.Lang.Object
    {
        public TextView Title = null!;
        public TextView Sub = null!;
        public TextView Badge = null!;
        public TextView Duration = null!;
        public IconButton Star = null!;
        public IconButton Playlist = null!;
        public TextView AccentBar = null!;
        public EventHandler? StarClickHandler;
        public EventHandler? PlaylistClickHandler;
        public EventHandler<View.LongClickEventArgs>? LongClickHandler;
        public View RowView = null!;
        public string Path = string.Empty;
        public int Position;
    }
    private sealed class TrackAdapter : BaseAdapter
    {
        private readonly LibraryPage _owner;
        private readonly List<Row> _rows;
        public TrackAdapter(LibraryPage owner, List<Row> rows)
        {
            _owner = owner;
            _rows = rows;
        }
        public override int Count => _rows.Count;
        public override Java.Lang.Object? GetItem(int position) =>
            Java.Lang.Integer.ValueOf(position);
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
                row.AddView(holder.AccentBar, new LinearLayout.LayoutParams(
                    _owner.Dp(3), _owner.Dp(38)));
                var textCol = new LinearLayout(ctx) { Orientation = global::Android.Widget.Orientation.Vertical };
                var textParams = new LinearLayout.LayoutParams(0, global::Android.Views.ViewGroup.LayoutParams.WrapContent, 1f);
                textParams.LeftMargin = _owner.Dp(10);
                row.AddView(textCol, textParams);
                holder.Title = new TextView(ctx) { TextSize = 15f };
                holder.Title.SetMaxLines(1);
                holder.Title.Ellipsize = global::Android.Text.TextUtils.TruncateAt.End;
                textCol.AddView(holder.Title);
                holder.Sub = new TextView(ctx) { TextSize = 11f };
                holder.Sub.SetMaxLines(1);
                holder.Sub.Ellipsize = global::Android.Text.TextUtils.TruncateAt.End;
                var subParams = new LinearLayout.LayoutParams(
                    global::Android.Views.ViewGroup.LayoutParams.MatchParent, global::Android.Views.ViewGroup.LayoutParams.WrapContent);
                subParams.TopMargin = _owner.Dp(2);
                textCol.AddView(holder.Sub, subParams);
                holder.Badge = new TextView(ctx)
                {
                    TextSize = 9f,
                    Gravity = GravityFlags.Center,
                    Text = "Hi-RES"
                };
                var badgeParams = new LinearLayout.LayoutParams(
                    global::Android.Views.ViewGroup.LayoutParams.WrapContent, _owner.Dp(18));
                badgeParams.RightMargin = _owner.Dp(8);
                row.AddView(holder.Badge, badgeParams);
                holder.Duration = new TextView(ctx)
                {
                    TextSize = 11f,
                    Gravity = GravityFlags.CenterVertical | GravityFlags.Right
                };
                var durParams = new LinearLayout.LayoutParams(
                    global::Android.Views.ViewGroup.LayoutParams.WrapContent, global::Android.Views.ViewGroup.LayoutParams.WrapContent);
                durParams.RightMargin = _owner.Dp(4);
                row.AddView(holder.Duration, durParams);
                holder.Playlist = new IconButton(ctx);
                holder.Playlist.SetIcon(IconKind.Playlist);
                holder.Playlist.StrokePx = _owner.Dp(1.4f);
                row.AddView(holder.Playlist, new LinearLayout.LayoutParams(
                    _owner.Dp(32), _owner.Dp(32)));
                holder.Star = new IconButton(ctx);
                holder.Star.SetIcon(IconKind.Star);
                holder.Star.StrokePx = _owner.Dp(1.4f);
                row.AddView(holder.Star, new LinearLayout.LayoutParams(
                    _owner.Dp(34), _owner.Dp(34)));
                row.Tag = holder;
                holder.RowView = row;
                view = row;
            }
            BindRow(ctx, holder, position);
            holder.Position = position;
            holder.RowView.LongClick -= holder.LongClickHandler;
            holder.LongClickHandler = (_, e) =>
            {
                e.Handled = true;
                _owner.TrackLongPressed?.Invoke(holder.Path);
            };
            holder.RowView.LongClick += holder.LongClickHandler;
            holder.RowView.Click -= RowClick;
            holder.RowView.Click += RowClick;
            SkeuoPlayer.Android.AppFont.ApplyTree(view);
            return view;
        }
        private void RowClick(object? sender, EventArgs e)
        {
            if (sender is LinearLayout row && row.Tag is RowHolder holder)
                OnRowClick(holder.Position);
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
        private void OnRowClick(int position)
        {
            if (position < 0 || position >= _rows.Count) return;
            var queue = new List<TrackInfo>(_rows.Count);
            for (int i = 0; i < _rows.Count; i++) queue.Add(_rows[i].Track);
            _owner.TrackSelected?.Invoke(queue, position);
        }
        private void BindRow(Context ctx, RowHolder holder, int position)
        {
            if (position < 0 || position >= _rows.Count) return;
            var entry = _rows[position];
            var track = entry.Track;
            var pal = _owner._palette;
            var textPrimary = pal?.TextPrimary ?? RgbaColor.FromRgb(236, 236, 240);
            var textSecondary = pal?.TextSecondary ?? RgbaColor.FromRgb(186, 186, 194);
            var textMuted = pal?.TextMuted ?? RgbaColor.FromRgb(140, 140, 148);
            var accent = pal?.Accent ?? RgbaColor.FromRgb(224, 168, 74);
            bool isCurrent = !string.IsNullOrEmpty(_owner._currentPath)
                             && string.Equals(track.FilePath, _owner._currentPath, StringComparison.OrdinalIgnoreCase);
            bool isFav = _owner._settings?.Favorites.Contains(track.FilePath) == true;
            holder.Title.Text = track.DisplayTitle;
            holder.Title.SetTextColor(isCurrent
                ? Color.Argb(255, accent.R, accent.G, accent.B)
                : Color.Argb(textPrimary.A, textPrimary.R, textPrimary.G, textPrimary.B));
            string album = string.IsNullOrWhiteSpace(track.Album) ? string.Empty : " · " + track.Album;
            holder.Sub.Text = $"{track.DisplayArtist}{album} · {track.SpecLine}";
            holder.Sub.SetTextColor(track.IsHiRes
                ? Color.Argb(255, 214, 172, 66)
                : Color.Argb(textSecondary.A, textSecondary.R, textSecondary.G, textSecondary.B));
            if (track.IsHiRes)
            {
                holder.Badge.Visibility = ViewStates.Visible;
                var badgeBg = new GradientDrawable();
                badgeBg.SetCornerRadius(_owner.Dp(3));
                badgeBg.SetColor(Color.Argb(255, 214, 172, 66));
                holder.Badge.Background = badgeBg;
                holder.Badge.SetTextColor(Color.Argb(255, 52, 36, 10));
            }
            else
            {
                holder.Badge.Visibility = ViewStates.Gone;
            }
            holder.Duration.Text = track.DisplayDuration;
            holder.Duration.SetTextColor(Color.Argb(textMuted.A, textMuted.R, textMuted.G, textMuted.B));
            holder.AccentBar.SetBackgroundColor(isCurrent
                ? Color.Argb(255, accent.R, accent.G, accent.B)
                : Color.Transparent);
            holder.Star.SetIcon(isFav ? IconKind.FavoriteOn : IconKind.Star);
            holder.Star.SetTint(isFav
                ? Color.Argb(255, 224, 124, 48)
                : Color.Argb(textMuted.A, textMuted.R, textMuted.G, textMuted.B));
            holder.Playlist.SetTint(Color.Argb(textMuted.A, textMuted.R, textMuted.G, textMuted.B));
            holder.Star.Click -= holder.StarClickHandler;
            string path = track.FilePath;
            holder.StarClickHandler = (_, _) => _owner.FavoriteToggled?.Invoke(path);
            holder.Star.Click += holder.StarClickHandler;
            holder.Playlist.Click -= holder.PlaylistClickHandler;
            holder.Path = track.FilePath;
            holder.PlaylistClickHandler = (_, _) => _owner.AddToPlaylistRequested?.Invoke(path);
            holder.Playlist.Click += holder.PlaylistClickHandler;
        }
    }
    private sealed class MiniProgressBar : View
    {
        public long PositionMs;
        public long TotalMs;
        public Color BarColor = Color.Argb(255, 224, 168, 74);
        public Color TrackColor = Color.Argb(90, 160, 160, 168);
        private readonly Paint _paint;
        public MiniProgressBar(Context context) : base(context)
        {
            _paint = new Paint { AntiAlias = true };
            _paint.SetStyle(Paint.Style.Fill);
        }
        protected override void OnDraw(Canvas canvas)
        {
            base.OnDraw(canvas);
            float w = Width;
            float h = Height;
            if (w <= 0 || h <= 0) return;
            float r = h / 2f;
            _paint.Color = TrackColor;
            canvas.DrawRoundRect(new RectF(0, 0, w, h), r, r, _paint);
            float ratio = TotalMs > 0 ? Math.Max(0f, Math.Min(1f, PositionMs / (float)TotalMs)) : 0f;
            float barW = w * ratio;
            if (barW <= 0.5f) return;
            _paint.Color = BarColor;
            canvas.DrawRoundRect(new RectF(0, 0, barW, h), r, r, _paint);
        }
    }
}
