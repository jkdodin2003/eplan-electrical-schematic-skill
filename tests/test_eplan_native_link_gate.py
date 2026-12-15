import importlib.util
import unittest
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch

p = Path(__file__).resolve().parents[1] / "skills/eplan-electrical-schematic/scripts/pdf_object_gate.py"
s = importlib.util.spec_from_file_location("native_gate", p)
gate = importlib.util.module_from_spec(s)
s.loader.exec_module(gate)


class NativeEplanGate(unittest.TestCase):
    def classify(self, javascript, *, approved=True, mode="/Fit", profile=True, goto_page=1, next_extra=None):
        class Ref:
            idnum = 11
            def get_object(self):
                return self
        action = {"/S":"/GoTo", "/D": [Ref(), mode],
                  "/Next": {"/S":"/JavaScript", "/JS":javascript, **(next_extra or {})}}
        fake = SimpleNamespace(get_page_number=lambda _: goto_page)
        with patch.object(gate, "has_eplan_2022_marker_definition", return_value=profile, create=True):
            page, target = gate.destination(fake, {"/A":action}, allow_eplan_marker=approved)
        self.assertEqual(page, goto_page + 1)
        return gate.check_target(target, (100, 100, 150, 150))

    def test_native_rectangle_wholly_inside(self):
        self.assertEqual(self.classify("highlight(1, [110, 115, 140, 145]);\n")[0], "PASS")

    def test_same_page_wrong_object(self):
        self.assertEqual(self.classify("highlight(1, [210, 215, 240, 245]);")[0], "FAIL")

    def test_too_broad_even_with_center_inside(self):
        self.assertEqual(self.classify("highlight(1, [50, 50, 200, 200]);")[0], "FAIL")

    def test_page_disagreement(self):
        with self.assertRaises(ValueError):
            self.classify("highlight(0, [110, 115, 140, 145]);")

    def test_trailing_statement(self):
        with self.assertRaises(ValueError):
            self.classify("highlight(1, [110, 115, 140, 145]); other();")

    def test_unapproved_marker_profile(self):
        with self.assertRaises(ValueError):
            self.classify("highlight(1, [110, 115, 140, 145]);", profile=False)

    def test_marker_opt_in(self):
        with self.assertRaises(ValueError):
            self.classify("highlight(1, [110, 115, 140, 145]);", approved=False)

    def test_chained_actions_not_whitelisted(self):
        with self.assertRaises(ValueError):
            self.classify("highlight(1, [110, 115, 140, 145]);", next_extra={"/Next": {}})

    def test_inverted_rectangle(self):
        with self.assertRaises(ValueError):
            self.classify("highlight(1, [140, 115, 110, 145]);")
