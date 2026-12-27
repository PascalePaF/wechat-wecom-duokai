<p align="center">
  <img src="docs/assets/weichuang-logo-v1.0.11.png" width="128" alt="微窗助手 Logo">
</p>

<h1 align="center">微窗助手</h1>

<p align="center">
  一款轻量、透明、可核验的 Windows QQ、微信与企业微信多开、补开工具
</p>

<p align="center">
  <a href="https://github.com/PascalePaF/wechat-wecom-duokai/releases/latest"><strong>下载最新版本</strong></a>
  · <a href="#三步上手">三步上手</a>
  · <a href="#安全与隐私边界">安全说明</a>
  · <a href="#常见问题">常见问题</a>
  · <a href="#从源码构建">从源码构建</a>
</p>

<p align="center">
  <a href="https://github.com/PascalePaF/wechat-wecom-duokai/releases"><img src="https://img.shields.io/github/v/release/PascalePaF/wechat-wecom-duokai?display_name=tag&style=flat-square" alt="最新版本"></a>
  <a href="https://github.com/PascalePaF/wechat-wecom-duokai/actions/workflows/windows-release-validation.yml"><img src="https://github.com/PascalePaF/wechat-wecom-duokai/actions/workflows/windows-release-validation.yml/badge.svg" alt="Windows 构建状态"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-5b8def?style=flat-square" alt="Windows 10 和 11">
  <img src="https://img.shields.io/badge/.NET%20Framework-4.8-7057ff?style=flat-square" alt=".NET Framework 4.8">
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-Apache--2.0-d3b579?style=flat-square" alt="Apache 2.0 许可证"></a>
</p>

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/assets/v1.6.2-main-dark-901x513.png">
    <source media="(prefers-color-scheme: light)" srcset="docs/assets/v1.6.2-main-light-901x513.png">
    <img src="docs/assets/v1.6.2-main-light-901x513.png" width="901" alt="微窗助手 V1.6.2 主界面">
  </picture>
</p>

微窗助手会统计当前 Windows 用户会话中、来自同一官方程序路径的 QQ、微信或企业微信根实例，并且只启动
距离目标数量还缺少的实例。目标是 3、误关 1 个时，再点一次只补回 1 个，不需要先退出其余窗口。

