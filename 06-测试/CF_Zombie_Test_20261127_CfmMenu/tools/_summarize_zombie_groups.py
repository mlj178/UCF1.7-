import json,sys,collections
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
D=Path(__file__).resolve().parent.parent/"data"
dat=json.loads((D/"zombie_catalogs_raw.json").read_text(encoding="utf-8"))["85344"]
st=dat["stages"]; choices=dat["choices"]; by={s["nanoType"]:s for s in st}
excl={22,23,24,34,35,36,71,75,95,96,97,98}
sel=[t for t in choices if t in by and t not in excl]
normal=[t for t in sel if "Terminator" not in by[t]["resource"]]
master=[t for t in sel if "Terminator" in by[t]["resource"] and t not in (16,28,31)]
print("selectable",len(sel),[(t,by[t]["label"]) for t in sel])
print("normal",len(normal),[(t,by[t]["label"]) for t in normal])
print("master",len(master),[(t,by[t]["label"],by[t]["resource"]) for t in master])
print("choices excluded by IsSelectable:",[(t,by[t]["label"]) for t in choices if t in excl])
print("choices missing in stages:",[t for t in choices if t not in by])
print("stages not in choices:",[(s["nanoType"],s["label"]) for s in st if s["nanoType"] not in choices])
print("=== groups ===")
groups=collections.OrderedDict()
for s in st: groups.setdefault(s["resource"] or "(empty)",[]).append(s)
for g,ss in groups.items():
    print(f"{g:<26} n={len(ss):<2}", " ".join(f"{s['nanoType']}->{s['nextType']}" for s in ss), "| labels:",sorted(set(s["label"] for s in ss)))
print("=== incoming next refs ===")
incoming=collections.defaultdict(list)
for s in st:
    if s["nextType"]>0: incoming[s["nextType"]].append(s["nanoType"])
for s in st:
    if s["nanoType"] not in choices and s["nanoType"] not in incoming: print("UNREFERENCED from choices/next:",s["nanoType"],s["label"],s["resource"])