"""Maintainer-only public-source import; never called from a user request.
Requires requests and beautifulsoup4. Content derivatives retain each source license.
"""
import concurrent.futures,datetime,hashlib,json,re,time,subprocess,sys
from pathlib import Path
from urllib.parse import urljoin,urlparse
import requests
from bs4 import BeautifulSoup
ROOT=Path(__file__).parent;CACHE=ROOT/'.cache';CACHE.mkdir(exist_ok=True)
BOOKS=[
 {'id':'prelude','title':'Active Prelude to Calculus','authors':'Matthew Boelkins and contributing authors','base':'https://activecalculus.org/prelude/','license':'CC BY-SA 4.0','licenseUrl':'https://creativecommons.org/licenses/by-sa/4.0/'},
 {'id':'single','title':'Active Calculus, 2nd Edition','authors':'Matthew Boelkins, David Austin, Steven Schlicker and contributing authors','base':'https://activecalculus.org/single/','license':'CC BY-SA 4.0','licenseUrl':'https://creativecommons.org/licenses/by-sa/4.0/'},
 {'id':'multi','title':'Active Calculus – Multivariable, 2nd Edition','authors':'Nicholas Long, Mitchel T. Keller and Steven Schlicker','base':'https://activecalculus.org/multi/','license':'CC BY-SA 4.0','licenseUrl':'https://creativecommons.org/licenses/by-sa/4.0/'}]
def download(url):
 path=CACHE/(hashlib.sha256(url.encode()).hexdigest()+'.html')
 if path.exists() and '--refresh' not in sys.argv:return path.read_text(encoding='utf-8')
 for attempt in range(3):
  try:
   r=requests.get(url,timeout=(12,30),headers={'User-Agent':'VitMeet-Educational-Source-Importer/1.0'});r.raise_for_status();text=r.content.decode('utf-8');path.write_text(text,encoding='utf-8');return text
  except requests.RequestException:
   if attempt==2:raise
   time.sleep(1+attempt)
def page(item):
 book,url,title=item;html=download(url);soup=BeautifulSoup(html,'html.parser');main=soup.select_one('main')
 if main is None:raise ValueError('Missing content: '+url)
 for el in main.select('script,style,nav,svg,img,iframe,.hidden-content,.knowl-hidden') :el.decompose()
 text=re.sub(r'\s+',' ',main.get_text(' ',strip=True)).strip()
 if len(text)<200:raise ValueError('Empty section: '+url)
 return {'bookId':book['id'],'title':title,'url':url,'text':text,'sourceSha256':hashlib.sha256(html.encode()).hexdigest()}
def main():
 sections=[]
 for b in BOOKS:
  license_html=download(b['base']+'frontmatter-3.html');soup=BeautifulSoup(license_html,'html.parser')
  assert 'creativecommons.org/licenses/by-sa/4.0' in license_html
  b['licenseEvidence']=soup.select_one('main').get_text(' ',strip=True)
  pages={}
  for a in soup.select('nav a[href]'):
   href=a['href'];title=a.get_text(' ',strip=True)
   if '#' in href or not re.match(r'^\d+\.\d+\s',title):continue
   url=urljoin(b['base'],href)
   if not url.startswith(b['base']) or not url.endswith('.html'):continue
   pages[url]=title
  assert len(pages)>=20,(b['id'],len(pages))
  print('IMPORT',b['id'],len(pages),flush=True)
  with concurrent.futures.ThreadPoolExecutor(max_workers=4) as pool:sections.extend(pool.map(page,[(b,u,t) for u,t in pages.items()]))
 # Pinned public source revision for the statistics text. No R code is executed.
 revision=subprocess.check_output(['gh','api','repos/OpenIntroStat/ims/commits/HEAD','--jq','.sha'],text=True).strip()
 def github(path):return subprocess.check_output(['gh','api',f'repos/OpenIntroStat/ims/contents/{path}?ref={revision}','-H','Accept: application/vnd.github.raw+json'],text=True,encoding='utf-8')
 license_text=github('LICENSE.md');assert 'BY-SA' in license_text or 'by-sa' in license_text
 book={'id':'ims','title':'Introduction to Modern Statistics, 2nd Edition','authors':'Mine Cetinkaya-Rundel and Johanna Hardin; derived from work by Diez, Barr and Cetinkaya-Rundel','base':'https://openintro-ims.netlify.app/','license':'CC BY-SA 3.0','licenseUrl':'https://creativecommons.org/licenses/by-sa/3.0/','revision':revision,'licenseEvidence':license_text}
 files=json.loads(subprocess.check_output(['gh','api',f'repos/OpenIntroStat/ims/contents?ref={revision}'],text=True,encoding='utf-8'))
 for f in files:
  name=f['name']
  if not re.match(r'^(data-|explore-|foundations-|inference-|inf-model-|model-).*\.qmd$',name) or 'applications' in name:continue
  raw=github(name);text=re.sub(r'```[\s\S]*?```',' ',raw);text=re.sub(r'`r [^`]*`','[value calculated in original source]',text);text=re.sub(r'!\[[^\]]*\]\([^)]*\)','',text);text=re.sub(r'\{[#.][^\n}]*\}','',text);text=re.sub(r'\s+',' ',text).strip()
  title=re.search(r'^#\s+([^\n{]+)',raw,re.M)
  sections.append({'bookId':'ims','title':title.group(1).strip() if title else name[:-4],'url':book['base']+name.replace('.qmd','.html'),'text':text,'sourceSha256':hashlib.sha256(raw.encode()).hexdigest()})
 BOOKS.append(book)
 data={'format':1,'retrievedAt':datetime.datetime.now(datetime.timezone.utc).isoformat(),'changes':'Text extracted, navigation/code/images omitted and whitespace normalized; chunking happens during index build. Not endorsed by the original authors. Original formulas are preserved where available.','books':BOOKS,'sections':sections}
 encoded=json.dumps(data,ensure_ascii=False,indent=2);temporary=ROOT/'corpus.json.tmp';temporary.write_text(encoded,encoding='utf-8');temporary.replace(ROOT/'corpus.json');print('IMPORTED',len(BOOKS),'books',len(sections),'sections',len(encoded),'characters',flush=True)
if __name__=='__main__':main()
