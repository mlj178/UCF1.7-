import pandas as pd, sys
sys.stdout.reconfigure(encoding="utf-8")
D=__import__("pathlib").Path(__file__).resolve().parent.parent/"data"
df=pd.read_csv(D/"unity_object_index.csv")
want=["CFCharacterRoster","CFZombieCatalog","CFNanoHeroCatalog","CFSubtletyHeroData","CFAsceticHeroData","CFDamageRules","CFZombieFxCatalog","CFNanoAssets","CFNanoNativeAssets","CFArsenalCatalog","CFArsenalItem","CFHeroWeaponMount","CFHeroFxLibrary","CFNanoHeroSkillArt","CFNanoHeroWeaponHudArt","CFNanoOriginalHudArt","CFCombatHUDArt","CFClassicMatchArt","CFClassicHeroFxAssets","CFNanoCombatArt","CFNanoCombatAudio","CFBotDismemberment","CFBotAgent","CFBotAnimation","CFBotHitbox","CFBotWeaponVisual","CFCharacterRoster","CFZombieSkillNoticeCatalog","CFRadarMap","CFPlayerLegModel","CFArmModelSkin","CFTeamMember","CFHeroWeaponEffects","CFNanoHeldAnchor","CFNanoNativeNode","CFSpecialWeapon","CFScopedView","CFClassicMatchArt","CFBots.CFRadarMap"]
for w in want:
    sub=df[df.script_class.fillna("").str.endswith("."+w) | (df.script_class==w)]
    if len(sub)==0: print("==",w,"NONE"); continue
    print("==",w,len(sub),"total_bytes",sub.byte_size.sum()); print(sub[["source_file","path_id","name","script_class","byte_size"]].head(12).to_string(index=False,max_colwidth=80))