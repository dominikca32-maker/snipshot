# Zeichnet die Icons (Pillow). Jede Groesse wird fuer sich gezeichnet, damit sie auch in klein scharf bleibt.
#   python docs/icons.py
import io, struct
from PIL import Image, ImageDraw

SS = 16                       # Ueberabtastung

def base(n, top, low):
    s = n * SS
    grad = Image.new('RGB', (1, s))
    for y in range(s):
        k = y / (s - 1)
        grad.putpixel((0, y), tuple(round(a + (b - a) * k) for a, b in zip(top, low)))
    mask = Image.new('L', (s, s), 0)
    m = 0 if n <= 24 else s * 0.03
    ImageDraw.Draw(mask).rounded_rectangle((m, m, s - 1 - m, s - 1 - m), s * 0.23, 255)
    img = Image.new('RGBA', (s, s), (0, 0, 0, 0))
    img.paste(grad.resize((s, s)), (0, 0), mask)
    return img, ImageDraw.Draw(img)

def line(d, pts, w, c='white'):
    d.line(pts, fill=c, width=round(w), joint='curve')
    for x, y in (pts[0], pts[-1]):
        d.ellipse((x - w / 2, y - w / 2, x + w / 2, y + w / 2), fill=c)

def px(n, v):                 # auf ganze Pixel der Zielgroesse
    return round(v * n) * SS

def snipshot(n):              # Auswahlecken um den richtigen Moment
    img, d = base(n, (72, 156, 255), (24, 92, 214))
    w = max(2, round(n * 0.1)) * SS
    a, b = px(n, 0.17) + w / 2, n * SS - px(n, 0.17) - w / 2
    l = n * SS * 0.2
    line(d, [(a, a + l), (a, a), (a + l, a)], w)
    line(d, [(b, b - l), (b, b), (b - l, b)], w)
    c, r = n * SS / 2, n * SS * 0.12
    d.ellipse((c - r, c - r, c + r, c + r), fill='white')
    return img.resize((n, n), Image.LANCZOS)

def clipboard(n):             # Klemmbrett mit Zeilen
    img, d = base(n, (150, 118, 255), (96, 62, 214))
    s = n * SS
    d.rounded_rectangle((s * .24, s * .22, s * .76, s * .84), s * .08, 'white')
    d.rounded_rectangle((s * .37, s * .13, s * .63, s * .31), s * .06, 'white', (110, 76, 226), max(1, round(n * .045)) * SS)
    w = max(1, round(n * 0.07)) * SS
    for y in ((.5, .67) if n < 32 else (.45, .57, .69)):
        line(d, [(s * .36, px(n, y)), (s * (.64 if y < .66 else .54), px(n, y))], w, (110, 76, 226))
    return img.resize((n, n), Image.LANCZOS)

def shrink(n):                # zwei Pfeile nach innen
    img, d = base(n, (52, 208, 140), (12, 146, 98))
    s = n * SS
    w = max(2, round(n * 0.1)) * SS
    for k in (1, -1):
        p = lambda x, y: (s / 2 + k * (x - .5) * s, s / 2 + k * (y - .5) * s)
        line(d, [p(.22, .22), p(.42, .42)], w)
        line(d, [p(.43, .2), p(.43, .43), p(.2, .43)], w)
    return img.resize((n, n), Image.LANCZOS)

def ico(path, draw, sizes=(16, 20, 24, 32, 40, 48, 256)):
    data = []
    for n in sizes:
        b = io.BytesIO()
        img = draw(n)
        img.save(b, 'PNG', optimize=True)
        data.append(b.getvalue())
    at = 6 + 16 * len(sizes)
    with open(path, 'wb') as f:
        f.write(struct.pack('<HHH', 0, 1, len(sizes)))
        for n, b in zip(sizes, data):
            f.write(struct.pack('<BBBBHHII', n % 256, n % 256, 0, 0, 1, 32, len(b), at))
            at += len(b)
        for b in data: f.write(b)

if __name__ == '__main__':
    ico('Snipshot.ico', snipshot)
    ico('Shrink/Shrink.ico', shrink)
    for name, draw in (('snipshot', snipshot), ('clipboard', clipboard), ('shrink', shrink)):
        draw(256).save('docs/icon-%s.png' % name, optimize=True)
