import {build} from 'esbuild';
import {readFile, writeFile, mkdir} from 'node:fs/promises';
import {createHash} from 'node:crypto';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {validateRecipe} from './buddy.mjs';

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here,'../..');
const args = process.argv.slice(2);
if (args.length !== 0 && args.length !== 3) throw Error('Usage: node build.mjs [drawing.png recipe.json output.html]');
const inputs = args.length ? [[args[0],args[1],'custom','내 버디']] : [
  [path.join(root,'anna/store/demo/reference.png'),path.join(here,'samples/sprout.json'),'sprout','모리'],
  [path.join(root,'assets/starters-v1/mammal_fire_stage1.png'),path.join(here,'samples/cub.json'),'cub','불꽃 아기곰'],
  [path.join(root,'assets/starters-v1/ghost_water_stage1.png'),path.join(here,'samples/wisp.json'),'wisp','물방울 유령']
];
const samples = [];
for (const [image,recipeFile,id,label] of inputs) {
  const bytes = await readFile(image);
  const result = JSON.parse(await readFile(recipeFile,'utf8'));
  if (createHash('sha256').update(bytes).digest('hex') !== result.imageSha256) throw Error('Drawing hash mismatch: '+image);
  validateRecipe(result.recipe);
  const extension = path.extname(image).toLowerCase();
  const mime = {'.png':'image/png','.jpg':'image/jpeg','.jpeg':'image/jpeg','.webp':'image/webp'}[extension];
  if (!mime) throw Error('Expected PNG, JPEG or WebP');
  samples.push({id,label,recipe:result.recipe,image:'data:'+mime+';base64,'+bytes.toString('base64')});
}
const escapeScript = text => text.replace(/<\/script/gi,'<\\/script');
const destination = path.resolve(args[2] ?? path.join(here,'dist','버디 3D 작업실.html'));
await mkdir(path.dirname(destination),{recursive:true});
const threeLicense = await readFile(path.join(here,'node_modules/three/LICENSE'),'utf8');
async function buildPage(entry,templateFile,file) {
  const output=await build({entryPoints:[path.join(here,entry)],bundle:true,minify:true,format:'iife',
    legalComments:'inline',write:false,target:'es2021'});
  const template=await readFile(path.join(here,templateFile),'utf8');
  const html=template.replace('__DRAWINGS__',()=>escapeScript(JSON.stringify(samples)))
    .replace('__BUNDLE__',()=>escapeScript(output.outputFiles[0].text));
  await writeFile(file,html+'\n<!--\n'+threeLicense+'\n-->\n','utf8');
  console.log(file);
}
await buildPage('viewer.mjs','viewer.html',destination);
await buildPage('hideout/game.mjs','hideout/index.html',path.join(path.dirname(destination),
  args.length ? path.parse(destination).name+'-아지트.html' : '책갈피 오두막.html'));
