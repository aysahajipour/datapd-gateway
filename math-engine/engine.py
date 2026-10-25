"""Bounded mathematical DSL. Never evaluate Python or SymPy source from clients."""
import ast
import re
import sympy as s
from sympy.solvers.solveset import NonlinearError

VERSION = "1.1.0"
FUNCTIONS = {k: getattr(s, k) for k in ("sin", "cos", "tan", "asin", "acos", "atan", "sinh", "cosh", "tanh", "exp", "log", "sqrt", "Abs")}
OPERATIONS = {"calculate", "simplify", "expand", "factor", "solve", "solve_system", "differentiate", "integrate", "limit", "matrix_determinant", "matrix_inverse", "statistics"}
DIGITS = str.maketrans("۰۱۲۳۴۵۶۷۸۹٠١٢٣٤٥٦٧٨٩٫−×÷^", "01234567890123456789.-*/^")

class Invalid(ValueError):
    pass

class Parser:
    def __init__(self):
        self.symbols = {c: s.Symbol(c, real=True) for c in "xyzta bcn".replace(" ", "")}
        self.denominators = []

    def parse(self, text):
        if not isinstance(text, str) or not 0 < len(text) <= 512:
            raise Invalid("expression_length")
        text = text.translate(DIGITS).replace("^", "**").strip()
        try:
            tree = ast.parse(text, mode="eval")
        except (SyntaxError, ValueError, RecursionError):
            raise Invalid("expression_syntax")
        if sum(1 for _ in ast.walk(tree)) > 120:
            raise Invalid("expression_complexity")
        def visit(n, depth=0):
            if depth > 18:
                raise Invalid("expression_depth")
            if isinstance(n, ast.Constant) and type(n.value) in (int, float):
                raw = ast.get_source_segment(text, n)
                if not raw or len(raw) > 70 or not re.fullmatch(r"(?:\d+(?:\.\d*)?|\.\d+)(?:[eE][+-]?\d{1,3})?", raw):
                    raise Invalid("number_format")
                return s.Rational(raw)
            if isinstance(n, ast.Name):
                constants = {"pi": s.pi, "E": s.E, "oo": s.oo}
                if n.id in constants: return constants[n.id]
                if n.id in self.symbols: return self.symbols[n.id]
                raise Invalid("unknown_symbol")
            if isinstance(n, ast.UnaryOp) and isinstance(n.op, (ast.UAdd, ast.USub)):
                v = visit(n.operand, depth+1)
                return v if isinstance(n.op, ast.UAdd) else s.Mul(-1, v, evaluate=False)
            if isinstance(n, ast.BinOp):
                a, b = visit(n.left, depth+1), visit(n.right, depth+1)
                if isinstance(n.op, ast.Add): return s.Add(a,b,evaluate=False)
                if isinstance(n.op, ast.Sub): return s.Add(a,s.Mul(-1,b,evaluate=False),evaluate=False)
                if isinstance(n.op, ast.Mult): return s.Mul(a,b,evaluate=False)
                if isinstance(n.op, ast.Div):
                    if b.is_zero is True: raise Invalid("division_by_zero")
                    self.denominators.append(b)
                    return s.Mul(a,s.Pow(b,-1,evaluate=False),evaluate=False)
                if isinstance(n.op, ast.Pow):
                    # Prevent exponent towers even before symbolic evaluation.
                    if isinstance(n.right, ast.BinOp): raise Invalid("compound_exponent")
                    if b.is_number and (b.is_finite is not True or abs(b) > 1000): raise Invalid("exponent_limit")
                    if b.is_negative: self.denominators.append(a)
                    return s.Pow(a,b,evaluate=False)
            if isinstance(n, ast.Call) and isinstance(n.func, ast.Name) and n.func.id in FUNCTIONS and not n.keywords and len(n.args)==1:
                return FUNCTIONS[n.func.id](visit(n.args[0], depth+1), evaluate=False)
            raise Invalid("unsupported_syntax")
        return visit(tree.body)

