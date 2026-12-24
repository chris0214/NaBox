<h1 align="center">NaBox</h1>

<p align="center">给 VRChat 地图作者用的 Unity 户型编辑器</p>

<p align="center">
  <a href="https://github.com/chris0214/NaBox/releases/download/v0.1.0/NaRoom-0.1.0.unitypackage"><strong>下载 Unity 安装包</strong></a>　·
  <a href="Docs/Guide.md">使用指南</a>　·
  <a href="https://github.com/chris0214/NaBox/releases">版本记录</a>
</p>

![日式庭院的错层屋顶和回廊](Docs/Images/japanese-courtyard.png)

在平面上画房间，切到三维里走一圈。客厅窄了，往外拖一面墙，门窗、踢脚线和自动贴合的屋顶会跟着调整。

## 开始搭房子

用 Unity 2022.3.22f1（内置渲染管线）导入安装包，打开 **工具 → NaRoom → 打开设计或样板**。

- **从零开始**　选「新建空白户型」，用「房间」在平面上拖出一个矩形。
- **改一套现成的**　打开「原木复式」，点「存副本」。选中一楼的楼梯，拖动末端的圆箭头，二楼的洞口也会跟着转。

## 样板住宅

| 原木复式 | 现代公寓 | 中式内院 |
| :---: | :---: | :---: |
| ![原木复式一楼的客厅和楼梯](Docs/Images/timber-duplex.png) | ![现代公寓的客厅和卧室](Docs/Images/apartment.png) | ![中式内院二楼与圆亭](Docs/Images/courtyard.png) |
| **美式独栋** | **江南住宅** | **弧墙复式** |
| ![美式独栋正面](Docs/Images/american-house.png) | ![江南住宅的门楼和飞檐](Docs/Images/jiangnan.png) | ![弧墙复式的落地窗](Docs/Images/curved-duplex.png) |

从源码运行时，用 Unity Hub 打开 [NaRoomLab](NaRoomLab)。

[构建与测试](Docs/Guide.md#开发与验证) · [MIT](LICENSE) · [素材来源](THIRD_PARTY_NOTICES.txt)
