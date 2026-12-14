还原点：10_Nano30_Storm飓风危城（拉平前）
时间：20261214-151921

- navmesh.before-flat.bin：本次拉平前的 bin（1552 顶点 / 2512 三角）
- navedit.flat.txt：拉平后的补面（全部 -0.130）
- navedit.sloped.txt：拉平前的斜坡补面（原高度表）

本次处理：把新增补面的高度表全部压到地面 -0.130，重新合并进 bin。
edit/navedit.txt 已移到本目录，避免游戏重复叠加。

还原：把 navmesh.before-flat.bin 复制回 edit\navmesh.bin，需要原斜坡补面时把 navedit.sloped.txt 复制回 edit\navedit.txt。
