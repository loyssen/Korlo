"""验证门禁失败路径，避免迁移后将失败误报为通过。"""
import contextlib
import io
import sys
import unittest
from unittest.mock import patch
import gate


class GateTests(unittest.TestCase):
    def test_nonzero_exit_is_preserved(self):
        with contextlib.redirect_stdout(io.StringIO()), self.assertRaises(gate.GateError) as caught:
            gate.run([sys.executable, "-c", "import sys; print('失败'); sys.exit(7)"])
        self.assertEqual(7, caught.exception.code)

    def test_timeout_fails(self):
        with contextlib.redirect_stdout(io.StringIO()), self.assertRaises(gate.GateError) as caught:
            gate.run([sys.executable, "-c", "import time; time.sleep(10)"], timeout=0.1)
        self.assertEqual(124, caught.exception.code)

    def test_engine_error_even_with_zero_exit_fails(self):
        for output in ("ERROR: broken", "ok\nERROR: broken", " SCRIPT ERROR: broken", "Unhandled exception"):
            with self.subTest(output=output), patch.object(gate, 'run', return_value=output):
                with self.assertRaises(gate.GateError):
                    gate.run_demo('C:/Program Files/Godot/Godot.exe')

    def test_probe_arguments_are_separate_and_path_is_not_shell_split(self):
        with patch.object(gate, 'run', return_value='ok') as run:
            gate.run_demo('C:/Program Files/Godot/Godot.exe', '--', '--actor-contract-probe')
        command = run.call_args.args[0]
        self.assertEqual('C:/Program Files/Godot/Godot.exe', command[0])
        self.assertEqual(['--', '--actor-contract-probe'], command[-2:])
        self.assertEqual(90, run.call_args.kwargs['timeout'])

    def test_missing_marker_fails(self):
        with self.assertRaises(gate.GateError):
            gate.require('unrelated', '[GameParams] PASS', '缺少参数契约')


if __name__ == '__main__':
    unittest.main()