def field_int(data, name, default, lo, hi):
    value=data.get(name,default)
    if type(value) is not int or not lo <= value <= hi: raise Invalid(name+"_range")
    return value

def encoded(value):
    if isinstance(value,dict): return {k:encoded(v) for k,v in value.items()}
    return {"text":s.sstr(value),"latex":s.latex(value)}

def execute(data):
    if not isinstance(data,dict): raise Invalid("object_required")
    op=data.get("operation")
    if op not in OPERATIONS: return {"status":"unsupported","code":"operation_not_supported"}
    allowed={"operation","expression","variable","order","lower","upper","point","direction","matrix","values","precision","equations","variables"}
    if set(data)-allowed: raise Invalid("unknown_fields")
    parser=Parser(); variable=data.get("variable","x")
    if variable not in parser.symbols: raise Invalid("variable")
    x=parser.symbols[variable]; verification="not_independently_verified"; notes=[]
    if op == "solve_system":
        equations,variables=data.get('equations'),data.get('variables')
        if not isinstance(equations,list) or not 1<=len(equations)<=4: raise Invalid('equations_required_max_4')
        if not isinstance(variables,list) or not 1<=len(variables)<=4 or any(not isinstance(v,str) or v not in parser.symbols for v in variables) or len(set(variables))!=len(variables): raise Invalid('variables_required_max_4')
        symbols=[parser.symbols[v] for v in variables];expressions=[]
        for equation in equations:
            if not isinstance(equation,str) or len(equation)>512: raise Invalid('equation_format')
            if equation.count('=')==1:
                left,right=equation.split('=');expression=parser.parse(left)-parser.parse(right)
            else: expression=parser.parse(equation)
            if expression.free_symbols-set(symbols): raise Invalid('other_variables_need_values')
            expressions.append(expression)
        try: value=s.linsolve(expressions,symbols)
        except NonlinearError: return {'status':'unsupported','code':'linear_systems_only'}
        for solution in value:
            substitutions=dict(zip(symbols,solution))
            if any(s.simplify(e.subs(substitutions,simultaneous=True))!=0 for e in expressions):
                return {'status':'unsupported','code':'solution_verification_inconclusive'}
            if any(s.simplify(d.subs(substitutions,simultaneous=True))==0 for d in parser.denominators):
                return {'status':'unsupported','code':'solution_domain_inconclusive'}
        verification='substitution_and_denominator_checks'
        notes.append('Solution tuple order: '+', '.join(variables)+'. Free variables denote infinitely many solutions; EmptySet means no solution.')
    elif op.startswith("matrix_"):
        rows=data.get("matrix")
        if not isinstance(rows,list) or not 1<=len(rows)<=6 or any(not isinstance(row,list) or len(row)!=len(rows) for row in rows): raise Invalid("square_matrix_required_max_6")
        matrix=s.Matrix([[parser.parse(v) for v in row] for row in rows])
        if op=="matrix_determinant": value=matrix.det()
        else:
            determinant=s.simplify(matrix.det())
            if determinant==0: return {"status":"undefined","code":"singular_matrix"}
            if determinant.free_symbols: parser.denominators.append(determinant)
            value=matrix.inv();verification="matrix_product_identity" if matrix*value==s.eye(len(rows)) else "not_independently_verified"
    elif op=="statistics":
        values=data.get("values")
        if not isinstance(values,list) or not 1<=len(values)<=100: raise Invalid("values_required_max_100")
        vs=[s.simplify(parser.parse(v)) for v in values]
        if any(v.is_real is not True or v.is_finite is not True or v.free_symbols for v in vs): raise Invalid("finite_real_values_required")
        count=len(vs);mean=sum(vs)/count;total=sum((v-mean)**2 for v in vs)
        ordered=sorted(vs);median=ordered[count//2] if count%2 else (ordered[count//2-1]+ordered[count//2])/2
        value={"count":s.Integer(count),"mean":mean,"median":median,"min":ordered[0],"max":ordered[-1],"population_variance":s.simplify(total/count),"population_stddev":s.sqrt(total/count)}
        if count>1:
            value["sample_variance"]=s.simplify(total/(count-1))
            value["sample_stddev"]=s.sqrt(total/(count-1))
        else: notes.append("Sample variance is undefined for fewer than two observations.")
    else:
        raw=data.get("expression","")
        if op=="solve" and isinstance(raw,str) and raw.count("=")==1:
            left,right=raw.split("=");expr=s.Add(parser.parse(left),-parser.parse(right),evaluate=False)
        else: expr=parser.parse(raw)
        if op=="solve":
            if expr.free_symbols-{x}: return {"status":"needs_clarification","code":"other_variables_need_values"}
            value=s.solveset(expr,x,domain=s.S.Reals)
            for den in parser.denominators: value=value-s.solveset(den,x,domain=s.S.Reals)
            if value.has(s.ConditionSet): return {"status":"unsupported","code":"symbolic_solution_not_resolved"}
            if isinstance(value,s.FiniteSet):
                valid=[]
                for root in value:
                    if any(s.simplify(d.subs(x,root))==0 for d in parser.denominators): continue
                    if s.simplify(expr.subs(x,root))!=0: return {"status":"unsupported","code":"solution_verification_inconclusive"}
                    valid.append(root)
                value=s.FiniteSet(*valid);verification="substitution_and_denominator_checks"
            elif value==s.EmptySet: verification="solver_empty_set_with_domain_exclusions"
            notes.append("Solutions are over the real numbers; original denominators must be nonzero.")
        elif op=="differentiate": value=s.diff(expr,x,field_int(data,"order",1,1,5))
        elif op=="integrate":
            if ("lower" in data)!=("upper" in data): raise Invalid("both_bounds_required")
            if "lower" in data:
                lower,upper=parser.parse(data['lower']),parser.parse(data['upper'])
                if lower.free_symbols or upper.free_symbols: raise Invalid("numeric_bounds_required")
                value=s.integrate(expr,(x,lower,upper))
                notes.append("Ordinary improper integral; not a Cauchy principal value.")
            else:
                value=s.integrate(expr,x)
                if not value.has(s.Integral) and s.simplify(s.diff(value,x)-expr)==0: verification="differentiate_antiderivative"
                notes.append("Add an arbitrary integration constant C.")
            if value.has(s.Integral): return {"status":"unsupported","code":"integral_not_resolved"}
        elif op=="limit":
            point=parser.parse(data.get("point","0"));direction=data.get("direction","both")
            if point.free_symbols or direction not in ("both","+","-"): raise Invalid("limit_parameters")
            if direction=="both" and point not in (s.oo,-s.oo):
                left=s.limit(expr,x,point,dir="-");right=s.limit(expr,x,point,dir="+")
                if left!=right: return {"status":"undefined","code":"two_sided_limit_does_not_exist","sides":encoded({"left":left,"right":right})}
                value=left
            else: value=s.limit(expr,x,point,dir="+" if direction=="both" else direction)
        else: value={"calculate":s.simplify,"simplify":s.simplify,"factor":s.factor,"expand":s.expand}[op](expr)
    if not isinstance(value,dict) and value.has(s.nan,s.zoo,s.oo,-s.oo):
        return {"status":"nonfinite","result":encoded(value),"notes":notes,"verification":"not_independently_verified"}
    result={"version":VERSION,"status":"exact","operation":op,"result":encoded(value),"verification":verification,"assumptions":["All declared variables are real.","Trigonometric angles are in radians."],"restrictions":[s.sstr(d)+" != 0" for d in parser.denominators],"notes":notes}
    if not isinstance(value,(dict,s.Set,s.MatrixBase)) and not value.free_symbols:
        result["approximation"]={"value":str(s.N(value,field_int(data,"precision",15,2,50))),"digits":data.get("precision",15)}
    return result

def safe_execute(data):
    try: return execute(data)
    except Invalid as e: return {"status":"needs_clarification","code":str(e)}
    except (ValueError,TypeError,NotImplementedError,ZeroDivisionError): return {"status":"unsupported","code":"calculation_not_resolved"}
