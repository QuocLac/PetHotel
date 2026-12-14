'use strict';
// Explicit, read-only browser verification after APPLY. Uses an existing Playwright installation;
// never installs packages, creates identities, forges sessions or imports the dataset.
const fs=require('node:fs/promises'),path=require('node:path');
const ROOT='D:/PetHotel/Dev/G01-UX-DATA-R2-20261109/';
const GO='GO-G01-DATA-01-R2';
function inside(value){const p=path.resolve(value).replaceAll('\\','/');if(!p.toLowerCase().startsWith(ROOT.toLowerCase()))throw Error('Task-owned local evidence path required');return p;}
function safeName(value){if(!/^[a-z0-9-]{1,70}$/.test(value))throw Error('Invalid evidence name');return value;}

async function main(){
 const sessionFile=inside(process.argv[2]??'');if(!sessionFile.includes('/private/'))throw Error('Use a private session file; never pass credentials on the command line');
 const session=JSON.parse(await fs.readFile(sessionFile,'utf8'));if(session.Go!==GO)throw Error('Recorded revision-2 GO required');
 const origin=new URL(session.Endpoint??session.endpoint);if(!['http:','https:'].includes(origin.protocol)||!['localhost','127.0.0.1','[::1]'].includes(origin.hostname)||origin.username||origin.password)throw Error('Only the authorized local Development host is allowed');
 const output=inside(process.argv[3]??path.join(path.dirname(sessionFile),'..','browser-readonly'));await fs.mkdir(path.join(output,'private'),{recursive:true});
 let playwright;try{playwright=require(process.env.PLAYWRIGHT_MODULE_PATH??'playwright');}catch{throw Error('Point PLAYWRIGHT_MODULE_PATH to the existing Playwright installation; this tool does not install libraries');}
 const browser=await playwright.chromium.launch({headless:true,channel:process.env.PLAYWRIGHT_CHROMIUM_CHANNEL??'chrome'});const checks=[];
 const record=(id,status,evidence)=>checks.push({id,status,pass:status==='PASS',evidence});
 const check=(id,pass,evidence)=>record(id,pass?'PASS':'FAIL',evidence);
 const href=route=>new URL(route,origin).href;
 const credentials=role=>{const email=session.Emails?.[role]??session.emails?.[role];const password=session.Passwords?.[role]??session.Password??session.password;return email&&password?{email,password}:null;};
 async function login(page,role){const c=credentials(role);if(!c)return false;try{await page.goto(href('/Account/Login'));await page.locator('[name=Email]').fill(c.email);await page.locator('[name=Password]').fill(c.password);await page.getByRole('button',{name:'Đăng nhập',exact:true}).click();return !new URL(page.url()).pathname.startsWith('/Account/Login');}catch{record('LOGIN_'+role,'FAIL','Real login did not complete; no reset/bypass attempted');return false;}}
 async function shot(page,name){await page.screenshot({path:path.join(output,'private',safeName(name)+'.png'),fullPage:true});}
 async function renderedImages(page,id){
  const images=page.locator('main img[src]');const info=[];
  for(let i=0;i<await images.count();i++){
   const image=images.nth(i);const url=await image.getAttribute('src');const visible=await image.isVisible();
   if(visible){await image.scrollIntoViewIfNeeded();await image.evaluate(e=>new Promise(resolve=>{if(e.complete&&e.naturalWidth>0)return resolve();const timer=setTimeout(resolve,5000);e.addEventListener('load',()=>{clearTimeout(timer);resolve();},{once:true});}));}
   const decoded=await image.evaluate(e=>e.complete&&e.naturalWidth>0);
   // Hidden Storybook pages legitimately defer native lazy loading. Check their real
   // authorized image response separately, without changing product lazy-load behavior.
   const response=decoded?null:await page.context().request.get(new URL(url,page.url()).href);
   info.push({url,visible,loaded:decoded||!visible&&response?.status()===200&&(response.headers()['content-type']??'').startsWith('image/')});
  }
  check(id,info.length>0&&info.every(x=>x.loaded),{images:info.length,renderedVisible:info.filter(x=>x.visible).length,hiddenCheckedWithAuthorizedHttp:true});
  check(id+'_NO_STORAGE_KEYS',info.every(x=>!/(App_Data|storageobjectkey|LOCAL_PRIVATE_PET|\\)/i.test(x.url??'')),{imageRoutesOnly:true});
 }
 async function thumbnail(page,selector,id){
  const image=page.locator(selector).first();const count=await page.locator(selector).count();
  if(!count){check(id,false,{reason:'No actual image-bearing item found'});return;}
  await image.scrollIntoViewIfNeeded();const bounds=await image.boundingBox();await image.hover();await page.waitForTimeout(220);
  const hovered=await image.evaluate(e=>({scale:new DOMMatrixReadOnly(getComputedStyle(e.querySelector('img')??e).transform).a}));
  const after=await image.boundingBox();check(id,hovered.scale>1&&hovered.scale<=1.2&&Math.abs(bounds.width-after.width)<.5&&Math.abs(bounds.height-after.height)<.5,{items:count,scale:hovered.scale,frameStable:true});
 }
 try{
  const publicContext=await browser.newContext({viewport:{width:1440,height:900}});const publicPage=await publicContext.newPage();
  for(const species of ['DOG','CAT']){const response=await publicPage.goto(href('/Rooms?species='+species));check('PUBLIC_CATALOG_'+species,response.status()===200,{http:response.status()});await renderedImages(publicPage,'PUBLIC_IMAGES_'+species);}
  if(session.Slug){await publicPage.goto(href('/Rooms/'+encodeURIComponent(session.Slug)));const text=await publicPage.locator('main').innerText();check('PUBLIC_PRICE_IS_REFERENCE',text.includes('tham khảo')&&text.includes('chưa phải xác nhận'),{honestPriceCopy:true});await renderedImages(publicPage,'PUBLIC_DETAIL_IMAGES');await shot(publicPage,'public-detail-1440');}
  else record('PUBLIC_DEMO_DETAIL','NOT_RUN','Session must identify an actual published demo Slug');
  await publicContext.close();
  for(const role of ['ADMIN','STAFF','CUSTOMER']){
   if(!credentials(role)){record('LOGIN_'+role,'NOT_RUN','Existing authorized credentials/session are unavailable; no account reset or synthetic privilege escalation');continue;}
   const context=await browser.newContext({viewport:{width:1440,height:900}});const page=await context.newPage();
   try{
    if(!await login(page,role)){record('REAL_LOGIN_'+role,'FAIL','Authentication was not completed');continue;}check('REAL_LOGIN_'+role,true,{productionIdentity:true});
    if(role==='ADMIN'){
     const response=await page.goto(href('/Admin/Inventory'));const links=await page.locator('main a').allTextContents();check('ADMIN_FOUR_TASK_ENTRIES',response.status()===200&&['Tổng quan phòng','Loại phòng','Phòng & bảo trì','Giá & phụ thu'].every(t=>links.some(x=>x.trim()===t)),{fourBusinessDestinations:true});
     for(const [tag,route]of [['types','/Admin/Inventory/Types?q=DEMO-H01'],['rooms','/Admin/Inventory/Rooms?q=DEMO-H01'],['maintenance','/Admin/Inventory/Maintenance'],['pricing','/Admin/Pricing'+(session.TypeId?'?typeId='+session.TypeId:'')]]){const r=await page.goto(href(route));check('ADMIN_'+tag.toUpperCase(),r.status()===200,{http:r.status()});await shot(page,'admin-'+tag+'-1440');}
     await page.goto(href('/Admin/Inventory/Types?q=DEMO-H01'));check('ADMIN_COPY_REFRESH',! /minh họa/i.test(await page.locator('body').innerText()),{currentDisplayCopy:true});
     await thumbnail(page,'.inv-type-row .mp-list-thumbnail','ADMIN_TYPE_THUMBNAIL_HOVER');await shot(page,'admin-thumbnail-hover');
     await page.keyboard.press('Tab');const thumb=page.locator('.inv-type-row .mp-list-thumbnail').first();await thumb.focus();await page.waitForTimeout(220);
     check('ADMIN_THUMBNAIL_KEYBOARD',await thumb.evaluate(e=>e.matches(':focus-visible')&&new DOMMatrixReadOnly(getComputedStyle(e.querySelector('img')).transform).a>1),{samePreviewWithVisibleFocus:true});
     const noJs=await browser.newContext({javaScriptEnabled:false,viewport:{width:320,height:800},reducedMotion:'reduce'});try{const p=await noJs.newPage();if(await login(p,'ADMIN')){await p.goto(href('/Admin/Inventory/Types?q=DEMO-H01'));const size=await p.evaluate(()=>({width:innerWidth,scroll:document.documentElement.scrollWidth}));check('ADMIN_NO_JS_320_REFLOW',size.scroll<=size.width,size);await p.getByRole('link',{name:'Phòng & bảo trì',exact:true}).last().click();check('ADMIN_NO_JS_TASK_LINK',await p.locator('h1').innerText()==='Phòng & bảo trì',{nativeHtmlNavigation:true});await shot(p,'admin-nojs-320');}else record('ADMIN_NO_JS','FAIL','Real no-JS login failed');}finally{await noJs.close();}
    }else{
     const denied=await context.request.get(href('/Admin/Inventory/Rooms'));check(role+'_ADMIN_FORBIDDEN',denied.status()===403,{http:denied.status()});
     if(role==='STAFF'){const r=await page.goto(href('/Staff/Rooms'));check('STAFF_ROOM_OPERATIONS',r.status()===200&&await page.locator('a[href*="/Admin/Inventory"]').count()===0,{readOnlyOperations:true});await shot(page,'staff-rooms-1440');}
     else{
      const pet=session.CustomerPetId??session.petId;if(!pet){record('CUSTOMER_OWN_PET','NOT_RUN','Provide the same Customer own demo PetId; no ownership assumption');continue;}
      await page.goto(href('/Customer/Pets'));await thumbnail(page,'.pet-card-open:has(img)','CUSTOMER_PET_THUMBNAIL_HOVER');
      const r=await page.goto(href('/Customer/Pets/'+pet));check('CUSTOMER_OWN_PET',r.status()===200,{http:r.status()});await renderedImages(page,'PRIVATE_PET_IMAGES');await shot(page,'customer-pet-1440');
      if(session.ForeignPetId){const foreign=await context.request.get(href('/Customer/Pets/'+session.ForeignPetId));check('CUSTOMER_FOREIGN_PET',foreign.status()===404,{http:foreign.status()});}else record('CUSTOMER_FOREIGN_PET','NOT_RUN','No explicit foreign synthetic PetId supplied');
     }
    }
   }catch(e){record('FLOW_'+role,'FAIL',String(e.message).replace(/password[^\n]*/gi,'credential operation').slice(0,180));}finally{await context.close();}
  }
  const small=await browser.newContext({javaScriptEnabled:false,viewport:{width:320,height:800},reducedMotion:'reduce'});try{const p=await small.newPage();await p.goto(href('/Rooms'));const layout=await p.evaluate(()=>({width:innerWidth,scroll:document.documentElement.scrollWidth,reduce:matchMedia('(prefers-reduced-motion:reduce)').matches,running:document.querySelector('main').getAnimations({subtree:true}).filter(a=>a.playState==='running').length}));check('PUBLIC_NOJS_320_REDUCED_MOTION',layout.scroll<=layout.width&&layout.reduce&&layout.running===0,layout);await shot(p,'public-nojs-320');}finally{await small.close();}
 }finally{await browser.close();}
 const verdict=checks.some(x=>x.status==='FAIL')?'FAIL':checks.some(x=>x.status==='NOT_RUN')?'INCOMPLETE':'PASS';
 const report={verdict,Go:GO,checks,scope:'Read-only browser evidence; SQL APPLY, licensed-source review and Human acceptance are separate gates. Screenshots remain private.'};
 await fs.writeFile(path.join(output,'browser-result.json'),JSON.stringify(report,null,2));
 if(session.EmitCompletionMarker===true)await fs.writeFile(path.join(output,'browser-complete.txt'),verdict==='PASS'?'PASS':'FAIL');
 console.log(JSON.stringify({verdict,pass:checks.filter(x=>x.status==='PASS').length,fail:checks.filter(x=>x.status==='FAIL').length,notRun:checks.filter(x=>x.status==='NOT_RUN').length}));if(verdict!=='PASS')process.exitCode=1;
}
main().catch(e=>{console.error(String(e.message).replace(/password[^\n]*/gi,'credential operation').slice(0,180));process.exitCode=1;});
