# GPT Desktop

面向 Windows 触摸大屏的非官方 ChatGPT 桌面客户端。使用系统 Microsoft Edge 打开 [ChatGPT 官方网页](https://chatgpt.com/)，通过 Skyline CLI 管理连接，提供大尺寸触控按钮、深浅色主题和系统托盘。

**Windows x64** · **C# / WPF / .NET 10** · [开发预览版](https://github.com/SQGTteacher/GPT-Desktop/releases/tag/0.1.0) · [反馈问题](https://github.com/SQGTteacher/GPT-Desktop/issues)

## 下载

当前应用版本为 **0.1.4**。关闭 ChatGPT 主窗口后自动退出，复用的 VPN 连接不受影响。安装时可选择当前用户可写的空目录或已有安装目录。更换安装路径前建议先卸载旧版。

| Windows 10 / 11 x64 | 大小 | 使用方式 |
| --- | ---: | --- |
| [下载安装程序 EXE](https://raw.githubusercontent.com/SQGTteacher/GPT-Desktop/main/downloads/GPTDesktop-0.1.4-Setup-x64.exe) | 69.3 MiB | 为当前用户安装，创建桌面和开始菜单快捷方式 |
| [下载免安装包 ZIP](https://raw.githubusercontent.com/SQGTteacher/GPT-Desktop/main/downloads/GPTDesktop-0.1.4-Windows-x64.zip) | 约 71 MiB | 完整解压后运行 `GPTDesktop.exe` |

两个版本都包含 .NET 10 运行时。安装版默认在缺失时从官方 Release 下载 Skyline CLI，校验 SHA-256 后静默安装，需确认 UAC。可在组件页取消。已有 CLI 会跳过。卸载 GPT Desktop 不会卸载 Skyline。免安装 ZIP 需自行安装 CLI。请确认已安装 [Microsoft Edge](https://www.microsoft.com/edge/download) 和 [Skyline CLI 3.1.5 x64](https://github.com/skyline-projext/skylinevpn-cli/releases/tag/v3.1.5)，并准备可用的 Skyline 账号。

> 安装程序未签名。0.1.4 仍待 Windows 实机验证。请核对文件来源和校验值，保留 Windows 安全保护。

## 首次使用

1. 如使用 ZIP 或自动安装失败，按 Skyline 官方说明校验并安装完整的 Windows CLI 包。请勿单独复制 `skyline.exe`。如已安装，请检查「网络」页检测到的程序路径。
2. 运行 GPT Desktop。若 Skyline 尚未登录，在「账号」页完成登录。ChatGPT 的登录和验证均在 Edge 内进行，无需 OpenAI API 密钥。
3. 在「网络」页刷新节点，核对目标后点击「连接 Smart」，再点击「打开 ChatGPT」。后续启动默认自动连接并打开网页。
4. 双击托盘图标返回主窗口，右键打开设置或退出。升级前请先从托盘退出旧版。

## VPN 和节点选择

- 当 Skyline 官方客户端已连接时，直接复用，保留当前节点与模式。
- 新建 Smart 连接时，按完整名称选择新加坡节点14，并用 `nodeid` 核对实际连接。找不到唯一可用的目标时停止。
- 仅在能确认由本程序建立且归属未改变时允许断开。关闭主窗口时自动断开受管连接，手动退出时按设置处理。

若要从官方客户端切换到本程序的固定节点，请先自行断开官方客户端连接。Smart 分流也可能影响其他应用的流量。

## 使用边界

本项目由个人独立开发，与 OpenAI、Microsoft 和 Skyline 无官方隶属关系。请遵守当地法规和相关服务条款。公开提交问题时，请移除账号、令牌、服务器地址和个人路径，不要上传浏览器配置目录或未经脱敏的 CLI 输出。

[架构说明](docs/Architecture.md) · [测试记录与待验收项目](docs/TestReport.md)

## 窗口和网络

- 单个专用 Edge 窗口默认隐藏宿主栏。再次运行程序或双击托盘图标可返回主窗口。右键托盘图标可打开设置和退出。关闭 ChatGPT 主窗口会退出整个程序。原生 Edge 支持的全屏可用 F11 切换。
- 顶栏按**专用 Edge 顶层窗口**计数。原生窗口内部的多个标签仍由 Edge 管理。外部网页请通过 Edge 的地址栏确认网址和证书。宿主不读取 URL、不劫持登录、不注入脚本，不保证每条外链都单独开窗。缩放、下载、复制链接、前进后退与权限在 Edge 内操作。
- 只有会话证据完整时才允许断开受管连接。关闭主窗口时自动断开受管连接，手动退出时按设置处理。其他会话请在原客户端管理。断线时仅阻止宿主新开 ChatGPT，原网页不会自动刷新。浏览器、系统和其他应用仍可能直连。Smart 会影响其他符合规则的流量。没有系统级 Kill Switch。
- 断网后，只有已确认受管且能找回原节点的连接才会有限重试。监测间隔通常为 20 秒。账号失效、节点改名、未知服务状态或节点不唯一时，应检查账号套餐和真实节点列表。
- 发现「专用配置已有窗口」时请只关闭此应用的专用窗口。不要删除锁文件或强制结束日常 Edge。企业策略覆盖 UserDataDir 时程序拒绝启动受管浏览器。
- 从「维护」可查看日志、导出脱敏诊断或重置设置。专用 Edge 的清理入口需先打开网页，再在宿主和 Edge 内分别确认。更新应用时保留用户数据。卸载前先关闭开机启动，再通过托盘退出并移除解压目录。

## 数据和限制

宿主使用 `%LOCALAPPDATA%\GPTDesktop`。Config 放设置及备份，BrowserData 是专用 Edge 持久化目录，Logs 仅记时间和异常类型。日志轮转在写入时执行。浏览器会自行保留 Cookie、历史和网站存储。登录可能因服务端策略过期。请勿分享 BrowserData。密码只短暂存在内存和 CLI 标准输入，宿主不保存凭据，因此没有另建 DPAPI 凭据库。账号标识按官方参数传入，可能出现在本机进程列表。

宿主没有开发者遥测或自动上传。调用 CLI 时设置 SKYLINE_CLI_NO_REPORT=1。Edge、Skyline、ChatGPT 的网络、隐私与遥测由各自产品控制。程序未实现 VPN 协议、浏览器扩展、网页调试接口、全局网络阻断或自定义证书。

## 从源码构建

使用 .NET 10 SDK，在解压出的解决方案根目录执行。首次还原需访问官方 NuGet。

```powershell
dotnet restore
dotnet build -c Release
dotnet test -c Release
dotnet publish src/App/GPTDesktop.App.csproj -c Release -r win-x64 --self-contained true -o artifacts/win-x64
```

也可运行 scripts/build.ps1 或 scripts/publish.ps1，后者会生成两种本地发布包。Windows 端可在发布目录执行 `.\check-ui.ps1 -Count 20`。仅在系统执行策略允许时使用，亦可直接运行 `.\GPTDesktop.exe --check-ui`。该路径只加载 WPF 页面和主题，完成后自动退出，不执行 VPN 或浏览器操作。

源码中 src/Core 为协议、配置和策略，src/App 为 WPF、Win32 与服务编排，tests 为 xUnit 测试。源码附 docs/Architecture.md 和 docs/TestReport.md。

程序图标取自 [ChatGPT 网站图标](https://chatgpt.com/cdn/assets/startup-v2/optimized/assets/favicon-180x180.9e0103ce69.png)，相关标识归 OpenAI 所有。本项目为非官方客户端。
