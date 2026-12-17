# 新功能说明

本文档记录相对于上游仓库的新增功能，按提交顺序排列。

---

## 1. 修复 Ctrl+Shift 悬停检查失效问题

**提交：** `fix: restore Ctrl+Shift hover-to-inspect functionality`

### 问题

按住 Ctrl+Shift 悬停到控件上时，DevTools 无法选中和高亮该控件。

### 根因

热键处理依赖 `ViewModel.PointerOverRoot`，该属性只在指针移动事件中更新。当 DevTools 窗口获得焦点、或打开 DevTools 前没有鼠标移动事件时，`PointerOverRoot` 为 null，所有快捷键静默失效。

### 修复

- `src/Shell/MainViewModel.cs` / `src/Views/Shell/MainWindow.axaml.cs`：`PointerOverRoot` 为 null 时，回退到 `FindApplicationTopLevel()`，从应用生命周期窗口列表中解析目标窗口
- 诊断日志通过 `#if DEBUG` 包裹，仅在 Debug 构建输出

---

## 2. XAML 源位置定位（反向定位到代码）

**提交：** `feat(devtools): show XAML source location of the selected element`

### 功能

在 DevTools 右侧 Styles/Properties 面板底部显示当前选中控件的 XAML 源位置。

- 通过 `Avalonia.Markup.Xaml.Diagnostics.XamlSourceInfo`（运行时反射调用）获取控件的来源文件、行号、列号
- 显示**仓库相对路径**（从 `.git` 根目录计算），避免同名文件无法区分，例如：

  ```
  samples/DemoApp/MainWindow.axaml:26,12
  ```

- 路径过长时自动换行，不会截断
- 鼠标悬停提示显示完整路径
- 纯代码创建的控件（模板生成的 `ContentPresenter` 等）没有源信息时自动隐藏

### VS Code 跳转

**双击**源位置文本，将位置通过 TCP 发送到本机 127.0.0.1:17890，VS Code 扩展接收后打开对应文件并定位到行列（见第 3 节）。

---

## 3. VS Code 扩展：Avalonia DevTools Jump

**提交：** `feat(tools): add VS Code extension to jump to XAML source locations`

### 功能

位于 `tools/vscode-avalonia-jump/` 的 VS Code 扩展，作为 TCP 服务端接收 DevTools 发来的源位置消息，在 VS Code 中打开文件并定位光标。

- 监听 `127.0.0.1:17890`（仅本机，端口可在设置 `avaloniaDevToolsJump.port` 中修改）
- 接收换行分隔的 JSON 消息：`{"path":"...","line":26,"col":12}`
- 打开文件后光标定位到指定行列，并滚动到视口中央
- 状态栏右下角显示监听状态，点击可重启服务

### 安装

```bash
code --install-extension tools/vscode-avalonia-jump/avalonia-devtools-jump-0.0.1.vsix
```

安装后重载 VS Code 窗口即生效。多窗口时端口由最先打开的窗口占用。

---

## 4. DemoApp 测试示例程序

**提交：** `feat(samples): add DemoApp with named controls for DevTools testing`

位于 `samples/DemoApp/` 的 Avalonia 演示程序，已接入 F12 DevTools，用于本地验证库功能：

- 带命名的目标控件（`TargetButton`、`TargetTextBox`、`TargetList` 等），便于测试 Ctrl+Shift 悬停选择与源位置显示
- `Directory.Packages.props` 增加了 DemoApp 所需的包版本（Avalonia.Desktop、Avalonia.Fonts.Inter、Avalonia.Themes.Fluent）

构建运行：

```bash
dotnet run --project samples/DemoApp/DemoApp.csproj -p:TargetFrameworks=net10.0
```

---

## 5. VS Code F5 启动配置

**提交：** `chore(vscode): add F5 launch configuration for DemoApp`

`.vscode/launch.json` + `.vscode/tasks.json`，在 VS Code 中直接按 **F5** 即可编译并启动 DemoApp：

- `Launch DemoApp (net10.0)` — 默认
- `Launch DemoApp (net8.0)` — 备用目标框架

---

## 快速验证流程

1. VS Code 安装扩展并确认状态栏显示 `Avalonia Jump :17890`
2. 按 **F5** 启动 DemoApp
3. 应用内按 **F12** 打开 DevTools
4. Ctrl+Shift 悬停或在元素树中点击控件
5. 右侧面板底部查看源位置，**双击**跳转到 VS Code 对应行列
