# Windows 礼物回归

安装 Node.js 后，将解压好的 Find That Needle!.exe 拖到同目录 GiftQA.cmd。使用项目随附的 ws。测试自动进入农场，期间无需操作。请勿同时直播。脚本只连接本机模拟端，直接向游戏发送 TT 指令，未覆盖平台收礼、服务转换或真实头像下载。

每轮在 Evidence/NeedleQA-随机编号 下复制游戏，跳过 PlayerSaves 和 ClearingPlaytestSave，使用游戏的测试存档模式。请预留一份游戏包的空间。结束后可自行移除该轮 copy 文件夹以节省空间，保留 report.json 和 player.log。脚本结束时关闭自己启动的测试进程。

## TralaleroTralala（内部名称 PigParade）

|用例|输入|预期生成并结束的组数|
|---|---|---:|
|single|单次 1|1|
|multi|单次 3|3|
|combo|同一事件累计 1、3、重复 3、迟到的 2|3|
|split|三个独立事件分别 1、3、6|10|

每组包含多个角色。按不同测试观众分别核对生成和结束记录。每条指令都要得到对应的成功回执。最后一组结束后再观察 15 秒。单组等待上限 180 秒。仅 PASS 且退出码为 0 视为通过。INCOMPLETE 表示未完成。失败时先看 error、receipts 和日志中的 ViewerGifts。回执成功但数量不足时，检查排队和上一组结束记录。

新增礼物时按玩法另设判断依据。持续时间、合并升级和实际清草量需要各自的记录。此检查不判断画面、性能或其他礼物。
