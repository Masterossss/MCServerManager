# MCServerManager

[**下载 Windows x64 版 · v1.0.0**](https://github.com/Masterossss/MCServerManager/releases/download/v1.0.0/MCServerManager-v1.0.0-Windows-x64.zip)　[发布说明与校验值](https://github.com/Masterossss/MCServerManager/releases/tag/v1.0.0)

完整解压 ZIP 后运行 `MCServerManager.exe`。使用发布版无需安装开发工具或自行编译。

**运行环境**　Windows x64，.NET Framework 4.8 或更高版本，与所选服务端匹配的 Java。

在 Windows 上导入 Minecraft Java 版服务端、管理多个实例并切换开服世界。

A Windows launcher for Minecraft Java servers. Import a server pack, choose a world and run one instance at a time over Wi-Fi or Radmin VPN.

## 从源码构建与开服

1. 从源码编译时，在 Windows x64 安装 .NET Framework 4.8、.NET 10 SDK 和与整合包匹配的 Java。在仓库根目录执行 PowerShell 命令 .\build.ps1。
2. 运行 bin\MCServerManager.exe，进入「实例管理」，从可信的服务端文件夹、ZIP 或 Modrinth 整合包导入新实例。核对 Java 路径、游戏版本和加载器。
3. 阅读游戏 EULA，选择世界和网络。等服务端就绪后再邀请同一网络的玩家。结束时选择「安全停服」，等写盘完成。

仓库不含服务端、世界、模组或名单。内置宝可梦入口为已有 server 目录保留，依赖 launch.args 和本地 Java 21。全新安装请先导入自己的实例。离线模式无法验证昵称，只适合可信私网，请勿开放公网端口。变更模组或版本前先备份。

[整合包与存档操作](使用说明.txt)
