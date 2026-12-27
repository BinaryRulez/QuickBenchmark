// Same references and weights as src/QuickBenchmark/Bench/Scoring.cs: a unit test of the app compares both files.
export const REFERENCE = {
  Integer: 620,
  FloatingPoint: 270,
  Compression: 360,
  Sorting: 23,
  IntegerMulti: 4600,
  FloatingPointMulti: 1700,
  CompressionMulti: 2350,
  SortingMulti: 180,
  GpuCompute: 11500,
  GpuPixels: 660,
  GpuScene: 1100,
  MemoryCopy: 18,
  MemoryLatency: 85,
  DiskRead: 2000,
  DiskWrite: 1500,
  DiskRandomRead: 50,
};

export const CATEGORIES = {
  CpuSingle: { weight: 0.2, metrics: ['Integer', 'FloatingPoint', 'Compression', 'Sorting'] },
  CpuMulti: { weight: 0.2, metrics: ['IntegerMulti', 'FloatingPointMulti', 'CompressionMulti', 'SortingMulti'] },
  Graphics: { weight: 0.35, metrics: ['GpuCompute', 'GpuPixels', 'GpuScene'] },
  Memory: { weight: 0.1, metrics: ['MemoryCopy', 'MemoryLatency'] },
  Disk: { weight: 0.15, metrics: ['DiskRead', 'DiskWrite', 'DiskRandomRead'] },
};

/** 1 = as fast as the reference. */
export const ratio = (metric, value) =>
  metric === 'MemoryLatency' ? REFERENCE[metric] / value : value / REFERENCE[metric];

/** Points per category, plus Overall. */
export function scores(metrics) {
  const result = {};
  let sum = 0;
  for (const [name, { weight, metrics: names }] of Object.entries(CATEGORIES)) {
    const log = names.reduce((s, m) => s + Math.log(ratio(m, metrics[m])), 0) / names.length;
    result[name] = Math.round(1000 * Math.exp(log));
    sum += weight * Math.log(result[name]);
  }
  result.Overall = Math.round(Math.exp(sum));
  return result;
}
