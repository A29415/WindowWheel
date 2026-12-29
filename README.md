# WindowWheel · 窗口轮盘

在 Windows 10 / 11 上，用 **Ctrl + 鼠标右键** 在指针附近打开窗口轮盘。移动鼠标预览任务栏中的窗口，单击左键切换，按 **Esc** 取消。

![双击 WindowWheel.exe 启动，按住 Ctrl 单击鼠标右键打开轮盘，移至目标扇区后单击左键](docs/images/quick-start.png)

## 安装与启动

从 [GitHub Releases 的 v1.2.2 页面](https://github.com/A29415/WindowWheel/releases/tag/v1.2.2) 展开 **Assets**，按需要选择一个文件。安装版和免安装版使用同一个程序，都依赖 Windows 自带的 .NET Framework 4.x，运行时无需联网。

| 文件 | 适合的场景 |
| --- | --- |
| [WindowWheel-Setup.exe](https://github.com/A29415/WindowWheel/releases/download/v1.2.2/WindowWheel-Setup.exe) | 安装到当前用户账户，需要开始菜单、桌面快捷方式或登录自启 |
| [WindowWheel.exe](https://github.com/A29415/WindowWheel/releases/download/v1.2.2/WindowWheel.exe) | 直接运行，适合随身携带 |
| [WindowWheel-v1.2.2.zip](https://github.com/A29415/WindowWheel/releases/download/v1.2.2/WindowWheel-v1.2.2.zip) | 免安装版附离线图文说明，解压后可打开 `README.html` |

### 安装版

1. 如果已经在用免安装版，先右键单击系统托盘的蓝色圆环，选择 **退出窗口轮盘**。
2. 双击 `WindowWheel-Setup.exe`。向导默认勾选 **创建桌面快捷方式**。如需开机后自动运行，勾选 **登录 Windows 时自动启动**，该选项默认关闭。
3. 单击 **安装**。程序安装到 `%LOCALAPPDATA%\Programs\WindowWheel`，并添加开始菜单快捷方式。
4. 保持勾选 **启动 WindowWheel**，单击 **完成**。按 **Ctrl + 鼠标右键** 试用轮盘。

### 免安装版

1. 如果拿到的是 ZIP，先将它解压到本地文件夹。已有单独的 `WindowWheel.exe` 可以直接使用。
2. 双击 `WindowWheel.exe`。程序启动后常驻任务栏右侧的系统托盘，默认不随系统启动。
3. 在托盘找到上图中的蓝色圆环图标。如果看不到，点开 **显示隐藏的图标**。双击图标或右键选择 **打开轮盘** 都能试用。

再次双击 EXE 会直接打开轮盘，后台仍然只有一个实例。

### 从 Git 源码构建

仓库只保存源码、脚本、测试和文档。要生成 EXE，先退出这个目录中正在运行的旧版，再双击仓库根目录的 `build.cmd`。看到根目录出现 `WindowWheel.exe` 后双击启动。

也可以在仓库根目录打开 PowerShell，运行以下命令。

```powershell
.\build.cmd
if ($LASTEXITCODE -eq 0) { .\WindowWheel.exe }
```

构建脚本使用 `%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe`。如果脚本退出并返回代码 `2`，请检查该路径下的 .NET Framework 编译器是否存在。

## 切换窗口

1. **打开轮盘。** 按住 `Ctrl`，单击鼠标右键。可以继续按住 `Ctrl` 选窗，也可以先松开。轮盘靠近屏幕边缘时会自动向内移动。
2. **确认目标。** 指针所在的扇区会变蓝，圆心显示标题和实时预览。标题末尾有省略号时，在扇区停留约 0.4 秒即可查看完整标题，长路径会自动换行。
3. **单击左键。** 系统切换到选中的窗口。如果窗口已最小化，系统会先将它恢复。

| 单层轮盘 · 1～8 个窗口 | 双层轮盘 · 9～24 个窗口 |
| :---: | :---: |
| <img src="docs/images/single.png" width="356" alt="5 个窗口的单层轮盘，右侧画图扇区高亮"> | <img src="docs/images/double.png" width="356" alt="12 个窗口的双层轮盘，外圈顶部的下载文件夹高亮"> |
| 单击蓝色扇区切换到「画图」 | 单击外圈蓝色扇区恢复「下载」窗口 |

图中使用示例窗口，圆心展示无实时预览时的应用图标。同一软件的多个独立窗口会分别列出，例如「项目资料」「下载」和「图片」。同一浏览器窗口中的标签页、仅固定在任务栏但未运行的应用不会单独列出。

### 超过 24 个窗口时如何翻页

每页最多 24 个窗口。单击圆心下方的 **‹** 或 **›** 翻页，页码显示在两个箭头之间。下图有 25 个窗口，当前在第 1 页，单击蓝色右箭头即可看到第 25 个窗口。**滚动滚轮会收起轮盘。**

<img src="docs/images/pages.png" width="214" alt="圆心局部显示共 25 个窗口，第 1 页，共 2 页，右箭头高亮">

### 取消选择与防误触

| 操作 | 结果 |
| --- | --- |
| 按 `Esc` 或左键单击圆心空白处 | 收起轮盘，保留当前窗口 |
| 在轮盘内再次单击或双击右键 | 轮盘保持打开，位置不变 |
| 松开唤出轮盘的 `Ctrl` | 轮盘保持打开 |
| 松开后重新按 `Ctrl`，或按其他键 | 收起轮盘。轮盘有焦点时，用于关闭的按键不会输入到原窗口 |
| 单击轮盘外部 | 收起轮盘，普通点击会传给下方窗口 |
| 滚动滚轮、按中键或侧键 | 收起轮盘 |

## 退出、更新与卸载

- **退出程序**　右键单击系统托盘的蓝色圆环，选择 **退出窗口轮盘**。按 `Esc` 只会收起轮盘。
- **更新安装版或修改自启**　先退出程序，再运行安装向导。重装会保留上次选项，可重新勾选或取消登录自启。
- **卸载安装版**　先退出程序，在 Windows 的 **设置 → 应用** 中找到 **WindowWheel 窗口轮盘**，单击 **卸载**。
- **更新或移除免安装版**　退出后替换或删除 `WindowWheel.exe` 即可。

## 预览与隐私

程序在本机运行，使用 Windows 桌面窗口管理器（DWM）生成实时缩略图，不将窗口预览保存到磁盘。无法注册预览时会显示应用图标。受保护的内容可能显示为空白，部分特殊窗口的列出和切换也会受到 Windows 限制。

## 开发与验证

在仓库根目录运行 `.\build.cmd --stage` 可只生成 `build\WindowWheel.exe`，保留根目录中正在运行的版本。

构建安装包需要 NSIS 3（已用 3.13 验证）。将 `makensis.exe` 所在目录加入 PATH，或将环境变量 `MAKENSIS` 设为该文件的完整路径。运行 `.\build-setup.cmd` 编译源码并生成 `dist\WindowWheel-Setup.exe`。如需封装根目录中已验证的 EXE，运行 `.\build-setup.cmd --portable`。

在没有安装过 WindowWheel 的测试账户运行 `.\tests\setup.ps1` 可验证安装、自启、快捷方式及卸载。使用 `--portable` 打包时，测试命令为 `.\tests\setup.ps1 -Portable`。测试会临时安装程序、切换自启选项并卸载，遇到同名文件或已有安装记录会停止。

退出根目录的程序后，运行 `.\tests\run.cmd` 重新构建并检查布局、分页、点击区域、多屏缩放和按键顺序。示例图会写入 `build/`。以下桌面测试需要手动执行。

<details>
<summary>展开查看桌面测试与源码说明</summary>

先运行一次 `.\tests\run.cmd` 生成测试程序。桌面测试会创建临时窗口，部分测试会切换前台窗口或模拟输入。请在空闲时逐项执行，运行期间保持键盘和鼠标静止。

| PowerShell 命令 | 检查内容 |
| --- | --- |
| `.\build\Checks.exe --desktop` | 窗口枚举、鼠标钩子、实时预览、前台切换、最小化恢复、取消、翻页和跨进程选择 |
| `.\build\Checks.exe --interaction` | 浅色图标背景、箭头光标、完整标题提示、焦点与圆形边界，生成 `build/contrast.png` 和 `build/title-tip.png` |
| `.\build\Checks.exe --dismiss` | 轮盘内重复右击保持原位，轮盘外右击、键盘输入、中键、侧键和滚轮关闭轮盘 |
| `.\build\Checks.exe --hold` | 长按 Ctrl、按键重复、连续右击及松开后重新按下 Ctrl |
| `.\build\Checks.exe --desktop --chord` | 通过系统输入队列验证普通右击、Ctrl 加连续右击、松开后再右击扇区与点击轮盘外部 |

- `src/Program.cs` 管理单实例和托盘菜单。`src/MouseTrigger.cs` 在独立线程处理全局鼠标钩子，配对拦截快捷键的右键按下和抬起事件。
- `src/Windows.cs` 枚举顶层窗口，过滤外壳、工具窗口和 DWM 隐藏窗口，按窗口句柄区分应用实例。
- `src/WheelLayout.cs` 为绘制和点击判定提供统一的扇区坐标，根据显示器工作区和 DPI 调整尺寸。末页按剩余窗口数排布，翻页按钮位置固定。
- `src/WheelForm.cs` 处理选择、取消和预览。它通过自身的键盘消息处理本次 Ctrl 的重复按下和释放，无需全局键盘钩子。`src/TitleTip.cs` 显示不抢焦点的完整标题提示。
- `src/WheelPainter.cs` 绘制轮盘，`src/WheelFrame.cs` 绘制可穿透的透明边缘与阴影。`src/WheelLogo.cs` 供圆心标志与托盘图标共用。默认测试会生成 `build/center-96.png`、`build/center-120.png`、`build/center-144.png` 和 `build/center-192.png` 供检查不同缩放比例。

</details>
