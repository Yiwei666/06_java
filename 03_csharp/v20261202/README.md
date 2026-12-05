# 1. 项目功能

基于 C#、WinForms 和 .NET Framework 4.8 开发的 Windows Xray／V2Ray 图形化管理器，实现多配置启动、进程切换与停止、管理员权限启动、TUN 配置识别及运行日志查看。

1. 读取启动命令：从 EXE 同目录的 `v2rayCommands.txt` 读取多条命令，自动生成配置列表和启动按钮。
2. 启动与切换配置：按原命令启动内核；切换配置时，先停止本管理器当前启动的进程，再启动新配置。
3. 停止进程：点击“停止服务”，结束本管理器启动的 Xray／V2Ray 进程。
4. 申请管理员权限：启动管理器时弹出 UAC 权限提示，为需要相应权限的 TUN 配置提供启动条件。
5. 显示 TUN 标签：对能够解析的本地 JSON 配置，检查 `inbounds` 是否包含 `tun` 协议，并显示标识。
6. 显示运行状态：显示当前配置、进程状态、PID、运行时长和管理员权限。
7. 查看运行日志：收集内核输出，支持查看、复制、清空和自动滚动；日志窗口可以单独隐藏。
8. 重新加载命令列表：修改 TXT 后，点击“重新加载”更新列表。
9. 管理退出流程：关闭主窗口时，如果进程正在运行，会询问是否停止并退出。
10. 界面与图标定制：支持列表滚动、自适应布局，以及外部或编译嵌入的 `app.ico` 图标。

# 2. 文件结构

```csharp
V2RayCommandExecutorWithTerminationTXT.cs       # 主界面源码，包括配置列表、状态显示、操作按钮、独立日志窗口，以及关闭窗口时的处理逻辑。
CommandRuntime.cs                               # 后台功能源码，负责读取和解析命令、识别配置中的 TUN、管理进程，以及缓存日志。
ModernControls.cs                               # 界面控件源码，负责圆角面板、按钮、配置卡片、颜色字体、滚动位置保护和图标加载。
V2RayCommandExecutorWithTerminationTXT.exe              # 已编译好的管理器，双击启动。它负责显示界面、读取命令、启动和停止 Xray。 
V2RayCommandExecutorWithTerminationTXT.exe.config       # EXE 的运行配置，声明使用 .NET Framework 4.8。建议和 EXE 一起保留。 |

V2RayCommandExecutorWithTerminationTXT.csproj           # Visual Studio 项目文件，告诉开发工具需要编译哪些源码、引用哪些组件，以及使用哪个图标和权限清单。
build.cmd                                       # 本地编译脚本。双击后，将三个 `.cs` 文件编译为 EXE；如果同目录有 `app.ico`，会同时嵌入图标。
app.manifest                                    # 程序权限和显示声明，包含启动时申请管理员权限、Windows 视觉样式及 DPI 设置。编译时嵌入 EXE。
| `App.config` | **运行配置的源文件**。编译时复制为前面的 `.exe.config`，二者分别用于开发阶段和运行阶段。 |
| `README.md` | 使用说明，包括功能介绍、编译方法、图标设置和版本修复说明。 |
| `验证说明.md` | 验证记录，说明检查过的功能、验证环境，以及仍需在 Windows 实机确认的部分。 |
```


# 3. 环境配置

## 1. `V2RayCommandExecutorWithTerminationTXT.cs`

功能：主界面源码，包括配置列表、状态显示、操作按钮、独立日志窗口，以及关闭窗口时的处理逻辑。

### 1. 编程思路

▶️ **1. 初始思路**

请使用 `C# + WinForms`，为 Windows 上的 `Xray／V2Ray` 管理工具编写主界面源码。

目标环境为 `.NET Framework 4.8`，兼容 `C# 5` 语法。
主源码文件命名为：`V2RayCommandExecutorWithTerminationTXT.cs`

