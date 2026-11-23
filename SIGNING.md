# 代码签名政策 · Code signing policy

当前发布的 EXE 没有数字签名。GitHub Actions 会从发布标签对应的源码编译 EXE，并在同一个 Release 提供 SHA-256 校验值。校验值用来比对文件内容；Windows 的发布者身份验证需要单独的代码签名。目前没有 SignPath Foundation 签名或背书。

The current EXE is unsigned. GitHub Actions builds each release from its tagged source and publishes a SHA-256 checksum alongside the download. The checksum lets you compare file contents. A trusted code signature would separately verify the publisher's identity. This project currently has no SignPath Foundation signing or endorsement.

[隐私说明 · Privacy](PRIVACY.md)
