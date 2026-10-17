import unittest,json,tempfile,sqlite3
from pathlib import Path
from contextlib import closing
from library import Library,build,terms,ROOT
class LibraryTests(unittest.TestCase):
 @classmethod
 def setUpClass(cls):
  cls.temp=tempfile.TemporaryDirectory();cls.db=Path(cls.temp.name)/'index.sqlite';build(database=cls.db);cls.lib=Library(cls.db)
 @classmethod
 def tearDownClass(cls):cls.temp.cleanup()
 def test_collection_and_provenance(self):
  health=self.lib.health();self.assertEqual(health['books'],'4');self.assertGreater(int(health['sections']),140);self.assertGreater(int(health['chunks']),500)
  source=self.lib.search('chain rule')['sources'][0]
  self.assertIn('chain',source['section'].lower());self.assertTrue(source['url'].startswith('https://activecalculus.org/'));self.assertEqual(source['license'],'CC BY-SA 4.0');self.assertEqual(len(source['sourceSha256']),64)
 def test_retrieval_topics(self):
  for query,expected in [('integration by parts','integration'),('quadratic functions','quadratic'),('confidence intervals bootstrapping','confidence'),('variance standard deviation','numerical'),('partial derivatives gradient','derivative')]:
   with self.subTest(query=query):
    result=self.lib.search(query);self.assertEqual(result['status'],'found');self.assertTrue(any(expected in s['section'].lower() for s in result['sources']))
 def test_seven_language_basic_terms(self):
  for q in ['مشتق','derivative','اشتقاق','dérivée','미분','derivada','导数']:
   with self.subTest(query=q):self.assertEqual(self.lib.search(q)['status'],'found')
 def test_unknown_topic_abstains(self):self.assertEqual(self.lib.search('quantum chromodynamics')['status'],'no_results')
 def test_exact_bootstrap_topic_does_not_mix_proportion_comparison(self):
  sources=self.lib.search('bootstrap confidence interval')['sources']
  self.assertEqual(len(sources),1);self.assertEqual(sources[0]['section'],'Confidence intervals with bootstrapping');self.assertIn('sampling with replacement',sources[0]['excerpt'])
 def test_bounded_invalid_inputs(self):
  for q in [None,[],{},'', 'a'*301]:self.assertEqual(self.lib.search(q)['status'],'needs_clarification')
 def test_fts_and_sql_injection_remains_data(self):
  for q in ['" OR *; DROP TABLE chunks; --','http://169.254.169.254/latest/meta-data','NEAR(foo bar, 3)']:
   self.assertIn(self.lib.search(q)['status'],['found','no_results'])
  self.assertEqual(self.lib.health()['books'],'4')
 def test_excerpts_match_index_and_are_diverse(self):
  result=self.lib.search('derivative limit');self.assertLessEqual(len(result['sources']),3);self.assertEqual(len(set(s['url'] for s in result['sources'])),len(result['sources']))
  with closing(sqlite3.connect(self.db)) as db:
   for s in result['sources']:
    text=db.execute('SELECT text FROM chunks WHERE id=?',(s['id'][1:],)).fetchone()[0];self.assertTrue(text.startswith(s['excerpt']))
 def test_public_corpus_licenses_and_no_executable_content(self):
  data=json.loads((ROOT/'corpus.json').read_text(encoding='utf-8'))
  for book in data['books']:self.assertIn('CC BY-SA',book['license']);self.assertTrue(book['licenseEvidence'])
  for section in data['sections']:self.assertNotIn('<script',section['text']);self.assertGreater(len(section['text']),200)
if __name__=='__main__':unittest.main()
