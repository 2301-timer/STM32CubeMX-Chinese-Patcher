# STM32CubeMX 更新助手与汉化补丁（Fork）

[![Upstream Release](https://img.shields.io/github/v/release/Ariember/STM32CubeMX-Chinese-Patcher?label=upstream)](https://github.com/Ariember/STM32CubeMX-Chinese-Patcher/releases/latest)
![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D4)
![.NET](https://img.shields.io/badge/.NET-10.0-512BD4)

本分支基于 [Ariember 的 STM32CubeMX Chinese Patcher v1.1.0](https://github.com/Ariember/STM32CubeMX-Chinese-Patcher/tree/v1.1.0)。汉化引擎、内嵌 JAR、词典、6.19 适配和同目录升级后的一键恢复来自上游。本 Fork 主要解决三个问题：**什么时候值得更新 CubeMX、怎样避免重复下载、如何保留可切回的安装目录**。

本项目用于给官方 STM32CubeMX 添加中文界面，不包含或重新分发 STM32CubeMX 本体，也不是 STMicroelectronics 官方提供的 STM32CubeMX 中文版。

[Fork 发布页](https://github.com/2301-timer/STM32CubeMX-Chinese-Patcher/releases) · [从源码构建](#开发与验证) · [兼容性](#兼容性) · [上游原版](https://github.com/Ariember/STM32CubeMX-Chinese-Patcher/releases/latest)

## CubeMX 更新助手

1. **更新提醒**：启动时在后台读取 ST Windows 更新索引和上游最近正式标签的兼容表，检查结果分别显示。「CubeMX 更新」仅在上游验证了比本机更新的目标构建时显示 `!`，查看后按发行号记为已读。已知的 6.19.0 ZIP 按完整构建 `6.19.0-RC3` 比较；其他发行号不会仅凭上游列出同系列的 `-RC` 就视为匹配。任一来源不可用时不提示，可在窗口右上角重试。
2. **匹配与下载**：本版仅内置 ST Windows `6.19.0`（完整构建 `6.19.0-RC3`）的下载地址、长度和 SHA-256。在线发现其他版本不会改写这些信息。只有匹配到可下载的新版且未找到对应安装或校验通过的 ZIP，才显示「下载新版本」，支持续传；已有 ZIP 可定位，「选择本地 ZIP」校验后记住路径，不复制文件。「下载诊断」中的测试会完整下载并清除临时文件。
3. **切换与回退**：下载不改变「当前版本／保护版本／版本池」。新版另行安装、准备汉化并确认能启动退出后，在版本池「验收并启用」；通过复检后，健康的原当前版本进入保护位，原保护版本进入池。两套健康版本可通过保护栏「切换为当前版本」互换。当前版本确认不可用时，复检保护版后自动切换，故障版进入池，不启动 CubeMX。修复后可在池内「验收并启用」或「设为保护」。版本池只定位可清理的旧目录或卸载程序，不执行卸载、删除或移动，也不会更改 `.ioc` 关联和系统快捷方式。
4. **汉化与启动**：先在所选目录启用或更新汉化，再单独启动。启动前重新检查完整版本、汉化状态和运行进程。该入口只对已验证的构建开放，原有启动方式仍可使用。汉化、回退、启动和目录切换使用同一用户操作锁。

这里的热更新辅助指在线提醒、下载校验、并排切换和升级后的补丁恢复，不在运行中替换 CubeMX，也不自动解压、覆盖安装或创建完整备份。上游版本表只用于判断支持范围，不会下载或执行远端汉化代码。

## 功能特点

- 自动检测 STM32CubeMX 安装目录，也支持手动选择。
- 检测 CubeMX、内置 JRE、运行状态和汉化状态，避免在不兼容或运行中的环境上修改文件。
- 一键写入内置汉化载荷，一键移除本工具管理的启动项。
- 仅在安装目录需要写入权限时请求 Windows UAC 授权。
- 根据受管启动项、状态文件和载荷哈希识别汉化归属，检测到冲突时拒绝覆盖。
- 写入前检查并发修改，失败时按当前文件状态执行有条件回滚。
- GitHub Release 提供自包含的单文件 EXE 和 `SHA256SUMS.txt`，目标电脑无需预装 .NET 运行库。
- 同一 Windows 用户在同一会话只打开一个启动器窗口；后台管理员工作进程不受此限制。
- 标题栏“关于”菜单提供手动检查更新入口，显示检查进度、最新版本与更新说明，网络或服务器异常时可重试。

## 兼容性

| 项目 | 当前要求 |
| --- | --- |
| 操作系统 | Windows 10 / 11 |
| 发布架构 | Windows x64（`win-x64`） |
| 已验证的 STM32CubeMX | `6.16.0-RC4`、`6.17.0`、`6.18.0`、`6.18.0-RC3`、`6.18.1-RC2`、`6.19.0-RC3` |
| CubeMX 内置 JRE | JRE 21 或更高版本 |

ST 官网的 STM32CubeMX 6.19.0 在 Windows 更新包中显示为 `6.19.0-RC3`，6.18.0 显示为 `6.18.0-RC3`。补丁按检测到的完整版本号匹配上表。

- **已验证兼容**。内置 JRE 满足要求且版本在上表中，界面显示绿色提示。
- **未验证可启用**。其他版本在满足 JRE 要求且无冲突时可以汉化。琥珀色提示表示该版本尚未经过完整回归，部分控件可能保留英文。
- **阻止启用**。内置 JRE 低于 21 或无法确认、存在外部 `-javaagent` 启动项或载荷冲突时，工具拒绝启用。已有受管启动项仍可回退，外部启动项会保留。运行中或无法确认进程状态时，须先关闭 CubeMX 并重新检测再执行文件操作。

## 下载与校验

「关于 → 检查启动器更新」仅手动检查本 Fork，不会在启动时弹窗，也不会将启动器替换为上游原版。若本 Fork 尚未发布正式版，请从本分支构建。已有正式版时：

1. 打开 [Fork Releases](https://github.com/2301-timer/STM32CubeMX-Chinese-Patcher/releases)。
2. 下载 `STM32CubeMX-Chinese-Patcher-vX.Y.Z-win-x64.exe` 和同一 Release 中的 `SHA256SUMS.txt`。
3. 建议在 PowerShell 中核对 SHA-256。将下面的 `vX.Y.Z` 替换为实际版本号：

```powershell
$exe = '.\STM32CubeMX-Chinese-Patcher-vX.Y.Z-win-x64.exe'
$expected = (Get-Content -LiteralPath '.\SHA256SUMS.txt').Split()[0]
$actual = (Get-FileHash -Algorithm SHA256 -LiteralPath $exe).Hash.ToLowerInvariant()
$actual -eq $expected
```

输出 `True` 表示下载文件与 Release 提供的校验值一致。请只从本仓库的 Releases 页面下载安装包。

## 使用方法

1. 运行下载的 `STM32CubeMX-Chinese-Patcher-vX.Y.Z-win-x64.exe`。
2. 确认界面显示的安装目录、CubeMX 版本和 JRE 版本正确；自动检测失败时点击“浏览”。
3. 关闭正在运行的 STM32CubeMX。
4. 根据状态选择“一键汉化”“更新汉化”或“一键恢复”，完成后点击“启动汉化版”。安装目录需要管理员权限时，Windows 会显示 UAC 确认。

回退仅移除本工具管理的 `-javaagent:` 启动项，不会用旧备份覆盖整个 `STM32CubeMX.l4j.ini`。汉化载荷和首次配置备份会保留，便于检查和再次启用。

操作日志位于 `%LOCALAPPDATA%\STM32CubeMX-Chinese-Patcher\logs\app.log`，可用于定位安装检测、权限或文件冲突问题。

自动更新包下载到 `%LOCALAPPDATA%\STM32CubeMX-Chinese-Patcher\updates`。下载过程可取消，程序会根据同一 Release 中的 `SHA256SUMS.txt` 校验 SHA-256；校验失败的临时文件会自动删除。检查失败时仅记录日志，不影响主界面启动；也可通过标题栏“关于”菜单打开关于窗口后重试。

## 自动检测顺序

启动时先验证上次选择的目录；目录失效时按以下顺序重新检测。刷新按钮核对当前目录，切换请使用“浏览”或“CubeMX 更新”。

1. 用户环境变量 `STM32CubeMX_PATH`
2. 当前用户和本机的 Windows 卸载注册表
3. 常见安装目录
4. 用户手动选择

每个候选目录都必须同时包含 `STM32CubeMX.exe` 和 `STM32CubeMX.l4j.ini`。运行状态会识别主程序及安装目录内置 JRE 的 `java.exe` / `javaw.exe`。

## 文件安全与回退策略

- CubeMX 正在运行或运行状态未知时拒绝修改。
- 同名载荷既不匹配内置内容，又无法通过受管启动项或有效状态文件确认归属时，视为冲突并拒绝覆盖。
- JAR、词典、INI 和状态文件均先写入同目录临时文件，再替换目标文件。
- 提交前校验目标文件未被其他程序改动；检测到并发修改时中止。
- 同一 Windows 会话内，同一 CubeMX 安装同一时间只允许一个汉化或回退操作。
- 多文件提交失败时，仅在目标仍是本次写入内容时恢复操作前状态，避免覆盖后续外部改动。
- 首次汉化会保存 `STM32CubeMX.l4j.ini.before-zh-agent`。

## 已知限制

以下两项是在 Windows 上使用 CubeMX `6.19.0-RC3` 时观察到的现象，尚未定位根因：

- **MCU 选择器偶发重字**：使用英语键盘时，「商用料号」输入框曾在一次按键后先后显示两个相同字符。未加载汉化 Agent 的原版也出现过，不能归为汉化专属问题；尚未确认是自动补全还是输入事件所致。
- **MCU 选择器刷新曾提示网络错误**：汉化版曾出现此弹窗，随后用未加载 Agent 的原版复测，刷新完成，未复现。该刷新由 CubeMX 自带模块处理，与本 Fork 的更新包下载入口不同；一次原版成功不能确认故障与汉化有关。再次出现时，建议记录触发动作、时间和完整弹窗，并在相同网络下用同一构建的原版做同样的操作。

- 当前汉化主要覆盖 Swing/AWT 界面，CubeMX 内嵌浏览器页面可能仍显示英文。
- 检查固件包时，CubeMX 会锁定软件包管理器窗口。为避免界面卡住，补丁保留该窗口的英文标题，窗口内的按钮和提示仍会汉化。
- CubeMX 官方升级可能重建安装目录并移除汉化。通过补丁工具成功启用后，工具会在本机 `%LOCALAPPDATA%\STM32CubeMX-Chinese-Patcher\settings.json` 记录最近一次启用的安装路径、版本和时间。升级后关闭 CubeMX，再打开工具或重新检测，同一路径的新版若丢失汉化，可点击“一键恢复”。主动回退会清除对应记录。没有历史记录时仍可正常手动汉化。
- 新增或变更的界面文案可能需要补充词典。补丁不改写 ST 的示例数据库、开发板图片或固件包。
- 未识别的主题或 ST 控件签名会使对应适配器停用。可在 `%USERPROFILE%\.stm32cubemx\zh-agent.log` 查看诊断记录。
- 本项目旨在降低 STM32CubeMX 的上手门槛，仍建议同时熟悉常用英文术语和官方文档。

## 汉化架构

Java Agent 在 Swing 的布局和绘制阶段显示中文，保留按钮、菜单、插件标题、表头和列表模型中的原始值。主题切换时重新绑定当前 LookAndFeel 的 UI 映射。窗口打开和新增组件触发增量安装，表头与列表由渲染器处理。输入框、表格数据、引脚标识和寄存器宏默认跳过。

选择器的筛选标题会继承页面作用域。复合表头保留排序和关闭图标，结果数量仅在确认是选择器的只读计数框后显示译文。时钟树中的说明标签仅接受 `clock-config` 下完整匹配的固定词条，信号名、数值和单位保留原文。

内嵌的 `translations.tsv` 按 UTF-8 读取，列间使用制表符。前两列为英文和中文，后两列可选，分别指定区域或控件角色、匹配模式。支持 `exact`、`normalized`、`template` 和 `html`。作用域词条优先于全局词条。例如 `Package` 在 MCU 选择器中显示“封装”，在软件包管理器中显示“软件包”。

## 开发与验证

本分支在 Windows 上验证了 6.18.0-RC3 与 6.19.0-RC3 的安装识别、旧受管载荷的隔离升级和回退、双源提醒与已有 ZIP 校验。使用两版真实 ST 类库检查了 100%、125%、150%、200% 缩放下的控件；6.18 缺少 `WhiteTextCheckBox`，仅在明确指定 `-Dcubemx.test.build=6.18.0-RC3` 且该类不存在时跳过这项。以上测试不代表已经完成所有芯片的工程生成和编译回归。

打包需要 Windows 10/11、.NET 10 SDK、PowerShell 7.3+ 和 JDK 21。下面两条命令可独立编译并验证 Agent。编译从空目录开始，ST 签名存根仅供编译使用。

```powershell
.\scripts\build-agent.ps1
.\scripts\test-agent.ps1
```

在仓库根目录运行以下命令统一验证并打包。

```powershell
.\build.ps1
.\scripts\verify-integration.ps1 -ExecutablePath .\artifacts\publish\win-x64\STM32CubeMX-Chinese-Patcher.exe -JavaExecutable (Get-Command java).Source
```

`build.ps1` 会从源码重建 Agent、运行 Java 和 .NET 测试、生成自包含单文件应用，并输出 EXE 的 SHA-256。发布产物位于：

```text
artifacts\publish\win-x64\STM32CubeMX-Chinese-Patcher.exe
```

升级 CubeMX 后，可先将完整安装目录复制到项目 `artifacts`，再对隔离副本运行兼容性验证：

```powershell
.\scripts\verify-cubemx-compatibility.ps1 -CubeMxRoot .\artifacts\6190-smoke\MX -ExecutablePath .\artifacts\publish\win-x64\STM32CubeMX-Chinese-Patcher.exe
```

使用未安装补丁的完整副本，避免 INI 指向真实安装。脚本会在隔离目录中启用补丁，用真实 ST 主题和厂商对象检查按钮渲染与选择行为，启动 CubeMX 后回退并比对 INI。请勿将日常使用的安装目录作为 `CubeMxRoot`。

## 发布流程

1. 确认默认分支已包含待发布代码，并准备好发布说明。
2. 在 GitHub 的 Actions 页面选择 `Release`，点击 `Run workflow`。
3. 输入稳定语义化版本标签，例如 `v1.0.1`。

工作流会验证分支和标签格式，将标签版本写入发布产物，运行测试并构建 `win-x64` 单文件程序，然后创建或更新对应的 GitHub Release，上传带版本号的 EXE 与 `SHA256SUMS.txt`。

## 项目结构

- `agent` 包含 Java Agent 源码、编译期签名和 Swing 回归测试。
- `src\STM32CubeMX.ChinesePatcher.Core`：安装检测、进程检测、状态识别和补丁事务。
- `src\STM32CubeMX.ChinesePatcher`：WPF 界面、内置载荷、UAC 协调和日志。
- `tests\STM32CubeMX.ChinesePatcher.Tests`：核心服务和界面逻辑测试。
- `scripts`：集成验证与 CubeMX 兼容性验证脚本。

STM32CubeMX 是 STMicroelectronics 的注册商标。本项目与 STMicroelectronics 无隶属或背书关系。
