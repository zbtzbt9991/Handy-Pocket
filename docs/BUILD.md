# 编译与测试

[返回首页](../README.md) · [使用指南](GUIDE.md)

## 开发环境

随手兜使用 C# 和 WPF，目标平台为 64 位 Windows。编译脚本会调用 .NET Framework 4.8 的系统 C# 编译器，引用 Windows 系统元数据，并把图标和插画打包进程序。OCR 测试需要本机已安装简体中文文字识别语言。

## 编译桌面程序

在仓库根目录打开 PowerShell。

```powershell
.\build.ps1
.\Pocket.exe
```

默认输出为仓库根目录的 `Pocket.exe`。若要使用发布版文件名，可运行 `.\build.ps1 -Output '.\随手兜.exe'`。自定义输出目录需事先创建，相对路径按仓库根目录解析。

## 运行测试

下面的命令会把测试程序和生成的文件都放进 Git 忽略的 `test-output` 目录。

```powershell
New-Item -ItemType Directory -Path .\test-output -Force | Out-Null
.\build.ps1 -Check -Output '.\test-output\check.exe'
Push-Location -LiteralPath .\test-output
try {
    .\check.exe
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed' }
} finally {
    Pop-Location
}
```

测试会写入模拟记录和界面预览，不读取真实剪贴板或截取桌面。模拟显示器测试覆盖不同缩放比例、负坐标、跨屏拖动和取消操作。涉及显示器或显卡的兼容性问题仍需在对应硬件上验证。

## 目录索引

| 位置 | 内容 |
| --- | --- |
| [src/](../src/) | 主窗口、菜单、收纳记录、截图、OCR 与贴屏实现 |
| [assets/](../assets/) | 图标源文件、Windows 图标和内嵌插画 |
| [tests/](../tests/) | 应用回归测试、像素校验和截图窗口交互测试 |
| [docs/](./) | 使用指南、更新记录、编译说明和界面预览 |
| [build.ps1](../build.ps1) | 编译入口，只有指定 `-Check` 时才会加入测试源码 |

本项目使用 OpenAI Codex 辅助开发。应用运行时使用本机 Windows 组件，无需 API 密钥。
