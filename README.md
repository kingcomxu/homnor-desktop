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

双击 `HomnorDesktop.exe`。首次使用可通过界面打开小程序导出的数据 ZIP。

程序数据存放在 `%APPDATA%\Homnor\data\`，WebView2 用户数据存放在 `%APPDATA%\Homnor\WebView2\`，不再写入 exe 所在目录。首次运行会自动把 exe 同目录旧 `data/` 的内容复制过去（不覆盖已有文件；原目录保留，确认无误后可自行删除）。旧的 `HomnorDesktop-*.exe.WebView2` 目录只是浏览器缓存，可直接删除。

## 目录结构

- `src/`：C# 源码与前端资源（`web/index.html`、模板、图标等）
- `build.ps1`：编译脚本
- `lib/`：WebView2 运行库（不入库，构建前自备）
- `%APPDATA%\Homnor\data\`：运行数据（不入库）

## 隐私说明

`%APPDATA%\Homnor\data\` 目录包含真实照片、证件与结构化个人信息，**不随本仓库分发**，请自行妥善保管。备份或迁移时只需处理这个目录。

## 自动构建与发布（Gitee Release）

本项目通过 GitHub Actions 在 Windows 云主机上执行 `build.ps1`，再把生成的单文件 exe 发布到 Gitee 仓库的 Release 页面，用户可直接下载。Gitee Go 官方只提供 Linux 构建机，无法编译 WinForms，因此构建环节放在 GitHub（公开仓库免费），发布仍落在 Gitee。

### 一次性配置

1. **把代码同步到 GitHub**：当前仓库只关联了 Gitee。若还没有 GitHub 仓库，可新建同名仓库并添加为第二个远程（示例）：

   ```bash
   git remote add github git@github.com:<你的用户名>/homnor-desktop.git
   git push github main --tags
   ```

   每次发版前确保 GitHub 上的代码 / tag 是最新的（Gitee → GitHub 镜像同理）。
2. **准备 Gitee 私人令牌**：gitee.com → 设置 → 私人令牌，权限勾选 `projects` / `releases`（能创建 Release 与上传附件即可）。
3. **配置 GitHub Secrets**：GitHub 仓库 → Settings → Secrets and variables → Actions → New repository secret，新增 `GITEE_TOKEN`，值为上面的私人令牌。
   - 可选：同页面的 Variables 中新增 `GITEE_OWNER` / `GITEE_REPO`，覆盖默认值 `kingcomxu` / `homnor-desktop`。

### 手动发版

1. GitHub 仓库 → Actions → 选择 **Release（构建并发布到 Gitee）** → **Run workflow**。
2. 填写参数：
   - `tag`：版本号，如 `1.0.0`（自动补 `v` 前缀）；
   - `ref`：构建所用的分支或标签，留空则使用触发时所选的 ref；
   - `prerelease`：是否标记为预发布；
   - `notes`：更新说明，留空使用默认模板。
3. 等待流程完成（约 1–3 分钟），到 Gitee 仓库 **Releases** 页面下载 `HomnorDesktop-vX.Y.Z.zip`，解压后运行里面的 exe（zip 内附 `.sha256` 校验文件；Release 页面另有单独的 `.sha256` 文件可下载）。

说明：

- 发布产物打包为 zip，避免直接下载 exe 时 Windows 的下载限制；若解压后仍提示受保护，右键 exe → 属性 → 勾选“解除锁定”。
- 工作流会自动从 NuGet 下载 WebView2 SDK（当前固定 `1.0.4370.26`）补全 `lib/webview2`，无需本地准备。
- 同名 tag 在 Gitee 不存在时会自动创建（基于所构建提交，失败则回退到 `main`）；同 tag 已有的 Release 会被删除重建，可安全重跑。
- Gitee 流水线页面无法直接触发 GitHub Actions；如需“在 Gitee 页面点一下就发版”，可再单独配置一个 Gitee Go 触发器来调用本工作流。

## 许可

MIT License，详见 [LICENSE](LICENSE)。
