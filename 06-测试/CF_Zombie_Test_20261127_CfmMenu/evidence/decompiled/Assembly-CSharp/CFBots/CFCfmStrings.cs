using System.Collections.Generic;

namespace CFBots;

public static class CFCfmStrings
{
	private static readonly Dictionary<string, string[]> strings = new Dictionary<string, string[]>
	{
		{
			"Cài đặt",
			new string[2] { "Settings", "设置" }
		},
		{
			"Ngôn ngữ giao diện",
			new string[2] { "Interface language", "界面语言" }
		},
		{
			"SẢNH CHÍNH",
			new string[2] { "LOBBY", "主大厅" }
		},
		{
			"NHÂN VẬT",
			new string[2] { "CHARACTER", "角色" }
		},
		{
			"CHẾ ĐỘ CHƠI",
			new string[2] { "GAME MODES", "模式选择" }
		},
		{
			"THIẾT LẬP PHÒNG",
			new string[2] { "ROOM SETUP", "房间设置" }
		},
		{
			"NGƯỜI CHƠI",
			new string[2] { "PLAYER", "玩家" }
		},
		{
			"PHÒNG CHƠI OFFLINE",
			new string[2] { "OFFLINE ROOM", "离线房间" }
		},
		{
			"CHỌN PHE",
			new string[2] { "SELECT FACTION", "选择阵营" }
		},
		{
			"NHÂN VẬT ĐANG CHỌN",
			new string[2] { "SELECTED CHARACTER", "当前角色" }
		},
		{
			"Đổi nhân vật",
			new string[2] { "Change character", "更换角色" }
		},
		{
			"VÀO TRẬN",
			new string[2] { "ENTER BATTLE", "进入战斗" }
		},
		{
			"Đổi bản đồ",
			new string[2] { "Change map", "更换地图" }
		},
		{
			"CHẾ ĐỘ ĐANG CHỌN",
			new string[2] { "SELECTED MODE", "当前模式" }
		},
		{
			"Thiết lập phòng",
			new string[2] { "Room setup", "房间设置" }
		},
		{
			"Thiết lập Zombie",
			new string[2] { "Zombie settings", "生化设置" }
		},
		{
			"Chế độ chơi",
			new string[2] { "Game modes", "模式选择" }
		},
		{
			"Quay lại",
			new string[2] { "Back", "返回" }
		},
		{
			"CHƠI CÙNG BOT · OFFLINE",
			new string[2] { "PLAY WITH BOTS · OFFLINE", "人机对战 · 离线" }
		},
		{
			"PHÒNG ĐANG CHỌN",
			new string[2] { "SELECTED ROOM", "当前房间" }
		},
		{
			"Chọn bản đồ",
			new string[2] { "Select map", "选择地图" }
		},
		{
			"CHỌN CHẾ ĐỘ",
			new string[2] { "SELECT MODE", "选择模式" }
		},
		{
			"ĐẤU ĐỘI",
			new string[2] { "TEAM BATTLE", "团队竞技" }
		},
		{
			"ĐẤU TẬP",
			new string[2] { "TRAINING", "训练模式" }
		},
		{
			"Phòng chơi offline",
			new string[2] { "Offline room", "离线房间" }
		},
		{
			"Đóng",
			new string[2] { "Close", "关闭" }
		},
		{
			"Số bot",
			new string[2] { "Bot count", "机器人数量" }
		},
		{
			"Bot phe GR",
			new string[2] { "GR bots", "保卫者机器人" }
		},
		{
			"Bot phe BL",
			new string[2] { "BL bots", "潜伏者机器人" }
		},
		{
			"Độ khó bot",
			new string[2] { "Bot difficulty", "机器人难度" }
		},
		{
			"Giới hạn mạng",
			new string[2] { "Kill limit", "击杀上限" }
		},
		{
			"Thời gian",
			new string[2] { "Time", "时间" }
		},
		{
			"XONG",
			new string[2] { "DONE", "完成" }
		},
		{
			"Tối đa 64 bot + bạn",
			new string[2] { "Up to 64 bots + you", "最多64个机器人及玩家" }
		},
		{
			"Chọn nhân vật cho phe đang chơi.",
			new string[2] { "Choose a character for your faction.", "为当前阵营选择角色。" }
		},
		{
			"Dùng nhân vật mặc định",
			new string[2] { "Use default character", "使用默认角色" }
		},
		{
			"Thiết lập Zombie v4",
			new string[2] { "Zombie v4 settings", "生化v4设置" }
		},
		{
			"Mặc định",
			new string[2] { "Reset", "默认" }
		},
		{
			"Áp dụng bản xem trước",
			new string[2] { "Apply preview", "应用预览" }
		},
		{
			"Đồ họa",
			new string[2] { "Graphics", "画面" }
		},
		{
			"Độ phân giải",
			new string[2] { "Resolution", "分辨率" }
		},
		{
			"Chất lượng",
			new string[2] { "Quality", "画质" }
		},
		{
			"Hiển thị",
			new string[2] { "Display", "显示模式" }
		},
		{
			"Hủy",
			new string[2] { "Cancel", "取消" }
		},
		{
			"Áp dụng",
			new string[2] { "Apply", "应用" }
		},
		{
			"Thấp",
			new string[2] { "Low", "低" }
		},
		{
			"Vừa",
			new string[2] { "Medium", "中" }
		},
		{
			"Cao",
			new string[2] { "High", "高" }
		},
		{
			"Dễ",
			new string[2] { "Easy", "简单" }
		},
		{
			"Khó",
			new string[2] { "Hard", "困难" }
		},
		{
			"Toàn màn hình",
			new string[2] { "Fullscreen", "全屏" }
		},
		{
			"Cửa sổ",
			new string[2] { "Windowed", "窗口" }
		},
		{
			"Số hiệp",
			new string[2] { "Rounds", "回合数" }
		},
		{
			"Thời gian hiệp (giây)",
			new string[2] { "Round time (seconds)", "回合时间（秒）" }
		},
		{
			"Đếm ngược (giây)",
			new string[2] { "Countdown (seconds)", "倒计时（秒）" }
		},
		{
			"HP Nano",
			new string[2] { "Nano HP", "生化幽灵生命值" }
		},
		{
			"HP Terminator",
			new string[2] { "Terminator HP", "终结者生命值" }
		},
		{
			"HP Anh Hùng",
			new string[2] { "Hero HP", "英雄生命值" }
		},
		{
			"Thông số CF",
			new string[2] { "CF rules", "CF规则" }
		},
		{
			"Vai trò khởi đầu",
			new string[2] { "Starting role", "初始身份" }
		},
		{
			"Giáp Nano",
			new string[2] { "Nano armor", "生化护甲" }
		},
		{
			"Tiếp tế",
			new string[2] { "Supply", "补给" }
		},
		{
			"Chọn Hero",
			new string[2] { "Select Hero", "选择英雄" }
		},
		{
			"Nano lây nhiễm",
			new string[2] { "Infection class", "感染类型" }
		},
		{
			"Hóa Anh Hùng khi còn",
			new string[2] { "Hero transformation at", "英雄变身条件" }
		},
		{
			"Thời gian chọn Hero",
			new string[2] { "Hero selection time", "英雄选择时间" }
		},
		{
			"Sát thương chiến binh",
			new string[2] { "Soldier damage", "战士伤害" }
		},
		{
			"Hồi sinh zombie (giây)",
			new string[2] { "Zombie respawn (seconds)", "生化复活时间（秒）" }
		},
		{
			"Ngẫu nhiên",
			new string[2] { "Random", "随机" }
		},
		{
			"Bật",
			new string[2] { "On", "开启" }
		},
		{
			"Tắt",
			new string[2] { "Off", "关闭" }
		},
		{
			"Có",
			new string[2] { "Yes", "是" }
		},
		{
			"Không",
			new string[2] { "No", "否" }
		},
		{
			"Luôn là người",
			new string[2] { "Always human", "始终为人类" }
		},
		{
			"Luôn là Terminator",
			new string[2] { "Always Terminator", "始终为终结者" }
		},
		{
			"Kho vũ khí trong trận",
			new string[2] { "In-match armory", "局内武器库" }
		},
		{
			"Tùy chỉnh bot",
			new string[2] { "Bot settings", "机器人设置" }
		},
		{
			"Tạm dừng",
			new string[2] { "Pause", "暂停" }
		},
		{
			"PC · Chuột và bàn phím",
			new string[2] { "PC · Mouse and keyboard", "PC · 鼠标键盘" }
		},
		{
			"Bản xem trước mô phỏng xác nhận thay đổi trong 15 giây.",
			new string[2] { "Confirm display changes within 15 seconds.", "请在15秒内确认显示设置。" }
		},
		{
			"Giữ thiết lập này? Tự hoàn tác sau 15 giây.",
			new string[2] { "Keep these settings? Reverting in 15 seconds.", "保留此设置？15秒后自动恢复。" }
		},
		{
			"Đã giữ thiết lập trong bản xem trước.",
			new string[2] { "Settings kept.", "已保留设置。" }
		},
		{
			"Đã hoàn tác thay đổi hiển thị mô phỏng.",
			new string[2] { "Display changes reverted.", "已恢复显示设置。" }
		},
		{
			"Hai phe GR / BL tranh điểm. Đạt giới hạn mạng hoặc dẫn điểm khi hết giờ để giành chiến thắng.",
			new string[2] { "GR and BL compete for points. Reach the kill limit or lead when time runs out to win.", "保卫者与潜伏者争夺积分。达到击杀上限或时间结束时领先即可获胜。" }
		},
		{
			"Thử súng và bot. Mở F7 để chỉnh animation, hitbox và giáp. Không giới hạn thời gian hoặc điểm.",
			new string[2] { "Practice weapons and bots. Press F7 for animation, hitbox and armor settings. No time or score limit.", "练习武器与人机对战。按F7调整动作、命中区域和护甲。无时间和积分限制。" }
		},
		{
			"Sinh tồn qua từng hiệp. Súng hạ zombie có hồi sinh, dao kết liễu vĩnh viễn. Nhấn E để hóa Anh Hùng khi đủ điều kiện.",
			new string[2] { "Survive each round. Zombies can respawn after gun kills; melee kills are permanent. Press E to become a Hero when eligible.", "坚持每一回合。枪械击杀的生化幽灵可以复活，近战击杀则无法复活。满足条件时按E变身英雄。" }
		}
	};

	public static string Get(string source)
	{
		if (!strings.TryGetValue(source, out var value))
		{
			return source;
		}
		if (!(CFL10n.Code == "en"))
		{
			if (!CFL10n.Code.StartsWith("zh"))
			{
				return source;
			}
			return value[1];
		}
		return value[0];
	}
}
