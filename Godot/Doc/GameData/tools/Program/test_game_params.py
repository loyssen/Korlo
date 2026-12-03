"""参数导出契约；所有 CLI 测试只写临时目录。"""
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

import data_converter as converter


class GameParamsTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        (self.root / 'src').mkdir()
        self.table = {'name': '参数', 'fields': [
            {'id': 'n', 'name': '名称', 'type': 'text'},
            {'id': 't', 'name': '数值类型', 'type': 'singleSelect', 'options': [
                {'id': str(i), 'name': name} for i, name in enumerate(
                    ['整型', '单精度小数', '双精度小数', '布尔', '文本', 'int', 'float', 'double', 'bool', 'string'])]},
            {'id': 'v', 'name': '值', 'type': 'text'}], 'records': []}
        self.mapping = {'name': '映射', 'fields': [
            {'id': 'a', 'name': '表', 'type': 'text'}, {'id': 'b', 'name': '类', 'type': 'text'}], 'records': []}
        self.cfg = {'source_dir': 'src', 'class_map_file': 'src/map.duowei',
                    'game_params': {'table': '参数', 'name_field': '名称', 'type_field': '数值类型', 'value_field': '值'},
                    'output': {'json': 'json', 'cs': {'actor_data': 'cs/actor', 'core': 'cs/core', 'enum': 'cs/enum'}}}
        self.write()

    def write(self):
        for path, obj in [('src/params.duowei', self.table), ('src/map.duowei', self.mapping), ('config.json', self.cfg)]:
            (self.root / path).write_text(json.dumps(obj, ensure_ascii=False), encoding='utf-8')

    def rows(self, rows):
        self.table['records'] = [{'id': str(i), 'values': {'n': n, 't': t, 'v': v}} for i, (n, t, v) in enumerate(rows)]
        self.write()

    def run_cli(self, only=None):
        self.write()
        command = [sys.executable, str(Path(converter.__file__).resolve()), '--config', str(self.root / 'config.json')]
        if only:
            command += ['--only', only]
        return subprocess.run(command, text=True, capture_output=True)

    def sentinel(self):
        for name in ('json/old.json', 'cs/actor/Old.cs'):
            p = self.root / name
            p.parent.mkdir(parents=True, exist_ok=True)
            p.write_text('original', encoding='utf-8')

    def assert_preserved(self):
        for name in ('json/old.json', 'cs/actor/Old.cs'):
            self.assertEqual((self.root / name).read_text(), 'original')
        self.assertFalse((self.root / 'json/GameParams.json').exists())

    def test_all_types_and_option_ids(self):
        self.rows([(str(i), str(i), v) for i, v in enumerate(['-2147483648', '9', '1.25', 'false', '', '2147483647', '0.25', '1e300', True, '中文'])])
        result = self.run_cli()
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        data = json.loads((self.root / 'json/GameParams.json').read_text())
        self.assertEqual([r['Type'] for r in data], ['int', 'float', 'double', 'bool', 'string'] * 2)
        self.assertEqual([r['Value'] for r in data], [-2147483648, 9.0, 1.25, False, '', 2147483647, 0.25, 1e300, True, '中文'])
        self.assertEqual(list(self.root.glob('cs/**/*.cs')), [])

    def test_invalid_values_preserve_outputs(self):
        cases = [('0', None), ('0', '1.5'), ('0', '2147483648'), ('0', '-2147483649'),
                 ('0', True), ('0', float('nan')), ('1', 'NaN'), ('1', 'Infinity'), ('1', '3.5e38'),
                 ('1', float('nan')), ('2', '1e309'), ('2', []), ('3', 'no'), ('3', 1), ('3', ''),
                 ('4', None), ('4', 12), ('unknown', '1')]
        self.sentinel()
        for kind, value in cases:
            with self.subTest(kind=kind, value=value):
                self.rows([('参数', kind, value)])
                result = self.run_cli()
                self.assertEqual(result.returncode, 1, result.stdout + result.stderr)
                self.assertIn('[FAIL]', result.stdout)
                self.assert_preserved()

    def test_missing_value_empty_and_duplicate_names(self):
        self.sentinel()
        for rows in [[('', '0', '1')], [(' ', '0', '1')], [(' 参数', '0', '1')], [('参数 ', '0', '1')], [(None, '0', '1')], [('重复', '0', '1'), ('重复', '0', '2')]]:
            self.rows(rows)
            self.assertEqual(self.run_cli().returncode, 1)
            self.assert_preserved()
        self.rows([('缺值', '0', '1')])
        del self.table['records'][0]['values']['v']
        self.assertEqual(self.run_cli().returncode, 1)
        self.assert_preserved()

    def test_only_json_preserves_cs(self):
        self.sentinel()
        self.rows([('伤害', '0', '10')])
        result = self.run_cli('json')
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        self.assertTrue((self.root / 'json/GameParams.json').exists())
        self.assertEqual((self.root / 'cs/actor/Old.cs').read_text(), 'original')

    def test_only_cs_validates_and_preserves_json(self):
        self.sentinel()
        self.rows([('伤害', '0', None)])
        self.assertEqual(self.run_cli('cs').returncode, 1)
        self.assert_preserved()
        self.rows([('伤害', '0', '10')])
        result = self.run_cli('cs')
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        self.assertEqual((self.root / 'json/old.json').read_text(), 'original')
        self.assertFalse((self.root / 'json/GameParams.json').exists())

    def test_json_output_collision(self):
        self.sentinel()
        self.rows([('伤害', '0', '10')])
        other = {'name': '其他', 'fields': [{'id': 'n', 'name': 'Name', 'type': 'text'}], 'records': []}
        (self.root / 'src/other.duowei').write_text(json.dumps(other))
        self.mapping['records'] = [{'id': 'm', 'values': {'a': '其他', 'b': 'GameParams'}}]
        for only in (None, 'json', 'cs'):
            result = self.run_cli(only)
            self.assertEqual(result.returncode, 1, result.stdout + result.stderr)
            self.assertIn('json 输出名冲突', result.stdout)
            self.assert_preserved()

    def test_bad_configuration(self):
        self.sentinel()
        for key, value in [('table', '不存在'), ('name_field', '不存在'), ('output_name', '../escape')]:
            with self.subTest(key=key):
                original = self.cfg['game_params'].copy()
                self.cfg['game_params'][key] = value
                self.assertEqual(self.run_cli().returncode, 1)
                self.assert_preserved()
                self.cfg['game_params'] = original


if __name__ == '__main__':
    unittest.main()
