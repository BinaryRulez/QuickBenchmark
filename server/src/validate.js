import { REFERENCE, ratio } from '../public/scoring.js';

const PROFILES = ['Eco', 'Standard', 'Full', 'Custom'];
/** Slower or faster than this many times the reference is not a real PC. */
const SLOWEST = 0.01, FASTEST = 15;

export class Invalid extends Error {}

function text(value, max, required) {
  if (value === undefined || value === null || value === '') {
    if (required) throw new Invalid('missing text');
    return null;
  }
  if (typeof value !== 'string') throw new Invalid('not a text');
  // No control, direction-changing or invisible characters.
  const clean = value.replace(/[\p{C}\p{Zl}\p{Zp}]/gu, '').replace(/\s+/g, ' ').trim();
  if (clean.length > max) throw new Invalid('text too long');
  if (!clean && required) throw new Invalid('missing text');
  return clean || null;
}

function number(value, min, max, required) {
  if (value === undefined || value === null) {
    if (required) throw new Invalid('missing number');
    return null;
  }
  if (typeof value !== 'number' || !(value >= min && value <= max)) throw new Invalid('number out of range');
  return value;
}

/** Keeps the known fields only, and throws Invalid when a run cannot be real. */
export function clean(input) {
  if (typeof input !== 'object' || input === null || Array.isArray(input)) throw new Invalid('not an object');
  if (typeof input.key !== 'string' || !/^[0-9a-f]{32}$/.test(input.key)) throw new Invalid('bad key');
  const version = /^(\d{1,3})\.(\d{1,3})\.(\d{1,3})$/.exec(input.version);
  // The graphics tests changed in 1.5: older runs cannot be compared.
  if (!version || +version[1] < 1 || (+version[1] === 1 && +version[2] < 5)) throw new Invalid('version too old');
  if (input.profile != null && !PROFILES.includes(input.profile)) throw new Invalid('unknown profile');

  const metrics = {};
  for (const name of Object.keys(REFERENCE)) {
    const value = number(input.metrics?.[name], 0, Number.MAX_VALUE, true);
    const speed = ratio(name, value);
    if (!(speed >= SLOWEST && speed <= FASTEST)) throw new Invalid(name + ' is not plausible');
    metrics[name] = Number(value.toPrecision(5));
  }
  return {
    key: input.key,
    run: {
      version: input.version,
      nickname: text(input.nickname, 24, false),
      model: text(input.model, 100, false),
      laptop: input.laptop === true,
      cpu: text(input.cpu, 100, true),
      threads: number(input.threads, 1, 1024, true),
      gpu: text(input.gpu, 100, true),
      integrated: input.integrated === true,
      ram: number(input.ram, 1, 8192, true),
      profile: input.profile ?? null,
      battery: input.battery === true,
      cpuTemperature: number(input.cpuTemperature, 1, 150, false),
      gpuTemperature: number(input.gpuTemperature, 1, 150, false),
      throttling: number(input.throttling, 0, 1000, false),
      metrics,
    },
  };
}
