using System;
using SkeuoPlayer.Core.AudioEffect;
using SkeuoPlayer.Core.Model;

namespace SkeuoPlayer.Core.Theme
{
    public static class I18n
    {
        public static AppLanguage Current { get; set; } = AppLanguage.ZhCn;

        public static string CycleLanguageLabel()
        {
            switch (Current)
            {
                case AppLanguage.ZhCn: return "中";
                case AppLanguage.EnUs: return "EN";
                default: return "JA";
            }
        }

        public static string AppTitle()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Skeuo Player — Walkman";
                case AppLanguage.JaJp: return "Skeuo Player — Walkman";
                default: return "Skeuo Player — Walkman";
            }
        }

        public static string UnknownArtist()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Unknown Artist";
                case AppLanguage.JaJp: return "不明なアーティスト";
                default: return "未知艺术家";
            }
        }

        public static string LanguageTooltip()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Language: English (Switch)";
                case AppLanguage.JaJp: return "言語: 日本語（切替）";
                default: return "语言：简体中文（切换）";
            }
        }

        public static string OpenFolderTooltip()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Open Music Folder";
                case AppLanguage.JaJp: return "音楽フォルダを開く";
                default: return "打开音乐文件夹";
            }
        }

        public static string PickImageTooltip()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Extract Theme Color from Image";
                case AppLanguage.JaJp: return "画像からテーマカラーを抽出";
                default: return "从图片提取主题色";
            }
        }

        public static string AutoColorTooltip()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Auto Accent from Cover Art";
                case AppLanguage.JaJp: return "ジャケットから自動配色";
                default: return "自动跟随专辑封面取色（开/关）";
            }
        }

        public static string ThemeTooltip()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Toggle Dark / Light Theme";
                case AppLanguage.JaJp: return "ダーク / ライトテーマ切替";
                default: return "切换深色 / 浅色主题";
            }
        }

        public static string CassetteModeTooltip()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Cassette Reel Mode";
                case AppLanguage.JaJp: return "カセットリールモード";
                default: return "磁带模式（双滚轮旋转动画）";
            }
        }

        public static string ThemeModeName(PlayerThemeMode mode)
        {
            switch (mode)
            {
                case PlayerThemeMode.Cassette:
                    return Current == AppLanguage.EnUs ? "Cassette Deck"
                         : Current == AppLanguage.JaJp  ? "カセットデッキ" : "磁带机";
                case PlayerThemeMode.Cd:
                    return Current == AppLanguage.EnUs ? "Portable CD"
                         : Current == AppLanguage.JaJp  ? "CDプレーヤー" : "CD 机";
                case PlayerThemeMode.Vinyl:
                    return Current == AppLanguage.EnUs ? "Turntable"
                         : Current == AppLanguage.JaJp  ? "レコード" : "黑胶唱机";
                default:
                    return Current == AppLanguage.EnUs ? "Default"
                         : Current == AppLanguage.JaJp  ? "デフォルト" : "默认播放器";
            }
        }

        public static string ThemeModeTooltip(PlayerThemeMode mode)
        {
            string suffix = Current == AppLanguage.EnUs ? " (click to switch)"
                          : Current == AppLanguage.JaJp  ? "（クリックで切替）" : "（点击切换舞台）";
            return ThemeModeName(mode) + suffix;
        }

        public static string PlaylistDrawerTooltip()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Toggle Queue Drawer";
                case AppLanguage.JaJp: return "再生キューを開閉";
                default: return "展开 / 收起播放队列";
            }
        }

        public static string DrawerTitle()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "PLAYLIST QUEUE";
                case AppLanguage.JaJp: return "再生キュー";
                default: return "播放队列";
            }
        }

        public static string ModeTooltip(PlayMode mode)
        {
            switch (Current)
            {
                case AppLanguage.EnUs:
                    return mode == PlayMode.RepeatOne ? "Mode: Repeat One"
                         : mode == PlayMode.Shuffle   ? "Mode: Shuffle"
                         : "Mode: Repeat All";
                case AppLanguage.JaJp:
                    return mode == PlayMode.RepeatOne ? "再生モード：1曲リピート"
                         : mode == PlayMode.Shuffle   ? "再生モード：シャッフル"
                         : "再生モード：全曲リピート";
                default:
                    return mode == PlayMode.RepeatOne ? "播放模式：单曲循环"
                         : mode == PlayMode.Shuffle   ? "播放模式：随机播放"
                         : "播放模式：列表循环";
            }
        }

        public static string FavTooltip()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Favorite / Unfavorite Track";
                case AppLanguage.JaJp: return "お気に入り登録 / 解除";
                default: return "收藏 / 取消收藏当前曲目";
            }
        }

        public static string VolumeTooltip()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Volume";
                case AppLanguage.JaJp: return "音量";
                default: return "音量调节";
            }
        }

        public static string VinylEffectTooltip(bool enabled)
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return enabled ? "Vinyl Effect: ON (Mutually Exclusive)" : "Vinyl Effect: OFF";
                case AppLanguage.JaJp: return enabled ? "レコード効果：オン（排他）" : "レコード効果：オフ";
                default: return enabled ? "黑胶音效：已开启（与无损还原互斥）" : "黑胶音效：已关闭";
            }
        }

        public static string LosslessRestoreTooltip(bool enabled)
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return enabled ? "Lossless Restore: ON (Mutually Exclusive)" : "Lossless Restore: OFF";
                case AppLanguage.JaJp: return enabled ? "ロスレス復元：オン（排他）" : "ロスレス復元：オフ";
                default: return enabled ? "无损还原：已开启（与黑胶音效互斥）" : "无损还原：已关闭";
            }
        }

        public static string GlassTooltip(bool enabled)
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return enabled ? "Liquid Glass: ON" : "Liquid Glass: OFF";
                case AppLanguage.JaJp: return enabled ? "リキッドガラス：オン" : "リキッドガラス：オフ";
                default: return enabled ? "液态玻璃：已开启" : "液态玻璃：已关闭";
            }
        }

        public static string EffectChangedStatus(AudioEffectMode mode)
        {
            switch (Current)
            {
                case AppLanguage.EnUs:
                    return mode == AudioEffectMode.Vinyl ? "Switched to Vinyl Effect"
                         : mode == AudioEffectMode.LosslessRestore ? "Switched to Lossless Restore"
                         : "Audio effects bypassed";
                case AppLanguage.JaJp:
                    return mode == AudioEffectMode.Vinyl ? "レコード効果に切替えました"
                         : mode == AudioEffectMode.LosslessRestore ? "ロスレス復元に切替えました"
                         : "エフェクトをオフにしました";
                default:
                    return mode == AudioEffectMode.Vinyl ? "已切换至黑胶音效"
                         : mode == AudioEffectMode.LosslessRestore ? "已切换至无损还原"
                         : "已关闭音效处理（直通）";
            }
        }

        public static string FolderDialogDescription()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Select a folder with music files (MP3 / FLAC / WAV / M4A / AAC)";
                case AppLanguage.JaJp: return "音楽フォルダを選択してください（MP3 / FLAC / WAV / M4A / AAC）";
                default: return "选择包含音乐文件的目录（支持 MP3 / FLAC / WAV / M4A / AAC）";
            }
        }

        public static string ScanningStatus()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Scanning folder...";
                case AppLanguage.JaJp: return "フォルダをスキャン中...";
                default: return "正在扫描目录...";
            }
        }

        public static string ScanningWindowTitle(int count)
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return $"Skeuo Player — Scanned {count} tracks...";
                case AppLanguage.JaJp: return $"Skeuo Player — {count} 曲をスキャン済み...";
                default: return $"Skeuo Player — 已扫描 {count} 首曲目...";
            }
        }

        public static string ScanningProgressStatus(int count)
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return $"Scanning folder... {count} tracks found";
                case AppLanguage.JaJp: return $"フォルダをスキャン中... {count} 曲検出";
                default: return $"正在扫描目录... 已发现 {count} 首曲目";
            }
        }

        public static string ScanFailedTitle()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Error";
                case AppLanguage.JaJp: return "エラー";
                default: return "错误";
            }
        }

        public static string ScanFailedMsg(string detail)
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Scan failed: " + detail;
                case AppLanguage.JaJp: return "スキャンに失敗しました: " + detail;
                default: return "扫描失败：" + detail;
            }
        }

        public static string NoSupportedFilesStatus()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "No supported audio files found";
                case AppLanguage.JaJp: return "対応する音声ファイルが見つかりません";
                default: return "未找到受支持的音频文件";
            }
        }

        public static string NoSupportedFilesMsg()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "No supported audio files found in this folder.";
                case AppLanguage.JaJp: return "このフォルダには対応する音声ファイルがありません。";
                default: return "该目录下没有找到受支持的音频文件。";
            }
        }

        public static string InfoTitle()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Info";
                case AppLanguage.JaJp: return "案内";
                default: return "提示";
            }
        }

        public static string LoadedTracksStatus(int count)
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return $"Loaded {count} tracks · Double-click to play";
                case AppLanguage.JaJp: return $"{count} 曲を読み込みました · ダブルクリックで再生";
                default: return $"已加载 {count} 首曲目 · 双击播放";
            }
        }

        public static string PickImageTitle()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Select an image to extract theme color";
                case AppLanguage.JaJp: return "テーマカラー抽出用の画像を選択";
                default: return "选择用于提取主题色的图片";
            }
        }

        public static string ImageFilter()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Images|*.jpg;*.jpeg;*.png;*.bmp;*.gif|All Files|*.*";
                case AppLanguage.JaJp: return "画像ファイル|*.jpg;*.jpeg;*.png;*.bmp;*.gif|すべてのファイル|*.*";
                default: return "图片文件|*.jpg;*.jpeg;*.png;*.bmp;*.gif|所有文件|*.*";
            }
        }

        public static string ImageLoadFailedMsg(string detail)
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Failed to load image: " + detail;
                case AppLanguage.JaJp: return "画像の読み込みに失敗しました: " + detail;
                default: return "图片加载失败：" + detail;
            }
        }

        public static string EmptyStageHint()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Click top-left folder to load tracks";
                case AppLanguage.JaJp: return "左上のフォルダから曲を読み込み";
                default: return "点击左上角文件夹加载曲目";
            }
        }

        public static string DecodingStatus(string title)
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Decoding & analyzing loudness: " + title + " ...";
                case AppLanguage.JaJp: return "デコードと音量解析中: " + title + " ...";
                default: return "正在解码并分析响度：" + title + " ...";
            }
        }

        public static string PlayingStatus(string title, string ext, int rate, int bits, int ch, float gain, bool hiRes)
        {
            switch (Current)
            {
                case AppLanguage.EnUs:
                    return $"Playing: {title}  [{ext} | {rate}Hz {bits}bit {ch}ch | Gain {gain:F2}x]{(hiRes ? " [Sony Hi-Res]" : string.Empty)}";
                case AppLanguage.JaJp:
                    return $"再生中: {title}  [{ext} | {rate}Hz {bits}bit {ch}ch | ゲイン {gain:F2}x]{(hiRes ? " [Sony Hi-Res]" : string.Empty)}";
                default:
                    return $"正在播放：{title}  [{ext} | {rate}Hz {bits}bit {ch}ch | 增益 {gain:F2}x]{(hiRes ? " [Sony Hi-Res 小金标]" : string.Empty)}";
            }
        }

        public static string PlayFailed(string detail)
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Playback failed: " + detail;
                case AppLanguage.JaJp: return "再生に失敗しました: " + detail;
                default: return "播放失败：" + detail;
            }
        }

        public static string SeekFailed(string detail)
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Seek failed: " + detail;
                case AppLanguage.JaJp: return "シークに失敗しました: " + detail;
                default: return "跳转失败：" + detail;
            }
        }

        public static string SettingsTitle()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Settings";
                case AppLanguage.JaJp: return "設定";
                default: return "设置";
            }
        }

        public static string SectionLibrary()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Library";
                case AppLanguage.JaJp: return "ライブラリ";
                default: return "音乐库";
            }
        }

        public static string SectionAppearance()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Appearance";
                case AppLanguage.JaJp: return "外観";
                default: return "外观";
            }
        }

        public static string SectionPlayback()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Playback";
                case AppLanguage.JaJp: return "再生";
                default: return "播放";
            }
        }

        public static string SectionAbout()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "About";
                case AppLanguage.JaJp: return "概要";
                default: return "关于";
            }
        }

        public static string MusicFolder()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Music folder";
                case AppLanguage.JaJp: return "音楽フォルダ";
                default: return "音乐文件夹";
            }
        }

        public static string FolderUnset()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Not selected (system media library)";
                case AppLanguage.JaJp: return "未選択（システムのメディアライブラリ）";
                default: return "未选择（读取系统媒体库）";
            }
        }

        public static string Pick()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Browse";
                case AppLanguage.JaJp: return "選択";
                default: return "选择";
            }
        }

        public static string RescanLibrary()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Rescan library";
                case AppLanguage.JaJp: return "ライブラリを再スキャン";
                default: return "重新扫描媒体库";
            }
        }

        public static string RescanShort()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Scan";
                case AppLanguage.JaJp: return "再スキャン";
                default: return "扫描";
            }
        }

        public static string LoadedCount(int count)
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return $"{count} tracks loaded";
                case AppLanguage.JaJp: return $"{count} 曲を読込";
                default: return $"已载入 {count} 首";
            }
        }

        public static string ScanningState()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Scanning...";
                case AppLanguage.JaJp: return "スキャン中...";
                default: return "正在扫描…";
            }
        }

        public static string ScanComplete(int count)
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return $"Scan complete: {count} track(s)";
                case AppLanguage.JaJp: return $"スキャン完了：{count} 曲";
                default: return $"扫描完成：共 {count} 首";
            }
        }

        public static string FolderOnlyNeedFolder()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Add and mount a folder before enabling folder-only scan";
                case AppLanguage.JaJp: return "「マウントフォルダのみ」を有効にする前にフォルダを追加してください";
                default: return "请先添加并挂载文件夹，再开启仅扫描挂载文件夹";
            }
        }

        public static string GlassToggle()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Liquid Glass";
                case AppLanguage.JaJp: return "リキッドガラス";
                default: return "液态玻璃";
            }
        }

        public static string GlassSub()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Strong soft-focus backdrop + frosted translucent cards";
                case AppLanguage.JaJp: return "強い柔焦背景 + 半透明のすりガラスカード";
                default: return "强柔焦背景 + 半透明磨砂卡片";
            }
        }

        public static string AutoAccent()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Accent from cover";
                case AppLanguage.JaJp: return "ジャケット配色";
                default: return "封面取色";
            }
        }

        public static string AutoAccentSub()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Drive accent color from the cover artwork";
                case AppLanguage.JaJp: return "ジャケットの主色でアクセントカラーを決定";
                default: return "用封面主色驱动强调色";
            }
        }

        public static string ThemeRow()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Theme";
                case AppLanguage.JaJp: return "テーマ";
                default: return "主题";
            }
        }

        public static string ThemeSystem()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "System";
                case AppLanguage.JaJp: return "システム";
                default: return "跟随系统";
            }
        }

        public static string ThemeLight()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Light";
                case AppLanguage.JaJp: return "ライト";
                default: return "浅色";
            }
        }

        public static string ThemeDark()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Dark";
                case AppLanguage.JaJp: return "ダーク";
                default: return "深色";
            }
        }

        public static string PlayModeRow()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Play mode";
                case AppLanguage.JaJp: return "再生モード";
                default: return "播放模式";
            }
        }

        public static string ModeRepeatAll()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Repeat all";
                case AppLanguage.JaJp: return "リピート";
                default: return "顺序循环";
            }
        }

        public static string ModeRepeatOne()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Repeat one";
                case AppLanguage.JaJp: return "1曲リピート";
                default: return "单曲循环";
            }
        }

        public static string ModeShuffle()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Shuffle";
                case AppLanguage.JaJp: return "シャッフル";
                default: return "随机播放";
            }
        }

        public static string LanguageRow()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Language";
                case AppLanguage.JaJp: return "言語";
                default: return "语言";
            }
        }

        public static string CloseButton()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Close";
                case AppLanguage.JaJp: return "閉じる";
                default: return "关闭";
            }
        }

        public static string AboutUrlLabel()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Project address";
                case AppLanguage.JaJp: return "プロジェクトURL";
                default: return "项目地址";
            }
        }

        public static string AboutEntry()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "About this app";
                case AppLanguage.JaJp: return "このアプリについて";
                default: return "关于本应用";
            }
        }

        public static string AboutEntrySub()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Project address, usage, icons, permissions and copyright";
                case AppLanguage.JaJp: return "プロジェクトURL、使い方、アイコン、権限、著作権";
                default: return "项目地址、用法、图标含义、权限说明与版权";
            }
        }

        public static string AboutUrl() =>
            "https://github.com/likedgh1314-create/SkeuoPlayer-for-android/releases";

        public static string AboutUsage()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Usage: add a music folder and scan it in Settings, then pick tracks from Library, Playlists or Albums. Use the bottom bar to play, pause, switch tracks, repeat and shuffle; the notification shade also controls playback.";
                case AppLanguage.JaJp: return "使い方：設定で音楽フォルダを追加してスキャンし、ライブラリ、プレイリスト、アルバムから曲を選びます。下部バーで再生、一時停止、曲切替、リピート、シャッフルを操作し、通知欄からも再生を制御できます。";
                default: return "用法：在设置中添加音乐目录并扫描，然后在曲库、歌单或专辑中选择曲目；底部按钮控制播放、暂停、切歌、循环与随机，通知栏也可以控制播放。";
            }
        }

        public static string AboutIcons()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Icon meanings:\nList: open library and current queue\nPlaylist: manage custom playlists\nAlbum: browse tracks by album\nSun/Moon: switch light and dark theme\nStage: switch Default, CD, Cassette and Vinyl skin\nGear: open Settings\nRepeat list: repeat all; repeat one: repeat the current track; shuffle: play tracks randomly\nPrev/Next: switch tracks; Play/Pause: start or resume playback\nStar: favorite or unfavorite a track";
                case AppLanguage.JaJp: return "アイコンの意味：\nリスト：ライブラリと現在のキューを開く\nプレイリスト：カスタムプレイリストを管理\nアルバム：アルバム別に曲を閲覧\n太陽/月：ライト/ダークテーマ切替\nステージ：デフォルト/CD/カセット/レコード外観を切替\n歯車：設定を開く\nリピートリスト：全体リピート；リピートワン：1曲リピート；シャッフル：ランダム再生\n前/次：曲を切替；再生/一時停止：再生開始または再開\n星：お気に入り登録/解除";
                default: return "图标含义：\n列表：打开音乐库与当前队列\n歌单：管理自定义歌单\n专辑：按专辑浏览曲目\n太阳/月亮：切换浅色与深色主题\n舞台：切换默认、CD、磁带、黑胶外观\n齿轮：进入设置\n循环列表：列表循环；单曲循环：单曲重复；随机：随机播放\n上一首/下一首：切换曲目；播放/暂停：开始或继续播放\n星形：收藏或取消收藏";
            }
        }

        public static string AboutPermissions()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Permissions: read audio files to scan your library; notifications for background playback and media controls; foreground service, wake lock and battery-optimization exemption keep playback running in the background. Required permissions may be updated as development continues.";
                case AppLanguage.JaJp: return "権限：音楽ライブラリを読み取るためにオーディオを読み込みます。通知はバックグラウンド再生とメディア制御に使用します。フォアグラウンドサービス、ウェイクロック、電池最適化の除外はバックグラウンド再生を維持するために使用します。今後の開発に合わせて必要な権限は更新されます。";
                default: return "权限说明：读取音频用于扫描本机曲库；通知权限用于后台播放与媒体控制；前台服务、唤醒锁与电池优化权限用于保持后台播放。所需权限会随后续开发实时更新。";
            }
        }

        public static string AboutCopyright()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Copyright © 小猪TV🐖. This app is open-source software written in pure C#. If you like it, please support me on GitHub.";
                case AppLanguage.JaJp: return "© 小猪TV🐖 開発者 全著作権所有。本アプリは純 C# で開発されたオープンソースソフトウェアです。気に入りましたら、GitHub での支援をお願いします。";
                default: return "开发者「小猪TV🐖」版权所有。本 App 为纯 C# 语言开发的开源软件，如果你喜欢，欢迎在 GitHub 打赏支持我。";
            }
        }

        public static string LibraryTitleFavorites()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Favorites";
                case AppLanguage.JaJp: return "お気に入り";
                default: return "我喜欢的";
            }
        }

        public static string LibraryTitleHires()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Hi-Res";
                case AppLanguage.JaJp: return "ハイレゾ";
                default: return "高解析度";
            }
        }

        public static string SortLabel()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Sort";
                case AppLanguage.JaJp: return "並び替え";
                default: return "排序";
            }
        }

        public static string SortAZ() => "A-Z";

        public static string SortDuration()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Duration";
                case AppLanguage.JaJp: return "長さ";
                default: return "时长";
            }
        }

        public static string SortYear()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Year";
                case AppLanguage.JaJp: return "年";
                default: return "年份";
            }
        }

        public static string TrackCount(int count)
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return $"{count} tracks";
                case AppLanguage.JaJp: return $"{count} 曲";
                default: return $"{count} 首";
            }
        }

        public static string EmptyFavorites()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "No favorite tracks yet\nTap the star on the player to add one";
                case AppLanguage.JaJp: return "お気に入りはまだありません\nプレイヤーの星アイコンで追加できます";
                default: return "还没有收藏的曲目\n在播放界面点星标即可加入";
            }
        }

        public static string EmptyHires()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "No Hi-Res tracks found\n(lossless files ≥88.2kHz or ≥24bit)";
                case AppLanguage.JaJp: return "ハイレゾ曲が見つかりません\n（≥88.2kHz または ≥24bit のロスレス）";
                default: return "没有检测到高解析度曲目\n（需 ≥88.2kHz 或 ≥24bit 的无损文件）";
            }
        }

        public static string NotPlaying()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Not playing";
                case AppLanguage.JaJp: return "再生中ではありません";
                default: return "未在播放";
            }
        }

        public static string NotificationPlaying()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Playing in background";
                case AppLanguage.JaJp: return "バックグラウンドで再生中";
                default: return "正在后台播放";
            }
        }

        public static string ActionPrev()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Previous";
                case AppLanguage.JaJp: return "前の曲";
                default: return "上一曲";
            }
        }

        public static string ActionToggle()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Play/Pause";
                case AppLanguage.JaJp: return "再生/一時停止";
                default: return "播放/暂停";
            }
        }

        public static string ActionNext()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Next";
                case AppLanguage.JaJp: return "次の曲";
                default: return "下一曲";
            }
        }

        public static string NotificationChannelName()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Playback";
                case AppLanguage.JaJp: return "再生コントロール";
                default: return "播放控制";
            }
        }

        public static string NotificationChannelDesc()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Keeps playback running in the background";
                case AppLanguage.JaJp: return "バックグラウンド再生を維持します";
                default: return "后台播放时保持曲目继续播放";
            }
        }

        public static string ActionPlay()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Play";
                case AppLanguage.JaJp: return "再生";
                default: return "播放";
            }
        }

        public static string ActionPause()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Pause";
                case AppLanguage.JaJp: return "一時停止";
                default: return "暂停";
            }
        }

        public static string ActionStop()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Stop";
                case AppLanguage.JaJp: return "停止";
                default: return "停止";
            }
        }

        public static string PlaylistsTitle()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Playlists";
                case AppLanguage.JaJp: return "プレイリスト";
                default: return "歌单";
            }
        }

        public static string AlbumsTitle()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Albums";
                case AppLanguage.JaJp: return "アルバム";
                default: return "专辑";
            }
        }

        public static string PlaylistsTitleWithCount(int count)
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return $"Playlists · {count}";
                case AppLanguage.JaJp: return $"プレイリスト · {count}";
                default: return $"歌单 · {count}";
            }
        }

        public static string AlbumsTitleWithCount(int count)
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return $"Albums · {count}";
                case AppLanguage.JaJp: return $"アルバム · {count}";
                default: return $"专辑 · {count}";
            }
        }

        public static string AddTracks()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Add tracks";
                case AppLanguage.JaJp: return "曲を追加";
                default: return "添加曲目";
            }
        }

        public static string PlaylistNameDuplicate()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Playlist name already exists";
                case AppLanguage.JaJp: return "同じ名前のプレイリストが既にあります";
                default: return "已存在同名歌单";
            }
        }

        public static string SortCreated()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Created";
                case AppLanguage.JaJp: return "作成日";
                default: return "创建时间";
            }
        }

        public static string SortTrackCount()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Tracks";
                case AppLanguage.JaJp: return "曲数";
                default: return "曲目数";
            }
        }

        public static string NewPlaylist()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "New playlist";
                case AppLanguage.JaJp: return "新規プレイリスト";
                default: return "新建歌单";
            }
        }

        public static string RenamePlaylist()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Rename";
                case AppLanguage.JaJp: return "名前変更";
                default: return "重命名";
            }
        }

        public static string DeletePlaylist()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Delete";
                case AppLanguage.JaJp: return "削除";
                default: return "删除";
            }
        }

        public static string AddToPlaylist()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Add to playlist";
                case AppLanguage.JaJp: return "プレイリストに追加";
                default: return "加入歌单";
            }
        }

        public static string PlaylistNameHint()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Playlist name";
                case AppLanguage.JaJp: return "プレイリスト名";
                default: return "歌单名称";
            }
        }

        public static string EmptyPlaylists()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "No playlists yet\nCreate one from all music";
                case AppLanguage.JaJp: return "プレイリストはまだありません\nすべての曲から作成できます";
                default: return "还没有自定义歌单\n从全部音乐中选择曲目创建";
            }
        }

        public static string EmptyPlaylistTracks()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "No tracks in this playlist\nAdd from all music";
                case AppLanguage.JaJp: return "このプレイリストに曲がありません\nすべての曲から追加できます";
                default: return "这个歌单里还没有曲目\n从全部音乐中加入";
            }
        }

        public static string EmptyAlbums()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "No albums found";
                case AppLanguage.JaJp: return "アルバムが見つかりません";
                default: return "没有找到专辑";
            }
        }

        public static string UnknownAlbum()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Unknown Album";
                case AppLanguage.JaJp: return "不明なアルバム";
                default: return "未知专辑";
            }
        }

        public static string DeletePlaylistConfirm()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Delete this playlist?";
                case AppLanguage.JaJp: return "このプレイリストを削除しますか？";
                default: return "确定删除这个歌单吗？";
            }
        }

        public static string RemoveFromPlaylist()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Remove";
                case AppLanguage.JaJp: return "削除";
                default: return "移除";
            }
        }

        public static string AlbumInfo(int trackCount, int year)
        {
            string yearText = year > 0 ? year.ToString() : "—";
            switch (Current)
            {
                case AppLanguage.EnUs: return $"{trackCount} tracks · {yearText}";
                case AppLanguage.JaJp: return $"{trackCount} 曲 · {yearText}";
                default: return $"{trackCount} 首 · {yearText}";
            }
        }

        public static string LibraryTitleAll()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "All";
                case AppLanguage.JaJp: return "すべて";
                default: return "全部";
            }
        }

        public static string EmptyAll()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "No tracks yet\nPick a music folder in Settings";
                case AppLanguage.JaJp: return "曲がありません\n設定から音楽フォルダーを選択してください";
                default: return "曲库还是空的\n到设置里选一个音乐目录";
            }
        }

        public static string BatteryRow()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Background playback";
                case AppLanguage.JaJp: return "バックグラウンド再生";
                default: return "后台播放保活";
            }
        }

        public static string BatterySub()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Allow the system to keep audio running after the screen locks";
                case AppLanguage.JaJp: return "画面ロック後も音声を止めないよう許可します";
                default: return "熄屏/切后台不中断：把本应用加入省电白名单";
            }
        }

        public static string BatteryOpen()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Open";
                case AppLanguage.JaJp: return "開く";
                default: return "去设置";
            }
        }

        public static string SearchHint()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Search title / artist / album";
                case AppLanguage.JaJp: return "曲名・アーティスト・アルバムを検索";
                default: return "搜索歌曲 / 艺人 / 专辑";
            }
        }

        public static string SearchHistoryLabel()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Recent";
                case AppLanguage.JaJp: return "検索履歴";
                default: return "搜索历史";
            }
        }

        public static string SearchClearHistory()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Clear";
                case AppLanguage.JaJp: return "消去";
                default: return "清空";
            }
        }

        public static string SearchNoResult()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "No tracks match this search";
                case AppLanguage.JaJp: return "一致する曲がありません";
                default: return "没有匹配的歌曲";
            }
        }

        public static string SearchResultCount(int count, string keyword)
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return $"{count} result(s) for \u201c{keyword}\u201d";
                case AppLanguage.JaJp: return $"「{keyword}」の検索結果 {count} 件";
                default: return $"“{keyword}” 命中 {count} 首";
            }
        }

        public static string ModeCycleAction()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Play mode";
                case AppLanguage.JaJp: return "再生モード";
                default: return "播放模式";
            }
        }

        public static string ModeName(PlayMode mode)
        {
            switch (mode)
            {
                case PlayMode.RepeatOne: return ModeRepeatOne();
                case PlayMode.Shuffle: return ModeShuffle();
                default: return ModeRepeatAll();
            }
        }

        public static string FolderOnlyRow()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Only mounted folders";
                case AppLanguage.JaJp: return "マウントフォルダのみ";
                default: return "仅扫描挂载文件夹";
            }
        }

        public static string FolderOnlySub()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Skip system media store; scan only the folders below";
                case AppLanguage.JaJp: return "システムのメディアライブラリをスキップし、下記フォルダのみスキャン";
                default: return "跳过系统媒体库，只扫描下方挂载的文件夹";
            }
        }

        public static string AddFolder()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Add folder";
                case AppLanguage.JaJp: return "フォルダ追加";
                default: return "添加文件夹";
            }
        }

        public static string RemoveFolder()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Remove";
                case AppLanguage.JaJp: return "削除";
                default: return "移除";
            }
        }

        public static string FolderEmpty()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "No folders mounted yet";
                case AppLanguage.JaJp: return "マウント済みフォルダはありません";
                default: return "还没有挂载文件夹";
            }
        }

        public static string MountedCount(int count)
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return $"{count} folders";
                case AppLanguage.JaJp: return $"{count} フォルダ";
                default: return $"{count} 个文件夹";
            }
        }

        public static string SleepRow()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Sleep timer";
                case AppLanguage.JaJp: return "スリープタイマー";
                default: return "睡眠定时器";
            }
        }

        public static string SleepSub()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Pause playback after the chosen duration";
                case AppLanguage.JaJp: return "指定時間で再生を一時停止します";
                default: return "到点后暂停当前播放";
            }
        }

        public static string Sleep15()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "15 min";
                case AppLanguage.JaJp: return "15 分";
                default: return "15 分钟";
            }
        }

        public static string Sleep30()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "30 min";
                case AppLanguage.JaJp: return "30 分";
                default: return "30 分钟";
            }
        }

        public static string SleepCustom()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Custom";
                case AppLanguage.JaJp: return "カスタム";
                default: return "自定义";
            }
        }

        public static string SleepOff()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Off";
                case AppLanguage.JaJp: return "オフ";
                default: return "关闭";
            }
        }

        public static string Cancel()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Cancel";
                case AppLanguage.JaJp: return "キャンセル";
                default: return "取消";
            }
        }

        public static string SleepOffState()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Off";
                case AppLanguage.JaJp: return "オフ";
                default: return "已关闭";
            }
        }

        public static string SleepRemaining(long remainingMs)
        {
            long totalSec = Math.Max(0, remainingMs) / 1000;
            long mm = totalSec / 60;
            long ss = totalSec % 60;
            string clock = $"{mm:00}:{ss:00}";
            switch (Current)
            {
                case AppLanguage.EnUs: return $"Remaining {clock}";
                case AppLanguage.JaJp: return $"残り {clock}";
                default: return $"剩余 {clock}";
            }
        }

        public static string SleepCustomTitle()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Custom minutes";
                case AppLanguage.JaJp: return "カスタム分数";
                default: return "自定义分钟数";
            }
        }

        public static string SleepCustomHint()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "1 – 600 minutes";
                case AppLanguage.JaJp: return "1 – 600 分";
                default: return "1 – 600 分钟";
            }
        }

        public static string SleepCustomBad()
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Enter a number between 1 and 600";
                case AppLanguage.JaJp: return "1 〜 600 の数値を入力してください";
                default: return "请输入 1 到 600 之间的数字";
            }
        }
    }

}
