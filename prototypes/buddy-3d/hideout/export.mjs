import fs from 'node:fs/promises';
import path from 'node:path';
import {fileURLToPath,pathToFileURL} from 'node:url';
import {build} from 'esbuild';
import {chromium} from 'playwright-core';
import validator from 'gltf-validator';

const here=path.dirname(fileURLToPath(import.meta.url)),out=path.resolve(here,'../dist');
const reference=await fs.readFile(path.resolve(here,'../../../anna/store/demo/reference.png'));
const {outputFiles}=await build({stdin:{resolveDir:here,contents:`
  import {Group} from 'three';
  import {GLTFExporter} from 'three/addons/exporters/GLTFExporter.js';
  import {mergeVertices} from 'three/addons/utils/BufferGeometryUtils.js';
  import {garden} from './garden.mjs';
  import {room} from './room.mjs';
  window.saveScene=async function(id){
    const root=new Group();root.name=id;
    if(id==='garden')garden(root);else await room(root).setPortrait('data:image/png;base64,${reference.toString('base64')}');
    root.traverse(obj=>{if(obj.isMesh&&!obj.geometry.index){obj.geometry=mergeVertices(obj.geometry,0.00001);}});
    const bytes=await new GLTFExporter().parseAsync(root,{binary:true});
    const link=document.createElement('a');link.href=URL.createObjectURL(new Blob([bytes]));link.download=id+'.glb';link.click();
    setTimeout(()=>URL.revokeObjectURL(link.href),5000);
  };`},bundle:true,write:false,format:'iife',minify:true});
await fs.mkdir(out,{recursive:true});
const scratch=await fs.mkdtemp(path.join(out,'scene-export-')),pagefile=path.join(scratch,'export.html');
await fs.writeFile(pagefile,'<meta charset="utf-8"><script>'+outputFiles[0].text.replace(/<\/script/gi,'<\\/script')+'</script>');
const browser=await chromium.launch({channel:process.env.BUDDY_BROWSER_CHANNEL || (process.platform==='win32'?'msedge':'chromium')});
try{
  for(const id of ['garden','room']){
    const page=await browser.newPage({offline:true,acceptDownloads:true});
    await page.goto(pathToFileURL(pagefile).href);
    const pending=page.waitForEvent('download',{timeout:120000});
    await page.evaluate(id=>window.saveScene(id),id);
    const file=path.join(out,'hideout-'+id+'.glb');await (await pending).saveAs(file);
    const bytes=await fs.readFile(file);
    const result=await validator.validateBytes(new Uint8Array(bytes),{uri:id+'.glb',maxIssues:16});
    if(result.issues.numErrors)throw Error(JSON.stringify(result.issues));
    console.log(id,bytes.length+' bytes, errors '+result.issues.numErrors+', warnings '+result.issues.numWarnings);
    await page.close();
  }
}finally{await browser.close();await fs.unlink(pagefile);await fs.rmdir(scratch);}
