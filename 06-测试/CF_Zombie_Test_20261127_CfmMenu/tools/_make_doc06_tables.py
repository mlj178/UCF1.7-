import csv,sys
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
D=Path(__file__).resolve().parent.parent/"data"/"evidence" if False else Path(__file__).resolve().parent.parent/"data"
E=Path(__file__).resolve().parent.parent/"evidence"
def f(v,n=3):
    try:
        x=float(v); s=f"{x:.{n}f}".rstrip("0").rstrip("."); return s or "0"
    except: return v
w=list(csv.DictReader(open(D/"weapons_catalog_61.csv",encoding="utf-8-sig")))
lines=["| # | 名称 | 类别 | SO pid | 伤害 bullet / hit | 弹夹 | 弹丸/发 | fireRate | 1/fireRate 换算值（仅参考） | icon | 证据备注 |","| ---: | --- | --- | ---: | --- | ---: | ---: | ---: | ---: | --- | --- |"]
for r in w:
    try: rate=f(1/float(r["fire_rate"]),2)
    except: rate="—"
    note="B军械库可直接选" if "Tuned integration" in r["evidence"] else ("CF原生枪/特殊来源；B可选" if "native" in r["evidence"] or "1.7.2" in r["evidence"] else "")
    lines.append(f"| {r['catalog_index']} | {r['catalog_name']} | {r['category']} | {r['weapon_so_path_id']} | {f(r['damage_per_bullet'])} / {f(r['damage_per_hit'])} | {r['magazine_size']} | {r['bullets_per_fire']} | {f(r['fire_rate'],4)} | {rate} | {r['icon']} | {r['evidence']} |")
(E/"doc06_weapon_table.md").write_text("\n".join(lines),encoding="utf-8")
ws=list(csv.DictReader(open(D/"weapons_not_in_catalog.csv",encoding="utf-8-sig")))
L=["| SO pid | _name | 类别 | 动作/数值形态 | 主伤害字段 | 弹夹/弹丸 | 模型引用 WeaponIdentification | worldModel（CFArsenalItem） | icon | 去向/状态 |","| ---: | --- | --- | --- | --- | --- | --- | --- | --- | --- |"]
for r in ws:
    L.append(f"| {r['path_id']} | {r['display_name']} | {r['category'] or '—'} | {r['shoot_style']}/{r['shoot_method']} | bullet {f(r['damage_per_bullet'])} / hit {f(r['damage_per_hit'])} | {r['magazine_size']}/{r['bullets_per_fire']} | {r['weapon_object_name']} | {r['world_model']} | {r['icon']} | {r['runtime_usage_refs'] or ('AK47.aliases 的CF_AK47_GR，仅别名/皮肤数据明确引用' if r['path_id']=='85515' else '未发现运行时引用')} |")
(E/"doc06_extra_table.md").write_text("\n".join(L),encoding="utf-8")
print("ok",len(lines),len(L))