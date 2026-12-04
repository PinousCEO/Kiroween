"""python Tools/md2pdf.py <in.md> <out.pdf>
Turns the scenario's Markdown into a typeset A4 PDF: Markdown -> HTML (the subset this document uses) -> headless
Edge. Korean is set in Noto Serif KR / Noto Sans KR, which ship with Windows 11."""
import html, os, re, subprocess, sys, tempfile

src, out = sys.argv[1], os.path.abspath(sys.argv[2])
lines = open(src, encoding='utf-8').read().split('\n')


def inline(t):
    t = html.escape(t, quote=False)
    t = re.sub(r'`([^`]+)`', r'<code>\1</code>', t)
    t = re.sub(r'\*\*([^*]+)\*\*', r'<strong>\1</strong>', t)
    return t


body, i, n = [], 0, len(lines)
while i < n:
    line = lines[i]
    if line.startswith('```'):
        i += 1; block = []
        while i < n and not lines[i].startswith('```'):
            block.append(html.escape(lines[i], quote=False)); i += 1
        i += 1
        body.append('<pre>' + '\n'.join(block) + '</pre>')
        continue
    if re.match(r'^#{1,3} ', line):
        level = len(line.split(' ')[0])
        text = line[level + 1:]
        cls = ''
        if level == 2 and re.match(r'^\d+\. ', text):
            num, rest = text.split('. ', 1)
            body.append('<h2><span class="num">%s</span>%s</h2>' % (num, inline(rest)))
        elif level == 3 and '`기록:' in text:
            name, record = text.split('`', 1)
            body.append('<h3 class="room">%s<span class="record">%s</span></h3>' % (inline(name.strip()), html.escape(record.rstrip('`'))))
        else:
            body.append('<h%d>%s</h%d>' % (level, inline(text), level))
        i += 1; continue
    if line.strip() == '---':
        body.append('<hr>'); i += 1; continue
    if line.startswith('>'):
        quote = []
        while i < n and lines[i].startswith('>'):
            quote.append(lines[i][1:].strip()); i += 1
        rows = []
        for q in quote:
            m = re.match(r'^\*\*([^*]+)\*\*\s*(.*)$', q)
            if m and len(quote) >= 1 and not q.startswith('**인정'):
                who = m.group(1)
                tone = 'core' if who == 'CORE' else 'man' if who in ('남자', '윤') else 'op'
                rows.append('<div class="msg %s"><span class="who">%s</span><span class="say">%s</span></div>' % (tone, html.escape(who), inline(m.group(2))))
            elif q:
                rows.append('<div class="rule">%s</div>' % inline(q))
        body.append('<div class="talk">' + ''.join(rows) + '</div>')
        continue
    if line.startswith('|'):
        table = []
        while i < n and lines[i].startswith('|'):
            table.append([c.strip() for c in lines[i].strip().strip('|').split('|')]); i += 1
        head, rows = table[0], [r for r in table[2:]]
        h = ''.join('<th>%s</th>' % inline(c) for c in head)
        r = ''.join('<tr>' + ''.join('<td>%s</td>' % inline(c) for c in row) + '</tr>' for row in rows)
        body.append('<table><thead><tr>%s</tr></thead><tbody>%s</tbody></table>' % (h, r))
        continue
    if re.match(r'^(\d+\.|-) ', line):
        ordered = line[0].isdigit()
        items = []
        first = int(line.split('.')[0]) if ordered else 1      # a list interrupted by dialogue keeps its numbering
        while i < n and (re.match(r'^(\d+\.|-) ', lines[i]) or (lines[i].startswith('  ') and lines[i].strip())):
            if re.match(r'^(\d+\.|-) ', lines[i]): items.append(re.sub(r'^(\d+\.|-) ', '', lines[i]))
            else: items[-1] += ' ' + lines[i].strip()
            i += 1
        tag = 'ol' if ordered else 'ul'
        body.append('<%s%s>%s</%s>' % (tag, ' start="%d"' % first if ordered else '', ''.join('<li>%s</li>' % inline(x) for x in items), tag))
        continue
    if not line.strip():
        i += 1; continue
    para = [line]; i += 1
    while i < n and lines[i].strip() and not re.match(r'^(#|>|\||```|---|\d+\. |- )', lines[i]):
        para.append(lines[i]); i += 1
    body.append('<p>%s</p>' % '<br>'.join(inline(p) for p in para))

# the title block
title = ''
if body and body[0].startswith('<h1>'):
    t = re.sub(r'</?h1>', '', body.pop(0))
    main, _, sub = t.partition(' — ')
    title = '<header><div class="kicker">SCENARIO</div><h1>%s</h1><div class="sub">%s</div></header>' % (main, sub)

