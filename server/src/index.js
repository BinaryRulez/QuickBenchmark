import { scores } from '../public/scoring.js';
import { clean, Invalid } from './validate.js';

const MAX_BODY = 8 * 1024;
/** Per day: for one PC, and for everybody (the free database plan is limited). */
const PC_PER_DAY = 30, ALL_PER_DAY = 3000;
const SHOWN = 1000;
const LIST_SECONDS = 30;
/** Writes per minute for one address, counted in memory only: addresses are never stored. */
const WRITES_PER_MINUTE = 10;

let ready;
let list = { text: null, until: 0 };
let writes = { minute: 0, counts: new Map() };

const json = (body, status = 200, headers = {}) =>
  new Response(typeof body === 'string' ? body : JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json; charset=utf-8', 'X-Content-Type-Options': 'nosniff', 'Cache-Control': 'no-store', ...headers },
  });

/** The tables are created at the first request: there is no migration to run. */
function prepare(db) {
  ready ??= db.batch([
    db.prepare(`CREATE TABLE IF NOT EXISTS runs (
      id INTEGER PRIMARY KEY AUTOINCREMENT,
      sent INTEGER NOT NULL,
      pc TEXT NOT NULL,
      gpu TEXT NOT NULL,
      profile TEXT NOT NULL,
      overall INTEGER NOT NULL,
      data TEXT NOT NULL,
      UNIQUE (pc, data)
    )`),
    db.prepare('CREATE INDEX IF NOT EXISTS runs_sent ON runs (sent)'),
    db.prepare('CREATE INDEX IF NOT EXISTS runs_pc ON runs (pc, sent)'),
  ]).catch((e) => {
    ready = undefined; // try again at the next request
    throw e;
  });
  return ready;
}

/** The database never holds the key itself. */
async function hash(key) {
  const bytes = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(key));
  return [...new Uint8Array(bytes)].map((b) => b.toString(16).padStart(2, '0')).join('');
}

async function body(request) {
  if (!(request.headers.get('Content-Type') ?? '').startsWith('application/json')) throw new Invalid('not JSON');
  if (Number(request.headers.get('Content-Length') ?? 0) > MAX_BODY) throw new Invalid('too long');
  const text = await request.text();
  if (text.length > MAX_BODY) throw new Invalid('too long');
  try {
    return JSON.parse(text);
  } catch {
    throw new Invalid('not JSON');
  }
}

async function add(request, db) {
  const { key, run } = clean(await body(request));
  const pc = await hash(key);
  const data = JSON.stringify(run);
  const known = await db.prepare('SELECT id FROM runs WHERE pc = ? AND data = ?').bind(pc, data).first('id');
  if (known) return json({ id: known });

  const now = Date.now(), day = now - 24 * 3600 * 1000;
  const [mine, all] = await db.batch([
    db.prepare('SELECT COUNT(*) AS n FROM runs WHERE pc = ? AND sent > ?').bind(pc, day),
    db.prepare('SELECT COUNT(*) AS n FROM runs WHERE sent > ?').bind(day),
  ]);
  if (mine.results[0].n >= PC_PER_DAY || all.results[0].n >= ALL_PER_DAY) return json({ error: 'daily limit reached' }, 429);

  const id = await db.prepare('INSERT INTO runs (sent, pc, gpu, profile, overall, data) VALUES (?, ?, ?, ?, ?, ?) RETURNING id')
    .bind(now, pc, run.gpu, run.profile ?? '', scores(run.metrics).Overall, data).first('id');
  list.until = 0;
  return json({ id }, 201);
}

/** Deletes everything that one PC has sent. */
async function remove(request, db) {
  const { key } = await body(request) ?? {};
  if (typeof key !== 'string') throw new Invalid('bad key');
  const { meta } = await db.prepare('DELETE FROM runs WHERE pc = ?').bind(await hash(key)).run();
  list.until = 0;
  return json({ deleted: meta.changes });
}

/** The best run of each PC for each graphics card and profile. */
async function read(db) {
  if (Date.now() >= list.until) {
    const { results } = await db.prepare(
      `SELECT id, sent, data, MAX(overall) AS best FROM runs GROUP BY pc, gpu, profile ORDER BY best DESC LIMIT ${SHOWN}`).all();
    const text = '[' + results.map((r) => `{"id":${r.id},"sent":${r.sent},"run":${r.data}}`).join(',') + ']';
    list = { text, until: Date.now() + LIST_SECONDS * 1000 };
  }
  return json(list.text);
}

function tooMany(address) {
  const minute = Math.floor(Date.now() / 60000);
  if (writes.minute !== minute) writes = { minute, counts: new Map() };
  const count = (writes.counts.get(address) ?? 0) + 1;
  writes.counts.set(address, count);
  return count > WRITES_PER_MINUTE;
}

export default {
  async fetch(request, env) {
    if (new URL(request.url).pathname !== '/api/runs') return env.ASSETS.fetch(request);
    try {
      const writing = request.method === 'POST' || request.method === 'DELETE';
      if (writing) {
        if (tooMany(request.headers.get('CF-Connecting-IP'))) return json({ error: 'too many requests' }, 429);
      } else if (request.method !== 'GET') return json({ error: 'method not allowed' }, 405, { Allow: 'GET, POST, DELETE' });
      await prepare(env.DB);
      return await (request.method === 'POST' ? add(request, env.DB) : request.method === 'DELETE' ? remove(request, env.DB) : read(env.DB));
    } catch (e) {
      if (e instanceof Invalid) return json({ error: e.message }, 400);
      console.error(e);
      return json({ error: 'server error' }, 500);
    }
  },
};
