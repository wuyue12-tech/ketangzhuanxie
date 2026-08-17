# 课堂实时口语可视化工具（第一轮技术原型）

把课堂上的实时语音转成一段可以边听边看的浮层文本：稳定的已提交内容，与尚未稳定的临时尾句分开显示；文本只做确定性整理，不调用大模型改写。当前主线已选定火山引擎双向流式语音识别 2.0，本地 sherpa-onnx 与 Mock 保留为可切换分支。

## 架构主线

- `ClassroomOverlay.Core`：跨平台核心逻辑。转写事件模型、`IAsrAdapter` 供应商隔离、`MockAsrAdapter`、`SherpaOnnxAsrAdapter`、确定性 `TextCleaner`、`TranscriptionSession`。
- `ClassroomOverlay.App`：Windows WPF 浮层与 Win32 互操作。全局快捷键、置顶/不抢焦点窗口、麦克风捕获（NAudio）、控件。
- `IAsrAdapter` 把识别供应商与 UI 解耦；`VolcengineAsrAdapter` 是当前主线，`sherpa-onnx` 本地适配器与 Mock 用于离线/测试。

```
IAudioSource (Core 抽象)  ← NAudioMicSource (Windows 实现)
        ↓
SherpaOnnxAsrAdapter ─┐
VolcengineAsrAdapter ──┼─→ IAsrAdapter ─→ TranscriptionSession ─→ WPF Overlay
MockAsrAdapter ────────┘
                                  │              │
                              TextCleaner   StableText / PendingText
```

## 验收状态（截至 2026-08-17）

| # | 验收条件 | 状态 |
|---|---------|------|
| 1 | Windows 程序构建和启动 | Windows 实机已成功启动并完成界面截图（2026-08-17 用户反馈） |
| 2 | 全局快捷键显示/隐藏/开始/停止 | **Windows 实机已验证，全部正常**（2026-08-17 用户反馈） |
| 3 | 置顶、可移动、显示不抢焦点 | 代码实现（Topmost + DragMove + WS_EX_NOACTIVATE），未在 Windows 冒烟 |
| 4 | 开始/停止/固定/清空/复制/原文切换 | **用户反馈时已显示的功能均已在 Windows 11 实机验证**（2026-08-17） |
| 5 | Mock 按时间顺序输出 partial/final | 已实现并有测试 |
| 6 | 本地适配器读麦克风并中文流式转写，记录模型与许可 | 适配器与元数据已实现；流式中文转写已在本机用真实模型+文件音频验证（产出 partial 与 final）；真实麦克风采集仍待 Windows 冒烟 |
| 7 | UI 区分临时尾句和稳定文本 | 已实现并有会话级测试；上一版已在 Windows 渲染，本次 UI 改版待复验 |
| 8 | 整理器只对 final、保守删除口头语、补标点、按首先/其次/第一/第二分段 | 已实现并有测试 |
| 9 | 每次整理生成修改记录，不确定保留原文 | 已实现并有测试 |
| 10 | ≥30 条整理器测试，不新增知识、不删实质信息 | 44 条整理器测试 + 不变式测试 |
| 11 | dotnet test 全通过、Windows 构建通过、可重复启动步骤 | 63 项测试通过；上一版解决方案在 macOS 用官方 SDK 交叉编译通过，本次 UI 与火山适配器待 Windows 构建复验；启动步骤见下 |
| 12 | Windows 环境冒烟测试（快捷键/置顶/不抢焦点/麦克风） | **部分通过**：Windows 11 上原已显示功能与全局快捷键均正常；真实录音及语音转文字仍未测试 |
| 13 | 面板透明度调节 | 已实现 55%—95% 背景透明度调节，文字保持不透明；待 Windows 11 复验 |
| 14 | 无终端快速启动 | 已实现自包含发布、桌面/开始菜单快捷方式、登录后静默启动与单实例唤醒；待 Windows 11 安装验证 |
| 15 | 火山引擎双向流式识别 2.0 | 已实现 API Key 鉴权、二进制 WebSocket 协议、16 kHz PCM 采集、二遍识别与 final 去重；离线协议测试通过，真实 API 尚未验收 |

本轮刻意不做：大模型改写、多学生声纹、课堂评价/答案评分、历史数据库、硬件按钮、联网自动更新与对外发布。

## 下一步主线：火山引擎真实语音验收

