"""Derive canonical child-tag order (and always-present tags) per element type from the Demo and
Alpha corpora, then compare against the tags each Demo/Alpha XElement writer emits.

Usage: python3 -I tools/check_tag_order.py [VirtualMachines dir] [P2XMLEditor source dir]
       add --corpus to also print the per-type corpus table.

The writer side is a static scan: tags are taken in source order of first appearance, so nested
objects (e.g. Graph's InputParamsInfo.List items with their own Name/Guid) can show as noise.
Comments.List is ignored in the "missing" column.
"""
import collections
import glob
import gzip
import os
import re
import sys
import xml.etree.ElementTree as ET

here = os.path.dirname(os.path.abspath(__file__))
args = [a for a in sys.argv[1:] if not a.startswith('--')]
vm_root = args[0] if args else os.path.join(here, '..', 'VirtualMachines')
src_root = args[1] if len(args) > 1 else os.path.join(here, '..', 'P2XMLEditor')
show_corpus = '--corpus' in sys.argv


def corpus_orders(corp):
    files = collections.defaultdict(list)
    for f in glob.glob(f'{vm_root}/{corp}/*/*.xml.gz') + glob.glob(f'{vm_root}/{corp}/*/*/*.xml'):
        files[os.path.basename(f).split('.')[0]].append(f)
    result = {}
    for t, fs in sorted(files.items()):
        groups = collections.defaultdict(list)
        for f in fs:
            with (gzip.open(f) if f.endswith('gz') else open(f, 'rb')) as fh:
                for o in ET.parse(fh).getroot():
                    key = t + ('/' + (o.findtext('GraphType') or '?') if t == 'Graph' else '')
                    groups[key].append([(c.tag, len(c) == 0 and not (c.text or '').strip()) for c in o])
        for key, objs in groups.items():
            n = len(objs)
            cnt, empty, prec = collections.Counter(), collections.Counter(), collections.Counter()
            for seq in objs:
                tags = [a for a, _ in seq]
                for i, (a, e) in enumerate(seq):
                    cnt[a] += 1
                    empty[a] += e
                    for b in tags[i + 1:]:
                        prec[(a, b)] += 1
            # topological sort on the majority precedence relation, ties by frequency
            order, rem = [], set(cnt)
            while rem:
                ready = [a for a in rem if not any(prec[(b, a)] > prec[(a, b)] for b in rem if b != a)] or list(rem)
                a = sorted(ready, key=lambda x: (-cnt[x], x))[0]
                order.append(a)
                rem.remove(a)
            conflicts = [(a, b) for a in cnt for b in cnt if a < b and prec[(a, b)] and prec[(b, a)]]
            result[key] = (n, [(a, cnt[a], empty[a]) for a in order], conflicts)
    return result


ALIAS = {'Blueprint': 'BluePrint', 'MindMapLink': 'MindMaLink', 'Graph': 'Graph/GRAPH_TYPE_EVENTGRAPH'}
RX = re.compile(r'(Create\w*?(List|Dict)\w*)\(\s*"([^"]+)"|CreateGuidElement\(|(?:new XElement|Create\w+)\(\s*"([^"]+)"')

for corp, d in [('P2Demo', 'Demo'), ('Alpha', 'Alpha')]:
    orders = corpus_orders(corp)
    if show_corpus:
        for key, (n, rows, conflicts) in orders.items():
            print(f'== {corp} {key} n={n}')
            for a, c, e in rows:
                print(f'   {a:30} {c}/{n} empty={e}{"  ALWAYS" if c == n else ""}')
            if conflicts:
                print('   CONFLICTS', conflicts)
    for f in sorted(glob.glob(f'{src_root}/Writing/Element/{d}XElementWriters/{d}XElement*Writer.cs')):
        t = os.path.basename(f)[len(d) + 8:-9]
        key = ALIAS.get(t, t)
        if key not in orders:
            print(f'{corp} {t}: no corpus file')
            continue
        n, rows, _ = orders[key]
        co = [a for a, _, _ in rows]
        tags = []
        for m in RX.finditer(open(f).read()):
            tg = m[3] + ('.List' if m[2] == 'List' else '.Dict') if m[3] else (m[4] or 'Guid')
            if tg not in tags:
                tags.append(tg)
        wt = [x for x in tags if x in co]
        exp = [x for x in co if x in wt]
        missing = [x for x in co if x not in tags and x != 'Comments.List']
        if wt != exp or missing:
            print(f'{corp} {t}:')
            if wt != exp:
                print(f'   writer order = {wt}\n   corpus order = {exp}')
            if missing:
                print(f'   never written = {missing}')
