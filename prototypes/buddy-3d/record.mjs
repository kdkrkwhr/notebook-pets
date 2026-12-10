import path from 'node:path';
import fs from 'node:fs/promises';
import {fileURLToPath,pathToFileURL} from 'node:url';
import {chromium} from 'playwright-core';
import {execFileSync} from 'node:child_process';

const dir=path.join(path.dirname(fileURLToPath(import.meta.url)),'dist');
const browser=await chromium.launch({channel:process.env.BUDDY_BROWSER_CHANNEL || (process.platform==='win32'?'msedge':'chromium'),
  args:['--enable-unsafe-swiftshader']});
try {
  const ctx=await browser.newContext({viewport:{width:1120,height:740},offline:true});
  const page=await ctx.newPage();
  await page.goto(pathToFileURL(path.join(dir,'버디 3D 작업실.html')).href);
  await page.waitForFunction(()=>window.buddyStudy?.().draws>0);
  // Start after the first painted frame, using Chromium's screen capture of the running game.
  const session=await ctx.newCDPSession(page);
  const frames=await fs.mkdtemp(path.join(dir,'frames-'));
  let count=0;
  const writes=[];
  const times=[];
  session.on('Page.screencastFrame',event=>{
    const number=String(++count).padStart(5,'0');
    times.push(event.metadata.timestamp);
    writes.push(fs.writeFile(path.join(frames,number+'.jpg'),Buffer.from(event.data,'base64')));
    void session.send('Page.screencastFrameAck',{sessionId:event.sessionId}).catch(()=>{});
  });
  await session.send('Page.startScreencast',{format:'jpeg',quality:83,maxWidth:1120,maxHeight:740,everyNthFrame:1});
  const canvas=page.locator('canvas'),b=await canvas.boundingBox();
  for(const id of ['sprout','cub','wisp']){
    await page.selectOption('#buddy',id);
    await page.locator('#center').click();
    await page.waitForFunction(()=>window.buddyStudy().phase>0.35);
    await canvas.click({position:{x:b.width*.70,y:b.height*.76}});
    await page.waitForFunction(()=>window.buddyStudy().walking);
    await page.waitForFunction(()=>!window.buddyStudy().walking);
    await canvas.click({position:{x:b.width*.41,y:b.height*.78}});
    await page.waitForFunction(()=>window.buddyStudy().walking);
    await page.waitForFunction(()=>!window.buddyStudy().walking);
  }
  await session.send('Page.stopScreencast');
  await Promise.all(writes);
  const segments=times.map((t,i)=>{
    const name=String(i+1).padStart(5,'0')+'.jpg';
    return 'file '+name+'\nduration '+Math.max(0.016,(times[i+1] ?? t+0.12)-t);
  });
  await fs.writeFile(path.join(frames,'frames.txt'),segments.join('\n'));
  execFileSync('ffmpeg',['-hide_banner','-loglevel','error','-y','-f','concat','-i','frames.txt',
    '-vf','fps=24','-pix_fmt','yuv420p','-c:v','libx264','-crf','22','-movflags','+faststart',
    path.join(dir,'버디 이동.mp4')],{cwd:frames});
  for (let n=1;n<=count;n++) await fs.unlink(path.join(frames,String(n).padStart(5,'0')+'.jpg'));
  await fs.unlink(path.join(frames,'frames.txt'));
  await fs.rmdir(frames);
  console.log(count+' captured frames');
} finally {await browser.close();}
