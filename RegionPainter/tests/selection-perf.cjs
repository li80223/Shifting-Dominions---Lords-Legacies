// Run `node RegionPainter/tests/selection-perf.cjs` for the regression check.
// Add `--bench` for timings, or `--ref dac11d6 --bench` for the original code.
// Synthetic, in-memory map; no painted map or browser service is read.
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const {performance} = require('node:perf_hooks');
const {createHash} = require('node:crypto');
const {execFileSync} = require('node:child_process');
const assert = require('node:assert/strict');

const refAt = process.argv.indexOf('--ref');
const html = refAt >= 0
  ? execFileSync('git', ['show', `${process.argv[refAt+1]}:RegionPainter/index.html`], {cwd:path.join(__dirname, '../..'), encoding:'utf8'})
  : fs.readFileSync(path.join(__dirname, '..', 'index.html'), 'utf8');
let script = html.match(/<script>\s*([\s\S]*?)<\/script>/)[1];
script = script.replace('window.claude?.hot?.ready ? window.claude.hot.ready(start) : start(window.claude?.hot?.data ?? {});', '');
const end = script.lastIndexOf('}');
script = script.slice(0, end) + `
globalThis.bench = {
  setup(m) { prepare(m); reg = Int32Array.from({length:N}, (_,f) => Math.floor(f/60)+1); terr = Int32Array.from({length:N}, (_,f) => Math.floor(f/1000)+1); riDirty = true; loaded = true; },
  select(id) { selR = id; showRegion(); },
  selectTerritory(id) { selT = id; showTerritory(); },
  details(id) { selR = id; const fs = facesOf(reg,id); return summary(fs,reg,id); },
  dirty() { riDirty = true; },
  settlements() { return ST.length; },
  stream(open) { if (open) LAND.add(22); else LAND.delete(22); },
  verify() {
    if (typeof SFACE !== 'undefined') for (let i=0;i<ST.length;i++)
      if (SFACE[i] !== faceAt(ST[i][1],ST[i][2])) throw Error('settlement face changed: '+i);
    for (const [a, ids] of [[reg,[1,20,300,700,900,1000]], [terr,[1,20,60]]]) for (const id of ids) {
      const expected = new Set();
      for (let e=0;e<EA.length;e++) { const b=EB[e]; if (b<0) continue; const x=a[EA[e]], y=a[b];
        if (x===id && y>0 && y!==id) expected.add(y); else if (y===id && x>0 && x!==id) expected.add(x); }
      const actual = summary(facesOf(a,id),a,id).nbs;
      if ([...expected].sort((x,y)=>x-y).join(',') !== [...actual].sort((x,y)=>x-y).join(',')) throw Error('neighbours changed: '+id);
    }
  }
};
` + script.slice(end);

const elements = new Map();
function element(id) {
  if (!elements.has(id)) elements.set(id, {
    style: {}, value: '1', checked: false, hidden: false, disabled: false,
    textContent: '', innerHTML: '',
    addEventListener() {}, setAttribute() {}, focus() {},
    getContext() { return {}; }, getBoundingClientRect() { return {left:0,top:0,width:1000,height:800}; }
  });
  return elements.get(id);
}
const document = {getElementById: element, activeElement: {tagName:'BODY'}};
const context = vm.createContext({document, window:{}, Path2D:class {moveTo(){} lineTo(){}}, ResizeObserver:class {observe(){}}, addEventListener() {}, setTimeout, clearTimeout, requestAnimationFrame() {}, console});
vm.runInContext(script, context, {filename:'RegionPainter/index.html'});
const {bench} = context;

function grid(width, height) {
  const vx = [];
  for (let y=0;y<=height;y++) for (let x=0;x<=width;x++) vx.push(x*100,y*100);
  const fv = [], fn = [], ft = [];
  for (let y=0;y<height;y++) for (let x=0;x<width;x++) {
    const v=y*(width+1)+x;
    fv.push(v,v+1,v+width+2,v+width+1); fn.push(4); ft.push(1);
  }
  const st = [];
  for (let i=0;i<400;i++) {
    const x=(i*73)%width, y=(i*131)%height;
    st.push([`place ${i}`,x+.5,y+.5,i%4?'v':'t']);
  }
  return {faces:width*height,vx,fv,fn,ft,st};
}

bench.setup(grid(300,200));
bench.verify();
const ids = [20, 300, 700, 900];
for (let i=0;i<40;i++) bench.select(ids[i%ids.length]);
const snapshot = ids.map(id => { bench.select(id); return [id, element('rfacts').innerHTML, element('rbars').innerHTML, bench.details(id).nbs.size]; });
for (const id of [1,20,60]) { bench.selectTerritory(id); snapshot.push([id, element('tfacts').innerHTML, element('tbars').innerHTML]); }
const signature = createHash('sha256').update(JSON.stringify(snapshot)).digest('hex');
assert.equal(signature, '88c38c46dda40858625b7017a2db4fc32f30f74653b1f6370b7113be67e68b55', 'selection details changed');
const rounds = process.argv.includes('--bench') ? 400 : 0;
const start = performance.now();
for (let i=0;i<rounds;i++) bench.select(ids[i%ids.length]);
const elapsed = performance.now()-start;
const terrStart = performance.now();
for (let i=0;i<rounds;i++) bench.selectTerritory([1,20,60][i%3]);
const terrElapsed = performance.now()-terrStart;
bench.dirty();
const coldStart = performance.now();
bench.select(ids[0]);
const cold = performance.now()-coldStart;
const small = grid(20,20);
small.ft[30] = 22;
bench.setup(small);
bench.stream(false);
bench.verify();
bench.stream(true);
bench.verify();
console.log(JSON.stringify({faces:60000,settlements:400,rounds,msPerShow:rounds?elapsed/rounds:null,msPerTerritory:rounds?terrElapsed/rounds:null,dirtyMs:cold,signature}));
