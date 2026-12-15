import importlib.util, pathlib, sys, unittest
p = pathlib.Path(__file__).resolve().parents[1] / "skills/eplan-electrical-schematic/scripts/page_manifest_gate.py"
if __name__ == "__main__" and len(sys.argv) > 1 and sys.argv[1].endswith(".py"):
    p = pathlib.Path(sys.argv.pop(1))
s=importlib.util.spec_from_file_location("gate",p)
m=importlib.util.module_from_spec(s)
s.loader.exec_module(m)
def pack(pages, links=()):
    return {"revision":"R2", "pages":pages, "links":[dict(source=a,label=b,target=c) for a,b,c in links]}
class GateCase(unittest.TestCase):
    def test_ok(self):
        x=pack(["E01","E02"],[("E01","Control","E02")])
        self.assertEqual([],m.check(x,x))
    def test_same_total_missing_and_duplicate(self):
        r=m.check(pack(["E01","E02","E03"]),pack(["E01","E03","E03"]))
        self.assertTrue(any("duplicate" in x for x in r))
        self.assertTrue(any("missing" in x and "E02" in x for x in r))
    def test_swap_pages(self):
        self.assertTrue(m.check(pack(["E01","E02"]),pack(["E02","E01"])))
    def test_leading_zero_distinct(self):
        self.assertTrue(m.check(pack(["01"]),pack(["1"])))
    def test_wrong_link_landing(self):
        self.assertTrue(m.check(pack(["E01","E02","E03"],[("E01","Control","E02")]),pack(["E01","E02","E03"],[("E01","Control","E03")])))
    def test_link_missing_even_with_same_label_printed(self):
        self.assertTrue(m.check(pack(["E01","E02"],[("E01","Control","E02")]),pack(["E01","E02"],[])))
    def test_wrong_rev(self):
        a=pack(["E01"]); b=pack(["E01"]); b["revision"]="R1"
        self.assertTrue(m.check(a,b))
    def test_empty_never_passes(self):
        self.assertTrue(m.check(pack([]),pack([])))
if __name__=="__main__":unittest.main()
