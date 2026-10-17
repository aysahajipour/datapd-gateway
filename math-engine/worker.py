import json,sys
if sys.platform != "win32":
    import resource
    resource.setrlimit(resource.RLIMIT_CPU,(5,5))
    resource.setrlimit(resource.RLIMIT_AS,(384*1024*1024,384*1024*1024))
    resource.setrlimit(resource.RLIMIT_FSIZE,(0,0))
from engine import safe_execute
try:
    result=safe_execute(json.loads(sys.stdin.read(16385)))
    output=json.dumps(result,ensure_ascii=True)
    print(output if len(output)<=24000 else '{"status":"unsupported","code":"output_limit"}')
except Exception:
    print('{"status":"error","code":"worker_error"}')
