# keyboard-hook-decoy

Windows `WH_KEYBOARD_LL` 随机按键诱饵与低层键盘钩子实验工具。

> **仅用于授权安全研究、教学和个人设备自测。请勿在未经授权的设备或系统上运行。**
>
> **English overview**: Keyboard Hook Decoy is a Windows x64 C#/.NET Framework 4.x research toolkit for studying user-mode low-level keyboard hook chains. `RandomKeyDecoy` injects high-rate random printable-ASCII decoys, intercepts physical character keys, and re-injects the real characters in the same event shape after a random number of decoy slots. An optional periodic rehook refreshes the active hook at the head of the hook chain. A separate hook monitor/logger provides the observation side of the experiment. Educational and authorized testing only.

## 项目简介

本项目包含两个相互独立的程序目录：

- **随机按键诱饵（防护端）**：一个带可视化界面的 WinForms 程序，用 `WH_KEYBOARD_LL` 演示“真实输入被随机诱饵淹没”的密码输入防护思路。
- **敌方钩子（测试端）**：一个控制台版低层键盘钩子记录器，以及一个可视化键盘钩子监视器，用来观察按键事件流，作为实验中的“观测方”。

两者可以配合使用：先开启敌方钩子，再开启随机按键诱饵，随后在普通输入框或浏览器密码框中输入字符，对比双方看到的输入事件。

## 功能特性

- **随机按键诱饵流**：默认每 `5 ~ 8 ms` 注入一个随机可打印 ASCII 字符（大小写字母、数字、符号，不含空格），开发机实测约 `150 字/秒`。
- **真实字符截获与同构重放**：物理输入的可打印字符先被吞下，经过随机 `0 ~ 4` 个诱饵槽位后，以与诱饵完全相同的 `SendInput`（`KEYEVENTF_UNICODE` 按下 + 抬起）形式重放。
- **随机事件令牌**：每次注入都带上独立生成的非零 64 位 `dwExtraInfo` 令牌，诱饵和真实重放使用同一种登记方式，事件本身不带可识别的固定标记。
- **诱饵不落入目标窗口**：诱饵事件会先传给后续钩子，随后在本程序钩子处被拦截（返回 `1`），不会到达目标输入框；真实重放事件则放行。
- **控制键保留物理行为**：退格、回车、Tab、空格、方向键、锁定键以及 `Ctrl/Alt/Win` 组合键走物理放行路径，避免破坏正常操作。
- **周期重装钩子（可选）**：默认关闭；勾选后默认每 `100 ms` 安装新一代 `WH_KEYBOARD_LL`，让新钩子重新位于钩子链头，再卸载旧一代钩子，用于演示对“敌方后装钩子”的对抗。
- **可视化界面**：开启/停止防护、清空记录、参数设置、遮罩真实字符、实时事件表格、诱饵与真实字符统计、最近事件卡片、前台进程与窗口标题。
- **内存内记录**：防护端事件只保留在内存中（最多最近 `2000` 条），不写文件。
- **配套测试端**：控制台 `EnemyKeyboardHook.exe` 可把事件记录到本地日志，也可用 `KeyboardHookMonitor.exe` 以可视化方式观察钩子事件。

## 目录结构

```text
keyboard-hook-decoy/
├─ README.md
├─ LICENSE
├─ .gitignore
├─ 随机按键诱饵/
│  ├─ RandomKeyDecoy.cs          # 防护端源码
│  ├─ RandomKeyDecoy.exe         # 防护端可执行文件（x64）
│  └─ start_random_key_decoy.bat # 启动脚本（按自身所在目录查找 exe）
└─ 敌方钩子/
   ├─ EnemyKeyboardHook.cs       # 控制台版敌方钩子源码
   ├─ EnemyKeyboardHook.exe      # 控制台版敌方钩子（x64）
   ├─ KeyboardHookMonitor.exe    # 可视化键盘钩子监视器（本仓库暂未包含源码）
   └─ start_enemy_hook.bat       # 启动可视化监视器（按自身所在目录查找 exe）
```

