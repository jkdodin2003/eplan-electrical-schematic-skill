import json
import subprocess
import sys
from pathlib import Path
from unittest import TestCase

from pypdf import PdfWriter
from pypdf.generic import FloatObject, NumberObject, NameObject
import test_viewer_copy

SCRIPT = Path(__file__).resolve().parents[1]/'skills/eplan-electrical-schematic/scripts/pdf_object_gate.py'


class ViewerRoundTrip(TestCase):
    def setUp(self):
        self.fixture = test_viewer_copy.ViewerCopy()
        self.fixture.setUp()
        self.addCleanup(self.fixture.doCleanups)
        self.f = self.fixture
        proc = self.f.run_copy()
        self.assertEqual(proc.returncode, 0, proc.stderr)

    def verify(self, path=None, source=None):
        proc = subprocess.run([sys.executable,str(SCRIPT),str(self.f.plan),
                               str(path or self.f.out),'--source-pdf',str(source or self.f.src)],
                              capture_output=True,text=True)
        self.assertTrue(proc.stdout,proc.stderr)
        return proc.returncode,json.loads(proc.stdout)

    def altered(self, change):
        path=self.f.root/'altered.pdf'
        writer=PdfWriter(clone_from=self.f.out)
        change(writer)
        writer.write(path)
        return path

    @staticmethod
    def action(writer):
        return writer.pages[0]['/Annots'][0].get_object()['/A']

    def test_generation_then_acceptance_using_original_approval(self):
        code, report=self.verify()
        self.assertEqual(code,0,report)
        self.assertEqual(report['status'],'PASS')

    def test_wrong_same_page_destination(self):
        path=self.altered(lambda w: self.action(w)['/D'].__setitem__(2,FloatObject(360)))
        code,report=self.verify(path)
        self.assertEqual(code,2)
        self.assertIn('viewport',report['results'][0]['detail'])

    def test_wrong_zoom(self):
        path=self.altered(lambda w: self.action(w)['/D'].__setitem__(4,NumberObject(1)))
        code,report=self.verify(path)
        self.assertEqual(code,2)
        self.assertIn('viewport',report['results'][0]['detail'])

    def test_wrong_page(self):
        path=self.altered(lambda w: self.action(w)['/D'].__setitem__(0,w.pages[1].indirect_reference))
        code,report=self.verify(path)
        self.assertEqual(code,2)
        self.assertIn('target page',report['results'][0]['detail'])

    def test_stale_source(self):
        code, report=self.verify(source=self.f.out)
        self.assertEqual(code,2)
        self.assertIn('SHA-256',report['results'][0]['detail'])

    def test_changed_drawing_bounds(self):
        path=self.altered(lambda w: setattr(w.pages[0].cropbox,'upper_right',(599,399)))
        code,report=self.verify(path)
        self.assertEqual(code,2)
        self.assertIn('drawing',report['results'][0]['detail'])

    def test_unapproved_link_change(self):
        path=self.altered(lambda w: w.pages[0]['/Annots'][1].get_object()['/Dest'].__setitem__(0,w.pages[0].indirect_reference))
        code,report=self.verify(path)
        self.assertEqual(code,2)
        self.assertIn('unapproved',report['results'][0]['detail'])
