还原点：10_Nano30_Storm飓风危城（修翘起前）
时间：20261214-152833

- navmesh.before-tiltfix.bin：上一版 bin（1586 顶点 / 2560 三角，土丘被压平）
- navedit.fixed.txt：本次修正后的补面（栅格 158 块 + 土丘原形状 1 块）
- navedit.mound-original.txt：土丘原始高度表

本次处理：土丘恢复原形状；栅格面不再跨缺口取高度，路点处的翘起消失；同一位置同高度顶点做了一次焊接。
edit/navedit.txt 已移走，避免游戏重复叠加。

还原：把 navmesh.before-tiltfix.bin 复制回 edit\navmesh.bin；需要补面时把 navedit.fixed.txt 复制回 edit\navedit.txt。
