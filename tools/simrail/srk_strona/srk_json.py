# SUK – symulator LCS
# © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
# Zakaz edycji bez zgody autora.

"""Wykaz urządzeń SRK wszystkich posterunków z zrzut_*.json moda SimRailMost -> srk.json (dla strony)."""
import json, re, sys, collections

src, out = sys.argv[1], sys.argv[2]
d = json.load(open(src, encoding='utf-8'))


def nat(s):
    return [int(t) if t.isdigit() else t.lower() for t in re.split(r'(\d+)', s)]


def pref(n):
    n = re.sub(r'^(Automat |z_)', '', n)
    m = re.match(r'^(.*)_[^_]+$', n)
    return m.group(1) if m else None


def czysty(v):
    return '' if v is None or 'Enum' in str(v) else v


# 1) prefiks -> posterunek (większość głosów) z elementów logicznych przypisanych przez grę
glosy = collections.defaultdict(collections.Counter)
for e in d['logiczne']:
    p = e.get('posterunek')
    if not p or re.match(r'^t\d', e['klucz']):
        continue
    pr = pref(e['klucz'])
    if pr:
        glosy[pr][p] += 1
        m = re.match(r'^(l\d+_[a-z0-9]+)_', e['klucz'])  # l91_kg_it1 -> l91_kg
        if m:
            glosy[m.group(1)][p] += 1
PREF = {pr: c.most_common(1)[0][0] for pr, c in glosy.items()}


def post_dla(nazwa):
    pr = pref(nazwa)
    if pr in PREF:
        return PREF[pr]
    m = re.match(r'^(?:z_)?(l\d+_[a-z0-9]+)_', nazwa)
    if m and m.group(1) in PREF:
        return PREF[m.group(1)]
    return None


def krotka(nazwa):
    n = re.sub(r'^z_', '', nazwa)
    pr = pref(nazwa)
    auto = nazwa.startswith('Automat ')
    if auto:
        n = n[len('Automat '):]
    if pr and re.match(r'^\d+_|^[A-Z]', pr) and n.startswith(pr + '_'):
        n = n[len(pr) + 1:]
    return ('Automat ' if auto else '') + n


P = collections.defaultdict(lambda: dict(syg=[], zw=[], wk=[], ob=[], bl=[], pk=[], pr=[], tr=[]))


def rodzaj(e):
    p = e['pola']; k = e['klasa'].split('.')[-1]
    if k == 'LogicalSemaphorSBL':
        return 'semafor SBL'
    v = (czysty(p.get('TypSemafora')), czysty(p.get('DozwolonePrzebiegi')))
    if 'TarczaZaporowa' in v:
        return 'tarcza zaporowa'
    if 'Manewrowy' in v[0]:
        return 'tarcza manewrowa'
    return 'semafor'


def przebiegi(e):
    p = e['pola']
    v = (czysty(p.get('TypSemafora')), czysty(p.get('DozwolonePrzebiegi')))
    if 'Wszystkie' in v or 'Oba' in v:
        return 'pociągowe i manewrowe'
    if any('Manewrowy' in x for x in v):
        return 'manewrowe'
    if e['klasa'].endswith('SBL'):
        return 'pociągowe'
    return ''


nieprzyp = collections.Counter()
OB_POST = {}
# „Automat t33704k-2” bez posterunku -> posterunek jego pary „Automat t33704k-1”
PARA = {}
for e in d['logiczne']:
    if e.get('posterunek') and re.search(r'-\d+$', e['klucz']):
        PARA.setdefault(re.sub(r'-\d+$', '', e['klucz']), e['posterunek'])
for e in d['logiczne']:
    k = e['klucz']; kl = e['klasa'].split('.')[-1]; p = e['pola']
    post = e.get('posterunek') or ''
    poza = 0
    if not post:
        post = post_dla(k) or PARA.get(re.sub(r'-\d+$', '', k), '')
        poza = 1
    if not post:
        # bez posterunku w grze i bez znanego prefiksu nastawni: tory szlakowe (l1_it863,
        # l1_it_kz_ko_1, L47_O1) do grupy linii, reszta (Automat z1005, t…) do „bez posterunku”
        m = re.match(r'(?i)^(?:Automat )?(?:z_)?\d*(l\d+)_', k)
        if m:
            post = f'Szlak — linia {m.group(1)[1:]}'
        else:
            post = 'Szlak — bez posterunku i linii'
        poza = 0
        nieprzyp[kl] += 1
    r = P[post]
    if kl in ('LogicalSemaphor', 'LogicalSemaphorSBL'):
        r['syg'].append([k, krotka(k), rodzaj(e), p.get('NumerToru') or 0, p.get('Kierunek') or 0, przebiegi(e), poza])
    elif kl == 'LogicalIsolated':
        r['ob'].append([k, krotka(k), round(p.get('prop_Double_0') or 0), 1 if p.get('HasPlatform') else 0, poza])
        OB_POST[k] = post
    elif kl == 'LogicalLineBlock':
        r['bl'].append([k, krotka(k), czysty(p.get('TypBlokady')) or czysty(p.get('typ_blokady')), czysty(p.get('DozwolonePrzebiegi')), poza])
    elif kl in ('LogicalEOM', 'LogicalEOSR'):
        r['pk'].append([k, krotka(k), 'EOM' if kl == 'LogicalEOM' else 'EOSR', poza])
    else:
        r['pk'].append([k, krotka(k), kl.replace('Logical', ''), poza])

