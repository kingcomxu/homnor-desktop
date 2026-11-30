# 家有奖状 · 桌面端（Homnor Desktop）

基于 WinForms + WebView2 的入学简历桌面工具。读取小程序导出的数据 ZIP，浏览孩子档案、奖状库、常用证件，并生成 / 导出入学简历。

## 功能

- 孩子档案切换（带头像的下拉选择器），首页统计按当前孩子计算
- 奖状库、常用证件浏览与大图查看
- 入学简历自动排版，多页上下滚动预览，支持导出 PDF
- 直接打开小程序导出的数据 ZIP

## 构建环境

- Windows
- .NET Framework 4.x（使用 `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`）
- WebView2 Runtime（运行时需要，缺失会提示）

## 构建步骤

1. 准备 WebView2 运行库目录 `lib/webview2/`，至少包含：
   - `Microsoft.Web.WebView2.Core.dll`
   - `Microsoft.Web.WebView2.WinForms.dll`
   - `WebView2Loader.x86.dll`
   - `WebView2Loader.x64.dll`
   - `WebView2Loader.arm64.dll`

   可从已安装的 WebView2 Runtime 或官方分发包获取，本仓库不收录这些二进制。
2. 运行编译脚本：

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
   ```

3. 产物：`HomnorDesktop.exe`。

## 运行

双击 `HomnorDesktop.exe`。首次使用可通过界面打开小程序导出的数据 ZIP，或直接使用 exe 同目录下的 `data/` 目录。

## 目录结构

- `src/`：C# 源码与前端资源（`web/index.html`、模板、图标等）
- `build.ps1`：编译脚本
- `lib/`：WebView2 运行库（不入库，构建前自备）
- `data/`：运行数据（不入库）

## 隐私说明

`data/` 目录包含真实照片、证件与结构化个人信息，**不随本仓库分发**，请自行妥善保管，切勿提交到任何公开仓库。

## 许可

MIT License，详见 [LICENSE](LICENSE)。
