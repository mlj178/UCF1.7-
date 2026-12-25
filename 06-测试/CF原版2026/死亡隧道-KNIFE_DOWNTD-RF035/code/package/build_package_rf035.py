#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Assemble default-off RF035 ucf_mod gamepatch pack and project manifest."""
import hashlib, json, shutil, sys, time
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
UCF=ROOT.parent.parent/'ucf_mod'
sys.path.insert(0,str(UCF/'app'/'core'))
import roster_compose as RC
PACK_ID='14_KnifeDownTD035死亡隧道035'
PACK=UCF/'run'/'gamepatch'/PACK_ID
DESERT='Assets/Scenes/TeamDeath/Desert205.unity'
KNIFE='Assets/Scenes/Special/KnifeDownTD035.unity'

def sha(b): return hashlib.sha256(b).hexdigest()

def main():
    game=ROOT/'output'/'game'/'UnityCrossFire_Data'
    files=['level13','sharedassets13.assets','sharedassets13.assets.resS']
    orig=RC.compose((ROOT.parent.parent/'ucf_mod'/'run'/'payload'/'roster_base'/'globalgamemanagers').read_bytes(),[])
    desired=RC.compose(orig,[DESERT,KNIFE])
    # sanity: current known composition checkpoints
    assert sha(orig)=='755cee4074f5cc11385bc939fc74e04adcedc87078c98516bb9b961718e6cf6a'
    assert sha(RC.compose(orig,[DESERT]))=='e319a3176b8d4da2ed254611d6a20eb97b7d906a743d2313a1746dd4e7247086'
    assert RC.parse_bs(next(o for o in next(v for v in __import__('UnityPy').load(desired).files.values() if hasattr(v,'objects')).objects.values() if o.type.name=='BuildSettings').get_raw_data())[1][-2:]==[DESERT,KNIFE]
    pkgdata=PACK/'UnityCrossFire_Data'; origdir=PACK/'orig'/'UnityCrossFire_Data'
    if PACK.exists():
        # refresh only our own known pack
        for f in ['level13','sharedassets13.assets','sharedassets13.assets.resS','globalgamemanagers']:
            p=pkgdata/f
            if p.exists(): p.unlink()
    pkgdata.mkdir(parents=True,exist_ok=True); origdir.mkdir(parents=True,exist_ok=True)
    (pkgdata/'globalgamemanagers').write_bytes(desired); (origdir/'globalgamemanagers').write_bytes(orig)
    (ROOT/'output'/'game'/'UnityCrossFire_Data'/'globalgamemanagers').write_bytes(desired)
    entries=[]
    roles={'level13':'新增地图场景（独立第14条，RF035模板骨架改写，含碰撞载体/16出生点/天空/自有小地图/水体渲染槽）','sharedassets13.assets':'新增地图资源（RF035网格、材质、贴图引用、URP兼容补丁、自有小地图）','sharedassets13.assets.resS':'新增贴图流（RF035原始解码RGBA贴图等）'}
    # R0 (2026-12-20 首版已由用户部署验收) hashes; R1 is a legitimate in-place upgrade of our own new files.
    r0_hashes={
        'level13':['62ac502d317000e46fc34b4e662d0163f2ed7874486f9f3edc31feab886e8571','6ec526861958f6164f67e1504445022f80a11076ffae436395ed36df925c5994','f0f95cf021bf3086cc32b509a4d79d262f9f186d17e20fb82b367766f6b0cff6','a56c8532e8d63c79861eb7fc9863253aef6c1740ac85921589229bbc66f434f0','e43ef4903543f97aa27fc1007af2683c4337667ea3d0e4944176b8fadee0001e','ce1a3db997d142b70c21de04798a785b0e0a6c748b84667e72781186920455c8','fa54a27aa40f7121d7ffe1d75eedf5a6a09af19dc978b259605836261b8b92a7','d69b0d6bdb525a5366fa580d9b408e2a26a9d4b6cc8575e211cd3bb1d09d93a6'],
        # 2026-12-25 R27：原 R22 成品（1830228B）换成 PhysicsBSP 独立碰撞，允许原地升级。
        'sharedassets13.assets':['6df11d69b098e28d8d185d5458dae82d14eca069233face66d67c03f305a29de','895a70b0682f78d0ca1d121a470dd1c802c1922a5250fc9d1f7e073c740a41c1','fab6e3037d8adc0e1ec1f4be1c8b497ff0fd13f06e2fb5c0e9f6cce57586d06d','559c993a95c7caa99f0e9fed8fb1f79171fb8685949c64625302dfdb405783a4','0ad711f688dd4558d7868be92a436e90e435e6e205c16c399a2f20c3b16c09be','24ac8e2abcaa017f16472b8ddf02b1434e121a7645a2f49505094290bdc5cf09',
                              # 2026-12-25 R27 穹顶 Shader 悬空（天空洋红）的中间产物，允许官方部署器原地升到 R28。
                              'f15f324c3f3ce05b7a430e2788e51ea421e137d33099b5e6bac8891e973c10c9'],
        'sharedassets13.assets.resS':['9e0cfc2a62503a48029a0ac287f95b176f0e95c8bb52566c87c374dd58f4f352','145fcbf13d6dd2aad9a44c585999753aa35078bc138e28bc3e940e5632451805','2dae1813e472d694d3b75671a50c3f9f9cc70a540a0bbd7ce34df57790c05d02'],
    }
    for f in files:
        src=game/f; dst=pkgdata/f
        if not src.is_file(): raise FileNotFoundError(src)
        shutil.copyfile(src,dst); b=dst.read_bytes()
        ent={'path':'UnityCrossFire_Data/'+f,'bytes':len(b),'sha256':sha(b),'role':roles[f],'orig':None}
        reps=[h for h in r0_hashes.get(f,[]) if len(h)==64 and h!=sha(b)]
        if reps: ent['replaceable_sha256']=reps
        entries.append(ent)
    # shared composite roster
    entries.append({'path':'UnityCrossFire_Data/globalgamemanagers','bytes':len(desired),'sha256':sha(desired),'role':'公共场景名册：在原始12条上按启用地图合成；RF035贡献 Special/KnifeDownTD035','orig':{'bytes':len(orig),'sha256':sha(orig)},'orig_file':'orig/UnityCrossFire_Data/globalgamemanagers','roster':{'contribution':KNIFE,'order':206}})
    doc={'schema':1,'id':PACK_ID,'no':14,'level':'level13','scene':'KnifeDownTD035','label':'死亡隧道035','kind':'game-body','switch':'map_knife035','default_enabled':False,
         'inject':{'game_mode':2,'game_mode_name':'Special','label':'死亡隧道035','position':'append'},'requires':{'game':'UnityCrossFire 1.7.1','gameassembly_md5':'fab04426db6a014c0129ef2001530908'},'files':entries,
         'registry':'不改 sharedassets0.assets；由 ucf_mod 插件在地图开关 map_knife035 打开、且经控制台启动时，把 KnifeDownTD035 / 死亡隧道035 追加到 Team=2 特殊战 MapAsset 列表末尾；规则全用原生。',
         'notes':['原始 RF035 无任何人机路线；本包不生成路线、不自动加人机。','水体用 UCF 原生 resources.assets 的 Material GrimReaperWater001(Custom/Water) 直接挂载，不新增规则。','上重力区经用户确认原版无体感，本包按普通下落，不实现失重。','globalgamemanagers 为共享名册，由 deploy_mod.py 从 run/payload/roster_base 原始12条基线按启用地图合成，禁止单包覆盖别家贡献。'],
         'updated_at':time.strftime('%Y-%m-%d %H:%M:%S')}
    (PACK/'patch.json').write_text(json.dumps(doc,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    # project output manifest
    rec={'generated_at':time.strftime('%Y-%m-%d %H:%M:%S'),'pack_id':PACK_ID,'pack_dir':str(PACK),'roster':{'baseline_sha256':sha(orig),'current13_reference_sha256':'e319a3176b8d4da2ed254611d6a20eb97b7d906a743d2313a1746dd4e7247086','composed_two_sha256':sha(desired),'scenes':RC.parse_bs(next(o for o in next(v for v in __import__('UnityPy').load(desired).files.values() if hasattr(v,'objects')).objects.values() if o.type.name=='BuildSettings').get_raw_data())[1]},'files':[]}
    for f in files+['globalgamemanagers']:
        b=(game/f).read_bytes(); rec['files'].append({'file':f,'bytes':len(b),'sha256':sha(b),'pack_copy_equal':(pkgdata/f).read_bytes()==b})
    (ROOT/'output'/'manifest.json').write_text(json.dumps(rec,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    print('pack',PACK,'files',len(entries)); 
    for e in entries: print(e['path'],e['bytes'],e['sha256'][:16], 'roster' if e.get('roster') else '')
    print('roster baseline',sha(orig)); print('current13',sha(RC.compose(orig,[DESERT]))); print('desired14',sha(desired))
    return 0
if __name__=='__main__': raise SystemExit(main())
