# SkeuoPlayer 移植骨架（纯 .NET Android 原生，无 MAUI）

按目标架构把原单文件 `SkeuoPlayer.cs`（WinForms + MF + WASAPI + GDI+）拆成 **Core 纯逻辑类库 / Android 原生头** 两个工程。
本轮范围：**架构拆分 + 抽象接口 + 工程骨架**；平台音频/解码/玻璃实现与 GDI+→Android Canvas 渲染改写后置。

> 边界：不引入 SkiaSharp 等第三方绘图/音频库；Android 侧只用框架自带 `Android.*`（MediaPlayer / Canvas / Paint / Bitmap / View）。播放后端使用原生 `MediaPlayer`，由系统完成解码、采样率协商与输出路由，不再手动喂 PCM。
> 目标框架：Core `net11.0`，Android 头 `net11.0-android`（SDK 11 工作负载；本机需 `dotnet workload install android`）。

## 目录结构

```
SkeuoPlayer/
├── SkeuoPlayer.Core/                 ← 纯逻辑，零平台依赖（net11.0）
│   ├── AudioEffect/
│   │   ├── AudioEffectMode.cs               ✅ 原样提取
│   │   ├── AudioEffectSettingsSnapshot.cs   ✅ 原样提取
│   │   ├── MutualAudioEffectCoordinator.cs  ✅ 原样提取
│   │   ├── VinylEffectProcessor.cs          ✅ 原样提取（黑胶 DSP）
│   │   ├── LosslessRestoreProcessor.cs      ✅ 原样提取（无损回血 DSP）
│   │   └── AudioEffectPipeline.cs           ✅ 原样提取
│   ├── Metadata/
│   │   └── MetadataReader.cs               ✅ 字节解析原样；GDI+ 封面解码已移除，留 CoverBytes
│   ├── Model/
│   │   ├── TrackInfo.cs                     🔧 去掉 CoverImage，改 CoverBytes；分级走 GradeResolver
│   │   ├── AppSettings.cs                   🔧 配置目录由宿主注入（SettingsDirectory），回退 AppData
│   │   ├── TapeGrade.cs / PlayMode.cs / AppLanguage.cs / PlayerThemeMode.cs / NegotiatedAudioFormat.cs
│   ├── Logic/
│   │   ├── PlaybackController.cs            🔧 依赖 IAudioPlayer + IPlatformTimer，不再碰 WASAPI/WinForms.Timer
│   │   ├── AudioNormalizer.cs               ✅ 原样提取
│   │   ├── LibraryManager.cs               ✅ 原样提取
│   │   ├── GradeResolver.cs                 🆕 从渲染器抽出的音质分级纯逻辑
│   │   └── CoreTimer.cs                     🆕 System.Threading.Timer 实现 IPlatformTimer
│   ├── Theme/
│   │   ├── RgbaColor.cs                     🆕 跨平台中性颜色结构（替代 System.Drawing.Color）
│   │   ├── ColorUtil.cs                     🔧 颜色运算保留；RoundRect(GraphicsPath) 挪到渲染层后置
│   │   ├── ThemeEngine.cs / ThemePalette.cs 🔧 改用 RgbaColor；封面取色移到平台侧
│   │   └── I18n.cs                          ✅ 三语文案原样提取
│   ├── Rendering/
│   │   └── ISketchRenderer.cs               🆕 渲染契约 + SketchStageState 中性状态 DTO
│   └── Abstractions/
│       ├── IAudioPlayer.cs                  🆕 音频后端抽象（替代 WasapiPlayer）
│       ├── IGlassBackend.cs                  🆕 玻璃抓屏抽象（替代 BitBlt 引擎）
│       ├── IPlatformTimer.cs                 🆕 定时器抽象（替代 WinForms.Timer）
│       ├── StubAudioPlayer.cs                🆕 骨架期占位音频后端，不发声
│       └── StubGlassBackend.cs               🆕 骨架期占位玻璃后端，不抓屏
│
└── SkeuoPlayer.Android/              ← 纯 .NET Android 原生头（net11.0-android，无 MAUI）
    ├── Audio/
    │   ├── AndroidMediaDecoder.cs          🆕 MediaExtractor/MediaCodec 替代 MF（骨架 TODO）
    │   └── AndroidAudioPlayer.cs           🆕 AudioTrack 替代 WASAPI（骨架 TODO）
    ├── Glass/
    │   └── AndroidGlassEngine.cs           🆕 视图截屏/模糊替代 BitBlt（骨架 TODO）
    ├── Views/
    │   └── StageView.cs                     🆕 舞台自定义 View，Canvas 占位；后续承载渲染移植
    └── MainActivity.cs                      🆕 原生 Activity，手动组装控制器 + 传输按钮
```

