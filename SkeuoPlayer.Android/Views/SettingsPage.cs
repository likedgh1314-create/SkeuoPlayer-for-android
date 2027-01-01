using System;
using System.Collections.Generic;
using Android.App;
using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Text;
using Android.Views;
using Android.Widget;
using SkeuoPlayer.Core.Model;
using SkeuoPlayer.Core.Theme;
namespace SkeuoPlayer.Android.Views;
public sealed class SettingsPage : FrameLayout
{
    private static readonly int Mp = global::Android.Views.ViewGroup.LayoutParams.MatchParent;
    private static readonly int Wc = global::Android.Views.ViewGroup.LayoutParams.WrapContent;
    private enum TextRole { Primary, Secondary, Muted }
    private sealed class TextItem
    {
        public TextView View = null!;
        public TextRole Role;
    }
    private sealed class ChipRef
    {
        public TextView View = null!;
        public Func<bool> IsOn = () => false;
    }
    public event Action? BackRequested;
    public event Action? PickFolderRequested;
    public event Action? RescanRequested;
    public event Action? BatteryRequested;
    public event Action? SettingsChanged;
    public event Action<string>? RemoveFolderRequested;
    public event Action<long>? StartSleepRequested;
    public event Action? StopSleepRequested;
    public event Action? AboutRequested;
    public event Action? SoundEffectsRequested;
    public event Action? PickFontRequested;
    public event Action? ResetFontRequested;
    private readonly LinearLayout _content;
    private readonly ScrollView _scroll;
    private readonly TextView _titleView;
    private readonly TextView _folderView;
    private readonly TextView _countView;
    private readonly GlassToggle _glassToggle;
    private readonly GlassToggle _statusBarToggle;
    private readonly GlassToggle _accentToggle;
    private readonly GlassToggle _widgetAnimationToggle;
    private readonly GlassToggle _folderOnlyToggle;
    private readonly GlassToggle _incognitoToggle;
    private readonly GlassToggle _gestureToggle;
    private readonly GlassToggle _stayToggle;
    private readonly GlassToggle _deleteGuardToggle;
    private readonly GlassToggle _sortMemoryToggle;
    private readonly TextView _recentLimitView;
    private readonly TextView _guessLimitView;
    private readonly TextView _fontStatus;
    private readonly LinearLayout _folderListContainer;
    private readonly TextView _sleepStatus;
    private readonly List<TextView> _sleepChips = new List<TextView>();
    private long _sleepCustomMinutes = 30;
    private long _sleepPresetMinutes;
    private Action? _sleepStateHandler;
    private string _lastSleepChipSig = string.Empty;
    private bool _scanning;
    private readonly List<ChipRef> _folderChips = new List<ChipRef>();
    private readonly List<(TextView View, TextRole Role)> _folderTexts = new List<(TextView, TextRole)>();
    private readonly List<LinearLayout> _cards = new List<LinearLayout>();
    private readonly List<View> _dividers = new List<View>();
    private readonly List<TextItem> _texts = new List<TextItem>();
    private readonly List<ChipRef> _chips = new List<ChipRef>();
    private readonly List<TextView> _themeChips = new List<TextView>();
    private readonly List<Action> _chipLabelUpdaters = new List<Action>();
    private readonly List<(TextView View, Func<string> Text)> _labels = new List<(TextView, Func<string>)>();
    private readonly List<(TextView View, Func<PlayerGestureAction> Get)> _gestureActionViews = new List<(TextView, Func<PlayerGestureAction>)>();
    private AppSettings? _settings;
    private ThemePalette? _palette;
    private bool _glassOn;
    private Bitmap? _glassBackdropBitmap;
    private ImageView? _glassBackdropImage;
    private bool _syncing;
    private string? _folderText;
    private int _trackCount;
    public SettingsPage(Context context) : base(context)
    {
        Clickable = true;
        _content = new LinearLayout(context) { Orientation = global::Android.Widget.Orientation.Vertical };
        AddView(_content, new FrameLayout.LayoutParams(Mp, Mp));
        _glassBackdropImage = new ImageView(context) { Clickable = false };
        _glassBackdropImage.SetScaleType(ImageView.ScaleType.CenterCrop);
        AddView(_glassBackdropImage, 0, new FrameLayout.LayoutParams(Mp, Mp));
        var header = new LinearLayout(context) { Orientation = global::Android.Widget.Orientation.Horizontal };
        header.SetGravity(GravityFlags.CenterVertical);
        header.SetPadding(Dp(10), Dp(12), Dp(16), Dp(8));
        var back = new IconButton(context);
        back.SetIcon(IconKind.Back);
        back.StrokePx = Dp(1.6f);
        back.Click += (_, _) => BackRequested?.Invoke();
        header.AddView(back, new LinearLayout.LayoutParams(Dp(40), Dp(40)));
        _titleView = NewText(I18n.SettingsTitle(), 21f, TextRole.Primary);
        _titleView.Typeface = Typeface.DefaultBold;
        Track(_titleView, I18n.SettingsTitle);
        var titleLp = new LinearLayout.LayoutParams(0, Wc, 1f);
        titleLp.LeftMargin = Dp(10);
        header.AddView(_titleView, titleLp);
        _content.AddView(header);
        _scroll = new ScrollView(context) { VerticalScrollBarEnabled = false };
        _content.AddView(_scroll, new LinearLayout.LayoutParams(Mp, 0, 1f));
        var body = new LinearLayout(context) { Orientation = global::Android.Widget.Orientation.Vertical };
        body.SetPadding(Dp(16), 0, Dp(16), Dp(28));
        _scroll.AddView(body, new FrameLayout.LayoutParams(Mp, Wc));
        Track(AddSectionLabel(body, I18n.SectionLibrary()), I18n.SectionLibrary);
        var libCard = AddCard(body);
        var folderRow = AddRow(libCard);
        var folderCol = Column(folderRow);
        Track(NewTextIn(folderCol, I18n.MusicFolder(), 15f, TextRole.Primary), I18n.MusicFolder);
        _folderView = NewTextIn(folderCol, I18n.FolderUnset(), 11.5f, TextRole.Muted, topGap: 3);
        _folderView.SetMaxLines(2);
        _folderView.Ellipsize = global::Android.Text.TextUtils.TruncateAt.Middle;
        AddDivider(libCard);
        _folderOnlyToggle = new GlassToggle(context);
        var onlyLabels = AddSwitchRow(libCard, I18n.FolderOnlyRow(), I18n.FolderOnlySub(), _folderOnlyToggle);
        _labels.Add((onlyLabels.Title, I18n.FolderOnlyRow));
        _labels.Add((onlyLabels.Sub, I18n.FolderOnlySub));
        _folderOnlyToggle.CheckedChanged += on =>
        {
            if (_syncing || _settings == null) return;
            if (on && _settings.MountedFolders.Count == 0)
            {
                _folderOnlyToggle.SetCheckedSilently(false);
                Toast.MakeText(Context!, I18n.FolderOnlyNeedFolder(), ToastLength.Short)?.Show();
                return;
            }
            _settings.FolderModeOnly = on;
            Persist();
            SettingsChanged?.Invoke();
            RescanRequested?.Invoke();
        };
        AddDivider(libCard);
        var addRow = AddRow(libCard);
        var addCol = Column(addRow);
        Track(NewTextIn(addCol, I18n.AddFolder(), 15f, TextRole.Primary), I18n.AddFolder);
        var addBtn = NewChipButton(I18n.AddFolder());
        _labels.Add((addBtn, I18n.AddFolder));
        addBtn.Click += (_, _) => PickFolderRequested?.Invoke();
        var addLp = new LinearLayout.LayoutParams(Dp(88), Dp(32));
        addLp.LeftMargin = Dp(12);
        addRow.AddView(addBtn, addLp);
        _folderListContainer = new LinearLayout(context) { Orientation = global::Android.Widget.Orientation.Vertical };
        var listLp = new LinearLayout.LayoutParams(Mp, Wc);
        listLp.TopMargin = Dp(4);
        libCard.AddView(_folderListContainer, listLp);
        AddDivider(libCard);
        var scanRow = AddRow(libCard);
        var scanCol = Column(scanRow);
        Track(NewTextIn(scanCol, I18n.RescanLibrary(), 15f, TextRole.Primary), I18n.RescanLibrary);
        _countView = NewTextIn(scanCol, I18n.LoadedCount(0), 11.5f, TextRole.Muted, topGap: 3);
        var scanBtn = NewChipButton(I18n.RescanShort());
        _labels.Add((scanBtn, I18n.RescanShort));
        scanBtn.Click += (_, _) => RescanRequested?.Invoke();
        var scanLp = new LinearLayout.LayoutParams(Dp(64), Dp(32));
        scanLp.LeftMargin = Dp(12);
        scanRow.AddView(scanBtn, scanLp);
        AddDivider(libCard);
        _sortMemoryToggle = new GlassToggle(context);
        var sortMemoryLabels = AddSwitchRow(libCard, I18n.RememberSortRow(), I18n.RememberSortSub(), _sortMemoryToggle);
        _labels.Add((sortMemoryLabels.Title, I18n.RememberSortRow));
        _labels.Add((sortMemoryLabels.Sub, I18n.RememberSortSub));
        _sortMemoryToggle.CheckedChanged += on =>
        {
            if (_syncing || _settings == null) return;
            _settings.RememberSortOrder = on;
            if (!on) _settings.LibrarySortDescending = false;
            Persist();
            SettingsChanged?.Invoke();
        };
        AddDivider(libCard);
        _deleteGuardToggle = new GlassToggle(context);
        var deleteLabels = AddSwitchRow(libCard, I18n.DeleteGuardRow(), I18n.DeleteGuardSub(), _deleteGuardToggle);
        _labels.Add((deleteLabels.Title, I18n.DeleteGuardRow));
        _labels.Add((deleteLabels.Sub, I18n.DeleteGuardSub));
        _deleteGuardToggle.CheckedChanged += on =>
        {
            if (_syncing || _settings == null) return;
            _settings.DeleteNeedsCode = on;
            Persist();
            SettingsChanged?.Invoke();
        };
        Track(AddSectionLabel(body, I18n.SectionAppearance()), I18n.SectionAppearance);
        var lookCard = AddCard(body);
        _glassToggle = new GlassToggle(context);
        var glassLabels = AddSwitchRow(lookCard, I18n.GlassToggle(), I18n.GlassSub(), _glassToggle);
        _labels.Add((glassLabels.Title, I18n.GlassToggle));
        _labels.Add((glassLabels.Sub, I18n.GlassSub));
        _glassToggle.CheckedChanged += on =>
        {
            if (_syncing || _settings == null) return;
            _settings.GlassEnabled = on;
            Persist();
            SettingsChanged?.Invoke();
        };
        AddDivider(lookCard);
        _statusBarToggle = new GlassToggle(context);
        var statusBarLabels = AddSwitchRow(lookCard, I18n.HideStatusBarRow(), I18n.HideStatusBarSub(), _statusBarToggle);
        _labels.Add((statusBarLabels.Title, I18n.HideStatusBarRow));
        _labels.Add((statusBarLabels.Sub, I18n.HideStatusBarSub));
        _statusBarToggle.CheckedChanged += on =>
        {
            if (_syncing || _settings == null) return;
            _settings.HideStatusBar = on;
            Persist();
            SettingsChanged?.Invoke();
        };
        AddDivider(lookCard);
        _accentToggle = new GlassToggle(context);
        var accentLabels = AddSwitchRow(lookCard, I18n.AutoAccent(), I18n.AutoAccentSub(), _accentToggle);
        _labels.Add((accentLabels.Title, I18n.AutoAccent));
        _labels.Add((accentLabels.Sub, I18n.AutoAccentSub));
        _accentToggle.CheckedChanged += on =>
        {
            if (_syncing || _settings == null) return;
            _settings.AutoCoverAccent = on;
            Persist();
            SettingsChanged?.Invoke();
        };
        AddDivider(lookCard);
        _widgetAnimationToggle = new GlassToggle(context);
        var widgetAnimLabels = AddSwitchRow(lookCard, I18n.WidgetAnimationRow(), I18n.WidgetAnimationSub(), _widgetAnimationToggle);
        _labels.Add((widgetAnimLabels.Title, I18n.WidgetAnimationRow));
        _labels.Add((widgetAnimLabels.Sub, I18n.WidgetAnimationSub));
        _widgetAnimationToggle.CheckedChanged += on =>
        {
            if (_syncing || _settings == null) return;
            _settings.WidgetAnimationEnabled = on;
            Persist();
            Widgets.StageWidgets.RequestUpdate(150);
            SettingsChanged?.Invoke();
        };
        AddDivider(lookCard);
        AddChipRow(lookCard, I18n.ThemeRow, () => new[] { I18n.ThemeSystem(), I18n.ThemeLight(), I18n.ThemeDark() },
            i =>
            {
                if (_settings == null) return i == 0;
                if (i == 0) return _settings.FollowSystemTheme;
                return !_settings.FollowSystemTheme && _settings.IsDark == (i == 2);
            },
            i =>
            {
                if (_settings == null) return;
                if (i == 0) _settings.FollowSystemTheme = true;
                else
                {
                    _settings.FollowSystemTheme = false;
                    _settings.IsDark = i == 2;
                }
                Persist();
                RefreshChips();
                SettingsChanged?.Invoke();
            }, _themeChips);
        AddDivider(lookCard);
        var fontRow = AddRow(lookCard);
        var fontCol = Column(fontRow);
        Track(NewTextIn(fontCol, I18n.FontRow(), 15f, TextRole.Primary), I18n.FontRow);
        _fontStatus = NewTextIn(fontCol, CurrentFontLabel(), 11.5f, TextRole.Muted, topGap: 3);
        Track(_fontStatus, CurrentFontLabel);
        var fontBtns = new LinearLayout(Context!) { Orientation = global::Android.Widget.Orientation.Horizontal };
        var fontBtnsLp = new LinearLayout.LayoutParams(Mp, Wc);
        fontBtnsLp.TopMargin = Dp(8);
        fontCol.AddView(fontBtns, fontBtnsLp);
        var pickFontBtn = NewChipButton(I18n.FontPick());
        _labels.Add((pickFontBtn, I18n.FontPick));
        pickFontBtn.Click += (_, _) => PickFontRequested?.Invoke();
        var pickFontLp = new LinearLayout.LayoutParams(0, Dp(32), 1f);
        pickFontLp.RightMargin = Dp(8);
        fontBtns.AddView(pickFontBtn, pickFontLp);
        var resetFontBtn = NewChipButton(I18n.FontReset());
        _labels.Add((resetFontBtn, I18n.FontReset));
        resetFontBtn.Click += (_, _) => ResetFontRequested?.Invoke();
        fontBtns.AddView(resetFontBtn, new LinearLayout.LayoutParams(0, Dp(32), 1f));
        Track(AddSectionLabel(body, I18n.SectionPlayback()), I18n.SectionPlayback);
        var playCard = AddCard(body);
        var sleepRow = AddRow(playCard);
        var sleepCol = Column(sleepRow);
        Track(NewTextIn(sleepCol, I18n.SleepRow(), 15f, TextRole.Primary), I18n.SleepRow);
        _sleepStatus = NewTextIn(sleepCol, I18n.SleepOffState(), 11.5f, TextRole.Muted, topGap: 3);
        _labels.Add((_sleepStatus, I18n.SleepOffState));
        var sleepChipsRow = new LinearLayout(Context!) { Orientation = global::Android.Widget.Orientation.Horizontal };
        var sleepChipsLp = new LinearLayout.LayoutParams(Mp, Wc);
        sleepChipsLp.TopMargin = Dp(8);
        sleepCol.AddView(sleepChipsRow, sleepChipsLp);
        BuildSleepChips(sleepChipsRow);
        AddDivider(playCard);
        var battRow = AddRow(playCard);
        var battCol = Column(battRow);
        Track(NewTextIn(battCol, I18n.BatteryRow(), 15f, TextRole.Primary), I18n.BatteryRow);
        Track(NewTextIn(battCol, I18n.BatterySub(), 11.5f, TextRole.Muted, topGap: 3), I18n.BatterySub);
        var battBtn = NewChipButton(I18n.BatteryOpen());
        _labels.Add((battBtn, I18n.BatteryOpen));
        battBtn.Click += (_, _) => BatteryRequested?.Invoke();
        var battLp = new LinearLayout.LayoutParams(Dp(64), Dp(32));
        battLp.LeftMargin = Dp(12);
        battRow.AddView(battBtn, battLp);
        AddDivider(playCard);
        var fxRow = AddRow(playCard);
        var fxCol = Column(fxRow);
        Track(NewTextIn(fxCol, I18n.SoundEffectsOption(), 15f, TextRole.Primary), I18n.SoundEffectsOption);
        Track(NewTextIn(fxCol, I18n.SoundEffectsSub(), 11.5f, TextRole.Muted, topGap: 3), I18n.SoundEffectsSub);
        var fxBtn = NewChipButton(I18n.BatteryOpen());
        _labels.Add((fxBtn, I18n.BatteryOpen));
        fxBtn.Click += (_, _) => SoundEffectsRequested?.Invoke();
        var fxLp = new LinearLayout.LayoutParams(Dp(64), Dp(32));
        fxLp.LeftMargin = Dp(12);
        fxRow.AddView(fxBtn, fxLp);
        AddDivider(playCard);
        _stayToggle = new GlassToggle(context);
        var stayLabels = AddSwitchRow(playCard, I18n.StayInListRow(), I18n.StayInListSub(), _stayToggle);
        _labels.Add((stayLabels.Title, I18n.StayInListRow));
        _labels.Add((stayLabels.Sub, I18n.StayInListSub));
        _stayToggle.CheckedChanged += on =>
        {
            if (_syncing || _settings == null) return;
            _settings.StayInList = on;
            Persist();
            SettingsChanged?.Invoke();
        };
        AddDivider(playCard);
        _gestureToggle = new GlassToggle(context);
        var gestureLabels = AddSwitchRow(playCard, I18n.GestureSwitchRow(), I18n.GestureSwitchSub(), _gestureToggle);
        _labels.Add((gestureLabels.Title, I18n.GestureSwitchRow));
        _labels.Add((gestureLabels.Sub, I18n.GestureSwitchSub));
        _gestureToggle.CheckedChanged += on =>
        {
            if (_syncing || _settings == null) return;
            _settings.GestureSwitchEnabled = on;
            Persist();
            SettingsChanged?.Invoke();
        };
        AddDivider(playCard);
        AddGestureBindingRow(playCard, I18n.GestureUp,
            () => _settings?.SwipeUpAction ?? PlayerGestureAction.None,
            a => { if (_settings != null) _settings.SwipeUpAction = a; });
        AddDivider(playCard);
        AddGestureBindingRow(playCard, I18n.GestureDown,
            () => _settings?.SwipeDownAction ?? PlayerGestureAction.None,
            a => { if (_settings != null) _settings.SwipeDownAction = a; });
        AddDivider(playCard);
        AddGestureBindingRow(playCard, I18n.GestureLeft,
            () => _settings?.SwipeLeftAction ?? PlayerGestureAction.None,
            a => { if (_settings != null) _settings.SwipeLeftAction = a; });
        AddDivider(playCard);
        AddGestureBindingRow(playCard, I18n.GestureRight,
            () => _settings?.SwipeRightAction ?? PlayerGestureAction.None,
            a => { if (_settings != null) _settings.SwipeRightAction = a; });
        Track(AddSectionLabel(body, I18n.SectionListening()), I18n.SectionListening);
        var listenCard = AddCard(body);
        _incognitoToggle = new GlassToggle(context);
        var incLabels = AddSwitchRow(listenCard, I18n.IncognitoRow(), I18n.IncognitoSub(), _incognitoToggle);
        _labels.Add((incLabels.Title, I18n.IncognitoRow));
        _labels.Add((incLabels.Sub, I18n.IncognitoSub));
        _incognitoToggle.CheckedChanged += on =>
        {
            if (_syncing || _settings == null) return;
            _settings.Incognito = on;
            Persist();
            if (on) Toast.MakeText(Context!, I18n.IncognitoOnToast(), ToastLength.Short)?.Show();
            SettingsChanged?.Invoke();
        };
        AddDivider(listenCard);
        var recentRow = AddRow(listenCard);
        var recentCol = Column(recentRow);
        Track(NewTextIn(recentCol, I18n.RecentLimitRow(), 15f, TextRole.Primary), I18n.RecentLimitRow);
        _recentLimitView = NewTextIn(recentCol, I18n.LimitValue(_settings?.RecentLimit ?? 100), 11.5f, TextRole.Muted, topGap: 3);
        Track(_recentLimitView, () => I18n.LimitValue(_settings?.RecentLimit ?? 100));
        var recentBtn = NewChipButton(I18n.LimitSetButton());
        _labels.Add((recentBtn, I18n.LimitSetButton));
        recentBtn.Click += (_, _) => AskLimit(true);
        var recentLp = new LinearLayout.LayoutParams(Dp(64), Dp(32));
        recentLp.LeftMargin = Dp(12);
        recentRow.AddView(recentBtn, recentLp);
        AddDivider(listenCard);
        var guessRow = AddRow(listenCard);
        var guessCol = Column(guessRow);
        Track(NewTextIn(guessCol, I18n.GuessLimitRow(), 15f, TextRole.Primary), I18n.GuessLimitRow);
        _guessLimitView = NewTextIn(guessCol, I18n.LimitValue(_settings?.GuessLimit ?? 10), 11.5f, TextRole.Muted, topGap: 3);
        Track(_guessLimitView, () => I18n.LimitValue(_settings?.GuessLimit ?? 10));
        var guessBtn = NewChipButton(I18n.LimitSetButton());
        _labels.Add((guessBtn, I18n.LimitSetButton));
        guessBtn.Click += (_, _) => AskLimit(false);
        var guessLp = new LinearLayout.LayoutParams(Dp(64), Dp(32));
        guessLp.LeftMargin = Dp(12);
        guessRow.AddView(guessBtn, guessLp);
        Track(AddSectionLabel(body, I18n.SectionAbout()), I18n.SectionAbout);
        var aboutCard = AddCard(body);
        var aboutRow = AddRow(aboutCard);
        aboutRow.Clickable = true;
        aboutRow.Click += (_, _) => AboutRequested?.Invoke();
        var aboutCol = Column(aboutRow);
        Track(NewTextIn(aboutCol, I18n.AboutEntry(), 15f, TextRole.Primary), I18n.AboutEntry);
        Track(NewTextIn(aboutCol, I18n.AboutEntrySub(), 11.5f, TextRole.Muted, topGap: 3), I18n.AboutEntrySub);
        var aboutMore = NewText("›", 20f, TextRole.Muted);
        var moreLp = new LinearLayout.LayoutParams(Wc, Wc);
        moreLp.LeftMargin = Dp(8);
        aboutRow.AddView(aboutMore, moreLp);
        ApplyPalette(null);
    }
    public bool GlassEnabled
    {
        get => _glassOn;
        set
        {
            if (_glassOn == value) return;
            _glassOn = value;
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
    public void Bind(AppSettings settings, ThemePalette? palette)
    {
        _settings = settings;
        ApplyPalette(palette);
        if (_sleepStateHandler == null)
        {
            _sleepStateHandler = () =>
            {
                try
                {
                    if (Visibility != ViewStates.Visible) return;
                    Post(() => RefreshSleepState());
                }
                catch { }
            };
            PlaybackHost.SleepStateChanged += _sleepStateHandler;
        }
        _syncing = true;
        try
        {
            _glassToggle.SetCheckedSilently(settings.GlassEnabled);
            _statusBarToggle.SetCheckedSilently(settings.HideStatusBar);
            _accentToggle.SetCheckedSilently(settings.AutoCoverAccent);
            _widgetAnimationToggle.SetCheckedSilently(settings.WidgetAnimationEnabled);
            _folderOnlyToggle.SetCheckedSilently(settings.FolderModeOnly);
            _incognitoToggle.SetCheckedSilently(settings.Incognito);
            _gestureToggle.SetCheckedSilently(settings.GestureSwitchEnabled);
            _stayToggle.SetCheckedSilently(settings.StayInList);
            _deleteGuardToggle.SetCheckedSilently(settings.DeleteNeedsCode);
            _sortMemoryToggle.SetCheckedSilently(settings.RememberSortOrder);
        }
        finally
        {
            _syncing = false;
        }
        RefreshFolderList();
        RefreshSleepState();
        RefreshLimitTexts();
        RefreshFontStatus();
        RefreshGestureBindings();
        RefreshChips();
    }
    private void Track(TextView view, Func<string> text) => _labels.Add((view, text));
    public void Relocalize()
    {
        foreach (var (view, text) in _labels) view.Text = text();
        foreach (var updater in _chipLabelUpdaters) updater();
        RefreshFolderList();
        RefreshSleepState();
        RefreshLimitTexts();
        RefreshFontStatus();
        RefreshGestureBindings();
        RefreshLibraryInfo(_folderText, _trackCount);
    }
    public void SyncPlayMode(PlayMode mode)
    {
        if (_settings != null) _settings.Mode = mode;
    }
    public void RefreshLibraryInfo(string? folderText, int trackCount)
    {
        _folderText = folderText;
        _trackCount = trackCount;
        _folderView.Text = string.IsNullOrWhiteSpace(folderText)
            ? I18n.FolderUnset()
            : (folderText ?? string.Empty);
        _countView.Text = _scanning ? I18n.ScanningState() : I18n.LoadedCount(trackCount);
    }
    public void SetScanning(bool scanning)
    {
        _scanning = scanning;
        if (_countView == null) return;
        _countView.Text = scanning ? I18n.ScanningState() : I18n.LoadedCount(_trackCount);
    }
    public void ApplyPalette(ThemePalette? palette)
    {
        _palette = palette;
        var bg = palette?.WindowBg ?? RgbaColor.FromRgb(14, 14, 16);
        bool dark = palette?.IsDark ?? true;
        var textPrimary = palette?.TextPrimary ?? RgbaColor.FromRgb(240, 240, 244);
        var textSecondary = palette?.TextSecondary ?? RgbaColor.FromRgb(178, 180, 188);
        var textMuted = palette?.TextMuted ?? RgbaColor.FromRgb(136, 140, 148);
        var accent = palette?.Accent ?? RgbaColor.FromRgb(224, 168, 74);
        if (_glassOn && _glassBackdropBitmap != null)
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
            SetBackgroundColor(Color.Argb(_glassOn ? (dark ? 168 : 204) : 255, bg.R, bg.G, bg.B));
        }
        var colPrimary = Color.Argb(textPrimary.A, textPrimary.R, textPrimary.G, textPrimary.B);
        var colSecondary = Color.Argb(textSecondary.A, textSecondary.R, textSecondary.G, textSecondary.B);
        var colMuted = Color.Argb(textMuted.A, textMuted.R, textMuted.G, textMuted.B);
        var colAccent = Color.Argb(accent.A, accent.R, accent.G, accent.B);
        foreach (var item in _texts)
        {
            item.View.SetTextColor(item.Role == TextRole.Primary ? colPrimary
                                  : item.Role == TextRole.Secondary ? colSecondary
                                  : colMuted);
        }
        ApplyFolderTextColors();
        foreach (var card in _cards)
            card.Background = BuildCard(dark);
        Color dividerColor = dark ? Color.Argb(30, 255, 255, 255) : Color.Argb(24, 0, 0, 0);
        foreach (var dv in _dividers)
            dv.SetBackgroundColor(dividerColor);
        Color offColor = Color.Argb(dark ? 92 : 60, colMuted.R, colMuted.G, colMuted.B);
        Color rimColor = dark ? Color.Argb(66, 255, 255, 255) : Color.Argb(42, 0, 0, 0);
        GlassToggle[] allToggles =
        {
            _glassToggle, _statusBarToggle, _accentToggle, _widgetAnimationToggle,
            _folderOnlyToggle, _incognitoToggle, _gestureToggle, _stayToggle,
            _deleteGuardToggle, _sortMemoryToggle
        };
        foreach (var toggle in allToggles)
        {
            toggle.OnColor = colAccent;
            toggle.OffColor = offColor;
            toggle.RimColor = rimColor;
            toggle.Invalidate();
        }
        RefreshChips();
    }
    private TextView NewText(string text, float sizeSp, TextRole role)
    {
        var tv = new TextView(Context!) { Text = text, TextSize = sizeSp };
        tv.SetMaxLines(1);
        _texts.Add(new TextItem { View = tv, Role = role });
        return tv;
    }
    private TextView NewTextIn(LinearLayout column, string text, float sizeSp, TextRole role, int topGap = 0)
    {
        var tv = new TextView(Context!) { Text = text, TextSize = sizeSp };
        _texts.Add(new TextItem { View = tv, Role = role });
        var lp = new LinearLayout.LayoutParams(Wc, Wc);
        lp.TopMargin = Dp(topGap);
        column.AddView(tv, lp);
        return tv;
    }
    private TextView AddSectionLabel(LinearLayout body, string text)
    {
        var tv = new TextView(Context!) { Text = text, TextSize = 11.5f };
        tv.SetMaxLines(1);
        _texts.Add(new TextItem { View = tv, Role = TextRole.Muted });
        var lp = new LinearLayout.LayoutParams(Wc, Wc);
        lp.LeftMargin = Dp(4);
        lp.TopMargin = Dp(18);
        lp.BottomMargin = Dp(8);
        body.AddView(tv, lp);
        return tv;
    }
    private LinearLayout AddCard(LinearLayout body)
    {
        var card = new LinearLayout(Context!) { Orientation = global::Android.Widget.Orientation.Vertical };
        card.SetPadding(Dp(10), Dp(4), Dp(10), Dp(4));
        var lp = new LinearLayout.LayoutParams(Mp, Wc);
        lp.BottomMargin = Dp(2);
        body.AddView(card, lp);
        _cards.Add(card);
        return card;
    }
    private LinearLayout AddRow(LinearLayout card)
    {
        var row = new LinearLayout(Context!) { Orientation = global::Android.Widget.Orientation.Horizontal };
        row.SetGravity(GravityFlags.CenterVertical);
        row.SetPadding(Dp(6), Dp(12), Dp(6), Dp(12));
        card.AddView(row, new LinearLayout.LayoutParams(Mp, Wc));
        return row;
    }
    private LinearLayout Column(LinearLayout row)
    {
        var col = new LinearLayout(Context!) { Orientation = global::Android.Widget.Orientation.Vertical };
        row.AddView(col, new LinearLayout.LayoutParams(0, Wc, 1f));
        return col;
    }
    private void AddDivider(LinearLayout card)
    {
        var line = new View(Context!);
        var lp = new LinearLayout.LayoutParams(Mp, Math.Max(1, Dp(1)));
        lp.LeftMargin = Dp(6);
        card.AddView(line, lp);
        _dividers.Add(line);
    }
    private (TextView Title, TextView Sub) AddSwitchRow(LinearLayout card, string title, string sub, GlassToggle toggle)
    {
        var row = AddRow(card);
        var col = Column(row);
        var titleTv = NewTextIn(col, title, 15f, TextRole.Primary);
        var subTv = NewTextIn(col, sub, 11.5f, TextRole.Muted, topGap: 3);
        var lp = new LinearLayout.LayoutParams(Dp(46), Dp(27));
        lp.LeftMargin = Dp(12);
        row.AddView(toggle, lp);
        toggle.Click += (_, _) => toggle.Toggle();
        return (titleTv, subTv);
    }
    private void AddChipRow(LinearLayout card, Func<string> title, Func<string[]> labelProvider,
                            Func<int, bool> isOn, Action<int> onPick, List<TextView> sink)
    {
        var row = AddRow(card);
        var col = Column(row);
        Track(NewTextIn(col, title(), 15f, TextRole.Primary), title);
        var chipsRow = new LinearLayout(Context!) { Orientation = global::Android.Widget.Orientation.Horizontal };
        var chipsLp = new LinearLayout.LayoutParams(Mp, Wc);
        chipsLp.TopMargin = Dp(8);
        col.AddView(chipsRow, chipsLp);
        var labels = labelProvider();
        var built = new List<TextView>();
        for (int i = 0; i < labels.Length; i++)
        {
            int index = i;
            var chip = new TextView(Context!)
            {
                Text = labels[i],
                TextSize = 12f,
                Gravity = GravityFlags.Center
            };
            chip.SetMaxLines(1);
            chip.Clickable = true;
            PressTricks.Attach(chip);
            chip.Click += (_, _) => onPick(index);
            var lp = new LinearLayout.LayoutParams(0, Dp(32), 1f);
            if (i < labels.Length - 1) lp.RightMargin = Dp(8);
            chipsRow.AddView(chip, lp);
            sink.Add(chip);
            built.Add(chip);
            _chips.Add(new ChipRef { View = chip, IsOn = () => isOn(index) });
        }
        _chipLabelUpdaters.Add(() =>
        {
            var fresh = labelProvider();
            for (int i = 0; i < built.Count; i++)
                built[i].Text = fresh[i];
        });
    }
    private TextView NewChipButton(string text)
    {
        var tv = new TextView(Context!)
        {
            Text = text,
            TextSize = 12.5f,
            Gravity = GravityFlags.Center
        };
        tv.SetMaxLines(1);
        tv.Clickable = true;
        PressTricks.Attach(tv);
        _chips.Add(new ChipRef { View = tv, IsOn = () => true });
        return tv;
    }
    private Drawable BuildCard(bool dark)
    {
        var gd = new GradientDrawable();
        gd.SetCornerRadius(Dp(18));
        gd.SetColor(dark ? Color.Argb(34, 255, 255, 255) : Color.Argb(158, 255, 255, 255));
        gd.SetStroke(Math.Max(1, Dp(1)), dark ? Color.Argb(38, 255, 255, 255) : Color.Argb(28, 0, 0, 0));
        return gd;
    }
    private void RefreshChips()
    {
        var pal = _palette;
        bool dark = pal?.IsDark ?? true;
        var textMut = pal?.TextMuted ?? RgbaColor.FromRgb(136, 140, 148);
        var accent = pal?.Accent ?? RgbaColor.FromRgb(224, 168, 74);
        var onBg = Color.Argb(255, accent.R, accent.G, accent.B);
        var offBg = dark ? Color.Argb(46, 255, 255, 255) : Color.Argb(70, 0, 0, 0);
        var onFg = dark ? Color.Argb(255, 26, 20, 12) : Color.Argb(255, 24, 20, 12);
        foreach (var chip in _chips)
        {
            bool on = chip.IsOn();
            var gd = new GradientDrawable();
            gd.SetCornerRadius(Dp(16));
            gd.SetColor(on ? onBg : offBg);
            if (!on)
                gd.SetStroke(Math.Max(1, Dp(1)),
                    dark ? Color.Argb(44, 255, 255, 255) : Color.Argb(32, 0, 0, 0));
            chip.View.Background = gd;
            chip.View.SetTextColor(on ? onFg
                : Color.Argb(textMut.A, textMut.R, textMut.G, textMut.B));
            chip.View.SetPadding(Dp(10), 0, Dp(10), 0);
        }
    }
    private void BuildSleepChips(LinearLayout row)
    {
        var labels = new[] { I18n.Sleep15(), I18n.Sleep30(), I18n.SleepCustom(), I18n.SleepOff() };
        for (int i = 0; i < labels.Length; i++)
        {
            int index = i;
            var chip = new TextView(Context!) { Text = labels[i], TextSize = 12f, Gravity = GravityFlags.Center };
            chip.SetMaxLines(1);
            chip.Clickable = true;
            chip.Click += (_, _) => OnSleepChipPicked(index);
            var lp = new LinearLayout.LayoutParams(0, Dp(32), 1f);
            if (i < labels.Length - 1) lp.RightMargin = Dp(8);
            row.AddView(chip, lp);
            _sleepChips.Add(chip);
            _chips.Add(new ChipRef { View = chip, IsOn = () => IsSleepChipOn(index) });
        }
        _chipLabelUpdaters.Add(() =>
        {
            var fresh = new[] { I18n.Sleep15(), I18n.Sleep30(), I18n.SleepCustom(), I18n.SleepOff() };
            for (int i = 0; i < _sleepChips.Count; i++) _sleepChips[i].Text = fresh[i];
        });
    }
    private bool IsSleepChipOn(int index)
    {
        bool active = PlaybackHost.SleepActive;
        if (index == 3) return !active;
        if (!active) return false;
        return index switch
        {
            0 => _sleepPresetMinutes == 15,
            1 => _sleepPresetMinutes == 30,
            2 => _sleepPresetMinutes != 15 && _sleepPresetMinutes != 30,
            _ => false
        };
    }
    private void OnSleepChipPicked(int index)
    {
        switch (index)
        {
            case 0:
                _sleepPresetMinutes = 15;
                StartSleepRequested?.Invoke(15);
                break;
            case 1:
                _sleepPresetMinutes = 30;
                StartSleepRequested?.Invoke(30);
                break;
            case 2:
                AskCustomMinutes();
                break;
            case 3:
                StopSleepRequested?.Invoke();
                break;
        }
        RefreshSleepState();
    }
    private void RefreshLimitTexts()
    {
        if (_recentLimitView != null) _recentLimitView.Text = I18n.LimitValue(_settings?.RecentLimit ?? 100);
        if (_guessLimitView != null) _guessLimitView.Text = I18n.LimitValue(_settings?.GuessLimit ?? 10);
    }
    private void AskLimit(bool recent)
    {
        if (_settings == null) return;
        var input = new EditText(Context!) { InputType = global::Android.Text.InputTypes.ClassNumber };
        int current = recent ? _settings.RecentLimit : _settings.GuessLimit;
        input.Text = current.ToString();
        var dialog = new AlertDialog.Builder(Context!)
            .SetTitle(recent ? I18n.RecentLimitTitle() : I18n.GuessLimitTitle())
            .SetView(input)
            .SetPositiveButton(I18n.Pick(), (_, _) =>
            {
                if (int.TryParse((input.Text ?? string.Empty).Trim(), out int v) && v > 0)
                {
                    int clamped = Math.Max(AppSettings.MinListLimit, Math.Min(AppSettings.MaxListLimit, v));
                    if (recent) _settings.RecentLimit = clamped;
                    else _settings.GuessLimit = clamped;
                    Persist();
                    RefreshLimitTexts();
                    SettingsChanged?.Invoke();
                }
                else
                {
                    Toast.MakeText(Context!, I18n.LimitBad(), ToastLength.Short)?.Show();
                }
            })
            .SetNegativeButton(I18n.Cancel(), (_, _) => { })
            .Create();
        ShowDialogWithFont(dialog);
    }
    private void AskCustomMinutes()
    {
        var input = new EditText(Context!) { InputType = global::Android.Text.InputTypes.ClassNumber };
        input.Text = _sleepCustomMinutes.ToString();
        var dialog = new AlertDialog.Builder(Context!)
            .SetTitle(I18n.SleepCustomTitle())
            .SetView(input)
            .SetPositiveButton(I18n.Pick(), (_, _) =>
            {
                if (int.TryParse(input.Text, out int m) && m >= 1 && m <= 600)
                {
                    _sleepCustomMinutes = m;
                    _sleepPresetMinutes = m;
                    StartSleepRequested?.Invoke(m);
                }
                else
                {
                    Toast.MakeText(Context!, I18n.SleepCustomBad(), ToastLength.Short)?.Show();
                }
                RefreshSleepState();
            })
            .SetNegativeButton(I18n.Cancel(), (_, _) => { })
            .Create();
        ShowDialogWithFont(dialog);
    }
    public void RefreshSleepState()
    {
        if (_sleepStatus == null) return;
        bool active = PlaybackHost.SleepActive;
        _sleepStatus.Text = active
            ? I18n.SleepRemaining(PlaybackHost.RemainingMs)
            : I18n.SleepOffState();
        string sig = active ? "1:" + _sleepPresetMinutes : "0";
        if (!string.Equals(sig, _lastSleepChipSig, StringComparison.Ordinal))
        {
            _lastSleepChipSig = sig;
            RefreshChips();
        }
    }
    public void RefreshFolderList()
    {
        if (_settings == null || _folderListContainer == null) return;
        _folderListContainer.RemoveAllViews();
        foreach (var c in _folderChips) _chips.Remove(c);
        _folderChips.Clear();
        _folderTexts.Clear();
        if (_settings.MountedFolders.Count == 0)
        {
            var empty = new TextView(Context!) { Text = I18n.FolderEmpty(), TextSize = 11.5f };
            _folderTexts.Add((empty, TextRole.Muted));
            _folderListContainer.AddView(empty, new LinearLayout.LayoutParams(Wc, Wc));
            ApplyFolderTextColors();
            RefreshChips();
            SkeuoPlayer.Android.AppFont.ApplyTree(_folderListContainer);
            return;
        }
        foreach (var folder in _settings.MountedFolders)
        {
            var row = AddRow(_folderListContainer);
            var col = Column(row);
            var name = new TextView(Context!) { Text = FolderName(folder), TextSize = 13.5f };
            name.SetMaxLines(1);
            name.Ellipsize = global::Android.Text.TextUtils.TruncateAt.Middle;
            _folderTexts.Add((name, TextRole.Primary));
            col.AddView(name, new LinearLayout.LayoutParams(Wc, Wc));
            var remove = new TextView(Context!) { Text = I18n.RemoveFolder(), TextSize = 12.5f, Gravity = GravityFlags.Center };
            remove.SetMaxLines(1);
            remove.Clickable = true;
            remove.Click += (_, _) => RemoveFolderRequested?.Invoke(folder);
            var lp = new LinearLayout.LayoutParams(Dp(64), Dp(30));
            lp.LeftMargin = Dp(12);
            row.AddView(remove, lp);
            var chipRef = new ChipRef { View = remove, IsOn = () => false };
            _chips.Add(chipRef);
            _folderChips.Add(chipRef);
        }
        ApplyFolderTextColors();
        RefreshChips();
        SkeuoPlayer.Android.AppFont.ApplyTree(_folderListContainer);
    }
    private void ApplyFolderTextColors()
    {
        var pal = _palette;
        var primary = pal?.TextPrimary ?? RgbaColor.FromRgb(240, 240, 244);
        var muted = pal?.TextMuted ?? RgbaColor.FromRgb(136, 140, 148);
        var colPrimary = Color.Argb(primary.A, primary.R, primary.G, primary.B);
        var colMuted = Color.Argb(muted.A, muted.R, muted.G, muted.B);
        foreach (var (view, role) in _folderTexts)
            view.SetTextColor(role == TextRole.Primary ? colPrimary : colMuted);
    }
    protected override void OnDetachedFromWindow()
    {
        if (_sleepStateHandler != null)
        {
            PlaybackHost.SleepStateChanged -= _sleepStateHandler;
            _sleepStateHandler = null;
        }
        base.OnDetachedFromWindow();
    }
    private static string FolderName(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return string.Empty;
        if (folder.StartsWith("content://", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var uri = global::Android.Net.Uri.Parse(folder);
                string? seg = uri?.LastPathSegment;
                if (!string.IsNullOrWhiteSpace(seg))
                    return global::System.Net.WebUtility.UrlDecode(seg!) ?? seg!;
            }
            catch { }
            try
            {
                var last = folder.TrimEnd('/');
                int slash = last.LastIndexOf('/');
                return slash >= 0 && slash < last.Length - 1 ? last.Substring(slash + 1) : last;
            }
            catch { return folder; }
        }
        return System.IO.Path.GetFileName(folder.TrimEnd('/')) ?? folder;
    }
    private string CurrentFontLabel()
    {
        if (_settings == null || string.IsNullOrWhiteSpace(_settings.CustomFontPath))
            return I18n.FontCurrentSystem();
        string name = string.IsNullOrWhiteSpace(_settings.CustomFontName)
            ? System.IO.Path.GetFileName(_settings.CustomFontPath)
            : _settings.CustomFontName;
        return I18n.FontCurrent(name);
    }
    private void RefreshFontStatus()
    {
        if (_fontStatus != null) _fontStatus.Text = CurrentFontLabel();
    }
    private void AddGestureBindingRow(LinearLayout card, Func<string> direction,
        Func<PlayerGestureAction> getAction, Action<PlayerGestureAction> setAction)
    {
        var row = AddRow(card);
        row.Clickable = true;
        var title = NewText(direction(), 14.5f, TextRole.Primary);
        Track(title, direction);
        row.AddView(title, new LinearLayout.LayoutParams(0, Wc, 1f));
        var btn = new TextView(Context!)
        {
            Text = GestureActionLabel(getAction()),
            TextSize = 12.5f,
            Gravity = GravityFlags.Center
        };
        btn.SetMaxLines(1);
        btn.Clickable = true;
        var btnLp = new LinearLayout.LayoutParams(Dp(136), Dp(32));
        btnLp.LeftMargin = Dp(12);
        row.AddView(btn, btnLp);
        _chips.Add(new ChipRef { View = btn, IsOn = () => getAction() != PlayerGestureAction.None });
        _gestureActionViews.Add((btn, getAction));
        Action open = () => ShowGestureActionDialog(direction(), getAction(), action =>
        {
            setAction(action);
            Persist();
            RefreshGestureBindings();
            RefreshChips();
            SettingsChanged?.Invoke();
        });
        row.Click += (_, _) => open();
        btn.Click += (_, _) => open();
    }
    private void RefreshGestureBindings()
    {
        foreach (var (view, getAction) in _gestureActionViews)
            view.Text = GestureActionLabel(getAction());
    }
    private static string GestureActionLabel(PlayerGestureAction action)
    {
        switch (action)
        {
            case PlayerGestureAction.Previous: return I18n.GestureActionPrevious();
            case PlayerGestureAction.Next: return I18n.GestureActionNext();
            case PlayerGestureAction.TogglePlayPause: return I18n.GestureActionTogglePlay();
            case PlayerGestureAction.OpenLibrary: return I18n.GestureActionOpenLibrary();
            case PlayerGestureAction.OpenPlaylists: return I18n.GestureActionOpenPlaylists();
            case PlayerGestureAction.OpenAlbums: return I18n.GestureActionOpenAlbums();
            case PlayerGestureAction.OpenSettings: return I18n.GestureActionOpenSettings();
            default: return I18n.GestureActionNone();
        }
    }
    private void ShowGestureActionDialog(string direction, PlayerGestureAction current, Action<PlayerGestureAction> apply)
    {
        PlayerGestureAction[] actions =
        {
            PlayerGestureAction.None,
            PlayerGestureAction.Previous,
            PlayerGestureAction.Next,
            PlayerGestureAction.TogglePlayPause,
            PlayerGestureAction.OpenLibrary,
            PlayerGestureAction.OpenPlaylists,
            PlayerGestureAction.OpenAlbums,
            PlayerGestureAction.OpenSettings
        };
        string[] labels = new string[actions.Length];
        int checkedIndex = 0;
        for (int i = 0; i < actions.Length; i++)
        {
            labels[i] = GestureActionLabel(actions[i]);
            if (actions[i] == current) checkedIndex = i;
        }
        AlertDialog? dialog = null;
        var builder = new AlertDialog.Builder(Context!)
            .SetTitle($"{I18n.GestureActionTitle()} · {direction}")
            .SetSingleChoiceItems(labels, checkedIndex, (_, e) =>
            {
                int which = e.Which;
                if (which >= 0 && which < actions.Length)
                {
                    try { apply(actions[which]); } catch { }
                }
                try { dialog?.Dismiss(); } catch { }
            })
            .SetNegativeButton(I18n.Cancel(), (_, _) => { });
        dialog = builder.Create();
        ShowDialogWithFont(dialog);
    }
    private void ShowDialogWithFont(AlertDialog dialog)
    {
        dialog.Show();
        try { SkeuoPlayer.Android.AppFont.ApplyTree(dialog.Window?.DecorView); } catch { }
    }
    private void Persist()
    {
        try { _settings?.Save(); } catch { }
    }
    private int Dp(float dp) =>
        (int)((Resources?.DisplayMetrics?.Density ?? 1f) * dp);
}
