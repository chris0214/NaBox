# NaBox 使用指南

[返回首页](../README.md) · [下载 NaRoom 0.1.0](https://github.com/chris0214/NaBox/releases/tag/v0.1.0)

NaBox 在 Unity 菜单中的名字是 NaRoom。安装包和源码工程任选一种即可。

## 第一次打开

推荐用 Unity 2022.3.22f1，内置渲染管线。本版在 Windows 上验证。

- **已有 Unity 工程**　先备份工程。打开工程，双击发行版的 `NaRoom-0.1.0.unitypackage`，勾选完整的 `Assets/NaRoom` 并导入。请保留这个目录及所有 .meta 文件。已有同名文件时先在副本里试。
- **拿到源码**　解压后，在 Unity Hub 里添加里面的 `NaRoomLab` 文件夹。也可在 Windows 上双击 `Open-Studio.bat`。脚本使用 Unity Hub 默认安装位置，其他位置可将 `UNITY_EDITOR` 设为 Unity.exe 的完整路径。源码工程已包含工具和样板，无需再次导入发行包。

等脚本编译完，打开 **工具 → NaRoom → 打开设计或样板**。想熟悉基本操作先选「现代公寓」。想调整楼梯选「原木复式」，点「存副本」，把新场景保存到样板目录外。用工作台的保存按钮能避免误写样板。直接使用 Unity 自带的场景保存命令时请先确认文件名。

![现代公寓的平面编辑界面](Images/apartment-plan.png)

## 试着斜放一段楼梯

![拖动楼梯末端的旋转手柄](RotationPlan.png)

1. 切到一楼的「2D 平面」，选「选择」，点楼梯主体。末端绿色箭头旁有一个青色圆箭头。
2. 拖圆箭头让楼梯绕起点转，松开确认。想排整齐就按住 **Shift**，每 15° 对齐一次。**R** 快转 90°，**Esc** 取消正在进行的拖动。右侧还可以直接输入角度。
3. 拖主体改位置，拖绿色箭头改尺寸。在「3D 室内」也能旋转。大梁使用同样的操作。
4. 已连到楼上的楼梯会一起更新洞口。若提示碰墙、越界或楼上出口放不下，先往室内挪一点，再调整方向。无效的旋转会保留原位置和选中状态。

[手柄位置](RotationHandle.png) · [三维拖动](Rotation3D.png) · [二楼大梁](RotationBeam.png)

## 从样板开始

工作台直接列出 10 套常用户型，包括「日式庭院」「中式内院」「弧墙复式」。其余场景可在 Unity 的 Project 窗口双击，然后打开 **工具 → NaRoom → 打开编辑器**。

| 用途 | 场景文件 |
| --- | --- |
| 练习移动墙、门窗 | NaRoomModernFlat.unity |
| 练习楼梯、洞口、二楼 | NaRoomTimberDuplex.unity |
| 斜墙和弧墙 | NaRoomDebugVilla.unity |
| 错层和退台 | NaRoomKyotoStep.unity |
| 内院和多屋顶 | NaRoomCourtyardDebug.unity |

共 25 个场景，包含住宅、构件展廊与测试样板。源码里位于 `NaRoomLab/Assets/`，发行版里位于 `Assets/NaRoom/Samples/`。从零开始可选「新建空白户型」，再用「房间」拖出一个矩形。

## 开发与验证

- `NaRoomLab/Assets/NaRoom` 包含工具、材质和处理后的模型。Core 管户型与几何运算，Editor 管编辑器和交互。Editor/Library 是工具自带的家具资源，需一起保留。
- `NaRoomLab/Assets/Editor` 包含开发测试和样板制作脚本，仅放在源码工程中。批处理测试请用独立解压的工程副本，先关掉该副本的 Unity。测试脚本会新建场景，部分开发用例会重新生成资源。
- `Modeling` 收录建模脚本、来源和校验信息。外部原始下载文件未收录。打开工程与导出安装包直接使用已处理的资源，均无需运行建模脚本。
- `Tests/StationPlay.cs` 是供另一个装有 VRChat SDK 的测试工程使用的可选脚本，普通工程不需要它。本包不带 Unity、VRChat SDK 或第三方建模软件。编辑器回归不代表 VRChat 客户端或头显验收。

在源码根目录用 PowerShell 执行下列命令。按本机安装位置修改第一行。核心测试需要能运行 dotnet。旋转测试使用真实图形设备，日志和截图保存在 NaRoomLab/Logs。

```powershell
$editor = Join-Path $env:ProgramFiles 'Unity\Hub\Editor\2022.3.22f1\Editor'
$unity = Join-Path $editor 'Unity.exe'
.\Tests\CoreCheck.ps1 -Editor $editor
$project = (Resolve-Path .\NaRoomLab).Path
New-Item -ItemType Directory -Force -Path "$project\Logs" | Out-Null
& $unity -batchmode -quit -force-d3d11 -projectPath $project -executeMethod NaRoom.RotationCheck.Run -logFile "$project\Logs\rotation.log" | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'See NaRoomLab/Logs/rotation.log' }
.\Build-Release.ps1 -Unity $unity
```

导出脚本从干净源码的工具目录和 Build/Samples.txt 列出的样板创建独立工程，在 dist 生成安装包。临时工程和日志保留在 .checks 目录中。已有同名文件时请先保留旧版并换目录导出。发布前请检查工具目录中没有自己的私有文件。

## 许可

NaRoom 自有源码及原创内容按 [MIT](../LICENSE) 提供。外部模型和贴图按各自的许可保留，来源见 [第三方素材说明](../THIRD_PARTY_NOTICES.txt) 和 Modeling 目录。版本变化见 [更新记录](../CHANGELOG.md)。
