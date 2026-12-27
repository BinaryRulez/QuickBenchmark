# Hall of Fame

The ranking at <https://quickbenchmark.pages.dev>: a Cloudflare Pages project with one server file and a
D1 (SQLite) database. It fits in the free plan.

| Path | Content |
|---|---|
| `public/` | The page. `scoring.js` must match `Scoring.cs`: a unit test of the app compares them |
| `src/index.js` | `GET`, `POST` and `DELETE` on `/api/runs`. Creates its table at the first request |
| `src/validate.js` | Refuses runs that cannot be real, and drops unknown fields |

```sh
npm ci
npm test
npm run dev      # http://localhost:8788, with a local database
npm run build    # makes dist/
```

## Deploy

In the Cloudflare dashboard, *Workers & Pages › quickbenchmark › Create deployment*, upload a zip of the
**content** of `dist/`. The project needs a D1 binding named `DB` (*Settings › Bindings*).

## Look after

- **Remove a result**: *D1 › quickbenchmark › Console*, `DELETE FROM runs WHERE id = 123;`
- **After changing the references** in `scoring.js`, the page is right at once, but `overall`, which only
  chooses the best run of each PC, keeps the old scale.
- **Limits**: 10 writes per minute for one address, 30 runs per day for one PC, 3,000 per day in all.
- **Privacy**: addresses are never stored. A PC is known by the hash of a random key that only the app has.
