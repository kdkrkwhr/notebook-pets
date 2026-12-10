import assert from 'node:assert/strict';
import fs from 'node:fs/promises';
import path from 'node:path';
import {fileURLToPath,pathToFileURL} from 'node:url';
import {chromium} from 'playwright-core';
import validator from 'gltf-validator';
import {checkContact} from './contact.mjs';

const here=path.dirname(fileURLToPath(import.meta.url));
const out=path.join(here,'dist');
const browser=await chromium.launch({channel:process.env.BUDDY_BROWSER_CHANNEL || (process.platform==='win32'?'msedge':'chromium'),
  args:['--enable-unsafe-swiftshader'],headless:true});
const evidence=[];
try {
  const ctx=await browser.newContext({viewport:{width:1120,height:740},acceptDownloads:true,offline:true});
  const page=await ctx.newPage();
  const errors=[], requests=[];
  page.on('pageerror',err=>errors.push(err.message));
  page.on('request',req=>{if(/^https?:/.test(req.url()))requests.push(req.url());});
  await page.goto(pathToFileURL(path.join(out,'버디 3D 작업실.html')).href);
  await page.waitForFunction(()=>window.buddyStudy?.().draws>0);
  const canvas=page.locator('canvas'), bounds=await canvas.boundingBox();
  for(const [id,gait,legs] of [['sprout','biped',2],['cub','quadruped',4],['wisp','hover',0]]){
    await page.selectOption('#buddy',id);
    await page.waitForFunction(id=>window.buddyStudy().id===id,id);
    await page.locator('#center').click();
    const reference=page.locator('#reference');
    await reference.evaluate(el=>el.decode());
    await page.screenshot({path:path.join(out,id+'-front.png')});
    const before=await page.evaluate(()=>window.buddyStudy());
    assert.equal(before.webgl,true);
    assert.equal(before.gait,gait);
    assert.equal(Object.keys(before.joints).filter(k=>k.startsWith('leg')).length,legs);
    // Orbit via real pointer events and inspect the back. Dragging must not move the pet.
    const cx=bounds.x+bounds.width*0.56, cy=bounds.y+bounds.height*0.48;
    await page.mouse.move(cx,cy);await page.mouse.down();
    await page.mouse.move(cx-319,cy,{steps:12});await page.mouse.up();
    const back=await page.evaluate(()=>window.buddyStudy());
    assert(Math.abs(back.yaw-before.yaw)>2.8);assert.deepEqual(back.position,before.position);
    await page.screenshot({path:path.join(out,id+'-back.png')});
    await page.locator('#center').click();
    await canvas.click({position:{x:bounds.width*0.78,y:bounds.height*0.79}});
    await page.waitForFunction(()=>window.buddyStudy().walking && window.buddyStudy().position[0]>0.10);
    const start=await page.evaluate(()=>window.buddyStudy());
    await page.waitForFunction(start=>{
      const s=window.buddyStudy();
      return s.walking && s.phase-start.phase>0.14 &&
        (start.gait==='hover' ? s.joints.body.some((v,i)=>Math.abs(v-start.joints.body[i])>0.001) :
        s.joints.legFL.some((v,i)=>Math.abs(v-start.joints.legFL[i])>0.02));
    },start);
    await page.screenshot({path:path.join(out,id+'-moving.png')});
    // Redirect during the same trip, to the other half of the lawn.
    await canvas.click({position:{x:bounds.width*0.25,y:bounds.height*0.78}});
    await page.waitForFunction(()=>{const s=window.buddyStudy();return !s.walking && s.position[0]<-0.2;},null,{timeout:25000});
    const end=await page.evaluate(()=>window.buddyStudy());
    const download=page.waitForEvent('download');
    await page.locator('#export').click();
    const downloaded=await download;
    assert.equal(downloaded.suggestedFilename(),id+'.glb');
    const file=path.join(out,id+'.glb');
    await downloaded.saveAs(file);
    const bytes=await fs.readFile(file);
    const check=await validator.validateBytes(new Uint8Array(bytes),{uri:id+'.glb'});
    assert.equal(check.issues.numErrors,0,JSON.stringify(check.issues.messages));
    assert.equal(bytes.readUInt32LE(0),0x46546c67);
    const gltf=JSON.parse(bytes.subarray(20,20+bytes.readUInt32LE(12)).toString('utf8'));
    assert.deepEqual(gltf.animations.map(a=>a.name),['Idle','Move']);
    assert(gltf.meshes.length>10 && gltf.animations.every(a=>a.channels.length>=2));
    assert(!gltf.buffers.some(b=>b.uri));
    const feet=await checkContact(bytes,gait,start.speed);
    evidence.push({id,gait,legs,feet,meshes:gltf.meshes.length,clips:gltf.animations.map(a=>a.name),
      glbBytes:bytes.length,glbErrors:check.issues.numErrors,glbWarnings:check.issues.numWarnings,
      destination:end.position.map(n=>+n.toFixed(3))});
    console.log(id,JSON.stringify(evidence.at(-1)));
  }
  await page.reload();await page.waitForFunction(()=>window.buddyStudy?.().draws>0);
  assert.deepEqual(errors,[]);assert.deepEqual(requests,[]);
  await fs.writeFile(path.join(out,'verification.json'),JSON.stringify({samples:evidence,offline:true,httpRequests:requests,pageErrors:errors},null,2));
} finally {await browser.close();}
