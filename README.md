# 课堂实时口语可视化工具（第一轮技术原型）

把课堂上的实时语音转成一段可以边听边看的浮层文本：稳定的已提交内容，与尚未稳定的临时尾句分开显示；文本只做确定性整理，不调用云端 API，也不调用大模型改写。

## 架构主线

- `ClassroomOverlay.Core`：跨平台核心逻辑。转写事件模型、`IAsrAdapter` 供应商隔离、`MockAsrAdapter`、`SherpaOnnxAsrAdapter`、确定性 `TextCleaner`、`TranscriptionSession`。
- `ClassroomOverlay.App`：Windows WPF 浮层与 Win32 互操作。全局快捷键、置顶/不抢焦点窗口、麦克风捕获（NAudio）、控件。
- `IAsrAdapter` 把识别供应商与 UI 解耦；默认先跑 `MockAsrAdapter`，配置模型目录后切到 `sherpa-onnx` 本地适配器。

```
IAudioSource (Core 抽象)  ← NAudioMicSource (Windows 实现)
        ↓
SherpaOnnxAsrAdapter ─┐
MockAsrAdapter ───────┴─→ IAsrAdapter ─→ TranscriptionSession ─→ WPF Overlay
                                  │              │
                              TextCleaner   StableText / PendingText
```

## 验收状态（截至 2026-08-17）

| # | 验收条件 | 状态 |
|---|---------|------|
| 1 | Windows 程序构建和启动 | 编译通过（macOS 交叉编译验证）；Windows 上启动未验证 |
| 2 | 全局快捷键显示/隐藏/开始/停止 | 代码实现，未在 Windows 冒烟 |
| 3 | 置顶、可移动、显示不抢焦点 | 代码实现（Topmost + DragMove + WS_EX_NOACTIVATE），未在 Windows 冒烟 |
| 4 | 开始/停止/固定/清空/复制/原文切换 | 代码实现，未在 Windows 冒烟 |
| 5 | Mock 按时间顺序输出 partial/final | 已实现并有测试 |
| 6 | 本地适配器读麦克风并中文流式转写，记录模型与许可 | 适配器与元数据已实现；流式中文转写已在本机用真实模型+文件音频验证（产出 partial 与 final）；真实麦克风采集仍待 Windows 冒烟 |
| 7 | UI 区分临时尾句和稳定文本 | 已实现并有会话级测试；UI 渲染未在 Windows 冒烟 |
| 8 | 整理器只对 final、保守删除口头语、补标点、按首先/其次/第一/第二分段 | 已实现并有测试 |
| 9 | 每次整理生成修改记录，不确定保留原文 | 已实现并有测试 |
| 10 | ≥30 条整理器测试，不新增知识、不删实质信息 | 44 条整理器测试 + 不变式测试 |
| 11 | dotnet test 全通过、Windows 构建通过、可重复启动步骤 | 54 项测试通过；解决方案在 macOS 用官方 SDK 交叉编译通过（0 警告 0 错误，非 Windows 实机构建）；启动步骤见下 |
| 12 | Windows 环境冒烟测试（快捷键/置顶/不抢焦点/麦克风） | **未做：当前无可用 Windows 环境，按约定停在该验收门前，不假定通过** |

本轮刻意不做：云端 API、大模型改写、多学生声纹、课堂评价/答案评分、历史数据库、硬件按钮、自动更新与发布。

## 本机已验证（macOS，非 Windows）

- 工具链：macOS arm64 + 官方 .NET 8.0.130 SDK。Homebrew 的 `dotnet@8` 不含 `Microsoft.NET.Sdk.WindowsDesktop`，因此用官方 SDK 做 WPF 交叉编译。
- `dotnet build ClassroomOverlay.sln`：0 警告、0 错误。
- `dotnet test tests/ClassroomOverlay.Core.Tests/ClassroomOverlay.Core.Tests.csproj`：54/54 通过。
- sherpa-onnx 流式识别：用 `say` 生成中文语音 → 16 kHz PCM → `SherpaOnnxAsrAdapter`，真实模型 `sherpa-onnx-streaming-zipformer-zh-14M-2023-02-23` 输出 10 个 partial 与 1 个 final：“今天我们来学习地球的自传和公转”。模型把“自转”误听为同音“自传”，属识别准确度现象，不是管线错误。
- 仍未验证：Windows 上的启动、快捷键、置顶、不抢焦点、真实麦克风采集与 WPF 实际渲染。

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
- 仅本地 sherpa-onnx 识别时需要下载模型（见 `docs/models-and-licenses.md`）；默认 Mock 模式无需模型、无网络。

## 构建与测试（在 Windows 上）

```powershell
dotnet restore
dotnet build ClassroomOverlay.sln
dotnet test tests/ClassroomOverlay.Core.Tests/ClassroomOverlay.Core.Tests.csproj
```

## 启动

默认 Mock 演示：

```powershell
dotnet run --project src/ClassroomOverlay.App/ClassroomOverlay.App.csproj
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
- 界面按钮：开始、停止、固定（锁定拖动）、清空、复制、原文/整理切换。
- 拖动窗口顶部蓝色标题栏移动浮层；固定后不可拖动。

## 已知限制

- 本仓库第一轮在 macOS 上完成代码与测试验证；Windows 侧的快捷键、置顶、不抢焦点、麦克风四项冒烟测试尚未执行，不能视为已通过。
- 交叉编译只验证了 WPF 项目能编译成托管程序集，不产出可在 macOS 上运行的 Windows 可执行文件。
- 整理器按 `final` 段独立补句尾标点，若上游把一句切成多个 final 段，可能多出句号；这属于已知简化。
- `首先/其次` 分段是强启发式，`我们首先看看` 这类把“首先”当副词的句子会被分段，属于确定性规则的已知边界。
