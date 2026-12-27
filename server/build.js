// Makes dist/, the folder to upload to Cloudflare Pages: the page, and the server in one file.
import { cp, rm, writeFile } from 'node:fs/promises';
import { build } from 'esbuild';

await rm('dist', { recursive: true, force: true });
await cp('public', 'dist', { recursive: true });
await build({ entryPoints: ['src/index.js'], outfile: 'dist/_worker.js', bundle: true, format: 'esm', target: 'es2022' });
// The page itself is served without running the server, which has a daily limit.
await writeFile('dist/_routes.json', JSON.stringify({ version: 1, include: ['/api/*'], exclude: [] }));
