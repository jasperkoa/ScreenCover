# ScreenCover

ScreenCover 是一个 Windows 多显示器屏保工具。手动启动后，所有显示器都会盖上同一款画面，电脑和显示器保持唤醒，后台任务继续运行。可以显示时钟、本地图片、纯黑画面，也可以把屏幕用作 Codex 额度看板。

屏保会拦截普通键盘输入，包括微信截图等应用快捷键。鼠标仍可操作屏保上的控件。Windows 会话在此期间保持已解锁状态。需要身份验证时，请使用 Windows 锁屏。系统安全组合键 `Ctrl+Alt+Del` 仍由 Windows 处理。

## 快速开始

1. 下载 [ScreenCover-windows.zip](https://github.com/jasperkoa/ScreenCover/releases/latest/download/ScreenCover-windows.zip)，解压到当前用户可写的文件夹。请将三个 EXE 放在同一目录。
2. 运行 `change.exe` 选择画面，点击「保存」。首次使用直接启动会显示时钟。
3. 双击 `ScreenCover.exe` 即可覆盖所有显示器。退出时先按住 **Ctrl + Alt + Shift**，再按 **F11**，最后松开整组按键。

## 启动和退出

| 操作 | 方法 |
| --- | --- |
| 启用全局启动快捷键 | 运行一次 `ScreenCoverHotkey.exe`，它会在后台等待快捷键 |
| 打开屏保 | 按 `Ctrl+Alt+Shift+F10`，或直接运行 `ScreenCover.exe` |
| 退出屏保 | 按下并松开 `Ctrl+Alt+Shift+F11` |
| 从命令行关闭屏保 | 在程序目录运行 `.\ScreenCover.exe --stop` |
| 停止监听启动快捷键 | 在程序目录运行 `.\ScreenCoverHotkey.exe --stop` |

如果希望每次登录 Windows 后都能按 F10 组合键启动，可以为 `ScreenCoverHotkey.exe` 创建快捷方式，按 `Win+R` 输入 `shell:startup`，然后把快捷方式放进打开的文件夹。移除该快捷方式即可取消自启动。如果提示 F10 组合键已被占用，可以直接双击主程序。

## 更换画面

在 `change.exe` 中预览并保存，设置会写入同目录的 `screen.json`，下次启动屏保时生效。

| 画面 | 显示内容 |
| --- | --- |
| 时钟 | 当地时间、日期和星期 |
| 纯黑 | 所有显示器显示黑色，屏幕保持点亮 |
| 图片 | 居中显示本地图片并保持宽高比。配置保存图片路径，移动图片后需重新选择 |
| Codex 用量 | 当前 Codex 登录的剩余额度及重置时间。详情中可查看服务返回的累计及每日 Token 统计 |
| Codex 双额度 | 并排显示个人账号和工作空间各自的额度及重置时间 |

## 连接 Codex（可选）

选择 Codex 画面时，需在本机安装带有 `codex.exe` 的 Codex 桌面版或 CLI，并使用 ChatGPT 账号登录。ScreenCover 调用本机 Codex 的 `app-server` 查询用量。其余三种画面可独立使用。

Codex 画面默认打开概览。点击「查看详情」「返回概览」或「刷新」即可用鼠标切换和更新，列表支持滚动。屏保约每两分钟更新一次。要直接打开详情，可在设置中勾选「启动时展开详情」。

**同一个 ChatGPT 账号下有个人空间和工作空间时**，在 `change.exe` 中选择「Codex 双额度」。程序会将当前登录的额度放入对应栏。另一栏若显示「尚未连接」，点击「连接个人账号…」或「连接工作空间…」，在 Codex 打开的浏览器中用同一账号选择并授权对应空间。保存后，屏保会复用这两份登录。每栏展示该登录可用的 Codex 额度。

专用登录由 Codex 管理，保存在当前 Windows 用户的配置中。两栏分别使用 `%LOCALAPPDATA%\SinWay\ScreenCover\Codex\` 下的 `Personal` 和 `Workspace` 目录。

## 从源码构建

项目使用 C#、WinForms 和 .NET Framework。准备带有 .NET Framework 4.8 的 Windows 环境，在仓库根目录的 PowerShell 中运行以下命令。

```powershell
.\build.ps1
```

脚本调用系统的 `%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe` 编译，三个 EXE 会生成在 `dist\`。可以从该目录直接运行，也可以将它们一起复制到其他目录。重新编译前，请退出正在使用该目录的 ScreenCover 程序和快捷键监听器。

## 许可证

本项目按 [MIT 许可证](LICENSE) 开源。
