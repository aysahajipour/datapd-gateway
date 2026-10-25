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
    def test_symbolic_inverse_preserves_determinant_restriction(self):
        r=self.run_math('matrix_inverse',matrix=[['x','0'],['0','1']])
        self.assertEqual(r['status'],'exact');self.assertIn('x != 0',r['restrictions'])
    def test_reject_code_and_resource_bombs(self):
        for value in ['__import__("os").system("id")','x.__class__','[x for x in (1,2)]','lambda:1','sin(x=1)','True','1/0','2**1000000','2**(2**10)','open("/etc/passwd")','x[0]','"abc"']:
            with self.subTest(value=value): self.assertEqual(self.run_math('calculate',value)['status'],'needs_clarification')
    def test_factor(self): self.assertEqual(self.text('factor','x^2-1'),'(x - 1)*(x + 1)')
    def test_expand(self): self.assertEqual(self.text('expand','(x+1)^2'),'x**2 + 2*x + 1')
    def test_missing_data(self): self.assertEqual(self.run_math('statistics')['status'],'needs_clarification')
    def test_unknown_op(self): self.assertEqual(self.run_math('exec','x')['status'],'unsupported')
    def test_linear_system(self):
        r=self.run_math('solve_system',equations=['x+y=3','x-y=1'],variables=['x','y'])
        self.assertEqual(r['result']['text'],'{(2, 1)}');self.assertEqual(r['verification'],'substitution_and_denominator_checks')
    def test_system_no_solution(self):
        r=self.run_math('solve_system',equations=['x+y=1','x+y=2'],variables=['x','y'])
        self.assertEqual(r['result']['text'],'EmptySet')
    def test_system_infinite_solutions(self):
        r=self.run_math('solve_system',equations=['x+y=2'],variables=['x','y'])
        self.assertEqual(r['result']['text'],'{(2 - y, y)}')
    def test_nonlinear_system_not_claimed_solved(self):
        self.assertEqual(self.run_math('solve_system',equations=['x*y=2'],variables=['x','y'])['status'],'unsupported')
    def test_invalid_systems(self):
        for kw in [dict(equations=[],variables=['x']),dict(equations=['x=1'],variables=['x','x']),dict(equations=['x=z'],variables=['x']),dict(equations=['x=1'],variables=['__import__'])]:
            with self.subTest(kw=kw):self.assertEqual(self.run_math('solve_system',**kw)['status'],'needs_clarification')
    def test_statistics_extended(self):
        r=self.run_math('statistics',values=['1','2','3','4'])['result']
        self.assertEqual(r['median']['text'],'5/2');self.assertEqual(r['min']['text'],'1');self.assertEqual(r['max']['text'],'4');self.assertEqual(r['population_stddev']['text'],'sqrt(5)/2')
    def test_precision_and_degree_conversion(self):
        self.assertEqual(self.text('calculate','sin(30*pi/180)'),'1/2')
        self.assertEqual(self.run_math('calculate','1/3',precision=25)['approximation']['digits'],25)
    def test_undefined_and_bounds(self):
        for args in [dict(operation='differentiate',expression='x',order=6),dict(operation='integrate',expression='x',lower='0'),dict(operation='matrix_inverse',matrix=[['1','2']]),dict(operation='statistics',values=['oo']),dict(operation='calculate',expression='1',url='http://evil')]:
            with self.subTest(args=args):self.assertEqual(safe_execute(args)['status'],'needs_clarification')

if __name__=='__main__': unittest.main()
