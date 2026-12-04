# 1. 项目功能




# 2. 文件结构

| 文件名 | 用途 |
|---|---|
| **`V2RayCommandExecutorWithTerminationTXT.exe`** | 已编译好的管理器，双击启动。它负责显示界面、读取命令、启动和停止 Xray。 |
| **`V2RayCommandExecutorWithTerminationTXT.exe.config`** | EXE 的运行配置，声明使用 .NET Framework 4.8。建议和 EXE 一起保留。 |
| `V2RayCommandExecutorWithTerminationTXT.cs` | **主界面源码**，包括配置列表、状态显示、操作按钮、独立日志窗口，以及关闭窗口时的处理逻辑。 |
| `CommandRuntime.cs` | **后台功能源码**，负责读取和解析命令、识别配置中的 TUN、管理进程，以及缓存日志。 |
| `ModernControls.cs` | **界面控件源码**，负责圆角面板、按钮、配置卡片、颜色字体、滚动位置保护和图标加载。 |
| `V2RayCommandExecutorWithTerminationTXT.csproj` | **Visual Studio 项目文件**，告诉开发工具需要编译哪些源码、引用哪些组件，以及使用哪个图标和权限清单。 |
| **`build.cmd`** | **本地编译脚本**。双击后，将三个 `.cs` 文件编译为 EXE；如果同目录有 `app.ico`，会同时嵌入图标。 |
| `app.manifest` | **程序权限和显示声明**，包含启动时申请管理员权限、Windows 视觉样式及 DPI 设置。编译时嵌入 EXE。 |
| `App.config` | **运行配置的源文件**。编译时复制为前面的 `.exe.config`，二者分别用于开发阶段和运行阶段。 |
| `README.md` | 使用说明，包括功能介绍、编译方法、图标设置和版本修复说明。 |
| `验证说明.md` | 验证记录，说明检查过的功能、验证环境，以及仍需在 Windows 实机确认的部分。 |