## 抽象接口与绑定关系

| Core 抽象 | 原 Windows 实现 | Android 实现（待接入） |
| --- | --- | --- |
| `IAudioPlayer` | `WasapiPlayer`（WASAPI 渲染） | `AndroidAudioPlayer`（AudioTrack） |
| 解码（内含于播放器） | `MfPcmDecoder`（Media Foundation） | `AndroidMediaDecoder`（MediaExtractor/MediaCodec） |
| `IGlassBackend` | `LiquidGlassEngine`（BitBlt 抓屏） | `AndroidGlassEngine`（视图截屏 + 模糊） |
| `IPlatformTimer` | `System.Windows.Forms.Timer` | `CoreTimer`（System.Threading.Timer，Core 默认实现） |

## 本轮已完成

1. 单文件按命名空间拆目录，纯逻辑类（效果 DSP、标准化、库管理、元数据字节解析、三语文案）提取进 Core。
2. 颜色去 GDI+：新增 `RgbaColor`，`ColorUtil` 只做颜色运算；`ThemePalette/ThemeEngine` 改用中性颜色结构。
3. 音质分级从渲染器下沉到 `GradeResolver`，`TrackInfo` 不再依赖绘图层。
4. `PlaybackController` 改为依赖 `IAudioPlayer` / `IPlatformTimer`，事件与队列逻辑保持原样。
5. 定义音频 / 玻璃 / 定时器 / 渲染四组抽象；`MainActivity` 已用 `AndroidAudioPlayer` 替换占位后端。
6. 去掉 MAUI App 工程：Android 头为纯原生 `Activity` + 自定义 `StageView`，只引用 Core；控制器在 `MainActivity.OnCreate` 手动组装，无 DI 容器。
7. 目标框架 retarget 到 SDK 11 支持的 `net11.0` / `net11.0-android`（不再使用 net8.0-maui / net8.0-android）。
8. **音频链路落地**：`AndroidMediaDecoder`（MediaExtractor 选轨 + MediaCodec 解码 PCM16）读出真实 sampleRate / channelCount / bitrate / duration；`AndroidAudioPlayer` 用 AudioTrack 流式播放。
9. **采样率策略（对应三条要求）**：
   - 解码后不做强制统一重采样；归一化与效果管线按当前曲目实际采样率 / 声道处理（滤波器系数在 `Vinyl/LosslessRestore.Configure` 内随率重算）。
   - AudioTrack 采样率直接填曲目原生率（44100 / 48000 / 96000…）；同采样率同声道的下一首复用现有 AudioTrack，不重建。
   - 仅当设备拒收原生率（构造抛错 / State 非 Initialized）时，回退 `GetNativeOutputSampleRate` 默认率，并用 Core 内纯 C# `SimpleResampler`（线性插值原型）按需兜底重采样。
