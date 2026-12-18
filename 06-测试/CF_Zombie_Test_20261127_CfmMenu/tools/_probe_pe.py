import sys,pefile
sys.stdout.reconfigure(encoding='utf-8')
for f in [r'D:\BaiduNetdiskDownload\CF_Zombie_Test_20261127_CfmMenu\CF_Zombie_Test_20261127_CfmMenu\CrossFire.exe']:
    pe=pefile.PE(f,fast_load=True); print(hex(pe.FILE_HEADER.Machine),pe.FILE_HEADER.Machine, pe.OPTIONAL_HEADER.Magic)