# Рисует значок: src/icon.ico, src/icon.png и icon.svg для программы и сайта. Нужен Pillow. Запуск: python src/icon.py
# До 27 точек рисунок упрощён: одна буква «Т» из двух струй, линии по целым точкам.
import io, os, struct
from PIL import Image, ImageDraw
BG, W, Y = '#d8451b', '#ffffff', '#ffc65c'; K = 16
SMALL = {16: (2, 2), 18: (2, 2), 20: (3, 2), 22: (3, 2), 24: (3, 2), 27: (3, 3)}  # размер: толщина струи, просвет
BIG = [((10, 15), (19, 15), (27, 15), (27, 23), (27, 53), W), ((10, 27.5), (11, 27.5), (16, 27.5), (16, 33), (16, 42), Y)]  # начало, изгиб (три точки), конец

def flow(d, p, w, u):
    a, b, c, e, f, col = p; r = w * u / 2
    pts = [a] + [tuple((1-t)**2*b[i] + 2*t*(1-t)*c[i] + t*t*e[i] for i in (0, 1)) for t in [n/40 for n in range(41)]] + [f]
    pts = [(x*u, y*u) for x, y in pts]
    for (x1, y1), (x2, y2) in zip(pts, pts[1:]):
        for n in range(41): x, y = x1+(x2-x1)*n/40, y1+(y2-y1)*n/40; d.ellipse((x-r, y-r, x+r-1, y+r-1), fill=col)

def draw(n):
    im = Image.new('RGBA', (n*K, n*K)); d = ImageDraw.Draw(im); d.rounded_rectangle((0, 0, n*K-1, n*K-1), n*K*15/64, fill=BG)
    if n in SMALL:
        s, g = SMALL[n]; m = round(n*.13); top = round(n*.18) + s/2; x = n/2 - g/2 - s/2; c = s*1.1
        ps, w, u = [((m+s/2, top), (max(m+s/2, x-c), top), (x, top), (x, top+c), (x, n-round(n*.14)-s/2), W)], s, K
    else: ps, w, u = BIG, 6, n*K/64
    half = Image.new('RGBA', im.size); h = ImageDraw.Draw(half)
    for p in ps: flow(h, p, w, u)
    for l in (half, half.transpose(Image.FLIP_LEFT_RIGHT)): im.alpha_composite(l)
    return im.resize((n, n), Image.BOX)

def svg():
    def side(p, f): a, b, c, e, z = [(f(x), y) for x, y in p[:5]]; return 'M%g %gH%gQ%g %g %g %gV%g' % (*a, b[0], *c, *e, z[1])
    g = ''.join('<path d="%s%s" stroke="%s"/>' % (side(p, lambda x: x), side(p, lambda x: 64-x), p[5]) for p in BIG)
    return '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64"><rect width="64" height="64" rx="15" fill="%s"/><g fill="none" stroke-width="6" stroke-linecap="round">%s</g></svg>' % (BG, g)

def ico(f):  # до 64 точек без сжатия: .NET Framework портит мелкие картинки в PNG
    parts = []
    for n, im in f.items():
        b = io.BytesIO(); im.save(b, 'ICO', sizes=[(n, n)], bitmap_format='png' if n > 64 else 'bmp'); parts.append((b.getvalue()[6:14], b.getvalue()[22:]))
    pos = 6 + 16*len(parts); head = struct.pack('<3H', 0, 1, len(parts))
    for h, d in parts: head += h + struct.pack('<2I', len(d), pos); pos += len(d)
    open('src/icon.ico', 'wb').write(head + b''.join(d for h, d in parts))

if __name__ == '__main__':
    os.chdir(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
    sizes = [*SMALL, 32, 36, 40, 48, 64, 128, 256]; f = {n: draw(n) for n in sizes}
    ico(f); f[256].save('src/icon.png', optimize=True)
    for p in ('www/private/icon.svg', 'docs/icon.svg'): open(p, 'w', encoding='utf8', newline='').write(svg())
