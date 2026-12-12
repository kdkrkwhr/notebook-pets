// Keep the shared items and journey chapters, then append Atelier's fitted equipment.
import {readFile, writeFile} from 'node:fs/promises';
import {items} from '../../anna/bundle/items.mjs';
import {atelierItems} from './atelier_items.mjs';
import {chapters, outcomes, settings} from '../../anna/bundle/journey-stories.mjs';
import {themes} from '../../anna/bundle/themes.mjs';

async function exportJson(path, value) {
  const content = JSON.stringify(value, null, 2) + '\n';
  if (process.argv.includes('--check')) {
    if ((await readFile(path, 'utf8')).replaceAll('\r\n', '\n') !== content) {
      throw Error(`Regenerate ${path.pathname} with node unity/service/export_catalog.mjs`);
    }
  } else {
    await writeFile(path, content);
  }
}

for (const [language, index] of [['en', 0], ['ko', 1]]) {
  const catalog = {
    items: [...items, ...atelierItems].map(i => ({
      id: i.id, region: i.region, slot: i.slot, name: i.name[index],
      description: i.description[index], rarity: i.rarity, source: i.reward,
    })),
    stories: Object.fromEntries(Object.entries(chapters).map(([arc, entries]) => [arc, {
      settings: settings[arc].map(pair => pair[index]),
      chapters: entries.map((c, chapter) => ({
        title: c[index], scene: c[2 + index], labels: [c[4 + index], c[6 + index]],
        endings: outcomes[arc][chapter].map(pair => pair[index]),
      })),
    }])),
  };
  const path = new URL(`./catalog_${language}.json`, import.meta.url);
  await exportJson(path, catalog);
}

// The Windows theme picker uses the same localized titles and palette swatches as the original notebook.
const css = await readFile(new URL('../../anna/bundle/themes.css', import.meta.url), 'utf8');
const palettes = themes.map(({id, en, ko}) => {
  const colors = {};
  for (const block of css.matchAll(/\[data-palette="([^"]+)"\]\s*\{([^{}]+)\}/g)) {
    if (block[1] !== id) continue;
    for (const [_, role, color] of block[2].matchAll(/--([\w-]+):(#\w+)/g)) colors[role] = color;
  }
  for (const role of ['page','paper','grid','frame','ink','muted','green','gold','surface','hover',
                      'user-surface','action','action-hover','action-ink','danger-surface','danger-ink']) {
    if (!colors[role]) throw Error(`Missing ${role} in ${id}`);
  }
  return {id, en: en[0], ko: ko[0], colors};
});
await exportJson(new URL('../Assets/Resources/NotebookThemes.json', import.meta.url), palettes);
