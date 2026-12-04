
import sys, os, json, math, glob
ROOT = "D:/trae_project/ucf1.7-modifier/06-测试/ucf_mod"
sys.path.insert(0, os.path.join(ROOT, "app", "core"))
sys.path.insert(0, os.path.join(ROOT, "app", "tabs", "record"))
import ucf_sample, ucf_rec

rec_dir = os.path.join(ROOT, "data", "maps", "_inbox", "rec")
files = sorted(glob.glob(os.path.join(rec_dir, "*.jsonl")), key=os.path.getmtime)[-10:]

def offpath(rows, res, thr=0.25):
    raw = [(s["x"], s["y"], s["z"]) for s in rows]
    nodes = [n for pc in res["pieces"] for n in pc["nodes"]]
    bad = 0
    for n in nodes:
        dh = min(math.hypot(n[0]-q[0], n[2]-q[2]) for q in raw)
        if dh > thr: bad += 1
    return bad, len(nodes)

for p in files:
    hdr, rows, jumps, bots, end = ucf_sample.split_file(p)
    res = ucf_rec.analyse(rows, events=jumps)
    if not res.get("ok"):
        print(os.path.basename(p), "FAIL", res.get("why")); continue
    bad, tot = offpath(rows, res)
    print("%s | dist %.1f | nodes %d edges %d pieces %d jumps %d drops %d gaps %d spikes %d | offpath %d/%d | dev %.2f" % (
        os.path.basename(p)[-22:], res["dist"], res["nodes"], res["edges"],
        len(res["pieces"]), len(res["jumps"]), len(res["drops"]), len(res["gaps"]),
        res["spikes"], bad, tot, res["max_dev"]))
    print("     " + " | ".join("t%.1f l3=%.2f dy%+.2f %s" % (j["t"], j["l3"], j["b"][1]-j["a"][1], j["kind"]) for j in res["jumps"]))
