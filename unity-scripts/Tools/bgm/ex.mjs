import { readFileSync, writeFileSync } from 'node:fs';
const t = readFileSync('C:/dev_nonogames/nono-hd2d/lite/index.html', 'utf8');
const a = t.indexOf('const SONGS = {'), b = t.indexOf('\n  function freq');
const code = 'const bars=(arr)=>arr.flat();' + t.slice(a, b).replace(/;\s*$/, '') + ';SONGS';
const S = (0, eval)(code);
writeFileSync('songs.json', JSON.stringify(S));
console.log(Object.keys(S).join(','));
