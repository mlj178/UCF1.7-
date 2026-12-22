R18 原版 MiniMap61 A/B 试验包

来源：原版 rez/rf192.rez!UI/MapIcon/MiniMap61.BIN，解码为 512×512 RGBA；纹理名仍为 RF035_MINIMAP。
这是独立试验文件，不是当前默认部署。当前游戏目录仍是 R17 自绘小地图版。

试验方法：关闭游戏；备份真实 UnityCrossFire_Data 下 level13、sharedassets13.assets、sharedassets13.assets.resS；把本目录 UnityCrossFire_Data 三个文件复制过去；重开进死亡隧道035看雷达。
回滚：复制回 backup/target_before_R17 或 backup/target_before_R16 中对应三文件。

静态结果：Unity 构建成功；场景 bad=[]；level13 与 R17 相同哈希，只有 assets/resS 纹理数据不同。
未做游戏内验收：原图是白/透明遮罩和黑线，不保证在 UCF 雷达着色下比自绘版清晰。若发白、看不清或方向不对，保留默认自绘版。
