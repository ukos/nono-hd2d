// タイトルとプレイ画面を、指定の画面サイズで撮る。 usage: node webshot.mjs <url> <出力の接頭辞> <幅> <高さ>
import { spawn } from 'node:child_process';
import { mkdtempSync, writeFileSync, readFileSync, existsSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
const [url, prefix, width, height] = process.argv.slice(2);
const profile = mkdtempSync(join(tmpdir(), 'edgecdp-'));
const child = spawn('C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', [`--user-data-dir=${profile}`,
  '--remote-debugging-port=0', '--no-first-run', '--no-default-browser-check', '--headless=new', '--use-angle=d3d11', 'about:blank'], { stdio: 'ignore' });
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const portFile = join(profile, 'DevToolsActivePort');
for (let i = 0; i < 100 && !existsSync(portFile); i++) await sleep(200);
const port = readFileSync(portFile, 'utf8').split('\n')[0];
const targets = await (await fetch(`http://127.0.0.1:${port}/json/list`)).json();
const ws = new WebSocket(targets.find((t) => t.type === 'page').webSocketDebuggerUrl);
await new Promise((r) => ws.addEventListener('open', r));
let id = 0; const pending = new Map(); const errors = [];
ws.addEventListener('message', (e) => {
  const m = JSON.parse(e.data);
  if (m.id) { pending.get(m.id)?.(m); pending.delete(m.id); return; }
  if (m.method === 'Runtime.exceptionThrown') errors.push(m.params.exceptionDetails.exception?.description ?? m.params.exceptionDetails.text);
  if (m.method === 'Log.entryAdded' && m.params.entry.level === 'error') errors.push(m.params.entry.text + ' ' + (m.params.entry.url ?? ''));
});
const send = (method, params = {}) => new Promise((r) => { pending.set(++id, r); ws.send(JSON.stringify({ id, method, params })); });
const shot = async (name) => writeFileSync(name, Buffer.from((await send('Page.captureScreenshot', { format: 'png' })).result.data, 'base64'));
await send('Runtime.enable'); await send('Log.enable'); await send('Page.enable');
await send('Emulation.setDeviceMetricsOverride', { width: Number(width), height: Number(height), deviceScaleFactor: 1, mobile: false });
await send('Page.navigate', { url });
await sleep(60000);
const key = async (type, k, code, vk) => send('Input.dispatchKeyEvent', { type, key: k, code, windowsVirtualKeyCode: vk });
const K = { right: ['ArrowRight', 'ArrowRight', 39], left: ['ArrowLeft', 'ArrowLeft', 37], down: ['ArrowDown', 'ArrowDown', 40], up: ['ArrowUp', 'ArrowUp', 38] };
const hold = async (dir, ms) => { await key('keyDown', ...K[dir]); await sleep(ms); await key('keyUp', ...K[dir]); };
const statsText = async () => (await send('Runtime.evaluate', { returnByValue: true, expression: `document.getElementById('stats')?.textContent` })).result?.result?.value;
let n = 0;
const snap = async (label) => { n++; await shot(`${prefix}-${String(n).padStart(2, '0')}-${label}.png`); console.log(n, label, await statsText()); };
await key('keyDown', 'q', 'KeyQ', 81); await sleep(200); await key('keyUp', 'q', 'KeyQ', 81);
await sleep(4000);
const T = 2200; // 切り替え後の待ち
await hold('right', 6300); await sleep(T); await snap('hakurei');
await hold('up', 1700); await sleep(T); await snap('shumatsu');
await hold('up', 2300); await hold('left', 6800); await sleep(T); await snap('reihou');
await hold('down', 3200); await sleep(T); await snap('lake-from-reihou');
await hold('down', 4200); await sleep(T); await snap('shakusa');
await hold('down', 900); await hold('right', 7200); await sleep(T); await snap('gunjou');
await hold('right', 13500); await sleep(T); await snap('umisoko');
await hold('up', 1600); await sleep(T); await snap('daishinrin');
await hold('up', 3600); await sleep(T); await snap('tasogare');
await hold('up', 2300); await hold('left', 6800); await sleep(T); await snap('shumatsu-from-tasogare');
console.log(prefix, 'stats:', await statsText(), 'errors:', errors.length, errors.slice(0, 5));
await send('Browser.close').catch(() => {});
setTimeout(() => { child.kill(); process.exit(0); }, 1500);
