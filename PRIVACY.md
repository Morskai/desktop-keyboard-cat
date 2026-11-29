# 隐私说明 · Privacy

[中文使用说明](README.md) · [English guide](README.en.md)

## 中文

**键盘猫只在你的电脑上处理键鼠输入。** 当你在其他窗口打字时，它也能收到按键的按下与松开事件，用来决定哪只爪子落下。程序在内存里短暂保留按下的键、鼠标按钮状态和打字速度，并查看指针位置及最近有无操作，以便让猫看向你、伸爪或打瞌睡。程序不保存打字历史，也不读取正在使用的应用中的文字。它没有账号、遥测或网络上传功能。

**键名可能出现在屏幕上。** 首次运行时气泡默认开启，在普通密码框里打字时，旁人或观看屏幕共享的人也可能看到你按的键。右键托盘里的猫，取消「显示按键名称」即可隐藏气泡。猫爪仍会指向键位。选择「退出」可停止动画和输入监听。

**电脑里会留下什么？** 所选猫咪、窗口位置、大小和气泡开关保存在 `%LOCALAPPDATA%\桌面键盘猫\window.txt`。如果你勾选「开机启动」，程序会在当前 Windows 账户的启动项中写入 EXE 路径，让猫在下次登录时出现。取消勾选即可移除这条启动项。

要清理键盘猫自己的设置，先取消「开机启动」，选择「退出」，再删除 EXE 和上述设置文件。保留 EXE、只删除设置文件，下次打开就会恢复默认猫咪、位置、大小和气泡选项。

## English

**Keyboard and mouse input stays on your PC.** While the cat is running, it receives key presses and releases even when you type in another window. It briefly keeps track of held keys, mouse buttons and typing speed in memory. Cursor position and recent input activity help it decide where to look, when to reach for the mouse and when to fall asleep. It keeps no typing history and does not read text from your other apps. There are no accounts, analytics or network uploads.

**Key names can appear on screen.** Labels start out enabled. Someone nearby or watching your screen share may see which keys you press, even in an ordinary password box. To hide labels, right-click the tray icon and uncheck **显示按键名称**. The paws will still point at the keys. Choose **退出** (Exit) to stop the animation and input monitoring.

**What stays on disk?** The cat saves the selected cat, window position, size and label setting in `%LOCALAPPDATA%\桌面键盘猫\window.txt`. If you enable **开机启动** (Start at sign-in), it also saves the EXE path in your Windows account's startup entries. Uncheck the option to remove the entry.

To remove the app and its settings, turn off **开机启动**, exit, then delete the EXE and the settings file above. To reset the cat selection, position, size and labels, keep the EXE and delete the settings file while the app is closed.
