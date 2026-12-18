# 新功能说明

本文档记录相对于上游仓库（[Sylinko/ClassicDiagnostics.Avalonia](https://github.com/Sylinko/ClassicDiagnostics.Avalonia)，其本身基于 Avalonia 团队开源的 Avalonia 11 `Avalonia.Diagnostics`）的新增功能，按提交顺序排列。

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

**双击**源位置文本、点击树节点的 **`>`** 按钮、或按 **Ctrl+Alt** 热键，将位置通过 TCP 发送到 VS Code 扩展并打开对应文件定位到行列（见第 3 节）。

**多窗口路由**：每个 VSCode 窗口的扩展监听各自的随机本地端口，注册到 `/tmp/avalonia-jump-instances/`。DevTools 通过爬取自身进程的祖先 PID 链（`/proc` PPid），精确路由到"启动我的那个窗口"（F5 场景），同一目录开多个窗口也能正确区分。

### 祖先回退

编译器生成的元素（如 `<ListBoxItem>Row 1</ListBoxItem>` 内部的隐式 `TextBlock`）本身没有源信息，向上沿逻辑树查找最近的有源信息的祖先，显示/跳转到该位置。

---

## 3. VS Code 扩展：Avalonia DevTools Jump

**提交：** `feat(tools): add VS Code extension to jump to XAML source locations` / `feat(tools): multi-window support for the VS Code jump extension`

### 功能

位于 `tools/vscode-avalonia-jump/` 的 VS Code 扩展，作为 TCP 服务端接收 DevTools 发来的源位置消息，在 VS Code 中打开文件并定位光标。

- 每个窗口监听**各自的随机本地端口**（127.0.0.1），互不冲突
- 注册到 `/tmp/avalonia-jump-instances/<扩展宿主PID>.json`（含端口、工作区、最近调试时间）
- 接收换行分隔的 JSON 消息：`{"path":"...","line":26,"col":12}`，处理后回复 `ok` ACK
- 打开文件后光标定位到指定行列，并滚动到视口中央
- 状态栏右下角显示监听状态，点击可重启服务

### 安装

```bash
code --install-extension tools/vscode-avalonia-jump/avalonia-devtools-jump-0.1.0.vsix
```

安装后重载 VS Code 窗口即生效。

### 多窗口路由原理

```
VSCode 窗口 A (F5 启动 DemoApp)      VSCode 窗口 B
exthost PID 100                     exthost PID 200
随机端口 35123                       随机端口 38456
    ↑                                   ↑
    注册: /tmp/avalonia-jump-instances/100.json {pid:100, port:35123}
          /tmp/avalonia-jump-instances/200.json {pid:200, port:38456}

DemoApp (PID 链: DemoApp → ... → exthost 100)
    双击源位置 → 爬 /proc PPid 链 → 100 ∈ 注册表 → 连 35123 → 精确跳到窗口 A
```

回退策略（按优先级）：祖先 PID 精确匹配 → 最近启动调试的窗口 → 唯一窗口 → 工作区路径匹配仓库根。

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

## 6. 树节点 ">" 跳转按钮与 Ctrl+Alt 热键

**提交：** `feat(devtools): ancestor fallback and ">" jump buttons on tree nodes` / `feat(devtools): Ctrl+Alt hotkey to jump the selected node to VS Code`

- 逻辑树/视觉树每个节点行尾增加 **`>`** 按钮（VS2022 可视化树风格），仅在可跳转时显示，点击即跳转
- **Ctrl+Alt** 热键对当前选中的节点直接跳转；通过 `DevToolsOptions.HotKeys.JumpToSource` 可配置，并已纳入 DevTools 的 HotKeys 管理页面

---

## 快速验证流程

1. VS Code 安装扩展并确认状态栏显示 `Avalonia Jump :<端口>`（每窗口随机端口）
2. 按 **F5** 启动 DemoApp
3. 应用内按 **F12** 打开 DevTools
4. Ctrl+Shift 悬停或在元素树中点击控件
5. 右侧面板底部查看源位置；**双击**源位置 / 点击节点 **`>`** / 按 **Ctrl+Alt** 跳转到 VS Code 对应行列

---

## 7. Avalonia 11 兼容包（ClassicDiagnostics.Avalonia11）

**提交：** `feat(legacy): add Avalonia 11 package built from the same sources`

Avalonia 12 是这个项目的主目标，但仍有大量项目停留在 Avalonia 11.3.x（例如 wcats_linux 客户端）。为避免改动别人已经适配好 Avalonia 12 的代码，新增了一个**独立项目、共享同一套源码**的变体：

- 项目位置：`legacy/ClassicDiagnostics.Avalonia11.csproj`
  - 通过 `<Compile Include="..\src\**\*.cs" />` 直接编译 `src/` 下的全部 C# 源码，**零代码复制**
  - 通过 `<AvaloniaXaml Include="..\src\**\*.axaml" Link="%(RecursiveDir)%(Filename)%(Extension)" />` 共享全部 XAML；`Link` 是必须的，否则 avares 路径会带上 `..\src\` 前缀导致资源无法解析
  - 关闭中央包管理（`ManagePackageVersionsCentrally=false`），固定引用 Avalonia 11.3.17（DataGrid 无 11.3.17 发布，保持 11.3.13）
  - 定义 `AVALONIA11` 常量，启用共享源码中的条件编译分支
- API 差异全部用 `#if AVALONIA11` 收敛：
  - `AvaloniaMutatedApiAccessor` — Avalonia 11 用 `IRenderRoot.PointToScreen`
  - `DevToolsDataFormats` — 字符串常量 vs `DataFormat<string>`
  - `CommitTextBox.OnLostFocus` — `RoutedEventArgs` vs `FocusChangedEventArgs`
  - `CommonConverters` — Avalonia 11 的 `FuncValueConverter` 没有 `convertBack` 构造参数
  - `ElementsTreeView` 剪贴板 — `DataObject`/`SetDataObjectAsync` vs `DataTransfer`/`SetDataAsync`
  - `PropertyValueEditorView`/`BindingSetterViewModel` — Avalonia 11 无 `CompiledBinding`
- Avalonia 11 缺失的 UI 元件单独处理：
  - `legacy/Overrides/Views/Shell/MainView.axaml` — 用 `ToggleButton` 实现标签栏，替代 Avalonia 12 的 `CommandBar`
  - `legacy/Overrides/Views/Shell/MainWindow.axaml` — 不再合并 `CommandBar.axaml`，改为直接合并 `Assets/Icons.axaml`（`CommandBar.axaml` 原本会顺带引入图标字典）
  - `TreeViewItemIndentConverter`（本项目自带一份）、`TextBoxCompat.Placeholder`（`Watermark` / `PlaceholderText` 桥接）

> 踩坑：`ControlTheme` / `ControlTemplate` 里的 `Image Source="{StaticResource <图标>}"` 会在**字典加载时**按当时的父级资源栈解析并写成动态 setter；解析不到时 `StaticResourceExtension` 返回 `AvaloniaProperty.UnsetValue`，setter 随后抛 `InvalidCastException`（堆栈停在 `XamlDynamicSetters.XamlDynamicSetter_2(Image, ...)`）。
> Avalonia 12 版能正常工作，是因为 `MainWindow.axaml` 合并的 `CommandBar.axaml` 顺带把 `Icons.axaml` 并入了 **Window.Resources**；Avalonia 11 的覆盖版删掉了 `CommandBar`，图标字典也就一起丢了。`MainView.axaml` 里自己的 `UserControl.Resources` 对模板字典不可见。
> 修复方式是在 `legacy/Overrides/Views/Shell/MainWindow.axaml` 的 `Window.Resources` 里直接合并 `Assets/Icons.axaml`，共享源码中的 `StaticResource` 保持原样。

打包与接入：

```bash
dotnet pack legacy/ClassicDiagnostics.Avalonia11.csproj -c Release -o ./nupkg
# 得到 ClassicDiagnostics.Avalonia11.<version>.nupkg
```

客户端从官方包迁移只需两步：移除 `Avalonia.Diagnostics`，加入 `ClassicDiagnostics.Avalonia11`；`this.AttachDevTools()` 调用保持不变（命名空间同为 `ClassicDiagnostics.Avalonia`）。

> 注意：`AttachDevTools()` 依赖 `Application.InputManager` 与 `ApplicationLifetime`。`AppBuilder.SetupUnsafe()` 在调用 `Application.Initialize()` **之前**就已赋值这两者，因此在 `Initialize()` 里调用是安全的（与 Avalonia 官方诊断包的用法一致）。
