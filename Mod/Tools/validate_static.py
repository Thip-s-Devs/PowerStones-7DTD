#!/usr/bin/env python3
"""Статическая проверка Config/*.xml и Localization.csv (корень мода = родитель Tools/). Не заменяет проверку в игре."""
import csv, glob, os, sys, xml.etree.ElementTree as ET
root = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
bad = 0
for f in sorted(glob.glob(os.path.join(root, 'Config', '**', '*.xml'), recursive=True)) + [os.path.join(root, 'ModInfo.xml')]:
    try: ET.parse(f); print('OK   xml', os.path.relpath(f, root))
    except Exception as e: print('FAIL xml', f, e); bad += 1
rows = list(csv.reader(open(os.path.join(root, 'Config', 'Localization.csv'), encoding='utf-8')))
n = len(rows[0]); keys = set()
for i, r in enumerate(rows[1:], 2):
    if len(r) != n: print('FAIL csv: строка', i, 'колонок', len(r), 'ожидалось', n); bad += 1
    if r[0] in keys: print('FAIL csv: дубль ключа', r[0]); bad += 1
    keys.add(r[0])
ru = rows[0].index('russian'); d = {r[0]: r[ru] for r in rows[1:] if len(r) == n}
for k, v in (('powerStoneSmall', 'Маленький камень'), ('powerStoneMedium', 'Средний камень'), ('powerStoneLarge', 'Большой камень'),
             ('powerStoneLuckLabel', 'Удача'), ('powerStoneLuckWithPotion', 'Эффективная удача')):
    if d.get(k) != v: print('FAIL csv', k, repr(d.get(k))); bad += 1
    else: print('OK   csv', k, '=', v)
print('ALL PASS' if not bad else '%d FAILED' % bad); sys.exit(1 if bad else 0)
