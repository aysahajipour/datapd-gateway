import json,subprocess,threading,unittest,urllib.request,urllib.error
from unittest.mock import patch
from server import Server,Handler

class ServerTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.server=Server(('127.0.0.1',0),Handler)
        cls.thread=threading.Thread(target=cls.server.serve_forever,daemon=True);cls.thread.start()
        cls.url='http://127.0.0.1:'+str(cls.server.server_port)
    @classmethod
    def tearDownClass(cls):cls.server.shutdown();cls.server.server_close();cls.thread.join()
    def post(self,data):
        request=urllib.request.Request(self.url+'/calculate',data=data,headers={'Content-Type':'application/json'})
        try:
            with urllib.request.urlopen(request,timeout=12) as response:return response.status,json.load(response)
        except urllib.error.HTTPError as error:return error.code,json.load(error)
    def test_health(self):
        with urllib.request.urlopen(self.url+'/health') as response:self.assertEqual(json.load(response)['version'],'1.1.0')
    def test_real_worker(self):
        status,result=self.post(b'{"operation":"calculate","expression":"0.1+0.2"}')
        self.assertEqual(status,200);self.assertEqual(result['result']['text'],'3/10')
    def test_bad_json(self):self.assertEqual(self.post(b'{')[0],400)
    def test_input_limit(self):self.assertEqual(self.post(b'x'*17000)[0],413)
    def test_timeout(self):
        with patch('server.subprocess.run',side_effect=subprocess.TimeoutExpired('worker',7)):
            self.assertEqual(self.post(b'{}')[1]['status'],'timeout')
    def test_busy(self):
        import server
        server.slots.acquire();server.slots.acquire()
        try:self.assertEqual(self.post(b'{}')[0],503)
        finally:server.slots.release();server.slots.release()
    def test_worker_rejects_code(self):
        result=self.post(json.dumps({'operation':'calculate','expression':'__import__("os").system("id")'}).encode())[1]
        self.assertEqual(result['status'],'needs_clarification')

if __name__=='__main__':unittest.main()
