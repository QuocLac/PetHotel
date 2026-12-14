const abort=new AbortController(),on=(target,name,handler,options={})=>target?.addEventListener(name,handler,{...options,signal:abort.signal});
const body=document.body,gsap=window.gsap,reduced=matchMedia('(prefers-reduced-motion: reduce)'),mobile=matchMedia('(max-width: 1023px)');
const context=gsap?.context(()=>{});const canMove=()=>gsap&&!reduced.matches&&!navigator.connection?.saveData;
const hideMissingThumbnail=image=>{if(image instanceof HTMLImageElement&&image.matches('[data-list-thumbnail]'))image.hidden=true};
on(document,'error',event=>hideMissingThumbnail(event.target),{capture:true});
for(const image of document.querySelectorAll('img[data-list-thumbnail]'))if(image.complete&&image.naturalWidth===0)hideMissingThumbnail(image);
function openBookTool(hash){
 if(!['#book-photo-tools','#book-contact-tools'].includes(hash))return;
 const detail=document.getElementById(hash.slice(1));
 if(detail instanceof HTMLDetailsElement)detail.open=true;
}
on(window,'hashchange',()=>openBookTool(location.hash));
on(document,'click',event=>{
 const link=event.target.closest?.('a[data-open-details]');if(!link)return;
 const destination=new URL(link.href,location.href);
 if(destination.origin===location.origin&&destination.pathname===location.pathname)openBookTool(destination.hash);
});
openBookTool(location.hash);
const disclosures=[...document.querySelectorAll('[data-ws-disclosure]')];
const fineMouse=matchMedia('(hover: hover) and (pointer: fine)');
const secondary=document.querySelector('.ws-section-inner'),morph=document.createElement('div');
morph.className='ws-morph-surface';morph.hidden=true;morph.setAttribute('aria-hidden','true');
if(secondary&&gsap){secondary.append(morph);body.dataset.enhancedNav='true'}
function syncMorph(){
 if(!secondary||!gsap)return;
 const panel=secondary.querySelector('.ws-section-disclosure[open] .ws-section-panel');
 if(!panel){gsap.killTweensOf(morph);if(canMove())context.add(()=>gsap.to(morph,{opacity:0,duration:.12,onComplete:()=>{morph.hidden=true}}));else morph.hidden=true;return}
 const previous=morph.hidden?null:morph.getBoundingClientRect(),bounds=secondary.getBoundingClientRect(),next={left:bounds.left+panel.offsetLeft,top:bounds.top+panel.offsetTop,width:panel.offsetWidth,height:panel.offsetHeight};
 gsap.killTweensOf(morph);morph.hidden=false;morph.style.width=next.width+'px';morph.style.height=next.height+'px';
 const destination={x:next.left-bounds.left,y:next.top-bounds.top,scaleX:1,scaleY:1,opacity:1};
 if(canMove())context.add(()=>gsap.fromTo(morph,{x:previous?previous.left-bounds.left:destination.x,y:previous?previous.top-bounds.top:destination.y-6,scaleX:previous?previous.width/next.width:.98,scaleY:previous?previous.height/next.height:.94,opacity:previous?1:.3},{...destination,duration:.34,ease:'power3.out',overwrite:true}));else gsap.set(morph,destination);
}
function closeDisclosure(details,restore=false){if(!details.open)return;details.open=false;if(restore)details.querySelector('summary')?.focus()}
for(const details of disclosures){
 const summary=details.querySelector('summary'),panel=details.querySelector(':scope > div,:scope > nav');
 const isProfileMenu=details.classList.contains('ws-profile-menu');
 let leave,hoverOpened=false,lastPointerType='';
 summary.setAttribute('aria-expanded',String(details.open));
 on(details,'toggle',()=>{if(!details.open)hoverOpened=false;summary.setAttribute('aria-expanded',String(details.open));document.dispatchEvent(new Event('mypet:overlaychange'));if(details.open){for(const other of disclosures)if(other!==details)closeDisclosure(other);if(panel&&canMove())context.add(()=>gsap.fromTo(panel,{y:-6,opacity:.35},{y:0,opacity:1,duration:.26,ease:'power3.out',clearProps:'transform,opacity',overwrite:true}))}syncMorph()});
 // Only genuine hovering mouse pointers open the profile menu. Touch uses native <details>.
 on(details,'pointerenter',e=>{
  clearTimeout(leave);
  if(isProfileMenu&&e.pointerType==='mouse'&&fineMouse.matches&&!details.open){
   hoverOpened=true;details.open=true;
  }
 });
 on(summary,'pointerdown',e=>{if(isProfileMenu)lastPointerType=e.pointerType});
 on(summary,'click',e=>{
  if(!isProfileMenu)return;
  // First pointer click after auto-hover-open should not close what it just opened.
  // A second click, keyboard activation and touch retain native <summary> toggling.
  if(e.detail>0&&lastPointerType==='mouse'&&hoverOpened&&details.open){
   e.preventDefault();hoverOpened=false;
  }
  lastPointerType='';
 });
 // Touch and click menus close only by explicit toggle, outside pointer or Escape.
 on(details,'pointerleave',e=>{
  if(!isProfileMenu||e.pointerType!=='mouse'||!fineMouse.matches||!hoverOpened)return;
  clearTimeout(leave);
  leave=setTimeout(()=>{
   if(hoverOpened&&!details.matches(':hover')&&!panel?.contains(document.activeElement))closeDisclosure(details);
  },180);
 });
 on(details,'focusout',e=>{
  if(!e.relatedTarget||details.contains(e.relatedTarget))return;
  if(isProfileMenu&&fineMouse.matches&&hoverOpened&&!details.matches(':hover'))closeDisclosure(details);
 });
 on(summary,'keydown',e=>{if(e.key==='ArrowDown'){e.preventDefault();details.open=true;panel?.querySelector('a[href],button')?.focus()}});
}
on(document,'pointerdown',e=>{for(const details of disclosures)if(!details.contains(e.target))closeDisclosure(details)});
on(document,'keydown',e=>{if(e.key==='Escape'){const lastOpen=[...disclosures].reverse().find(details=>details.open);if(lastOpen){e.preventDefault();closeDisclosure(lastOpen,true)}}});
on(window,'resize',syncMorph);
const search=document.querySelector('[data-global-search]'),searchInput=search?.querySelector('input'),suggestions=search?.querySelector('.ws-search-suggestions');
const fold=value=>value.normalize('NFD').replace(/[\u0300-\u036f]/g,'').replace(/đ/g,'d').replace(/Đ/g,'D').toLowerCase().trim();
function setSearchOpen(open){if(!searchInput||!suggestions)return;suggestions.hidden=!open;searchInput.setAttribute('aria-expanded',String(open));document.dispatchEvent(new Event('mypet:overlaychange'))}
if(searchInput&&suggestions){
 let suppressFocus=false;
 const options=[...suggestions.querySelectorAll('.ws-search-option')],note=suggestions.querySelector('p');
 const filter=()=>{const query=fold(searchInput.value);let visible=0;for(const item of options){const matches=fold(item.dataset.searchLabel).includes(query);item.hidden=!matches||visible>=6;if(matches&&visible<6)visible++}note.textContent=visible?'Đi nhanh đến nơi bạn cần':'Chưa có mục phù hợp. Nhấn Enter để tìm thêm.';setSearchOpen(true)};
 searchInput.setAttribute('aria-expanded','false');on(searchInput,'focus',()=>{if(suppressFocus)return;for(const details of disclosures)closeDisclosure(details);filter()});on(searchInput,'input',filter);
 on(search,'keydown',e=>{if(e.key==='Escape'){e.preventDefault();setSearchOpen(false);suppressFocus=true;searchInput.focus();suppressFocus=false}if(e.key==='ArrowDown'&&e.target===searchInput){e.preventDefault();suggestions.querySelector('a:not([hidden])')?.focus()}});
 on(search,'focusout',()=>setTimeout(()=>{if(!search.contains(document.activeElement))setSearchOpen(false)},0));
 on(document,'pointerdown',e=>{if(!search.contains(e.target))setSearchOpen(false)});
 on(document,'keydown',e=>{if((e.ctrlKey||e.metaKey)&&e.key.toLowerCase()==='k'){e.preventDefault();searchInput.focus();searchInput.select()}});
}
const sidebar=document.getElementById('workspace-sidebar'),toggle=document.querySelector('[data-sidebar-toggle]'),scrim=document.querySelector('.ws-sidebar-scrim'),main=document.getElementById('main-content'),footer=document.querySelector('.site-footer,.hotel-footer');
const sectionBar=document.querySelector('.ws-section-bar');let sidebarFrame,sidebarTop;
const background=[main,footer,document.querySelector('.ws-header'),sectionBar].filter(Boolean);
function syncSidebarTop(){sidebarFrame=0;if(!sectionBar||mobile.matches)return;const top=Math.ceil(sectionBar.getBoundingClientRect().bottom+18);if(top!==sidebarTop){body.style.setProperty('--ws-sidebar-top',top+'px');sidebarTop=top}}
function queueSidebarPosition(){if(!sidebarFrame)sidebarFrame=requestAnimationFrame(syncSidebarTop)}
on(window,'scroll',queueSidebarPosition,{passive:true});on(window,'resize',queueSidebarPosition);syncSidebarTop();
let collapsed=false,wasOpen=false,returnFocus;
try{collapsed=localStorage.getItem('mypet.sidebar')==='collapsed'}catch{}
function setSidebar(open,restore=false){
 if(!sidebar)return;
 if(mobile.matches){
  delete body.dataset.sidebar;
  if(open&&!wasOpen){returnFocus=document.activeElement;setSearchOpen(false);for(const details of disclosures)closeDisclosure(details);}
  body.classList.toggle('ws-sidebar-open',open);sidebar.inert=!open;scrim.hidden=!open;
  for(const surface of background)surface.inert=open;sidebar.setAttribute('role',open?'dialog':'complementary');
  if(open){sidebar.setAttribute('aria-modal','true');sidebar.querySelector('[data-sidebar-close]')?.focus()}else{sidebar.removeAttribute('aria-modal');if(restore)returnFocus?.focus()}
 }else{
  body.dataset.sidebar=open?'expanded':'collapsed';sidebar.inert=!open;collapsed=!open;
  body.classList.remove('ws-sidebar-open');scrim.hidden=true;for(const surface of background)surface.inert=false;sidebar.removeAttribute('role');sidebar.removeAttribute('aria-modal');
  try{localStorage.setItem('mypet.sidebar',collapsed?'collapsed':'expanded')}catch{}
 }
 toggle?.setAttribute('aria-expanded',String(open));wasOpen=open;
 document.dispatchEvent(new Event('mypet:overlaychange'));
}
if(sidebar&&toggle){
 toggle.hidden=false;for(const b of sidebar.querySelectorAll('[data-sidebar-close]'))b.hidden=false;
 setSidebar(!mobile.matches&&!collapsed);
 on(toggle,'click',()=>setSidebar(!wasOpen));document.querySelectorAll('[data-sidebar-close]').forEach(b=>on(b,'click',()=>setSidebar(false,true)));
 on(mobile,'change',()=>setSidebar(!mobile.matches&&!collapsed));
 on(document,'keydown',e=>{if(!mobile.matches||!wasOpen)return;if(e.key==='Escape'){e.preventDefault();setSidebar(false,true)}if(e.key==='Tab'){const items=[...sidebar.querySelectorAll('a[href],button:not([hidden]),summary')].filter(item=>item.getClientRects().length>0&&getComputedStyle(item).visibility!=='hidden');const at=items.indexOf(document.activeElement);if(e.shiftKey&&at<=0){e.preventDefault();items.at(-1)?.focus()}else if(!e.shiftKey&&at===items.length-1){e.preventDefault();items[0]?.focus()}}});
}
const pauseAmbient=()=>body.classList.toggle('ws-ambient-paused',document.hidden||!!document.activeElement?.closest('input,textarea,select')||body.classList.contains('ws-sidebar-open')||!!document.querySelector('.ws-disclosure[open],.ws-search-suggestions:not([hidden])'));
on(document,'focusin',pauseAmbient);on(document,'focusout',()=>queueMicrotask(pauseAmbient));on(document,'visibilitychange',pauseAmbient);on(document,'mypet:overlaychange',pauseAmbient);pauseAmbient();
const chartLines=[...document.querySelectorAll('[data-chart-line]')];
const reveals=[...document.querySelectorAll('[data-hospitality-reveal],.ws-welcome-heading,.ws-metrics,.ws-analytics-layout,.ws-customer-layout,.ws-assigned-section')];
if(canMove()&&reveals.length)context.add(()=>{const intro=gsap.timeline({defaults:{ease:'power3.out'}});intro.fromTo(reveals,{y:16,opacity:.65},{y:0,opacity:1,duration:.48,stagger:.055,clearProps:'transform,opacity'})});
const photoStage=document.querySelector('[data-hospitality-parallax]');
let depthMedia;
if(photoStage&&gsap){
 const tiltAllowed=matchMedia('(hover:hover) and (pointer:fine) and (min-width:1024px)');let tiltX,tiltY;
 context.add(()=>{gsap.set(photoStage,{transformPerspective:1200,transformStyle:'preserve-3d'});tiltX=gsap.quickTo(photoStage,'rotationX',{duration:.75,ease:'power3.out'});tiltY=gsap.quickTo(photoStage,'rotationY',{duration:.75,ease:'power3.out'})});
 const resetTilt=()=>{if(!canMove()||!tiltAllowed.matches){gsap.killTweensOf(photoStage,'rotationX,rotationY');gsap.set(photoStage,{rotationX:0,rotationY:0});return}tiltX(0);tiltY(0)};
 on(photoStage,'pointermove',e=>{if(!canMove()||!tiltAllowed.matches||document.activeElement?.closest('input,textarea,select'))return;const r=photoStage.getBoundingClientRect();tiltY((e.clientX-r.left-r.width/2)/r.width*3);tiltX(-(e.clientY-r.top-r.height/2)/r.height*2)},{passive:true});on(photoStage,'pointerleave',resetTilt);on(tiltAllowed,'change',resetTilt);
 if(window.ScrollTrigger&&!navigator.connection?.saveData){gsap.registerPlugin(window.ScrollTrigger);depthMedia=gsap.matchMedia();depthMedia.add('(prefers-reduced-motion: no-preference)',()=>{const layers=photoStage.querySelectorAll('.hospitality-photo-plane');if(!layers.length)return;gsap.to(layers,{y:i=>i===0?38:18,ease:'none',scrollTrigger:{trigger:photoStage,start:'top top',end:'bottom top',scrub:1}})})}
}
if(canMove()&&chartLines.length)context.add(()=>{for(const line of chartLines){const length=line.getTotalLength();gsap.fromTo(line,{strokeDasharray:length,strokeDashoffset:length},{strokeDashoffset:0,duration:.65,ease:'power2.out',clearProps:'strokeDasharray,strokeDashoffset',overwrite:true})}});
on(reduced,'change',()=>{if(reduced.matches){context?.revert();for(const line of chartLines){line.style.removeProperty('stroke-dasharray');line.style.removeProperty('stroke-dashoffset')}}syncMorph()});
on(window,'pagehide',e=>{context?.revert();depthMedia?.revert();cancelAnimationFrame(sidebarFrame);for(const details of disclosures)closeDisclosure(details);if(!e.persisted)abort.abort()});
on(window,'pageshow',()=>{for(const surface of background)surface.removeAttribute('inert')});
