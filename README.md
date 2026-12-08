<p align="center">
  <img src="https://img.shields.io/badge/.NET%20Framework-4.8-512BD4?style=for-the-badge&logo=dotnet&logoColor=white" alt=".NET Framework 4.8">
  <img src="https://img.shields.io/badge/Windows-10%20%2F%2011-0078D6?style=for-the-badge&logo=windows&logoColor=white" alt="Windows 10 / 11">
  <img src="https://img.shields.io/badge/UI-WPF-7B5AA6?style=for-the-badge" alt="WPF">
  <img src="https://img.shields.io/badge/Version-1.9.0-B44E32?style=for-the-badge" alt="v1.9.0">
  <img src="https://img.shields.io/badge/License-MIT-2EA44F?style=for-the-badge" alt="MIT">
</p>

<h1 align="center">📌 FreePin</h1>
<h3 align="center">Windows 上「截、标、贴」一气呵成的轻量截图工具</h3>
<p align="center">把截图从「先框选，再打开编辑器」变成「框选即标注，回车即完成」。</p>
<p align="center">
  <b>Ctrl+1 截图 → 智能选区 → 就地标注 → 复制 / 贴图 / OCR</b>
</p>

---

## 💡 核心理念

> **截图工具的瓶颈不该是工具本身。注意力应该留在内容上，而不是留在窗口切换和等待上。**

FreePin = **Free + Pin**。Free 是轻量、免费、本地优先；Pin 是把截图钉在桌面最上层。参考 PixPin、ShareX 的交互，但刻意不堆功能：不接翻译、不上传、不录屏、不云同步，先把 Windows 上最高频的截图链路做顺。

用 .NET Framework 4.8 + WPF 而不是 Electron，是为了让一个「随手按 Ctrl+1」的工具只占很少内存、不要求安装额外运行时；把标注放回截图遮罩层，是为了消掉「截完图再打开一个编辑器」的等待和上下文切换。

## 🏗️ 工作流

```
Ctrl+1 / 托盘左键
        │
        ▼
智能选区（窗口 / 控件高亮，或拖动自由框选）
        │
        ▼
就地标注（画笔 / 直线 / 箭头 / 矩形 / 文字 / 取色）
        │
        ▼
复制 · 保存 · 贴图 · OCR · 长截图
        │
        ▼
最近截图缓存（Ctrl+3）
```

## 📁 项目结构

```
FreePin/
├── 📖 README.md
├── 🚫 .gitignore
├── 🔨 build.ps1                  # 构建脚本，自动准备 net48 引用程序集
├── 📜 LICENSE
├── 📜 THIRD-PARTY-NOTICES.txt
├── 🎨 assets/                    # F + 图钉图标
├── 📦 lib/                       # vendored 依赖，clone 后无需 NuGet restore
│   ├── Hardcodet.NotifyIcon.Wpf.dll
│   └── Newtonsoft.Json.dll
└── 🖥️ src/FreePin/
    ├── Program.cs                # 单实例、DPI 感知、启动入口
    ├── AppHost.cs                # 托盘、快捷键、窗口生命周期
    ├── UI/                       # 截图遮罩、工具条、放大镜、贴图、缓存、设置
    ├── Services/                 # 截图、智能选区、OCR、缓存、设置、快捷键
    ├── Annotations/              # 标注模型与合成渲染
    ├── Imaging/                  # 图像工具、标注画布
    ├── Models/                   # 设置与快捷键模型
    ├── Native/                   # Win32 P/Invoke
    └── FreePin.csproj            # classic net48 WinExe (x64)
```

另外有 `tests/perf`（本地性能探针，`tests/` 不纳入版本库）。

## 🚀 快速开始

### ✅ 前置条件

