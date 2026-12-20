# Pocket DeskPet

我老是感觉电脑左下角这里太空旷了，所以做了个小桌宠 🤤

[下载 Windows 版](https://github.com/God2Usopp/pocket-deskpet/releases/latest/download/PocketDeskPet.exe) · [更新与校验](https://github.com/God2Usopp/pocket-deskpet/releases/latest) · [自定义角色](docs/skins.md)

Windows 10 / 11 · .NET Framework 4.8 · C# / WinForms · MIT

**公开版不含演示中的游戏角色、壁纸和图标。** 直接运行会看到一个可拖动的圆形工具按钮。双击打开工具箱。想让自己的角色坐在任务栏上，在程序旁建一个 assets 文件夹，放入透明的 Sit.png（3:4 坐姿）和 Sleep.png（2:1 睡姿）并重启。

## 怎么用

| 操作 | 用途 |
| --- | --- |
| 双击 | 打开工具箱，可启动微信、X 首页、GitHub 首页 |
| Ctrl + Alt + T | 打开翻译框，粘贴后按回车，在浏览器里翻译成简体中文 |
| 拖入素材 | 图片、视频和音频会复制到系统图片目录的 PocketDeskPet 素材箱，保留原件，同名自动编号 |
| 左键拖动或单击 | 搬家或摸头。装上角色后可以晃腿、眨眼和打盹 |
| 中键 | 打开微信，支持常见安装位置或已运行的客户端 |
| 右键或托盘菜单 | 调整大小、回到任务栏、常显 CPU 和内存、开关额度监测、隐藏和退出 |

鼠标静止约 3 分钟后自动打盹。全屏时默认隐藏。应用免安装，未做数字签名，不设置开机启动。

## Codex 额度与隐私

- 通过本机已登录的 Codex [App Server](https://developers.openai.com/codex/app-server/) 的 account/rateLimits/read 读取账户额度。显示剩余百分比和本地重置时间，通常为 5 小时和每周。默认每 5 分钟更新，可手动刷新。任一窗口剩余不超过 10% 时提醒。
- 右键取消「监测 Codex 额度」可暂停本次运行的查询。没有 Codex 也能使用其他功能。查询失败时显示错误或将旧值标为过期。
- 使用本机安装目录或 PATH 中的 codex.exe，以标准输入输出通信。桌宠不读取令牌文件，不发起模型对话，不保存额度历史。请使用可信的 Codex 安装。
- 翻译确认后，原文会通过网址交给 Google 翻译，可能进入浏览器历史。请勿输入敏感信息。桌宠不会后台读取剪贴板。

## 从源码构建

在 Windows 下双击 build.cmd，输出为 bin/PocketDeskPet.exe。无需 NuGet 包。要生成内嵌素材的单文件版，先在仓库根目录的 assets 中放好两张图片，可选放入 App.ico，再运行脚本。内嵌资源优先于外置资源。

在 bin 目录用 PowerShell 运行以下命令，检查窗口、素材复制、翻译链接和模拟额度解析。测试会写入样例文件和预览图。

~~~powershell
Start-Process .\PocketDeskPet.exe -ArgumentList '--check' -Wait -PassThru
~~~

参数 --check-quota 会向本机 Codex 请求实际额度并将结果写入当前目录，请勿分享诊断文件。参数 --panel 可直接打开工具箱。

仓库代码采用 [MIT](LICENSE) 许可。自行添加的图片与第三方角色权利不包含在授权中。请只分发你有权分享的素材。
