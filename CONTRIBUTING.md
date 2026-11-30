# 一起改进键盘猫 · Contributing

## 中文

发现问题？请在 Issues 里写下 Windows 版本、键盘猫版本、你做了什么、原本以为会发生什么，以及实际看到了什么。提供截图前，请遮住个人信息。请不要附上密码或真实打字记录。

想改代码？把仓库复制到自己的 GitHub 账号（Fork），在新分支修改。在 Windows 上运行 `.\build.ps1`，打开生成的 `桌面键盘猫.exe`，亲自试一下改动，再提交 Pull Request。调整动画时，一张小动图能帮助大家看懂区别。只提交你有权按 MIT 分享的代码和素材。

五只新猫的画稿在 `assets/coats/`，每只一份 SVG。编辑时保留图层名和 `data-*` 属性。绘制器支持绝对坐标的 M、L、C、Z 路径命令、纯色和纵向双色渐变。花纹放在对应的腿、尾巴或头部图层中，动作时就会跟着走。布偶的脸部白斑和胸毛分别放在 `blaze` 和 `ruff`，暹罗的深色脸斑放在 `mask`。有胡须的猫使用 `whiskers` 图层，从脸颊向外绘制，先画画面左侧三根，再画右侧三根。

三花的 `underarm` 图层连接前腿白毛和身体侧面的黑斑。第一条曲线从前腿画向身体，前两个点跟随前腿，后两个点跟随躯干。用两条直线分别接回身体和前腿内部，再闭合路径。

斯芬克斯用 `nose` 画鼻尖，用 `cheeks` 画两侧颊纹。项圈放在 `collar`，两只手圈共用 `wristCuff`。调整 `data-cuff-distance` 可以改变手圈到爪尖的距离。构建脚本会把画稿装进 EXE。

## English

To report a bug, open an issue with your Windows version, the cat's release version, the steps you took, and what you expected and saw. Hide personal details in screenshots. Leave passwords and real typing histories out of reports.

To contribute a change, fork the repository, create a branch, and run `.\build.ps1` on Windows. Open the resulting `桌面键盘猫.exe` and try your change before opening a pull request. For animation changes, a short clip helps reviewers see the difference. Share only code and assets you can contribute under the MIT license.

Each of the five alternate cats has an editable SVG in `assets/coats/`. Keep the layer names and the `data-*` attributes. The renderer supports absolute M, L, C and Z path commands, solid fills and two-stop vertical gradients. Put markings on the leg, tail or head layer they should move with. The Ragdoll's white face marking and chest fur use `blaze` and `ruff`. The Siamese's dark face marking uses `mask`. For cats with a `whiskers` layer, draw each whisker outward from the cheek, with the three on the viewer's left first.

The Calico's `underarm` layer joins the white foreleg to the dark flank. Draw its first curve from the foreleg toward the body. Its first two points follow the foreleg and its last two follow the torso. Finish with a line into the body and another into the foreleg, then close the path.

The Sphynx uses `nose` for the nose tip and `cheeks` for the two cheek creases. Its necklace uses `collar`, and both wristbands use the same `wristCuff` drawing. Adjust `data-cuff-distance` to move the bands closer to or farther from the paws. The build embeds the drawings in the EXE.
