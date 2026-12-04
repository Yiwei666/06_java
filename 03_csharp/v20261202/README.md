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

| `V2RayCommandExecutorWithTerminationTXT.csproj` | **Visual Studio 项目文件**，告诉开发工具需要编译哪些源码、引用哪些组件，以及使用哪个图标和权限清单。 |
| **`build.cmd`** | **本地编译脚本**。双击后，将三个 `.cs` 文件编译为 EXE；如果同目录有 `app.ico`，会同时嵌入图标。 |
| `app.manifest` | **程序权限和显示声明**，包含启动时申请管理员权限、Windows 视觉样式及 DPI 设置。编译时嵌入 EXE。 |
| `App.config` | **运行配置的源文件**。编译时复制为前面的 `.exe.config`，二者分别用于开发阶段和运行阶段。 |
| `README.md` | 使用说明，包括功能介绍、编译方法、图标设置和版本修复说明。 |
| `验证说明.md` | 验证记录，说明检查过的功能、验证环境，以及仍需在 Windows 实机确认的部分。 |
```


# 3. 环境配置

## 1. V2RayCommandExecutorWithTerminationTXT.cs






