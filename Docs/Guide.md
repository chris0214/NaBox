# NaBox 使用指南

[返回首页](../README.md) · [下载 NaBox 0.5.0](https://github.com/chris0214/NaBox/releases/tag/v0.5.0)

NaBox 在 Unity 菜单中的名字是 NaRoom。安装包和源码工程任选一种即可。

## 第一次打开

推荐用 Unity 2022.3.22f1，内置渲染管线。本版在 Windows 上验证。

- **已有 Unity 工程**　先备份工程。打开工程，双击发行版的 `NaBox-0.5.0.unitypackage`，勾选完整的 `Assets/NaRoom` 并导入。请保留这个目录及所有 .meta 文件。已有同名文件时先在副本里试。
- **拿到源码**　解压后，在 Unity Hub 里添加里面的 `NaRoomLab` 文件夹。也可在 Windows 上双击 `Open-Studio.bat`。脚本使用 Unity Hub 默认安装位置，其他位置可将 `UNITY_EDITOR` 设为 Unity.exe 的完整路径。源码工程已包含工具和样板，无需再次导入发行包。

等脚本编译完，打开 **工具 → NaRoom → 打开设计或样板**。第一次可以选「现代公寓 → 打开样板」，点「存副本」，保存到样板目录外。

工具栏和侧栏都可以「退出设计」。退出后场景中的修改会保留，记得保存。切到经典面板后，点「返回设计工作台」即可回去。

在三维里，选中物件或刷材质时也能按住右键环视。按住右键时，**W/S** 前进后退，**A/D** 左右移动，**Q/E** 下降上升，**Shift** 加速。松开右键继续编辑。平面用中键平移、滚轮缩放。

![现代公寓的平面编辑界面](Images/apartment-plan.png)

## 在同一张地图里搭几栋房子

在样板旁点「放入当前场景」，鼠标移到地面预览。按 **R** 转 90°，左键放下，**Esc** 取消。「打开样板」会切换场景，适合单独练习。

已有房子时，点「设计 → 在当前场景另建一栋」，从一个 4 × 4 米的房间开始。回到「选择」，点空白处，在右侧切换建筑，或展开「移动 / 旋转整栋」输入位置和角度。楼层会一起移动。需要共墙或连屋顶的房间，请画在同一栋里。

[多建筑的编辑与保存](MULTI-BUILDING.md)

## 换材质和摆家具

**天花板**　选「换材质 → 天花板」，再选材料。在三维里抬头点天花板，或在平面点房间，再点「看天花板」。检查完点「返回室内俯视」。

**自己的材质**　把 Project 里的独立 `.mat` 文件拖到「我的材质」。平铺设为 500 毫米，表示贴图每半米重复一次。

**自己的家具**　打开「摆家具 → 导入自己的家具」，拖入静态模型或 Prefab，确认分类和尺寸后加入自建库。保存的是静态网格和材质引用，脚本和动画不会带入。备份时请保留 `Assets/NaBoxUser`、原材质和贴图。

## 门窗和座位

新放的单门、双门和窗户默认可以开关。点「试走」，在 Game 视图里靠近门窗，对准扇面按 **E**。打开后，对准移开的扇面或右侧边框再按一次就能关上。

直墙和斜墙可选平开或推拉。弧墙上的门沿墙推拉，弧形窗的左扇滑到右扇后方。推拉门旁边要留出一扇宽的空墙。

| 关闭 | 打开 |
| :---: | :---: |
| ![双扇门与推拉窗关闭](Images/openings-closed.png) | ![双扇门与推拉窗打开](Images/openings-open.png) |

**更新旧场景**　先存副本，再点「更多 → 更新本场景门窗交互」。它会一起更新当前场景的所有建筑和楼层，门套和空门洞保持原样。按 **Ctrl+Z** 可以一次撤销。用「放入当前场景」新加的样板已经启用交互。

旧版没有记录哪些门窗需要保持固定。更新后选中这些门窗，点「可交互 · 点击关闭」。下次更新会记住这个选择。若提示有手动物件，请先把自己添加的物件移出生成层级再重试。

**VRChat**　从普通 Unity 工程迁入 Worlds SDK 工程后，在目标场景里再执行一次「更新本场景门窗交互」。首次生成时，等 Udon 程序编译结束再保存。在世界里对准扇面使用交互键。默认「所有人同步」，也可以设成「仅自己」。

导入椅凳时可设 1–4 个座位和坐高，座位朝模型的 −Z 方向。旧场景可通过「工具 → NaRoom → VRChat → 更新本场景座位」重新生成座位。

## 试着斜放一段楼梯

打开「原木复式」，点「存副本」，在副本里试一次。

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

共 25 个场景，包含住宅、构件展廊与测试样板。源码里位于 `NaRoomLab/Assets/`，发行版里位于 `Assets/NaRoom/Samples/`。从零开始可选「新建空白场景」，再用「房间」拖出一个矩形。

## 开发与验证

- `NaRoomLab/Assets/NaRoom` 包含工具、材质和处理后的模型。Core 管户型与几何运算，Editor 管编辑器和交互。Editor/Library 是工具自带的家具资源，需一起保留。
- `NaRoomLab/Assets/Editor` 包含开发测试和样板制作脚本，仅放在源码工程中。批处理测试请用独立解压的工程副本，先关掉该副本的 Unity。测试脚本会新建场景，部分开发用例会重新生成资源。
- `Modeling` 收录建模脚本、来源和校验信息。外部原始下载文件未收录。打开工程与导出安装包直接使用已处理的资源，均无需运行建模脚本。
- `Tests/StationPlay.cs`、`Tests/OpeningPlay.cs` 和 `Tests/Upgrade05.cs` 用于独立的 VRChat Worlds SDK 测试工程。本包不带 Unity、VRChat SDK 或第三方建模软件。编辑器回归不代表 VRChat 客户端或头显验收。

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

[0.5.0 测试记录与复测入口](Validation.md)

## 许可

NaRoom 自有源码及原创内容按 [MIT](../LICENSE) 提供。外部模型和贴图按各自的许可保留，来源见 [第三方素材说明](../THIRD_PARTY_NOTICES.txt) 和 Modeling 目录。版本变化见 [更新记录](../CHANGELOG.md)。