10. **渲染层移植**：`StageView` 用框架自带 Canvas / Paint / Bitmap 复刻磁带壳+卷轴、CD 盘面+主轴+按键列+LED 数码钟、黑胶唱片+厂牌+封面方片+唱臂；配色按原 GDI+ 三档音质分级。
11. **UI 接线**：本地音乐目录扫描入队、列表点击切歌、封面字节解码为 Bitmap、进度条 / 播放态 / 分级信息联动；舞台形态可在 CD / 磁带 / 黑胶间切换。
12. **索尼风格默认界面**：深色纵向布局——顶栏应用图标 + 标题 + 舞台切换，居中方形封面 / 拟物舞台，码率段、标题、艺人、专辑信息，时间行（当前 / 序号 / 总时长），SeekBar，传输控件（随机 / 上一首 / 播放暂停 / 下一首 / 循环），底部队列列表；窄屏与宽屏均按 `LinearLayout` 权重自适应排版。
13. **矢量图标**：`Views/IconButton.cs` 用框架自带 `Canvas` / `Path` 绘制播放、暂停、上一首、下一首、随机、循环、星标、队列、导入、舞台图标，不依赖字体字形或第三方图标库。
14. **应用图标嵌入**：金色 W 图标同时落入 `Resources/drawable/skeuo_icon.png`（清单启动图标）与 `Assets/skeuo_icon.png`（运行时顶栏解码）。
15. **运行时权限与导入**：`EnsureAudioPermission` 按 API 33 申请 `READ_MEDIA_AUDIO`、低版本走 `READ_EXTERNAL_STORAGE`；授权回调 `OnRequestPermissionsResult` 后重扫 Music 目录入队。

## 本轮修复：播放链路 + 舞台 / 主题 / 目录 / 进度联动

### 播放链路（无反应 → 爆音 → 错乱）
- **AudioTrack 未 Play**：`StartStream` 原先只写缓冲、从不进入播放态，数据写满后阻塞 / 错位。已在打开曲目时立即 `Play()` 并置播放态；暂停时停止解码与写缓冲，避免灌满已暂停的轨道。
- **解码缓冲未按 Offset 定位**：`MediaCodec` 输出有效区间为 `[info.Offset, info.Offset+info.Size)`，旧代码忽略 `Offset` 按头部位置读字节，产生错位杂音。已用 `Position/Limit` 定位到有效区间；`OutputFormatChanged` 后回填真实采样率 / 声道。
- **缓冲水位**：AudioTrack 缓冲由约 0.25s 提升到约 0.5s，降低解码线程抖动导致的欠载爆音。
- 归一化 / 效果管线空引用加固；暂停时 `FeedLoop` 让出 CPU。

### 舞台 / 主题 / 分级金标
- 顶栏新增三个可见入口：主题深浅切换、目录选择、舞台形态（CD / 磁带 / 黑胶）循环；切换状态写入 `AppSettings`，下次启动记忆。
- 修复“有封面就隐藏舞台”的早退：物理舞台始终绘制机身，封面嵌入标签 / 厂牌位。
- 按 `GradeResolver` 分级绘制徽章：`Hi-RES`（金标）/ `CD-UX`（银标）/ `JHF`（灰标），三档机身配色随分级切换。
- 磁带卷轴按播放进度做面积守恒收放：左供带轮收窄、右收带轮放大；盘面 / 卷轴随播放真实旋转。

### 目录选择与记忆
- `AppSettings.SettingsDirectory` 指向 Android 私有目录；`LastFolder`、`ThemeMode`、`IsDark` 持久化，启动时回填。
- SAF `OpenDocumentTree` 取得持久化目录授权；主存储树按 `primary:<相对路径>` 映射回外部存储路径扫描。

### 边界
- 仍只用框架自带 `Android.*`，无 MAUI、无第三方绘图 / 音频库；Core 零第三方依赖，分级 / 配色 / 物理计算为纯数学。
- 本机需 `dotnet workload install android` 后 `dotnet build` 复核；当前环境无 Android 编译器，以上为静态核对。

## 待办（下一轮 / 需真机复核）

