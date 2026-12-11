// Build-time only. The installed player reads the bundled local Korean catalog.
import {readFile, writeFile} from 'node:fs/promises';
import {items} from '../../anna/bundle/items.mjs';
import {chapters, outcomes, settings} from '../../anna/bundle/journey-stories.mjs';

const catalog = {
  items: items.map(i => ({
    id: i.id, region: i.region, slot: i.slot, name: i.name[1],
    description: i.description[1], rarity: i.rarity, source: i.reward,
  })),
  stories: Object.fromEntries(Object.entries(chapters).map(([arc, entries]) => [arc, {
    settings: settings[arc].map(pair => pair[1]),
    chapters: entries.map((c, index) => ({
      title: c[1], scene: c[3], labels: [c[5], c[7]], endings: outcomes[arc][index].map(pair => pair[1]),
    })),
  }])),
};
const path = new URL('./catalog_ko.json', import.meta.url);
const content = JSON.stringify(catalog, null, 2) + '\n';
if (process.argv.includes('--check')) {
  if ((await readFile(path, 'utf8')).replaceAll('\r\n', '\n') !== content) {
    throw Error('Regenerate the Unity catalog with node unity/service/export_catalog.mjs');
  }
} else {
  await writeFile(path, content);
}