> [!IMPORTANT]
> 本项目基于 [CN-Root/wechat-wecom-duokai](https://github.com/CN-Root/wechat-wecom-duokai)
> 持续改进，不是腾讯官方产品。它不会修改、替换或破解 QQ、微信与企业微信客户端文件。使用前请遵守客户端
> 许可、组织安全策略和账号风控规则。

## 下载

当前正式版本为 **V1.6.2**。请只从本仓库的
[GitHub Releases](https://github.com/PascalePaF/wechat-wecom-duokai/releases/latest) 下载。

| 版本 | 适合谁 | 下载 |
| --- | --- | --- |
| 安装版（推荐） | 希望自选安装目录、创建快捷方式并使用完整卸载功能 | [下载 `wechat_duokai-setup-v1.6.2.exe`](https://github.com/PascalePaF/wechat-wecom-duokai/releases/download/v1.6.2/wechat_duokai-setup-v1.6.2.exe) |
| 绿色免安装版 | 希望解压即用，不写入安装登记 | [下载 `wechat_duokai-portable-v1.6.2.zip`](https://github.com/PascalePaF/wechat-wecom-duokai/releases/download/v1.6.2/wechat_duokai-portable-v1.6.2.zip) |
| 独立清理器 | 需要完整卸载，或清理本项目安装包与带标记的源码目录 | [下载 `wechat_duokai-cleanup-v1.6.2.exe`](https://github.com/PascalePaF/wechat-wecom-duokai/releases/download/v1.6.2/wechat_duokai-cleanup-v1.6.2.exe) |

发布核验资料：

- [SHA256SUMS.txt](https://github.com/PascalePaF/wechat-wecom-duokai/releases/download/v1.6.2/SHA256SUMS.txt)：正式附件 SHA-256 清单；
- [SPDX 2.2 SBOM](https://github.com/PascalePaF/wechat-wecom-duokai/releases/download/v1.6.2/manifest.spdx.json)：软件物料清单；
- [Kaspersky 扫描记录（路径已脱敏）](https://github.com/PascalePaF/wechat-wecom-duokai/releases/download/v1.6.2/kaspersky-scan-v1.6.2.txt)：对正式发布原件的扫描记录；
- [V1.6.2 发布说明](https://github.com/PascalePaF/wechat-wecom-duokai/releases/tag/v1.6.2)：变化、限制和全部附件。

> [!CAUTION]
> 当前版本没有受公共信任的 Authenticode 代码签名，首次运行可能出现“未知发布者”、SmartScreen 或
> 第三方启发式信誉提示。提示不等于确认有病毒，也不能把“未检出”当作绝对安全证明。请核对下载域名、
> Release 标签和 SHA-256，保持安全软件开启；遇到明确告警时先隔离核查，不要盲目忽略或设置永久白名单。

## 三步上手

1. 打开微窗助手，在右侧用 `−` / `+` 或键盘设置目标窗口数。QQ、微信和企业微信共用这个 `1–10` 的目标值。键入后按回车或点击别处保存，按 Esc 取消。下次打开会恢复上次保存的数量。
2. 点击应用右侧的绿色按钮。例如目标为 3，当前打开 2 个窗口，点击“补开 1 个”即可补齐。已达目标时按钮停用，降低数量会保留现有窗口。
3. 点击左下角在总数和分项统计之间切换。要关闭某一端的窗口及关联后台，点击该行的“全部退出”并确认。

退出结果显示在主界面底部。助手连续三次确认窗口和后台都已退出后显示“已全部退出”。如果仍有后台运行，底部会显示进程数并继续复查。按客户端分别操作，只有当前用户、当前会话下能核实的目标进程才会被关闭。

点击应用旁的 `…` 可查看安装路径，选择“更改位置”手动指定官方程序。未检测到时会直接打开选择器。QQ 为 `QQ.exe`，微信为 `Weixin.exe`
或 `WeChat.exe`，企业微信通常为 `WXWork.exe`。自定义程序必须通过腾讯 Authenticode 数字签名验证。

## 核心能力

| 能力 | 实际行为 |
| --- | --- |
| 按需补开 | 按“目标数量 − 当前根窗口数”补足，误关一个只补一个 |
| QQ、微信与企微独立操作 | 三端分别启动、补开和全部退出，共用一个自动保存的目标数量 |
| 精确根实例统计 | 识别 QQ 与微信 4.x 多子进程结构，不把所有同名子进程误算成窗口 |
| QQ 官方直启 | 通过腾讯签名校验后直接启动官方 `QQ.exe`，不释放句柄、不改注册表、不注入 DLL；本机 QQ `9.9.35.52892` 已实测双实例 |
| 企业微信扩展模式 | 当前官方 5.0.11.6018 已实测三开，并带注册表崩溃恢复与外部冲突保护 |
| 官方客户端校验 | 自动定位或手动选择后，核对文件名、产品信息和腾讯数字签名 |
| 本地数据 | 设置、主题、诊断、恢复证据和更新临时文件统一位于程序目录 `data` |
| 独立主题页 | 默认、万圣节、圣诞节、元旦、春节各一张卡片。五种主题都支持跟随系统、日间和夜间 |
| 开机自动启动 | 可选登录 Windows 后启动助手并最小化，重复启动只唤回窗口 |
| 托盘常驻 | 关闭和最小化时收起，暂停窗口轮询。右键可补开、打开设置或退出 |
| 启动后自动补开 | 只对选中的应用执行一轮，更新完成后重新打开会跳过本轮 |
| 桌面快捷方式 | 按应用单独创建，双击只补开这一项 |
| 比例界面 | 901×513 起自由缩放到最大化，支持 Per-Monitor V2 DPI，不使用外层滚动条 |
| 确认式一键更新 | 可选发现版本后自动下载并校验；安装仍需确认，支持验证缓存复用、独立安装进程与失败回滚 |
| 可核验发布 | 源码标签、干净 Windows CI、哈希、SPDX SBOM、UI 回归矩阵与扫描日志公开 |

## V1.6.2 春节主题 · 醒狮贺岁

点击右上角的主题按钮，或打开 **设置 → 主题**。选中 **春节**，再用右上方的明暗选项调整外观。再次点击窗口右上角的按钮即可回到主界面。

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/v1.6.2-themes-springfestival-901x513.png">
  <img src="docs/assets/v1.6.2-themes-springfestival-light-901x513.png" width="901" alt="默认、万圣节、圣诞节、元旦和春节五张预览卡，明暗单独控制">
</picture>

醒狮旁是一条灯市，烟花在牌楼两侧绽放。把窗口拉宽，两侧会挂起成串的灯笼。右侧红包以福字封口，双鲤托起金元宝。直接输入数字或点加减按钮就能调整目标窗口数。

窗口底部空闲时显示「新春大吉」。启动应用或调整设置时，这里会优先显示操作结果。图案全部内置，烟花保持静止。

**主题和明暗会分别记住。** 选「跟随系统」时，春节主题会随 Windows 切换日夜。选定「夜间」再切到元旦，会保留夜间模式。升级会保留原来的选择。

| 春节 · 日间 | 春节 · 夜间 |
| --- | --- |
| ![朱红绸缎下的醒狮、金色烟花与双鲤](docs/assets/v1.6.2-main-springfestival-light-901x513.png) | ![深紫夜空下的灯市与福字红包](docs/assets/v1.6.2-main-springfestival-901x513.png) |

| 元旦 · 日间 | 元旦 · 夜间 |
| --- | --- |
| ![暖白纸色、朱红初日与金线云纹](docs/assets/v1.6.2-main-newyear-light-901x513.png) | ![深绛夜色、金色灯光与飞檐](docs/assets/v1.6.2-main-newyear-901x513.png) |

## 如何设置托盘与自动补开

打开右下角的 **设置 → 托盘与补开**。两个开关默认关闭，可以单独启用。下图演示了选中微信和企业微信后的效果。

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/v1.6.2-launch-dark-901x513.png">
  <img src="docs/assets/v1.6.2-launch-light-901x513.png" width="901" alt="微窗助手托盘常驻、启动后自动补开与桌面快捷方式设置">
</picture>

**想在开机后自动补齐窗口**，以目标 3 个为例，先在主界面设置数量，在「常规」开启「开机启动」，再到「托盘与补开」开启「启动后自动补开」，勾选微信和企业微信。例如启动时已有两个微信和一个企业微信，助手会补一个微信、两个企业微信，QQ 保持原状。手动关闭后要补回时，点击主界面或托盘中的补开按钮。

**想让助手安静驻留**，开启「托盘常驻」。关闭或最小化窗口后，单击 Windows 通知区域的图标即可恢复。右键选择「退出微窗助手」可彻底退出助手。配合常规页的「开机启动」和「启动时最小化」，登录后即可直接收进托盘。收起时暂停周期性窗口计数，仍按设置检查更新。

**想在桌面快速补开微信**，在微信一行点击「创建」。以后双击「微窗助手 · 补开微信」只处理微信，即便助手已在托盘运行也能使用。点击「移除」删除该快捷方式。移动绿色版前请先移除旧链接。若另一份助手正在运行，请先退出该副本。

详见[主题、启动行为和验证范围](docs/V1.6.2-全项目自查报告.md)。

在「设置 → 常规 → 本地诊断」查看设置文件的读写状态，点击“打开数据目录”查看当前副本的 `data` 文件夹。

> 节日图标作用于应用内标识和活动窗口；磁盘 EXE、固定快捷方式保留经典绿蓝图标，不修改 Windows 图标缓存。

完整变化见 [CHANGELOG.md](CHANGELOG.md)。

<details>
<summary><strong>查看节日主题、独立主题页和大尺寸适配</strong></summary>

![春节日间安装器](docs/assets/v1.6.2-installer-springfestival-light.png)

![春节夜间清理器](docs/assets/v1.6.2-uninstaller-springfestival.png)

![元旦日间安装器](docs/assets/v1.6.2-installer-newyear-light.png)

![元旦夜间清理器](docs/assets/v1.6.2-uninstaller-newyear.png)

![圣诞日间](docs/assets/v1.6.2-main-christmas-light-901x513.png)

![圣诞夜间](docs/assets/v1.6.2-main-christmas-901x513.png)

![V1.6.2 圣诞日间安装器](docs/assets/v1.6.2-installer-christmas-light.png)

![V1.6.2 圣诞夜间清理器](docs/assets/v1.6.2-uninstaller-christmas.png)

![V1.6.2 万圣日间主题](docs/assets/v1.6.2-main-halloween-light-901x513.png)

![V1.6.2 万圣日间主题页](docs/assets/v1.6.2-themes-halloween-light-901x513.png)

![V1.6.2 万圣夜主题](docs/assets/v1.6.2-main-halloween-901x513.png)

![V1.6.2 独立主题页](docs/assets/v1.6.2-themes-halloween-901x513.png)

![V1.6.2 夜间主题](docs/assets/v1.6.2-main-dark-901x513.png)

![V1.6.2 设置页](docs/assets/v1.6.2-settings-light-901x513.png)

![V1.6.2 软件介绍页](docs/assets/v1.6.2-about-light-901x513.png)

![V1.6.2 1920×1080 夜间界面](docs/assets/v1.6.2-main-dark-1920x1080.png)

![V1.6.2 3440×1392 超宽屏界面](docs/assets/v1.6.2-main-ultrawide-light-3440x1392.png)

![V1.6.2 统一主题的确认弹窗](docs/assets/v1.6.2-confirm-dark.png)

![V1.6.2 统一主题的路径选择器](docs/assets/v1.6.2-picker-folder-light.png)

</details>

## 安装、绿色版与升级

### 安装版

1. 运行 `wechat_duokai-setup-v1.6.2.exe`；
2. 点击“选择文件夹”，选择或新建专用安装目录；
3. 选择是否创建桌面快捷方式，然后点击“立即安装”；
4. 如果旧版正在运行，安装器会询问是否关闭对应目录中的助手后覆盖；
5. 安装完成后不会自行启动，只有点击“确认并启动”才会运行。

![V1.6.2 安装器](docs/assets/v1.6.2-installer-light.png)

更新中断后请先重新打开微窗助手。程序会核对文件并继续未完成的更新。如果首次安装中断或暂存文件损坏，请重新运行安装程序，选择原目录。

### 绿色版

完整解压 ZIP 后运行 `wechat_duokai.exe`。不要只移动主 EXE，它需要同目录的
`WechatDuokai.Core.dll`、绿色版身份标记及随包文档。

### 一键更新

版本检查优先读取本项目 GitHub Release 的静态 `update-manifest.json`，不依赖未登录 API 的每小时
60 次配额。自动检查成功后缓存 24 小时，启动时随机错峰 30–300 秒；助手持续运行时到期会继续检查，
失败按 1/6/24 小时退避。关闭自动检查后不发起待执行的检查；手动检查始终立即执行。

默认只有用户确认后才会下载 `SHA256SUMS.txt` 和对应安装包；也可以在设置中开启“发现后自动下载并校验”。
自动下载只准备经过验证的更新包，不会静默执行。静态清单、校验文件与本机下载必须一致；GitHub API
可用时还会交叉核验服务端附件摘要。已验证缓存会在再次安装时复核并复用，启动安装程序前仍会重算哈希。
安装版刷新安装登记，绿色版保留绿色身份。一键更新异常时会尝试回滚。更新进程意外退出后，请重新打开助手。它会在加载核心库前校验恢复记录和暂存文件，完成剩余替换。恢复期间请保持原路径和 Windows 用户不变。

如果提示恢复失败，请在原安装目录重新运行正式安装包。绿色版可将新 ZIP 完整解压到新文件夹，复制旧版的 `settings.ini` 和 `theme.ini` 到新副本的 `data` 文件夹。保留原目录，直到确认设置正常。

<details>
<summary><strong>查看代理和更新存储细节</strong></summary>

当前进程配置了规范 `HTTPS_PROXY` / `HTTP_PROXY` 环境变量时，版本检查和下载使用同一代理；代理地址和
凭据不会写入设置、诊断或日志。未配置环境代理时使用 Windows/.NET 默认代理。

下载内容只写入当前程序目录的 `data\updates`。更新程序只接受带本项目专用标记的安装版或绿色版目录，
不会把任意文件夹识别为可覆盖目标。

</details>

## 设置与本地数据

右下角“设置”包含：

- 在「主题」中选择主题类型和明暗模式，预览图随明暗同步更新。
- 当前用户开机自动启动，以及自动启动时是否最小化。
- 托盘常驻、启动后自动补开的应用和各应用桌面快捷方式。
- 每天自动检查、发现后自动下载并校验、检查计划和手动检查；
- **本地诊断**：查看设置文件读写状态、打开当前副本的数据目录，或生成脱敏报告。
- 软件介绍与窗口管理说明。

全部主题内置，无需下载素材。偏好仍保存在 `data\theme.ini`。目录不可写时会提示保存失败，本次选择在当前会话内生效。更新安装器与清理器可接收当前主题，其明暗按钮始终保留主题类型。

所有持久运行文件都在当前安装目录或绿色版目录的 `data` 中：

| 路径 | 内容 |
| --- | --- |
| `data\settings.ini` | 共用目标数量、已验证客户端路径、启动与更新偏好 |
| `data\theme.ini` | 主题偏好 |
| `data\update-state.ini` | 更新检查缓存与退避状态 |
| `data\diagnostics` | 用户主动生成的本地诊断报告 |
| `data\recovery` | 企业微信临时注册表状态的崩溃/断电恢复事务 |
| `data\logs` | 恢复过程与外部冲突保护日志 |

自定义路径采用 Base64 只是为了避免特殊字符破坏配置格式，不是加密；这些配置不包含账号、聊天内容或凭据。

## 安全与隐私边界

微窗助手的边界是“启动经过验证的官方客户端、按客户端需要处理已知单实例锁、统计根实例并执行用户确认的操作”。它：

- 不注入 DLL，不创建远程线程，不写客户端内存；
- 不修改、替换或破解 QQ、微信、企业微信文件；
- 不读取聊天数据库、消息、联系人、Cookie、账号或登录凭据；
- 不上传设置、路径、诊断、恢复日志或使用数据；
- 不会在后台主动结束客户端，只有点击“全部退出”并确认后才关闭当前会话、精确路径匹配的对应程序；
- 只对腾讯签名验证通过的自定义客户端执行兼容操作；
- 诊断报告只保存在本地，默认隐藏完整安装与客户端路径；分享前仍请复核内容；
- 企业微信注册表临时状态具有落盘事务、异常恢复和外部冲突保护，不会用旧快照覆盖第三方的新值；
- 完整卸载只处理同时通过专用标记、目录结构、路径和链接检查的目标，删除源码还需要额外确认。

启用版本检查时，GitHub 会看到普通 HTTPS 请求所需的 IP 和 User-Agent；这是唯一默认可能发生的外部
网络访问。可以在设置中关闭每日检查与自动下载，手动检查仍由用户主动触发。开机自动启动只写入当前
Windows 用户的标准 `Run` 启动项。桌面补开链接由用户创建，包含当前助手和客户端图标的本机路径。安装版也会登记卸载信息和快捷方式。清理器执行时会在系统临时目录创建工作副本。

安全资料：

- [V1.6.2 完整安全审计报告](docs/微窗助手_V1.6.2_完整安全审计报告.txt)
- [V1.6.2 更新与安装安全验证报告](docs/V1.6.2-一键更新安全验证报告.md)
- [V1.6.2 全项目自查报告](docs/V1.6.2-全项目自查报告.md)
- [V1.6.2 UI 回归矩阵](docs/V1.6.2-UI回归矩阵.md)
- [源码与旧版二进制安全审计（历史）](SECURITY-AUDIT.md)
- [旧版 EXE 硬编码路径说明](docs/旧版EXE硬编码路径说明与风险评估报告.txt)

### 在 Windows 中核对 SHA-256

```powershell
Get-FileHash .\wechat_duokai-setup-v1.6.2.exe -Algorithm SHA256
```

将结果与同一 Release 中的 `SHA256SUMS.txt` 比较。文件名相同但哈希不同，不要运行。

## 企业微信多开说明

企业微信的 `multi_instances` 注册表入口只可靠表达双开。目标大于 2 时，本项目不会把 `3–10` 永久写入
注册表，而是在本次启动循环中使用短期策略并处理已知独占锁。当前 `WXWork 5.0.11.6018` 已验证三个
根窗口同时运行，但界面允许的 `4–10` 不代表所有企业微信版本、账号或组织策略都能实现。

修改注册表前会先把恢复事务强制写入 `data\recovery`。正常结束时恢复并删除；异常退出或断电后，下次
启动只在当前值仍等于本助手临时状态时恢复。第三方程序已经写入新值时会保留新值并记录冲突。

## 常见问题

<details>
<summary><strong>为什么安全软件提示风险或“未知发布者”？</strong></summary>

项目没有购买 Authenticode 证书，发布文件缺少公共信誉积累；多开工具还会启动多个客户端、访问进程锁和
短期调整企业微信注册表，这些行为可能触发启发式规则。请先核对来源和 SHA-256，再查看 Release 扫描日志
与源码。明确检测到具体恶意项时应先隔离，不要为了运行而关闭防护。

</details>

<details>
<summary><strong>设置成 10 就一定能打开 10 个窗口吗？</strong></summary>

不保证。`1–10` 是助手的目标范围，不是腾讯客户端的兼容性承诺。QQ、微信与企业微信可能在不同版本、账号、
组织策略或风控环境下改变限制。程序失败时会停止，不会转向注入或修改客户端文件。

</details>

<details>
<summary><strong>为什么一个微信窗口会看到多个微信进程？</strong></summary>

微信 4.x 的一个窗口本来就会产生多个同名子进程。本项目按照父子关系归并根实例，而不是把任务管理器里
所有同名进程都当成独立窗口。

</details>

<details>
<summary><strong>无法自动找到 QQ、微信或企业微信怎么办？</strong></summary>

点击客户端卡片中的 `…` 选择官方 EXE。仍失败时进入“设置 → 本地诊断”生成报告，先自行检查其中的本地
路径等信息，再到 [Issues](https://github.com/PascalePaF/wechat-wecom-duokai/issues) 描述 Windows 版本、
客户端版本、复现步骤和实际提示。

</details>

<details>
<summary><strong>卸载会删除聊天记录吗？</strong></summary>

不会。清理器只删除带本项目专用标记且通过边界检查的助手目录、快捷方式、安装登记和发布包，不把 QQ、
微信或企业微信的程序目录、数据目录作为卸载目标。选择“删除源码”时仍要注意未提交的本项目源码修改不可恢复。

</details>

## 完全卸载

从开始菜单、Windows“已安装的应用”或绿色版内的清理器进入。独立下载的清理器需要手动选择目标。

1. **核对副本**。安装版和绿色版分别列出。默认只勾选清理器所在的副本，更改过绿色版文件夹名称也能识别。未勾选的副本会保留。
2. **查看数据**。清理选中的程序会删除对应的设置、主题、诊断、日志、恢复记录和更新缓存。程序目录中的其他文件会保留。需要备份时，请先在设置中打开数据目录。
3. **可选清理发布包和项目源码**。这两项会删除整个目录及其子目录。只有目录标记和结构通过校验才可选，源码还需额外勾选。确认框会列出所选路径。
4. **点击确认清理**。如果 Windows 无法安排临时清理器在重启后删除，程序会给出对应的临时目录。

![V1.6.2 完整卸载器](docs/assets/v1.6.2-uninstaller-light.png)

## 兼容性与限制

- Windows 10/11 x64，.NET Framework 4.8；
- 支持腾讯签名的 `QQ.exe`、微信旧版 `WeChat.exe`、微信 4.x `Weixin.exe` 和企业微信 `WXWork.exe`；
- 当前真机基线：QQ `9.9.35.52892` 双实例启动、微信 `4.1.15.6`、企业微信 `5.0.11.6018`、Windows 11 x64；QQ 实测未使用账号登录，不等于所有版本、账号都可多开；
- 常规最小尺寸 901×513。可用空间更小时按比例缩放，跨屏实际效果受 Windows DPI 与工作区影响。
- 不以客户端小版本号作为白名单，但腾讯调整锁机制、签名或组织策略后仍可能需要适配；
- 项目使用 WPF / .NET Framework 4.8，不需要 WinUI 3、Tauri、Python 或浏览器运行时。

## 从源码构建

需要 Visual Studio 2019 或更高版本、.NET Framework 4.8 Developer Pack、MSBuild，以及 Windows 10/11 x64。
项目没有第三方运行时包或 NuGet UI 依赖。

```powershell
MSBuild .\duokai.sln /restore /t:Rebuild /p:Configuration=Release
.\tests\bin\Release\net48\WechatDuokai.Tests.exe
PowerShell -ExecutionPolicy Bypass -File .\build-release.ps1 -Version 1.6.2
```

产物位于 `artifacts\V1.6.2`。构建脚本会重新编译、执行测试、分别打包 setup/cleanup、生成绿色版、
发布清单、静态更新清单和 SHA-256。GitHub Actions 会在全新的 Windows Server 2022 环境重复构建，
复核哈希并生成、验证 SPDX 2.2 SBOM。

<details>
<summary><strong>查看项目架构</strong></summary>

```text
主界面 MainWindow
├─ 比例缩放画布                   901×513 基准；统一缩放并按比例填满窗口
├─ 主界面 / 常规 / 托盘与补开 / 主题 / 介绍   同窗切换；三客户端实时计数、主题预览、说明、更新与下载进度
├─ 统一主题弹窗 / 路径选择器     安装、卸载、确认与自选官方程序共用默认、万圣节、圣诞节、元旦、春节的日夜外观
├─ ApplicationLocator             注册表、运行进程、官方常见目录与用户自选路径
├─ ClientExecutableValidator      文件名、产品信息和腾讯签名验证
├─ InstanceManager                根实例统计、增量启动和分端全部退出编排
│  ├─ IProcessEnvironment         进程枚举、父子关系、启动、等待与精确退出边界
│  ├─ IWeComLaunchPolicy          落盘事务、异常恢复、外部冲突检测和条件恢复
│  └─ WindowsHandleUnlocker       只处理微信/企微已知单实例锁；QQ 直接启动
├─ ApplicationStorage             约束所有持久数据位于程序目录 data
├─ DiagnosticReportService        只写本地诊断报告
├─ ReleaseUpdateChecker           静态清单优先、严格 URL/大小和可选 GitHub digest
├─ UpdateCheckSchedule            缓存、错峰、退避和 Retry-After
├─ AutomaticUpdateCoordinator     长时间运行的到期检查与开关/并发控制
├─ ApplicationUpdateService       自动准备、验证缓存复用、多重校验、事务更新和安装器交接
└─ WindowsStartupIntegration      当前用户启动项、副本归属、确认式切换和精确清理

发布程序
├─ setup                           安装、覆盖、断点重试、安装版/绿色版事务更新和失败回滚
├─ cleanup                         按副本选择清理范围，核对程序与关联项
├─ build-release.ps1               重编译、测试、组包、清单和哈希
└─ GitHub Actions                  干净 Windows 重建、哈希复核和 SPDX SBOM
```

</details>

## 反馈与贡献

- 功能建议、兼容性问题和缺陷请通过 [Issues 表单](https://github.com/PascalePaF/wechat-wecom-duokai/issues/new/choose) 提交；
- 报告问题时建议提供 Windows 版本、QQ/微信/企业微信版本、复现步骤和实际提示；
- 诊断报告分享前请自行检查并遮盖本地路径、账号、聊天、联系人和组织资料；
- 欢迎提交 Pull Request。涉及进程、注册表、更新或删除边界的修改，应同时补充自动化测试和安全说明。

## 项目来源与许可证

- 上游项目：[CN-Root/wechat-wecom-duokai](https://github.com/CN-Root/wechat-wecom-duokai)
- 当前项目：[PascalePaF/wechat-wecom-duokai](https://github.com/PascalePaF/wechat-wecom-duokai)
- 完整版本历史：[CHANGELOG.md](CHANGELOG.md)
- 许可证：[Apache License 2.0](LICENSE)

项目继承上游许可证与版权声明。原作者及历次贡献者的署名予以保留。
