#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Generate appendix Markdown tables from data/*.csv."""
import csv, json, sys
from pathlib import Path
from collections import OrderedDict
DOC=Path(__file__).resolve().parent.parent; DATA=DOC/"data"
sys.stdout.reconfigure(encoding="utf-8")
def rows(name): return list(csv.DictReader(open(DATA/name,encoding="utf-8-sig")))
def fmt(v,n=2,trim=True):
    if v in (None,""): return ""
    try:
        x=float(v); s=f"{x:.{n}f}"
        if trim: s=s.rstrip("0").rstrip(".")
        if s=="-0": s="0"
        return s
    except Exception:
        return str(v).replace("|","\\|").replace("\n"," ")
def esc(x): return str(x).replace("|","\\|").replace("\n"," ")
def table(headers, rs):
    out=["| "+" | ".join(headers)+" |","| "+" | ".join(["---"]*len(headers))+" |"]
    for r in rs: out.append("| "+" | ".join(esc(x) for x in r)+" |")
    return "\n".join(out)
def P(s=""): L.append(s)
L=[]
P("# 附录 · 数据表与对象索引")
P()
P("> 本附录由 tools/build_appendix.py 从 data/ 的 CSV/JSON 自动生成。原始游戏目录只读；数值来自离线序列化解析，不代表实机运行观察。完整字段、浮点原值、PPtr、图标与模型引用见同名 CSV。")
P()
P("## 1. 数据文件索引")
P()
P(table(["文件","内容","行数/规模"],[
["data/file_inventory.csv","255 个文件的相对路径、大小与时间戳","255"],
["data/unity_object_index.csv","146,074 个 Unity 对象的源文件、pathID、类型、名称、脚本类、字节数","146074"],
["data/characters_roster.csv","CFCharacterRoster 的 9 个条目 × 2 阵营视觉","18"],
["data/heroes_catalog.csv","CFNanoHeroCatalog 的 18 个启用档案","18"],
["data/zombie_stages.csv","CFZombieCatalog 全部阶段","96"],
["data/zombie_utilities.csv","CFZombieUtilities 的 3 个技能用外观条目","3"],
["data/zombie_skill_notices.csv","CFZombieSkillNotices 原始技能提示表","156"],
["data/weapons_all_resources.csv","resources.assets 的 91 个 Weapon_SO 全字段","91"],
["data/weapons_catalog_61.csv","CFArsenalCatalog 的 61 个条目及对应数值","61"],
["data/weapons_not_in_catalog.csv","其余 30 个 Weapon_SO 与运行时引用线索","30"],
["data/weapons_sharedassets2_legacy.csv","sharedassets2 的 7 个演示用 Weapon_SO","7"],
["data/damage_rules.csv","CFDamageRules 61 条部位倍率、护甲穿透与距离衰减","61"],
["data/maps.csv","12 个场景的角色、资源体量和 CFBotMatch 计数","12"],
["data/localization_catalog.raw.json","resources.assets#15089 的 Catalog 文本，1032 条 vi/en/zh","318296 字节"],
["data/arm_model_skins.json / .csv","CFArmModelSkin 12 个资源及骨骼名","12 / 24"],
["data/scene_dump/level*.json","场景根节点、CFMapInfo、CFBotMatch、CFSourceMarker 等原始字段","12 文件"],
["data/unity_files_summary.json","按序列化文件统计的类型和 MonoBehaviour 类","36 文件"],
["data/hashes_sha256.csv","关键文件 SHA-256","9"]]))

