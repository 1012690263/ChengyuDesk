<div align="center">

# 澄屿桌面 · ChengyuDesk 4.0

**Windows 10 / 11 原生底层嵌入 · 3D 棱镜曲面桌面 · Wallpaper Engine 真透明叠加 · 无限矢量画布**

[![Platform](https://img.shields.io/badge/Platform-Windows%2010%2F11%20x64-0078D4?style=flat-square&logo=windows)](https://github.com/1012690263/ChengyuDesk/releases/latest)
[![Runtime](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4?style=flat-square)](https://dotnet.microsoft.com/)
[![WebView2](https://img.shields.io/badge/UI-Edge%20WebView2-00A4EF?style=flat-square)](https://developer.microsoft.com/microsoft-edge/webview2/)
[![Build](https://img.shields.io/badge/Build-Zero--NuGet%20Offline-10B981?style=flat-square)](#从源码构建)
[![License](https://img.shields.io/badge/License-PolyForm%20Noncommercial%201.0-E11D48?style=flat-square)](LICENSE)

<br />

<img src="docs/demo.gif" alt="澄屿桌面 4.0 3D 棱镜动效与多页面实机演示" width="90%" />

<p><em>实机演示：3D 曲面磁吸倾斜与弹性回弹 → 4×3 动态玻璃格子 → 暗夜黑曜石主题 → 双击 3D 两翼收纳复原</em></p>

</div>

---

## 核心亮点

- **🌈 环抱曲面 3D 棱镜引擎（零重绘高刷管线）**
  左右两翼贴合虚拟曲面显示器弧度；鼠标掠过组件时触发 60fps 弹簧阻尼 3D 磁吸倾斜、棱镜边缘微光与弹性回弹。全程纯 GPU `transform3d` 合成（实测约 `0.019 ms/帧`），指针离开后自动进入 `0%` 静置休眠，流畅不掉帧。
- **🎬 Wallpaper Engine / Lively 动态壁纸原生透明叠加与交互透传**
  通过 Windows 原生 `SetParent` 嵌入 `Progman` 桌面底层（不产生顶层全屏窗口，不触发 Wallpaper Engine 默认的“最大化暂停”），DWM 逐像素真透明显示，空白处鼠标移动与点击实时透传给底层动态壁纸，支持视频 / 场景 / 网页 / 3D / 音频响应壁纸零重复解码叠加。
- **🧭 原生 32bpp 悬浮左侧任务栏、后台托盘 (`^`) & 磨砂玻璃菜单**
  独立 C# Win32 `UpdateLayeredWindow` 分层窗口实现（仅约 `3 MB` 内存、静置 `0%` GPU），实时同步运行窗口、支持隐藏原生任务栏（退出 100% 自动恢复）与靠边自动隐藏滑出；内置与主题配套的**后台托盘浮层（`^`）**，实时发现最小化到右下角的后台应用（自动适配浅/深色单色图标对比度），支持左键唤出、右键菜单、悬停一键 `×` 退出后台进程及一键临时呼出原生系统栏。
- **🧩 自定义自由组件 & 多形态应用分组**
  除标准分组外，支持自由拖拽放置的**本地 PNG / GIF 贴纸**（透明玻璃卡 / 圆形徽章 / 无框纯贴纸 / 拍立得相框）、**悬浮单图标气泡**（圆 / 方 / 胶囊），以及矩形 / 气泡阵 / 胶囊条 / 竖栏 / 方阵 **5 种分组形态**。
- **🎛️ 真实桌面 1:1 实时同步 & 原地控制中心**
  首页「我的桌面」默认 1:1 同步 Windows 真实桌面；支持跨盘符全盘已安装程序检索、可视化勾选一键整理、自定义热键快速启动；Wi-Fi 列表、蓝牙设备、WMI 屏幕亮度与系统音量均在桌面原地玻璃浮层内直接调节，无需跳出系统设置。
- **💿 Windows SMTC 全局黑胶媒体联动**
  左下角黑胶唱机原生对接 Windows SMTC，自动同步网易云音乐、QQ 音乐、Spotify 及浏览器音视频的实时歌名、歌手、封面与进度，支持多音源一键切换或播放本地音频文件。
- **🎲 可定制 3D 动态玻璃格子（`2–6` 列 × `2–5` 行）**
  整块玻璃矩阵随鼠标产生立体透视倾斜，悬停单元格 Z 轴弹起并浮现应用名，支持任意行列数调整、逐格挑选与拖拽排序。
- **🎨 无限画布 4.0 + 矢量白纸画板**
  画布支持 `Ctrl + V` 一键粘贴剪贴板截图 / 文件 / 文字、便签卡片之间创建贝塞尔曲线箭头连线，并内置独立**矢量白纸画板**（压感笔锋钢笔、荧光笔、箭头/矩形/椭圆、自由可编辑文本框、局部精准橡皮擦、4 种纸面、一键全屏绘制、40 步撤销重做、2x 高清 PNG 导出）。
- **🎮 双行曲面 3D 游戏封面墙**
  自动扫描本地 Steam 游戏清单与高清封面，同时支持手动添加任意非 Steam 游戏；上方竖版海报墙与下方横幅焦点条均支持右键或直接拖入图片自定义封面。

---

## 界面预览

<table>
  <tr>
    <td align="center" width="50%">
      <img src="docs/preview-light.png" alt="浅色樱花棱镜模式" /><br />
      <sub><b>浅色樱花棱镜</b> · 曲面两翼、SMTC 黑胶、活跃窗口与系统遥测</sub>
    </td>
    <td align="center" width="50%">
      <img src="docs/preview-dark.png" alt="暗夜黑曜石模式" /><br />
      <sub><b>暗夜黑曜石棱镜</b> · 深色磨砂通透与青紫微光折射</sub>
    </td>
  </tr>
  <tr>
    <td align="center" width="50%">
      <img src="docs/preview-matrix.png" alt="3D 动态玻璃格子" /><br />
      <sub><b>3D 动态玻璃格子 (4×3)</b> · 整块矩阵立体倾斜与悬停浮现名称</sub>
    </td>
    <td align="center" width="50%">
      <img src="docs/preview-games.png" alt="曲面 3D 游戏库" /><br />
      <sub><b>曲面 3D 游戏库</b> · 竖版海报墙 + 底部联动横幅焦点条</sub>
    </td>
  </tr>
  <tr>
    <td align="center" width="50%">
      <img src="docs/preview-canvas.png" alt="无限画布与矢量白纸画板" /><br />
      <sub><b>无限画布 4.0</b> · 彩色便签、贝塞尔连线与嵌入式矢量白纸画板</sub>
    </td>
    <td align="center" width="50%">
      <img src="docs/preview-widgets.png" alt="自由组件与原地控制中心" /><br />
      <sub><b>自由组件 & 原地控制</b> · 拍立得贴纸、悬浮图标气泡与 Wi-Fi 玻璃浮层</sub>
    </td>
  </tr>
</table>

---

## 常用快捷键

| 快捷键 | 功能说明 |
| :--- | :--- |
| `Win + D` | 原生显示澄屿桌面（保持嵌入桌面层） |
| `Ctrl + Alt + 空格` | 一键暂隐澄屿桌面切回原生桌面 / 再次唤回 |
| `Ctrl + K` | 极速搜索（应用 / 文件 / 游戏 / 即时算式计算 / 网址直达） |
| `Ctrl + M` | 切换「3D 动态桌面」棱镜格子 |
| `Ctrl + V`（画布页） | 一键粘贴剪贴板截图、文件或文本为画布卡片 |
| 双击桌面空白处 | 3D 两翼空间优雅收纳 / 再次双击恢复 |
| 鼠标滚轮 / `←` `→` | 切换空间页面（桌面 / 游戏库 / 无限画布 / 3D 格子） |
| `Q` `W` `E` `R` `T` | 触发左侧「快速启动」对应应用（支持自定义单键热键） |
| `Ctrl + Z` / `Ctrl + Y` | 撤销 / 重做（分组整理、画布卡片、画板笔画） |
| `F5` | 手动刷新图标缓存、Steam 游戏库与映射文件夹 |

---

## 快速开始（免安装便携版）

1. 前往 [Releases 最新版本](https://github.com/1012690263/ChengyuDesk/releases/latest) 下载便携压缩包（如 `ChengyuDesk-4.0.1-Windows-x64.zip`）；
2. 完整解压到任意目录（保留同目录的三个 WebView2 DLL）；
3. 双击 `澄屿桌面.exe` 即可启动。

- **操作系统**：Windows 10 / Windows 11（64 位 `x64`）
- **基础组件**：.NET Framework 4.8（系统内置）+ Microsoft Edge WebView2 Runtime（Win11 自带，Win10 首次使用若缺失可从微软官网安装）

---

## 从源码构建

本项目采用 **零外部包管理器（Zero-NuGet）离线编译方案**，直接调用 Windows 自带的 `.NET Framework 64-bit csc.exe`，仓库内 `vendor/WebView2/` 已包含微软官方 WebView2 托管与原生加载器 DLL（附带官方许可声明）。

```powershell
# 1. 克隆仓库
git clone https://github.com/1012690263/ChengyuDesk.git
cd ChengyuDesk

# 2. 一键离线编译（输出至 dist/澄屿桌面.exe）
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1

# 3. 启动运行
.\dist\澄屿桌面.exe
```

### 运行自动化集成验证

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Verify
Start-Process -FilePath .\tests\out\澄屿桌面.exe -WindowStyle Hidden -Wait
```

验证版使用独立配置目录，不注册全局热键；自动校验 3D 引擎零静置帧率、Wallpaper Engine 真透明通道、原生任务栏与画板功能，全部通过后在 `tests/out/passed.txt` 输出 `OK`。

---

## 项目架构

```text
├── build.ps1                  # 零 NuGet 离线构建脚本（内嵌 web/* 静态资源）
├── src/
│   ├── Program.cs             # 主窗体、WebView2 桥接、全局热键、托盘与单实例管理
│   ├── DesktopHost.cs         # Progman/WorkerW 原生桌面底层嵌入、Wallpaper Engine 检测与透传
│   ├── TaskbarHost.cs         # 原生 Windows 任务栏安全隐藏/恢复与 AppBar 靠边预留
│   ├── TaskbarRail.cs         # 32bpp UpdateLayeredWindow 原生悬浮垂直任务栏
│   ├── SystemTray.cs          # Windows 后台托盘应用发现、真实图标解析与唤出/关闭引擎
│   ├── TrayPopup.cs           # 浅/深色磨砂玻璃后台托盘图标网格浮层
│   ├── GlassMenu.cs           # 浅/深色主题自适应 32bpp 磨砂玻璃右键菜单
│   ├── Windows.cs             # SetWinEventHook 活跃窗口枚举、UWP 解析与切换管理
│   ├── MediaControl.cs        # Windows 原生 SMTC 多音源媒体信息与播放控制
│   ├── Connections.cs         # 原地 Wi-Fi、蓝牙、WMI 亮度、音频音量与电源控制
│   ├── Library.cs             # 桌面、开始菜单、全盘已安装程序与文件夹映射扫描
│   ├── Shell.cs               # COM 线程安全高清晰度系统图标提取与资源监控
│   ├── Steam.cs               # 本地 Steam 库清单与高清封面解析
│   ├── MediaServer.cs         # WebView2 虚拟资源拦截与本地大媒体分段读取（零端口监听）
│   └── SystemExt.cs           # 开机自启、回收站管理、全屏自动休眠与主题导入导出
├── web/
│   ├── index.html / styles.css
│   ├── app.js                 # 核心桌面状态、分组管理、搜索计算器与布局拖拽
│   ├── prism.js / prism.css   # 统一相机 3D 曲面屏投影、弹簧倾斜引擎、3D 格子与图标滤镜工坊
│   ├── studio.js / studio.css # 日历待办、活跃窗口、自由组件（贴纸/气泡）与原地控制浮层
│   ├── canvas.js / canvas.css # 无限画布、剪贴板粘贴、贝塞尔连线与矢量白纸画板
│   ├── gallery.js / gallery.css # 双行曲面 3D 游戏海报墙与横幅焦点联动
│   ├── turntable.js / turntable.css # SMTC 全局黑胶唱片机与多音源切换
│   └── sakura.png / coast.png / stickers.png # 内置原创壁纸与贴纸资源
├── vendor/WebView2/           # Microsoft.Web.WebView2 1.0.4402.50 x64 运行时依赖与许可
├── tests/                     # 集成验证套件（Verify.cs / ShellTest.cs / SteamTests.cs）
└── docs/                      # 脱敏展示截图与演示动图
```

---

## 隐私与安全承诺

- **100% 本地离线运行**：无任何联网遥测、无账号登录、无数据上传；采用 WebView2 虚拟资源拦截读取本地媒体，**不监听任何本机 TCP/HTTP 端口**。
- **不破坏系统原文件**：不替换 `explorer.exe`，不移动或删除您的真实桌面文件。
- **安全可逆的系统托管**：隐藏原生桌面图标与原生任务栏在程序退出或按 `Ctrl + Alt + 空格` 暂隐时均 **100% 自动还原**；用户配置与剪贴板贴图仅保存于 `%LOCALAPPDATA%\ChengyuDesk`。

---

## 许可协议与商业授权

本项目采用 **PolyForm Noncommercial License 1.0.0 + 双重商业授权** 模式：

- **非商用免费**：个人日常使用、学习研究与非商业用途免费（须完整保留版权与协议声明），详见 [LICENSE](LICENSE)。
- **严禁未经授权商用**：任何商业发行、收费/广告/会员变现、打包倒卖、企业或外包商用项目及二次倒卖代码/美术资源均须事先获取作者书面付费授权，详见 [COMMERCIAL_LICENSE.md](COMMERCIAL_LICENSE.md)。
- **第三方组件说明**：内置的 `vendor/WebView2` 运行时依赖遵循其同目录下的 Microsoft 官方许可协议。
