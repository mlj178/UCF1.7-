
import sys, os, json, math, glob
ROOT = "D:/trae_project/ucf1.7-modifier/06-测试/ucf_mod"
sys.path.insert(0, os.path.join(ROOT, "app", "core"))
sys.path.insert(0, os.path.join(ROOT, "app", "tabs", "record"))
import ucf_sample, ucf_rec

p = [f for f in glob.glob(os.path.join(ROOT, "data", "maps", "_inbox", "rec", "*.jsonl")) if "230021" in f][0]
hdr, rows, jumps, bots, end = ucf_sample.split_file(p)
samples, spikes = ucf_rec._drop_islands([dict(s) for s in rows])
print("dropped", spikes)
for e in jumps:
    i0, i1 = ucf_rec._event_span(samples, e)
    print("event t=%.2f -> i0=%s i1=%s" % (e["t"], i0, i1),
          "" if i0 is None else "a=(%.2f,%.2f) b=(%.2f,%.2f)" % (
              samples[i0]["x"], samples[i0]["y"], samples[i1]["x"], samples[i1]["y"]))
    if i0 is not None:
        for k in range(i1, min(i1+4, len(samples))):
            print("     k=%d t=%.3f g=%s y=%.2f" % (k, samples[k]["t"], samples[k].get("g"), samples[k]["y"]))
