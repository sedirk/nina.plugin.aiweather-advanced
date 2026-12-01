# Sky Sentinel 1.37.0.0

## 本版更新

- **本地模型**。本地分析、在线失败后的回退，以及与在线教师对比的影子分析，现在都使用 MobileNetV3 v2。安装包自带 ONNX 模型，在 CPU 上运行。原有数据集保留采集时的模型标识。
- **Gemini 免费轮询**。默认顺序的前四项依次为 3.5 Flash Lite、3.1 Flash Lite、4 Hydrogen、3.8 Flash。升级时，如果已保存的模型池缺少 Hydrogen，就把它插入 3.8 Flash 前，保留其他模型的相对顺序。[Google 模型文档](https://aistudio.google.com/docs/models/gemini-4-hydrogen)
- **监控面板与检查间隔**。预览图与本次分析结果一一对应，修复面板落后一帧的问题。安全判断可在预览图写盘前生效。已连接时更改检查间隔，下一次检查按新间隔执行。两项修复根据 Michele Bergo 的 AI Weather 1.16.1.0 移植。[上游提交](https://github.com/michelebergo/nina.plugin.aiweather/commit/6fb039ea4a01a6a6932e085d9e1128ed0f5b827b)

## Local model evaluation

Both versions were evaluated on the same 488 frames from nine held-out nights on the training site's camera. The reference combines online teacher labels and visual review of large disagreements.

| Metric | v1 | v2 |
| --- | ---: | ---: |
| Mean absolute cloud-cover error, percentage points | 9.74 | 5.57 |
| Weather classification accuracy | 54.3% | 77.5% |
| False safe / false unsafe at a 70% cloud threshold | 27 / 3 | 25 / 0 |
| False safe / false unsafe at an 80% cloud threshold | 6 / 48 | 11 / 26 |

The threshold counts use single frames with cloud, rain and fog labels. The 80% threshold admitted five more frames marked unsafe. Only two training frames were labelled rainy, and the validation and test sets had no rainy frames, so rain detection sensitivity remains unmeasured. [Detailed evaluation](https://github.com/sedirk/nina.plugin.aiweather-advanced/blob/1.37.0.0/ModelAssets/skysentinel_mobilenetv3_v2.metrics.json)

## Installation

Use the Windows x64 plugin ZIP attached to this release. Exit N.I.N.A. before replacing the Sky Sentinel plugin directory, then restart. The plugin uses the same identity and settings group as 1.36.0.1. [Installation and migration guide](https://github.com/sedirk/nina.plugin.aiweather-advanced/blob/1.37.0.0/docs/RELEASE_1.36.0.1.md)
