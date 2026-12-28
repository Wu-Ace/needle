# Find That Needle! Windows 构建与本地验收

## 首次检出

`Packages/manifest.json` 引用了团结 Codely 的本地 TJGenerators 插件。打开 Unity 前，请用 Codely 在工程中安装该扩展，确认 `.codely-cli/extensions/TJGenerators/Packages/cn.tuanjie.ai.generators/package.json` 存在。本次编译环境使用 1.0.29 版。插件目录和本机设置不随 Git 提交。

装备试玩里的 G6 和 RPG 模型仅保留在本地。测试这两件装备时，请按 `Assets/EquipmentProgressionPreview/README.md` 的说明准备模型。试玩存档和启用自动化预览的 `FarmAutomationPreview.txt` 也只保存在本地。

## 自动签名

在 SimplySign Desktop 登录 LORKULUP 后，按平时的方式从 Unity 构建 Windows x64 正式包，输出名为 `Find That Needle!.exe`。编辑器在文件复制和 Burst 生成完成后自动签名并验签。命令行正式构建使用同一回调。无需填写签名脚本、PIN 或私钥。

- 只签游戏 EXE、Managed 下的 Assembly-CSharp.dll、EmbeddedServer.dll、EmbeddedServer.Mod.dll，以及 Plugins/x86_64 下的 lib_burst_generated.dll。只处理其中尚未签名的文件。所有五项都需验证指定的 LORKULUP 证书、SHA-256 和 RFC 3161 时间戳。其他 EXE 保留上游签名并验签。
- 证书未连接时自动构建会明确警告并保留未签名输出。证书过期、签名失败、时间戳缺失或发布者不符会使构建失败。恢复连接后可用 Unity 菜单 **Tools → Find That Needle! → 签名并验证已有 Windows 正式包** 选择输出目录，无需重建。命令行补签用 `& ./BuildTools/SignWindows.ps1 -Directory $player -Sign`，省略 `-Sign` 仅验签。
- 使用 Windows 当前用户证书库中与 TOYDASH 一致的证书。证书续期后需核实并更新 SignWindows.ps1 中的公开指纹。使用 [Microsoft SignTool](https://learn.microsoft.com/en-us/windows/win32/seccrypto/signtool) 和 Certum 时间戳服务。依次检查 NEEDLE_SIGNTOOL 指定的完整路径、系统 Windows SDK、Library/WindowsSdkTools/bin 下的版本目录。脚本检查 SignTool 的微软签名。清理 Library 或换机后，安装 Windows SDK Signing Tools 或设置 NEEDLE_SIGNTOOL。
- Development、隔离公司名和明确标记的预览构建跳过自动签名。新增预览脚本用 `NeedlePreviewBuild.Run(() => BuildPipeline.BuildPlayer(options))`。命令行只做测试时，在 Unity 命令加 `-needle-unsigned-test`，整理包时也传 `-TestOnly`。后者只控制整理阶段。

## 命令行正式出包

在 SourcePublish 根目录用 PowerShell 操作。使用 ProjectSettings/ProjectVersion.txt 指定的编辑器。关闭同一路径的编辑器后再启动批处理。构建目录必须是新路径。

```powershell
$run = Join-Path (Get-Location) ("Logs/Win-" + (Get-Date -Format yyyyMMdd-HHmmss))
New-Item -ItemType Directory -Path $run | Out-Null
$env:NEEDLE_WINDOWS_OUTPUT = Join-Path $run 'raw'
& 'E:/UnityHub/6000.3.26f1/Editor/Unity.com' -batchmode -nographics -quit -projectPath (Get-Location).Path -buildTarget Win64 -executeMethod WindowsPlayerFiles.BuildRelease -logFile "$run/build.log"
if ($LASTEXITCODE -ne 0) { throw "Build failed. Check $run/build.log" }
& ./BuildTools/WindowsRelease.ps1 -Player "$run/raw" -Destination "$run/release"
```

- 原始输出留作诊断。只使用整理后的版本目录制作交付包。测试输出不具备签名放行资格。
- 构建前确认 Unity 的 bundleVersion 与根目录 VERSION.txt 相同。游戏版本标签与输出的 VERSION.txt 取自构建版本。平台登记的版本号另行核实。
- WindowsRelease.ps1 默认对整理后的副本补签并复核，复查 EXE、原生 DLL 和游戏程序集的签名与时间戳。签名或验证失败时保留 .checking-* 目录和同名 CSV，不产生版本目录。已有自定义 -Sign 回调仍只接收待签的自有文件路径，验签标准相同。
- Windows 构建保留 D3D11，关闭 Graphics Jobs。Codely 插件仅用于编辑器。定义 APP_UI_EDITOR_ONLY 时也排除预加载的 App UI 原生库。检查新包的原生依赖，按实际依赖选用可再发行运行库。
- [微软 Smart App Control 签名说明](https://learn.microsoft.com/en-us/windows/apps/develop/smart-app-control/code-signing-for-smart-app-control)和[微软 VC++ 运行库分发说明](https://learn.microsoft.com/en-us/cpp/windows/redistributing-visual-cpp-files?view=msvc-170)可供发布人员核对。签名检查通过后，仍需在开启智能应用控制的 Windows 11 上执行安装、启动和真实直播鉴权。

## 隔离回归

从当前源码同步一次性验证工程，验证工程 companyName 使用 NeedleStartupTest20261226，其他 Player 设置与产品一致。不要直接运行正式用户的存档。构建并用 -TestOnly 整理后，在源工程根目录执行以下命令，$qa 指向整理后的版本目录。

```powershell
node BuildTools/StartupQA.cjs "$qa" reject
node BuildTools/StartupQA.cjs "$qa" silent
node BuildTools/StartupQA.cjs "$qa" late 20
node BuildTools/StartupQA.cjs "$qa" normal 75
node BuildTools/StartupQA.cjs "$qa" low 600
node Tools/qa.cjs "$qa/Find That Needle!.exe"
```

每轮在独立目录运行测试副本，只连接本机模拟服务，使用虚拟令牌，结束时关闭测试进程。正常和低显存用例会进入农场，验证回执、重复事件、帧率上限、画质和存档偏好。低显存用例通过 -needle-low-vram 选择低档，不改变硬件显存。复核 result.json 的首个 AUTH 时间、最慢帧和错误记录。10 分钟每个采样窗口最慢帧不超过 50 毫秒的要求须单独判断，功能通过不能代替帧时间、核显或采集推流验收。
