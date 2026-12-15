import json, subprocess, sys, tempfile, unittest
from pathlib import Path
from reportlab.pdfgen import canvas

GATE=Path(__file__).resolve().parents[1]/"skills/eplan-electrical-schematic/scripts/pdf_object_gate.py"
class GateTest(unittest.TestCase):
    def check(self, target, expected, *, shift=False, sha=True, second=False):
        import hashlib
        with tempfile.TemporaryDirectory() as d:
            pdf=Path(d)/"release.pdf"
            c=canvas.Canvas(str(pdf),pagesize=(600,400),invariant=1)
            c.drawString(24,360,"S01 -KA1 auxiliary")
            c.linkRect("",target,(24,352,270,368),relative=0)
            if second: c.linkRect("","KA2",(24,352,270,368),relative=0)
            c.showPage()
            c.drawString(110,296,"-KA1")
            c.drawString(390,96,"-KA2")
            c.bookmarkPage("KA1",fit="XYZ",left=110,top=295,zoom=1)
            c.bookmarkPage("KA2",fit="XYZ",left=390,top=95,zoom=1)
            c.bookmarkPage("PAGE",fit="Fit")
            c.save()
            plan=Path(d)/"expected.json"
            plan.write_text(json.dumps({"revision":"R1","pdf_sha256":hashlib.sha256(pdf.read_bytes()).hexdigest() if sha else "0"*64,"links":[{"source_page":1,"source_device":"-KA1 aux","source_point":[300 if shift else 100,360],"target_page":2,"target_device":"-KA1 coil","target_region":[100,280,180,315]}]}))
            p=subprocess.run([sys.executable,str(GATE),str(plan),str(pdf)],capture_output=True,text=True)
            self.assertTrue(p.stdout,p.stderr)
            j=json.loads(p.stdout)
            self.assertEqual(j["status"],expected,j)
            self.assertEqual(p.returncode,0 if expected=="PASS" else 2)
    def test_correct(self):self.check("KA1","PASS")
    def test_wrong_same_page(self):self.check("KA2","FAIL")
    def test_page_only(self):self.check("PAGE","UNVERIFIED")
    def test_wrong_pdf(self):self.check("KA1","FAIL",sha=False)
    def test_missing_link(self):self.check("KA1","FAIL",shift=True)
    def test_ambiguous_link(self):self.check("KA1","UNVERIFIED",second=True)
if __name__=="__main__": unittest.main()
