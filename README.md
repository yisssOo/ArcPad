# ArcPad

ArcPad 是一个 Windows 11 x64 的 DualSense 手柄适配工具，支持 Xbox 360 虚拟手柄、键鼠映射和混合模式。使用方法见 [README.txt](README.txt)。

## 从源码构建

本仓库不包含编译生成的程序或离线分享包。构建脚本需要内嵌安装器：从 [ViGEmBus 官方 v1.22.0 发布页](https://github.com/nefarius/ViGEmBus/releases/tag/v1.22.0) 获取 ViGEmBus_1.22.0_x64_x86_arm64.exe，核对发布者的数字签名，把它放在 build.cmd 同一目录，再运行 build.cmd test。ViGEmBus 已停止维护。

ViGEmClient.dll 是构建依赖，第三方许可见 THIRD-PARTY.txt 与 ViGEmBus-LICENSE.txt。
