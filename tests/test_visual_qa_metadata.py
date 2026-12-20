import importlib.util
import pathlib
import tempfile
import unittest

from pypdf import PdfWriter

SCRIPT_PATH = (
    pathlib.Path(__file__).resolve().parents[1]
    / "skills/eplan-electrical-schematic/scripts/visual_qa_audit.py"
)
spec = importlib.util.spec_from_file_location("visual_qa_audit", SCRIPT_PATH)
mod = importlib.util.module_from_spec(spec)
spec.loader.exec_module(mod)


def make_meta_pdf(path: pathlib.Path, meta: dict):
    w = PdfWriter()
    w.add_blank_page(width=1190.55, height=841.89)
    w.add_metadata(meta)
    with open(path, "wb") as f:
        w.write(f)


class VisualQaMetadataTest(unittest.TestCase):
    def test_detects_author_and_suffix_in_info(self):
        with tempfile.TemporaryDirectory() as td:
            pdf = pathlib.Path(td) / "leaked.pdf"
            make_meta_pdf(pdf, {"/Author": "LocalDevUser", "/Title": "Project_独立还原核验"})
            issues = mod.audit_pdf_metadata(pdf, ["LocalDevUser", "_独立还原核验"])
            self.assertEqual(len(issues), 2, issues)

    def test_clean_metadata_passes(self):
        with tempfile.TemporaryDirectory() as td:
            pdf = pathlib.Path(td) / "clean.pdf"
            make_meta_pdf(pdf, {"/Author": "ENG_TEAM", "/Title": "ControlPanel_R1"})
            issues = mod.audit_pdf_metadata(pdf, ["LocalDevUser", "_独立还原核验", "Administrator"])
            self.assertEqual(issues, [])


if __name__ == "__main__":
    unittest.main()