该文件需要与现有的另外两个源码文件配合使用：
- `CommandRuntime.cs`：提供命令读取、配置解析、进程管理、日志缓存和运行状态。
- `ModernControls.cs`：提供主题、自定义按钮、配置卡片、圆角面板、滚动位置保护和图标加载。

请保持这些文件之间的接口一致，不要把全部功能重新合并成单个源码文件。

具体要求如下。

1. 程序入口和基础设置

主窗口类命名为 `V2RayCommandExecutorWithTerminationTXT`，继承 Form。
在 Main() 中使用 STAThread，启用 Windows 视觉样式。

将程序工作目录设置为 EXE 所在目录。
根据屏幕 DPI 初始化 Theme.Scale，并通过 Theme.S() 计算界面尺寸。

主窗口标题为“Xray Manager”，初次打开时居中显示。
启动异常时，通过消息框显示简明的失败原因。

2. 主界面布局

界面采用浅色背景、蓝色强调色、圆角状态面板和配置卡片。

从上到下包含：
- 标题“代理配置”和说明“选择配置，启动服务”。
- 当前权限标识：“管理员”或“普通权限”。
- 状态面板：进程状态、当前配置名称、运行时长、PID。
- 配置列表标题、配置数量和“重新加载”按钮。
- 可滚动的配置卡片列表。
- 固定在底部的“停止服务”“运行日志”按钮和状态提示。

底部操作区不能随配置列表滚动。
保留 Windows 标准标题栏和右上角关闭按钮。

3. 读取和显示命令

从 EXE 所在目录读取 `v2rayCommands.txt`。
通过 `CommandEntry.Load()` 加载命令，为每条有效命令创建 CommandCard。

点击卡片上的启动按钮，调用 `XrayController.Start()`。
由后台模块负责命令解析、进程启动和配置切换。

通过卡片显示配置名称、TUN 标识和运行状态，相关数据使用现有模块提供的结果。
鼠标悬停时可以查看完整命令。

读取异常或存在无效命令时，在日志中记录原因，并在界面显示提示。
命令文件不存在或没有有效配置时，显示相应的空列表提示。

点击“重新加载”时重新读取文件、重建卡片并回到列表顶部。
重新加载本身不主动停止正在运行的进程。
进程正在启动或停止时，不允许重新加载。

4. 窗口尺寸与布局

初始窗口高度根据配置数量计算，并限制在当前屏幕可用区域内，
高度大致不超过可用区域的 80%。

配置较多或用户缩小窗口时，列表自动出现滚动条。
窗口尺寸改变后重新布局，保证底部按钮可用。
设置合理的最小窗口尺寸。

5. 状态更新与运行计时

订阅控制器的 Changed 事件，将状态更新安全地调度到 UI 线程。
窗口尚未创建句柄或已经释放时，避免继续操作界面。

显示控制器提供的运行状态：
- 运行中使用绿色。
- 启动失败、异常退出使用红色。
- 其他状态使用中性色。

每秒更新一次 PID 和运行时长。
运行时长格式为 `HH:mm:ss`，支持累计超过 24 小时。
没有运行进程时显示占位符。

停止按钮仅在存在运行进程且控制器不忙时可用。
根据后台状态更新各配置卡片的按钮状态。

界面中的“运行中”仅表示进程仍然存在，不表示已完成网络连通性检测。

6. 保持配置列表滚动位置

点击任意位置的启动按钮后，启动、停止和状态刷新不能让列表跳到底部。

通过 `StableScrollPanel.PreserveScrollPosition()` 包裹按钮状态更新。
如果即将禁用的启动按钮持有焦点，先将焦点移到列表外的日志按钮，
避免 WinForms 连续转移焦点导致列表自动滚动。

正常鼠标滚动和窗口交互仍应可用。

7. 图标与权限显示

