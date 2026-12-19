# <img src="Assets/MFE.svg" width="44" height="44" align="center" alt=""> Msmapwr File Explorer

[![Windows release](https://github.com/msmapwr/msmapwr-file-explorer/actions/workflows/release.yml/badge.svg)](https://github.com/msmapwr/msmapwr-file-explorer/actions/workflows/release.yml)

Msmapwr File Explorer（MFE）是一款用 WinUI 3 开发的 Windows 11 x64 文件管理器。启动后，你会看到单栏的「此电脑」。按 **Ctrl+Shift+S** 切换到双栏，就能把源目录和目标目录并排打开。MFE 可以按文件名搜索，复制文件时还可以选择差分复制和 SHA-256 校验。

[下载与运行](#下载与运行) · [默认快捷键](#默认快捷键) · [更新日志](CHANGELOG.md)

## Msmapwr Git

**在 MFE 里使用**　点击工具栏的「Git」，或在命令面板选择「打开 Msmapwr Git」。如果只选中了一个文件夹，Msmapwr Git（MG）就打开这个文件夹。否则，它会使用当前栏的目录。

主分支的 MG 直接在 MFE 窗口里打开。点「返回文件」就能回到原来的目录，之前选中的文件也会保留。v1.0.0 会另开一个 Git 窗口。

**单独使用**　下载 `Msmapwr-Git-v版本号-win-x64.zip`，完整解压后运行 `MsmapwrGit.exe`，无需安装 MFE。两个程序需要相同的[运行库](#下载与运行)。使用 Git 功能前，请安装 [Git for Windows](https://git-scm.com/download/win)，并确认能从 PATH 找到 `git.exe`。

MG 的界面参考了 [FluentHub](https://github.com/FluentHub/FluentHub) 的 Fluent 风格，采用 WinUI 3、Mica 背景和左侧导航。启动独立版时，可以直接指定仓库或其中的子目录。

```powershell
.\MsmapwrGit.exe "D:\Projects\Example"
```

| 操作 | 用法 |
| --- | --- |
| 打开 | 选择可信目录，或输入路径后按 Enter。如果选的是仓库里的子目录，MG 会自动定位到仓库根目录 |
| 初始化和克隆 | 输入已有目录的路径，点「初始化」。要克隆仓库，先选一个空目录，再点「克隆」并输入 HTTPS 地址 |
| 查看差异 | 在「更改」中选择文件。只暂存了部分修改时，可以分别查看工作区和暂存区的差异 |
| 暂存与提交 | 可以逐个暂存或取消暂存，也可以确认后全部暂存。输入提交说明并确认，会提交当前仓库中所有已暂存的更改 |
| 提交历史 | 列出最近 150 次提交。选中一条即可查看作者、时间和补丁 |
| 本地分支 | 仓库已有提交且工作区干净时，可切换到已有的本地分支，也可创建新分支并切换过去 |
| 同步 | 抓取远端更新，确认后以快进方式拉取，或推送到当前分支已配置的上游 |
| Git 命令（主分支） | 在界面显示的目录中运行 Git for Windows。输入 `status --short`、`git stash list`、`tag -l`、`worktree list` 或其他 Git 参数，点「执行」查看输出和退出码 |
| 终端（主分支） | 在所选目录打开命令提示符。需要交互式暂存、认证、编辑器或管道时，可在这里操作，例如运行 `git rebase -i`。操作完成后刷新仓库 |

提交前，先在 Git 中配置姓名和邮箱。远端操作会使用本机已有的凭据。遇到冲突时，可以用编辑器和终端处理，再点「刷新」。

### 处理文本冲突（主分支）

1. 在「更改」列表顶部选择「双方修改」或「双方新增」的文件，按空格打开工作区版本。
2. 核对双方内容，手动合并并移除冲突标记。按 Ctrl+S 保存，关闭编辑器。
3. 点击「标记为已解决并暂存」。确认后，MG 会暂存这个文件在磁盘上的全部内容。逐个解决冲突后，检查暂存区，再按当前 Git 操作的要求提交或在终端继续。

MG 会检查常见冲突标记，无法判断合并结果是否正确。如果正文恰好以一串等号等标记开头，请核对后在终端处理。删除、链接、二进制和编辑器无法处理的文件也请使用终端。只要还有未解决的冲突，「全部暂存」和提交按钮就会保持禁用。

### Git 命令与仓库安全

**只打开可信的仓库。** Git 可能运行本地钩子和过滤器。「Git 命令」和「终端」都能执行强推、硬重置等操作。命令以当前用户的权限运行，可能删除文件、改写历史或启动其他程序。不要输入来源不明的命令或明文令牌。中止命令后，可能需要处理残留的锁文件或尚未完成的操作。

「Git 命令」直接调用 Git，不经过 shell，也不接受交互输入。标准输出和错误输出各最多显示约 256K 字符，超出部分会截断。单份差异最多显示 2,000 行或约 256K 字符，仓库列表命令最多输出 8,388,608 个字符。

## 下载与运行

1. 从 [Releases](https://github.com/msmapwr/msmapwr-file-explorer/releases) 下载文件管理器 `Msmapwr-File-Explorer-*-win-x64.zip` 或独立版 Git 客户端 `Msmapwr-Git-*-win-x64.zip`。想试用主分支的新功能，可在 [Actions](https://github.com/msmapwr/msmapwr-file-explorer/actions/workflows/release.yml) 中打开一次成功的构建，在 Artifacts 下下载测试包。
2. 首次运行前，请安装 [.NET 11 Runtime x64](https://dotnet.microsoft.com/en-us/download/dotnet/11.0) 和 [Windows App Runtime 2.7 x64](https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/downloads)。压缩包不含这两个运行库。
3. 将每个压缩包完整解压到单独的目录，保留所有 DLL 和资源文件。双击 `MFE.exe` 或 `MsmapwrGit.exe` 启动。

当前版本没有代码签名。要检查下载是否完整，在下载目录运行以下命令，核对输出的哈希值是否与同名 `.zip.sha256` 文件的第一列一致。

```powershell
Get-FileHash -Algorithm SHA256 .\Msmapwr-*-v*-win-x64.zip
```

## 单栏与双栏

单击驱动器进入根目录，双击文件或文件夹即可打开，也可以选中后按 Enter。点击地址栏中的任一级目录可以直接返回。在磁盘根目录向上一级就回到「此电脑」。

- **新建和重命名**　进入文件夹后，点「新建」创建文件夹或空白文件。选中一项后按 F2 重命名。如果名称已被占用，MFE 会保留原文件，并在窗口底部提示。
- **选择文件**　用 Ctrl 或 Shift 多选，或从列表空白处、左侧窄边拖动框选。按住 Ctrl 框选可追加项目，拖到上下边缘会连续滚动。按名称、大小或修改时间排序后，已选项仍会保留。
- **复制和粘贴**　复制或剪切文件、文件夹后，进入另一个本地目录粘贴。编辑地址时，复制、剪切和粘贴只作用于地址框中的文字。
- **右键菜单**　右击文件或按 Shift+F10 打开菜单。多选后右击任一选中项，可批量剪切、复制或传到对栏。右击空白处可新建、粘贴或刷新。

点击「双栏」后，两栏各自保留路径、浏览历史、选择和排序方式。带强调色边框的是当前栏，窗口底部也会标出位置。侧边栏和工具栏的操作都作用于当前栏。

- 两栏都打开文件夹后，在来源栏选中文件。工具栏会标出复制和移动的方向。
- 拖到对栏默认复制，按住 Shift 拖放则移动。**目标始终是对栏当前打开的目录**，即使指针停在子文件夹上也一样。跨栏拖放仅限同一窗口。
- 拖动中间的分隔条调整宽度，点「等宽分栏」恢复等宽。收起双栏时会保留当前栏，再次展开就能接着浏览另一栏的目录。

外部程序修改文件后，MFE 会合并多次变化再刷新。编辑地址、框选或传输文件时，自动刷新会暂停。也可以按 F5 手动刷新。图片和视频的缩略图按需加载，无法解码时显示图标。

### 回收与还原

选中要删除的项目，按 Delete，核对目录和项目后再确认。回收功能仅适用于本地固定 NTFS 卷上的普通短路径，链接和回收站内部路径除外。受系统设置或文件大小影响，Windows 仍可能提示永久删除。**看到永久删除提示时，请点「取消」。**

按 Ctrl+Z 或点「撤销删除」，可以还原本窗口最近一批已确认移入回收站的项目。关闭窗口后，撤销记录就会失效。还原时遇到同名文件会跳过该项，移走冲突文件后可重试。如果原目录或回收站里的项目有变化，请打开系统回收站检查。

## 复制与移动

| 入口 | 适合场景 | 同名文件处理 |
| --- | --- | --- |
| 复制到对栏、移动到对栏 | 日常文件整理 | 使用 Windows Shell 的进度、冲突与取消对话框 |
| 高级复制 | 补齐缺失文件 | 默认保留同名文件，合并已有目录 |
| 高级复制 + 替换选项 | 更新一份已有副本 | 大小或修改时间只要有一项不同就会替换，即使目标文件的修改时间更晚 |

高级复制参考 [FastCopy 的差分与验证选项](https://fastcopy.jp/help/fastcopy_eng.htm)。确认来源、目标和模式后点击「开始复制」。状态栏显示完成数、跳过数与传输进度，点击「取消复制」可停止当前任务。

差分复制会跳过大小和修改时间都相同的文件，即使内容不同也会跳过。**勾选 SHA-256 校验也只会检查本次实际复制的文件。** MFE 会逐个比对源文件和目标目录中的临时副本，校验通过后再将副本改为正式文件名。这个过程会增加磁盘读取量。

高级复制会跳过源目录中的符号链接、联接等重解析点。遇到目标链接或读写错误时，复制会停止。取消或出错后，已复制完成的文件和已创建的目录都会保留。目标目录中多出来的文件也不会被删除。

## 即时搜索

按 **Ctrl+F** 或点「搜索」，可以按名称查找当前目录及其子目录里的文件和文件夹。从「此电脑」开始搜索时，范围是所有已就绪的本机磁盘。搜索结果会随输入更新。双击文件会打开它所在的目录并选中该文件，双击文件夹则直接进入。

只想在当前目录里找？按 **Ctrl+Shift+F** 或点排序旁的筛选按钮。筛选只查找已经加载的项目，两栏可以用不同的条件。排序或刷新会保留筛选条件，切换目录或按 Esc 会清除条件。

搜索和筛选都可以用下面这些写法。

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

查询写法参考了 [Everything 的查询语法](https://www.voidtools.com/support/everything/searching/)。打开搜索窗口后，MFE 会在后台扫描目录，在内存里建立索引。扫描期间就可以输入关键词。搜索只匹配名称，会跳过无法访问的位置和重解析点。

每次最多索引 250,000 项，只显示前 200 个匹配结果。如果目录很大，可以先进入子目录，缩小搜索范围。关闭搜索窗口会停止扫描，下次打开时重新建立索引。

## 共享文件工具（主分支）

- **MFE**　选中一个文件，按空格，或在右键菜单、工具栏中点「预览」。如果还没选文件，点工具栏的「预览」就能选择文件。
- **MG**　点「打开文件」即可选择文件，无需先打开仓库。在「更改」列表中，也可以选中文件后按空格或点「预览工作区文件」。

**MG 始终打开磁盘上的工作区文件。** 即使选中的是「已暂存」那一行，编辑并保存后，也要重新暂存才能把新改动一起提交。

| 格式 | 操作与限制 |
| --- | --- |
| JPG、PNG、GIF、BMP、WebP、HEIC、AVIF、TIFF、ICO 等 | 图片可缩放和适应窗口，解码长边最多 4096 像素 |
| MP3、WAV、FLAC、M4A、AAC、OGG、WMA、MP4、MOV、MKV、AVI、WebM 等 | 点播放控件或按空格暂停、继续播放。用 ← / → 切换曲目，或在图片和视频之间切换。能否播放取决于 Windows 解码器 |
| 文本、代码、Markdown、JSON、CSV、日志等 | 按 Ctrl+S 保存纯文本。可编辑 1 MiB 以内的 UTF-8 文件和带 BOM 的 UTF-16 文件。保存时保留原编码和换行符。混用换行符的文件只读。若其他程序已修改原文件，编辑器会拒绝覆盖 |
| PDF | 按页渲染，← / → 翻页，支持缩放 |
| DOCX、XLSX、PPTX、ODT、ODS、ODP 等 | 只读提取段落、单元格或幻灯片文字，不还原版式。最多读取 100 个工作表或幻灯片，XML 总计 8 MiB，摘要约 128K 字符 |
| ZIP、JAR、EPUB、APK、CBZ 等 | 仅列目录及大小，最多 2000 项。ZIP 及基于 ZIP 的文档限 128 MiB |
| TAR、TAR.GZ、7z、RAR 等 | 调用 Windows 自带的 tar.exe 列目录，最多 10 秒，兼容性取决于系统版本和归档格式 |

按 Esc 关闭预览窗口。如果有未保存的修改，编辑器会询问是否放弃。

对于其他二进制文件，MFE 和 MG 会尝试显示系统缩略图和文件大小。遇到旧版 DOC、XLS、PPT、加密文档或缺少解码器的媒体文件，可以点「打开方式」选择外部程序。请只打开可信文件。

## 命令面板与设置

点击工具栏的「命令」或按 **Ctrl+Shift+P**，输入命令名称或快捷键查找操作。用 ↑ / ↓ 选择，Enter 执行，Esc 关闭，也可直接点击列表项。可用命令随当前目录、所选文件和双栏状态变化。回收文件仍需确认。

按 **Ctrl+K** 打开设置。主题可以跟随系统，也可以固定为浅色或深色。还可以选择在宽窗口启动时是否显示导航栏，或设置双栏时左栏的宽度占比（30% 至 70%，每档 10%）。拖动分隔条只会临时调整宽度，不会改动已保存的比例。下次启动时，MFE 仍会以单栏打开「此电脑」。

命令面板、设置、搜索、快速筛选和单双栏切换都能自定义快捷键。点对应的输入框，按下或手动输入快捷键。用 Ctrl 或 Ctrl+Shift 搭配一个英文字母即可。重复组合和保留键无法保存。点「恢复默认值」后，还要点「保存」才会生效。

设置以 JSON 格式保存在当前用户的本地应用数据目录中。开发包和解压版的保存位置可能不同。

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

MFE 的项目文件 `MFE.csproj` 和应用入口 `App.xaml` 都在仓库根目录。独立版 MG 的入口在 [GitApp/](GitApp/)。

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

在 PowerShell 7 中运行下面的脚本，一次生成 MFE 和 MG 两个框架依赖包。示例中的版本号仅供演示，生成的文件位于 `artifacts/dist`。

```powershell
./.github/publish.ps1 -Version 1.2.3
```

### 大目录性能检查

在仓库根目录用 PowerShell 7 运行 `./scripts/Measure-Browser.ps1 -Directory 'D:\MFE-Test'`，把路径换成已有的本地测试目录。脚本不会创建测试文件。

脚本以 Release 项目模式打开新窗口，记录主窗口句柄出现的时间、消息响应情况、UI 自动化检测到的列表项数和进程工作集。目录超过一万项时，窗口底部会分别显示提交首批数据和完整列表的耗时。脚本结束后窗口会保留，方便继续检查滚动是否流畅。

## 自动发布

每次推送到 `main`，GitHub Actions 都会构建 Windows x64 框架依赖包，并上传 MFE-win-x64 和 Msmapwr-Git-win-x64 两个测试包。只想验证构建时，可以手动运行工作流并选择分支。

推送形如 `v1.2.3` 的正式版本标签后，工作流还会核对 SHA-256、生成发布说明并创建 GitHub Release。如果同名版本已经公开，工作流会跳过发布。如果发现同名草稿，工作流会停止，留给维护者检查。

```powershell
git tag -a v1.2.3 -m "Msmapwr File Explorer 1.2.3"
git push origin v1.2.3
```

[发布工作流](.github/workflows/release.yml) · [开发计划与验证记录](DEVELOPMENT_PLAN.md) · [项目指引](AGENTS.md)
