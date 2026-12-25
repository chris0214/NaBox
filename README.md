<h1 align="center">NaBox</h1>

<p align="center">给 VRChat 地图作者用的 Unity 户型编辑器</p>

<p align="center">
  <a href="https://github.com/chris0214/NaBox/releases/download/v0.5.0/NaBox-0.5.0.unitypackage"><strong>下载 NaBox 0.5.0</strong></a>　·
  <a href="Docs/Guide.md">使用指南</a>　·
  <a href="CHANGELOG.md">更新记录</a>
</p>

![日式庭院的错层屋顶和回廊](Docs/Images/japanese-courtyard.png)

在平面上画房间，切到三维里走一圈。客厅窄了，往外拖一面墙，门窗、踢脚线和自动贴合的屋顶会跟着调整。

## 开始搭房子

在 Unity 2022.3.22f1（内置渲染管线）中导入安装包，打开 **工具 → NaRoom → 打开设计或样板**。

- **从零开始**　选「新建空白场景」，用「房间」拖出第一个矩形。
- **在已有地图里搭建**　选一套样板，点「放入当前场景」。按 R 转向，左键放下。每栋房子都能单独编辑。

选中家具或刷材质时，也可以按住右键环视，配合 **WASD** 移动。

## 旧场景怎么更新门窗交互

新放的门窗默认可以开关。旧场景和直接打开的样板需要更新一次。

1. 导入新版，打开旧场景，先点「存副本」。
2. 在工作台点 **更多 → 更新本场景门窗交互**。也可以用 Unity 菜单 **工具 → NaRoom → 更新本场景门窗交互**。
3. 等编译结束，点「试走」，在 Game 视图里对准门扇或窗扇按 **E**。确认后保存副本。

更新范围是当前场景的所有建筑和楼层，空门洞和门套保持原样。按 **Ctrl+Z** 可整批撤销。

要让某扇门窗保持固定，更新后选中它，点「可交互 · 点击关闭」。从普通 Unity 工程迁入 VRChat Worlds 工程后，在目标场景再更新一次。

## 样板住宅

| 原木复式 | 现代公寓 | 中式内院 |
| :---: | :---: | :---: |
| ![原木复式一楼的客厅和楼梯](Docs/Images/timber-duplex.png) | ![现代公寓的客厅和卧室](Docs/Images/apartment.png) | ![中式内院二楼与圆亭](Docs/Images/courtyard.png) |
| **美式独栋** | **江南住宅** | **弧墙复式** |
| ![美式独栋正面](Docs/Images/american-house.png) | ![江南住宅的门楼和飞檐](Docs/Images/jiangnan.png) | ![弧墙复式的落地窗](Docs/Images/curved-duplex.png) |

从源码运行时，用 Unity Hub 打开 [NaRoomLab](NaRoomLab)。

[构建与测试](Docs/Guide.md#开发与验证) · [MIT](LICENSE) · [素材来源](THIRD_PARTY_NOTICES.txt)
