#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Flatten CFDamageRules dump into CSV and summarize by category."""
import csv,json,sys
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
DOC=Path(__file__).resolve().parent.parent; DATA=DOC/"data"; MB=DATA/"mb_dump"
d=json.loads((MB/"CFDamageRules"/"85037.json").read_text(encoding="utf-8"))
rows=[]
for x in d["weapons"]:
    r={"name":x["name"],"category":x["category"],"weapon_SO_pid":x["weapon"]["path_id"],"aliases":";".join(str(a["path_id"]) for a in x.get("aliases",[]))}
    for k in ["armorPenetration","head","abdomen","arm","hand","leg","foot","falloffStart","falloffEnd","minimumDamage"]: r[k]=x.get(k)
    rows.append(r)
with open(DATA/"damage_rules.csv","w",newline="",encoding="utf-8-sig") as f:
    w=csv.DictWriter(f,fieldnames=list(rows[0].keys())); w.writeheader(); w.writerows(rows)
print("rows",len(rows)); print("sample",rows[0]); print(rows[14])