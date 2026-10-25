"""Internal-only service. Deployment must use an isolated Docker network, no host port."""
import json,subprocess,sys,threading
from pathlib import Path
from http.server import BaseHTTPRequestHandler,HTTPServer
from socketserver import ThreadingMixIn

slots=threading.BoundedSemaphore(2)
class Handler(BaseHTTPRequestHandler):
    def setup(self):
        super().setup();self.connection.settimeout(10)
    def log_message(self,*args): pass  # Never log expressions, tokens or conversation content.
    def respond(self,status,value):
        body=json.dumps(value).encode()
        self.send_response(status);self.send_header('Content-Type','application/json');self.send_header('Content-Length',str(len(body)));self.end_headers();self.wfile.write(body)
    def do_GET(self):
        self.respond(200,{'status':'ok','version':'1.1.0'}) if self.path=='/health' else self.respond(404,{'code':'not_found'})
    def do_POST(self):
        if self.path!='/calculate': return self.respond(404,{'code':'not_found'})
        try: size=int(self.headers.get('Content-Length','0'))
        except ValueError: return self.respond(400,{'code':'invalid_length'})
        if not 1<=size<=16384: return self.respond(413,{'code':'input_limit'})
        if not slots.acquire(blocking=False): return self.respond(503,{'status':'busy'})
        try:
            data=self.rfile.read(size)
            json.loads(data)
            try:
                child=subprocess.run([sys.executable,'-B',str(Path(__file__).with_name('worker.py'))],input=data,capture_output=True,timeout=7)
                result=json.loads(child.stdout) if child.returncode==0 else {'status':'timeout','code':'worker_resource_limit'}
            except subprocess.TimeoutExpired: result={'status':'timeout','code':'wall_time_limit'}
            self.respond(200,result)
        except (ValueError,UnicodeError): self.respond(400,{'status':'needs_clarification','code':'invalid_json'})
        finally: slots.release()

class Server(ThreadingMixIn,HTTPServer):
    daemon_threads=True
    request_queue_size=8

if __name__=='__main__': Server(('0.0.0.0',8080),Handler).serve_forever()
