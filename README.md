<div align="center">

<img src="preview/app-icon.png" width="92" alt="ScreenshotBasket Icon" />

# ScreenshotBasket · 截图收集篮

**Windows 极简悬浮截图工具 · 支持「单图即截即贴」与「多图连续收集」双模式切换**

*A lightweight, zero-dependency Windows floating screenshot basket with Single (instant copy) & Multi (batch paste) modes.*

<p>
  <a href="https://github.com/chidorishinohara-dot/screenshot-basket/releases/latest">
    <img src="https://img.shields.io/github/v/release/chidorishinohara-dot/screenshot-basket?include_prereleases&style=flat-square&color=0071E3" alt="Latest Release" />
  </a>
  <img src="https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011-1D1D1F?style=flat-square" alt="Platform Windows" />
  <img src="https://img.shields.io/badge/.NET%20Framework-4.x%20Zero%20Deps-512BD4?style=flat-square" alt=".NET Framework 4.x" />
  <a href="LICENSE">
    <img src="https://img.shields.io/badge/License-MIT-success?style=flat-square" alt="MIT License" />
  </a>
</p>

<p>
  <a href="#-下载与验证">下载使用</a> ·
  <a href="#-界面预览与双模式">界面预览</a> ·
  <a href="#-隐私与自动清理">隐私与清理</a> ·
  <a href="#-从源码构建">从源码构建</a>
</p>

</div>

---

## ✨ 核心体验

日常截图通常有两种截然不同的节奏：**有时只想快速截一张立刻贴走，有时需要跨多个网页连截几张一起发给 AI（如 ChatGPT 桌面端）**。截图收集篮用同一个克制的小浮条承接这两种工作流：

- **单图模式（即截即贴，不堆积）**
  - 框选松开后**立即自动复制为纯内存图片**，直接 `Ctrl+V` 粘贴到微信、ChatGPT、文档或浏览器。
  - 下一次截到新图时**自动替换清除上一张**，无需手动清空；中途按 `Esc` / 右键取消时保留上一张，不误清。
  - 遇其他软件短暂占用剪贴板时自动保留图片，点「重试复制」即可恢复。
- **多图模式（连续收集，一次带走）**
  - 跨页面、跨窗口连续框选多张，点击「复制全部」后切到目标应用一次 `Ctrl+V` 粘贴多个独立图片附件。
  - 复制成功后，下一次截图自动开启新组；支持「拼成一张复制」「继续补充最近一组」「重新复制最近一组」。
- **零负担切换与防错设计**
  - 浮条左侧 `[ 单图 | 多图 ]` 一键切换并记忆上次模式；全屏框选遮罩同步切换配色与提示，避免忘切模式。
  - **后悔药**：单图刚截完 1 张想补截更多，切回「多图」自动保留它作为第 1 张；多图有未复制图片时切到「单图」也不会静默丢图。
- **轻量、原生、零残留**
  - 单文件绿色运行（约 53 KB），仅依赖 Windows 自带 `.NET Framework 4.x`，无开机自启、不联网、不建永久图库。

---

## 🖼 界面预览与双模式

<table>
  <tr>
    <td align="center" width="50%">
      <strong>单图模式（深空黑主按钮）</strong><br/>
      <sub>框选松开即自动复制 · 下次截图自动替换</sub><br/><br/>
      <img src="preview/compact-single.png" alt="单图模式浮条" width="380" />
    </td>
    <td align="center" width="50%">
      <strong>多图模式（Apple 蓝主按钮）</strong><br/>
      <sub>连续框选多张 · 一次复制全部独立附件</sub><br/><br/>
      <img src="preview/compact.png" alt="多图模式浮条" width="380" />
    </td>
  </tr>
</table>

<details>
<summary>展开卡片管理预览（点击查看排序、删图与大图查看界面）</summary>
<br/>
<div align="center">
  <img src="preview/expanded.png" alt="展开预览卡片" width="410" />
</div>
</details>

---

## 📥 下载与验证

前往 **[Releases 页面](https://github.com/chidorishinohara-dot/screenshot-basket/releases/latest)** 下载最新的 `ScreenshotBasket.exe`，放到任意文件夹双击即可运行（无需安装）。

### 常用小贴士
- **设置全局截图快捷键**：「··· → 截图快捷键」，支持 `F1`、`PrtSc` 等单键或 `Ctrl` / `Alt` 组合键（两种模式通用），默认只用鼠标点击浮条，避免强占系统或浏览器热键。
- **找回隐藏的浮条**：按 `Alt+Shift+B`，或双击任务栏右下角托盘图标。

### 校验与 SmartScreen 说明
由于个人开源小工具未购买商业代码签名证书，首次运行 Windows SmartScreen 可能会弹出“Windows 已保护你的电脑”提示，点击 **「更多信息」 → 「仍要运行」** 即可（也可直接在下方自行从源码编译）。

可在 PowerShell 中核对下载文件的 SHA-256 校验值：

```powershell
Get-FileHash -Path ".\ScreenshotBasket.exe" -Algorithm SHA256
```

| 文件 | SHA-256 校验值（`v1.0.0`） |
| --- | --- |
| `ScreenshotBasket.exe` | `B1D8160AF8F86A8BBB9D1369BB10EB47A5BB4BDED3389022650D8DCD8B82B4DA` |

---

## 🔒 隐私与自动清理

程序**不联网、不上传、不记录历史图库**，写入剪贴板时主动声明排除 Windows 剪贴板历史与云同步标记（`CanIncludeInClipboardHistory = 0`、`CanUploadToCloudClipboard = 0`）。

| 阶段 | 数据位置 | 自动清理规则 |
| --- | --- | --- |
| 单图模式复制 / 拼图复制 | 纯内存剪贴板（`Bitmap` + `PNG`） | **不落盘**；20 分钟后自动清理（仅当剪贴板仍归属本工具时） |
| 多图模式收集（未复制） | 仅运行进程内存 | 最多 20 张 / 128 MiB；清空或退出即释放 |
| 多图模式「复制全部」 | `%TEMP%\ScreenshotBasket` 临时 PNG | 传入 `CF_HDROP` 文件剪贴板；20 分钟后连同内存重试副本自动清理 |
| 手动清空 / 正常退出 | — | 仅清理仍归属本工具的剪贴板与临时文件，不影响后来复制的其他内容 |
| 异常退出残留 | — | 下次启动自动扫描并清理遗留的失效会话目录 |

偏好配置仅在程序同级目录保存两个极小文本文件（不含任何图片）：
- `capture-shortcut.txt`：快捷键配置
- `capture-mode.txt`：上次使用的模式（`single` / `multi`）

---

## 🛠 从源码构建

无需安装 Visual Studio 或任何第三方 NuGet 包，Windows 10 / 11 自带的 `.NET Framework 4.x` 编译器即可直接编译并运行全部 **84 项自动化检查**：

```powershell
git clone https://github.com/chidorishinohara-dot/screenshot-basket.git
cd screenshot-basket
.\build.ps1 -Test
```

- 编译输出：`candidate\ScreenshotBasket.exe`
- 渲染 200% DPI 预览：`.\candidate\BasketTests.exe --render preview`
- 真实系统剪贴板合约测试（仅在当前剪贴板为空时执行）：`.\candidate\BasketTests.exe --clipboard`

---

## 📄 开源协议

基于 [MIT License](LICENSE) 开源。
