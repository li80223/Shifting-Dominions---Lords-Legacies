const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');

// Execute the page's saving functions unchanged, with only the surrounding UI and DB replaced.
const page = fs.readFileSync(path.join(__dirname, '..', 'index.html'), 'utf8');
const begin = page.indexOf('let db=undefined, dirty=');
const end = page.indexOf('function applyChunk', begin);
assert(begin >= 0 && end > begin, 'saving code boundaries changed');
const savingCode = page.slice(begin, end);

function harness(set) {
  const timers = new Map();
  let timerId = 0, writes = 0;
  const save = {textContent: '', classList: {toggle() {}}};
  const make = new Function('setTimeout', 'clearTimeout', 'save', `
    const CHUNK=1000, COLS={reg:'assign',terr:'terr'}, N=21000;
    const reg=new Int32Array(N), terr=new Int32Array(N);
    const arr=L=>L==='terr'?terr:reg, $=()=>save;
    let readOnly=false;
    let undoUpdates=0, selectionUpdates=0;
    const updUndo=()=>undoUpdates++, showSel=()=>selectionUpdates++;
    ${savingCode}
    return {
      markDirty, flush, flushSoon,
      setDb:value=>db=value,
      setFace:(face,value)=>reg[face]=value,
      state:()=>({dirty:dirty.size,inflight:inflight.size,status:save.textContent,readOnly,undoUpdates,selectionUpdates}),
    };
  `);
  const api = make((fn, delay) => { const id = ++timerId; timers.set(id, {fn, delay}); return id; }, id => timers.delete(id), save);
  api.setDb({doc: key => ({set: data => { writes++; return set(key, data); }, delete: () => set(key, null)})});
  return {
    api, timers,
    get writes() { return writes; },
    async fireOne() {
      const [id, timer] = timers.entries().next().value;
      timers.delete(id);
      await timer.fn();
    },
  };
}

async function fastRejectionAndRecovery() {
  let fail = true;
  const saved = new Map();
  const h = harness((key, data) => {
    if (fail) return Promise.reject(new Error('offline'));
    saved.set(key, data);
    return Promise.resolve();
  });
  for (let c = 0; c < 21; c++) { h.api.setFace(c * 1000, c + 1); h.api.markDirty('reg', c * 1000); }
  await h.api.flush();
  assert.equal(h.writes, 21);
  assert.equal(h.api.state().dirty, 21);
  assert.equal(h.api.state().inflight, 0);
  assert.equal(h.timers.size, 1, 'one retry timer for the first failure wave');
  await h.fireOne();
  assert.equal(h.writes, 42, 'one retry writes each dirty chunk once');
  assert.equal(h.timers.size, 1, 'one timer for the next failure wave');
  h.api.setFace(0, 99); h.api.markDirty('reg', 0);
  fail = false;
  await h.fireOne();
  assert.equal(h.writes, 63);
  assert.equal(saved.get('assign/c0').f[0], 99, 'latest edit survives retries');
  assert.equal(h.api.state().dirty, 0);
  assert.equal(h.api.state().status, 'All changes saved');
  assert.equal(h.timers.size, 0);
  return h.writes;
}

async function slowConcurrentFailures() {
  const pending = [];
  let fail = true;
  const h = harness(() => fail ? new Promise((resolve, reject) => pending.push({resolve, reject})) : Promise.resolve());
  for (let c = 0; c < 21; c++) h.api.markDirty('reg', c * 1000);
  const writing = h.api.flush();
  assert.equal(h.writes, 21);
  assert.equal(h.api.state().inflight, 21);
  h.api.setFace(0, 7); h.api.markDirty('reg', 0);
  for (const p of pending) p.reject(new Error('slow offline'));
  await writing;
  assert.equal(h.api.state().dirty, 21);
  assert.equal(h.api.state().inflight, 0);
  assert.equal(h.timers.size, 1, 'concurrent async failures share one timer');
  fail = false;
  await h.fireOne();
  assert.equal(h.writes, 42);
  assert.equal(h.api.state().status, 'All changes saved');
  assert.equal(h.timers.size, 0);
}

async function newEditMovesRetryForward() {
  let fail = true;
  const h = harness(() => fail ? Promise.reject(new Error('offline')) : Promise.resolve());
  h.api.markDirty('reg', 0);
  await h.api.flush();
  assert.equal([...h.timers.values()][0].delay, 3000);
  h.api.setFace(0, 42); h.api.markDirty('reg', 0);
  h.api.flushSoon();
  assert.equal(h.timers.size, 1, 'a new edit replaces the pending retry');
  assert.equal([...h.timers.values()][0].delay, 700);
  fail = false;
  await h.fireOne();
  assert.equal(h.api.state().dirty, 0);
  assert.equal(h.timers.size, 0);
}

async function terminalFailure(code, expectedStatus) {
  let failure = code;
  const h = harness((key) => {
    if (!failure) return Promise.resolve();
    // A transient error schedules a retry before the terminal error arrives.
    return Promise.reject(key.endsWith('c1') ? {code: failure} : new Error('offline'));
  });
  h.api.markDirty('reg', 0); h.api.markDirty('reg', 1000); h.api.markDirty('reg', 2000);
  await h.api.flush();
  assert.equal(h.api.state().dirty, 3);
  assert.equal(h.timers.size, 0, `${code} cancels a queued retry`);
  assert.equal(h.api.state().status, expectedStatus);
  if (code === 'invalid_argument') {
    assert.equal(h.api.state().readOnly, true);
    assert.equal(h.api.state().undoUpdates, 1);
    assert.equal(h.api.state().selectionUpdates, 1);
  } else {
    failure = null;
    h.api.flushSoon(); // a later user edit can try again after storage is available
    assert.equal(h.timers.size, 1);
    await h.fireOne();
    assert.equal(h.api.state().dirty, 0);
  }
}

(async () => {
  const writes = await fastRejectionAndRecovery();
  await slowConcurrentFailures();
  await newEditMovesRetryForward();
  await terminalFailure('quota_exceeded', "Storage is full, changes aren't saving");
  await terminalFailure('invalid_argument', 'View only: you can look but not change regions');
  console.log(`retry tests passed; 21 chunks, two failed waves and recovery: ${writes} writes`);
})().catch(e => { console.error(e); process.exitCode = 1; });
