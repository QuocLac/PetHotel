// One decorative renderer. Pet care controls remain ordinary, usable HTML.
const canvas=document.getElementById('mp-spatial-canvas'),body=document.body;
const abort=new AbortController(),on=(target,name,fn,options={})=>target?.addEventListener(name,fn,{...options,signal:abort.signal});
const reduced=matchMedia('(prefers-reduced-motion: reduce)'),small=matchMedia('(max-width: 760px)');
let disposed=false,raf=0,renderer,scene,camera,previous=0,px=0,py=0;
const geometries=new Set(),materials=new Set(),paws=[];
const engaged=()=>!!document.activeElement?.closest('input,textarea,select,dialog[open]')||body.classList.contains('ws-sidebar-open')||!!document.querySelector('.ws-disclosure[open],.ws-search-suggestions:not([hidden])');
const moving=()=>!disposed&&!reduced.matches&&!document.hidden&&!engaged()&&!navigator.connection?.saveData;
function dispose(){if(disposed)return;disposed=true;cancelAnimationFrame(raf);abort.abort();geometries.forEach(g=>g.dispose());materials.forEach(m=>m.dispose());renderer?.dispose();body.classList.remove('webgl-ready');body.dataset.renderer='css'}
function render(now){
 raf=0;if(disposed||!renderer)return;
 if(now-previous>=(small.matches?50:33)){
  previous=now;
  if(moving()){const t=now*.001;paws.forEach((p,i)=>{p.group.position.y=p.y+Math.sin(t*.21+i)*.12;p.group.rotation.z=p.angle+Math.sin(t*.16+i)*.035});camera.position.x+=(px*.12-camera.position.x)*.025;camera.position.y+=(py*.08-camera.position.y)*.025;camera.lookAt(0,0,-5)}
  renderer.render(scene,camera);
 }
 if(moving())raf=requestAnimationFrame(render);
}
function resume(){cancelAnimationFrame(raf);raf=0;body.dataset.spatialMotion=document.hidden?'hidden':reduced.matches?'reduced':engaged()?'focused':'ambient';if(!disposed&&!document.hidden){previous=0;raf=requestAnimationFrame(render)}}
async function start(){
 if(!canvas||navigator.connection?.saveData||document.querySelector('[data-pet-mascot]')){body.dataset.renderer='css';return}
 try{
  const THREE=await import('/lib/mypet/three.module.min.js');if(disposed)return;
  renderer=new THREE.WebGLRenderer({canvas,alpha:true,antialias:false,powerPreference:'low-power'});renderer.setClearColor(0x000000,0);renderer.setPixelRatio(Math.min(devicePixelRatio||1,small.matches?1:1.25));renderer.setSize(innerWidth,innerHeight);renderer.toneMapping=THREE.ACESFilmicToneMapping;
  scene=new THREE.Scene();scene.fog=new THREE.FogExp2(0xe8f4ef,.024);camera=new THREE.PerspectiveCamera(40,innerWidth/innerHeight,.1,60);camera.position.set(0,0,14);camera.lookAt(0,0,-5);
  scene.add(new THREE.HemisphereLight(0xffffff,0x95b8b4,2));const sun=new THREE.DirectionalLight(0xfff7e6,2.1);sun.position.set(-5,7,9);scene.add(sun);const rim=new THREE.DirectionalLight(0xa0dae6,1.8);rim.position.set(6,-2,4);scene.add(rim);
  const shape=new THREE.Shape();shape.moveTo(-.9,-.35);shape.bezierCurveTo(-.82,.05,-.45,.4,0,.4);shape.bezierCurveTo(.45,.4,.82,.05,.9,-.35);shape.bezierCurveTo(1.08,-1,.35,-.65,0,-.65);shape.bezierCurveTo(-.35,-.65,-1.08,-1,-.9,-.35);
  const pad=new THREE.ExtrudeGeometry(shape,{depth:.16,bevelEnabled:true,bevelThickness:.08,bevelSize:.09,bevelSegments:3,steps:1}),toe=new THREE.SphereGeometry(.27,16,12),pane=new THREE.PlaneGeometry(18,35,1,1);geometries.add(pad);geometries.add(toe);geometries.add(pane);
  const pearl=new THREE.MeshPhysicalMaterial({color:0xa5d0c6,roughness:.22,metalness:.1,clearcoat:1,clearcoatRoughness:.18,transparent:true,opacity:.42}),warm=pearl.clone(),glass=new THREE.MeshPhysicalMaterial({color:0xb2d5d4,roughness:.25,metalness:.05,clearcoat:.9,transparent:true,opacity:.07,side:THREE.DoubleSide});warm.color.setHex(0xd6c49f);materials.add(pearl);materials.add(warm);materials.add(glass);
  for(let i=0;i<10;i++){
   const group=new THREE.Group(),material=i%3===0?warm:pearl;group.add(new THREE.Mesh(pad,material));
   for(const [x,y,angle]of[[-.76,.55,-.35],[-.28,.96,-.12],[.29,.96,.12],[.79,.55,.35]]){const mesh=new THREE.Mesh(toe,material);mesh.position.set(x,y,.07);mesh.scale.set(.82,1.22,.7);mesh.rotation.z=-angle;group.add(mesh)}
   const side=i%2?-1:1,y=(i/9-.5)*15,angle=side*.26;group.position.set(side*5,y,-2-i*.6);group.rotation.set(.12,side*.3,angle);group.scale.setScalar(.55+(i%3)*.12);scene.add(group);paws.push({group,y,angle,side});
  }
  for(let i=0;i<3;i++){const lightPlane=new THREE.Mesh(pane,glass);lightPlane.rotation.set(.1,-.25+i*.12,.35+i*.12);lightPlane.position.set(-6+i*7,2,-14-i*2);scene.add(lightPlane)}
  const resize=()=>{if(disposed)return;camera.aspect=innerWidth/innerHeight;camera.updateProjectionMatrix();renderer.setPixelRatio(Math.min(devicePixelRatio||1,small.matches?1:1.25));renderer.setSize(innerWidth,innerHeight);const halfWidth=Math.tan(Math.PI/9)*14*camera.aspect;paws.forEach((p,i)=>{p.group.position.x=p.side*(halfWidth*(.76+(i%3)*.09))});resume()};
  on(window,'resize',resize);on(window,'pointermove',e=>{if(e.pointerType==='mouse'&&moving()){px=e.clientX/innerWidth-.5;py=.5-e.clientY/innerHeight}},{passive:true});on(document,'focusin',()=>queueMicrotask(resume));on(document,'focusout',()=>queueMicrotask(resume));on(document,'visibilitychange',resume);on(document,'mypet:overlaychange',resume);on(reduced,'change',resume);on(canvas,'webglcontextlost',e=>{e.preventDefault();dispose()});
  body.classList.add('webgl-ready');body.dataset.renderer='three-r'+THREE.REVISION+'-pet-garden';resize();
 }catch{dispose()}
}
on(window,'pagehide',dispose,{once:true});start();
