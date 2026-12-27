import { CATEGORIES, scores } from './scoring.js';

const TEXTS = {
  en: {
    get: 'Get the app', search: 'Search', graphics: 'Graphics card', profile: 'Profile', kind: 'PC', sort: 'Sort by',
    all: 'All', laptop: 'Laptops', desktop: 'Desktops', unknown: 'Not reported', integrated: 'integrated', battery: 'on battery',
    anonymous: 'Anonymous', Overall: 'Overall score', loading: 'Loading…', failed: 'Could not load the results. Try again in a minute.',
    empty: 'No result yet. Send yours from the app.', none: 'No result matches these filters.',
    count: (n) => (n === 1 ? '1 result' : `${n} results`), threads: 'threads', ram: 'GB RAM', cpu: 'CPU', gpu: 'graphics',
    throttling: (n) => (n === 0 ? 'no throttling' : `throttled ${n === 1 ? 'once' : n + ' times'}`),
    CpuSingle: 'One core', CpuMulti: 'All cores', Graphics: 'Graphics', Memory: 'Memory', Disk: 'Disk',
    Eco: 'Eco', Standard: 'Standard', Full: 'Full power', Custom: 'Custom',
    mine: 'Your result is in the Hall of Fame.', better: 'Your result was received. Only your best run is shown for each profile.',
    remove: 'Delete all my results', confirm: 'Click again to delete them for good', removed: 'All the results of this PC are deleted.', notRemoved: 'The deletion failed. Try again in a minute.',
    note: '1,000 points ≈ a mid-range PC. Results are sent by players and are not verified. Each PC shows its best run per graphics card and profile.',
  },
  fr: {
    get: "Obtenir l'appli", search: 'Rechercher', graphics: 'Carte graphique', profile: 'Profil', kind: 'PC', sort: 'Trier par',
    all: 'Tous', laptop: 'PC portables', desktop: 'PC fixes', unknown: 'Non indiqué', integrated: 'intégrée', battery: 'sur batterie',
    anonymous: 'Anonyme', Overall: 'Score global', loading: 'Chargement…', failed: 'Impossible de charger les résultats. Réessaie dans une minute.',
    empty: "Aucun résultat pour l'instant. Envoie le tien depuis l'appli.", none: 'Aucun résultat ne correspond à ces filtres.',
    count: (n) => (n === 1 ? '1 résultat' : `${n} résultats`), threads: 'threads', ram: 'Go de RAM', cpu: 'processeur', gpu: 'graphique',
    throttling: (n) => (n === 0 ? 'aucun throttling' : `throttling ${n} fois`),
    CpuSingle: 'Un cœur', CpuMulti: 'Tous les cœurs', Graphics: 'Graphique', Memory: 'Mémoire', Disk: 'Disque',
    Eco: 'Éco', Standard: 'Standard', Full: 'Full power', Custom: 'Personnalisé',
    mine: 'Ton résultat est dans le Hall of Fame.', better: 'Ton résultat est bien reçu. Seul ton meilleur test est affiché pour chaque profil.',
    remove: 'Supprimer tous mes résultats', confirm: 'Clique encore pour les supprimer définitivement', removed: 'Tous les résultats de ce PC sont supprimés.', notRemoved: 'La suppression a échoué. Réessaie dans une minute.',
    note: '1 000 points ≈ un PC de milieu de gamme. Les résultats sont envoyés par les joueurs et ne sont pas vérifiés. Chaque PC montre son meilleur test par carte graphique et par profil.',
  },
};
const language = navigator.language.startsWith('fr') ? 'fr' : 'en';
const t = TEXTS[language];
const $ = (id) => document.getElementById(id);
document.documentElement.lang = language;
for (const e of document.querySelectorAll('[data-text]')) e.textContent = t[e.dataset.text];

// The app opens "#run=ID&key=KEY". The part after # never reaches the server, and it leaves the address bar at once.
const link = new URLSearchParams(location.hash.slice(1));
const mine = { id: Number(link.get('run')), key: link.get('key') };
if (location.hash) history.replaceState(null, '', location.pathname);

let runs = [];

function element(tag, className, text) {
  const e = document.createElement(tag);
  if (className) e.className = className;
  if (text !== undefined) e.textContent = text;
  return e;
}

