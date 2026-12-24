# Star Sparrow 模块化资源

## 使用入口

- `Prefabs/Ships` 包含 01–40 号整机。拖入场景时机头朝右，缩放与现有 Player 模型一致。整机和零件的 Model 子节点局部位置统一为 (0, 0, 0)，使用网格原点。
- `Prefabs/Modules` 包含 Core、Wing、Tail、Fin、Engine、Thruster、Weapon 和 Plasma。保留网格本地轴向、原点和导入尺寸。组装时可在同一父节点下放置零件，再将父节点绕 Y 轴旋转 90° 并统一缩放到 0.15。
- 两类预制体仅提供模型和渲染组件。玩家控制、敌机行为、碰撞体和特效仍由游戏预制体负责。

## 材质与源文件

将 `Materials` 中任一材质拖到 Model 的 Mesh Renderer 上即可换色。默认使用 Blue。修改共享材质会影响所有引用它的实例。

| 目录 | 内容 |
| --- | --- |
| Meshes/Ships、Meshes/Modules | 原始整机 FBX 和包含 8 个网格的模块 FBX |
| Textures/Colors | 10 张基础色贴图 |
| Textures/PBR | 法线、自发光、打包后的金属度与光滑度 |
| Textures/Source | 原始金属度、光滑度、粗糙度和镜面反射贴图 |
| Textures/Masks | 4 张遮罩和 Neutral 底图，供后续自定义涂装使用 |

URP Lit 使用 Metallic 工作流。MetallicSmoothness 的 R 通道来自 Metallic，A 通道来自 Glossiness，按线性数据导入。遮罩尚未接入着色器。

来源为 Ebal Studios 的 [Star Sparrow](https://www.ebalstudios.com/blog/star-sparrow) FBX 包。玩家、普通敌机和 GamePlay 场景中的玩家都在首个子节点 `Model` 下嵌套整机预制体。玩家挂点朝右，敌机挂点绕 Y 轴旋转 180°。整机预制体负责网格和缩放，修改时会影响引用它的战机。

换机型时保留外层 `Model` 挂点，替换其中的整机实例，并检查配色、Layer、阴影和尾焰位置。敌机变体继承 Enemy 01 的战斗组件，各自替换整机实例。
