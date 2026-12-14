还原点：10_Nano30_Storm飓风危城（栅格统一前）
时间：20261214-150448

- navmesh.meshmerged.bin：上一版 mesh 合并后的 bin（2246 顶点 / 3509 三角，12 连通块）
- navedit.raster.txt：本次 1.25m 栅格统一后的补面清单（69 块）

本次处理：把 24 块互相重叠的补面按 1.25m 网格重采样成一张连续面，和旧底座合并，写入新的 edit/navmesh.bin。
edit/navedit.txt 已移到本目录，避免游戏重复叠加；需要继续编辑时把 navedit.raster.txt 复制回 edit\navedit.txt。

还原上一版：把 navmesh.meshmerged.bin 复制回 edit\navmesh.bin，重进图。