通过 `ApplicationIcon.Load()` 加载图标，优先使用 EXE 同目录的 `app.ico`，
加载失败时按现有辅助模块的逻辑回退，并将提示写入日志。

主窗口和日志窗口使用相同图标。
退出时正确释放加载的图标资源。

检测当前进程是否拥有管理员权限，并显示对应标识和说明。
主源码负责检测和显示权限；启动时申请管理员权限由 app.manifest 配置。

8. 独立日志窗口

在同一源码文件中实现 LogWindow 类，继承 Form。
按需创建，通过主窗口的日志按钮显示或隐藏，不在启动时自动弹出。

日志窗口作为主窗口的所属窗口，不单独显示任务栏按钮。
优先显示在主窗口旁边，并尽量保持在屏幕可用区域内。

日志区域使用深色背景和等宽字体，设置为只读，支持横向和纵向滚动。

提供：
- 自动滚动复选框，默认勾选。
- 复制按钮：有选中文本时复制选中部分，否则复制全部显示内容。
- 清空按钮：清空共享日志缓存并刷新显示。
- 隐藏按钮：隐藏窗口，不停止内核进程。
- 当前配置名称和日志保留说明。

剪贴板暂时不可用时显示提示，不能导致程序崩溃。

9. 日志刷新和性能

日志窗口每 250 毫秒检查一次增量日志，仅在可见时刷新。
重新显示窗口时立即补充日志。

使用日志序号及缓存版本识别新增内容、清空或需要重建的情况。
后台日志保留策略由 LogStore 实现，窗口提示最多保留最近 3000 行。

另对显示文本设置字符上限：
超过约 100 万字符时，在完整行边界裁剪较早内容，
保留约 75 万字符的近期日志。

启用自动滚动时滚动到末尾。
关闭自动滚动时，尽量保留用户当前的文本选择和垂直阅读位置。
必要时通过 Windows 消息读取和恢复 RichTextBox 的滚动位置。

10. 主窗口关闭行为

未运行进程时：
点击主窗口 ×，直接关闭主窗口和日志窗口并退出。

进程正在启动或停止时：
取消此次关闭，提示用户稍后退出。

进程正在运行时：
询问“退出管理器将停止当前启动的 Xray 进程。确定停止并退出吗？”

选择“否”：
保留窗口和进程。

选择“是”：
发出停止请求，等待停止完成后自动关闭窗口。
如果停止失败，保留界面并提示查看日志。

必须处理确认对话框打开期间进程恰好自行退出的情况：
即使 Stop() 返回 false、没有新的状态通知，也应重新检查状态并继续退出，
避免窗口一直关不掉。

11. 日志窗口关闭行为

用户单独点击日志窗口 × 时，只隐藏窗口，不销毁窗口，不停止进程。

主窗口关闭或应用退出时，允许日志窗口真正关闭。
只对日志窗口自身的 UserClosing 执行隐藏和取消关闭。

不能取消 FormOwnerClosing 等由主窗口退出触发的关闭通知，
避免取消状态传播给主窗口，造成“进程停止但 GUI 无法退出”。

可设置 AllowClose 标志，供主窗口退出时使用。

12. 资源释放与交付

正确释放主窗口和日志窗口使用的定时器、ToolTip、图标等资源。
将退出确认封装为可重写的方法，便于验证关闭流程。

输出完整的 `V2RayCommandExecutorWithTerminationTXT.cs`，
不要省略方法或用伪代码代替实现。

重点核查以下行为：
- 从列表顶部、中部、底部启动配置后，滚动位置保持稳定。
- 单独关闭日志窗口后，进程继续运行且日志可以重新打开。
- 主窗口退出时，日志窗口不会阻止退出。
- 确认退出期间进程自行结束，程序仍可正常关闭。


## 2. `CommandRuntime.cs`

功能：后台功能源码，负责读取和解析命令、识别配置中的 TUN、管理进程，以及缓存日志。