| 依赖 | 必需 | 说明 |
|:-----|:----:|------|
| **Windows 10 / 11 x64** | ✅ | 仅支持 Windows 桌面 |
| **.NET Framework 4.8** | ✅ | Windows 10/11 已自带 |
| **Visual Studio 2022 Build Tools** | 仅构建 | 需要 MSBuild 与「.NET 桌面开发」工作负载 |
| **Windows SDK 10** | 仅构建 | 提供 OCR 所需的 `Windows.winmd` |
| **PowerShell 5.1+** | 仅构建 | 运行 `build.ps1` |

> 💡 **构建前自检：**
> `& "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\MSBuild.exe" -version`

### 📦 Step 1 — 获取程序

直接下载可用版本（推荐）：

从 [GitHub Releases](https://github.com/Tangyd893/FreePin/releases) 下载最新的 `FreePin-v*-win-x64.zip`，解压后运行 `FreePin.exe`。

从源码构建：

```powershell
git clone https://github.com/Tangyd893/FreePin.git
cd FreePin
```

### ⚙️ Step 2 — 构建

在仓库根目录执行：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

首次构建会下载 `Microsoft.NETFramework.ReferenceAssemblies.net48` 到 `tools\refasm`（已 gitignore），不需要 NuGet restore。构建产物为 `dist\FreePin\FreePin.exe`。

需要从干净状态重新构建：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Clean
```

> 程序依赖 Windows SDK 的 `Windows.winmd` 和系统 `System.Runtime.WindowsRuntime`。仓库按 Windows SDK 10.0.26100 配置；如果构建机 SDK 版本不同，请调整 `src\FreePin\FreePin.csproj` 中 `Windows.winmd` 的 `HintPath`。

### ▶️ Step 3 — 运行

正常启动（驻留托盘）：

```powershell
.\dist\FreePin\FreePin.exe
```

直接打开设置窗口：

```powershell
.\dist\FreePin\FreePin.exe --settings
```

程序启动后，按 `Ctrl+1` 开始截图；也可以左键单击托盘图标。截图完成后不会打开独立编辑器。

## ✨ 特性

### 🖱️ 截图：少一步，快一拍

- **`Ctrl+1` 全局截图**：框选后立即在遮罩层内调整和标注，不打开第二个窗口。
- **`Ctrl+Shift+1` 全屏截图**：直接框选整个屏幕，适合多屏或先全屏再裁剪的工作流。
- **遮罩内按 `1` 全屏**：已经进了截图遮罩才发现要整屏，按 `1` 立即选中整个屏幕（再 `Enter` 复制或继续标注），不用退出重来。
- **智能选区**：鼠标悬停时高亮当前窗口或可访问控件，单击直接选中；从高亮块内拖动超过阈值则自动回退到自由框选。检测完全在本机通过 Windows UI Automation 完成，不联网、不上传截图。
- **Enter 随时可用**：已经有框选时复制框选；还没框选时直接复制高亮中的窗口/控件（鼠标悬停在窗口上即可），连高亮都没有时退化为整屏复制。
- **预取缓存**：1.3.1 会在启动、切换前台窗口和按下截图快捷键前预热 UIA 控件树，悬停预览直接命中缓存；候选框使用轻量覆盖层，不再每次移动都重绘整屏。
- **八向调整**：鼠标拖动四条边和四个角；按住手柄时方向键每次移动 1 个物理像素，`Shift`/`Ctrl` + 方向键向内收缩/向外扩展。
- **像素放大镜**：选区外侧固定显示像素网格、坐标、RGB 和 HEX，方便确认边缘颜色。
- **工具条跟随选区**：优先出现在选区下方，放不下时自动翻到上方，再不行才放进选区内，并始终限制在屏幕内。
- **可配置退出键**：进入截图遮罩后，按退出键即可取消；默认 `Esc`，可在设置中改成其他键。多按一个 Ctrl/Shift 不会影响退出（只要求配置的修饰键按下，多余的忽略）；遮罩右上角常驻「✕ 取消」按钮，**右键也能随时取消**，键盘失灵时不会被困在遮罩里。
- **遮罩暗度**：0–100% 可调，设置页用应用图标实时预览；只有点击「保存」后才会应用到下一次截图。
- **高 DPI 一致**：应用清单声明 PerMonitorV2，在 125%/150% 缩放下截图按物理像素 1:1 输出，遮罩窗口也精确覆盖整个屏幕，不会出现「按 Ctrl+1 后画面突然缩放、少一条边」。

### ✍️ 就地标注

- 画笔、直线、箭头、矩形（直角/圆角）、文字、取色器，颜色和笔触大小即时生效。
- **马赛克与模糊**：拖出矩形即可遮住隐私内容；马赛克按块像素化，模糊使用双向盒式模糊，文字和日期不会留下横向条纹。
- 笔触以圆点 + 数字 px 显示，鼠标滚轮即可调整；文字工具滚轮调字号。
- 支持撤销/重做、选中标注后拖动、`Delete` 删除、`Ctrl+Z`/`Ctrl+Y`。
- 截图完成动作会先把标注合成到图像：复制、保存、贴图、OCR 都拿到最终图。
- **保存 / 另存为分离**：工具条上的「保存」直接写入设置中的默认位置，「另存为」当场弹出选路径对话框（`Ctrl+Shift+S`），鼠标停在「保存」上能看到实际目标目录。
- **完成动作不卡界面**：按下 `Enter` 后遮罩立即收起，裁剪与合成只占 17–20 ms；复制走 Win32 `CF_DIB`（约 3 ms），最近截图缓存在后台线程编码落盘，不再让界面等待。
- 普通截图不再打开独立编辑器；长截图完成后打开 `ImageResultWindow`，可复制、保存、另存为、贴图或 OCR。
- 普通窗口（设置、长截图结果、OCR 结果、贴图管理、最近截图）不强制置顶，并会在任务栏显示入口；截图遮罩、贴图、长截图工具条和短暂反馈提示保持置顶，二者互不影响。

### 📌 贴图与最近截图

- **`Ctrl+2` 贴图**：从剪贴板取图并置顶显示，可拖动、滚轮缩放、右键复制/识别文字/另存/关闭，`Esc` 关闭。
- **贴图 2.0**：滚轮缩放（20%–500%）、`Ctrl+滚轮` 调整不透明度、右键锁定后鼠标点击穿透；超过屏幕的贴图会先自动缩放到工作区的 72%。
- **贴图旋转与镜像**：右键菜单「向右 / 向左旋转 90°」「水平镜像 / 垂直镜像」，或贴图获得焦点后按 `R` / `Shift+R` / `H` / `V`。旋转以贴图中心为轴、窗口跟着换宽高；镜像按**屏幕方向**生效（旋转 90° 后再按 `H` 仍是左右翻转），缩放、不透明度、锁定状态都保留，靠近屏幕边缘会自动收回可见区域。复制、OCR、另存为拿到的都是变换后的画面。
- **贴图管理**：托盘菜单「贴图管理」集中列出当前贴图，可定位、锁定/解锁或关闭；锁定后的贴图也能从这里恢复。
- **双击关闭**：可在设置中开关；关闭后双击只激活贴图，仍可用右键或 `Esc` 关闭。
- **`Ctrl+3` 最近截图**：缩略图列表；右键单张可复制、另存为或删除。窗口先立即出现，缩略图在后台分批解码填充，不必等所有大图解码完。
- **缓存策略**：可设置启用、保留天数、最多数量和缓存目录，超出限制自动清理。清理只针对缓存自己写入的文件（文件名带毫秒后缀），即使缓存目录和默认保存目录是同一个，也不会误删你另存的截图。

### 🔤 OCR 与长截图

- **OCR**：使用 Windows 自带的 `Windows.Media.Ocr`，结果按视觉行自动换行，文字可直接编辑后再复制。遮罩里按 `O` 即可识别当前选区（没有选区时识别高亮窗口或整屏）。
- **字幕/深色画面优化**：整幅图偏暗时先做一次白字二值化（170/200 两档阈值择优），字迹不再被背景吃掉；随后按单词框重建每行，中文不加空格、英文只保留词间空格、标点前后不空格，并修正 `whO → who` 这类大小写误判。实测电影双语字幕：`想要一切的我七十五年前就被冻死了` / `The guy who wanted that went in the ice 75 years ago.`，单行识别 50–120 ms，整屏约 350 ms。
- **浅色画面**：文档、大多数界面识别时走原图路径，必要时再用 2× 放大重试（引擎更容易把 `fox` 认成 `f0)(`，放大后恢复正常）。
- **已知限制**：识别准确率取决于系统安装的 OCR 语言包。当前只装了简体中文引擎，英文个别短词（如 `all`）可能被漏掉或两个词被合并；在「设置 → 时间和语言 → 语言」补装英文 OCR 后英文会更准。
- **长截图**：选择区域后点「长截图」，滚动页面，工具条会自动拼接；完成后打开结果窗口，可直接复制、保存、另存为、贴图或 OCR，不再绕回编辑器。接缝使用行签名 + 像素校验：重复的比分/队名行不会重复追加；找不到可靠重叠时跳过该帧，而不是整帧硬拼。
- **贴图 OCR**：贴图右键菜单可直接识别文字，结果窗口可编辑；复制、保存成功后会在屏幕顶部出现短暂提示，不会把普通窗口固定在所有应用最前。

### ⚙️ 设置与本地优先

- **主题外观**：内置燕麦沙、陶土红、湖蓝灰、梅子紫、松林绿五套配色，默认燕麦沙；设置页提供色板预览，保存后新打开的窗口立即应用。
- **全局快捷键**：截图、全屏截图、贴图、最近截图均可单独启用/停用、重新绑定；退出键可单独修改（默认 `Esc`）；保存时检查冲突，失败不会破坏当前生效的快捷键。
- **保存与输出**：设置默认保存目录（默认 `图片\FreePin`）、PNG/JPEG/BMP 与 JPEG 质量；默认静默保存到该目录，不再每次弹保存框；可勾选「每次保存时询问位置」恢复逐次选择，也可以随时在截图工具条上点「另存为」临时换位置。编码写入在后台线程完成，长截图也不卡窗口。
- 截图颜色与笔触大小可记忆，可在设置中关闭。
- 遮罩暗度可在 0–100% 之间调整，设置页提供图标预览，保存后生效。
- **开机自启动**可开关：写入当前用户 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`，不请求管理员权限；便携目录移动后，下次启动会自动修正启动命令。
- 单实例运行，关闭窗口后驻留托盘。
- 不联网、不上传截图；设置、日志、缓存全部在 `%LOCALAPPDATA%\FreePin`。

## ⚡ 性能基线

在本机（2560 × 1440、125% 缩放、Intel Arc B370）实测：

| 阶段 | 优化前 | 现在 |
|:-----|:-------|:-----|
| `Ctrl+1` → 遮罩可见（首次） | ~280 ms | ~250 ms（抓屏 48 ms + 覆盖层首帧 ~200 ms） |
| `Ctrl+1` → 遮罩可见（第二次起） | ~280 ms | **~105 ms**（抓屏 43–50 ms + 复用覆盖层 50–62 ms） |
| 选中区域 → 遮罩收起 | 40–100 ms；剪贴板被占用时 1–5 s | 17–20 ms |
| 复制到剪贴板 | WPF/OLE，失败时每次重试约 1 s | Win32 `CF_DIB`，2–4 ms |
| 最近截图缓存写入 | UI 线程同步编码 ~15 ms | 后台线程 16 ms，界面不等待 |
| 全屏截图 → `BitmapSource` | 17 ms（`GetHbitmap` 往返） | 1 ms（直接复制像素） |
| 遮罩重绘 | 每帧两次全屏贴图 + 每帧重新裁剪马赛克底图 | 马赛克底图按选区缓存，手柄画笔不再每帧分配 |
| 打开最近截图（30 张缓存） | UI 线程逐张解码缩略图，约 400–500 ms 才显示窗口 | 窗口 14 ms 出现，缩略图后台每批 3 张填充，约 1 s 填满 |
| 长截图结果窗口「保存 / 另存为」 | UI 线程同步编码，大图会卡住窗口 | 后台线程编码，编码完成后再弹提示 |

关键改动：按下 `Enter` 后先收起遮罩再做裁剪/合成/复制/编码；无标注时跳过 `RenderTargetBitmap`；复制改走 Win32 剪贴板；缓存编码挪到后台线程；**截图遮罩在两次截图之间保持存活**，只替换屏幕帧和每次截图的选区/标注/样式状态，省掉 WPF 每个窗口约 200 ms 的首帧成本。

复测方式：`tests\perf`（本地目录，`tests/` 已在 `.gitignore` 中）是独立的小工具，`MSBuild tests\perf\PerfProbe.csproj` 后运行 `PerfProbe.exe`，加 `frames` / `show` / `mosaic` 参数分别测重绘帧率、窗口首帧和标注合成。

> 遮罩复用后的状态复位（选区、标注、撤销栈、文字输入框、马赛克底图、样式）在 `CaptureSurface.Reopen` 里集中处理；主题切换时会丢弃缓存的遮罩，下一次截图重新构建，避免工具条沿用旧配色。

## 📂 本地数据

| 路径 | 内容 |
|:-----|------|
| `%LOCALAPPDATA%\FreePin\settings.json` | 主题、快捷键、退出键、输出目录/格式、遮罩暗度、缓存策略、截图样式、智能选区、开机自启动等设置 |
| `图片\FreePin\FreePin_yyyyMMdd_HHmmss.png` | 默认保存目录；可在设置中修改，也可改为 JPEG |
| `%LOCALAPPDATA%\FreePin\Cache\FreePin_yyyyMMdd_HHmmss_fff.png` | 最近截图缓存 |
| `%LOCALAPPDATA%\FreePin\Logs\freepin.log` | 运行日志 |

## ⌨️ 快捷键

### 全局

| 操作 | 快捷键 |
|:-----|:-------|
| 截图 | `Ctrl+1` |
| 全屏截图 | `Ctrl+Shift+1` |
| 贴图 | `Ctrl+2` |
| 最近截图 | `Ctrl+3` |

四个快捷键都可以在设置里单独启用、停用和重新绑定。贴图内滚轮缩放，`Ctrl+滚轮` 调整不透明度。

### 截图遮罩内

| 操作 | 快捷键 |
|:-----|:-------|
| 完成并复制 | `Enter` / `Ctrl+C`（无框选时：先确认高亮窗口，再退化为整屏） |
| 保存到默认位置 | `Ctrl+S` |
| 另存为（现场选路径） | `Ctrl+Shift+S` |
| 取消/退出 | 退出键（默认 `Esc`；单击或双击均可），或**鼠标右键**，或右上角「✕ 取消」 |
| 文字识别（选区 / 高亮窗口 / 整屏） | `O` |
| 整屏选中（进入遮罩后） | `1` |
| 选择/移动 | `V` |
| 画笔 | `P` |
| 直线 | `L` |
| 箭头 | `A` |
| 矩形 | `R` |
| 马赛克 | `M` |
| 模糊 | `B` |
| 文字 | `T` |
| 取色器 | `I` |
| 移动选区 / 按住手柄时微调当前边 | 方向键（每次 1 物理像素） |
| 向内收缩 / 向外扩展对应边 | `Shift` / `Ctrl` + 方向键 |
| 撤销 / 重做 | `Ctrl+Z` / `Ctrl+Y` |
| 删除选中标注 | `Delete` |

长截图完成后打开结果窗口：`Esc` 关闭，按钮支持复制、保存、另存为、贴图和 OCR；复制/保存/另存为成功后顶部会显示自动消失的提示。

## 🏛️ 架构

```
WPF UI
├── CaptureOverlayWindow / CaptureSurface / CaptureToolbar
├── PinWindow / PinManagerWindow / CacheWindow / SettingsWindow
├── LongCaptureWindow / ImageResultWindow
│
AppHost
├── ScreenCapture ── Win32 GDI 虚拟屏幕截图
├── SmartSelectionService ── EnumWindows + UI Automation 控件树
├── OcrService ── Windows.Media.Ocr
├── AnnotationCanvas / AnnotationRenderer ── 标注合成
└── Settings / Cache / HotkeyManager / TaskbarIcon
│
Win32 + System.Windows.Automation + Windows Runtime
```

| 层级 | 技术 |
|:-----|:-----|
| UI | WPF / .NET Framework 4.8 / x64 |
| 截图 | Win32 虚拟屏幕 + DPI 感知 |
| 智能选区 | `EnumWindows` + Windows UI Automation（本地，无 AI） |
| OCR | `Windows.Media.Ocr` + `Windows.winmd` |
| 数据 | 本地 JSON 设置 + PNG 缓存 |
| 依赖 | Hardcodet.NotifyIcon.Wpf 1.1.0 / Newtonsoft.Json 13.0.3 |

## 🗃️ 构建资源说明

- `lib/Hardcodet.NotifyIcon.Wpf.dll` 与 `lib/Newtonsoft.Json.dll` 已随仓库提供。
- `tools/refasm` 是构建时自动下载的 .NET Framework 4.8 引用程序集，已被 `.gitignore` 排除。
- `dist/` 是构建产物目录，不进入仓库；发布包只包含 `FreePin.exe` 和所需 DLL，不需要安装 .NET 运行时。

## ❓ 常见问题

| 问题 | 解决方案 |
|:-----|---------|
| 智能选区一开始不够跟手 | 1.3.1 已加入前台窗口预取缓存；刚切换到从未预热过的窗口时，最初约 0.1–0.3 秒可能先显示窗口级候选框，之后恢复控件级。若仍不满意，可在设置中关闭智能选区。 |
| 网页里只能选整块/整窗 | 浏览器暴露给 UI Automation 的节点有限，Phase 1 不做 OCR/视觉分段；整窗回退是预期行为，不是崩溃。 |
| OCR 不可用 | 在 Windows「设置 → 时间和语言 → 语言」中安装对应语言的 OCR 功能；当前默认使用简体中文（zh-Hans-CN）。 |
| 快捷键注册失败 | 通常是被其他程序占用；打开设置重新绑定，保存时会检查冲突。 |
| 构建时提示禁止运行脚本 | 使用 `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1`。 |
| 构建失败，找不到 `Windows.winmd` | 修改 `src\FreePin\FreePin.csproj` 里的 Windows SDK 路径，指向本机已安装的 `UnionMetadata\<版本>\Windows.winmd`。 |
| 翻译功能在哪里 | 已从当前版本移除，作为后续扩展项；界面不显示翻译入口。 |
| 开机自启动没有生效 | 在设置中勾选「开机自启动」并保存；Windows 11 可能在「任务管理器 → 启动应用」中把它标记为关闭，请在那里恢复。 |
| FreePin 会把截图上传吗 | 不会。截图、OCR、智能选区全部在本机完成。 |

## 📜 License

FreePin 源代码使用 [MIT License](LICENSE)。第三方组件许可见 [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt)。

---

<p align="center">
  <b>⭐ 觉得有用？点个 Star 支持一下！</b>
</p>

<p align="center">
  <a href="https://github.com/Tangyd893/FreePin">github.com/Tangyd893/FreePin</a>
</p>