> 说明：`KeyboardHookMonitor.exe` 当前以预编译程序形式提供，本仓库暂未包含它的 `.cs` 源码；`RandomKeyDecoy.cs` 与 `EnemyKeyboardHook.cs` 均附带完整源码。

## 运行环境

- Windows 10 / 11 x64（开发与验证环境）
- .NET Framework 4.x（Windows 10/11 自带 4.8 运行库，无需额外安装）
- 无需第三方库
- 可执行文件未签名，且程序会安装全局低层键盘钩子，可能被杀毒软件、EDR 或 SmartScreen 提示或拦截；请先阅读源码后自行决定是否放行
- 若要观察以管理员权限运行的窗口，测试端和防护端也需要以管理员身份运行

## 快速开始

### 1. 启动测试端（敌方钩子）

双击：

```text
敌方钩子\start_enemy_hook.bat
```

会打开“键盘钩子监视器”可视化窗口，在窗口内开启监听即可。

也可以直接双击 `敌方钩子\EnemyKeyboardHook.exe` 使用控制台版本：

- 默认把事件写入同目录下的 `enemy_hook_events.log`（每次启动会清空重建）
- 在任意窗口按 `F10` 停止（`F10` 会被钩子吞掉）
- 支持参数：`--log <路径>`、`--ready-event <事件名>`、`--stop-event <事件名>`，用于自动化测试

### 2. 启动防护端（随机按键诱饵）

双击：

```text
随机按键诱饵\start_random_key_decoy.bat
```

界面默认参数：

| 参数 | 默认值 | 说明 |
|---|---:|---|
| 诱饵间隔 | `5 ~ 8 ms` | 每个诱饵槽位的随机间隔，实测约 150 字/秒 |
| 真实字符延迟 | `4` 个槽位 | 真实字符在 0 ~ 4 个随机诱饵槽位后被重放 |
| 遮罩真实字符 | 勾选 | 界面表格中用 `●` 隐藏真实字符 |
| 周期重装钩子 | 未勾选 | 勾选后默认每 `100 ms` 重装一次，范围 20 ~ 2000 ms |

### 3. 开始测试

1. 先启动敌方钩子并开启监听。
2. 再启动随机按键诱饵，点击 **开启防护**。
3. 切换到浏览器密码框或普通标准文本输入框，像平时一样输入可打印 ASCII 字符。
4. 观察防护端和测试端各自看到的事件。
5. 测试结束后点击 **停止防护** 恢复直接输入，并停止敌方钩子。

### 4. 关于“周期重装钩子”

- 该选项默认不勾选；不勾选时适合观察“我方最后安装、位于链头”的基本场景。
- 勾选后建议等待 1 ~ 2 个重装周期（约 100 ~ 200 ms）再开始输入。
- 重装逻辑是：先安装新一代钩子（插入链头）→ 切换当前使用的钩子句柄 → 把旧一代标记为退役 → 卸载旧一代钩子。
- 已退役的旧回调只透传 `CallNextHookEx`，不再处理事件。

## 工作原理

### 防护端：随机按键诱饵

1. **独立钩子线程**：防护开启时在专用后台线程安装 `WH_KEYBOARD_LL` 全局低层键盘钩子，并运行消息循环。
2. **截获物理字符**：对前台不是自身、且没有物理按住 `Ctrl/Alt/Win` 时的可打印字符按键，吞掉物理事件，用 `ToUnicodeEx` 结合当前键盘布局和 Shift/CapsLock/NumLock 状态翻译成字符，放入待处理队列。
3. **按槽位发送**：发送线程以 1 ms 定时器精度按随机 `5 ~ 8 ms` 的槽位推进：
   - 没有待处理真实字符时，从诱饵池随机取一个字符发送；
   - 有待处理真实字符时，先随机等待 `0 ~ 4` 个槽位，在这期间继续发送诱饵；
   - 到点后发送真实字符，随后继续发送诱饵。
