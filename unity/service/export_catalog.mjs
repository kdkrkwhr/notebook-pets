// Package the same offline items and journey chapters as the Anna UI.
import {readFile, writeFile} from 'node:fs/promises';
import {items} from '../../anna/bundle/items.mjs';
import {chapters, outcomes, settings} from '../../anna/bundle/journey-stories.mjs';

for (const [language, index] of [['en', 0], ['ko', 1]]) {
  const catalog = {
    items: items.map(i => ({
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
  const content = JSON.stringify(catalog, null, 2) + '\n';
  if (process.argv.includes('--check')) {
    if ((await readFile(path, 'utf8')).replaceAll('\r\n', '\n') !== content) {
      throw Error(`Regenerate ${path.pathname} with node unity/service/export_catalog.mjs`);
    }
  } else {
    await writeFile(path, content);
  }
}
