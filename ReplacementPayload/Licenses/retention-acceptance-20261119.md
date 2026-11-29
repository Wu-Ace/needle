# 免费商用素材保留与本轮验证

本记录覆盖旧文档中的“整批替换建筑”和“Quick Effects 尚未下载”状态；不覆盖其他并行工作记录。

- 112 条来源记录已生成 retention-register-20261119.csv；其中 88 条来源的免费商用许可已确认。来源许可与恢复文件身份对应分别记录，没有把名称相同作为二进制匹配证据。
- 正常 ArtPreview 入口保留已有农场建筑、围栏。实验性 RecoveryStructures 只在显式指定 -world-replacement-test 时启用，不是用户正常入口。
- 原生 ArtPreview 最新隔离测试 retained-assets-normal.log：45 个农场渲染器仍启用，实验建筑根节点 0。左右手绑定、相反几何手性、单手握拳独立性通过；倒地与恢复也有记录。
- HandRuntimeEvidence/ToonHands/normal-idle.png 在 TestGrip 默认值下捕获，已检查实际相机画面。截图仍在出生区域，不能用它声称已经验证完整自然拾取流程；袖口内侧仍可见，需要进一步视觉调整。
- Quick Effects 作者官方 Patreon URP 附件已下载，并确认有效 Unity 包，6,956,418 字节。归档、来源与哈希见 SupplierPackages/download-manifest.json。下载成功不等于所有原有特效已逐个匹配或已重新接入；supplier-exact-matches.json 为本地比较结果。
- 四包本地比较已完成：323 个供应商文件对照 5,696 个恢复文件，精确匹配仍为 4 个。Quick Effects 本轮没有新增文件字节或解码像素的精确匹配；不能把已经下载写成已经完成游戏接入。
- 既有 Nature、Fire、Wind 供应商接入继续保留。Mattress、Piano 的 Free Standard 许可仍需独立核对，不能直接判成禁止商用。未确认来源的文件也不能因为同包内有免费素材而一并判定清理完成。

体验入口：Builds/ArtPreview/StartArtPreview.cmd。LocalOnly、OriginalRuntime、WorldReplacementAudit 均不作为本次正常体验入口。

当前限制：仍有逐项身份对应、Quick Effects 接入、自然拾取和性能验收工作；启动测试记录过约 17 秒的首帧卡顿，未宣称整包发行验收通过。
