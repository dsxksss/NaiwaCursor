[![奶蛙指针 · 点击观看 43 秒介绍短片](docs/cover.png)](https://dsxksss.github.io/NaiwaCursor/#squad)

# 奶蛙指针

鼠标跑，奶蛙追。鼠标停，它可能笑倒在地，也可能委屈掉泪。滚一下滚轮，它还会翻个跟头。

**[下载 Windows x64 单文件](https://github.com/dsxksss/NaiwaCursor/releases/download/v1.0.11/NaiwaCursor.exe)** · [看 43 秒介绍短片](https://dsxksss.github.io/NaiwaCursor/#squad) · [网页试玩](https://dsxksss.github.io/NaiwaCursor/) · [下载高清 MP4](https://github.com/dsxksss/NaiwaCursor/releases/download/v1.0.11/Naiwa-Intro.mp4)

这次奶蛙学会了憋笑。点鼠标时，它会朝点击的位置拍一下。想看怎么调跟随速度、换指针颜色，或在圆盘里让它招手，可以从短片的第 26 秒看起。

## 开始使用

1. 将 `NaiwaCursor.exe` 存到常用目录，双击运行。在任务栏右下角找奶蛙图标，必要时点开隐藏图标。
2. **右键**打开圆盘菜单，**左键**临时隐藏或恢复奶蛙。按住 Shift 再右键可打开标准菜单。
3. 点击圆心的 **角色商店** 或按 `S`。当前只内置奶蛙，商店离线展示使用状态，暂无其他角色。按 `Esc` 返回圆盘。
4. 要关闭程序，选择 **管理 → 退出**。开启过自启的用户可以先在 **开机** 中关闭自启。

> 如果正在用旧版「奶娃指针」或同系列其他指针，先关闭旧版自启并从托盘退出，再运行新版。新版首次启动可沿用旧版奶娃的偏好，后续保存到 `%LOCALAPPDATA%\奶蛙指针\settings.ini`，不会替你迁移旧的启动快捷方式。

## 在圆盘里能做什么

| 想做的事 | 操作 |
| --- | --- |
| 跟得紧一点 | 在「速度」选 0.7×、1×、1.3×、1.6× 或 1.8×，在「跟随」里切换追赶方式 |
| 调整大小 | 选 48、72、96 或 128 像素 |
| 看它表演 | 在「表演」点委屈、大笑、打滚等动作，在圆心看预览，点同一动作可以重播 |
| 换颜色 | 在「跟随」打开自绘指针或点击反馈，再分别调整颜色 |
| 控制互动 | 在「互动」调整滚轮、晃动、窗口互动和开关音效 |
| 登录后自动启动 | 把程序放在固定目录后，打开「开机 → 自启」 |

输入或划选文字时，奶蛙会尝试走到旁边。能否识别选区取决于应用提供的光标和辅助功能信息。

[分章节查看菜单操作](https://dsxksss.github.io/NaiwaCursor/#dial) · [版本说明与校验值](https://github.com/dsxksss/NaiwaCursor/releases/tag/v1.0.11)

## 本地构建与验证

在 64 位 Windows 下进入仓库根目录。脚本使用系统 .NET Framework 4.x 的 C# 编译器、Windows Forms 和 UI Automation。

```powershell
powershell.exe -NoProfile -File .\src\build.ps1
powershell.exe -NoProfile -File .\tests\test.ps1
```

程序生成于 `build\奶蛙指针.exe`。离屏测试会检查角色动作、圆盘菜单、商店进出和旧设置兼容性，并把菜单截图写到 `build\tests`。

网页在 `docs/` 目录。可以直接打开 `docs/index.html`，或从该目录启动静态文件服务器。网页使用角色模型导出的透明动画图集，菜单展示采用程序离屏渲染，桌面程序实时计算角色动作。短片里的笑声是视频配音。

## 许可

源码采用 [MIT 许可证](LICENSE)。本项目是独立制作的桌面小工具，与游戏厂商无关联。
