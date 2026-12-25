# Typeless Portable (Windows x64)

Typeless Windows 便携版包装与发布仓库，解压即用，无需安装。

## 下载

前往 [Releases](https://github.com/hyc1743/typeless-portable/releases/latest) 下载：

| 文件 | 大小 | 解压体积 | 官方签名 | SHA-256 | 说明 |
| --- | ---: | ---: | --- | --- | --- |
| `Typeless-2.17.0-x64-Portable-Slim.7z` | 150.62 MB (157,937,604 bytes) | 448.21 MB | `NotSigned` | `256b8cda739213f34a298f01513b9638c6ed5ebcc2b752f8b33c95d09c255a75` | **体积最小**，推荐（需 7-Zip / Bandizip / WinRAR 或 Win11 新版解压） |
| `Typeless-2.17.0-x64-Portable-Slim.zip` | 203.04 MB (212,901,691 bytes) | 448.21 MB | `NotSigned` | `3fe231e65934d46426e731d312c61b2c8a6694f7acade147d661d2c1ddea5f5a` | 精简版 `.zip`，Windows 可直接解压 |
| `Typeless-2.17.0-x64-Portable.zip` | 254.59 MB (266,952,502 bytes) | 666.54 MB | `Simply LLC` | `95c5ff4f485f63acda3b76412dfad7d3d4af3a654dc7dbd3b232226059415c3b` | 原版完整文件，保留官方数字签名 |

- **系统要求**：Windows 10 / 11 (x64)
- **来源**：官方安装包 `https://typeless-static.com/desktop-release/Typeless-2.17.0-x64-Setup.exe`（数字签名：`Simply LLC`）

## 使用方法

1. 将压缩包**完整解压**到有写入权限的普通文件夹（例如桌面、`D:\Software\Typeless` 等）。请勿直接在压缩软件预览窗口中双击运行。
2. 双击根目录下的 **`TypelessPortable.exe`** 启动。
   > 请勿直接运行 `app\Typeless.exe`，否则用户数据会写入系统默认的 `%APPDATA%\Typeless` 目录。
3. 如需升级版本，将新版解压覆盖并保留原有的 `data\` 文件夹即可。
4. 如需重置数据，退出程序后删除 `data\` 文件夹，下次启动会自动重建。

## 目录结构

```text
Typeless-2.17.0-Portable/
├── TypelessPortable.exe   # 原生无黑框 x64 启动器（源码见 launcher/TypelessPortable.cs）
├── app/                   # 官方原版程序文件（未修改 Typeless.exe 与 app.asar，保留官方签名与 ASAR 完整性校验）
│   └── resources/
│       └── app-update.yml.disabled  # 重命名以禁用自动更新，避免覆盖安装到系统目录
├── data/
│   └── userData/
│       └── app-settings.json        # 预设 {"launchAtSystemStartup":false}，防止首次启动写入开机自启项
└── 使用说明.txt
```

## 精简版说明（`-Slim`）

`-Slim` 版本在不影响正常运行与兼容性的前提下，移除了官方 Windows 安装包中的非运行冗余：
- 清理 `app\resources\app.asar` 内 4,795 个冗余文件（`288.21 MB → 135.21 MB`）：`node_modules` 下全部 `.map` 与 `.d.ts` / `.d.mts` / `.d.cts`、`@libsql` 与 `koffi` 的非 Windows x64 平台文件及构建源码、`better-sqlite3` 的编译中间产物与 C/C++ 源码（保留全部 `.node` 与 JS）。
- 清理外围冗余：`app\locales\` 仅保留 `zh-CN.pak`、`zh-TW.pak`、`en-US.pak`；移除 `LICENSES.chromium.html`、`elevate.exe` 及 macOS/NSIS 安装器残留资源；保留全部图形/软件渲染 DLL。
- 因已修改 `app.asar` 并同步更新 `Typeless.exe` 内嵌的 `ELECTRONASAR` 完整性校验哈希，`-Slim` 版本的 `app\Typeless.exe` 已移除 `Simply LLC` 数字签名（首次运行可能出现 Windows SmartScreen 提示）。

## 便携化与已知系统残留说明

- 启动器通过 `--user-data-dir` 以及重定向 `APPDATA`、`LOCALAPPDATA`、`TEMP`、`TMP` 环境变量，将设置、历史数据库 (`typeless.db`)、录音缓存、登录会话和日志集中保存至 `data\` 目录。
- 启动器接管 `HKCU\Software\Classes\typeless` 登录回调协议，将其指向 `TypelessPortable.exe "%1"` 并在主程序启动/回调重写后自动恢复，避免浏览器 OAuth 回调直接启动无 `--user-data-dir` 的 `app\Typeless.exe` 而弹出新窗口。
- 在未修改原版二进制文件的前提下，运行期间仍会写入以下两处极少量系统项：
  - `%APPDATA%\Typeless\Cache\device.cache`（约 36 字节的设备缓存 ID，程序通过 Windows 系统 API 获取路径）
  - `HKCU\Software\Classes\typeless`（用于浏览器 OAuth 登录后跳回便携实例的协议注册）
- 如在软件设置中手动开启“开机自启”，程序会向当前用户的 Windows 启动项写入指向 `app\Typeless.exe` 的记录；不再使用时请先在设置中关闭。

## 自行编译启动器

启动器源码位于 [launcher/TypelessPortable.cs](launcher/TypelessPortable.cs)，使用 Windows 自带的 .NET Framework 4.x `csc.exe` 即可编译：

```powershell
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe `
  /nologo /target:winexe /platform:x64 /optimize+ `
  /win32icon:Typeless-2.17.0-Portable\app\resources\build\icons\win\icon.ico `
  /r:System.Windows.Forms.dll `
  /out:Typeless-2.17.0-Portable\TypelessPortable.exe `
  launcher\TypelessPortable.cs
```

## 免责声明

本仓库为非官方便携化打包，仅提供便携启动器源码、说明文档及基于官方原始安装包解压整理的压缩包；未修改 `Typeless.exe` 或 `app.asar`，也不包含任何破解或绕过授权的内容。Typeless 及其商标、程序版权均归 **Simply LLC** 所有。