maps=rows("maps.csv")
P()
P("## 2. 地图与场景")
P()
P(table(["场景","CFM 菜单标题","场景资源路径","角色","sourceMap / mapScale","GR/BL 出生点","巡逻点","GR/BL yaw 数"],[
[r["level_file"],r["cfm_map_title"] or "—",r["scene_path"],r["role"],(r["sourceMap"]+" / "+fmt(r["mapScale"],4)) if r["sourceMap"] else "—",r["grSpawns_count"]+"/"+r["blSpawns_count"],r["patrolPoints_count"],r["grYaw_count"]+"/"+r["blYaw_count"]] for r in maps]))
P()
P("### 2.1 场景与配对资源体量")
P()
P(table(["场景","level 字节","level.resS 字节","sharedassets 字节","sharedassets.resS 字节","配对 sharedassets 关键对象"],[
[r["level_file"],r["level_bytes"],r["level_resS_bytes"],r["sharedassets_bytes"],r["sharedassets_resS_bytes"],"Mesh "+r["shared_Mesh"]+" · Material "+r["shared_Material"]+" · Texture2D "+r["shared_Texture2D"]+" · AudioClip "+r["shared_AudioClip"]+" · NavMeshData "+r["shared_NavMeshData"]] for r in maps]))
P()
P("### 2.2 场景内的源地图标记")
P()
P("CFAssault/CFQQWorkshop 的 CFSourceMarker 字段为 sourceClass、sourceName、sourcePosition、dimensions，属于从原 CF 地图保留的对象记录。来源为 data/scene_dump/。")
P()
P("~~~text")
for line in [
"level1  CFAssault.CFSourceMarker×20  GameStartPoint×16, DefaultCamera×2, WorldEndPoint×2",
"level6  CFAssault.CFSourceMarker×20  GameStartPoint×16, DefaultCamera×2, WorldEndPoint×2",
"level7  CFAssault.CFSourceMarker×20  GameStartPoint×16, DefaultCamera×2, WorldEndPoint×2",
"level8  CFAssault.CFSourceMarker×48  GameStartPoint×16, CSubGravityZone×16, PolyGrid×6, ScaleSprite×4, Door×2, WorldEndPoint×2, DefaultCamera×2",
"level9  CFAssault.CFSourceMarker×26  GameStartPoint×16, ScaleSprite×6, DefaultCamera×2, WorldEndPoint×2",
"level10 CFQQWorkshop.CFSourceMarker×181  GameStartPoint×80, DamageSite×41, Light×20, UCCNanoTerminatorRandomBox×18, SpecialFX×4, 信号与设置类余量；CFCampPoint×16；CFEerieLampFlicker×1",
"level11 CFQQWorkshop.CFSourceMarker×942  DamageSite×116, UCCLocationObject×92, GameStartPoint×80, UCCSignalTimer_Delayed×78, UCCSignalLogicGate_Branch×71, UCCSignalReceiver_DropWeapon×67, UCCSignalReceiver_DamageSite×56, Light×50, UCCSignalLogicGate_Not×42, UCCInvisibleWall×40, UCCSignalReceiver_Message×34, UCCSignalReceiver_Portal×24, 其余信号/门/梯子/设置类；CFSourceLadder×7"]: P(line)
P("~~~")
chars=rows("characters_roster.csv")
P()
P("## 3. 人物角色（CFCharacterRoster）")
P()
P("每个条目在两阵营各有一份视觉配置。Arm_MAN_* 与 Arm_WOMAN_* 是性别化的一人称手臂骨架，不能直接等同于完整身体模型。原生模型名来自 CFBotAnimation.native 指向的 CFCharacterPlayer 所在 GameObject。")
P()
pairs=OrderedDict()
for r in chars: pairs.setdefault(r["id"],{})[r["team"]]=r
P(table(["#","id","原始 label","GR bot prefab → BL bot prefab","手臂皮肤（GR / BL）","头像与 HUD 资源"],[[g["entry_index"],g["id"],g["label"],g["bot_prefab_gameobject"]+" → "+b["bot_prefab_gameobject"],(g["arm_skin_source"] or "默认 prefab")+" / "+(b["arm_skin_source"] or "默认 prefab"),"Resources: "+g["portrait_texture_key"]+" ; HUD: "+g["hp_background_sprite"]+" / "+g["hp_fill_sprite"]+" / "+g["hp_line_sprite"]] for g,b in [(v["GR"],v["BL"]) for v in pairs.values()]]))
P()
P("### 3.1 两阵营模型与材质细目")
P()
P(table(["阵营","bot prefab","原生模型对象","腿/动画挂点","手臂网格（实际顺序 hand / arm）","材质 arm / hand","前臂资源"],[
[r["team"],r["bot_prefab_gameobject"],r["native_model_name"],r["legs_gameobject"],r["arm_meshes"],r["arm_material"]+" / "+r["hand_material"],r["arm_skin_source"] or "默认 prefab"] for r in chars]))
P()
P("### 3.2 仅确认 HUD 美术的名称")
P()
P("CFNanoCombatArt.roles（resources.assets#85333）保存 30 个角色或职业的 HP 条背景、线条、受击特效纹理。以下名称出现在该表，却不在 CFCharacterRoster、CFArsenalCatalog 或 CFNanoHeroCatalog：仅确认 HUD 贴图存在，未确认对应可玩模型。")
P()
P("CNSoldier、Commando、Esports_Yun、FoxHawl_Deneb、NewSas、NewSwat、White_Wolf、Woman、NewOmoh、FoxHawl（与名册 FoxHowl 拼写不同）、Hero、HeroWoman、MasterHero、MasterHunter 等美术名。示例贴图：HP_FLINE_CNSOLDIER、HP_FBG_Commando、HP_FLINE_Esports_Yun、HP_FBG_FoxHowl_Deneb、HP_FBGEFFECT_NEW_SAS、HP_FBG_White_Wolf、HP_FBG_WOMAN。")
P()
heroes=rows("heroes_catalog.csv")
P("## 4. 英雄档案（CFNanoHeroCatalog，18 条）")
P()
P("damage 与 heavyDamage 是档案近战轻击/重击字段，gunDamage 是远程字段，cooldown 是档案冷却字段。实际规则会用 CFNanoOriginalRules 与专门技能类覆盖，见 03 文档。")
P()
P(table(["kind","枚举名","中文名","越南文/游戏 label","女","定位","档案伤害 轻/重","gunDamage","fireInterval","capacity","pellets","normalRate/heavyRate","cooldown","默认规则有效HP","主 Weapon_SO"],[
[r["kind"],r["enumName"],r["zh_label"] or "（无本地化）",r["label"],"是" if r["female"]=="True" else "否",("远程" if r["ranged"]=="True" else ("副形态远程" if r["alternateRanged"]=="True" else "近战/特殊")),fmt(r["damage_profile"])+"/"+fmt(r["heavyDamage_profile"]),fmt(r["gunDamage_profile"]),fmt(r["fireInterval"],3),r["capacity"],r["pellets"],fmt(r["normalRate"])+"/"+fmt(r["heavyRate"]),fmt(r["cooldown_profile"]),r["effective_HP_default_originalRules"],r["weapon_SO"]] for r in heroes]))
P()
P("### 4.1 英雄模型、手部、备用形态、武器与音效")
P()
P(table(["枚举名","body","hands / held","备用形态 hands | held","arms / 材质","音效字段"],[
[r["enumName"],r["body"],r["hands"]+" / "+r["held"],(r["alternateHands"]+" | "+r["alternateHeld"]).strip(" |") or "—",(r["arms_skin"] or "—")+"；"+r["armMaterial"]+" / "+r["handMaterial"],"；".join(x for x in [("proj:"+r["projectileSound"]) if r["projectileSound"] else "",("impact:"+r["impactSound"]) if r["impactSound"] else "",("utility:"+r["utilitySound"]) if r["utilitySound"] else "",("swings:"+str(len([s for s in r["swings"].split(";") if s]))) if r["swings"] else ""] if x)] for r in heroes]))
P()
loc=json.loads((DATA/"localization_catalog.raw.json").read_text(encoding="utf-8"))["entries"]
locmap={e["source"]:e for e in loc}
P("### 4.2 有档案的 18 个英雄：技能提示对照")
P()
P(table(["枚举名","中文名","skillClip","提示原文","en","zh"],[
[r["enumName"],r["zh_label"],r["skillClip"] or "—",r["skillHint"],locmap.get(r["skillHint"],{}).get("en",""),locmap.get(r["skillHint"],{}).get("zh","")] for r in heroes]))
P()
P("### 4.3 仅本地化或 HUD 美术中保留的退役英雄")
P()
P("MasterHunterDragon（龙之猎手）、MasterHunterPhantom（幻影猎手）、MasterHeroTerracotta（兵俑猎手）、HeroVeteran（老兵猎手）均不在 18 条档案，CFNanoHeroCatalog.IsRetired 对这 4 个枚举返回 true。本地化 Catalog 的 CFNanoHeroes.asset 站点仍含它们的名称与技能提示；CFNanoOriginalHudArt、CFNanoHeroWeaponHudArt 还保留对应美术记录。")
P()
zs=rows("zombie_stages.csv")
P("## 5. 生化幽灵、终结者及强化终结者阶段（96 条）")
P()
P("skillId_raw 为阶段表原值，behavior_skill 按 CFZombieStage.BehaviorSkill 映射后的行为号。skill0/skill1 来自 CFZombieSkillNotices 对应 nanoType 的 0/1 槽；空值表示通知表没有该类型条目，不表示阶段没有技能。rank 按 CFZombieCatalog.EvolutionRank 的链式算法重算。")
P()
P(table(["type","rank","next","resource","label / 中文","女","keys","skillId→Behavior","槽位技能 native/标题","addHP","normal/heavy 伤害","normal/heavy 倍率","reach 轻/重","cost 槽0/槽1","选择池"],[
[r["nanoType"],r["evolution_rank"],r["nextType"],r["resource"],r["label"]+" / "+(r["label_zh"] or "—"),"是" if r["female"]=="True" else "否",r["keys"] or "—",r["skillId_raw"]+"→"+r["behavior_skill"],(r["skill0_native"]+"/"+r["skill0_title"] if r["skill0_native"] else "—")+"；"+(r["skill1_native"]+"/"+r["skill1_title"] if r["skill1_native"] else "—"),r["addHP"],fmt(r["normalDamage"])+"/"+fmt(r["heavyDamage"]),fmt(r["normalRate"])+"/"+fmt(r["heavyRate"]),fmt(r["normalReach"])+"/"+fmt(r["heavyReach"]),r["skillCost_slot0_effective"]+"/"+r["skillCost_slot1_effective"],r["selection_pools"] or "—"] for r in zs]))
P()
P("### 5.1 技能外观工具条目（CFZombieUtilities）")
P()
P(table(["nanoType","skillId→Behavior","resource","label","body","hands","用途"],[
["423","9→9","AssassinNano","AssassinNano","AssassinWorld","NanoType_423","BehaviorSkill 9 的击退手雷手持外观，CFZombieUtilitySkills.heldIndex=423"],
["6752","121→121","ViperTerminator","ViperTerminator","—","hands","Viper 钻地/匕首形态手部外观，CFViperZombieSkills.DaggerHands"],
["1674","10→10","DevilTerminator","DevilTerminator","—","—","DevilTerminator 的寄生手雷外观，heldIndex=1674"]]))
P()
P("### 5.2 按 resource 归并")
P()
groups=OrderedDict()
for r in zs: groups.setdefault(r["resource"] or "(空 resource)",[]).append(r)
P(table(["resource","阶段数","nanoType→next","中文名","选择池"],[
[res,str(len(ss)),"；".join(s["nanoType"]+"→"+s["nextType"] for s in ss),next((s["label_zh"] for s in ss if s["label_zh"]),"—"),"/".join(sorted({p for s in ss for p in s["selection_pools"].split(";") if p})) or "—"] for res,ss in groups.items()]))
P()
ws=rows("weapons_catalog_61.csv")
P("## 6. 武器数据")
P()
P("主数值来自 resources.assets 的 91 个 cowsins.Weapon_SO。fireRate 保留原值到小数点后三位；它是资产字段，不能直接当成秒/发。damagePerBullet 与 damagePerHit 分列，近战或特殊物品以 damagePerHit 为主伤害。")
P()
P("### 6.1 CFArsenalCatalog 的 61 个条目")
P()
P(table(["#","目录名","类别","SO pid","fireRate","弹夹","弹丸/发","damagePerBullet","damagePerHit","crit×","attackRange","icon","evidence"],[
[r["catalog_index"],r["catalog_name"],r["category"],r["weapon_so_path_id"],fmt(r["fire_rate"],3),r["magazine_size"],r["bullets_per_fire"],fmt(r["damage_per_bullet"]),fmt(r["damage_per_hit"]),fmt(r["critical_damage_multiplier"]),fmt(r["attack_range"]),r["icon"],r["evidence"]] for r in ws]))
P()
P("### 6.2 不在 CFArsenalCatalog 的 30 个 Weapon_SO")
P()
P(table(["pid","_name","description 类别","style/method","主伤害字段","magazineSize","icon","运行时引用或判断"],[
[r["path_id"],r["display_name"],r["category"],r["shoot_style"]+"/"+r["shoot_method"],"bullet "+fmt(r["damage_per_bullet"])+" / hit "+fmt(r["damage_per_hit"]),r["magazine_size"],r["icon"],r["runtime_usage_refs"] or "该类字段只确认存在于 CFDamageRules AK47.aliases；未发现独立运行时调用"] for r in rows("weapons_not_in_catalog.csv")]))
P()
P("### 6.3 部位倍率、护甲穿透与距离衰减（61 条）")
P()
P(table(["名称","类别","armorPenetration","头","腹","臂","手","腿","脚","falloffStart/End","minimumDamage"],[
[r["name"],r["category"],fmt(r["armorPenetration"]),fmt(r["head"]),fmt(r["abdomen"]),fmt(r["arm"]),fmt(r["hand"]),fmt(r["leg"]),fmt(r["foot"]),fmt(r["falloffStart"])+"/"+fmt(r["falloffEnd"]),fmt(r["minimumDamage"])] for r in rows("damage_rules.csv")]))
P()
P("### 6.4 sharedassets2 的 7 个旧演示 Weapon_SO")
P()
P(table(["pid","m_Name","_name","damagePerBullet","magazineSize","bulletRange","style/method"],[
[r["path_id"],r["asset_name"],r["display_name"],r["damage_per_bullet"],r["magazine_size"],r["bullet_range"],r["shoot_style"]+"/"+r["shoot_method"]] for r in rows("weapons_sharedassets2_legacy.csv")]))
P()
P("## 7. 关键对象与脚本索引")
P()
P("全量对象见 data/unity_object_index.csv。resources.assets 是共享资源池；levelN 与 sharedassetsN.assets 配套。")
P()
P(table(["对象或资源","来源类型","pathID 或数量","用途"],[
["CFCharacterRoster","resources.assets MonoBehaviour","85043","9 条角色名册、双方 bot、腿、手臂、材质、HP Sprite 引用"],
["CFNanoHeroCatalog","resources.assets MonoBehaviour","85337","18 条英雄档案"],
["CFZombieCatalog","resources.assets MonoBehaviour","85344","96 个阶段与 30 个配置选择"],
["CFZombieUtilities","resources.assets 同一脚本类","85348","3 个技能外观条目"],
["CFArsenalCatalog","sharedassets1.assets MonoBehaviour","749","61 个军械库条目，引用 resources.assets 的 Weapon_SO"],
["CFDamageRules","resources.assets MonoBehaviour","85037","61 条部位/护甲/距离规则"],
["CFNanoUnityFxAssets","resources.assets MonoBehaviour","85340","20 条中文属性、126 个特效条目、supplyFal"],
["CFNanoAssets","resources.assets MonoBehaviour","85332","初代 Nano 僵尸模型、手部、武器引用"],
["CFNanoNativeAssets","resources.assets MonoBehaviour","85338","51 个字段：补给箱、音效、HUD、雷达、计数音"],
["CFNanoOriginalHudArt","resources.assets MonoBehaviour","85339","原版 HUD 英雄头像/卡片/计分图及数字贴图"],
["CFNanoHeroSkillArt","resources.assets MonoBehaviour","85335","英雄技能图标与按键映射"],
["CFNanoHeroWeaponHudArt","resources.assets MonoBehaviour","85336","28 条英雄武器 HUD 画稿映射"],
["CFNanoHeroFXBindings / CFZombieNativeSockets","resources.assets TextAsset","14472 / 12537","JSON 文本"],
["CFLocalization/Catalog","resources.assets TextAsset","15089","1032 条 vi/en/zh 本地化 JSON"],
["CFHeroWeaponFX / CFZombieFX","resources.assets CFHeroFxLibrary","85331 / 85345","209 / 260 条特效时间线"],
["Resources 名册","globalgamemanagers ResourceManager","370 条","资源路径到 pathID 的对应，见 resources_container.csv"],
["Weapon_SO（主池）","resources.assets MonoBehaviour","91 个","主要 pid 84949–85009 及 85094 起，见 weapons_all_resources.csv"],
["CFRecoilProfile / CFRecoil","resources.assets MonoBehaviour","54 / 58","后坐力配置与控制器"],
["CFHeroWeaponEffects","resources.assets MonoBehaviour","29","挂在英雄 hands 模型上的特效配置"],
["CFArmModelSkin","resources.assets ScriptableObject","12","85038–85041 四套基础男女手臂，其余英雄专用"]]))
P()
P("### 7.1 resources.assets 的 MonoBehaviour 类分布（按数量节选）")
P()
P(table(["脚本类","数量","说明"],[
["CFAllMeshSource","988","网格来源记录"],["CFNativeWeaponPlayer","558","源武器动画采样"],["CFWeaponMotion","451","源武器骨骼与动画数据，对象很大，仅少量离线试读"],["CFBots.CFNanoHeldAnchor","154","英雄/NPC 手持锚点"],["CFBots.CFSunWuKongScaleTrack","151","孙悟空缩放轨"],["CFWeaponSoundPlayer","95","武器音效绑定播放器"],["CFWeaponSoundSet","93","武器音效集"],["cowsins.Weapon_SO","91","CF 武器资产，另有 sharedassets2 的 7 个演示资产"],["CFZombiePort.CFCharacterPlayer","79","僵尸/第一人称源动画组件"],["CFBots.CFNanoNativeNode","72","原生挂点记录"],["CFTeamViewmodel / CFEngineWeaponBridge / cowsins.WeaponIdentification / CFArsenalItem","67 / 67 / 67 / 66","视图模型、桥接、武器标识与军械库元数据"],["CFPort.CFCharacterPlayer / CFPort.CFMotionLibrary","54 / 26","角色源动画与动作库"],["CFCharacterRoster / CFNanoHeroCatalog / CFZombieCatalog","1 / 1 / 2","核心名册"],["其余","—","见 monobehaviour_counts_by_script.json 与 unity_files_summary.json"]]))
P()
P("### 7.2 反编译输出规模")
P()
P(table(["命名空间或目录","文件数","内容"],[["CFBots","254","菜单、Nano/Zombie/Hero、军械库、HUD 数据、Bots、CfmMenu"],["CFHUD","6","CFClassicHUD、CFKillMarkHUD、CFWeaponSwitchHUD、CFBloodFeedback 等"],["CFMaps","1","CFEerieLampFlicker"],["CFPort","2","CFCharacterPlayer、CFMotionLibrary（英雄/角色源动画）"],["CFZombiePort","2","CFCharacterPlayer、CFMotionLibrary（僵尸源动画）"],["CFQQWorkshop","2","CFSourceMarker、CFSourceLadder"],["CFAssault","3","CFMapExplorer、CFSourceMarker、CFSourceLadder"],["cowsins / .Settings / .Settings.UI","197 / 16 / 5","FPS Engine 底座武器、玩家、UI、设置"],["Assembly-CSharp 根目录","73","CFArsenal*、CFEngine*、CFSpecialWeapon、视图模型、移动组件等"],["CFM.MonkeyKing.Runtime.dll","28 个输出文件","孙悟空运行库：Pawn、金箍棒、技能、VFX、音效、Portal"],["CFPorter.Runtime.dll","20 个输出文件","移植特效/模型描述与运行时（CFFxPlayer、CFAssetManifest 等）"]]))
P()
P("## 8. TextAsset 分组")
P()
P(table(["分组","数量","判读"],[["64 位十六进制名","14929","原始字节，抽查首部为二进制动画/姿态数据"],["Pose_*","50","二进制姿态数据"],["M-*","66","二进制动作数据"],["CFQQ_Demon*","36","二进制，魔神终结者重做相关动作数据"],["CF_KhuVuc13_TDM","2","一份 3,230,148 字节 JSON（导航/跳跃记录），一份 8,152 字节"],["Catalog、CFNanoHeroFXBindings、CFZombieNativeSockets、ClawIndex、provenance、LineBreaking* 等","12","小体量 JSON 或文本"],["合计","15097","resources.assets 中声明的对象字节合计 342,620,428"]]))
P()
P("原始浮点、对象引用和完整枚举以 data/ 下 CSV 与 JSON 为准。")
out=DOC/"附录-数据表与对象索引.md"
out.write_text("\n".join(L),encoding="utf-8")
print("wrote",out,len(L),"lines",out.stat().st_size,"bytes")