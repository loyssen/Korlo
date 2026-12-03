"""文档门禁反例回归，使用临时库，不依赖 Obsidian 运行。"""
from pathlib import Path
import tempfile
import unittest
from check_docs import check


class CheckDocsTests(unittest.TestCase):
    def test_source_missing_link_and_template_completed_are_rejected(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            folder = root / 'Doc/GameDevolope/模板'
            folder.mkdir(parents=True)
            header = '---\n类型: 对象说明\n状态: 已实现\n版本: 1\n更新日期: 2026-09-10\n---\n'
            (folder / '对象.md').write_text(header + '[[GameDesign/不存在]]')
            (folder.parent / '对象.md').write_text(header)
            _, errors = check(root)
            self.assertTrue(any('不能默认完成' in e for e in errors))
            self.assertTrue(any('来源策划' in e for e in errors))
            self.assertTrue(any('匹配 0' in e for e in errors))

    def test_real_design_cannot_keep_placeholder_source(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            folder = root / 'Doc/GameDevolope'
            folder.mkdir(parents=True)
            (folder / '系统.md').write_text('---\n类型: 系统设计\n状态: 已实现\n版本: 1\n更新日期: 2026-09-10\n来源策划: "[[GameDesign/<对应策划路径>]]"\n---\n')
            _, errors = check(root)
            self.assertTrue(any('占位' in error for error in errors))

    def test_explicit_source_and_placeholders_and_hidden_files(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            folder = root / 'Doc/GameDevolope'
            folder.mkdir(parents=True)
            plan = root / 'Doc/GameDesign'
            plan.mkdir()
            header = '---\n类型: 对象说明\n状态: 策划中\n版本: 1\n更新日期: 2026-09-10\n'
            (plan / '实体.md').write_text(header + '---\n')
            (folder / '实体.md').write_text(header + '来源策划: "[[GameDesign/实体]]"\n---\n')
            (root / 'Doc/.trash').mkdir()
            (root / 'Doc/.trash/错误.md').write_text('[[不存在]]')
            (folder / '模板').mkdir()
            (folder / '模板/实体.md').write_text(header.replace('2026-09-10', '<填写 YYYY-MM-DD>') + '---\n[[GameDesign/<实体名>]]')
            _, errors = check(root)
            self.assertEqual([], errors)


if __name__ == '__main__':
    unittest.main()
