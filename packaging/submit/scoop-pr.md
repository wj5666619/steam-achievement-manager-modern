# Scoop 提交（8.14.0）

1. 在自己的 bucket 里放 \ucket/sam-modern.json\（内容就是 \packaging/submit/scoop/sam-modern.json\），
   或直接开 PR 到 \ScoopInstaller/Extras\（新兴项目一般先进 Extras，不必进 Main）；
2. 本地自测：
   \\\
   scoop install .\bucket\sam-modern.json
   scoop checkver .\bucket\sam-modern.json
   \\\
3. PR 标题：\sam-modern: Add version 8.14.0\

PR 正文：

> **Steam Achievement Manager Modern** — .NET 10 rebuild of gibbed/SteamAchievementManager.
> Whole-library one-click unlock, resumable batches, undoable unlocks, five UI languages,
> in-app self-update with SHA-256 verification.
> Single portable \SAM.exe\ (x86), zlib licensed, source: https://github.com/wj5666619/steam-achievement-manager-modern
