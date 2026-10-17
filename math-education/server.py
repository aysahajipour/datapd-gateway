import json,threading
from http.server import BaseHTTPRequestHandler,ThreadingHTTPServer
from library import Library
library=Library();slots=threading.BoundedSemaphore(8)
class Handler(BaseHTTPRequestHandler):
 def log_message(self,*args):pass
 def setup(self):super().setup();self.connection.settimeout(8)
 def respond(self,code,value):
  body=json.dumps(value,ensure_ascii=False).encode();self.send_response(code);self.send_header('Content-Type','application/json');self.send_header('Content-Length',str(len(body)));self.end_headers();self.wfile.write(body)
 def do_GET(self):
  if self.path!='/health':return self.respond(404,{'code':'not_found'})
  try:self.respond(200,{'status':'ok',**library.health()})
  except Exception:self.respond(503,{'status':'unavailable'})
 def do_POST(self):
  if self.path!='/search':return self.respond(404,{'code':'not_found'})
  try:size=int(self.headers.get('Content-Length','0'))
  except ValueError:return self.respond(400,{'code':'invalid_length'})
  if not 1<=size<=16384:return self.respond(413,{'code':'input_limit'})
  if not slots.acquire(blocking=False):return self.respond(503,{'status':'busy'})
  try:
   data=json.loads(self.rfile.read(size))
   if not isinstance(data,dict):return self.respond(400,{'code':'object_required'})
   self.respond(200,library.search(data.get('expression')))
  except (ValueError,UnicodeError):self.respond(400,{'code':'invalid_json'})
  except Exception:self.respond(503,{'status':'unavailable'})
  finally:slots.release()
if __name__=='__main__':ThreadingHTTPServer(('0.0.0.0',8080),Handler).serve_forever()
