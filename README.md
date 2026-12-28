<p align="center">
  <img src="docs/overview.png" width="100%" alt="随手兜 · Handy Pocket。主窗口里同时收着集合时间、野餐清单和一张图片。">
</p>

<p align="center">
  <a href="https://github.com/zbtzbt9991/Handy-Pocket/releases/latest/download/Handy-Pocket-Windows-x64.zip"><img src="docs/download.png" width="240" alt="下载最新 Windows x64 版 ZIP"></a>
</p>

<p align="center">
  Windows 10 / 11 · 64 位 · 解压即用 · 离线运行
</p>

<p align="center">
  <a href="docs/GUIDE.md">使用指南</a> &nbsp;·&nbsp;
  <a href="https://github.com/zbtzbt9991/Handy-Pocket/releases">版本下载</a> &nbsp;·&nbsp;
  <a href="docs/CHANGELOG.md">更新日志</a> &nbsp;·&nbsp;
  <a href="https://github.com/zbtzbt9991/Handy-Pocket/issues">反馈问题</a>
</p>

**随手兜（Handy Pocket）** 是一个能停在桌面角落的小口袋。照片和清单散在不同文件夹里？边找边往兜里放，找齐后一次拖进聊天窗口。

## 第一次使用

1. 下载 [Handy-Pocket-Windows-x64.zip](https://github.com/zbtzbt9991/Handy-Pocket/releases/latest/download/Handy-Pocket-Windows-x64.zip)，解压后双击 `随手兜.exe`。
2. 点窗口上方的 **小兜**，把不同文件夹里的文件拖进蓝色口袋。
3. 单击小兜展开，按住 <kbd>Ctrl</kbd> 逐个点选文件，再把其中一个拖到支持文件拖放的窗口。选中的文件会一起带过去。

## 三个常用快捷键

| 快捷键 | 操作 |
| --- | --- |
| <kbd>Ctrl&nbsp;+&nbsp;Alt&nbsp;+&nbsp;D</kbd> | 呼出或收起随手兜 |
| <kbd>Ctrl&nbsp;+&nbsp;Alt&nbsp;+&nbsp;Q</kbd> | 收下刚复制的文字、链接、图片或文件 |
| <kbd>Ctrl&nbsp;+&nbsp;Alt&nbsp;+&nbsp;S</kbd> | 跨屏框选截图，或双击截取当前屏幕 |

截图后，点图片旁的**文字图标**就能在本机提取文字。点**图钉**可以把图片或便签贴在其他窗口上方，方便边看边写。

**数据保存在本机。** 只收下你主动放入的内容。外部文件只记路径，原件移走后可能找不到。[保存与清理](docs/GUIDE.md#保存与清理)

## 从源码运行

在 64 位 Windows 上准备好 .NET Framework 4.8，在仓库根目录打开 PowerShell。

```powershell
.\build.ps1
.\Pocket.exe
```

[编译与测试](docs/BUILD.md) · [应用源码](src/) · [图标与插画](assets/) · [测试代码](tests/)
