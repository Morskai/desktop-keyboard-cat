# Desktop Keyboard Cat

[简体中文](README.md)

Choose a cat to sit on your Windows desktop with its own keyboard and mouse. Type in another window and its paws tap along. Press Space and it reaches over with its left hind foot.

![Six desktop cats typing, pressing Space, using the mouse and falling asleep](assets/preview.gif)

## Run the cat

1. Open the [latest release](https://github.com/Morskai/desktop-keyboard-cat/releases/latest). Under **Assets**, download `desktop-keyboard-cat.exe`.
2. Double-click the file. On the first run, look in the lower-right corner of your desktop. Open Notepad and type a few letters to see the cat move.
3. To quit, right-click the cat icon by the Windows clock and choose **退出** (Exit).

The app is a single file for Windows 10 (version 1607 or later) and Windows 11. It uses the .NET Framework included with those systems. The current executable is unsigned. A Windows 11 PC with Smart App Control enabled may block it when Windows cannot verify its publisher.

## Try these moves

- Hold **S**, then hold **O** too. Each front paw presses its own key. The tiny keyboard faces the cat, so its left and right are reversed from yours.
- Move your mouse. The cat reaches for its mouse with its right paw, on the left side of the screen. Left and right clicks light up the matching buttons. When the mouse has been still for three seconds and its buttons are released, the paw comes back.
- Type quickly for about three seconds and watch the cat narrow its eyes and swish its tail. After a minute without keyboard or mouse activity, it nods off and three Zs drift diagonally upward, one after another. A key press, mouse movement, click or scroll wakes it.

## Move it or change its settings

Drag the cat to move it, or tap its head to make it blink. Right-click the cat or the tray icon by the clock to open the menu. If you opened it on the cat, press Esc to return to the window you were typing in. The menu labels are in Chinese.

| Menu item | What it does |
| --- | --- |
| 切换猫咪 | Switches between Black Cat, Ragdoll, White Cat, Calico, Siamese and Sphynx. All six share the same moves. Your choice is saved for the next launch. |
| 大小 | Sets the size to 50%, 60%, 75%, 100% or 125%. |
| 显示按键名称 | Shows the name of a pressed key above the cat's keyboard. Turn this off to hide the labels. |
| 鼠标穿透 | Lets clicks pass through the cat to the window underneath. Use the tray icon to turn it off again. |
| 开机启动 | Starts the cat the next time you sign in to your Windows account. |
| 回到屏幕右下角 | Brings the cat back to the bottom-right corner. |

**Key labels are on at first.** They can show what you press even in a password box or during a screen share. Hiding labels still leaves the paw movements visible. The app handles input on your PC and keeps no typing history. [Privacy details](PRIVACY.md)

## Build it yourself

On Windows, open PowerShell in the folder containing `build.ps1` and run:

```powershell
.\build.ps1
```

This uses the system's .NET Framework C# compiler and produces `桌面键盘猫.exe` in the same folder. If you're running that copy, exit it from the tray before rebuilding.

## Contribute

To report a problem or suggest a change, see the [contribution guide](CONTRIBUTING.md). See the [MIT license](LICENSE) and [code signing policy](SIGNING.md).
