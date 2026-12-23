# ZipMate 压缩管家 1.1.1

把 **7-Zip 26.06** 的强劲内核，装进一个更顺手的 Windows 桌面工作台。

ZipMate 是一个原生 WinForms 压缩管理器：它提供 Codex 风格的深色工作区、左侧工作区导航、顶部命令栏、压缩包内浏览和完整的资源管理器右键菜单，同时使用 7-Zip 官方的 `7z.exe` / `7z.dll` 作为压缩与解压引擎。

> **关于“融合 WinRAR”**：这里没有把 WinRAR 的专有代码或素材拷进来。WinRAR 的代码和图标受版权保护，无法合法地直接合并。本项目实现的是 **7-Zip 引擎 + 原创的 WinRAR 风格操作体验**；程序不能创建 RAR，但可以浏览、测试和解压 RAR/RAR5。

## 下载哪个

| 版本 | 文件 | 说明 |
| --- | --- | --- |
| **安装版（推荐）** | [ZipMate-1.1.1-x64-setup.exe](https://github.com/coubann/ZipMate/releases/download/v1.1.1/ZipMate-1.1.1-x64-setup.exe) | 单个自包含 EXE。复制文件、创建快捷方式、注册右键菜单与压缩包关联、写入系统“应用和功能”卸载入口；会请求管理员权限。 |
| 绿色版 | [ZipMate-1.1.1-x64-portable.zip](https://github.com/coubann/ZipMate/releases/download/v1.1.1/ZipMate-1.1.1-x64-portable.zip) | 解压后运行 `ZipMate\ZipMate.exe`，不写安装目录、不留安装信息。 |
| 源码 | [ZipMate-1.1.1-source.zip](https://github.com/coubann/ZipMate/releases/download/v1.1.1/ZipMate-1.1.1-source.zip) | 源码、安装程序源码、构建脚本、测试与 7-Zip 26.06 原始引擎。 |

各附件旁均提供对应的 `.sha256.txt`。GitHub 仓库只跟踪源码、许可与测试；`app/`、`dist/` 是本地构建输出，不进入版本库。克隆源码后按下方“构建”一节可生成同样的发布包。

### 安装版

1. 双击 `ZipMate-1.1.1-x64-setup.exe`；Windows 会弹出管理员权限提示，请选择“是”。
2. 默认安装到 `%LOCALAPPDATA%\Programs\ZipMate`，可修改目录。
3. 保持勾选“注册右键菜单与压缩包打开方式”，点击“安装”。
4. 安装完成后，桌面与开始菜单会出现 ZipMate 快捷方式；开始菜单中也有“卸载 ZipMate”。
5. 卸载也可在“设置 → 应用 → 已安装的应用 → ZipMate 压缩管家”中完成。

安装程序会写入当前用户的右键菜单与文件关联，并把卸载程序复制为安装目录中的 `ZipMate-Uninstall.exe`。程序文件、设置与数据仍位于当前用户目录，不需要把 ZipMate 放到 Program Files。

### 绿色版

完整解压 `ZipMate-1.1.1-x64-portable.zip`，进入 `ZipMate` 文件夹，双击 `ZipMate.exe`。务必保留同级 `engine` 文件夹。

绿色版左下角有“启用菜单与文件关联 →”，也可以运行 `安装右键菜单.cmd`。如果当前桌面会话的进程完整性级别过低，Windows 会拒绝写入 `HKCU\Software\Classes`；这时会看到权限错误提示，**请改用安装版**。安装版会请求管理员权限，从而能在这种受限会话中完成注册。

## 已实现的功能

| 范围 | 内容 |
| --- | --- |
| 压缩 | 创建 7z、ZIP、TAR；0–9 压缩级别；7z 固实压缩、AES-256 加密文件名、分卷 |
| 加密 | 7z AES-256（可选加密文件名）；ZIP AES-256；密码确认与错误重试 |
| 解压 | 解压全部或所选项目；解压到当前、同名文件夹或指定路径；覆盖同名文件前确认 |
| 浏览 | 地址栏、后退/前进/上一级、快速访问与驱动器树、压缩包内文件夹双击浏览 |
| 详情 | 名称、大小、已压缩大小、压缩率、类型、修改时间、CRC32、加密；点击表头排序 |
| 工具 | 完整性测试、压缩包信息、文件名查找、快速向导、设置、最近打开、收藏夹 |
| 资源管理器 | 39 种压缩包扩展名的六个直接命令；任意文件/文件夹的三个直接压缩命令 |
| **文件关联** | 为 RAR、RAR5、7z、ZIP、TAR、GZ、XZ、CAB、ISO、WIM 等 39 种扩展名注册 ZipMate 的 ProgID、打开方式与当前用户默认关联 |
| **界面** | Codex 风格深色工作区：252 px 左侧工作区导航、顶部命令栏、简洁主标题与页面内动作、细分隔线表格和悬浮状态；使用 TableLayout/FlowLayout 自适应布局，长文本自动省略 |
| 其他 | 拖放压缩/打开、列表框右键菜单、磁盘文件移入回收站、压缩包内删除（可写格式）、查看临时文件清理 |
| 自动化 | `--pack`、`--extract-*`、`--test`、`--info`、`--add-*`、`--password`、`--volume`、`--headless` 等命令行参数 |

实际可读格式由 7-Zip 26.06 决定。

## 右键菜单与文件关联

ZipMate 会在当前用户下注册三类内容：

1. `SystemFileAssociations\<扩展名>\shell\ZipMate01Open…06Info`：为压缩包提供“用 ZipMate 打开”“解压到当前文件夹”“解压到同名文件夹”“解压到指定文件夹…”“测试压缩包”“压缩包信息”。
2. `AllFilesystemObjects\shell\ZipMate01AddDialog…03AddZip`：为所有文件和文件夹提供“添加到压缩文件…”“添加到同名 7z 压缩包”“添加到同名 ZIP 压缩包”。
3. 文件关联：
   - ProgID `HKCU\Software\Classes\ZipMate.Archive`：默认图标与 `"ZipMate.exe" --open "%1"` 命令；
   - 每种压缩包扩展名的 `OpenWithProgids` 加入该 ProgID，因此右键“打开方式”会出现 ZipMate；
   - 当前用户层 `.rar`、`.7z`、`.zip` 等扩展名默认值指向该 ProgID，因此在没有 `UserChoice` 的情况下，直接双击 RAR/7z/ZIP 会用 ZipMate 打开；
   - 如果用户曾通过 Windows“默认应用”为某格式指定了其他程序，系统保护的 `UserChoice` 会继续生效。ZipMate 不会绕过它，也不会破坏它。

安装前的当前用户默认值会备份到 `HKCU\Software\ZipMate\AssocBackup`，卸载时还原。卸载会移除 ZipMate 的 ProgID、打开方式条目与已恢复的原默认值，不会改动其他程序的条目。

菜单是当前用户级静态注册项，不加载任何 shell 扩展 DLL，也不锁定多选操作（菜单为单选设计）。Windows 11 上传统菜单项位于“显示更多选项”。

1.0.1 起的注册流程经高完整性安装核心实际运行并验证：`.rar/.7z/.zip/.tar` 的 shell 有效命令通过 `AssocQueryString` 解析为 `ZipMate.exe --open "%1"`；右键菜单通过 `Shell.Application.Verbs()` 枚举，并由 Shell 实际触发了“解压到同名文件夹”和“添加到同名 7z 压缩包”。

## 构建

需要 Windows 自带的 .NET Framework 4.x C# 编译器：
`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File package.ps1
```

`build.ps1` 编译 `src/*.cs` 到 `app/ZipMate/ZipMate.exe`，复制 `vendor/7zip/x64` 的引擎与 `packaging/` 的说明、脚本和许可。

`package.ps1` 生成绿色版 ZIP，随后调用 `build-setup.ps1` 把绿色版 ZIP 作为资源嵌入并编译 `ZipMate-Setup.exe`，最后生成源码包。

图标由 `tools/make_icon.py` 使用 Pillow 绘制；仓库已有生成好的 `assets/app.ico`，重新构建不需要 Python。

手动只编译安装程序（需要先由 `package.ps1` 生成绿色版 ZIP 载荷）：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File build-setup.ps1
```

## 测试

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tests\acceptance.ps1
```

验收脚本覆盖 23 项断言：7z/ZIP/TAR 创建与解压、选择性解压、AES-256 加密文件名、错误密码、分卷、RAR3/RAR5 提取、快速添加到 7z、拒绝创建 RAR。最新结果保存在 `tests/acceptance-last.txt`。

安装程序另经实际验证：

- 从 Setup.exe 的嵌入资源中成功提取绿色版载荷；
- 安装到测试目录，创建桌面与开始菜单快捷方式，并写入卸载注册表项；
- 安装后 `AssocQueryString` 对 `.rar` 解析为安装目录的 `ZipMate.exe --open "%1"`；
- 卸载后快捷方式、卸载项、`HKCU\Software\ZipMate` 与 `ZipMate.Archive` ProgID 均被清理，`.rar` 恢复为未关联状态。

界面流程通过 Windows UI Automation 实际走过：主窗口加载、打开 7z、压缩包内进入文件夹、查找、测试、解压、带密码与加密文件名的压缩、结果窗口、设置、关于、列表右键菜单。

速度回归（本机 AMD64 Windows 10，3500 个小文件、7z LZMA2）

- 原始 `7z.exe` 解压：约 1.06–1.25 s
- ZipMate 1.0.1 headless：约 1.36–1.48 s
- ZipMate 1.1.0 headless：约 1.13–1.28 s（已接近引擎本身；受磁盘缓存影响）；资源管理器“解压到同名文件夹”的全新目标快速路径约 0.97 s

1.1.0 去掉了 headless 模式不必要的进度输出，合并了界面进度刷新，目标目录不存在时跳过逐文件碰撞探测，
并让资源管理器“解压到同名文件夹”在目标不存在时跳过额外的整包清单读取。交互式解压仍显示进度窗口。

## 源码结构

| 文件/目录 | 作用 |
| --- | --- |
| `src/Models.cs` | 视图项、压缩包信息、地址定位、格式识别 |
| `src/AppCore.cs` | 路径、便携设置、日志、临时目录 |
| `src/SevenZipEngine.cs` | 7-Zip 进程封装、`-slt` 清单解析、进度流解析、取消、压缩/解压/测试/删除 |
| `src/Ui.cs` | 配色、字体、控件工厂、GDI+ 原创图标、进度条 |
| `src/DialogsBasic.cs` | 确认、密码、结果、错误、信息、设置、关于 |
| `src/DialogsTask.cs` | 进度窗口、添加到压缩包、解压目标、快速向导 |
| `src/MainForm.cs` | 主窗口布局、导航、列表、排序、查找、最近/收藏、拖放 |
| `src/MainForm.Actions.cs` | 界面动作：压缩、解压、查看、删除、信息、Shell 安装 |
| `src/ShellIntegration.cs` | 当前用户资源管理器菜单注册与卸载 |
| `src/FileAssociations.cs` | ZipMate.Archive ProgID、OpenWithProgids、默认关联备份/恢复 |
| `src/Cli.cs` | 命令行解析、批处理入口、快速压缩 |
| `installer/Setup.cs` | 自包含安装程序：嵌入载荷、安装向导、快捷方式、卸载 |
| `installer/setup.manifest` | 安装程序的管理员权限清单 |
| `tests/` | 验收脚本与 RAR3/RAR5 测试夹具 |
| `vendor/7zip/x64/` | 7-Zip 26.06 x64 原始引擎文件及其许可 |
| `packaging/` | 发布包说明、右键菜单安装/卸载批处理、MIT/第三方许可 |

## 设计取舍与已知限制

- **RAR 只读**：7-Zip 不支持创建 RAR；`--pack out.rar` 会明确返回失败。没有实现恢复卷、RAR 专有压缩、自解压 EXE。
- **安装程序需要管理员权限**：这是为了保证在低完整性/沙箱会话中也能写入当前用户注册表；安装位置仍是 `%LOCALAPPDATA%\Programs\ZipMate`，除 HKCU 外不改机器级设置。若提示被组策略禁用管理员权限，请改用普通桌面中的绿色版，或请管理员运行 Setup。
- **已有默认应用不会被强行覆盖**：Windows 10/11 的 `UserChoice` 受系统保护。ZipMate 会出现在“打开方式”中，但某格式若已被用户手动指定给别的程序，需要用户在“默认应用”里自行切换。
- **右键菜单为传统静态注册项**：Windows 11 上位于“显示更多选项”；不会出现在新式主右键菜单中。菜单为单选（`MultiSelectModel=Single`），不提供多选批量压缩。
- **密码传递**：密码通过本机子进程命令行参数传给 7z.exe；其他同用户进程在极短时间窗口内可能看到参数。没有做密码管理器式存储。
- **程序未代码签名**：SmartScreen 可能提示未知发布者；可用同时发布的 `.sha256.txt` 校验下载文件。安装程序会请求管理员权限，请只在核对哈希后运行。
- **原生 WinForms 界面**：布局在 100% 缩放的 Windows 10 虚拟机中验证；高 DPI 使用系统 DPI 感知并启用 WinForms 自动缩放，极端缩放/超长文件名可能截断（标签带省略号）。
- **7-Zip 26.06**：引擎不是自行编译，而是原样分发；详见 `vendor/7zip/README.md` 的哈希与来源。

## 变更记录

### 1.1.1

- 修复解压进度窗口固定高度导致的裁切：文件名、进度条、速度信息和“取消”按钮现在使用自适应布局，不再重叠。
- 进度窗口改为 Codex 深色样式，并显示当前文件、进度百分比、实时速度（MB/s，1024 进制）、已处理大小 / 总大小与预计剩余时间。
- 实时统计按 7-Zip 的进度百分比和毫秒级计时计算；速度和剩余时间为估算值。
- 为每次进度对话框构造传入待解压总字节数（测试、查看、解压路径），不读取清单的后台快速路径保持静默。

### 1.1.0

- 主界面重新设计为 Codex 风格的深色工作台：固定左侧工作区、顶部命令栏、页面内动作、细分隔线表格和更深色的原生标题栏。
- 使用 TableLayout / FlowLayout 容器重建主界面，取消固定坐标和旧式 SplitContainer；按钮随选择状态显隐、长标题自动省略，避免文字与控件重叠。
- 解压性能优化：headless 模式减少 7-Zip 进度输出；界面进度事件合并刷新；跳过不必要的逐文件碰撞检测；新增“解压到同名文件夹”快速路径。
- 关键解压/测试/压缩子进程提高到 AboveNormal 优先级，减少后台任务竞争时的卡顿。

### 1.0.1

- 新增自包含安装版：管理员权限清单、安装到当前用户目录、桌面/开始菜单快捷方式、卸载入口与卸载程序。
- 新增 RAR/RAR5、7z、ZIP、TAR、GZ、XZ、CAB、ISO、WIM 等 39 种扩展名的 ProgID、打开方式与当前用户层默认关联。
- 右键菜单安装/卸载现在同时处理文件关联；卸载时备份并恢复原默认关联。
- 修复受限会话下安装提示中直接显示异常堆栈的问题，改为可操作的中文提示并指引使用安装版。

### 1.0.0

- 首个版本：7-Zip 26.06 引擎、原创 WinForms 界面、右键菜单、7z/ZIP/TAR 创建、AES-256、分卷与 CLI。

## 许可

- ZipMate 原创代码、界面与图标：MIT，见 `LICENSE`。
- 7-Zip 26.06 引擎：`GNU LGPL + unRAR restriction`，见发布包 `LICENSES/7-Zip-License.txt`。
- `tests/fixtures/rar*-subdirs.rar` 来自 `rarfile 4.5` 测试集（ISC），只用于验收测试，不进入绿色版。
- ZipMate 与 7-Zip 官方、RARLAB / WinRAR 均无隶属关系；“WinRAR” 仅用于描述操作体验风格，不表示使用其代码、图标或商标素材。
