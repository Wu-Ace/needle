# 原作恢复工程：美术替换

目标工程：`RecoveredProject/ExportedProject`。运行入口：`../Builds/ArtPreview/StartArtPreview.cmd`。保留原作玩法、44 条礼物插件路由和本地模式；不改用 OriginalFarm 游戏。

## 新增素材与费用

本轮没有付费购买素材，新增素材采购费用 **¥0**。自制草、机器、针、UI、天空和程序纹理由工作区脚本生成；这些不是从原作模型/贴图描摹或转换而来。几何脚本仅使用玩法接口名称、尺寸和逻辑占用信息。原有动画骨架、场景布局、代码和插件仍属于恢复工程范围，不能凭新模型推断其授权。

| 类别 | 本轮处理 |
| --- | --- |
| 草 | 按用户最新要求恢复原生 GPU 程序生成路径；仅将长度范围调为原值的 1.08/0.96、宽度 0.94，改为浅麦黄色调；保留原生密度/剔除/LOD/挖掘。Blender 草叶用于独立拾取模型，未用于替换草堆渲染器 |
| 机器 | Blender 独立制作 39 个模型，保留动画连接点名称；运行时替换 MachineRemakes 资源加载 |
| 收藏针 | 62 个独立 Blender 造型，映射原有 100 种针的类型/变体；重做图标和剪影 |
| UI | 原创几何框、图标、标题麦穗；424 张图片，不更改原有 UI 交互逻辑 |
| 角色 | 自制 Worker 身体、手套与鞋子适配原有及第一人称克隆骨架 |
| 地面/天空 | 原创草地与土壤纹理、程序天空；天气粒子更换独立解析形状遮罩；保留原有功能地形与天气控制 |
| 音频 | 来源不明的导入音频转为 13 个工作区合成 WAV；保留明确来源的免费音效及实时语音缓冲 |
| 已有免费模型 | 88 条 Sketchfab 来源的官方 API 确认可下载且 CC BY/CC0；保留署名。2 条 Free Standard 另需遵守平台条款 |

## 授权记录和未完成项

`license-audit.json` 记录 112 条恢复署名清单及检查结果；`LicenseResponses` 保存原站 API 响应和哈希；`retained-source-licenses.csv` 为逐条价格/许可记录；`THIRD_PARTY_NOTICES.md` 保留署名。

CC BY 4.0 允许商用及修改，但要求署名、许可链接和修改说明：https://creativecommons.org/licenses/by/4.0/ 。来源页可下载与许可已确认，不等于恢复出的每个二进制模型都已逐一匹配。

原作引用的 Low-Poly Simple Nature Pack、Free Fire VFX URP、Wind VFX、Free Quick Effects Vol1 已于 2026-11-18 在用户登录的 Unity 个人账号免费领取（总价 ¥0，标准 Unity Asset Store EULA），并在“我的资源”清单逐项核实。用户已明确授权接受此次领取的服务条款和 EULA。领取凭据与版本见 Licenses/unity-entitlements.json。Mixkit 音效免费用于商业游戏，但不可单独以素材形式再分发：https://mixkit.co/license/modal/sfxFree/ 。字体另需保留各自 OFL/公共领域记录；新增 WenKai 完整 OFL 已随预览复制。

2026-11-18 补充：已归档 9 份字体许可、Mixkit SFX Free License 和 Unity 商店条款正文，包含来源、时间及 SHA256，见 Licenses/manifest.json，并同步至预览包 ReplacementPayload/Licenses。四个 Unity 包的账号拥有状态已确认；本轮未通过 Unity Package Manager 重新下载原包，恢复文件与供应商包的逐项身份对应仍待核对。账号领取凭据不等于所有恢复文件均已清理授权。

**这是本地集成预览，不是商用发行清包。** 旧资源仍存在原运行时数据中，即使已不渲染。未出现的角色配件、天气完整变化及其它未覆盖渲染器仍需核对；`runtime-renderers.tsv` 的 `IDENTITY_REVIEW_REQUIRED` 是待核对状态，不表示已获授权。原游戏代码、关卡、商标、插件许可也不由素材替换解决。

用户指出草应一根根显示，并指定“还是一样的路径，但是生成的稍微不一样”。因此撤回不透明内层和自建草堆渲染器实验；HayDomeRenderer 不再调用 RecoveryGrass.TryRender，也不再覆盖原生 SourceBudget。RecoveryGrass/RecoveryStrawCore 及其着色器保留作历史实验代码，当前草堆不实例化这些组件。草堆仍依赖恢复运行时的原生程序着色器，仅参数配方改变，不应宣称其为完全独立重写的美术/Shader。旧 Evidence-Run*、Evidence-Before* 截图不代表当前草外观。

## 可复现构建

1. Blender 4.1.1：`build_straw.py`、`build_factory.py`、`build_needles.py`；源 .blend 与 FBX 分别存于 Source、FactorySource、NeedleSource。
2. 将 FBX 放入 BundleProject/Assets/Art/Models；执行 Unity 6000.3.26f1 `ArtBundleBuild.Build`；用 `validate_bundle.py` 验证实际编译着色程序。
3. 用 `../Rebuild.ps1 -GameRoot ../Builds/LocalOnly -BuildFolder ArtPreview` 从恢复 C# 编译游戏程序集；运行时保留原 6000.3.21f1 原生播放器以兼容原有序列化资源。
4. 复制 Bundles/replacement-art 与 Payload/UI 至预览；启动正常入口或使用 `-recovery-smoke -replacement-art-test -recovery-input -recovery-effects` 运行隔离验收。

正常预览存档在 LocalSaves/ArtPreview，自动验收在 LocalSaves/ArtReplacementTest。基线 LocalOnly 保留独立文件副本。不要使用已退休的硬链接脚本；不要将实验性 prepare_runtime_bundle.py 处理后的资源作为正式输入。

验收结果以 acceptance.md、Evidence 和 runtime-final.log 为准；编译成功不代表视觉、完整玩法、外网或发布验收通过。
