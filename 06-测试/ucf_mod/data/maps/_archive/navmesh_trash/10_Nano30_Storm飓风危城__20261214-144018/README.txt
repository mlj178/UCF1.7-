还原点：10_Nano30_Storm飓风危城
时间：20261214-144018

内容：
- navmesh.bin：合并前的 edit 底座（656 顶点 / 937 三角）
- navedit.txt：合并前的 24 块补面
- navedit.original-37.txt：清理前的 37 块补面（2026-12-14 13:51）

本次处理：把 navedit.txt 的补面在三角面层合并进 navmesh.bin，写入新的 edit/navmesh.bin。
edit/navedit.txt 已移到本目录，避免游戏重复叠加。

还原：把本目录的 navmesh.bin 和 navedit.txt 复制回 edit\，覆盖现在的 navmesh.bin；重进图。
