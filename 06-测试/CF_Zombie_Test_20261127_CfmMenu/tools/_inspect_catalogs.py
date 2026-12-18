import json,sys
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
D=Path(__file__).resolve().parent.parent/"data"/"mb_dump"
for c in ["CFDamageRules","CFSubtletyHeroData","CFAsceticHeroData","CFNanoAssets","CFNanoNativeAssets","CFNanoHeroSkillArt","CFNanoHeroWeaponHudArt","CFNanoOriginalHudArt","CFNanoCombatArt","CFNanoCombatAudio","CFNanoUnityFxAssets","CFCombatHUDArt","CFClassicMatchArt","CFClassicHeroFxAssets","CFHeroWeaponEffects","CFHeroWeaponMount","CFZombieSkillNoticeCatalog","CFZombieFxCatalog","CFRadarMap","CFSpecialWeapon","CFMuzzleFlash","CFScopedView","CFNanoGrenadeLauncher"]:
    fs=sorted((D/c).glob("*.json"))
    if not fs: print("==",c,"NONE"); continue
    d=json.loads(fs[0].read_text(encoding="utf-8"))
    print("==",c,len(fs),"files; first",fs[0].name,"keys",len(d))
    for k,v in d.items():
        if k in ("m_GameObject","m_Enabled","m_Script","m_Name"): continue
        s=json.dumps(v,ensure_ascii=False)
        print("   ",k,"=",s[:230]+("..." if len(s)>230 else ""))