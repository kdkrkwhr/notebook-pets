"""Bake the HUD's small ink-and-watercolour symbols at 2x display resolution."""
from pathlib import Path
from PIL import Image, ImageDraw

OUT = Path(__file__).resolve().parents[1] / "Assets/Resources/Hideout/HudIcons.png"
NAMES = "book desktop door settings brush meal snack hand ball sleep speech send coin heart".split()
INK = "#3D5148"
OCHRE = "#EFB85D"
PEACH = "#D78976"
LEAF = "#83AE92"
SKY = "#86ADBC"
PAPER = "#FFF0D1"
S = 4


def draw_icon(name):
    im = Image.new("RGBA", (32*S, 32*S))
    d = ImageDraw.Draw(im)
    def points(p):
        return [(round(x*S), round(y*S)) for x, y in p]
    def box(p):
        return tuple(round(x*S) for x in p)
    def path(p, color=INK, width=1.8):
        d.line(points(p), fill=color, width=round(width*S), joint="curve")
    def poly(p, fill):
        d.polygon(points(p), fill=fill)
        path(p+[p[0]])
    def oval(p, fill, outline=INK, width=1.6):
        d.ellipse(box(p), fill=fill, outline=outline, width=round(width*S))
    def rect(p, fill, radius=3):
        d.rounded_rectangle(box(p), radius=radius*S, fill=fill, outline=INK, width=round(1.7*S))
    if name == "book":
        poly([(3,6),(10,5),(16,8),(22,5),(29,6),(29,25),(22,24),(16,27),(10,24),(3,25)], LEAF)
        poly([(5,5),(10,4),(16,7),(22,4),(27,5),(27,22),(21,21),(16,24),(10,21),(5,22)], PAPER)
        path([(16,7),(16,23)]); path([(7,10),(10,10),(13,11)], "#B58C60", 1)
        path([(19,10),(22,9),(25,9)], "#B58C60", 1)
    elif name == "desktop":
        rect((3,4,29,23), SKY); rect((5,6,27,19),"#D9ECDB",1)
        path([(16,23),(16,27),(23,27)]); path([(9,27),(16,27)])
        path([(9,15),(13,11),(17,15),(20,12),(23,15)], LEAF,2)
    elif name == "door":
        rect((7,3,25,28), "#C88F62",2); rect((10,6,22,28), PAPER,1)
        poly([(12,8),(21,6),(21,27),(12,24)], LEAF); oval((16,16,19,19), OCHRE, INK,1)
    elif name == "settings":
        import math
        p=[]
        for i in range(8):
            for angle, radius in [(0,9),(.10,12.5),(.40,12.5),(.52,9)]:
                a=(i+angle)*math.pi/4
                p.append((16+radius*math.cos(a),16+radius*math.sin(a)))
        poly(p, "#98A797"); oval((10,10,22,22), PAPER)
    elif name == "brush":
        poly([(12,20),(23,4),(26,4),(27,7),(17,23)], "#CDAB77")
        poly([(11,17),(18,21),(15,25),(9,22)], SKY)
        poly([(10,21),(16,24),(14,28),(10,29),(4,28),(7,25)], "#CC816A")
    elif name == "meal":
        oval((6,8,25,22), OCHRE); oval((11,5,20,13), PEACH)
        poly([(3,15),(29,15),(26,23),(21,26),(11,26),(6,23)], "#B6CBBC")
        path([(5,17),(27,17)], PAPER)
    elif name == "snack":
        poly([(7,7),(15,4),(22,5),(22,9),(26,11),(29,11),(28,20),(23,26),(16,28),(8,26),(4,20),(4,13)], OCHRE)
        for x,y in [(10,13),(16,9),(21,18),(12,22),(16,17)]:
            oval((x-1.3,y-1.3,x+1.3,y+1.3), "#865F49",None)
    elif name == "hand":
        poly([(6,18),(4,14),(6,12),(12,17),(10,7),(12,5),(14,6),(16,14),(15,4),(18,3),(20,14),(21,6),(24,6),(23,16),(26,10),(28,11),(26,21),(23,26),(19,28),(13,27)], "#EBBD92")
    elif name == "ball":
        oval((4,4,28,28),LEAF); d.arc(box((-5,0,17,24)),270,84,fill=PAPER,width=2*S)
        d.arc(box((16,10,37,32)),99,260,fill=PAPER,width=2*S)
    elif name == "sleep":
        poly([(22,5),(17,7),(14,11),(14,16),(17,20),(22,22),(27,21),(24,25),(19,28),(12,27),(7,23),(5,17),(7,10),(13,5)], OCHRE)
        path([(21,8),(27,8),(21,14),(27,14)], "#587D80")
    elif name == "speech":
        rect((3,5,28,23), LEAF,7); poly([(9,21),(7,28),(18,22)], LEAF)
        for x in (9,15,21): oval((x,13,x+2,15), INK,None)
    elif name == "send":
        poly([(3,14),(29,4),(23,27),(15,21),(12,27),(10,18)], LEAF); path([(10,18),(24,8),(15,21)])
    elif name == "coin":
        oval((4,4,28,28), "#CD8745"); oval((6,4,26,25), OCHRE); oval((10,8,22,21), "#F5CD7B","#C28F49",1)
        poly([(16,9),(19,14),(16,19),(13,14)], PAPER)
    elif name == "heart":
        poly([(16,27),(5,17),(3,11),(5,7),(9,5),(13,6),(16,9),(20,6),(24,5),(28,8),(29,12),(27,17)], PEACH)
    return im.resize((64,64),Image.Resampling.LANCZOS)


if __name__ == "__main__":
    sheet = Image.new("RGBA",(64*len(NAMES),64))
    for i, name in enumerate(NAMES):
        sheet.paste(draw_icon(name),(64*i,0))
    sheet.save(OUT)
