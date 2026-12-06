import re
from fontTools.ttLib import TTFont
from fontTools import subset
A="C:/dev_nonogames/nono-hd2d-unity/Assets/"
txt="".join(re.findall(r'label\s*=\s*"([^"]*)"', open(A+"Editor/RegionData.cs",encoding="utf-8").read()))
for fn in ["Scripts/LabyrinthRun.cs","Scripts/Labyrinth.cs"]:
    txt+="".join(c for c in open(A+fn,encoding="utf-8").read() if ord(c)>0x2000)
txt+="".join(chr(c) for c in range(0x20,0x7f))+"".join(chr(c) for c in range(0x3000,0x3100))+"（）／、。…！「」"
txt=txt.replace("溪","")
opt=subset.Options(); opt.layout_features=[]; opt.name_IDs=[1,2,3,4,6]
f=TTFont("MPLUSRounded1c-Bold.ttf"); s=subset.Subsetter(opt); s.populate(text=txt); s.subset(f)
miss="".join(c for c in sorted(set(txt)) if ord(c) not in f.getBestCmap()); print("missing:",miss)
n=TTFont("noto_xi.ttf")
print(f["head"].unitsPerEm,n["head"].unitsPerEm)
# 溪を Noto から借りる
g=n["glyf"]["uni6EAA"]; 
f2=f; gl=f2["glyf"]; go=f2.getGlyphOrder()
go=list(go)+["uni6EAA"]; f2.setGlyphOrder(go); gl.glyphOrder=go; gl.glyphs["uni6EAA"]=g
f2["hmtx"].metrics["uni6EAA"]=n["hmtx"].metrics["uni6EAA"]
for t in f2["cmap"].tables:
    if t.isUnicode(): t.cmap[0x6EAA]="uni6EAA"
f2["maxp"].numGlyphs=len(go)
for t in ("vmtx","vhea","VORG","hdmx","LTSH","gasp"):
    if t in f2: del f2[t]
f2.save("mplus_merged2.ttf")
