// Static server for the built Angular app (dist/hms/browser) with SPA fallback, gzip, and /api + /hubs proxied to an API instance.
// Stands in for the nginx described in the deployment notes, so the UI can be measured end to end on one machine.
//   node serve-ui.mjs [--port 4200] [--api http://127.0.0.1:5101] [--dir E:\newfolder_new\hms-ui\dist\hms\browser]
import http from 'node:http';
import { createReadStream, existsSync, statSync } from 'node:fs';
import { createGzip } from 'node:zlib';
import { extname, join, normalize } from 'node:path';

const arg = (n, d) => { const i = process.argv.indexOf('--' + n); return i > 0 ? process.argv[i + 1] : d; };
const PORT = +arg('port', 4200), API = new URL(arg('api', 'http://127.0.0.1:5101')), DIR = arg('dir', 'E:\\newfolder_new\\hms-ui\\dist\\hms\\browser');
const TYPES = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.json': 'application/json', '.svg': 'image/svg+xml', '.png': 'image/png', '.ico': 'image/x-icon', '.woff2': 'font/woff2', '.woff': 'font/woff', '.txt': 'text/plain' };

http.createServer((req, res) => {
  if (req.url.startsWith('/api/') || req.url.startsWith('/hubs/')) {
    const p = http.request({ host: API.hostname, port: API.port, method: req.method, path: req.url, headers: req.headers }, r => { res.writeHead(r.statusCode, r.headers); r.pipe(res); });
    p.on('error', () => { res.writeHead(502); res.end(); });
    return req.pipe(p);
  }
  let file = normalize(join(DIR, decodeURIComponent(req.url.split('?')[0])));
  if (!file.startsWith(DIR)) { res.writeHead(403); return res.end(); }
  if (!existsSync(file) || statSync(file).isDirectory()) file = join(DIR, 'index.html');   // SPA fallback
  const ext = extname(file), type = TYPES[ext] || 'application/octet-stream';
  const headers = { 'content-type': type, 'cache-control': /(chunk-|main-|styles-|polyfills-)[A-Za-z0-9_-]+\.(js|css)$/.test(file) ? 'public, max-age=31536000, immutable' : 'no-cache'   /* only content-hashed bundles are immutable; logos and the manifest keep their names and must revalidate */ };
  if (/gzip/.test(req.headers['accept-encoding'] || '') && /\.(js|css|html|json|svg)$/.test(ext)) {
    res.writeHead(200, { ...headers, 'content-encoding': 'gzip', vary: 'accept-encoding' });
    createReadStream(file).pipe(createGzip({ level: 6 })).pipe(res);
  } else { res.writeHead(200, headers); createReadStream(file).pipe(res); }
}).listen(PORT, '127.0.0.1', () => console.log(`UI on http://127.0.0.1:${PORT} -> API ${API.origin}`));
