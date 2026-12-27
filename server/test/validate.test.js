import assert from 'node:assert/strict';
import { test } from 'node:test';
import { REFERENCE, scores } from '../public/scoring.js';
import { clean, Invalid } from '../src/validate.js';

const run = (changes = {}) => ({
  key: '0123456789abcdef0123456789abcdef', version: '1.6.0', nickname: 'Ada', cpu: 'Test CPU', threads: 12, gpu: 'Test GPU',
  ram: 32, laptop: true, profile: 'Full', cpuTemperature: 88.5, throttling: 1, metrics: { ...REFERENCE }, ...changes,
});

test('the reference PC gets 1000 points everywhere', () => {
  assert.deepEqual(new Set(Object.values(scores(REFERENCE))), new Set([1000]));
});

test('a normal run is kept, without unknown fields', () => {
  const { run: kept } = clean(run({ windowsUser: 'secret' }));
  assert.equal(kept.nickname, 'Ada');
  assert.equal(kept.gpuTemperature, null);
  assert.ok(!('windowsUser' in kept) && !('key' in kept));
});

test('optional fields may be missing', () => {
  const { run: kept } = clean(run({ nickname: '  ', profile: null, throttling: null }));
  assert.equal(kept.nickname, null);
});

test('invisible characters are removed from names', () => {
  assert.equal(clean(run({ nickname: 'A\u202Ed\u0000a ' })).run.nickname, 'Ada');
});

for (const [name, changes] of Object.entries({
  'impossible speed': { metrics: { ...REFERENCE, GpuScene: 1e9 } },
  'zero latency': { metrics: { ...REFERENCE, MemoryLatency: 0 } },
  'missing metric': { metrics: { ...REFERENCE, DiskRead: undefined } },
  'text as a number': { metrics: { ...REFERENCE, DiskRead: '2000' } },
  'no metrics': { metrics: null },
  'old version': { version: '1.4.0' },
  'long nickname': { nickname: 'x'.repeat(25) },
  'unknown profile': { profile: 'Turbo' },
  'bad key': { key: 'abc' },
  'no processor': { cpu: '' },
}))
  test('refused: ' + name, () => assert.throws(() => clean(run(changes)), Invalid));