4. **同构事件**：每个字符都由两次 `SendInput` 组成（Unicode 按下、Unicode 抬起），每次事件使用独立生成的随机非零 64 位 `dwExtraInfo` 令牌，并提前登记到内部 `plan` 表中。
5. **在钩子中分流**：
   - 命中 `plan` 中的诱饵事件：先调用 `CallNextHookEx` 让后续钩子看到该事件，然后返回 `1` 拦截，使其不进入目标窗口；
   - 命中 `plan` 中的真实重放事件：先调用 `CallNextHookEx`，然后放行；
   - 其他物理按键：按控制键规则决定物理放行或吞下翻译。
6. **可选周期重装**：由钩子线程的 `WM_TIMER` 触发，先装新钩子、后卸旧钩子，尽量缩短防护空窗。

因此，在同时能看到这两类注入事件的观测方视角里，诱饵和真实字符具有一致的事件形态与不可预测的 `dwExtraInfo`；而目标窗口只会收到真实重放字符。

### 保护边界与已知局限

本项目是攻防实验/教学演示，不是通用的密钥保护方案。以下情况不在防护范围内：

- 内核驱动、过滤驱动、Raw Input / DirectInput、ETW、API Hook、进程内存读取等更底层或旁路采集方式
- 截屏、录屏、OCR、剪贴板、浏览器扩展、无障碍接口等其他信息通道
- 硬件键盘记录器
- 屏蔽标准 `SendInput` 注入的程序（例如部分游戏、反作弊或反注入客户端）：开启后目标窗口可能完全收不到字符
- 空格、中文输入法、非 ASCII 字符不会被隐藏（当前只处理可打印 ASCII `0x21 ~ 0x7E`）
- 物理按住 `Ctrl/Alt/Win` 时，为避免破坏快捷键，其他物理按键会直接放行，不经过诱饵重放
- 周期重装只能在“敌方后装一次”的场景下压缩暴露窗口；如果对方也不断重装钩子，本质上是竞速，无法保证稳定占优

## 编译

需要 Windows 自带的 .NET Framework 4.x C# 编译器。以项目根目录为当前目录，在 PowerShell 中执行：

编译防护端：

```powershell
& "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /out:"随机按键诱饵\RandomKeyDecoy.exe" "随机按键诱饵\RandomKeyDecoy.cs"
```

编译控制台版敌方钩子：

```powershell
& "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:exe /platform:x64 /optimize+ /codepage:65001 /out:"敌方钩子\EnemyKeyboardHook.exe" "敌方钩子\EnemyKeyboardHook.cs"
```

## 相关背景

“用假击键淹没真实击键”并非新概念，以下公开研究可作为背景阅读：

- **NoisyKey: Tolerating Keyloggers via Keystrokes Hiding**（USENIX HotSec 2012）：通过伪造击键流让键盘记录器看到接近随机噪声的输入。
- **KeyDrown: Eliminating Software-Based Keystroke Timing Side-Channel Attacks**（arXiv:1706.06381，2017）：在内核层注入假击键以对抗日志和缓存时序侧信道。
- **A Mechanism for Protecting Passwords from Key Loggers**（Kansas State University，2005）：提出在输入密码时注入随机假击键来干扰钩子型键盘记录器。

本项目与上述工作的区别主要在于：面向 Windows 用户态 `WH_KEYBOARD_LL` 钩子链，使用 C# 单文件实现，并提供防护端与测试端双程序、真实字符同构重放、周期重装钩子以及可视化事件观察界面，便于直接复现实验。

## 安全与使用声明

- 本项目仅用于授权安全研究、教学演示、个人设备自测和防御性评估。
- 请勿在未经授权的设备、网络或系统上安装、运行或测试本项目。
- 请勿将本项目用于窃取他人输入、绕过访问控制或任何违法用途。
- 测试端会把按键事件写入本地日志文件，请勿在他人设备上运行，也不要在测试结束后保留包含敏感信息的日志。
- 软件按“现状”提供，不附带任何明示或默示担保；使用本项目产生的任何后果由使用者自行承担。

## 许可证

本项目基于 [MIT License](LICENSE) 开源。