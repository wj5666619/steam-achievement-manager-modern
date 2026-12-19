# winget 提交（8.11.0）

本机没有 git，下面这步需要你在有 git 的机器上做，五分钟：

1. fork \microsoft/winget-pkgs\，clone 到本地；
2. 把 \packaging/submit/winget/manifests/w/wj5666619/SAMModern/8.11.0\ 整个目录复制到仓库的同名路径
   （\manifests/w/wj5666619/SAMModern/8.11.0\）；
3. 本地校验：
   \\\
   winget validate --manifest manifests/w/wj5666619/SAMModern/8.11.0
   winget install --manifest manifests/w/wj5666619/SAMModern/8.11.0
   \\\
4. 提交并开 PR，标题：\New package: wj5666619.SAMModern version 8.11.0\

PR 正文可直接用：

> Adds **Steam Achievement Manager Modern** (SAM-Modern), a .NET 10 rebuild of the
> well-known gibbed/SteamAchievementManager.
>
> - Publisher: wj5666619, license zlib (same as upstream), open source on GitHub
> - Portable zip, single \SAM.exe\ (x86, so it can load Steam's 32-bit API)
> - InstallerType: zip + NestedInstallerType: portable, alias \sam\
> - Homepage: https://github.com/wj5666619/steam-achievement-manager-modern
> - Release asset: https://github.com/wj5666619/steam-achievement-manager-modern/releases/download/v8.11.0/SAM-Modern-8.11.0-win-x86.zip
> - SHA256: \$(8d6641a9f7e15c705cd05e8b8263ad5b24759d8c8273860dc9e3368fe8d7eedb.ToUpperInvariant())\, size: 41258199 bytes
>
> \winget validate\ passes locally; install tested on Windows 11 24H2.