### 音频链路（Android）
- [ ] 真机复核 44.1 / 48 / 96kHz 曲目：无需统一重采样即可进 DSP，无爆音 / 音调变怪；确认 AudioTrack 实际生效采样率与曲目原生率一致。
- [ ] 切歌衔接：同采样率歌单不重建 AudioTrack；设备拒收原生率时兜底重采样链路验证。
- [ ] 缓冲水位、设备热插拔、尾帧完成 / 异常失败回调在真机上压测。

### 玻璃背景（Android）
- [ ] 根视图截屏裁剪 → 降采样模糊 → ARGB 字节回填 `IGlassBackend`；黑帧 / 透明帧检测与纯色降级。

### 渲染层（GDI+ → Android Canvas 收尾）
- [ ] 原 `SkeuomorphicRenderer` 剩余细节（线缆玫瑰浮雕、螺丝木纹、滑杆 / 列表控件外观、封面取色接入 `ThemeEngine.SetAccent`）逐方法补齐。
- [ ] `ColorUtil.RoundRect` 的 `GraphicsPath` 已在 Android 侧用 `DrawRoundRect` 替代；后续补 `Path` 异形轮廓。

### 工程与联调
- [ ] 不补第三方绘图 / 音频 NuGet；本机 `dotnet workload install android` 后 `dotnet build` 复核。
- [x] 清单已声明 `READ_MEDIA_AUDIO` / `READ_EXTERNAL_STORAGE(maxSdk32)`；运行时权限申请流程已在 `MainActivity` 落地，真机复核弹窗与音乐目录扫描。
- [ ] 原 Windows MF/WASAPI 代码保留为 Windows 头参考，不进入 Core；如保留 Windows 双端，再补 Windows 头项目实现同一组接口。

## 排障：JDK 校验（XA0030 / XA5300）

- **XA0030**：Android 工具链的 `ValidateJavaVersion` 只放行它允许的 JDK 版本。本机 PATH 里 Oracle `javapath` 垫片指向 JDK 26.0.2，超出 37.2.65 包的放行范围（需 25.0）。这是工具链硬校验，工程侧没有开关可放宽白名单。
- **XA5300 警告**：残缺 JDK 目录（缺 `jar` 可执行文件）被扫描路径捡到后报警；修复方式是补全重装，或删除残缺目录，避免探测到它。
- **本机处置**：已在 Android csproj 用 `JavaSdkDirectory` 锁定本机已装的 Microsoft Build of OpenJDK 25.0.5.103（`C:\Program Files\Microsoft\jdk-25.0.5.103-hotspot`），绕开 PATH/JAVA_HOME 探测。JDK 目录变动时改该属性，或命令行 `-p:JavaSdkDirectory=<路径>`。
- 改 JDK 目录后先确认该 home 完整：`<JDK目录>\bin\jar.exe` 与 `bin\java.exe` 都存在。
- 探测顺序：`JavaSdkDirectory` → `JAVA_HOME` → `%LocalAppData%\Android\*jdk*` → `PATH`。
- **XA4216**：该 Android 包最低支持 API 24.0（Android 7.0）；`SupportedOSPlatformVersion` 已设为 `24.0`，不要再往下调。

## 排障：启动即闪退（Mono.Android.Runtime 加载失败）

