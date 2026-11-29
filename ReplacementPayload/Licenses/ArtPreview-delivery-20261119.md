# ArtPreview 素材与抓草验收

入口：`../Builds/ArtPreview/StartArtPreview.cmd`。本轮代码、Quick Effects bundle 和授权记录均在同一个 ArtPreview 文件夹；不使用 LocalOnly / WorldReplacementAudit 作为体验包。

## 实现

- Quick Effects 作者官方 URP 包归档，30 个预制体编译为 quick-effects。原特效池的 ExplosionSmoke、FuseSparks 改用作者烟雾、火花；保留其 Play/Stop 生命周期。其他已署名许可特效保持现有行为。
- 卡通手保持 marmouille CC BY 3.0 署名，关闭腕口、移除重叠窄袖管，补齐 UV 数量。原抓草输入和手部目标驱动保持原玩法。
- 无法确认 Free Standard 条款的床垫、钢琴改为自制几何模型；旧视觉隐藏，碰撞和交互组件保留。钢琴/床垫替代器用隔离场景占位对象验证；当前流程未出现的全部旧道具生成方式不算逐一试玩过。
- 用户确认单机不需要表情，已撤回额外表情图集处理；旧打包数据中的表情资源不据此判定清理完成。未确认的马叫、骰子等音频移除文件名白名单，走已有独立音效替换。
- 88 条来源已确认的免费商用模型继续保留。五条字体记录、三套先前接入的供应商记录、Quick Effects、Jetpack 和输入提示都有明确处理方式。Steamworks.NET / MetaVoiceChat / Concentus 的官方 MIT/BSD 正文随包分发。
- retention-register-20261119.csv 共112条，已无 REVIEW_PROVIDER_RECORD 动作；来源状态旧字段仍保留历史，不把运行时替换写成原文件已获许可。

## 验收边界

最终原生包日志：artpreview-delivery.log；逐项结果：HandRuntimeEvidence/ToonHands/checks.txt。真实鼠标事件走游戏徒手抓草逻辑，转身避开补抓目标后再次点击放下；不是用强制握拳冒充拾取。图库相机与正常游戏镜头分别记录。隔离存档：LocalSaves/ToonHandTest，不覆盖正式进度。

单机在游戏进程内运行本地主机逻辑，不需要另搭服务器。未改造成纯粹去除 Netcode 的版本。

这是本地恢复工程的素材集成预览。原作代码/动画版权不因替换素材而清理；原始打包数据中未加载的旧文件也未做发行剥离。此记录不把本地可玩验收写成整个恢复游戏已获商业发行授权。首轮加载仍有约16秒生成卡顿，不属于本轮已解决项。
