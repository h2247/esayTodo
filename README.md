<div align="center">

# esayTodo

**一个 90 KB 上下的 Windows 桌面待办小工具**

纯 Win32 API + GDI+ 手绘界面，不用 WPF / WinForms / 任何第三方库，零安装、零依赖，常驻内存 15–25 MB。

</div>

![预览](docs/preview.png)

设置面板（自绘，即时生效）：

![设置](docs/settings.png)

---

## 为什么又造一个待办

市面上大部分待办应用都要装 Electron / 浏览器内核，动辄占几百 MB。esayTodo 想验证一件事：

> 一个够用的桌面待办，其实只需要几十 KB 的代码和一个系统自带的编译器。

- **单文件可执行**（约 91 KB），双击即用，不写注册表、不装服务、不联网
- **常驻内存 15–25 MB**（同类 Electron 应用通常 200 MB+）
- 界面全部 `GDI+` 自绘 + 双缓冲，没有 UI 框架开销
- 数据是一个可读可改的 JSON：`%APPDATA%\EsayTodo\data.json`

## 特性

**待办**
- 新建 / 编辑 / 删除、勾选完成，完成项自动划线置灰
- 多清单（列表）切换，清单可新建 / 重命名 / 删除
- 长文本自动折成两行显示，不会被省略号截断

**提醒**
- 常用时间一键设：5 / 10 / 15 / 30 分钟后、1 小时后、明天同一时间
- **自定义时间**：自绘月历 + 左右两列「时 / 分」滚轮（00–23 / 00–59），鼠标滚或点击，不用打字
- **每周重复**：选「每周同一时间」即可，响铃后自动排到下周
- **闹钟式响铃**：到点弹出置顶窗口 + 每 2.5 秒响一声，直到手动处理；多条到期自动排队

**窗口**
- 无边框极简界面，四边四角均可拖动缩放（自行实现，因此没有 Win11 的 DWM 灰边）
- 窗口置顶开关、最小尺寸 320×400、高 DPI 适配
- 关闭默认收进系统托盘、单实例、开机自启（HKCU Run，可随手关掉）

**设置面板**
- 顶部两页：`视觉` / `行为`，全部自绘（分段条、步进器、开关），改完**即时生效**并自动保存
- 视觉页：胶囊大小 **75%–160%**、闲置透明度 **0%–75%**、边缘平滑 **标准 / 平滑 / 极致**（2×、3× 超采样渲染）、自动缩回、全屏时隐藏
- 行为页：窗口置顶、开机自启、关闭窗口时收到托盘
- 一键「恢复默认」

**胶囊模式（核心玩法）**
- 收起后变成一枚贴边小胶囊：贴左右是横向 56×34，贴上下是竖向 34×56
- **闲置自动缩回一半**，鼠标靠近时 170ms 缓动滑出；单击弹下拉列表直接勾选，双击展开完整窗口
- 四边都能吸附（左 / 右 / 上 / 下），底边不会压到任务栏
- **始终置顶**，但检测到全屏程序（游戏 / 全屏视频 / 演示）会自动隐藏
- 胶囊和窗口位置互相独立：收起在哪、展开回哪，谁也不带动谁
- 用**分层窗口 + 逐像素 alpha**（预乘 ARGB）渲染，圆角是真正的抗锯齿，没有硬裁剪的毛边和白边

## 快速开始

### 运行（下载即用）

下载 `esayTodo.exe`，双击运行。**不需要安装、不需要 .NET SDK、不需要联网**，不会弹黑框。

**系统要求**：Windows 10 / 11（系统自带 .NET Framework 4.x）。
单文件 91 KB，只依赖系统自带的 5 个框架程序集，不需要任何第三方 DLL。

> ⚠️ **首次运行如果出现「Windows 已保护你的电脑」**
> 点 **「更多信息」→「仍要运行」** 即可。
>
> 这是因为 exe 没有购买代码签名证书（个人项目通常都不会买），不是病毒。
> 不放心的话，源码全部在这个仓库里 —— 自己双击一遍 `build.bat` 编译出来跑，完全可以验证。

