using System;
using System.Collections.Generic;
using System.Text;
using SkeuoPlayer.Core.AudioEffect;
using SkeuoPlayer.Core.Model;
namespace SkeuoPlayer.Core.Theme
{
    public static class I18n
    {
        public static string CurrentCode { get; set; } = LanguageRegistry.SystemCode;
    public static AppLanguage Current { get; set; } = AppLanguage.ZhCn;
    public static void ApplyCode(string code)
    {
        CurrentCode = string.IsNullOrWhiteSpace(code) ? LanguageRegistry.SystemCode : code;
        Current = LanguageRegistry.FallbackOf(CurrentCode);
    }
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
            { var __p = LangPack.T(CurrentCode, "AppTitle"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Skeuo Player — Walkman";
                case AppLanguage.JaJp: return "Skeuo Player — Walkman";
                default: return "Skeuo Player — Walkman";
            }
        }
        public static string UnknownArtist()
        {
            { var __p = LangPack.T(CurrentCode, "UnknownArtist"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Unknown Artist";
                case AppLanguage.JaJp: return "不明なアーティスト";
                default: return "未知艺术家";
            }
        }
        public static string LanguageTooltip()
        {
            { var __p = LangPack.T(CurrentCode, "LanguageTooltip"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Language: English (Switch)";
                case AppLanguage.JaJp: return "言語: 日本語（切替）";
                default: return "语言：简体中文（切换）";
            }
        }
        public static string OpenFolderTooltip()
        {
            { var __p = LangPack.T(CurrentCode, "OpenFolderTooltip"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Open Music Folder";
                case AppLanguage.JaJp: return "音楽フォルダを開く";
                default: return "打开音乐文件夹";
            }
        }
        public static string PickImageTooltip()
        {
            { var __p = LangPack.T(CurrentCode, "PickImageTooltip"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Extract Theme Color from Image";
                case AppLanguage.JaJp: return "画像からテーマカラーを抽出";
                default: return "从图片提取主题色";
            }
        }
        public static string AutoColorTooltip()
        {
            { var __p = LangPack.T(CurrentCode, "AutoColorTooltip"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Auto Accent from Cover Art";
                case AppLanguage.JaJp: return "ジャケットから自動配色";
                default: return "自动跟随专辑封面取色（开/关）";
            }
        }
        public static string ThemeTooltip()
        {
            { var __p = LangPack.T(CurrentCode, "ThemeTooltip"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Toggle Dark / Light Theme";
                case AppLanguage.JaJp: return "ダーク / ライトテーマ切替";
                default: return "切换深色 / 浅色主题";
            }
        }
        public static string CassetteModeTooltip()
        {
            { var __p = LangPack.T(CurrentCode, "CassetteModeTooltip"); if (__p != null) return __p; }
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
            { var __p = LangPack.T(CurrentCode, "PlaylistDrawerTooltip"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Toggle Queue Drawer";
                case AppLanguage.JaJp: return "再生キューを開閉";
                default: return "展开 / 收起播放队列";
            }
        }
        public static string DrawerTitle()
        {
            { var __p = LangPack.T(CurrentCode, "DrawerTitle"); if (__p != null) return __p; }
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
            { var __p = LangPack.T(CurrentCode, "FavTooltip"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Favorite / Unfavorite Track";
                case AppLanguage.JaJp: return "お気に入り登録 / 解除";
                default: return "收藏 / 取消收藏当前曲目";
            }
        }
        public static string VolumeTooltip()
        {
            { var __p = LangPack.T(CurrentCode, "VolumeTooltip"); if (__p != null) return __p; }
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
            { var __p = LangPack.T(CurrentCode, "FolderDialogDescription"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Select a folder with music files (MP3 / FLAC / WAV / M4A / AAC)";
                case AppLanguage.JaJp: return "音楽フォルダを選択してください（MP3 / FLAC / WAV / M4A / AAC）";
                default: return "选择包含音乐文件的目录（支持 MP3 / FLAC / WAV / M4A / AAC）";
            }
        }
        public static string ScanningStatus()
        {
            { var __p = LangPack.T(CurrentCode, "ScanningStatus"); if (__p != null) return __p; }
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
            { var __p = LangPack.T(CurrentCode, "ScanFailedTitle"); if (__p != null) return __p; }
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
            { var __p = LangPack.T(CurrentCode, "NoSupportedFilesStatus"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "No supported audio files found";
                case AppLanguage.JaJp: return "対応する音声ファイルが見つかりません";
                default: return "未找到受支持的音频文件";
            }
        }
        public static string NoSupportedFilesMsg()
        {
            { var __p = LangPack.T(CurrentCode, "NoSupportedFilesMsg"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "No supported audio files found in this folder.";
                case AppLanguage.JaJp: return "このフォルダには対応する音声ファイルがありません。";
                default: return "该目录下没有找到受支持的音频文件。";
            }
        }
        public static string InfoTitle()
        {
            { var __p = LangPack.T(CurrentCode, "InfoTitle"); if (__p != null) return __p; }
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
            { var __p = LangPack.T(CurrentCode, "PickImageTitle"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Select an image to extract theme color";
                case AppLanguage.JaJp: return "テーマカラー抽出用の画像を選択";
                default: return "选择用于提取主题色的图片";
            }
        }
        public static string ImageFilter()
        {
            { var __p = LangPack.T(CurrentCode, "ImageFilter"); if (__p != null) return __p; }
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
            { var __p = LangPack.T(CurrentCode, "EmptyStageHint"); if (__p != null) return __p; }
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
            { var __p = LangPack.T(CurrentCode, "SettingsTitle"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Settings";
                case AppLanguage.JaJp: return "設定";
                default: return "设置";
            }
        }
        public static string SectionLibrary()
        {
            { var __p = LangPack.T(CurrentCode, "SectionLibrary"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Library";
                case AppLanguage.JaJp: return "ライブラリ";
                default: return "音乐库";
            }
        }
        public static string SectionAppearance()
        {
            { var __p = LangPack.T(CurrentCode, "SectionAppearance"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Appearance";
                case AppLanguage.JaJp: return "外観";
                default: return "外观";
            }
        }
        public static string SectionPlayback()
        {
            { var __p = LangPack.T(CurrentCode, "SectionPlayback"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Playback";
                case AppLanguage.JaJp: return "再生";
                default: return "播放";
            }
        }
        public static string SectionAbout()
        {
            { var __p = LangPack.T(CurrentCode, "SectionAbout"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "About";
                case AppLanguage.JaJp: return "概要";
                default: return "关于";
            }
        }
        public static string MusicFolder()
        {
            { var __p = LangPack.T(CurrentCode, "MusicFolder"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Music folder";
                case AppLanguage.JaJp: return "音楽フォルダ";
                default: return "音乐文件夹";
            }
        }
        public static string FolderUnset()
        {
            { var __p = LangPack.T(CurrentCode, "FolderUnset"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Not selected (system media library)";
                case AppLanguage.JaJp: return "未選択（システムのメディアライブラリ）";
                default: return "未选择（读取系统媒体库）";
            }
        }
        public static string Pick()
        {
            { var __p = LangPack.T(CurrentCode, "Pick"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Browse";
                case AppLanguage.JaJp: return "選択";
                default: return "选择";
            }
        }
        public static string RescanLibrary()
        {
            { var __p = LangPack.T(CurrentCode, "RescanLibrary"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Rescan library";
                case AppLanguage.JaJp: return "ライブラリを再スキャン";
                default: return "重新扫描媒体库";
            }
        }
        public static string RescanShort()
        {
            { var __p = LangPack.T(CurrentCode, "RescanShort"); if (__p != null) return __p; }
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
            { var __p = LangPack.T(CurrentCode, "ScanningState"); if (__p != null) return __p; }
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
            { var __p = LangPack.T(CurrentCode, "FolderOnlyNeedFolder"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Add and mount a folder before enabling folder-only scan";
                case AppLanguage.JaJp: return "「マウントフォルダのみ」を有効にする前にフォルダを追加してください";
                default: return "请先添加并挂载文件夹，再开启仅扫描挂载文件夹";
            }
        }
        public static string GlassToggle()
        {
            { var __p = LangPack.T(CurrentCode, "GlassToggle"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Liquid Glass";
                case AppLanguage.JaJp: return "リキッドガラス";
                default: return "液态玻璃";
            }
        }
        public static string GlassSub()
        {
            { var __p = LangPack.T(CurrentCode, "GlassSub"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Strong soft-focus backdrop + frosted translucent cards";
                case AppLanguage.JaJp: return "強い柔焦背景 + 半透明のすりガラスカード";
                default: return "强柔焦背景 + 半透明磨砂卡片";
            }
        }
        public static string WidgetAnimationRow()
        {
            { var __p = LangPack.T(CurrentCode, "WidgetAnimationRow"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Widget animation";
                case AppLanguage.JaJp: return "ウィジェットアニメーション";
                default: return "小组件动效";
            }
        }
        public static string WidgetAnimationSub()
        {
            { var __p = LangPack.T(CurrentCode, "WidgetAnimationSub"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Animate reel and disc in the home-screen widget while playing";
                case AppLanguage.JaJp: return "再生中にホーム画面のウィジェットのリールやレコードを動かす";
                default: return "播放时让桌面小组件的滚轮和唱片保持转动";
            }
        }
        public static string AutoAccent()
        {
            { var __p = LangPack.T(CurrentCode, "AutoAccent"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Accent from cover";
                case AppLanguage.JaJp: return "ジャケット配色";
                default: return "封面取色";
            }
        }
        public static string AutoAccentSub()
        {
            { var __p = LangPack.T(CurrentCode, "AutoAccentSub"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Drive accent color from the cover artwork";
                case AppLanguage.JaJp: return "ジャケットの主色でアクセントカラーを決定";
                default: return "用封面主色驱动强调色";
            }
        }
        public static string ThemeRow()
        {
            { var __p = LangPack.T(CurrentCode, "ThemeRow"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Theme";
                case AppLanguage.JaJp: return "テーマ";
                default: return "主题";
            }
        }
        public static string ThemeSystem()
        {
            { var __p = LangPack.T(CurrentCode, "ThemeSystem"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "System";
                case AppLanguage.JaJp: return "システム";
                default: return "跟随系统";
            }
        }
        public static string ThemeLight()
        {
            { var __p = LangPack.T(CurrentCode, "ThemeLight"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Light";
                case AppLanguage.JaJp: return "ライト";
                default: return "浅色";
            }
        }
        public static string ThemeDark()
        {
            { var __p = LangPack.T(CurrentCode, "ThemeDark"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Dark";
                case AppLanguage.JaJp: return "ダーク";
                default: return "深色";
            }
        }
        public static string PlayModeRow()
        {
            { var __p = LangPack.T(CurrentCode, "PlayModeRow"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Play mode";
                case AppLanguage.JaJp: return "再生モード";
                default: return "播放模式";
            }
        }
        public static string ModeRepeatAll()
        {
            { var __p = LangPack.T(CurrentCode, "ModeRepeatAll"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Repeat all";
                case AppLanguage.JaJp: return "リピート";
                default: return "顺序循环";
            }
        }
        public static string ModeRepeatOne()
        {
            { var __p = LangPack.T(CurrentCode, "ModeRepeatOne"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Repeat one";
                case AppLanguage.JaJp: return "1曲リピート";
                default: return "单曲循环";
            }
        }
        public static string ModeShuffle()
        {
            { var __p = LangPack.T(CurrentCode, "ModeShuffle"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Shuffle";
                case AppLanguage.JaJp: return "シャッフル";
                default: return "随机播放";
            }
        }
        public static string LanguageRow()
        {
            { var __p = LangPack.T(CurrentCode, "LanguageRow"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Language";
                case AppLanguage.JaJp: return "言語";
                default: return "语言";
            }
        }
        public static string CloseButton()
        {
            { var __p = LangPack.T(CurrentCode, "CloseButton"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Close";
                case AppLanguage.JaJp: return "閉じる";
                default: return "关闭";
            }
        }
        public static string AboutUrlLabel()
        {
            { var __p = LangPack.T(CurrentCode, "AboutUrlLabel"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Project address";
                case AppLanguage.JaJp: return "プロジェクトURL";
                default: return "项目地址";
            }
        }
        public static string AboutEntry()
        {
            { var __p = LangPack.T(CurrentCode, "AboutEntry"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "About this app";
                case AppLanguage.JaJp: return "このアプリについて";
                default: return "关于本应用";
            }
        }
        public static string AboutEntrySub()
        {
            { var __p = LangPack.T(CurrentCode, "AboutEntrySub"); if (__p != null) return __p; }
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
            { var __p = LangPack.T(CurrentCode, "AboutPermissions"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Permissions: read audio files to scan your library; notifications for background playback and media controls; foreground service, wake lock and battery-optimization exemption keep playback running in the background. Required permissions may be updated as development continues.";
                case AppLanguage.JaJp: return "権限：音楽ライブラリを読み取るためにオーディオを読み込みます。通知はバックグラウンド再生とメディア制御に使用します。フォアグラウンドサービス、ウェイクロック、電池最適化の除外はバックグラウンド再生を維持するために使用します。今後の開発に合わせて必要な権限は更新されます。";
                default: return "权限说明：读取音频用于扫描本机曲库；通知权限用于后台播放与媒体控制；前台服务、唤醒锁与电池优化权限用于保持后台播放。所需权限会随后续开发实时更新。";
            }
        }
        public static string AboutDynamic(AboutDynamicInfo info)
        {
            string L(string zh, string en, string ja) =>
                Current == AppLanguage.EnUs ? en : Current == AppLanguage.JaJp ? ja : zh;
            bool android13Plus = info.SdkInt >= 33;
            bool android7 = info.SdkInt <= 25;
            bool monet = info.SdkInt >= 31;
            string audioPerm = android13Plus ? "READ_MEDIA_AUDIO" : "READ_EXTERNAL_STORAGE";
            string audioState = info.AudioPermissionGranted
                ? L("已授权", "granted", "許可済み")
                : L("未授权", "not granted", "未許可");
            string notifyState;
            if (android13Plus)
            {
                notifyState = info.NotificationsEnabled
                    ? L("已开启", "enabled", "有効")
                    : L("未开启", "disabled", "無効");
            }
            else
            {
                notifyState = L("由系统管理（无需运行时通知权限）", "managed by system (no runtime notification permission needed)", "システム管理（通知権限の実行時許可は不要）");
            }
            string batteryState = info.BatteryOptimizationIgnored
                ? L("已豁免", "exempt", "除外済み")
                : L("未豁免", "not exempt", "未除外");
            string compat = android7
                ? L("Android 7 兼容层已启用（旧式服务、通知与存储权限兜底）",
                    "Android 7 compatibility layer active (legacy service, notification and storage permission fallbacks)",
                    "Android 7 互換レイヤー有効（旧式サービス・通知・ストレージ権限のフォールバック）")
                : L("Android 8+ 前台服务与通知策略",
                    "Android 8+ foreground service and notification policy",
                    "Android 8+ のフォアグラウンドサービスと通知ポリシー");
            string theme = info.FollowSystemTheme
                ? L("跟随系统", "follow system", "システム連動") + " (" +
                  (info.IsDark ? L("深色", "dark", "ダーク") : L("浅色", "light", "ライト")) + ")"
                : (info.IsDark ? L("深色", "dark", "ダーク") : L("浅色", "light", "ライト"));
            string accentMode = monet
                ? L("Android 12+ Monet 取色", "Android 12+ Monet colors", "Android 12+ Monet 色")
                : L("本地低对比度取色", "local low-contrast colors", "ローカル低コントラスト配色");
            string font = info.CustomFontActive
                ? L("自定义字体", "custom font", "カスタムフォント") + " (" +
                  (string.IsNullOrWhiteSpace(info.CustomFontName) ? L("已启用", "enabled", "有効") : info.CustomFontName) + ")"
                : L("系统默认", "system default", "システム標準");
            string onOff(bool value) => value ? L("开启", "on", "オン") : L("关闭", "off", "オフ");
            string shownHidden(bool value) => value ? L("隐藏", "hidden", "非表示") : L("显示", "shown", "表示");
            var sb = new StringBuilder();
            sb.AppendLine(L("实时状态与功能补充：", "Live status and feature notes:", "リアルタイム状態と機能補足："));
            sb.AppendLine(L("权限与后台：", "Permissions & background: ", "権限とバックグラウンド：")
                + L("音频读取(", "Audio read (", "オーディオ読み取り（")
                + audioPerm
                + L(") ", ") ", "）は")
                + audioState
                + L("；通知(", "; notifications (", "；通知（")
                + (android13Plus ? "POST_NOTIFICATIONS" : L("系统通知", "system notifications", "システム通知"))
                + L(") ", ") ", "）は")
                + notifyState
                + L("；电池优化", "; battery optimization ", "；電池最適化は")
                + batteryState
                + L("。", ".", "。"));
            sb.AppendLine(L("播放链路：", "Playback pipeline: ", "再生経路：")
                + L("三段式 Codec 流水线优先；不支持时回退双 MediaPlayer Gapless；",
                    "three-stage codec pipeline first; unsupported formats fall back to dual MediaPlayer gapless; ",
                    "3段コーデックパイプライン優先；非対応時はデュアル MediaPlayer Gapless にフォールバック；")
                + compat
                + L("。", ".", "。"));
            sb.AppendLine(L("曲库与外观：", "Library & appearance: ", "ライブラリと外観：")
                + L("已载入 ", "", "")
                + info.TrackCount.ToString()
                + L(" 首，挂载 ", " tracks loaded, ", " 曲を読み込み、")
                + info.MountedFolderCount.ToString()
                + L(" 个目录；文件夹模式", " folders mounted; folder-only mode ", " フォルダを登録；フォルダのみモード")
                + onOff(info.FolderModeOnly)
                + L("；舞台：", "; stage: ", "；ステージ：")
                + ThemeModeName(info.ThemeMode)
                + L("；主题：", "; theme: ", "；テーマ：")
                + theme
                + L("；液态玻璃", "; liquid glass ", "；リキッドグラス")
                + onOff(info.GlassEnabled)
                + L("；自动取色", "; auto accent ", "；自動色取得")
                + onOff(info.AutoCoverAccent)
                + (info.AutoCoverAccent ? " (" + accentMode + ")" : string.Empty)
                + L("；状态栏", "; status bar ", "；ステータスバー")
                + shownHidden(info.HideStatusBar)
                + L("；字体：", "; font: ", "；フォント：")
                + font
                + L("。", ".", "。"));
            sb.AppendLine(L("功能状态：", "Features: ", "機能：")
                + L("无痕模式", "incognito mode ", "シークレットモード")
                + onOff(info.Incognito)
                + (info.Incognito
                    ? L("（不记录最近播放与猜你喜欢）", " (recent plays and Guess You Like are not recorded)", "（最近再生とおすすめは記録されません）")
                    : string.Empty)
                + L("；手势操作", "; swipe actions ", "；スワイプ操作")
                + onOff(info.GestureEnabled)
                + L("（已绑定 ", " (", "（")
                + info.GestureBindings.ToString()
                + L("/4 个方向）；最近播放上限 ", "/4 directions bound); recent limit ", "/4 方向を設定）；最近再生の上限 ")
                + info.RecentLimit.ToString()
                + L(" 首；", " tracks; ", " 曲；")
                + GuessYouLike()
                + L("上限 ", " limit ", "の上限 ")
                + info.GuessLimit.ToString()
                + L(" 首；歌单导入导出 v1 + SHA-256 校验可用。",
                    " tracks; playlist export/import v1 + SHA-256 verification available.",
                    " 曲；プレイリスト入出力 v1 + SHA-256 検証が利用可能。"));
            var notes = new List<string>();
            if (!info.AudioPermissionGranted)
                notes.Add(L("提示：音频读取权限未授权，扫描本机音乐前请在系统设置中授予；已挂载的 SAF 目录仍可读取。",
                    "Note: audio read permission is not granted; grant it in system settings before scanning local music. Mounted SAF folders remain readable.",
                    "ヒント：オーディオ読み取り権限が未許可です。ローカル音楽をスキャンする前にシステム設定で許可してください。登録済みの SAF フォルダは引き続き読み取れます。"));
            if (android13Plus && !info.NotificationsEnabled)
                notes.Add(L("提示：通知权限未开启，后台播放通知与媒体控制可能受限。",
                    "Note: notification permission is disabled; background playback notifications and media controls may be limited.",
                    "ヒント：通知権限が無効です。バックグラウンド再生の通知とメディア操作が制限される場合があります。"));
            if (!info.BatteryOptimizationIgnored)
                notes.Add(L("提示：电池优化未豁免，部分系统可能限制后台保活。",
                    "Note: battery optimization is not exempted; some systems may limit background keep-alive.",
                    "ヒント：電池最適化が未除外です。一部のシステムではバックグラウンド維持が制限される場合があります。"));
            if (info.GestureEnabled && info.GestureBindings == 0)
                notes.Add(L("提示：手势操作已开启，但四个方向均未绑定。",
                    "Note: swipe actions are enabled, but all four directions are unbound.",
                    "ヒント：スワイプ操作は有効ですが、4 方向すべて未設定です。"));
            foreach (string note in notes) sb.AppendLine(note);
            return sb.ToString().TrimEnd();
        }
        public static string AboutCopyright()
        {
            { var __p = LangPack.T(CurrentCode, "AboutCopyright"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Copyright © 小猪TV🐖. This app is open-source software written in pure C#. If you like it, please support me on GitHub.";
                case AppLanguage.JaJp: return "© 小猪TV🐖 開発者 全著作権所有。本アプリは純 C# で開発されたオープンソースソフトウェアです。気に入りましたら、GitHub での支援をお願いします。";
                default: return "开发者「小猪TV🐖」版权所有。本 App 为纯 C# 语言开发的开源软件，如果你喜欢，欢迎在 GitHub 打赏支持我。";
            }
        }
        public static string ExportLogsButton()
        {
            { var __p = LangPack.T(CurrentCode, "ExportLogsButton"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Export diagnostic logs";
                case AppLanguage.JaJp: return "診断ログを書き出す";
                default: return "导出诊断日志";
            }
        }
        public static string LogsExported()
        {
            { var __p = LangPack.T(CurrentCode, "LogsExported"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Logs saved to the selected folder";
                case AppLanguage.JaJp: return "ログを選択したフォルダに保存しました";
                default: return "日志已保存到所选文件夹";
            }
        }
        public static string LogsExportFailed()
        {
            { var __p = LangPack.T(CurrentCode, "LogsExportFailed"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Failed to save logs";
                case AppLanguage.JaJp: return "ログの保存に失敗しました";
                default: return "日志保存失败";
            }
        }
        public static string LibraryTitleFavorites()
        {
            { var __p = LangPack.T(CurrentCode, "LibraryTitleFavorites"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Favorites";
                case AppLanguage.JaJp: return "お気に入り";
                default: return "我喜欢的";
            }
        }
        public static string LibraryTitleHires()
        {
            { var __p = LangPack.T(CurrentCode, "LibraryTitleHires"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Hi-Res";
                case AppLanguage.JaJp: return "ハイレゾ";
                default: return "高解析度";
            }
        }
        public static string SortLabel()
        {
            { var __p = LangPack.T(CurrentCode, "SortLabel"); if (__p != null) return __p; }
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
            { var __p = LangPack.T(CurrentCode, "SortDuration"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Duration";
                case AppLanguage.JaJp: return "長さ";
                default: return "时长";
            }
        }
        public static string SortYear()
        {
            { var __p = LangPack.T(CurrentCode, "SortYear"); if (__p != null) return __p; }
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
            { var __p = LangPack.T(CurrentCode, "EmptyFavorites"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "No favorite tracks yet\nTap the star on the player to add one";
                case AppLanguage.JaJp: return "お気に入りはまだありません\nプレイヤーの星アイコンで追加できます";
                default: return "还没有收藏的曲目\n在播放界面点星标即可加入";
            }
        }
        public static string EmptyHires()
        {
            { var __p = LangPack.T(CurrentCode, "EmptyHires"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "No Hi-Res tracks found\n(lossless files ≥88.2kHz or ≥24bit)";
                case AppLanguage.JaJp: return "ハイレゾ曲が見つかりません\n（≥88.2kHz または ≥24bit のロスレス）";
                default: return "没有检测到高解析度曲目\n（需 ≥88.2kHz 或 ≥24bit 的无损文件）";
            }
        }
        public static string NotPlaying()
        {
            { var __p = LangPack.T(CurrentCode, "NotPlaying"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Not playing";
                case AppLanguage.JaJp: return "再生中ではありません";
                default: return "未在播放";
            }
        }
        public static string NotificationPlaying()
        {
            { var __p = LangPack.T(CurrentCode, "NotificationPlaying"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Playing in background";
                case AppLanguage.JaJp: return "バックグラウンドで再生中";
                default: return "正在后台播放";
            }
        }
        public static string ActionPrev()
        {
            { var __p = LangPack.T(CurrentCode, "ActionPrev"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Previous";
                case AppLanguage.JaJp: return "前の曲";
                default: return "上一曲";
            }
        }
        public static string ActionToggle()
        {
            { var __p = LangPack.T(CurrentCode, "ActionToggle"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Play/Pause";
                case AppLanguage.JaJp: return "再生/一時停止";
                default: return "播放/暂停";
            }
        }
        public static string ActionNext()
        {
            { var __p = LangPack.T(CurrentCode, "ActionNext"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Next";
                case AppLanguage.JaJp: return "次の曲";
                default: return "下一曲";
            }
        }
        public static string NotificationChannelName()
        {
            { var __p = LangPack.T(CurrentCode, "NotificationChannelName"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Playback";
                case AppLanguage.JaJp: return "再生コントロール";
                default: return "播放控制";
            }
        }
        public static string NotificationChannelDesc()
        {
            { var __p = LangPack.T(CurrentCode, "NotificationChannelDesc"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Keeps playback running in the background";
                case AppLanguage.JaJp: return "バックグラウンド再生を維持します";
                default: return "后台播放时保持曲目继续播放";
            }
        }
        public static string ActionPlay()
        {
            { var __p = LangPack.T(CurrentCode, "ActionPlay"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Play";
                case AppLanguage.JaJp: return "再生";
                default: return "播放";
            }
        }
        public static string ActionPause()
        {
            { var __p = LangPack.T(CurrentCode, "ActionPause"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Pause";
                case AppLanguage.JaJp: return "一時停止";
                default: return "暂停";
            }
        }
        public static string ActionStop()
        {
            { var __p = LangPack.T(CurrentCode, "ActionStop"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Stop";
                case AppLanguage.JaJp: return "停止";
                default: return "停止";
            }
        }
        public static string PlaylistsTitle()
        {
            { var __p = LangPack.T(CurrentCode, "PlaylistsTitle"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Playlists";
                case AppLanguage.JaJp: return "プレイリスト";
                default: return "歌单";
            }
        }
        public static string AlbumsTitle()
        {
            { var __p = LangPack.T(CurrentCode, "AlbumsTitle"); if (__p != null) return __p; }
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
            { var __p = LangPack.T(CurrentCode, "AddTracks"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Add tracks";
                case AppLanguage.JaJp: return "曲を追加";
                default: return "添加曲目";
            }
        }
        public static string PlaylistNameDuplicate()
        {
            { var __p = LangPack.T(CurrentCode, "PlaylistNameDuplicate"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Playlist name already exists";
                case AppLanguage.JaJp: return "同じ名前のプレイリストが既にあります";
                default: return "已存在同名歌单";
            }
        }
        public static string SortCreated()
        {
            { var __p = LangPack.T(CurrentCode, "SortCreated"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Created";
                case AppLanguage.JaJp: return "作成日";
                default: return "创建时间";
            }
        }
        public static string SortTrackCount()
        {
            { var __p = LangPack.T(CurrentCode, "SortTrackCount"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Tracks";
                case AppLanguage.JaJp: return "曲数";
                default: return "曲目数";
            }
        }
        public static string NewPlaylist()
        {
            { var __p = LangPack.T(CurrentCode, "NewPlaylist"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "New playlist";
                case AppLanguage.JaJp: return "新規プレイリスト";
                default: return "新建歌单";
            }
        }
        public static string RenamePlaylist()
        {
            { var __p = LangPack.T(CurrentCode, "RenamePlaylist"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Rename";
                case AppLanguage.JaJp: return "名前変更";
                default: return "重命名";
            }
        }
        public static string DeletePlaylist()
        {
            { var __p = LangPack.T(CurrentCode, "DeletePlaylist"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Delete";
                case AppLanguage.JaJp: return "削除";
                default: return "删除";
            }
        }
        public static string AddToPlaylist()
        {
            { var __p = LangPack.T(CurrentCode, "AddToPlaylist"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Add to playlist";
                case AppLanguage.JaJp: return "プレイリストに追加";
                default: return "加入歌单";
            }
        }
        public static string PlaylistNameHint()
        {
            { var __p = LangPack.T(CurrentCode, "PlaylistNameHint"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Playlist name";
                case AppLanguage.JaJp: return "プレイリスト名";
                default: return "歌单名称";
            }
        }
        public static string EmptyPlaylists()
        {
            { var __p = LangPack.T(CurrentCode, "EmptyPlaylists"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "No playlists yet\nCreate one from all music";
                case AppLanguage.JaJp: return "プレイリストはまだありません\nすべての曲から作成できます";
                default: return "还没有自定义歌单\n从全部音乐中选择曲目创建";
            }
        }
        public static string EmptyPlaylistTracks()
        {
            { var __p = LangPack.T(CurrentCode, "EmptyPlaylistTracks"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "No tracks in this playlist\nAdd from all music";
                case AppLanguage.JaJp: return "このプレイリストに曲がありません\nすべての曲から追加できます";
                default: return "这个歌单里还没有曲目\n从全部音乐中加入";
            }
        }
        public static string EmptyAlbums()
        {
            { var __p = LangPack.T(CurrentCode, "EmptyAlbums"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "No albums found";
                case AppLanguage.JaJp: return "アルバムが見つかりません";
                default: return "没有找到专辑";
            }
        }
        public static string UnknownAlbum()
        {
            { var __p = LangPack.T(CurrentCode, "UnknownAlbum"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Unknown Album";
                case AppLanguage.JaJp: return "不明なアルバム";
                default: return "未知专辑";
            }
        }
        public static string DeletePlaylistConfirm()
        {
            { var __p = LangPack.T(CurrentCode, "DeletePlaylistConfirm"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Delete this playlist?";
                case AppLanguage.JaJp: return "このプレイリストを削除しますか？";
                default: return "确定删除这个歌单吗？";
            }
        }
        public static string RemoveFromPlaylist()
        {
            { var __p = LangPack.T(CurrentCode, "RemoveFromPlaylist"); if (__p != null) return __p; }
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
        public static string AlbumDiscHeader(int disc)
        {
            int d = disc > 0 ? disc : 1;
            switch (Current)
            {
                case AppLanguage.EnUs: return $"Disc {d}";
                case AppLanguage.JaJp: return $"ディスク {d}";
                default: return $"碟 {d}";
            }
        }
        public static string AlbumTrackTitle(int disc, int track, string title, bool multiDisc)
        {
            string trackText = track > 0 ? track.ToString("00") : string.Empty;
            if (multiDisc && disc > 1)
            {
                string discLabel = Current switch
                {
                    AppLanguage.EnUs => "Disc",
                    AppLanguage.JaJp => "ディスク",
                    _ => "碟"
                };
                string prefix = string.IsNullOrEmpty(trackText)
                    ? $"{discLabel} {disc}"
                    : $"{discLabel} {disc} · {trackText}";
                return string.IsNullOrWhiteSpace(title) ? prefix : $"{prefix}  {title}";
            }
            if (!string.IsNullOrEmpty(trackText)) return $"{trackText}  {title}";
            return title ?? string.Empty;
        }
        public static string LibraryTitleAll()
        {
            { var __p = LangPack.T(CurrentCode, "LibraryTitleAll"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "All";
                case AppLanguage.JaJp: return "すべて";
                default: return "全部";
            }
        }
        public static string EmptyAll()
        {
            { var __p = LangPack.T(CurrentCode, "EmptyAll"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "No tracks yet\nPick a music folder in Settings";
                case AppLanguage.JaJp: return "曲がありません\n設定から音楽フォルダーを選択してください";
                default: return "曲库还是空的\n到设置里选一个音乐目录";
            }
        }
        public static string BatteryRow()
        {
            { var __p = LangPack.T(CurrentCode, "BatteryRow"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Background playback";
                case AppLanguage.JaJp: return "バックグラウンド再生";
                default: return "后台播放保活";
            }
        }
        public static string BatterySub()
        {
            { var __p = LangPack.T(CurrentCode, "BatterySub"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Allow the system to keep audio running after the screen locks";
                case AppLanguage.JaJp: return "画面ロック後も音声を止めないよう許可します";
                default: return "熄屏/切后台不中断：把本应用加入省电白名单";
            }
        }
        public static string BatteryOpen()
        {
            { var __p = LangPack.T(CurrentCode, "BatteryOpen"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Open";
                case AppLanguage.JaJp: return "開く";
                default: return "去设置";
            }
        }
        public static string SearchHint()
        {
            { var __p = LangPack.T(CurrentCode, "SearchHint"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Search title / artist / album";
                case AppLanguage.JaJp: return "曲名・アーティスト・アルバムを検索";
                default: return "搜索歌曲 / 艺人 / 专辑";
            }
        }
        public static string SearchHistoryLabel()
        {
            { var __p = LangPack.T(CurrentCode, "SearchHistoryLabel"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Recent";
                case AppLanguage.JaJp: return "検索履歴";
                default: return "搜索历史";
            }
        }
        public static string SearchClearHistory()
        {
            { var __p = LangPack.T(CurrentCode, "SearchClearHistory"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Clear";
                case AppLanguage.JaJp: return "消去";
                default: return "清空";
            }
        }
        public static string SearchNoResult()
        {
            { var __p = LangPack.T(CurrentCode, "SearchNoResult"); if (__p != null) return __p; }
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
            { var __p = LangPack.T(CurrentCode, "ModeCycleAction"); if (__p != null) return __p; }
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
            { var __p = LangPack.T(CurrentCode, "FolderOnlyRow"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Only mounted folders";
                case AppLanguage.JaJp: return "マウントフォルダのみ";
                default: return "仅扫描挂载文件夹";
            }
        }
        public static string FolderOnlySub()
        {
            { var __p = LangPack.T(CurrentCode, "FolderOnlySub"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Skip system media store; scan only the folders below";
                case AppLanguage.JaJp: return "システムのメディアライブラリをスキップし、下記フォルダのみスキャン";
                default: return "跳过系统媒体库，只扫描下方挂载的文件夹";
            }
        }
        public static string AddFolder()
        {
            { var __p = LangPack.T(CurrentCode, "AddFolder"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Add folder";
                case AppLanguage.JaJp: return "フォルダ追加";
                default: return "添加文件夹";
            }
        }
        public static string RemoveFolder()
        {
            { var __p = LangPack.T(CurrentCode, "RemoveFolder"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Remove";
                case AppLanguage.JaJp: return "削除";
                default: return "移除";
            }
        }
        public static string FolderEmpty()
        {
            { var __p = LangPack.T(CurrentCode, "FolderEmpty"); if (__p != null) return __p; }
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
            { var __p = LangPack.T(CurrentCode, "SleepRow"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Sleep timer";
                case AppLanguage.JaJp: return "スリープタイマー";
                default: return "睡眠定时器";
            }
        }
        public static string SleepSub()
        {
            { var __p = LangPack.T(CurrentCode, "SleepSub"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Pause playback after the chosen duration";
                case AppLanguage.JaJp: return "指定時間で再生を一時停止します";
                default: return "到点后暂停当前播放";
            }
        }
        public static string Sleep15()
        {
            { var __p = LangPack.T(CurrentCode, "Sleep15"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "15 min";
                case AppLanguage.JaJp: return "15 分";
                default: return "15 分钟";
            }
        }
        public static string Sleep30()
        {
            { var __p = LangPack.T(CurrentCode, "Sleep30"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "30 min";
                case AppLanguage.JaJp: return "30 分";
                default: return "30 分钟";
            }
        }
        public static string SleepCustom()
        {
            { var __p = LangPack.T(CurrentCode, "SleepCustom"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Custom";
                case AppLanguage.JaJp: return "カスタム";
                default: return "自定义";
            }
        }
        public static string SleepOff()
        {
            { var __p = LangPack.T(CurrentCode, "SleepOff"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Off";
                case AppLanguage.JaJp: return "オフ";
                default: return "关闭";
            }
        }
        public static string Cancel()
        {
            { var __p = LangPack.T(CurrentCode, "Cancel"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Cancel";
                case AppLanguage.JaJp: return "キャンセル";
                default: return "取消";
            }
        }
        public static string SleepOffState()
        {
            { var __p = LangPack.T(CurrentCode, "SleepOffState"); if (__p != null) return __p; }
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
            { var __p = LangPack.T(CurrentCode, "SleepCustomTitle"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Custom minutes";
                case AppLanguage.JaJp: return "カスタム分数";
                default: return "自定义分钟数";
            }
        }
        public static string SleepCustomHint()
        {
            { var __p = LangPack.T(CurrentCode, "SleepCustomHint"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "1 – 600 minutes";
                case AppLanguage.JaJp: return "1 – 600 分";
                default: return "1 – 600 分钟";
            }
        }
        public static string SleepCustomBad()
        {
            { var __p = LangPack.T(CurrentCode, "SleepCustomBad"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Enter a number between 1 and 600";
                case AppLanguage.JaJp: return "1 〜 600 の数値を入力してください";
                default: return "请输入 1 到 600 之间的数字";
            }
        }
        public static string SoundEffectsOption()
        {
            { var __p = LangPack.T(CurrentCode, "SoundEffectsOption"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Sound effects";
                case AppLanguage.JaJp: return "サウンド効果";
                default: return "音效选项";
            }
        }
        public static string SoundEffectsSub()
        {
            { var __p = LangPack.T(CurrentCode, "SoundEffectsSub"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Open the system audio effects settings";
                case AppLanguage.JaJp: return "システムのサウンド効果設定を開く";
                default: return "调用系统音效设置界面";
            }
        }
        public static string SoundEffectsUnavailable()
        {
            { var __p = LangPack.T(CurrentCode, "SoundEffectsUnavailable"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Unable to open system sound effects settings";
                case AppLanguage.JaJp: return "システムのサウンド効果設定を開けません";
                default: return "无法打开系统音效设置";
            }
        }
        public static string LibraryTitleRecent()
        {
            { var __p = LangPack.T(CurrentCode, "LibraryTitleRecent"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Recent";
                case AppLanguage.JaJp: return "最近再生";
                default: return "最近播放";
            }
        }
        public static string RecentClear()
        {
            { var __p = LangPack.T(CurrentCode, "RecentClear"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Clear recent";
                case AppLanguage.JaJp: return "最近再生を消去";
                default: return "清空最近播放";
            }
        }
        public static string EmptyRecent()
        {
            { var __p = LangPack.T(CurrentCode, "EmptyRecent"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "No recent plays yet";
                case AppLanguage.JaJp: return "最近再生した曲はありません";
                default: return "还没有最近播放记录";
            }
        }
        public static string EmptyRecentIncognito()
        {
            { var __p = LangPack.T(CurrentCode, "EmptyRecentIncognito"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Incognito mode is on\nListening history is not recorded";
                case AppLanguage.JaJp: return "シークレットモード中\n再生履歴は記録されません";
                default: return "当前为无痕模式\n不会记录最近播放";
            }
        }
        public static string SectionListening()
        {
            { var __p = LangPack.T(CurrentCode, "SectionListening"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Listening history";
                case AppLanguage.JaJp: return "再生履歴";
                default: return "听歌记录";
            }
        }
        public static string IncognitoRow()
        {
            { var __p = LangPack.T(CurrentCode, "IncognitoRow"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Incognito mode";
                case AppLanguage.JaJp: return "シークレットモード";
                default: return "无痕模式";
            }
        }
        public static string IncognitoSub()
        {
            { var __p = LangPack.T(CurrentCode, "IncognitoSub"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Do not record recent plays or Guess You Like; clears existing listening history";
                case AppLanguage.JaJp: return "最近再生とおすすめを記録せず、既存の再生履歴を消去します";
                default: return "不记录最近播放和猜你喜欢，并清空已有听歌记录";
            }
        }
        public static string IncognitoOnToast()
        {
            { var __p = LangPack.T(CurrentCode, "IncognitoOnToast"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Incognito mode on — listening history cleared";
                case AppLanguage.JaJp: return "シークレットモードを有効にし、再生履歴を消去しました";
                default: return "已开启无痕模式，听歌记录已清空";
            }
        }
        public static string RecentLimitRow()
        {
            { var __p = LangPack.T(CurrentCode, "RecentLimitRow"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Recent play limit";
                case AppLanguage.JaJp: return "最近再生の保存件数";
                default: return "最近播放数量";
            }
        }
        public static string GuessLimitRow()
        {
            { var __p = LangPack.T(CurrentCode, "GuessLimitRow"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Guess You Like limit";
                case AppLanguage.JaJp: return "おすすめの保存件数";
                default: return "猜你喜欢数量";
            }
        }
        public static string LimitValue(int count)
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return $"{count} tracks";
                case AppLanguage.JaJp: return $"{count} 曲";
                default: return $"{count} 首";
            }
        }
        public static string LimitSetButton()
        {
            { var __p = LangPack.T(CurrentCode, "LimitSetButton"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Set";
                case AppLanguage.JaJp: return "設定";
                default: return "设置";
            }
        }
        public static string RecentLimitTitle()
        {
            { var __p = LangPack.T(CurrentCode, "RecentLimitTitle"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Number of recent plays to keep";
                case AppLanguage.JaJp: return "最近再生の保存件数";
                default: return "最近播放保留数量";
            }
        }
        public static string GuessLimitTitle()
        {
            { var __p = LangPack.T(CurrentCode, "GuessLimitTitle"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Number of Guess You Like tracks to keep";
                case AppLanguage.JaJp: return "おすすめの保存件数";
                default: return "猜你喜欢保留数量";
            }
        }
        public static string LimitBad()
        {
            { var __p = LangPack.T(CurrentCode, "LimitBad"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Enter an integer greater than 0";
                case AppLanguage.JaJp: return "1 以上の整数を入力してください";
                default: return "请输入大于 0 的整数";
            }
        }
        public static string GuessYouLike()
        {
            { var __p = LangPack.T(CurrentCode, "GuessYouLike"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Guess You Like";
                case AppLanguage.JaJp: return "おすすめ";
                default: return "猜你喜欢";
            }
        }
        public static string ClearGuess()
        {
            { var __p = LangPack.T(CurrentCode, "ClearGuess"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Clear";
                case AppLanguage.JaJp: return "消去";
                default: return "清空";
            }
        }
        public static string ClearGuessConfirm()
        {
            { var __p = LangPack.T(CurrentCode, "ClearGuessConfirm"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Clear Guess You Like? This resets listening time statistics.";
                case AppLanguage.JaJp: return "おすすめを消去しますか？再生時間の統計もリセットされます。";
                default: return "确定清空猜你喜欢吗？会同时重置播放时长统计。";
            }
        }
        public static string EmptyGuessTracks()
        {
            { var __p = LangPack.T(CurrentCode, "EmptyGuessTracks"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "No listening time data yet\nPlay some music to build recommendations";
                case AppLanguage.JaJp: return "再生時間のデータがまだありません\n曲を再生するとおすすめが作成されます";
                default: return "还没有足够的播放时长记录\n多听几首后会生成猜你喜欢";
            }
        }
        public static string StoragePermissionTitle()
        {
            { var __p = LangPack.T(CurrentCode, "StoragePermissionTitle"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Storage permission needed";
                case AppLanguage.JaJp: return "ストレージ権限が必要です";
                default: return "需要存储权限";
            }
        }
        public static string StoragePermissionMessage()
        {
            { var __p = LangPack.T(CurrentCode, "StoragePermissionMessage"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Storage access was not granted, so the local music library cannot be scanned. You can enable it manually on the app details page.";
                case AppLanguage.JaJp: return "ストレージ権限が許可されていないため、端末の音楽をスキャンできません。アプリ情報画面で手動で有効にしてください。";
                default: return "未授予存储权限，无法扫描本机音乐。可以到应用详情页手动开启。";
            }
        }
        public static string StoragePermissionGoSettings()
        {
            { var __p = LangPack.T(CurrentCode, "StoragePermissionGoSettings"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Open app details";
                case AppLanguage.JaJp: return "アプリ情報を開く";
                default: return "去应用详情页";
            }
        }
        public static string HideStatusBarRow()
        {
            { var __p = LangPack.T(CurrentCode, "HideStatusBarRow"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Hide status bar";
                case AppLanguage.JaJp: return "ステータスバーを隠す";
                default: return "隐藏状态栏";
            }
        }
        public static string HideStatusBarSub()
        {
            { var __p = LangPack.T(CurrentCode, "HideStatusBarSub"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Full-screen display with the system status bar hidden";
                case AppLanguage.JaJp: return "システムのステータスバーを隠して全画面表示します";
                default: return "隐藏系统状态栏，内容全屏显示";
            }
        }
        public static string FontRow()
        {
            { var __p = LangPack.T(CurrentCode, "FontRow"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Custom font";
                case AppLanguage.JaJp: return "カスタムフォント";
                default: return "自定义字体";
            }
        }
        public static string FontCurrentSystem()
        {
            { var __p = LangPack.T(CurrentCode, "FontCurrentSystem"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Current: System default";
                case AppLanguage.JaJp: return "現在：システムデフォルト";
                default: return "当前：系统默认";
            }
        }
        public static string FontCurrent(string name)
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Current: " + name;
                case AppLanguage.JaJp: return "現在：" + name;
                default: return "当前：" + name;
            }
        }
        public static string FontPick()
        {
            { var __p = LangPack.T(CurrentCode, "FontPick"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Choose font";
                case AppLanguage.JaJp: return "フォントを選択";
                default: return "选择字体";
            }
        }
        public static string FontReset()
        {
            { var __p = LangPack.T(CurrentCode, "FontReset"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Reset to system font";
                case AppLanguage.JaJp: return "システムフォントに戻す";
                default: return "恢复系统字体";
            }
        }
        public static string FontInvalid()
        {
            { var __p = LangPack.T(CurrentCode, "FontInvalid"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Invalid or unreadable font file";
                case AppLanguage.JaJp: return "フォントファイルが無効か読み取れません";
                default: return "字体文件无效或无法读取";
            }
        }
        public static string FontTooLarge()
        {
            { var __p = LangPack.T(CurrentCode, "FontTooLarge"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Font file is too large";
                case AppLanguage.JaJp: return "フォントファイルが大きすぎます";
                default: return "字体文件过大";
            }
        }
        public static string FontPickFailed()
        {
            { var __p = LangPack.T(CurrentCode, "FontPickFailed"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Unable to open file picker";
                case AppLanguage.JaJp: return "ファイル選択を開けません";
                default: return "无法打开文件选择器";
            }
        }
        public static string FontApplied()
        {
            { var __p = LangPack.T(CurrentCode, "FontApplied"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Font applied";
                case AppLanguage.JaJp: return "フォントを適用しました";
                default: return "字体已应用";
            }
        }
        public static string FontResetDone()
        {
            { var __p = LangPack.T(CurrentCode, "FontResetDone"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "System font restored";
                case AppLanguage.JaJp: return "システムフォントに戻しました";
                default: return "已恢复系统字体";
            }
        }
        public static string ExportPlaylist()
        {
            { var __p = LangPack.T(CurrentCode, "ExportPlaylist"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Export";
                case AppLanguage.JaJp: return "エクスポート";
                default: return "导出";
            }
        }
        public static string ImportPlaylist()
        {
            { var __p = LangPack.T(CurrentCode, "ImportPlaylist"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Import";
                case AppLanguage.JaJp: return "インポート";
                default: return "导入";
            }
        }
        public static string PlaylistExported()
        {
            { var __p = LangPack.T(CurrentCode, "PlaylistExported"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Playlist exported";
                case AppLanguage.JaJp: return "プレイリストをエクスポートしました";
                default: return "歌单已导出";
            }
        }
        public static string PlaylistExportFailed()
        {
            { var __p = LangPack.T(CurrentCode, "PlaylistExportFailed"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Export failed";
                case AppLanguage.JaJp: return "エクスポートに失敗しました";
                default: return "导出失败";
            }
        }
        public static string PlaylistImportResultTitle()
        {
            { var __p = LangPack.T(CurrentCode, "PlaylistImportResultTitle"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Import result";
                case AppLanguage.JaJp: return "インポート結果";
                default: return "导入结果";
            }
        }
        public static string PlaylistImportFormatError()
        {
            { var __p = LangPack.T(CurrentCode, "PlaylistImportFormatError"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Invalid file format: not a Skeuo playlist";
                case AppLanguage.JaJp: return "ファイル形式が無効です。Skeuo プレイリストではありません";
                default: return "文件格式无效，不是 Skeuo 歌单文件";
            }
        }
        public static string PlaylistImportTooLarge()
        {
            { var __p = LangPack.T(CurrentCode, "PlaylistImportTooLarge"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Playlist file is too large";
                case AppLanguage.JaJp: return "プレイリストファイルが大きすぎます";
                default: return "歌单文件过大";
            }
        }
        public static string PlaylistImportFailed()
        {
            { var __p = LangPack.T(CurrentCode, "PlaylistImportFailed"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Import failed";
                case AppLanguage.JaJp: return "インポートに失敗しました";
                default: return "导入失败";
            }
        }
        public static string PlaylistImportVerified()
        {
            { var __p = LangPack.T(CurrentCode, "PlaylistImportVerified"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Verified: file content is unchanged";
                case AppLanguage.JaJp: return "検証済み：ファイル内容は変更されていません";
                default: return "校验通过：文件内容未变更";
            }
        }
        public static string PlaylistImportChanged()
        {
            { var __p = LangPack.T(CurrentCode, "PlaylistImportChanged"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Content changed: rows were filtered against the local library";
                case AppLanguage.JaJp: return "内容が変更されています：ローカルライブラリで行ごとにフィルタしました";
                default: return "内容已变更：已按当前媒体库逐行过滤";
            }
        }
        public static string PlaylistImportStats(int imported, int skipped)
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return $"Imported {imported}, skipped {skipped} not found";
                case AppLanguage.JaJp: return $"{imported} 曲をインポート、見つからない {skipped} 曲をスキップ";
                default: return $"成功导入 {imported} 首，跳过 {skipped} 首未找到";
            }
        }
        public static string PlaylistImportNoTracks()
        {
            { var __p = LangPack.T(CurrentCode, "PlaylistImportNoTracks"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "No tracks matched the local library; no playlist was created";
                case AppLanguage.JaJp: return "ローカルに一致する曲がないため、プレイリストは作成されませんでした";
                default: return "没有匹配到本机歌曲，未创建歌单";
            }
        }
        public static string PlaylistImportSavedAs(string name)
        {
            switch (Current)
            {
                case AppLanguage.EnUs: return "Saved to playlist: " + name;
                case AppLanguage.JaJp: return "プレイリストに保存：" + name;
                default: return "已保存到歌单：" + name;
            }
        }
        public static string ImportedPlaylistDefaultName()
        {
            { var __p = LangPack.T(CurrentCode, "ImportedPlaylistDefaultName"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Imported Playlist";
                case AppLanguage.JaJp: return "インポートしたプレイリスト";
                default: return "导入的歌单";
            }
        }
        public static string GestureSwitchRow()
        {
            { var __p = LangPack.T(CurrentCode, "GestureSwitchRow"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Swipe actions";
                case AppLanguage.JaJp: return "スワイプ操作";
                default: return "手势操作";
            }
        }
        public static string GestureSwitchSub()
        {
            { var __p = LangPack.T(CurrentCode, "GestureSwitchSub"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Swipe on the player stage to run the action bound to that direction; all directions are unbound by default";
                case AppLanguage.JaJp: return "ステージ上をスワイプすると、その方向に割り当てた動作を実行します（初期状態はすべて未設定）";
                default: return "在播放器舞台区域滑动，执行对应方向绑定的动作；四个方向默认均未绑定";
            }
        }
        public static string GestureUp()
        {
            { var __p = LangPack.T(CurrentCode, "GestureUp"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Swipe up";
                case AppLanguage.JaJp: return "上スワイプ";
                default: return "上滑";
            }
        }
        public static string GestureDown()
        {
            { var __p = LangPack.T(CurrentCode, "GestureDown"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Swipe down";
                case AppLanguage.JaJp: return "下スワイプ";
                default: return "下滑";
            }
        }
        public static string GestureLeft()
        {
            { var __p = LangPack.T(CurrentCode, "GestureLeft"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Swipe left";
                case AppLanguage.JaJp: return "左スワイプ";
                default: return "左滑";
            }
        }
        public static string GestureRight()
        {
            { var __p = LangPack.T(CurrentCode, "GestureRight"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Swipe right";
                case AppLanguage.JaJp: return "右スワイプ";
                default: return "右滑";
            }
        }
        public static string GestureActionTitle()
        {
            { var __p = LangPack.T(CurrentCode, "GestureActionTitle"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Swipe action";
                case AppLanguage.JaJp: return "スワイプ動作";
                default: return "手势动作";
            }
        }
        public static string GestureActionNone()
        {
            { var __p = LangPack.T(CurrentCode, "GestureActionNone"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Unbound";
                case AppLanguage.JaJp: return "未設定";
                default: return "未绑定";
            }
        }
        public static string GestureActionPrevious()
        {
            { var __p = LangPack.T(CurrentCode, "GestureActionPrevious"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Previous track";
                case AppLanguage.JaJp: return "前の曲";
                default: return "上一曲";
            }
        }
        public static string GestureActionNext()
        {
            { var __p = LangPack.T(CurrentCode, "GestureActionNext"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Next track";
                case AppLanguage.JaJp: return "次の曲";
                default: return "下一曲";
            }
        }
        public static string GestureActionTogglePlay()
        {
            { var __p = LangPack.T(CurrentCode, "GestureActionTogglePlay"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Pause / Resume";
                case AppLanguage.JaJp: return "一時停止 / 再生";
                default: return "暂停 / 继续";
            }
        }
        public static string GestureActionOpenLibrary()
        {
            { var __p = LangPack.T(CurrentCode, "GestureActionOpenLibrary"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Open all music";
                case AppLanguage.JaJp: return "すべての曲を開く";
                default: return "打开所有音乐";
            }
        }
        public static string GestureActionOpenPlaylists()
        {
            { var __p = LangPack.T(CurrentCode, "GestureActionOpenPlaylists"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Open playlists";
                case AppLanguage.JaJp: return "プレイリストを開く";
                default: return "打开歌单";
            }
        }
        public static string GestureActionOpenAlbums()
        {
            { var __p = LangPack.T(CurrentCode, "GestureActionOpenAlbums"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Open albums";
                case AppLanguage.JaJp: return "アルバムを開く";
                default: return "打开专辑";
            }
        }
        public static string GestureActionOpenSettings()
        {
            { var __p = LangPack.T(CurrentCode, "GestureActionOpenSettings"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Open settings";
                case AppLanguage.JaJp: return "設定を開く";
                default: return "打开设置";
            }
        }
        public static string QueueTitle()
        {
            { var __p = LangPack.T(CurrentCode, "QueueTitle"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Playing queue";
                case AppLanguage.JaJp: return "再生キュー";
                default: return "播放队列";
            }
        }
        public static string PlayNext()
        {
            { var __p = LangPack.T(CurrentCode, "PlayNext"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Play next";
                case AppLanguage.JaJp: return "次に再生";
                default: return "下一首播放";
            }
        }
        public static string AddToQueue()
        {
            { var __p = LangPack.T(CurrentCode, "AddToQueue"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Add to queue";
                case AppLanguage.JaJp: return "キューに追加";
                default: return "加入队列";
            }
        }
        public static string RemoveFromQueue()
        {
            { var __p = LangPack.T(CurrentCode, "RemoveFromQueue"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Remove from queue";
                case AppLanguage.JaJp: return "キューから削除";
                default: return "从队列移除";
            }
        }
        public static string MoveUp()
        {
            { var __p = LangPack.T(CurrentCode, "MoveUp"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Move up";
                case AppLanguage.JaJp: return "上へ";
                default: return "上移";
            }
        }
        public static string MoveDown()
        {
            { var __p = LangPack.T(CurrentCode, "MoveDown"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Move down";
                case AppLanguage.JaJp: return "下へ";
                default: return "下移";
            }
        }
        public static string ArtistsTitle()
        {
            { var __p = LangPack.T(CurrentCode, "ArtistsTitle"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Artists";
                case AppLanguage.JaJp: return "アーティスト";
                default: return "艺术家";
            }
        }
        public static string EmptyArtists()
        {
            { var __p = LangPack.T(CurrentCode, "EmptyArtists"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "No artists found";
                case AppLanguage.JaJp: return "アーティストがいません";
                default: return "暂无艺术家";
            }
        }
        public static string EmptyQueue()
        {
            { var __p = LangPack.T(CurrentCode, "EmptyQueue"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Queue is empty";
                case AppLanguage.JaJp: return "キューは空です";
                default: return "队列为空";
            }
        }
        public static string TrackDetails()
        {
            { var __p = LangPack.T(CurrentCode, "TrackDetails"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Track details";
                case AppLanguage.JaJp: return "曲の詳細";
                default: return "曲目详情";
            }
        }
        public static string DetailArtist()
        {
            { var __p = LangPack.T(CurrentCode, "DetailArtist"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Artist";
                case AppLanguage.JaJp: return "アーティスト";
                default: return "艺术家";
            }
        }
        public static string DetailAlbum()
        {
            { var __p = LangPack.T(CurrentCode, "DetailAlbum"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Album";
                case AppLanguage.JaJp: return "アルバム";
                default: return "专辑";
            }
        }
        public static string DetailAlbumArtist()
        {
            { var __p = LangPack.T(CurrentCode, "DetailAlbumArtist"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Album artist";
                case AppLanguage.JaJp: return "アルバムアーティスト";
                default: return "专辑艺术家";
            }
        }
        public static string DetailComposer()
        {
            { var __p = LangPack.T(CurrentCode, "DetailComposer"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Composer";
                case AppLanguage.JaJp: return "作曲者";
                default: return "作曲";
            }
        }
        public static string DetailGenre()
        {
            { var __p = LangPack.T(CurrentCode, "DetailGenre"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Genre";
                case AppLanguage.JaJp: return "ジャンル";
                default: return "流派";
            }
        }
        public static string DetailYear()
        {
            { var __p = LangPack.T(CurrentCode, "DetailYear"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Year";
                case AppLanguage.JaJp: return "年";
                default: return "年份";
            }
        }
        public static string DetailTrackDisc()
        {
            { var __p = LangPack.T(CurrentCode, "DetailTrackDisc"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Disc · Track";
                case AppLanguage.JaJp: return "ディスク · トラック";
                default: return "碟 · 曲目";
            }
        }
        public static string DetailFormat()
        {
            { var __p = LangPack.T(CurrentCode, "DetailFormat"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Format";
                case AppLanguage.JaJp: return "フォーマット";
                default: return "格式";
            }
        }
        public static string DetailSpec()
        {
            { var __p = LangPack.T(CurrentCode, "DetailSpec"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Specs";
                case AppLanguage.JaJp: return "スペック";
                default: return "规格";
            }
        }
        public static string DetailDuration()
        {
            { var __p = LangPack.T(CurrentCode, "DetailDuration"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Duration";
                case AppLanguage.JaJp: return "長さ";
                default: return "时长";
            }
        }
        public static string DetailFileSize()
        {
            { var __p = LangPack.T(CurrentCode, "DetailFileSize"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "File size";
                case AppLanguage.JaJp: return "ファイルサイズ";
                default: return "文件大小";
            }
        }
        public static string DetailFilePath()
        {
            { var __p = LangPack.T(CurrentCode, "DetailFilePath"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "File path";
                case AppLanguage.JaJp: return "ファイルパス";
                default: return "文件路径";
            }
        }
        public static string SortArtist()
        {
            { var __p = LangPack.T(CurrentCode, "SortArtist"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Artist";
                case AppLanguage.JaJp: return "アーティスト";
                default: return "艺术家";
            }
        }
        public static string SortAlbum()
        {
            { var __p = LangPack.T(CurrentCode, "SortAlbum"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Album";
                case AppLanguage.JaJp: return "アルバム";
                default: return "专辑";
            }
        }
        public static string ModeStopAfter()
        {
            { var __p = LangPack.T(CurrentCode, "ModeStopAfter"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Stop after";
                case AppLanguage.JaJp: return "再生後停止";
                default: return "播完停止";
            }
        }
        public static string StayInListRow()
        {
            { var __p = LangPack.T(CurrentCode, "StayInListRow"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Stay in list";
                case AppLanguage.JaJp: return "リストに留まる";
                default: return "驻留模式";
            }
        }
        public static string StayInListSub()
        {
            { var __p = LangPack.T(CurrentCode, "StayInListSub"); if (__p != null) return __p; }
            switch (Current)
            {
                case AppLanguage.EnUs: return "Keep the current list open after picking a song; turn off to return to the player";
                case AppLanguage.JaJp: return "曲を選んでもリストを閉じずにそのままにします。オフにするとプレイヤーに戻ります";
                default: return "点击歌曲后留在当前列表，连续选歌不跳回播放页；关闭则选歌后返回播放页";
            }
        }
    }
}
