# RegionData.cs の label = "..." に使う文字だけを Noto Sans JP (OFL) から切り出して太字の小さなフォントを作る
import re, sys
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer
from fontTools import subset
src, data, out = sys.argv[1:4]
txt = "".join(re.findall(r'label\s*=\s*"([^"]*)"', open(data, encoding="utf-8").read()))
txt += "".join(chr(c) for c in range(0x20, 0x7f)) + "".join(chr(c) for c in range(0x3041, 0x30ff))
f = TTFont(src)
f = instancer.instantiateVariableFont(f, {"wght": 700})
opt = subset.Options(); opt.layout_features = []; opt.name_IDs = [1, 2, 3, 4, 6]
s = subset.Subsetter(opt); s.populate(text=txt); s.subset(f); f.save(out)
print(len(set(txt)), "chars")