第一次启动会在 `%APPDATA%\EsayTodo\` 建立数据目录，从几条示例待办开始。

### 校验下载的文件（可选）

每个 Release 都附有这个版本 exe 的 SHA-256 值。下载后可以核对，确认文件完整、没被人替换过：

```bat
certutil -hashfile esayTodo.exe SHA256
```

把输出的一长串十六进制和 Release 说明里的值对比，完全一致即可。PowerShell 也可以用：

```powershell
Get-FileHash .\esayTodo.exe -Algorithm SHA256
```

### 从源码编译

只依赖 Windows 自带的 **.NET Framework 4.x**（Win10 / Win11 默认就有），不需要 .NET SDK、不需要 Visual Studio、不需要联网。

只依赖 Windows 自带的 **.NET Framework 4.x**（Win10 / Win11 默认就有），不需要 .NET SDK、不需要 Visual Studio、不需要联网。

```bat
:: 在项目根目录
build.bat
```

看到 `[OK] 编译完成`，同目录会生成 `esayTodo.exe`。

> 底层是调用 `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`，
> 代码限制在 **C# 5 语法**（系统自带编译器不支持更高版本），所以看不到字符串插值、`?.` 之类的写法。

手动编译等价命令：

```bat
csc /nologo /target:winexe /optimize+ /langversion:5 ^
    /win32manifest:app.manifest ^
    /out:esayTodo.exe ^
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll ^
    src\*.cs
```

## 使用

| 操作 | 说明 |
|---|---|
| 左上 `＋` | 光标跳到输入框 |
| 底部输入框回车 | 添加一条待办 |
| 点方框 | 勾选 / 取消完成 |
| 双击文字 | 编辑 |
| 点行尾 `⋯` 或右键 | 编辑 / 提醒 / 置顶 / 移到清单 / 删除 |
| 点右上 `⋯` 菜单 | 新建 / 收起成胶囊 / **设置…** / 退出 |
| 点顶部清单胶囊 | 切换、新建、重命名、删除清单 |
| `☆` | 窗口置顶开关 |
| 竖胶囊按钮 | 收起成贴边胶囊；单击弹下拉列表，双击展开 |
| `✕` | 收进系统托盘（不是退出） |
| 拖标题栏 / 拖边缘 | 移动 / 缩放 |

快捷键：`Ctrl+N` 新建 · `Ctrl+M` 收起/展开 · `Ctrl+H` 收进托盘

托盘右键：显示 / 置顶 / 开机自启 / 收起成胶囊 / 设置 / 退出

## 项目结构

```
esayTodo/
├─ build.bat            双击编译
├─ app.manifest         comctl32 v6 + DPI aware（编译时嵌入）
├─ docs/preview.png     界面预览
└─ src/
   ├─ Native.cs         Win32 常量 / 结构体 / P-Invoke
   ├─ Theme.cs          配色、字体、圆角、对勾等绘制工具
   ├─ Store.cs          JSON 数据模型与读写
   ├─ WinBase.cs        窗口基类：注册窗口类、双缓冲绘制、去边框
   ├─ MainWindow.cs     主窗口：绘制、点击、菜单、托盘、提醒、胶囊吸附
   ├─ DropListWindow.cs 胶囊点开的下拉列表
   ├─ AlarmWindow.cs    闹钟式提醒窗（置顶 + 循环响铃）
   ├─ PromptWindow.cs   小型输入框（编辑待办 / 新建清单 / 重命名）
   ├─ RemindWindow.cs   自定义提醒时间（自绘月历 + 时分滚轮）
   ├─ SettingsWindow.cs 设置面板（视觉 / 行为，自绘分段条、步进器、开关）
   └─ Program.cs        入口：DPI、单实例、日志、迁移、消息循环
```

## 常见问题

**编译报 `CS0016: 另一个程序正在使用此文件`**
`esayTodo.exe` 还在运行。托盘菜单「退出」或任务管理器结束进程后重新编译。

**双击没反应**
看日志 `%APPDATA%\EsayTodo\esayTodo.log`，里面记录了 DPI、数据读取条数、异常堆栈。

**想重置数据**
删掉 `%APPDATA%\EsayTodo\data.json`，下次启动会重新生成示例数据。

**从旧版本（PaperTo）升级**
首次启动会自动把 `%APPDATA%\PaperTo\data.json` 复制到 `%APPDATA%\EsayTodo\`，原数据不动。

## 卸载

删除程序文件夹和 `%APPDATA%\EsayTodo`；若开过开机自启，托盘菜单里关掉，或删除注册表项
`HKCU\Software\Microsoft\Windows\CurrentVersion\Run\EsayTodo`。

## License

[MIT](LICENSE)
