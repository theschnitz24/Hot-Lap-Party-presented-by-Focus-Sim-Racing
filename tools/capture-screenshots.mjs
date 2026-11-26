// Render the real application HTML with deterministic, synthetic API responses.
import { chromium } from 'playwright';
import QRCode from 'qrcode';
import { readFile, mkdir } from 'node:fs/promises';

const html = await readFile('src/HotLapParty/Ui.html', 'utf8');
const output = 'docs/screenshots';
await mkdir(output, { recursive: true });
const drivers = ['Alex Morgan','Jamie Lee','Chris Taylor','Sam Rivera','Jordan Kim'].map((name,i)=>({id:String(i),name}));
const track='Laguna Seca', car='GT3';
const laps=drivers.flatMap((d,i)=>[0,1].map((n)=>({
  id:d.id+'-'+n,driverId:d.id,track,car,milliseconds:88462+[0,643,3300,3646,6159][i]+n*850,at:'2026-01-01T12:00:00Z'
})));
const party={name:'Saturday Night Racing',game:'Assetto Corsa',ended:false,key:'SCREENSHOT_ONLY',drivers,laps,active:'1',pending:null,connected:true,status:'Connected — results unverified',track,car};
const qr=await QRCode.toBuffer('https://example.invalid/hot-lap-party-preview',{width:320,margin:4});
const browser=await chromium.launch({headless:true});
async function capture(file,{width,height,host=false,setup=false,board=false,spectator=false}){
  const page=await browser.newPage({viewport:{width,height},deviceScaleFactor:1,isMobile:width<500,hasTouch:width<500});
  const errors=[];
  page.on('pageerror',e=>errors.push(e.message));
  await page.route('http://hotlap.test/**',async route=>{
    const path=new URL(route.request().url()).pathname;
    if(path==='/'||path==='/tv')return route.fulfill({contentType:'text/html; charset=utf-8',body:html});
    if(path==='/api/state'||path==='/api/tv/state')return route.fulfill({json:{host:!spectator&&host,party:setup?null:{...party,key:host?party.key:null,tvRevision:'preview'}}});
    if(path==='/api/networks')return route.fulfill({json:['192.0.2.10']});
    if(path==='/api/qr'||path==='/api/tv/qr')return route.fulfill({contentType:'image/png',body:qr});
    return route.fulfill({status:404,body:'Not found'});
  });
  await page.goto(spectator?'http://hotlap.test/tv':'http://hotlap.test/?'+(host?'host':'key')+'=SCREENSHOT_ONLY');
  if(setup){
    await page.locator('#setup').waitFor({state:'visible'});
    await page.locator('#partyname').fill('Saturday Night Racing');
  }else{
    await page.locator('#partyTitle').waitFor({state:'visible'});
    if(board&&!spectator)await page.locator('#boardTab').click();
    if(board||spectator)await page.locator('#rank tr').first().waitFor({state:'visible'});
    if(spectator)await page.waitForFunction(()=>document.getElementById('tvQr').naturalWidth>0);
    if(host&&!board&&!spectator){
      await page.waitForFunction(()=>document.getElementById('qr').naturalWidth>0);
    }
  }
  await page.locator('header').waitFor({state:'visible'});
  if(errors.length)throw Error(errors.join('\n'));
  await page.screenshot({path:output+'/'+file,fullPage:true,animations:'disabled'});
  await page.close();
}
try{
 await capture('desktop-setup.png',{width:1200,height:850,host:true,setup:true});
 await capture('desktop-sign-in.png',{width:1200,height:850,host:true});
 await capture('desktop-leaderboard.png',{width:1200,height:850,host:true,board:true});
 await capture('mobile-sign-in.png',{width:390,height:844});
 await capture('mobile-leaderboard.png',{width:390,height:844,board:true});
 await capture('spectator-display.png',{width:1440,height:900,spectator:true});
}finally{await browser.close();}