1. 按[火山引擎双向流式语音识别 WebSocket 文档](https://www.volcengine.com/docs/6561/2630027?lang=zh)开通流式语音识别模型 2.0（时长版资源 `volc.seedasr.sauc.duration`），并在[API Key 管理](https://console.volcengine.com/speech/new/setting/apikeys?projectName=default)生成新控制台 API Key。
2. 在 Windows 双击 `安装课堂转写.cmd`；打开软件后点击“API 设置”，输入 API Key。密钥输入不会回显，并以 Windows DPAPI 加密保存到当前账户的 `%LOCALAPPDATA%\ClassroomOverlay\secrets`，不会写入仓库或快捷方式参数。
3. 保存后无需重启，先做 30—60 秒管线冒烟：开始后出现临时文本，静音约 800 ms 后进入稳定文本，停止后释放麦克风且无崩溃。
4. 再用真实课堂距离和背景噪声做 10—15 分钟测试，记录首字延迟、稳定延迟、漏字、重复文本、专有名词、断句和实际用量。

## 本机已验证（macOS，非 Windows）

- 历史工具链：macOS arm64 + 官方 .NET 8.0.130 SDK。Homebrew 的 `dotnet@8` 不含 `Microsoft.NET.Sdk.WindowsDesktop`；当前机器只检测到 Homebrew SDK，因此本次 UI 改版无法在 macOS 重复 WPF 交叉编译。
- 上一版 `dotnet build ClassroomOverlay.sln`：0 警告、0 错误；本次 UI 改版未重复 WPF 交叉编译。
- `dotnet test tests/ClassroomOverlay.Core.Tests/ClassroomOverlay.Core.Tests.csproj`：63/63 通过（含火山协议、结果去重、配置前置检查）。
- sherpa-onnx 流式识别：用 `say` 生成中文语音 → 16 kHz PCM → `SherpaOnnxAsrAdapter`，真实模型 `sherpa-onnx-streaming-zipformer-zh-14M-2023-02-23` 输出 10 个 partial 与 1 个 final：“今天我们来学习地球的自传和公转”。模型把“自转”误听为同音“自传”，属识别准确度现象，不是管线错误。
- 仍未验证：Windows 上的置顶、不抢焦点、真实麦克风采集、语音转文字与本次 WPF 界面改版。

## 整理器规则（确定性，不调模型）

1. 只处理 `final` 文本；`partial` 不进入整理器。
2. 保守删除**独立**口头语：`嗯`、`呃`、`额` 及其重复形式。仅当它们被标点/空白/行首尾隔开时才删除；`额外`、`那个问题` 等不会被误删。
3. 标点整理：合并连续相同标点、删除句末标点后或段首的多余停顿。
4. 补标点：句尾补 `。`；在 `首先/其次/第一/第二/…` 后补逗号。
5. 分段：在 `首先/其次/第一/第二/…` 前插入换行；`第一/第二` 仅在后面是句子开头词时才触发，避免拆开 `第一名/第一天/第一重要` 等。
6. 每次修改都生成 `CleanerEdit`（种类、删去的原文、插入的新文、原因）；不确定就保留原文。

## 环境要求

- Windows 10/11，64 位。
- .NET 8 SDK（`global.json` 已固定 8.0 系列）。
- 火山引擎主线需要可用网络、已开通的语音识别服务和 API Key；麦克风音频会发送到火山引擎处理。
- 仅本地 sherpa-onnx 识别时需要下载模型（见 `docs/models-and-licenses.md`）；Mock 模式无需模型、无网络。

## 构建与测试（在 Windows 上）

```powershell
dotnet restore
dotnet build ClassroomOverlay.sln
dotnet test tests/ClassroomOverlay.Core.Tests/ClassroomOverlay.Core.Tests.csproj
```

## 启动

### 日常快速启动（推荐）

1. 在 Windows 11 上双击仓库根目录的 `安装课堂转写.cmd`，只需执行一次；当前默认安装火山引擎 2.0 主线。
2. 安装脚本会把自包含可执行程序发布到 `%LOCALAPPDATA%\ClassroomOverlay`，并创建桌面、开始菜单和登录启动快捷方式。首次打开后在软件内点击“API 设置”完成配置。
3. 以后登录 Windows 后程序会在后台静默运行；按 `Ctrl+Alt+O` 即可唤醒，无需打开终端。
4. 如果程序已退出，双击桌面“课堂转写”即可启动；重复双击会唤醒现有窗口，不会启动第二份。

API Key 可直接在软件的“API 设置”中新增、更换或删除；`配置火山引擎API.cmd` 保留为命令行备用入口。若要切换到本地模型分支，安装时执行：

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\install-windows.ps1 `
  -Provider Local `
  -ModelDirectory C:\models\zh-14m
```

要安装 Mock 演示可传 `-Provider Mock`。如不需要登录后自动常驻，可添加 `-NoStartup`。

### 开发调试启动

默认 Mock 演示：

```powershell
dotnet run --project src/ClassroomOverlay.App/ClassroomOverlay.App.csproj
```

火山引擎 2.0（启动后在软件中点击“API 设置”）：

```powershell
dotnet run --project src/ClassroomOverlay.App/ClassroomOverlay.App.csproj -- `
  --provider volcengine
```

切到本地 sherpa-onnx（把模型文件放进 `C:\models\zh-14m`）：

```powershell
dotnet run --project src/ClassroomOverlay.App/ClassroomOverlay.App.csproj -- `
  --model-dir C:\models\zh-14m `
  --model-name sherpa-onnx-streaming-zipformer-zh-14M-2023-02-23 `
  --model-license Apache-2.0
```

## 操作

- 快捷键：`Ctrl+Alt+O` 显示/隐藏，`Ctrl+Alt+S` 开始，`Ctrl+Alt+X` 停止。
- 界面按钮：开始、停止、API 设置、固定（锁定拖动）、清空、复制、原文/整理切换、面板透明度。
- 拖动窗口顶部区域移动浮层；锁定位置后不可拖动。

## 已知限制

- Windows 11 上已显示功能和全局快捷键均已验证；真实麦克风采集与语音转文字仍未验证。
- 火山引擎接入目前通过离线协议测试，尚未使用真实账户、配额和课堂音频完成端到端验证；计费、网络抖动和服务端错误码需在实测中确认。
- 自包含安装、登录后静默常驻和单实例唤醒已实现，仍待 Windows 11 实机安装验证。
- 本次界面将 Windows 11 DWM 真实圆角与 Windows 10 窗口区域裁剪作为双路径修复；实际磨玻璃、圆角和字体清晰度仍需 Windows 实机截图复验。
- 交叉编译只验证了 WPF 项目能编译成托管程序集，不产出可在 macOS 上运行的 Windows 可执行文件。
- 整理器按 `final` 段独立补句尾标点，若上游把一句切成多个 final 段，可能多出句号；这属于已知简化。
- `首先/其次` 分段是强启发式，`我们首先看看` 这类把“首先”当副词的句子会被分段，属于确定性规则的已知边界。
