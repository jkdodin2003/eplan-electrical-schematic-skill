import hashlib,json,subprocess,sys,tempfile,unittest
from pathlib import Path
from pypdf import PdfReader
from reportlab.pdfgen import canvas

SCRIPT=Path(__file__).resolve().parents[1]/'skills/eplan-electrical-schematic/scripts/create_pdf_viewer_copy.py'

class ViewerCopy(unittest.TestCase):
    def setUp(self):
        self.tmp=tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.root=Path(self.tmp.name)
        self.src,self.plan,self.out=(self.root/n for n in ('src.pdf','approved.json','review-viewer-copy.pdf'))
        c=canvas.Canvas(str(self.src),pagesize=(600,400),invariant=1)
        c.bookmarkPage('same')
        c.drawString(40,350,'FR1 source')
        c.drawString(240,300,'FR1 95-96')
        c.linkRect('','same',(40,335,110,355),relative=0)
        c.linkRect('','next',(130,335,200,355),relative=0)
        c.showPage()
        c.bookmarkPage('next')
        c.drawString(220,190,'FR1 97-98')
        c.save()
        self.digest=hashlib.sha256(self.src.read_bytes()).hexdigest()
        self.spec={'revision':'R1','pdf_sha256':self.digest,'links':[{'source_page':1,'source_device':'FR1 source','source_point':[65,345],'target_page':1,'target_device':'FR1 95-96','target_region':[235,294,295,316]}]}

    def run_copy(self,out=None):
        self.plan.write_text(json.dumps(self.spec))
        return subprocess.run([sys.executable,str(SCRIPT),str(self.plan),str(self.src),str(out or self.out),'--acknowledge-viewing-copy'],capture_output=True,text=True)

    def test_one_approved_link_only_changes_navigation_not_drawing(self):
        proc=self.run_copy()
        self.assertEqual(proc.returncode,0,proc.stderr)
        self.assertEqual(self.digest,hashlib.sha256(self.src.read_bytes()).hexdigest())
        original,copy=PdfReader(self.src),PdfReader(self.out)
        self.assertEqual([p.get_contents().get_data() for p in original.pages],[p.get_contents().get_data() for p in copy.pages])
        a,b=[ref.get_object() for ref in copy.pages[0]['/Annots']]
        self.assertEqual(a['/A']['/D'][1],'/XYZ')
        self.assertEqual(tuple(float(v) for v in a['/A']['/D'][2:]),(175,354,2))
        self.assertEqual(b['/Dest'][1],'/Fit')

    def test_invalid_source_hash_no_output(self):
        self.spec['pdf_sha256']='0'*64
        self.assertNotEqual(self.run_copy().returncode,0)
        self.assertFalse(self.out.exists())

    def test_declared_source_must_have_one_link(self):
        self.spec['links'][0]['source_point']=[20,30]
        self.assertNotEqual(self.run_copy().returncode,0)
        self.assertFalse(self.out.exists())

    def test_input_and_existing_output_not_overwritten(self):
        self.assertNotEqual(self.run_copy(self.src).returncode,0)
        self.out.write_bytes(b'sentinel')
        self.assertNotEqual(self.run_copy().returncode,0)
        self.assertEqual(self.out.read_bytes(),b'sentinel')
