import sys,traceback
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent.parent/"tools"/"_pylibs"))
sys.stdout.reconfigure(encoding="utf-8")
print("path ok")
import TypeTreeGeneratorAPI
print("direct",TypeTreeGeneratorAPI.__version__)
try:
    from TypeTreeGeneratorAPI import TypeTreeGenerator
    g=TypeTreeGenerator("6000.6.7f1")
    print("created", g)
    p=Path(__file__).resolve().parent.parent/"tools"/"_pylibs"/"TypeTreeGeneratorAPI"/"TypeTreeGenerator.py"
    print(p.read_text(encoding="utf-8")[:1500])
except Exception: traceback.print_exc()
import UnityPy
from UnityPy.helpers.TypeTreeGenerator import TypeTreeGenerator as T2
print("T2",T2)