import unittest
from pathlib import Path


UI_DIR = Path(__file__).resolve().parent
WINDOW_CONTRACT = UI_DIR / "window_contract.py"
SETTINGS_WINDOW = UI_DIR / "settings_window.py"
INSTALLER_SCRIPT = UI_DIR.parent / "packaging" / "installer.iss"
FRIDA_MANAGER = UI_DIR.parent / "core" / "frida_manager.py"


class VersionMetadataStaticTests(unittest.TestCase):
    def test_application_version_is_2_8(self):
        self.assertIn('APP_VERSION = "v2.8"', WINDOW_CONTRACT.read_text(encoding="utf-8"))

    def test_about_page_shows_contributor_immediately_after_author(self):
        text = SETTINGS_WINDOW.read_text(encoding="utf-8")
        self.assertIn('text="代码贡献者：少年与狗子"', text)
        author_index = text.index('text="修改器作者: 挂呱呱呱"')
        contributor_index = text.index('text="代码贡献者：少年与狗子"')
        game_author_index = text.index('text="游戏原作者：內個_shei_鸭"')
        date_index = text.index('text="更新日期：2026年11月26日"')

        self.assertLess(author_index, contributor_index)
        self.assertLess(contributor_index, game_author_index)
        self.assertLess(game_author_index, date_index)

    def test_about_page_lists_both_qq_groups(self):
        text = SETTINGS_WINDOW.read_text(encoding="utf-8")
        old_index = text.index('text="QQ群: 1095388251"')
        new_index = text.index('text="QQ群: 1130970312"')
        self.assertLess(old_index, new_index)
        self.assertIn('font=("Microsoft YaHei", 12)).pack(pady=(12, 2))', text[old_index:])
        self.assertIn('font=("Microsoft YaHei", 12)).pack(pady=(2, 4))', text[new_index:])

    def test_installer_default_version_is_2_8(self):
        text = INSTALLER_SCRIPT.read_text(encoding="utf-8")
        self.assertIn('#define AppVersion "2.8"', text)
        self.assertIn('版本号默认取 2.8', text)

    def test_runtime_ready_message_reports_2_8(self):
        self.assertIn(
            'message="全功能整合包插件运行时 v2.8 已就绪"',
            FRIDA_MANAGER.read_text(encoding="utf-8"),
        )


if __name__ == "__main__":
    unittest.main()
