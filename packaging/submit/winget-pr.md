# winget 提交（8.9.10）

本机没有 git，下面这步需要你在有 git 的机器上做，五分钟：

1. fork \microsoft/winget-pkgs\，clone 到本地；
2. 把 \packaging/submit/winget/manifests/w/wj5666619/SAMModern/8.9.10\ 整个目录复制到仓库的同名路径
   （\manifests/w/wj5666619/SAMModern/8.9.10\）；
3. 本地校验：
   \\\
   winget validate --manifest manifests/w/wj5666619/SAMModern/8.9.10
   winget install --manifest manifests/w/wj5666619/SAMModern/8.9.10
   \\\
4. 提交并开 PR，标题：\New package: wj5666619.SAMModern version 8.9.10\

PR 正文可直接用：

> Adds **Steam Achievement Manager Modern** (SAM-Modern), a .NET 10 rebuild of the
> well-known gibbed/SteamAchievementManager.
>
> - Publisher: wj5666619, license zlib (same as upstream), open source on GitHub
> - Portable zip, single \SAM.exe\ (x86, so it can load Steam's 32-bit API)
> - InstallerType: zip + NestedInstallerType: portable, alias \sam\
> - Homepage: https://github.com/wj5666619/steam-achievement-manager-modern
> - Release asset: https://github.com/wj5666619/steam-achievement-manager-modern/releases/download/v8.9.10/SAM-Modern-8.9.10-win-x86.zip
> - SHA256: \$(442ce4a13a26a46ba0ce05e71cf88f765afdbbf389dfbf9ce80e8fcccbacb8da.ToUpperInvariant())\, size: 41249524 bytes
>
> \winget validate\ passes locally; install tested on Windows 11 24H2.
