# 架构与核验依据

## 运行边界

App 使用当前会话命名互斥体和事件通知已有窗口。MainWindow 处理 WPF 事件与任务编排，ViewModel 通过属性通知显示状态，Settings 保存可编辑选项。网络命令通过 UI Dispatcher 上的单一在途任务串行化，退出先拒绝新任务并发出取消，再等待命令收尾，向符合条件的窗口发送 WM_CLOSE。若页面阻止关闭则返回面板，不强杀 Edge。主窗口消失时自动尝试断开受管连接，手动退出时按设置处理。

配置先写同目录临时文件并刷新磁盘，再原子替换并保留上版。损坏时回退备份或默认值，暂停自动连接。旧版 0 使用新增设置默认值升级到 1，未知顶层字段保留，未来版本拒绝覆盖。提交设置使用「保存设置」或「连接 Smart」，取消编辑不会自动修改磁盘。

## Skyline

核对了 [官网](https://www.skylinevpn.io/)、[备用入口](https://www.skyline-backup-1.com/)、[官方仓库](https://github.com/skyline-projext/skylinevpn-cli)、[发布记录](https://github.com/skyline-projext/skylinevpn-cli/releases)。以官方二进制内置帮助为命令依据。README 示例的 me 与本次帮助不同，使用实际执行过的 account。Windows ZIP 内 install.ps1 安装 skyline.exe、core/skyline-core.exe 和版本文件。脚本对旧服务的处理不能证明新版本有同名服务，因此使用 status 返回的 backend 与连接状态，不猜测服务名。未假定存在代理端口或 SDK。未取得再分发许可，不打包 Skyline。

宿主检查版本、--help、connect --help，登录前再确认 login --help 与文件哈希。CLI 进程使用 ArgumentList，UTF-8，隐藏窗口，异步并行排空 stdout 与 stderr，超时只结束本次启动的短命令。登录后的 JSON 契约尚未拿到真实样本。节点映射只对可识别字段生效，未知时提示人工核对。有 nodeid 时用它核对身份，传入唯一的完整节点名称。无 nodeid 时优先非数字 ID，其次唯一名称。默认匹配新加坡 14，支持中英文、SG、SGP、国旗及常见分隔符。无匹配或多匹配停止。自选节点可按指定地区回退，用户显式允许后才用 --best。

宿主在 connect 前复查状态，已有连接直接复用。命令结果与事后状态需同时满足新连接、Smart、CLI 所有者、同节点、有效 since_ms 才能认领。节点、归属、模式或时间改变后放弃。disconnect 前再次读取状态。CLI 没有可验证的原子条件断开契约，外部客户端在最后检查后仍可能改变连接，因此默认关闭退出断开。若 CLI 不提供相应字段，将无法自动认领、重连或断开。官方 logout 可能断开 CLI 连接，宿主只在确认空闲后允许该操作。

## Edge 和触摸

走方案 A 的独立顶层窗口路径。Linux 原型验证了 app 窗口与同目录进程复用，Windows 仍待验证。启动前检查 Edge UserDataDir 策略。优先使用本次启动的进程。若启动器退出，WMI 仅允许匹配专用配置参数、无子进程类型、可执行文件路径一致且启动前无可见候选窗口的后台进程。筛选当前存活 PID、Chrome_WidgetWin_1、可见且无所有者的非工具窗口。标题仅用于运行时显示，永不作为身份凭据。关闭和切换前复核。Edge 重启、窗口类或所有权规则变化都可能导致漏识别。

应用每约 1.2 秒扫描一次窗口，前台检查为 300 毫秒。多窗口时 WPF 在当前窗口上方预留区域，按显示器工作区与 DPI 定位。关闭外窗后隐藏栏并尝试恢复最大化。窗口中已有标签、无所有者的 OAuth 弹窗、首次启动向导和普通外部窗口无法仅靠 Win32 准确区分。宿主不自动改写链接、读取网页正文、提取 Cookie 或挂载跨进程子窗口。原生控件保留输入法、触摸键盘、长按和多点触控。宿主提供大按钮和横向可滚动切换栏。

没有采用扩展或 WebView2。扩展需要用户安装并在应用模式验证，WebView2 默认不共享 Edge 登录数据。没有通过调试端口获取页面信息。窗口粒度意味着无法可靠将每个外链转换为宿主标签，也不能提供完整站点图标、加载进度、地址和所有导航按钮。应用的额外栏不会替代 Edge 的地址与安全信息。

参考 [GetWindowThreadProcessId](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-getwindowthreadprocessid)、[SetParent 的 DPI 限制](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-setparent)、[Edge 数据目录](https://learn.microsoft.com/deployedge/edge-learnmore-create-user-directory-variables)、[WPF Fluent 主题](https://learn.microsoft.com/dotnet/desktop/wpf/whats-new/net90)、[Chromium Windows 扩展 API](https://developer.chrome.com/docs/extensions/reference/api/windows)。