### 1. 编程思路

▶️ **1. 初始思路**

请为一个 Windows Xray／V2Ray 图形化管理器编写后台功能模块，文件命名为 `CommandRuntime.cs`。

使用 C#，目标为 .NET Framework 4.8，兼容 C# 5 语法。不要使用字符串插值、元组、可空引用类型等较新语法。
JSON 解析使用 `System.Web.Script.Serialization.JavaScriptSerializer`，引用 `System.Web.Extensions`。

这个文件与以下两个文件共同编译：
- `V2RayCommandExecutorWithTerminationTXT.cs`：主窗口和日志窗口。
- `ModernControls.cs`：自定义控件和界面辅助功能。

本文件只负责命令解析、日志缓存、进程管理和状态通知，不创建窗口。所有类使用 internal sealed，不声明显式 namespace。

请实现以下内容。

一、`CommandEntry`：启动命令的解析与加载

提供以下公共字段：

```cs
int Number;
string Command;
string Executable;
string Arguments;
string ConfigPath;
string Name;
string ConfigFile;
bool IsTun;
```

提供接口：

```cs
public static CommandEntry Parse(
    string command, int number, string directory)

public static List<CommandEntry> Load(
    string file, string directory, Action<string> warning)
```

Parse 的要求：

1. 去除命令首尾空白，拒绝空命令。
2. 将命令拆成可执行程序路径和参数字符串。
3. 支持使用双引号包围包含空格的程序路径。
4. 对引号未闭合、程序路径为空、程序路径和参数之间缺少空格等情况，
   抛出带有中文说明的格式异常。
5. 保留后续参数字符串中的引号和 Windows 反斜杠，
   不重新拼接或改变参数含义。
6. 识别 -c、-config、--config 后面的配置路径，
   支持空格分隔或等号连接，支持带引号的配置路径。
7. 从配置路径提取文件名和不带扩展名的显示名称。
   未找到配置路径时，使用“配置 01”这样的默认名称，
   ConfigFile 显示“未指定配置文件”。

TUN 识别要求：

1. 相对配置路径以传入的 directory 为基准。
2. 仅尝试读取存在且不超过 8 MiB 的本地配置文件。
3. 使用 JavaScriptSerializer 解析 JSON，
   检查 inbounds 数组中是否存在 protocol 等于 tun 的对象，
   比较时忽略大小写。
4. 发现 tun 时设置 IsTun=true。
5. 不通过文件名是否含有 tun 判断。
6. 文件读取或 JSON 解析失败，只影响标签识别，
   不得因此拒绝载入原启动命令。

Load 的要求：

1. 优先按支持 BOM 检测的严格 UTF-8 方式读取文件。
2. 解码失败时，回退到 Encoding.Default。
3. 支持 CRLF、LF 和 CR 换行，跳过空行。
4. 每条成功解析的命令按载入顺序编号。
5. 单行解析失败时，通过 warning 回调报告实际行号和原因，
   并继续处理后续命令。
6. 整个文件读取失败时，允许异常交由调用方处理。

二、LogLine 和 LogStore：线程安全的内存日志

LogLine 提供：

```cs
public long Sequence;
public string Text;
```

LogStore 提供：

```cs
public void Add(string source, string text)
public void Clear()
public LogLine[] Read(
    long after, int knownVersion, out int version, out bool reset)
```

要求：

1. 使用 `Queue<LogLine>` 保存日志，使用锁保护读写。
2. 忽略 null 日志，清除 ANSI 颜色等 CSI 转义序列和空字符。
3. 单条输入超过 4096 字符时截断，并添加截断说明。
4. 日志格式为：
   `[HH:mm:ss] [来源]` 日志内容
5. 为每条日志分配持续递增的序号。
6. 最多保留 3000 条，且格式化文本累计字符数不超过 800000；
   超限时从队首淘汰旧日志。