- **现象**：`adb logcat` 里 `DOTNET: Unhandled exception. System.IO.FileNotFoundException: Could not load file or assembly 'Mono.Android.Runtime, Version=0.0.0.0'`，栈顶 `Android.Runtime.JNIEnvInit.Initialize`，随后 `libcoreclr.so` SIGSEGV。
- **原因**：不是业务代码问题。Debug 配置默认启用**快速部署**（`EmbedAssembliesIntoApk=false` + `AndroidFastDeploymentType`），托管程序集不打包进 APK，而是由 `dotnet build -t:Run/Install` 单独 push 到设备。若直接用 `adb install` 装 `bin\Debug` 里的 APK，包内缺运行时程序集，JVM 初始化阶段就崩。
- **已修**：`SkeuoPlayer.Android.csproj` 里固定
  ```xml
  <EmbedAssembliesIntoApk>true</EmbedAssembliesIntoApk>
  <AndroidFastDeploymentType>None</AndroidFastDeploymentType>
  <AndroidUseAssemblyStore>true</AndroidUseAssemblyStore>
  <PublishTrimmed>false</PublishTrimmed>
  <RunAOTCompilation>false</RunAOTCompilation>
  ```
  现在无论 `adb install` 还是装机安装，APK 都自包含。
- **注意**：改完需先删 `bin`、`obj` 再重新生成，否则旧的部署清单可能残留。
- 若仍报同样错，说明设备上装的是旧 APK：`adb uninstall com.skeuo.player` 后再装。

## 排障：AAPT2265（资源/aapt2 解析失败）

- **现象**：C# 编译通过后，aapt2 阶段报 `error APT2265: 这可能是由于项目的文件名或路径中包含非 ASCII 字符`。
- **原因**：原生 `aapt2` 对工程路径 / 资源文件路径里的非 ASCII 字符（中文、全角等）和空格兼容性差，无法解析传入的文件。这不是源码逻辑错误。
- **处置**：把整个工程移到纯 ASCII、无空格的短路径，例如 `D:\SkeuoPlayer\`，再 `dotnet build`；不要放在 `D:\新建文件夹 (6)\` 这类含中文/括号/空格的目录下。
- 资源文件名、`AndroidManifest.xml` 内容均已保持 ASCII；若移动路径后仍报错，检查是否有资源文件名含中文。

## 排障：Android 视图 / 绘制绑定映射（本轮编译错误）

- **CS0117 `Paint` 不含 `AntiAliasFlag`**：此绑定没有该常量。抗锯齿直接用属性 `new Paint { AntiAlias = true }`；需要整组标志时传 `PaintFlags` 枚举。
- **CS0246 找不到 `StageView`**：`StageView` 在 `SkeuoPlayer.Android.Views` 命名空间，`MainActivity` 需补 `using SkeuoPlayer.Android.Views;`。
- **CS0200 `LinearLayout.Gravity` 只读**：属性只有 getter，调用 `SetGravity(GravityFlags.Center)` 方法。
- **CS0103 `LayoutParams` 未限定**：写成 `LinearLayout.LayoutParams`；`MatchParent` / `WrapContent` 常量继承自 `ViewGroup.LayoutParams`。
- **CS8632 可空注解警告**：Android 头工程已开 `<Nullable>enable</Nullable>`；桩内非空字段赋 `null` 的统一标成 `?`。

## 原文件归属（未搬迁的平台代码）

以下类型仍在原始单文件 `SkeuoPlayer.cs` 中，属平台层，待各头项目分别落地：

- WinForms 控件：`BufferedPanel`、`CassetteReelControl`、`SkeuoButton`、`SkeuoSlider`、`SkeuoPlaylistList`、`MainForm`、`Program`
- Windows 解码/输出：`MfRuntime`、`MfPcmDecoder`、`WasapiPlayer`
- GDI+ 渲染：`SkeuomorphicRenderer` 整体（待 Android Canvas 移植）

## 已知边界

- Core 当前不引用任何第三方包；颜色/几何均为中性结构，渲染移植完成前 `ISketchRenderer` 无实现。
- Android 侧只用 `Android.*` 框架命名空间（AudioTrack / MediaExtractor / MediaCodec / Canvas / Paint / Bitmap / View），不引入外部绘图或音频库。
- 封面仅保留字节 `CoverBytes`，平台位图解码待补。
- 开发环境无 .NET Android 编译器，本轮为静态拆分与接口对齐，未做实机编译验证；需在本机装 `android` 工作负载后 `dotnet build` 复核。
