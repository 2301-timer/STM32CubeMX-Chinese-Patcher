# STM32CubeMX 中文汉化补丁（STM32CubeMX Chinese Patcher）

> **个人 Fork 维护说明**：本分支在 `00d0eb8` 基础上增加操作互斥和 ST 官方新版提醒。下方 GitHub Release 链接指向上游，不是本分支构建。验证记录与待办见[维护备注](docs/next-iteration.md)。

[![GitHub Release](https://img.shields.io/github/v/release/Ariember/STM32CubeMX-Chinese-Patcher?display_name=tag&sort=semver)](https://github.com/Ariember/STM32CubeMX-Chinese-Patcher/releases/latest)
![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D4)
![.NET](https://img.shields.io/badge/.NET-10.0-512BD4)

STM32CubeMX 中文汉化补丁（STM32CubeMX Chinese Patcher）是一款面向 Windows 的 STM32CubeMX 汉化工具，也可作为 CubeMX 中文补丁管理器使用。它将汉化 Java Agent 和翻译词典嵌入单个 EXE，可自动检测安装目录、CubeMX 版本、JRE 版本、运行状态和当前汉化状态，并提供一键汉化与一键回退。

本项目用于给官方 STM32CubeMX 添加中文界面，不包含或重新分发 STM32CubeMX 本体，也不是 STMicroelectronics 官方提供的 STM32CubeMX 中文版。

[下载最新版本](https://github.com/Ariember/STM32CubeMX-Chinese-Patcher/releases/latest) · [查看全部版本](https://github.com/Ariember/STM32CubeMX-Chinese-Patcher/releases) · [兼容性](#兼容性) · [使用方法](#使用方法)

## 功能特点

- 自动检测 STM32CubeMX 安装目录，也支持手动选择。
- 检测 CubeMX、内置 JRE、运行状态和汉化状态，避免在不兼容或运行中的环境上修改文件。
- 一键写入内置汉化载荷，一键移除本工具管理的启动项。
- 仅在安装目录需要写入权限时请求 Windows UAC 授权。
- 根据受管启动项、状态文件和载荷哈希识别汉化归属，检测到冲突时拒绝覆盖。
- 写入前检查并发修改，失败时按当前文件状态执行有条件回滚。
- GitHub Release 提供自包含的单文件 EXE 和 `SHA256SUMS.txt`，目标电脑无需预装 .NET 运行库。
- 启动后在后台静默检查 GitHub Release；发现新版本时可查看更新说明、校验信息并直接下载运行。
- 标题栏“关于”菜单提供手动检查更新入口，显示检查进度、最新版本与更新说明，网络或服务器异常时可重试。

## 兼容性

| 项目 | 当前要求 |
| --- | --- |
| 操作系统 | Windows 10 / 11 |
| 发布架构 | Windows x64（`win-x64`） |
| STM32CubeMX | `6.16.0-RC4`、`6.17.0`、`6.18.0`、`6.18.0-RC3`、`6.18.1-RC2`、`6.19.0-RC3` |
| CubeMX 内置 JRE | JRE 21 或更高版本 |

ST 官网的 STM32CubeMX 6.19.0 在 Windows 更新包中显示为 `6.19.0-RC3`，6.18.0 显示为 `6.18.0-RC3`。补丁按检测到的完整版本号匹配上表。检测到未验证版本或不兼容 JRE 时，工具会禁用汉化并显示原因，已有汉化仍可回退。

## CubeMX 本体更新包（试验功能）

标题栏的「版本检查」分别核对当前、上次选择和自动检测目录的 CubeMX 构建号、JRE 与汉化状态。重复目录只显示一次。「关于 → 检查更新」仍用于汉化工具自身。

启动器每次正常启动后在后台读取一次 [ST 软件中心发行索引](https://sw-center.st.com/packs/resource/utility/updaters.zip)，仅比较 Windows 版 CubeMX 的发行号。若官方版本高于所选安装，「版本检查」显示红色 `!`。打开窗口查看后，同一发行号不会在下次启动时重复提醒。检查不上传安装路径或工程信息；超时或断网不影响本地操作。新版提醒不代表汉化已适配，也不会更换下方固定的下载包。

应用、迁移、回退、启动和切换目录不能同时进行。使用同一 Windows 用户配置的新版启动器窗口共用操作锁；遇到占用时请等待当前操作结束后再试。旧版启动器不参与此锁，建议先退出旧版。

建议将不同版本放在同一父目录的独立子目录中，先确定位置再应用汉化，避免移动后使 Agent 绝对路径失效。「旧版本清理」检查注册表、已选版本的相邻目录，也可指定其他父目录。检测依据为主程序产品信息、启动配置、JRE 版本文件与 Java 程序、芯片数据库。只有早于当前和上次选择、且确认未运行的其他版本才可勾选。确认后会再次检查并在资源管理器中定位卸载程序或目录，不会自动删除文件。手动卸载前请核对路径并备份工程，卸载后检查 `.ioc` 关联。

正式下载请点「版本检查 → 下载并保留 ZIP」。支持断点续传，校验后保存在 `%LOCALAPPDATA%\STM32CubeMX-Chinese-Patcher\cubemx-packages`。已有校验通过的包时，按钮变为「定位已下载 ZIP」，在资源管理器中选中文件。文件被移走或损坏后，重新检查即可恢复下载入口。「选择本地 ZIP」只记录路径，不复制文件。

「测试下载（不保留）」会跳过已有 ZIP，从 ST 完整下载约 649 MiB 并核对 SHA-256。测试文件在结束或取消时自动清除，不保留续传进度，不影响已有 ZIP 和正常下载缓存。

已有解压好的新版时，先选中日用安装，再从「版本检查 → 选择已有版本」指定新版目录。工具核对构建号、JRE、芯片数据库文件和汉化配置，保留上一目录的路径。确认无误后单独点击「应用汉化」和「启动汉化版」。如需切回，请用「版本检查 → 返回上一目录」；主窗口「一键回退」只撤销所选目录的汉化。主窗口「浏览」仍可用于检查未适配的目录。

切换只更改本工具的目录选择，保留原安装，不复制或卸载程序，也不改变系统快捷方式。仅记住上一次选择，不是磁盘备份；删除或覆盖旧目录后无法通过路径恢复。文件检查不等于实际启动和工程验证。

本体更新包固定为 ST Windows `6.19.0`（`6.19.0-RC3`），不代表在线最新版本。仅当本体较旧、当前环境和目标构建均受支持且汉化配置正常时才建议更新。未检测到安装、已有同版或更高版本等情况仍可确认后单独下载。此入口不运行安装器、不覆盖安装，不代表新版汉化已经适配。

原地升级前先确认工程目录（包括 `.ioc`、用户代码和生成工程）、固件库目录（默认 `~/STM32Cube/Repository`，也可能自定义）、CubeMX 用户设置（`~/.stm32cubemx`）与安装目录各自的备份。安装目录内的 `STM32CubeMX.l4j.ini`、JRE、插件和汉化文件不能直接当成跨版本可迁移数据；应使用新版文件启动，再按新版兼容性重新应用汉化。用项目副本验证生成与构建，避免让新 CubeMX 覆盖唯一一份旧工程。未验证回退前，不删除旧安装或备份。

## 下载与校验

仓库已迁移至 `Ariember`。旧版补丁若提示“更新服务器返回了不可信的下载地址”，请按下列步骤手动升级到 v1.0.6 或更高版本。之后可继续使用自动更新。

1. 打开 [Releases](https://github.com/Ariember/STM32CubeMX-Chinese-Patcher/releases/latest)。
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
4. 显示“兼容性检查通过”后，点击“应用汉化”。此操作不会启动 CubeMX；安装目录需要管理员权限时，Windows 会显示 UAC 确认。
5. 显示“已汉化”后，点击“启动汉化版”。按钮只调用所选安装目录的 `STM32CubeMX.exe`，不会修改配置。也可直接通过原有快捷方式或主程序启动，无须打开汉化工具。

标题栏“关于”旁的“使用指南”可离线打开，以 STM32F103C8T6 和 Keil MDK 为例，说明固件包在线安装或 ZIP 离线导入、确认已安装版本、生成工程和重新编译。这是持续维护的入门示例；固件包仍需自行从 ST 获取。进一步参考 [ST 固件包安装手册](https://dev.st.com/stm32cube-docs/stm32cubemx/6.18.0/en/docs/markup/CubeMX_UserManual/chapters/03_3_installing_and_running_stm32cubemx.html)和 [Keil 工程构建手册](https://www.keil.com/support/man/docs/uv4cl/uv4cl_ca_buildproject.htm)。

单文件 EXE 已内置汉化 Agent 和词典，不需要旧补丁、旧快捷方式或验证副本。运行状态和汉化配置只对应界面上显示的安装目录；指向另一套安装或临时注入 Agent 的快捷方式，不会改变该目录的汉化配置。

如果所选目录已配置验证版汉化（`codex-zh-agent`），启动器显示“已汉化 · 可迁移”。关闭 CubeMX 后点击“迁移汉化”，会切换为发布版启动项，保留原配置备份和旧载荷，不会同时加载两份 Agent。迁移后仍单独点击“启动汉化版”；迁移前可使用原入口。

如需恢复原界面，退出 CubeMX 后点击“一键回退”。回退仅移除本工具管理的 `-javaagent:` 启动项，不会用旧备份覆盖整个 `STM32CubeMX.l4j.ini`。汉化载荷和首次配置备份会保留，便于检查和再次启用。

操作日志位于 `%LOCALAPPDATA%\STM32CubeMX-Chinese-Patcher\logs\app.log`，可用于定位安装检测、权限或文件冲突问题。

自动更新包下载到 `%LOCALAPPDATA%\STM32CubeMX-Chinese-Patcher\updates`。下载过程可取消，程序会根据同一 Release 中的 `SHA256SUMS.txt` 校验 SHA-256；校验失败的临时文件会自动删除。检查失败时仅记录日志，不影响主界面启动；也可通过标题栏“关于”菜单打开关于窗口后重试。

## 自动检测顺序

1. 上次手动选择且仍有效的安装目录
2. 用户环境变量 `STM32CubeMX_PATH`
3. 当前用户和本机的 Windows 卸载注册表
4. 常见安装目录

每个候选目录都必须同时包含 `STM32CubeMX.exe` 和 `STM32CubeMX.l4j.ini`。点击“浏览”可以切换安装，刷新按钮检查当前目录而不切换到其他安装。运行状态会识别主程序及安装目录内置 JRE 的 `java.exe` / `javaw.exe`。

## 文件安全与回退策略

- CubeMX 正在运行或运行状态未知时拒绝修改。
- 同名载荷既不匹配内置内容，又无法通过受管启动项或有效状态文件确认归属时，视为冲突并拒绝覆盖。
- JAR、词典、INI 和状态文件均先写入同目录临时文件，再替换目标文件。
- 提交前校验目标文件未被其他程序改动；检测到并发修改时中止。
- 同一 Windows 会话内，同一 CubeMX 安装同一时间只允许一个汉化或回退操作。
- 多文件提交失败时，仅在目标仍是本次写入内容时恢复操作前状态，避免覆盖后续外部改动。
- 首次汉化会保存 `STM32CubeMX.l4j.ini.before-zh-agent`。

## 已知限制

- 当前汉化主要覆盖 Swing/AWT 界面，CubeMX 内嵌浏览器页面可能仍显示英文。
- 检查固件包时，CubeMX 会锁定软件包管理器窗口。为避免界面卡住，补丁保留该窗口的英文标题，窗口内的按钮和提示仍会汉化。
- CubeMX 升级后新增或变更的界面文案可能需要补充词典。
- 为降低新版界面变化造成启动或翻译异常的风险，未验证版本默认不允许汉化。
- 本项目旨在降低 STM32CubeMX 的上手门槛，仍建议同时熟悉常用英文术语和官方文档。

## 开发与验证

开发环境需要 Windows 10/11 和 .NET 10 SDK。修改 Agent 源码时，还需使用 JDK 21 在仓库根目录重建内嵌 JAR 并运行 Swing 测试。

```powershell
.\scripts\build-agent.ps1
.\scripts\test-agent.ps1
```

在仓库根目录运行以下命令验证补丁并打包。

```powershell
dotnet test .\STM32CubeMX.ChinesePatcher.slnx -c Debug
dotnet build .\src\STM32CubeMX.ChinesePatcher\STM32CubeMX.ChinesePatcher.csproj -c Debug
.\scripts\verify-integration.ps1
.\build.ps1
```

`build.ps1` 会运行测试、生成自包含单文件应用，并输出 EXE 的 SHA-256。发布产物位于：

```text
artifacts\publish\win-x64\STM32CubeMX-Chinese-Patcher.exe
```

升级 CubeMX 后，可先将完整安装目录复制到项目 `artifacts`，再对隔离副本运行兼容性验证：

```powershell
.\scripts\verify-cubemx-compatibility.ps1 -CubeMxRoot .\artifacts\6190-smoke\MX
```

兼容性脚本会启动并修改指定的 CubeMX 副本。请勿将日常使用的安装目录作为 `CubeMxRoot`。

## 发布流程

1. 确认默认分支已包含待发布代码，并准备好发布说明。
2. 在 GitHub 的 Actions 页面选择 `Release`，点击 `Run workflow`。
3. 输入稳定语义化版本标签，例如 `v1.0.1`。

工作流会验证分支和标签格式，将标签版本写入发布产物，运行测试并构建 `win-x64` 单文件程序，然后创建或更新对应的 GitHub Release，上传带版本号的 EXE 与 `SHA256SUMS.txt`。

## 项目结构

- `src\STM32CubeMX.ChinesePatcher.Core`：安装检测、进程检测、状态识别和补丁事务。
- `src\STM32CubeMX.ChinesePatcher`：WPF 界面、内置载荷、UAC 协调和日志。
- `tests\STM32CubeMX.ChinesePatcher.Tests`：核心服务和界面逻辑测试。
- `scripts`：集成验证与 CubeMX 兼容性验证脚本。

STM32CubeMX 是 STMicroelectronics 的注册商标。本项目与 STMicroelectronics 无隶属或背书关系。