function options(select, entries) {
  const value = select.value;
  select.replaceChildren(...entries.map(([v, text]) => new Option(text, v)));
  if (entries.some(([v]) => v === value)) select.value = value;
}

function row({ id, run, score }, rank, sort) {
  const li = element('li', id === mine.id ? 'mine' : '');
  const who = element('div');
  who.append(element('div', 'name', run.nickname ?? t.anonymous));
  const gpu = run.gpu + (run.integrated ? ` (${t.integrated})` : '');
  who.append(element('div', 'hardware', [run.cpu, gpu, `${run.ram} ${t.ram}`, run.model].filter(Boolean).join('  ·  ')));
  const details = element('div', 'details');
  const degrees = (name, v) => (v == null ? null : `${name} ${Math.round(v)} °C`);
  details.append([run.profile && t[run.profile], run.battery && t.battery, degrees(t.cpu, run.cpuTemperature), degrees(t.gpu, run.gpuTemperature)]
    .filter(Boolean).join('  ·  '));
  if (run.throttling != null) {
    if (details.textContent) details.append('  ·  ');
    details.append(element('span', run.throttling > 0 ? 'hot' : '', t.throttling(run.throttling)));
  }
  who.append(details);
  const list = element('dl');
  for (const name of Object.keys(CATEGORIES)) {
    const item = element('div');
    const bar = element('meter-bar'), fill = element('i');
    fill.style.width = Math.min(100, score[name] / 20) + '%'; // full bar = 2,000 points, as in the app
    bar.append(fill);
    item.append(element('dt', '', t[name]), element('dd', '', score[name].toLocaleString(language)), bar);
    list.append(item);
  }
  li.append(element('div', 'rank', rank), who, element('div', 'points', score[sort].toLocaleString(language)), list);
  return li;
}

function show() {
  const words = $('search').value.toLowerCase().split(/\s+/).filter(Boolean);
  const gpu = $('gpu').value, profile = $('profile').value, kind = $('kind').value, sort = $('sort').value;
  const found = runs.filter(({ run }) =>
    (!gpu || run.gpu === gpu)
    && (!profile || (run.profile ?? 'unknown') === profile)
    && (!kind || run.laptop === (kind === 'laptop'))
    && words.every((w) => [run.nickname, run.cpu, run.gpu, run.model].join(' ').toLowerCase().includes(w)))
    .sort((a, b) => b.score[sort] - a.score[sort]);
  $('status').textContent = !runs.length ? t.empty : !found.length ? t.none : t.count(found.length);
  $('runs').replaceChildren(...found.map((r, i) => row(r, i + 1, sort)));
}

async function load() {
  $('status').textContent = t.loading;
  try {
    const response = await fetch('api/runs');
    if (!response.ok) throw new Error(response.status);
    runs = (await response.json()).map((r) => ({ ...r, score: scores(r.run.metrics) }));
  } catch (e) {
    console.error(e);
    $('status').textContent = t.failed;
    return;
  }
  options($('gpu'), [['', t.all], ...[...new Set(runs.map((r) => r.run.gpu))].sort().map((g) => [g, g])]);
  show();
}

function showMine() {
  if (!mine.id || !mine.key) return;
  const [text, button] = $('mine').children;
  $('mine').hidden = false;
  text.textContent = runs.some((r) => r.id === mine.id) ? t.mine : t.better;
  button.textContent = t.remove;
  button.onclick = () => {
    button.textContent = t.confirm;
    button.onclick = async () => {
      button.disabled = true;
      const response = await fetch('api/runs', {
        method: 'DELETE', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ key: mine.key }),
      }).catch(() => null);
      button.disabled = false;
      if (!response?.ok) {
        text.textContent = t.notRemoved;
        return;
      }
      button.hidden = true;
      text.textContent = t.removed;
      await load();
    };
  };
}

options($('profile'), [['', t.all], ...['Eco', 'Standard', 'Full', 'Custom', 'unknown'].map((p) => [p, t[p]])]);
options($('kind'), [['', t.all], ['laptop', t.laptop], ['desktop', t.desktop]]);
options($('sort'), ['Overall', ...Object.keys(CATEGORIES)].map((c) => [c, t[c]]));
$('filters').addEventListener('input', show);
$('filters').addEventListener('submit', (e) => e.preventDefault());
await load();
showMine();
document.querySelector('li.mine')?.scrollIntoView({ block: 'center' });