CSS = '''
@page { size: A4; margin: 19mm 18mm 20mm 18mm; }
* { box-sizing: border-box; }
html { font-size: 10.4pt; }
body { margin: 0; font-family: "Noto Serif KR", "Batang", serif; color: #17191a; line-height: 1.78; word-break: keep-all; -webkit-print-color-adjust: exact; print-color-adjust: exact; }
header { border-top: 3px solid #17191a; padding: 15mm 0 9mm 0; margin-bottom: 7mm; border-bottom: 1px solid #17191a; }
.kicker { font-family: Consolas, monospace; letter-spacing: .42em; font-size: 8.4pt; color: #9a1f17; }
h1 { font-family: "Noto Sans KR", "Malgun Gothic", sans-serif; font-weight: 800; font-size: 31pt; letter-spacing: .05em; margin: 3mm 0 2mm 0; line-height: 1.15; }
.sub { font-family: "Noto Sans KR", sans-serif; font-size: 10.5pt; color: #5b6164; letter-spacing: .08em; }
h2 { font-family: "Noto Sans KR", "Malgun Gothic", sans-serif; font-weight: 700; font-size: 15pt; margin: 11mm 0 3.5mm 0; padding-top: 3mm; border-top: 1px solid #17191a; break-after: avoid; line-height: 1.35; }
h2 .num { font-family: Consolas, monospace; font-weight: 400; font-size: 10pt; color: #9a1f17; margin-right: 3.2mm; letter-spacing: .1em; }
h3 { font-family: "Noto Sans KR", "Malgun Gothic", sans-serif; font-weight: 700; font-size: 11.8pt; margin: 8mm 0 2mm 0; break-after: avoid; }
h3.room { font-size: 13.6pt; margin-top: 10mm; padding: 3.2mm 4mm; background: #17191a; color: #f2f1ec; display: flex; justify-content: space-between; align-items: baseline; }
h3.room .record { font-family: Consolas, "Noto Sans KR", monospace; font-weight: 400; font-size: 8.8pt; color: #e8a04c; letter-spacing: .04em; }
p { margin: 0 0 3.1mm 0; orphans: 2; widows: 2; }
strong { font-weight: 700; }
code { font-family: Consolas, "Noto Sans KR", monospace; font-size: .9em; background: #ecebe5; padding: .05em .35em; }
pre { font-family: Consolas, "Noto Sans KR", monospace; font-size: 9.6pt; line-height: 1.7; background: #17191a; color: #e9544a; padding: 4.2mm 5mm; margin: 3mm 0 4.2mm 0; letter-spacing: .06em; white-space: pre-wrap; break-inside: avoid; }
hr { border: 0; height: 0; margin: 0; }
ul, ol { margin: 0 0 3.4mm 0; padding-left: 5.4mm; }
li { margin-bottom: 1.3mm; }
table { width: 100%; border-collapse: collapse; margin: 2.5mm 0 5mm 0; font-family: "Noto Sans KR", "Malgun Gothic", sans-serif; font-size: 8.7pt; line-height: 1.55; break-inside: auto; }
th { text-align: left; font-weight: 700; padding: 1.8mm 2.2mm; border-top: 1.5px solid #17191a; border-bottom: 1px solid #17191a; }
td { padding: 1.8mm 2.2mm; border-bottom: 1px solid #cfcdc4; vertical-align: top; }
tr { break-inside: avoid; }
.talk { margin: 3mm 0 4.6mm 0; break-inside: avoid; }
.msg { display: flex; margin-bottom: 1.5mm; font-family: "Noto Sans KR", "Malgun Gothic", sans-serif; font-size: 9.7pt; line-height: 1.62; }
.msg .who { flex: 0 0 23mm; font-family: Consolas, "Noto Sans KR", monospace; font-size: 8pt; letter-spacing: .03em; color: #3d7f72; padding-top: .45mm; }
.msg .say { flex: 1; padding: 1.2mm 3.2mm 1.4mm 3.2mm; background: #eeede7; border-left: 2px solid #3d7f72; }
.msg.core .who { color: #9a1f17; } .msg.core .say { border-left-color: #9a1f17; background: #f3e6e3; }
.msg.man .who { color: #17191a; } .msg.man .say { border-left-color: #17191a; background: #e3e2dc; }
.rule { font-family: "Noto Sans KR", sans-serif; font-weight: 700; font-size: 13pt; padding: 4mm 5mm; border-left: 3px solid #9a1f17; background: #f3e6e3; }
'''
doc = '<!doctype html><html lang="ko"><head><meta charset="utf-8"><title>DON\'T LOOK AWAY — 시나리오</title><style>%s</style></head><body>%s%s</body></html>' % (CSS, title, '\n'.join(body))

tmp = os.path.join(tempfile.mkdtemp(prefix='scenario_pdf_'), 'scenario.html')
open(tmp, 'w', encoding='utf-8').write(doc)
edge = r'C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe'
subprocess.run([edge, '--headless=new', '--disable-gpu', '--no-pdf-header-footer', '--print-to-pdf=' + out, 'file:///' + tmp.replace('\\', '/')],
               check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=120)
print('wrote', out, os.path.getsize(out), 'bytes; html at', tmp)
