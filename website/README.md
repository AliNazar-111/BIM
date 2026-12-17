# The website

The product's website and its documentation, built with [Astro](https://astro.build) and
[Starlight](https://starlight.astro.build). Needs Node 20 or later.

```powershell
npm install            # once
npm run dev            # http://localhost:4321, reloads as pages change
npm run build          # the finished site in dist/, with its search index
npm run docs:import    # rewrite the documentation pages from ../README.md
```

## Where things are

| Path | What it is |
| --- | --- |
| `src/content/docs/index.mdx` | The home page |
| `src/content/docs/features.mdx`, `download.mdx` | The Features and Download pages |
| `src/content/docs/getting-started/install.md`, `first-project.mdx`, `workspace.md` | Getting started, written by hand |
| `src/content/docs/<area>/<topic>.md` | One page per topic, made from the README by `docs:import` |
| `src/content/docs/documentation.mdx`, `tasks.md`, `<area>/index.mdx` | The documentation home, every task A to Z, and each area's overview, made by `docs:import` |
| `src/assets/screens/` | Screenshots of the app |
| `src/styles/custom.css` | Colours and the home page's layout |
| `src/components/HeaderLinks.astro` | Features, Download and Documentation in the header |
| `scripts/import-readme.mjs` | Sorts the README's tasks into topics and writes the pages |

## How the documentation follows the README

Each row of the README's **Using the app** table is a task. `docs:import` sorts them into
topics by the `RUNS` list in the script (a run of rows goes with the topic of the row that
starts it) and writes each topic as a page, one heading per task. A new row lands in the
topic of the run it is added to; a new kind of row wants a new marker in `RUNS`.

Every generated page has a line saying so. Delete that line and the page is yours: the
script leaves it alone from then on, so a topic can be rewritten properly by hand while the
rest keep following the README.

"BIMDesigner" stands in until the app's name is chosen. The header and the browser tab take it
from `NAME` in `astro.config.mjs`; the pages' own text says it as the README does, so a new
name means changing it there too and running `docs:import` again.
