# 本地识别模型与许可信息

本项目的本地识别通过官方 NuGet 包 `org.k2fsa.sherpa.onnx`（当前固定 `1.13.5`）接入，运行时不联网。该包是 sherpa-onnx 的托管绑定 + 各平台原生运行时。

## sherpa-onnx 库

- 项目：https://github.com/k2-fsa/sherpa-onnx
- NuGet：https://www.nuget.org/packages/org.k2fsa.sherpa.onnx
- 许可：Apache-2.0（sherpa-onnx 代码）。

## 推荐中文流式模型

用于 `ClassroomOverlay.Core.Asr.SherpaOnnxAsrAdapter` 的推荐模型（transducer 流式结构）：

- 模型名：`sherpa-onnx-streaming-zipformer-zh-14M-2023-02-23`
- 来源：https://huggingface.co/csukuangfj/sherpa-onnx-streaming-zipformer-zh-14M-2023-02-23
- 许可：Apache-2.0（模型卡 `license: apache-2.0`；由 icefall 模型转换而来）。
- 需要的文件（放在同一目录，适配器按文件名查找）：
  - `encoder-epoch-99-avg-1.onnx`
  - `decoder-epoch-99-avg-1.onnx`
  - `joiner-epoch-99-avg-1.onnx`
  - `tokens.txt`

模型文件较大，**没有**提交进本仓库；使用本地识别前由使用者自行下载并核对许可。`SherpaOnnxAsrAdapter.Metadata` 会把模型名、版本、许可、许可链接、来源和本地路径记录为可审计的字符串，`README` 里的 `--model-*` 参数可显式传入这些信息。

## 许可注意

- sherpa-onnx 代码是 Apache-2.0，但它支持不同来源的模型；每个模型的许可由模型作者提供，使用者需单独核对。
- 本原型不内置、不重新分发任何模型权重。
