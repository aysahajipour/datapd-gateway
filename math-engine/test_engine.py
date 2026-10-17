import unittest
from engine import safe_execute

class EngineTests(unittest.TestCase):
    def run_math(self,op,expression=None,**kw):
        return safe_execute(dict(operation=op,**({'expression':expression} if expression is not None else {}),**kw))
    def text(self,op,expression,**kw):
        r=self.run_math(op,expression,**kw);self.assertEqual(r['status'],'exact',r);return r['result']['text']
    def test_decimal_exact(self): self.assertEqual(self.text('calculate','0.1+0.2'),'3/10')
    def test_large_product(self): self.assertEqual(self.text('calculate','987654321*123456789'),'121932631112635269')
    def test_persian_arabic(self): self.assertEqual(self.text('calculate','۰٫۱+٠٫٢'),'3/10')
    def test_real_square_root(self): self.assertEqual(self.text('simplify','sqrt(x^2)'),'Abs(x)')
    def test_domain_exclusion(self): self.assertEqual(self.text('solve','(x^2-1)/(x-1)=2'),'EmptySet')
    def test_cancelled_domain_preserved(self):
        r=self.run_math('simplify','(x^2-1)/(x-1)');self.assertEqual(r['result']['text'],'x + 1');self.assertTrue(r['restrictions'])
    def test_root_verification(self):
        r=self.run_math('solve','x^2=4');self.assertEqual(r['result']['text'],'{-2, 2}');self.assertEqual(r['verification'],'substitution_and_denominator_checks')
    def test_derivative(self): self.assertEqual(self.text('differentiate','exp(x^2)'),'2*x*exp(x**2)')
    def test_antiderivative(self): self.assertEqual(self.run_math('integrate','2*x')['verification'],'differentiate_antiderivative')
    def test_improper_integral(self): self.assertEqual(self.run_math('integrate','1/x',lower='-1',upper='1')['status'],'nonfinite')
    def test_definite_integral(self): self.assertEqual(self.text('integrate','x',lower='0',upper='2'),'2')
    def test_limit(self): self.assertEqual(self.text('limit','sin(x)/x',point='0'),'1')
    def test_two_sided_limit(self): self.assertEqual(self.run_math('limit','1/x',point='0')['status'],'undefined')
    def test_variance(self):
        r=self.run_math('statistics',values=['1','2','3']);self.assertEqual(r['result']['population_variance']['text'],'2/3');self.assertEqual(r['result']['sample_variance']['text'],'1')
    def test_sample_singleton(self): self.assertNotIn('sample_variance',self.run_math('statistics',values=['1'])['result'])
    def test_matrix(self): self.assertEqual(self.run_math('matrix_inverse',matrix=[['1','2'],['3','4']])['verification'],'matrix_product_identity')
    def test_singular_matrix(self): self.assertEqual(self.run_math('matrix_inverse',matrix=[['1','2'],['2','4']])['status'],'undefined')
    def test_reject_code_and_resource_bombs(self):
        for value in ['__import__("os").system("id")','x.__class__','[x for x in (1,2)]','lambda:1','sin(x=1)','True','1/0','2**1000000','2**(2**10)','open("/etc/passwd")','x[0]','"abc"']:
            with self.subTest(value=value): self.assertEqual(self.run_math('calculate',value)['status'],'needs_clarification')
    def test_factor(self): self.assertEqual(self.text('factor','x^2-1'),'(x - 1)*(x + 1)')
    def test_expand(self): self.assertEqual(self.text('expand','(x+1)^2'),'x**2 + 2*x + 1')
    def test_missing_data(self): self.assertEqual(self.run_math('statistics')['status'],'needs_clarification')
    def test_unknown_op(self): self.assertEqual(self.run_math('exec','x')['status'],'unsupported')

if __name__=='__main__': unittest.main()
