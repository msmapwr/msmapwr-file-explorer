# <img src="Assets/MFE.svg" width="44" height="44" align="center" alt=""> Msmapwr File Explorer

[![Windows release](https://github.com/msmapwr/msmapwr-file-explorer/actions/workflows/release.yml/badge.svg)](https://github.com/msmapwr/msmapwr-file-explorer/actions/workflows/release.yml)

面向 Windows 11 x64 的 WinUI 3 文件管理器。启动时以单栏打开「此电脑」。按 Ctrl+Shift+S 可打开双栏，同时查看源目录和目标目录。支持按文件名搜索、差分复制和可选的 SHA-256 校验。

## Msmapwr Git

**主分支已将 MG 内置到 MFE，同时保留独立程序。** 点击工具栏的「Git」在当前窗口进入工作区，点击「返回文件」恢复之前的目录和选择。需要单独使用时， 下载 `Msmapwr-Git-v版本号-win-x64.zip`，完整解压后运行 `MsmapwrGit.exe`。无需安装文件管理器。两个程序都使用下方的共享运行库，Git 功能另需 [Git for Windows](https://git-scm.com/download/win) 并确保 `git.exe` 位于 PATH。

界面参考 [FluentHub](https://github.com/FluentHub/FluentHub) 的 Fluent 风格，采用 WinUI 3、Mica 和左侧导航。也可从命令面板选择「打开 Msmapwr Git」。单选文件夹时打开该目录，否则使用当前栏。也可以直接指定仓库或子目录。

```powershell
.\MsmapwrGit.exe "D:\Projects\Example"
```

| 操作 | 用法 |
| --- | --- |
| 打开 | 选择可信目录，或输入路径按 Enter。子目录会定位到仓库根目录 |
| 初始化和克隆 | 输入已有目录路径后点击「初始化」，或选空目录并点击「克隆」输入 HTTPS 地址 |
| 查看差异 | 在「更改」中选择文件。部分暂存的文件分别显示工作区和暂存区差异 |
| 暂存与提交 | 按文件暂存、取消暂存，或确认后全部暂存。输入说明并确认后，提交当前仓库的全部暂存内容 |
| 提交历史 | 查看最近 150 个提交，选择一项查看作者、时间和补丁 |
| 本地分支 | 工作区干净且已有提交时可创建并切换分支，或选择其他本地分支切换 |
| 同步 | 抓取远端更新，确认后仅快进拉取，或推送到当前分支已配置的上游 |
| Git 命令 | 在所示目录直接运行 Git for Windows。可输入 `status --short`、`git stash list`、`tag -l`、`worktree list` 或其他 Git 参数，点「执行」后查看退出码和输出 |
| 终端 | 在所选目录打开交互式命令提示符，用于 `git rebase -i`、交互式暂存、认证、编辑器或管道，完成后刷新仓库 |

「Git 命令」不经 shell，不接受交互输入，标准输出和错误输出分别最多显示约 256K 字符。命令按当前用户权限执行，可能删除文件、改写历史或启动其他程序。中止进程可能留下锁文件或未完成的操作。不要输入不可信命令或明文令牌。

请只打开可信仓库，Git 操作可能执行本地钩子和过滤器。提交需要 Git 已配置用户姓名与邮箱，远端操作使用本机已有凭据。强推、硬重置等操作可通过命令或终端执行。遇到冲突可用编辑器和终端处理，再点「刷新」。每个差异最多显示 2,000 行或约 256K 字符，仓库列表命令输出上限为 8 Mi 个字符。

## 下载与运行

1. 在 [Releases](https://github.com/msmapwr/msmapwr-file-explorer/releases) 中按需下载 `Msmapwr-File-Explorer-*-win-x64.zip` 或 `Msmapwr-Git-*-win-x64.zip`。主分支的测试包位于 [Actions](https://github.com/msmapwr/msmapwr-file-explorer/actions/workflows/release.yml) 成功运行记录的 Artifacts 区域。
2. 首次使用前确认已安装 [.NET 11 Runtime x64](https://dotnet.microsoft.com/en-us/download/dotnet/11.0) 和 [Windows App Runtime 2.7 x64](https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/downloads)。压缩包不含这两个运行库。完整解压到独立目录，保留所有 DLL 和资源，运行 `MFE.exe` 或 `MsmapwrGit.exe`。
3. 如需核对下载完整性，在下载目录运行下列命令，将输出与同名 `.zip.sha256` 文件中的第一列比对。当前版本包未做代码签名。

```powershell
Get-FileHash -Algorithm SHA256 .\Msmapwr-*-v*-win-x64.zip
```

## 单栏与双栏

- 在实际目录中，点击「新建」可创建文件夹或空白文件。选中一项后按 F2 重命名。遇到同名项会保留原文件并在底部提示。
- 选中文件或文件夹，复制或剪切后进入其他本地目录粘贴。地址框中编辑文本时，复制、剪切和粘贴作用于文本。
- 点击「双栏」切换布局。收起时保留活动栏，再次展开可继续浏览另一栏的目录。

- 右击文件或按 Shift+F10 打开菜单。右击多选中的一项可批量剪切、复制或传到对栏。右击列表空白处可新建、粘贴或刷新。
- 双栏都进入目录后，可拖动选中项到对栏列表。默认复制，按住 Shift 拖放可移动。目标是对栏当前目录，即使指针落在子文件夹上也一样。仅支持同一窗口内的跨栏拖放。
- 单击驱动器进入根目录。侧边栏和工具栏作用于带强调色边框的活动栏，底部显示当前栏位。点击面包屑返回任意一级，在磁盘根目录向上返回「此电脑」。
- 拖动中间分隔条调整宽度，点击「等宽分栏」恢复。两栏分别保存路径、历史、选择及排序方式。
- 两栏都进入实际目录后，在来源栏用 Ctrl 或 Shift 多选。工具栏会标出复制和移动的方向。按名称、大小或修改时间重新排序时会保留选择。
- 双击或按 Enter 打开文件和目录。外部修改会触发合并刷新。地址编辑、框选及传输期间暂停自动刷新，也可按 F5 重新读取。
- 在列表空白处或左侧窄边拖动框选，按住 Ctrl 可追加选择，靠近上下边缘可连续滚动。图片和视频按需加载缩略图，无法解码时显示图标。

### 回收与还原

选中项目按 Delete，核对目录和项目后确认。仅支持本地固定 NTFS 卷上的普通短路径，拒绝链接及回收站内部路径。Windows 仍可能因系统配置或文件过大而提示永久删除，**此时请取消**。

按 Ctrl+Z 或点击「撤销删除」仅还原本窗口最近一批已确认回收的项目。遇到同名项会跳过，可先移走冲突文件再重试。原目录或回收站对象已变更时请在系统回收站中检查。关闭窗口后撤销记录失效。

## 复制与移动

| 入口 | 适合场景 | 同名文件处理 |
| --- | --- | --- |
| 复制到对栏、移动到对栏 | 日常文件整理 | 使用 Windows Shell 的进度、冲突与取消对话框 |
| 高级复制 | 补齐缺失文件 | 默认保留同名文件，合并已有目录 |
| 高级复制 + 替换选项 | 更新一份已有副本 | 大小或修改时间任一不同即替换，包括目标时间较新的情况 |

高级复制参考 [FastCopy 的差分与验证选项](https://fastcopy.jp/help/fastcopy_eng.htm)。确认来源、目标和模式后点击「开始复制」。状态栏显示完成数、跳过数与传输进度，点击「取消复制」可停止当前任务。

勾选 **SHA-256 校验** 会逐个比较源文件和目标端临时副本的数据，成功后再将副本改为正式文件名。校验会增加读取量，仅覆盖本次实际复制的文件。大小和时间均相同的文件在差分模式下会跳过，即使内容不同。

高级复制跳过源端的符号链接和联接等重解析点，遇到目标链接或读写错误会停止。取消或出错时，已完成的文件与已创建的目录会保留。高级复制不会清理目标目录中多出的文件。

## 即时搜索

按 **Ctrl+F** 或点击「搜索」。在普通目录中搜索该目录及其子目录，在「此电脑」中搜索就绪的本机磁盘。输入时会更新结果，双击文件可进入其所在目录并选中它，双击文件夹直接进入该文件夹。

只想查看当前文件夹里的匹配项时，按 **Ctrl+Shift+F** 或点击排序旁的筛选按钮。筛选在已加载的列表上运行，左右栏条件互不影响。排序和刷新保留条件，换目录或按 Esc 会清除条件。搜索和筛选支持以下写法。

| 输入 | 匹配规则 |
| --- | --- |
| `"blue sky" -draft ext:png` | 名称包含连续短语 blue sky，排除 draft，仅显示 PNG |
| `file: -ext:zip;rar` | 排除 ZIP 和 RAR 文件及所有文件夹 |
| `项目 报告` | 名称同时包含两个词，忽略大小写 |
| `photo-??.jpg` | 两个问号各匹配一个字符，星号可匹配任意长度 |
| `*.pdf` | 名称以 .pdf 结尾 |
| `ext:jpg;png 旅行` | 名称包含“旅行”的 JPG 或 PNG 文件 |
| `folder: 项目` | 只匹配文件夹 |
| `file: report*` | 只匹配名称以 report 开头的文件 |

搜索借鉴 [Everything 的查询语法](https://www.voidtools.com/support/everything/searching/)。打开搜索窗口时在后台遍历并建立内存索引，可在扫描期间输入查询。每次最多索引 250,000 项，显示前 200 个匹配。目录很大时可先进入更小的范围。关闭后停止扫描，重新打开可重新索引。搜索仅匹配名称，跳过无法访问的位置和重解析点。

## 共享文件工具（主分支）

MFE 单选文件后按空格，或使用右键菜单、工具栏的「预览」。未选中文件时点工具栏「预览」可选择文件。MG 点击「打开文件」，无需先打开仓库。也可以在「更改」列表选中文件后按空格或点击「预览工作区文件」，查看和编辑的是磁盘上的版本，即使选中的是已暂存行。保存后仍需自行暂存。

| 格式 | 操作与限制 |
| --- | --- |
| JPG、PNG、GIF、BMP、WebP、HEIC、AVIF、TIFF、ICO 等 | 图片可缩放和适应窗口，解码长边最多 4096 像素 |
| MP3、WAV、FLAC、M4A、AAC、OGG、WMA、MP4、MOV、MKV、AVI、WebM 等 | 使用播放控件或空格暂停、继续。← / → 在当前列表内切换音乐，或切换图片和视频。实际支持取决于 Windows 解码器 |
| 文本、代码、Markdown、JSON、CSV、日志等 | 以纯文本编辑，Ctrl+S 保存。支持 1 MiB 以内的 UTF-8、带 BOM 的 UTF-16。保留编码和换行风格，混合换行只读。保存前比对原文件，发现外部变化时拒绝覆盖 |
| PDF | 按页渲染，← / → 翻页，支持缩放 |
| DOCX、XLSX、PPTX、ODT、ODS、ODP 等 | 只读提取段落、单元格或幻灯片文字，不还原版式。最多读取 100 个工作表或幻灯片，XML 总计 8 MiB，摘要约 128K 字符 |
| ZIP、JAR、EPUB、APK、CBZ 等 | 仅列目录及大小，最多 2000 项。ZIP 及基于 ZIP 的文档限 128 MiB |
| TAR、TAR.GZ、7z、RAR 等 | 调用 Windows 自带的 tar.exe 列目录，最多 10 秒，兼容性取决于系统版本和归档格式 |

Esc 关闭，未保存的编辑需确认放弃。其他二进制文件尝试显示系统缩略图及大小。旧版 DOC、XLS、PPT、加密文档和缺少解码器的文件可通过「打开方式」选择外部程序。仅打开可信文件。

## 命令面板与设置

点击工具栏的「命令」或按 **Ctrl+Shift+P**，输入命令名称或快捷键查找操作。用 ↑ / ↓ 选择，Enter 执行，Esc 关闭，也可直接点击列表项。可用命令随当前目录、所选文件和双栏状态变化。回收文件仍需确认。

按 **Ctrl+K** 打开设置，可切换跟随系统、浅色或深色主题，设置宽窗口启动时是否显示导航栏，以及双栏时左栏占比（30% 至 70%，每档 10%）。启动仍以单栏打开「此电脑」。临时拖动分隔条不会修改保存的比例。

命令面板、设置、搜索、快速筛选和单双栏切换可自定义快捷键。点击对应输入框，按下或输入 Ctrl 或 Ctrl+Shift 加一个英文字母。重复组合和保留键无法保存。「恢复默认值」需点击「保存」才生效。设置以 JSON 保存在当前用户的本地应用数据目录，开发包与解压版的存储位置可能不同。

## 默认快捷键

| 快捷键 | 操作 |
| --- | --- |
| Ctrl+Shift+P、Ctrl+K | 命令面板、设置 |
| Ctrl+L、Esc | 编辑地址、撤销地址编辑 |
| Alt+←、Alt+→、Alt+↑ | 后退、前进、上一级 |
| Delete、Ctrl+Z | 移至回收站、撤销最近一批回收 |
| Shift+F10 | 打开文件列表的上下文菜单 |
| Ctrl+Shift+S | 切换单栏和双栏 |
| Ctrl+Shift+N、F2 | 新建文件夹、重命名单个选中项 |
| Ctrl+C、Ctrl+X、Ctrl+V | 复制、剪切、粘贴 |
| F5、F6 | 刷新当前栏、双栏时切换到对栏地址框 |
| Ctrl+F | 搜索目录树 |
| Ctrl+Shift+F | 筛选当前目录 |
| 空格、←、→、Esc | 预览文件、切换媒体或翻页、关闭窗口 |
| Ctrl+A、Enter | 全选、打开选中项 |

## 源码结构

版本变化见 [更新日志](CHANGELOG.md)。MFE 保留根目录的 `MFE.csproj` 和 `App.xaml` 作为工程和应用入口，独立 MG 的入口位于 [GitApp/](GitApp/)。

| 目录 | 职责 |
| --- | --- |
| [Explorer/Shell/](Explorer/Shell/) | 主窗口、主页面、命令路由和文件交互 |
| [Explorer/Browser/](Explorer/Browser/) | 浏览栏、驱动器、图标、筛选、框选和目录监听 |
| [Explorer/Dialogs/](Explorer/Dialogs/) | 搜索对话框和命令面板 |
| [Explorer/Settings/](Explorer/Settings/) | 偏好设置、快捷键和设置对话框 |
| [Explorer/FileOperations/](Explorer/FileOperations/) | 差分复制、系统传输和回收站操作 |
| [Shared/Git/](Shared/Git/) | 内置与独立 MG 共用的工作区、命令和仓库操作 |
| [Shared/Preview/](Shared/Preview/) | 图片、音视频、文本编辑与文档预览 |
| [Shared/Models/](Shared/Models/) | 两个程序共用的文件条目模型 |

同一控件的 XAML、代码隐藏文件和分部类放在一起。两个工程都会编译 `Shared/` 下的 C# 和 XAML，因此共享代码应避免引用 `Explorer/` 下的类型。

### 应用图标

[主图标](Assets/MFE.svg) 用于常规尺寸，[小图标](Assets/MFE-small.svg) 用于 16 至 32 像素。两者都使用透明背景和正方形画布，请等比缩放。编辑 SVG 后，可在 PowerShell 中运行以下命令重新生成 ICO 和 Windows 清单所需的 PNG。常规构建直接使用已提交的资源，无需安装 Node.js。

```powershell
$tools = Join-Path $env:TEMP 'mfe-icon-tools'
npm install --prefix $tools --ignore-scripts --no-audit --no-fund @resvg/resvg-js@2.6.2
$env:NODE_PATH = Join-Path $tools 'node_modules'
node scripts/Export-Icon.cjs
```

## 本地开发

使用 Windows 11 x64、.NET 11 SDK 和 WinApp CLI。开发包注册需要开启 Windows 开发人员模式。在仓库根目录运行以下命令。

```powershell
dotnet build -p:Platform=x64
winapp run . --arch x64 --devtools off
winapp run . -c Release --arch x64 --devtools off
winapp run ./GitApp/MsmapwrGit.csproj -c Release --arch x64 --devtools off
```

使用 PowerShell 7 分别构建文件管理器和 Git 客户端的框架依赖包。下例版本号仅用于演示，输出路径为 `artifacts/dist`。

```powershell
./.github/publish.ps1 -Version 1.2.3
```

### 大目录性能检查

在仓库根目录用 PowerShell 7 运行 `./scripts/Measure-Browser.ps1 -Directory 'D:\MFE-Test'`，替换为已有的本地测试目录。脚本以 Release 项目模式启动新窗口，记录主窗口句柄出现时间、消息响应、UI 自动化列表项数和进程工作集。目录超过一万项时，底部显示首批数据和完整列表提交耗时。脚本不创建测试文件，保留窗口便于继续检查滚动。

## 自动发布

推送到 `main` 时，GitHub Actions 构建 Windows x64 框架依赖包并分别上传 MFE-win-x64 和 Msmapwr-Git-win-x64 两份测试产物。推送形如 `v1.2.3` 的正式版本标签时，工作流额外核对 SHA-256，生成发布说明并创建 GitHub Release。手动运行时选择分支可只做构建验证。已有公开版本会跳过，遇到同名草稿会停止供维护者检查。

```powershell
git tag -a v1.2.3 -m "Msmapwr File Explorer 1.2.3"
git push origin v1.2.3
```

[发布工作流](.github/workflows/release.yml) · [开发计划与验证记录](DEVELOPMENT_PLAN.md) · [项目指引](AGENTS.md)