7. Clear() 清空缓存并递增清空版本，不重置日志序号。
8. Read() 通常只返回序号大于 after 的日志。
9. 调用方版本过期，或其读取位置已经落后于被淘汰的数据时，
   设置 reset=true，并返回当前完整缓存。
10. 返回数组快照，避免将内部队列直接暴露给界面。
11. 日志只保存在内存，不自动写入磁盘或上传。

三、`RunSnapshot`：运行状态快照

提供以下公共字段：

```cs
string State;
string Detail;
CommandEntry Entry;
int ProcessId;
DateTime StartedAt;
bool Busy;
```

用于向主界面提供当前状态、说明、配置、PID、启动时间和忙碌标志。

四、`XrayController`：进程控制器

提供以下接口：

```cs
public XrayController(string directory, LogStore logs)
public RunSnapshot Snapshot { get; }
public event Action<RunSnapshot> Changed;
public bool Start(CommandEntry next)
public bool Stop()
```

使用锁保护共享状态。
Snapshot 返回一个新的状态对象。
状态变化后，通过 Changed 事件发布快照；
不要在持有内部锁时调用外部事件处理程序。

Start 的要求：

1. 忙碌时拒绝重复请求，返回 false。
2. 接受请求后设为“启动中”，发布状态，
   使用 Task.Run 在后台完成实际操作。
3. 先停止本控制器当前管理的进程，再启动新命令。
4. 使用 ProcessStartInfo 直接启动 Executable 和 Arguments，
   不通过 cmd.exe 执行命令。
5. 设置：
   WorkingDirectory = 构造函数传入目录；
   UseShellExecute = false；
   CreateNoWindow = true；
   RedirectStandardOutput = true；
   RedirectStandardError = true；
   两个输出通道均按 UTF-8 解码。
6. 异步接收标准输出和错误输出，分别以“Xray”和“stderr”为来源写入日志。
7. 启动成功后保存进程、配置和启动时间，
   更新为“运行中”，清除 Busy 并通知界面。
8. 记录 PID，并说明进程启动不代表网络连通性测试通过。
9. 后台监视该进程退出。
10. 启动失败时记录原因并清理已启动但未成功完成初始化的进程。
11. 如果切换失败而原进程仍在运行，保留其引用和可停止状态，
    不要错误地显示为没有运行进程。

Stop 的要求：

1. 忙碌或没有管理中的进程时，返回 false。
2. 接受请求后设为“停止中”，发布状态并在后台执行停止。
3. 只终止本控制器记录的进程，不按名称扫描和结束其他进程。
4. 对尚未退出的进程调用 Kill()，最多等待 5000 毫秒。
5. 超时应报告异常，不得假定已经停止。
6. 成功后更新为“已停止”。
7. 失败后根据实际进程状态保留相关引用并报告原因。
8. 最终清除 Busy 并通知界面。

Start() 和 Stop() 的返回值表示是否接受操作请求，
不表示后台操作已经成功完成。

五、进程退出监视与并发处理

实现私有辅助方法，例如：

```cs
Publish()
HasExited(Process target)
StopExisting()
Watch(Process watched)
```

要求：

1. 等待进程退出，并等待异步输出读取完成后再处理资源释放。
2. 记录退出 PID 和退出码。
3. 自行退出时，退出码 0 对应“已退出”，
   非 0 对应“异常退出”，并提示查看日志。
4. 使用进程对象引用比较，避免旧进程的退出通知
   覆盖新进程的运行状态。
5. 协调启动、停止与退出监视任务之间的状态更新。
6. 避免在其他操作仍会访问进程句柄时提前 Dispose。
7. 在适当时机释放不再使用的 Process。
8. 后台异常写入日志，不直接操作界面控件。

请输出完整可编译的 CommandRuntime.cs，
不要省略实现，不要使用伪代码，
并保持以上类名、字段、方法和事件接口，
以便现有主窗口源码可以直接调用。


