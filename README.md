# 今日工时 · 悬浮沙漏

![CI](https://github.com/RockENZO/work-hourglass/actions/workflows/ci.yml/badge.svg)

一个极轻量的 Windows 桌面小组件：按 **10:00–12:00、13:00–19:00 两段共 8 小时** 计算工作进度，午休 1 小时不计入工时。

- 平时只显示右上角一个 **54 × 54 的小圆形进度沙漏**，不占地方。
- **鼠标移上去自动展开**完整卡片，移开后自动收起。
- 按 **`Ctrl+Alt+H`** 可以随时展开完整卡片，显示 15 秒后自动收起。
- 每天 **9:30** 由 Windows 计划任务启动，**登录时**也会检查启动，**19:30** 程序自动退出。
- 午休前 5 分钟、午休开始/结束、下班前 30/10 分钟、下班等关键节点有托盘提醒。
- 展开卡片底部自动显示 **本周工时** 和 **本月工时**（按周一至周五、每天 8 小时计算）。
- 托盘菜单可 **一键复制今日摘要**，或单独复制本周/本月摘要。
- **周末自动隐藏**：计划任务只在工作日 9:30 触发；周末登录也会静默退出。
- 可选 **久坐提醒**（默认关闭）：工作时段每 60 分钟提醒起身活动。
- 展开卡片时，鼠标划过或点击会出现 **水面涟漪**；停止移动后淡出并停止动画。
- 时间固定为 10:00–12:00、13:00–19:00，不需要你手动设置。
- 原生 C# WinForms，单文件约 68 KB；不联网、不额外安装运行时、不开后台服务。

下载最新版：[GitHub Releases](https://github.com/RockENZO/work-hourglass/releases/latest) · 版本记录：[CHANGELOG.md](CHANGELOG.md)

## 界面

收起状态（左：工作中，金色圆环；右：午休中，蓝色圆环）：

| 工作中 | 午休中 |
| --- | --- |
| ![收起-工作中](docs/preview-collapsed.png) | ![收起-午休中](docs/preview-collapsed-lunch.png) |

鼠标悬停后展开：

| 工作中 | 午休中 |
| --- | --- |
| ![展开-工作中](docs/preview-working.png) | ![展开-午休中](docs/preview-lunch.png) |

其他时段：

| 9:30–10:00 上班前 | 10:50 上午工作 | 19:00–19:30 已下班 |
| --- | --- | --- |
| ![上班前](docs/preview-before-work.png) | ![上午工作](docs/preview-morning.png) | ![已下班](docs/preview-after-work.png) |

鼠标触水涟漪（实际截图，涟漪在背景层，文字和进度条保持清晰）：

![触水涟漪](docs/preview-ripple.png)

字体：优先使用 **Noto Sans SC（思源黑体）**，本机没有时自动回退到微软雅黑 UI；标签使用 **Noto Sans SC Bold 13px**（距离下班、已完成、本周、本月），底部小字 12.5px Medium，标题 15px，大数字 38px。次要文字对比度略微提高。

## 交互

| 操作 | 效果 |
| --- | --- |
| 鼠标移到小圆标上 | 约 0.12 秒后展开完整卡片 |
| 鼠标移开 | 约 0.7–1.7 秒后自动收起 |
| `Ctrl+Alt+H` | 展开完整卡片并显示约 15 秒；若快捷键冲突，自动改用 `Ctrl+Alt+Shift+H` |
| 在展开的卡片上移动或点击鼠标 | 在指针位置产生水面涟漪，约 1 秒淡出；停止移动后动画自动停止 |
| 按住卡片拖动 | 移动位置，自动记住；收起后小圆标会跟随到新的右上角位置 |
| 右键卡片或托盘图标 | 显示/隐藏、显示 15 秒、复制今日摘要、复制本周/本月摘要、始终置顶、关键节点提醒（开/关）、久坐提醒（开/关）、退出 |
| 托盘图标双击 | 展开并显示 15 秒 |

> 卡片上没有关闭按钮，避免鼠标悬停展开时误点。要完全隐藏用托盘右键“隐藏到托盘”；要结束进程用托盘右键“退出”。19:30 也会自动退出。
>
> 卡片获得焦点时，`Esc` 可以收起；平时用鼠标移开、托盘菜单或 `Ctrl+Alt+H` 即可。

## 水面涟漪（触水互动）

这是 4 个背景方案中选出的 **C · 触水互动**：

- 只有卡片展开时，鼠标移动或点击才会在指针位置产生涟漪。
- 涟漪由 3 圈同心圆组成，约 1 秒扩散淡出；最多同时保留 3 个，避免叠得太乱。
- 动画为 20fps，且只在有涟漪存活时运行；背景和文字层有缓存，避免每帧重画文字。
- 鼠标停住约 1 秒后，涟漪全部消失，动画定时器自动停止；收起、隐藏、空闲时不重绘。
- 用 `Ctrl+Alt+H` 展开但不动鼠标时，不会产生涟漪；移动鼠标才触发。
- 不联网、不写文件、不新增进程；涟漪只在卡片背景层，文字和进度条在上层。
- 实测（本机 1920×1080、.NET Framework 4.8）：展开后不移动鼠标，空闲 CPU 0.000%；连续移动鼠标 3 秒，平均约 1% 单核；收起后仍为 0 额外开销。

## 时间规则

| 时段 | 显示 |
| --- | --- |
| 9:30–10:00 | 距上班倒计时，进度 0% |
| 10:00–12:00 | 上午工作；距下班时间已扣除午休，进度 0%–25% |
| 12:00–13:00 | 午休中；进度停在 25%，显示午休剩余时间，圆环/进度条变为蓝色 |
| 13:00–19:00 | 下午工作；进度 25%–100%，最后 10 分钟状态显示“收尾中” |
| 19:00–19:30 | 已下班，进度 100%，提示 19:30 自动关闭 |
| 19:30 | 自动退出进程 |

总工时：**（12:00 − 10:00）+（19:00 − 13:00）= 8 小时**。

计划任务有两个触发器：**工作日（周一至周五）9:30** 和 **当前用户登录时**。登录时如果已经在 9:30–19:30 内，会立即显示小圆标；如果还没到 9:30，会静默退出，等 9:30 的定时触发再启动；如果已经过了 19:30，也会静默退出。**周六、周日自动隐藏**，登录时如果启动也会立即静默退出。9:30 时电脑休眠或未登录，任务会在恢复可用/登录后尽快补运行（`StartWhenAvailable`）。

## 关键节点提醒

默认开启，通过系统托盘通知提醒：

| 时间 | 提醒 |
| --- | --- |
| 11:55 | 还有 5 分钟午休 |
| 12:00 | 午休开始，下午 13:00 继续 |
| 13:00 | 午休结束，下午工作开始 |
| 18:30 | 还有 30 分钟下班 |
| 18:50 | 还有 10 分钟下班 |
| 19:00 | 今日 8 小时已完成，辛苦了；同时带上本周累计，周五加“周末愉快” |

托盘右键菜单里的“关键节点提醒”可以切换开/关，开关保存在 `%LOCALAPPDATA%\WorkHourglass\reminders.txt`。提醒走 Windows 通知，可能被“专注助手/勿扰模式”或系统通知设置静默；界面本身仍会按时切换状态（午休中、收尾中、已下班）。

## 本周与本月工时

展开卡片底部固定显示两行：

```
本周 29.1 / 40 小时                                  72%
本月 141.1 / 184 小时                                76%
```

- 按 **周一至周五、每天 8 小时** 计算，周总 40 小时。
- 周一到周五自动累加：前几天按 8 小时计，今天按当前已完成工时计。
- 月统计按当月所有工作日计算，今天按当前已完成工时计，未来工作日不计入“已工作”。
- 周末自动隐藏；`--preview` 预览仍可查看周末/任意时刻。
- 不需要你输入任何数据，也不联网。

## 复制摘要

托盘或卡片右键菜单点 **“复制今日摘要”**，会复制类似下面的文本：

```
今日工时：已工作 5 小时 7 分，进度 64%，距下班 2 小时 53 分；本周 29.1 / 40 小时。
```

点 **“复制本周/本月摘要”**，会复制：

```
本周 29.1 / 40 小时（72%）；本月 141.1 / 184 小时（76%）。
```

午休、上班前、已下班时“今日摘要”会自动换成对应文案。适合直接贴到日报、周报或工作群。

## 久坐提醒

默认 **关闭**，避免打扰。需要时在托盘右键菜单里点 **“久坐提醒：关（每 60 分钟）”** 切换为开启，开关保存在 `%LOCALAPPDATA%\WorkHourglass\stretch.txt`。

开启后只在工作时段提醒：

- 上午：11:00
- 下午：14:00、15:00、16:00、17:00、18:00

提醒内容为“已工作 1 小时，起来活动 2 分钟，喝口水。”午休和下班时段不会提醒。

## 安装

**方式一：双击**

双击 `install.cmd`。

**方式二：PowerShell**

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1
```

安装脚本会：

1. 把 `dist\WorkHourglass.exe` 复制到 `%LOCALAPPDATA%\WorkHourglass\WorkHourglass.exe`；
2. 在开始菜单创建“今日工时”快捷方式；
3. 注册计划任务 `WorkHourglass`：工作日（周一至周五）09:30 和当前用户登录时启动，仅当前用户登录时运行；
4. 如果当前时间在 09:30–19:30 之间，立即启动一次（可加 `-NoStart` 跳过）。

不需要管理员权限，也不会写入系统目录。

## 卸载

双击 `uninstall.cmd`，或：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\uninstall.ps1
```

会删除计划任务、开始菜单快捷方式、安装目录，并结束正在运行的组件。

## 预览

不改变计划任务，直接预览任意时刻的界面（预览时时间会继续走，19:30 仍会自动退出）：

```powershell
.\dist\WorkHourglass.exe --preview 09:45
.\dist\WorkHourglass.exe --preview 10:50
.\dist\WorkHourglass.exe --preview 12:30   # 午休状态
.\dist\WorkHourglass.exe --preview 16:07
.\dist\WorkHourglass.exe --preview 18:55   # 收尾中
.\dist\WorkHourglass.exe --preview 19:15
.\dist\WorkHourglass.exe --preview 19:29:50   # 约 10 秒后自动退出，用来测试 19:30 关闭
```

预览启动后默认是收起的小圆标，鼠标移上去即可展开。`--preview` 不占用正式运行的单实例锁，方便测试。

## 资源占用

实测（本机 1920×1080、6 逻辑核、.NET Framework 4.8）：

| 项目 | 数值 |
| --- | --- |
| 可执行文件 | 约 68 KB |
| 工作集内存 | 收起约 32–34 MB；展开并触发涟漪约 36–37 MB（含背景/内容缓存） |
| 私有内存 | 收起约 23 MB；展开并触发涟漪约 24 MB |
| 空闲 CPU | 0.000%（不移动鼠标时；重绘和托盘文字只在分钟变化时更新） |
| 触水涟漪 CPU | 连续移动鼠标约 1% 单核；停止移动后自动归零 |

没有 Electron、WebView、浏览器内核、数据库或网络连接。

## 文件

```
work-hourglass/
├─ dist/WorkHourglass.exe     可执行文件
├─ src/WorkHourglass.cs       全部源码（单文件）
├─ assets/app.ico             应用图标
├─ tools/                     图标生成、预览/截图等开发辅助脚本
├─ docs/                      界面截图
├─ tests/                     自动化测试（工时/周/月/周末判断）
├─ .github/workflows/         GitHub Actions CI 与 Release
├─ CHANGELOG.md               版本记录
├─ install.ps1 / install.cmd
├─ uninstall.ps1 / uninstall.cmd
├─ build.ps1                  重新编译
└─ README.md
```

## 开发与测试

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\run-tests.ps1
```

测试会先编译 `dist\WorkHourglass.exe`，再用反射验证工时、周统计、月统计、周末判断、格式化和百分比计算。GitHub Actions 会在 push / PR 时自动运行同一套测试；推送 `v*` tag 会自动构建并创建 GitHub Release。

## 重新编译 / 修改时间

需要 Windows 自带的 .NET Framework 4.x 编译器（`csc.exe`），无需安装 Visual Studio。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

工作时间、午休和自动关闭时间都在 `src/WorkHourglass.cs` 顶部：

```csharp
private static readonly TimeSpan ShowStart  = new TimeSpan(9, 30, 0);
private static readonly TimeSpan WorkStart  = new TimeSpan(10, 0, 0);
private static readonly TimeSpan LunchStart = new TimeSpan(12, 0, 0);
private static readonly TimeSpan LunchEnd   = new TimeSpan(13, 0, 0);
private static readonly TimeSpan WorkEnd    = new TimeSpan(19, 0, 0);
private static readonly TimeSpan AutoClose  = new TimeSpan(19, 30, 0);
```

总工时、本周统计、界面上的时间标签、午休/下班提醒都会根据这四个时间自动计算。本周统计按周一至周五、每天的总工时累计。如果修改 `ShowStart` / `AutoClose`，还需要同步修改 `install.ps1` 里计划任务的 09:30 触发时间，以及“当前时段立即启动”的 09:30–19:30 判断。快捷键和显示时长在 `HourglassForm` 顶部：

```csharp
private const int HotkeyDisplaySeconds = 15;
private const int HoverExpandDelayMs = 120;
private const int AutoCollapseDelayMs = 700;
```

改完重新运行 `build.ps1`，再运行 `install.ps1` 覆盖安装即可。

## 说明

- 目标系统：Windows 10/11；本机为 Windows 11（.NET Framework 4.8 已内置）。
- 计划任务名：`WorkHourglass`；安装位置：`%LOCALAPPDATA%\WorkHourglass\WorkHourglass.exe`。
- 单实例：正式运行只允许一个实例；重复启动会直接退出。
- 周末（周六、周日）自动隐藏，不显示小圆标；`--preview` 不受影响。
- 位置保存在 `%LOCALAPPDATA%\WorkHourglass\window.txt`。
- 提醒开关保存在 `%LOCALAPPDATA%\WorkHourglass\reminders.txt`。
- 久坐提醒开关保存在 `%LOCALAPPDATA%\WorkHourglass\stretch.txt`（默认关闭）。
- 不收集数据、不联网、不需要管理员权限。
