<h1 align="center">Codex 安装与导入助手</h1>

<p align="center"><strong>Windows 10 / 11</strong>　·　单文件运行　·　中文界面　·　v2.0.0</p>

<p align="center">
  <a href="https://github.com/nguyetlz8agieng8133-debug/codex-importer-windows/releases/latest">下载最新版</a>　·　
  <a href="#界面预览">界面预览</a>　·　
  <a href="#常见问题">常见问题</a>　·　
  <a href="#从源码构建">从源码构建</a>
</p>

换一台 Windows 电脑时，用一个窗口完成三件事：从微软商店安装含 Codex 的桌面应用、导入本人已有的登录文件、检查本机识别到的账号。

助手会显示文件将保存在哪里。你可以先检查格式，再决定是否写入。已有登录文件时，确认替换后会在原目录保留备份。

> [!IMPORTANT]
> 本项目由第三方独立开发，与 OpenAI 无隶属关系。仅限在自己的受信任设备之间迁移本人账号。**文件已保存不代表在线登录成功**，桌面版仍可能要求你单独授权。

## 下载与运行

打开 [Releases](https://github.com/nguyetlz8agieng8133-debug/codex-importer-windows/releases/latest)，在最新版的 **Assets** 中选择一个文件。

| 文件 | 适合谁 |
| --- | --- |
| [`CodexImporter.exe`](https://github.com/nguyetlz8agieng8133-debug/codex-importer-windows/releases/download/v2.0.0/CodexImporter.exe) | 只想使用助手的用户。下载后双击运行 |
| [`CodexImporter-Windows.zip`](https://github.com/nguyetlz8agieng8133-debug/codex-importer-windows/releases/download/v2.0.0/CodexImporter-Windows.zip) | 需要中文说明、程序和配套源码的用户。先解压再运行 |
| [`SHA256SUMS.txt`](https://github.com/nguyetlz8agieng8133-debug/codex-importer-windows/releases/download/v2.0.0/SHA256SUMS.txt) | 希望核对下载文件完整性的用户 |

助手本身无需安装，依赖 Windows 的 .NET Framework。程序未签名，Windows 可能提示发布者未知。可以先审阅源码并自行编译。若从 GitHub 的 **Code → Download ZIP** 下载，拿到的是源码。

## 界面预览

| ① 安装桌面版 | ② 核对并导入 | ③ 检查本机账号 |
| :---: | :---: | :---: |
| [![尚未安装桌面版时的一键安装界面](docs/images/install.png)](docs/images/install.png) | [![粘贴后通过格式检查，等待确认导入](docs/images/preview.png)](docs/images/preview.png) | [![本机识别到演示账号，邮箱已打码](docs/images/status.png)](docs/images/status.png) |

点击任意截图可查看大图。截图由 v2.0 的实际窗口使用模拟安装状态、演示路径和虚构账号渲染。

## 在新电脑上使用

1. **安装桌面版。** 点击「一键安装」，助手通过 WinGet 从 [Microsoft Store](https://apps.microsoft.com/detail/9PLM9XGG6VKS) 安装 OpenAI 的 ChatGPT 桌面版，其中包含 Codex。点击即同意商店源和应用许可条款。检测到已安装时可跳过。
2. **选择登录文件。** 完全退出 Codex，选择或拖入本人导出的单账号官方 `auth.json`。也可以复制文件或完整的 JSON 文本，在窗口内按 <kbd>Ctrl</kbd> + <kbd>V</kbd>。请优先用文件，避免敏感文本留在剪贴板历史中。
3. **核对保存位置。** 默认写入 `%USERPROFILE%\.codex\auth.json`。如已设置 `CODEX_HOME`，请检查窗口显示的目标目录。点击「确认导入」后，助手会按需创建目录。
4. **确认账号。** 点击「打开 Codex」，在桌面应用的个人菜单确认账号。若客户端要求授权，请按官方流程完成登录。

## 登录文件与状态报告有什么区别？

| | 登录文件 | 状态报告 |
| --- | --- | --- |
| 用途 | 在本人设备上迁移已有登录信息 | 核对安装与账号识别结果 |
| 来源 | 本人已有的官方格式 `auth.json` | 助手底部的「导出状态」 |
| 包含内容 | 敏感登录凭据 | 客户端版本、本地登录方式、打码邮箱、套餐等可用字段 |
| 能否导入 | 支持符合要求的单账号文件 | 不能，报告不包含登录令牌 |

「刷新」和「导出状态」会调用桌面版附带的 Codex。报告中的 `recognized_locally` 表示本机能识别登录方式，`signed_out` 表示本机报告未登录，`unknown` 表示暂时无法确认。报告不验证在线会话或剩余额度。

## 常见问题

**一键安装没有完成怎么办？**

找不到 WinGet 或无法启动它时，助手会尝试打开微软商店。如果出现错误码，也可以点「微软商店」手动安装，再回到助手点「重新检测」。受企业策略限制的电脑请联系管理员。

**为什么文件被拒绝？**

请确认文件为单个账号的官方格式，使用 UTF-8 编码且不超过 1 MB。账号列表、打码预览、状态报告、API 密钥文件和不完整的 JSON 都不适用。目标目录应位于本机固定磁盘，不能是链接目录或磁盘根目录。

**原来的文件会丢失吗？**

已有文件时默认不覆盖。确认替换后，原文件保存在同一文件夹，名称以 `auth.previous-` 开头，扩展名为 `.bak`。备份与原件同样敏感。

**导入后为什么仍要求登录？**

客户端可能使用系统凭据存储，或者原会话已经失效。请按应用提示授权。不要在多台电脑上长期并行使用同一份登录缓存。详见 [Codex 认证说明](https://developers.openai.com/codex/auth/) 和 [缓存刷新注意事项](https://learn.chatgpt.com/docs/auth/ci-cd-auth)。

> [!WARNING]
> 不要把登录文件、备份、令牌或带有个人信息的截图上传到 GitHub 或发到 Issue。助手只在你主动粘贴时读取剪贴板，不会清理系统历史。导入过程在本机完成，下载安装需要联网，查询账号时 Codex 可能按照自身配置访问服务。

## 从源码构建

在带有 .NET Framework C# 编译器的 Windows 环境中，从仓库根目录运行以下命令。

```powershell
.\src\build.cmd
.\tests\run.cmd
```

生成的程序位于 `src\CodexImporter.exe`。测试使用独立临时目录和模拟数据，覆盖导入、备份、报告脱敏、界面缩放和安装分支。测试不会真的安装桌面应用，也不验证真实账号。

| 代码 | 职责 |
| --- | --- |
| [App.cs](src/App.cs) | WinForms 窗口、文件选择、粘贴和操作提示 |
| [Desktop.cs](src/Desktop.cs) | 检测应用包、调用 WinGet、打开桌面应用 |
| [Import.cs](src/Import.cs) | 校验文件、备份并写入本地目录 |
| [Account.cs](src/Account.cs) | 查询本机账号，按规定字段生成脱敏报告 |

[查看版本记录](CHANGELOG.md) · [安全与隐私说明](SECURITY.md) · [Windows 官方安装说明](https://developers.openai.com/codex/app/windows/)
