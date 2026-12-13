# 操操操

> **公告**：此软件在作者不懂 C# 的前提下，向 Gemini 4 Neon 许愿而来，请谨慎使用。
>
> **Notice**: This software was wished into existence from Gemini 4 Neon by an author who does not know C#. Please use with caution.

> **数据库变更**：本软件的数据库结构已与原版发生变化，不能与原版直接混用（可在「设置 → 数据 → 导入旧版数据」中单向迁移旧版数据库）。
>
> **Database Notice**: The database schema has diverged from upstream Tai and cannot be shared or mixed directly with the original version (you can migrate a legacy database via **Settings → Data → Import Legacy Data**).

给原版 [Tai](https://github.com/Planshit/Tai) 增加了一个检测 ADHD 的功能。

Added an ADHD detection feature on top of the original [Tai](https://github.com/Planshit/Tai).

---

## 开始使用

#### 环境

使用之前，你的电脑可能需要安装 [.NET Framework](https://dotnet.microsoft.com/en-us/download/dotnet-framework) `4.8` 或更高的版本（一般 Win10 及以上的系统已自带）。如果在启动 Tai 时没反应，请点击左侧链接下载安装。

#### 使用

1. 在 [Releases](https://github.com/xyls184/TaiTaiTai/releases) 中下载已经编译好的压缩包，解压到合适的位置（建议不要解压到桌面或系统盘）；
2. 进入解压后的文件夹，运行 `Tai.exe`，成功启动后可在系统托盘看到 Tai 图标；
3. 如需使用「网站浏览统计」功能，请在 `设置 > 常规 > 功能` 中开启，并安装对应的浏览器扩展（[浏览器插件安装说明](https://github.com/Planshit/Tai/discussions/279)）；
4. 如需统计以管理员权限运行的软件，请以管理员身份运行 Tai。

#### 卸载

1. 若启用了开机自启动，请先在设置中将其关闭；
2. 直接删除软件文件夹中的所有文件即可。

#### 基本操作

双击系统托盘图标打开程序主界面，右击显示菜单。

## 了解更多

#### 应用白名单

支持仅统计白名单内的软件，可在 `设置 > 行为` 中启用和配置。

#### 关联进程

如果希望将其他同时运行的辅助软件同步计入使用时长，可在 `设置 > 关联` 中将对应进程添加到同一关联组。使用组内任一软件时，时长会同步记录到组内其余正在运行的软件中（每个进程仅可属于一个关联组）。

#### 过滤应用和网站

可在 `设置 > 行为` 中通过进程名称、URL 或正则表达式过滤不需要统计的应用和网站。

#### 数据储存和导出

Tai 使用未加密的本地 `SQLite` 数据库将统计数据保存在 `运行目录\Data\data.db`。可在 `设置 > 数据` 中将数据导出为 `.xlsx` 或 `.csv`，也可从旧版 Tai 的 `Data\data.db` 单向替换迁移数据。

#### 睡眠监测

Tai 通过系统键鼠空闲时长与锁屏事件检测用户离开并暂停统计，可在 `设置 > 行为` 中调节阈值、检测间隔、声音防休眠策略，或关闭此功能。

#### 自动分类

可在「分类」管理中为分类启用「目录匹配」。添加目录后，运行路径位于该目录下的软件会自动归入对应分类。

#### 联网和隐私

Tai 不收集或上传任何个人信息，且不包含自动联网检查更新或遥测请求；仅在启用「网站浏览统计」时按需在本地获取访问站点的网站图标（Favicon）。

---

## Getting Started

#### Prerequisites

Your system requires [.NET Framework](https://dotnet.microsoft.com/en-us/download/dotnet-framework) `4.8` or later (pre-installed on most Windows 10 and Windows 11 machines). If Tai does not start, install .NET Framework 4.8 from the link above.

#### Usage

1. Download the compiled archive from [Releases](https://github.com/xyls184/TaiTaiTai/releases) and extract it to a suitable folder (avoid the Desktop or system root drive);
2. Run `Tai.exe` from the extracted folder; once running, its icon will appear in the Windows system tray;
3. To track website usage, enable **Web Browsing Tracking** under **Settings → General → Features** and install the companion browser extension ([extension setup guide](https://github.com/Planshit/Tai/discussions/279));
4. Run Tai as Administrator if you need to track elevated applications.

#### Uninstall

1. Disable **Launch at Startup** in Settings if you previously enabled it;
2. Delete the extracted folder and all of its files.

#### Basic Controls

Double-click the tray icon to open the main window, or right-click it to open the tray menu.

## Learn More

#### App Whitelist

You can restrict tracking to whitelisted applications only under **Settings → Behavior**.

#### Linked Processes

If you want supporting apps running alongside your active app (for example, across multiple monitors) to receive synchronized usage time, group their process names under **Settings → Links**. Whenever any running process in the group is active, the others running in the background accumulate time as well (each process can only belong to one link group).

#### Filtering Apps and Websites

Exclude unwanted applications or domains by process name, URL, or regular expression under **Settings → Behavior**.

#### Storage, Export & Migration

Tai stores data locally in an unencrypted `SQLite` database at `<AppDir>\Data\data.db`. Under **Settings → Data**, you can export reports to `.xlsx` or `.csv`, or import and migrate a legacy Tai `Data\data.db` file.

#### Idle Detection

Tai monitors system input inactivity and screen-lock events to pause tracking while you are away. Idle timeout, check interval, audio anti-idle policy, and the toggle itself can be configured under **Settings → Behavior**.

#### Auto-Categorization

Enable **Directory Match** when creating or editing a category in **Categories**. Any executable launched from a matched directory will be automatically assigned to that category.

#### Network & Privacy

Tai never collects or uploads any personal data and has no automatic update checker or telemetry. Network access is strictly limited to optionally fetching website favicons locally when **Web Browsing Tracking** is enabled.
