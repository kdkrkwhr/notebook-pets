import assert from 'node:assert/strict';
import fs from 'node:fs/promises';
import path from 'node:path';
import {fileURLToPath,pathToFileURL} from 'node:url';
import {chromium} from 'playwright-core';
import {route,walkable,locationData} from './paths.mjs';

for(const [place,start,end] of [
  ['yard',[-.88,2.46],[-2.53,1.06]],['yard',[-1.1,3.3],[6.2,2.6]],['yard',[6.2,-.3],[-6,2]],
  ['room',[-.25,2.12],[1.26,-1.40]],['room',[1.26,-1.40],[-.25,2.81]],
  ['room',[-3.4,2.4],[2.1,-.57]]]){
  const points=route(place,start,end);assert.deepEqual(points.at(-1),end);
  let a=start;
  for(const b of points){for(let i=0;i<=100;i++)assert(walkable(place,a[0]+(b[0]-a[0])*i/100,a[1]+(b[1]-a[1])*i/100));
    a=b;}
}
assert.deepEqual(route('yard',locationData.yard.spawn,[-2,-2]),[]);
assert.deepEqual(route('room',locationData.room.spawn,[-2.8,-1.3]),[]);
const here=path.dirname(fileURLToPath(import.meta.url)),out=path.join(here,'captures');
await fs.mkdir(out,{recursive:true});
const browser=await chromium.launch({channel:process.env.BUDDY_BROWSER_CHANNEL || (process.platform==='win32'?'msedge':'chromium'),args:['--enable-unsafe-swiftshader']});
try{
  const ctx=await browser.newContext({offline:true,viewport:{width:1440,height:900}});
  const page=await ctx.newPage(),errors=[],remote=[];
  page.on('pageerror',e=>{errors.push(e.message);console.error(e.message);});
  page.on('console',m=>{if(m.type()==='error')console.error(m.text());});
  page.on('request',r=>{if(/^https?:/.test(r.url()))remote.push(r.url());});
  page.setDefaultTimeout(60000);
  await page.goto(pathToFileURL(path.join(here,'../dist/책갈피 오두막.html')).href);
  await page.waitForFunction(()=>window.hideoutStudy?.().photoReady && window.hideoutStudy().draws>0);
  const shot=name=>page.screenshot({path:path.join(out,name+'.png')});
  const clickAt=async (x,y,z)=>{const pos=await page.evaluate(([x,y,z])=>window.hideoutStudy().project(x,y,z),[x,y,z]);
    await page.mouse.click(...pos);};
  await shot('garden');console.log('Yard captured');
  await clickAt(.45,0,2.91);
  await page.waitForFunction(()=>!window.hideoutStudy().walking && window.hideoutStudy().position[0]>.18);
  await clickAt(-2.53,1.12,.63);
  await page.waitForFunction(()=>window.hideoutStudy().place==='room');
  await shot('room');console.log('Entered through the 3D door');
  await page.selectOption('#buddy','cub');
  await page.waitForFunction(()=>window.hideoutStudy().photoReady && window.hideoutStudy().pet==='cub');
  await page.locator('#art').click();
  await page.locator('dialog[open]').waitFor();
  assert.equal(await page.locator('#original').evaluate(o=>o.src===document.querySelector('#thumb').src),true);
  await page.locator('dialog button').click();
  await page.mouse.move(700,400);await page.mouse.wheel(0,-225);
  await shot('desk');console.log('Personal picture reached and opened');
  await page.locator('#homeview').click();await page.locator('#door').click();
  await page.waitForFunction(()=>window.hideoutStudy().place==='yard');
  await page.selectOption('#buddy','wisp');await page.waitForFunction(()=>window.hideoutStudy().photoReady && window.hideoutStudy().pet==='wisp');
  await page.setViewportSize({width:390,height:750});
  await shot('mobile');
  assert(await page.locator('#door').isVisible());
  assert.equal(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth),true);
  assert.deepEqual(errors,[]);assert.deepEqual(remote,[]);
  console.log('Walk, door return, three buddies, portrait, 390px, offline and collision checks passed.');
}finally {await browser.close();}
