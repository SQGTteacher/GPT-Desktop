# GPT Desktop｜Windows x64 预览版

## 0.1.3 更新

当 Skyline 官方客户端占用连接时，直接复用，节点与模式由官方客户端控制。需要程序建立新加坡节点14 的 Smart 连接时，请先在官方客户端自行断开。程序通过完整名称连接，并比对节点列表、连接回执及状态中的 nodeid。已有 CLI 会话不会被自动认领。

## 0.1.2 更新

启动和连接不再核对固定哈希，请确认使用可信的官方安装路径。仅在宿主提交密码时核对官方 v3.1.5 文件。状态读取允许缺少 owner，断开仍要求确认归属。

## 0.1.1 更新

修正深浅色文字、下拉列表和按钮对齐。支持「新加坡节点」地区及「新加坡节点14」名称。旧版用户先通过托盘退出，再解压新版到新目录，运行 GPTDesktop.exe。保留原配置和已有 CLI 授权。若已设置开机启动，请在新版重新保存一次设置以更新路径。

供 Windows 10/11 x64 个人触屏设备使用。WPF 负责启动、网络状态、设置、托盘和按窗口切换。网页由系统安装的 Microsoft Edge 正式版显示。默认访问 https://chatgpt.com/ ，无需在应用里填写 ChatGPT 账号。

**验证范围**　已在 Linux 上交叉编译、测试核心逻辑，并用 Linux Edge 载入未登录的 ChatGPT。Windows 实机、触控和 Skyline 登录后的端到端连接仍待验证，详见 TestReport.md。

## 首次使用

1. 解压 GPTDesktop-Windows-x64.zip 到可长期保留的本地文件夹。自包含版附带 .NET 10 运行时。精简的 Framework 版需先安装 [Windows Desktop Runtime 10 x64](https://dotnet.microsoft.com/download/dotnet/10.0)。两个版本都不含 Edge、VPN 软件和账号。
2. 确认机器已安装 [Microsoft Edge](https://www.microsoft.com/edge/download)。从 [Skyline 官方 v3.1.5 发布页](https://github.com/skyline-projext/skylinevpn-cli/releases/tag/v3.1.5) 获取 Windows amd64 ZIP 和 SHA256SUMS.txt。用 PowerShell 的 Get-FileHash 校验 ZIP，匹配后解压并按官方说明运行 install.cmd。只在系统需要时批准安装。不要单独复制 skyline.exe。
3. 双击解压目录里的 GPTDesktop.exe，以普通用户运行。Windows 可能提示文件未经代码签名。请核对来源，不要禁用系统保护。检测不到 CLI 时，在「网络」选择官方安装目录下的 skyline.exe。留空会依次查 Program Files 和 PATH。点击「保存设置」。
4. 若已连接，程序优先保留现有 VPN 的模式和地区。若未登录，到「账号」输入 Skyline 用户名或邮箱和密码，点击「登录」。登录授权由 CLI 自行管理。本包不含测试账号或预置授权。
5. 在「网络」点「刷新节点」，核对「固定 · 新加坡 14 号」。点「连接 Smart」，确认节点与模式后点「打开 ChatGPT」。后续默认启动会尝试连接并打开网页。CLI 可能请求 Windows UAC 授权。宿主不自动提权。
6. 找不到唯一可用的新加坡 14 号时，程序会停止自动连接。请在列表核对真实名称，手动选定并保存。数字 14 指节点名称中的编号，不能直接当作列表序号。默认禁止跨区优选。已有连接不被覆盖，即使它使用其他国家或 global 模式。

校验命令在下载目录执行

```powershell
Get-FileHash .\skyline-windows-cli-amd64-release-20261214-050254.zip -Algorithm SHA256
```

本次核验 ZIP 的 SHA-256 为 `b6ce7a84aa7789b55f23cdf642855835258af4e1169fb0454e0085c05a27c565`。宿主传递登录密码前核对解压后的 CLI 与核心哈希，当前限这个构建。更换版本需重新核验官方发布物、帮助和 JSON，再更新 src/App/ViewModel.cs 中的 Local.Verify 并重建。

## 窗口和网络

- 单个专用 Edge 窗口默认隐藏宿主栏。再次运行程序或双击托盘图标可返回主窗口。右键托盘图标可打开设置和退出。关闭 ChatGPT 页面后可从面板重新打开。原生 Edge 支持的全屏可用 F11 切换。
- 顶栏按**专用 Edge 顶层窗口**计数。原生窗口内部的多个标签仍由 Edge 管理。外部网页请通过 Edge 的地址栏确认网址和证书。宿主不读取 URL、不劫持登录、不注入脚本，不保证每条外链都单独开窗。缩放、下载、复制链接、前进后退与权限在 Edge 内操作。
- 只有会话证据完整时才允许断开受管连接。退出默认保留 VPN。其他会话请在原客户端管理。断线时仅阻止宿主新开 ChatGPT，原网页不会自动刷新。浏览器、系统和其他应用仍可能直连。Smart 会影响其他符合规则的流量。没有系统级 Kill Switch。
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