bez = collections.Counter()
for e in d['fizyczne']:
    k = e['klucz']; kl = e['klasa'].split('.')[-1]
    if kl == 'PhysicalTrack':
        continue
    if kl == 'PhysicalCrossing':
        m = re.match(r'(?i)(l\d+)_', k)
        post = post_dla(k) or (f'Szlak — linia {m.group(1)[1:]}' if m else 'Przejazdy — pozostałe')
        P[post]['pr'].append([k])
        continue
    post = post_dla(k)
    if not post:
        bez[kl] += 1
        continue
    if kl == 'PhysicalDerail':
        P[post]['wk'].append([k, krotka(k)])
    else:
        P[post]['zw'].append([k, krotka(k), 'k' if kl == 'PhysicalSwitchCross' else 'z'])

# tory fizyczne. Zrzut z SimRailMost >= 0.12.9 ma przy elemencie fizycznym „obwody” (LogicalIsolated,
# do których należy) i „sasiedzi”; tor trafia wtedy do posterunku swojego obwodu. Starszy zrzut:
# jedyne powiązanie to sąsiedzi zwrotnic (In/Straight/SideNeighbourName). Tor między dwiema zwrotnicami = wstawka.
fiz = {e['klucz']: e for e in d['fizyczne']}
dlug = {k: e['pola'].get('field_Public_Double_0') or 0 for k, e in fiz.items() if e['klasa'].endswith('PhysicalTrack')}
ZWR = ('PhysicalSwitch', 'PhysicalSwitchCross')
sas = collections.defaultdict(set)
for e in d['fizyczne']:
    if e['klasa'].endswith(ZWR):
        for f in ('InNeighbourName', 'StraightNeighbourName', 'SideNeighbourName'):
            t = e['pola'].get(f)
            if isinstance(t, str) and t in dlug:
                sas[t].add(e['klucz'])
nowy = any('obwody' in e for e in d['fizyczne'])
torow = 0
for t in dlug:
    e = fiz[t]
    for s in e.get('sasiedzi') or []:
        if s in fiz and fiz[s]['klasa'].endswith(ZWR):
            sas[t].add(s)
    zws = sas.get(t, set())
    obw = [o['nazwa'] for o in e.get('obwody') or []]
    posty = {OB_POST[o] for o in obw if o in OB_POST} | ({post_dla(z) for z in zws} - {None})
    if nowy and not posty and not obw:
        posty = {'Szlak — bez posterunku i linii'}
    for post in posty:
        torow += 1
        P[post]['tr'].append([t, t, round(dlug[t]), 'wstawka' if len(zws) >= 2 else ('przy rozjeździe' if zws else 'tor'),
                              ' '.join(sorted((krotka(z) for z in zws), key=nat)),
                              ' '.join(sorted((krotka(o) for o in obw), key=nat))])
print('zrzut z obwodami torów:', nowy, '; torów przypisanych:', torow, 'z', len(dlug))

for r in P.values():
    for kl in r:
        r[kl].sort(key=lambda x: nat(x[1] if len(x) > 1 else x[0]))
    # zwrotnice krzyżowe: a, ab, b, c, cd, d -> jeden numer
    zw = []; kr = collections.OrderedDict()
    for x in r['zw']:
        m = re.match(r'^(.*?\d+)([a-d]{1,2})$', x[1])
        if x[2] == 'k' and m:
            kr.setdefault(m.group(1), []).append(x[0])
        else:
            zw.append([x[0], x[1], ''])
    for base, ids in kr.items():
        zw.append([' '.join(ids), base, 'krzyżowy'])
    zw.sort(key=lambda x: nat(x[1]))
    r['zw'] = zw

wynik = dict(zrodlo=src.replace('\\', '/').split('/')[-1], czas=d.get('czasPc'),
             bez_nastawni={k.replace('Physical', ''): v for k, v in bez.items()},
             posterunki=dict(sorted(P.items(), key=lambda kv: (kv[0].startswith(('Szlak', 'Przejazdy')), nat(kv[0])))))
json.dump(wynik, open(out, 'w', encoding='utf-8'), ensure_ascii=False, separators=(',', ':'))
print(len(P), 'grup; bez nastawni:', dict(bez), 'logiczne nieprzypisane:', dict(nieprzyp))
kg = P['Kraków Główny']
print('KG', {k: len(v) for k, v in kg.items()})
