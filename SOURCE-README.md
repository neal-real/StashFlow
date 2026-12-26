# StashFlow 0.1.39 · SPT 5.0

## 中文

0.1.38 缩小了高分辨率下的侧栏。按住顶部金色横条上下左右拖动，松开保存。F12 中将两个偏移量设为 0 即可复位，正数向右或向下。F12 → StashFlow → 01 Stash · 仓库整理 → 按钮组缩放（80–160%，默认 100%），按钮水平偏移（负数左移，正数右移）。可先用 100%，再按需调整。仅入库直接移到空位，角色入库按类别收纳，仓库散件只整理仓库散件。

退出游戏与服务端。备份存档、旧 DLL 和 BepInEx/config/local.spt5.stashflow.cfg。完整安装请把 GameRoot 包的 BepInEx 和 SPT_Runtime 合并到游戏根目录。本次更新必须同时覆盖客户端和服务端 DLL，不能仅更新客户端。客户端与服务端统一 GUID 和版本号。仅适用于 SPT 5.0.0，客户端硬依赖 SPT Core。回退时一并恢复旧配置。

按 F12，展开 StashFlow，在 00 Language · 语言 下选择 Auto、简体中文或 English。关闭 F12 后查看效果。Auto 读取游戏语言，读取失败时参考系统界面语言，非中文使用英文。F12 项目名和提示中英文并列，旧配置会迁移。切换语言不会重写箱子上的标签。原有自定义标签和游戏物品名按原文显示，部分混合标签和调试日志可能保留中文。

建议先打开仓库，选择整理操作，只看预览，然后按 Esc 退出。Q 加中键点容器可预览批量上架，按 N 取消。Q 加右键可能立即出售物品。枪械或弹药可能按商人价成交，低于跳蚤价，且没有第二次确认。停止操作不会撤回已经提交的交易。此版本未实机验证。

## English

0.1.38 reduces the sidebar size. Drag the gold grip in either direction and release to save. Set both offsets to zero to reset. Open F12 → StashFlow → 01 Stash → Button scale (80–160%, default 100%). Button offset moves the column left or right. The first action moves items to empty slots, the second sorts carried items into cases and the third sorts loose items already in the stash.

Back up your profile, DLL and configuration before updating. Close SPT and the server. Merge BepInEx and SPT_Runtime from the GameRoot ZIP into the game folder. Replace both client and server DLLs for this update. Both now use the same GUID and version. This is for offline SPT 5.0.0 only; the client requires SPT Core. Restore your old configuration when downgrading.

Open F12 → StashFlow → 00 Language · 语言. Choose Auto, English or 简体中文 and close F12. Auto follows the game language and falls back to the system UI language. Non-Chinese locales use English. F12 labels stay bilingual. Switching languages leaves stored tags intact. Item names, custom tags, some combined labels and diagnostic logs may retain their original language.

Preview a sort and exit with Esc. Q + middle click on a container previews a batch sale. N cancels and Y confirms. Q + right click may sell immediately. Guns and ammunition may go to traders at lower prices without a second prompt. Stopping does not reverse submitted sales. This build has not been tested in a live game.

## Build

Use .NET 10 SDK with your own SPT 5.0 installation. Game dependencies are not redistributed.

```sh
dotnet build source/StashFlow.csproj -c Release -p:SPTPath="/path/to/SPT"
dotnet run --project source/tests -c Release
dotnet run --project source/tests/gate -c Release
dotnet run --project source/tests/filter -c Release
dotnet run --project configTests -c Release -p:SPTPath="/path/to/SPT"
```

The server routing and settlement behavior is unchanged. Its metadata now matches the client. Its separate project uses RuntimeDir for the SPT server reference assemblies.

```sh
dotnet build settlement/Reserve.csproj -c Release -p:RuntimeDir=/path/to/server/references
dotnet run --project reserveTests -c Release -p:RuntimeDir=/path/to/server/references
```
