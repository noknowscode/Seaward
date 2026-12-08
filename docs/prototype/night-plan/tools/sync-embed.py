"""Re-embed the revised page into vendor/open-from-disk.js, which replaces the <x-dc> body at file: addresses."""
import json, sys, re
import os
folder = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
page = open(folder + '/Seaward-Night-Plan.dc.html', encoding='utf-8').read()
loader_path = folder + '/vendor/open-from-disk.js'
js = open(loader_path, encoding='utf-8').read()
key = "('27dc3b0b-c7d7-4106-bd7f-6adbb5523ec1', "
i = js.index(key) + len(key)
obj, end = json.JSONDecoder().raw_decode(js, i)
name = 'Seaward-Night-Plan.dc.html'
old = obj[name]
m_new = re.search(r'<x-dc(?:\s[^>]*)?>', page); e_new = page.rindex('</x-dc>')
m_old = re.search(r'<x-dc(?:\s[^>]*)?>', old); e_old = old.rindex('</x-dc>')
# the logic script follows </x-dc>, so carry the revised one across too
s_new = page[e_new:]
obj[name] = old[:m_old.end()] + page[m_new.end():e_new] + s_new
js = js[:i] + json.dumps(obj, ensure_ascii=False) + js[end:]
open(loader_path, 'w', encoding='utf-8', newline='\n').write(js)
print('embedded', len(obj[name]), 'chars')
