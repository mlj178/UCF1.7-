# 停用提示：避免误用首版方案覆盖游戏文件。
Write-Host "首版卸载脚本已停用。请使用 ucf_mod 控制台部署页的卸载/还原功能（deploy_mod.py --uninstall），它会按部署清单恢复 globalgamemanagers 并删除新增文件。"
Write-Error "首版卸载脚本已停用。请使用 ucf_mod 控制台部署页的卸载/还原功能（deploy_mod.py --uninstall），它会按部署清单恢复 globalgamemanagers 并删除新增文件。"
exit 2
