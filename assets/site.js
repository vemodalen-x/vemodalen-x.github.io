const $ = s => document.querySelector(s);
const reduced = matchMedia('(prefers-reduced-motion: reduce)');
function enter(node) {
  if (!reduced.matches) node.animate([{opacity:.4,transform:'translateY(8px)'},{opacity:1,transform:'translateY(0)'}],{duration:420,easing:'cubic-bezier(.18,.7,.2,1)'});
}
const finder=$('.finder');
if(finder){
 const plate=$('.neg'),crop=$('.proof'), heading=$('.bio h1'), mobile=matchMedia('(max-width:760px)');
 function place(){(mobile.matches?$('.subject'):heading).append(crop)}
 mobile.addEventListener('change',place);place();
 let x=79,y=35,id=0,drag=null,raf;
 const stops=[[79,35],[60,26.8],[45,31.4],[63,48]];
 const clamp=(v,edge)=>Math.max(edge,Math.min(100-edge,v));
 function set(a,b){
  x=clamp(a,7.5);y=clamp(b,6.25);
  plate.style.setProperty('--u',x+'%');plate.style.setProperty('--v',y+'%');
 }
 function locate(e){
  const r=finder.getBoundingClientRect();
  set(100*(e.clientX-r.left)/r.width,100*(e.clientY-r.top)/r.height);
 }
 function next(){
  const [tx,ty]=stops[id=(id+1)%stops.length],ox=x,oy=y,start=performance.now();
  cancelAnimationFrame(raf);
  if(reduced.matches)return set(tx,ty);
  function tick(time){const t=Math.min(1,Math.max(0,(time-start)/490)),f=1-(1-t)**3;
   set(ox+(tx-ox)*f,oy+(ty-oy)*f);
   if(t<1)raf=requestAnimationFrame(tick)
  }
  raf=requestAnimationFrame(tick);
 }
 finder.onpointerdown=e=>{
  if(!e.isPrimary||e.button!==0)return;
  cancelAnimationFrame(raf);drag=e.pointerId;
  finder.setPointerCapture(drag);locate(e);
 };
 finder.onpointermove=e=>{if(e.pointerId===drag)locate(e)};
 finder.onpointerup=finder.onpointercancel=finder.onlostpointercapture=e=>{if(drag===e.pointerId)drag=null};
 finder.onkeydown=e=>{
  let s=e.shiftKey?5:1;
  const delta={ArrowLeft:[-s,0],ArrowRight:[s,0],ArrowUp:[0,-s],ArrowDown:[0,s]};
  if(e.key==='Enter'||e.key===' '){e.preventDefault();next()}
  if(Object.hasOwn(delta,e.key)){
   e.preventDefault();cancelAnimationFrame(raf);
   let [dx,dy]=delta[e.key];set(x+dx,y+dy);
  }
 };
 $('#detailNext').onclick=next;
 const frames=[...document.querySelectorAll('.roll img')];
 const captions=['Portrait detail','Near and far, Thailand','Window light, Bangkok'];
 const links=[...document.querySelectorAll('.case')];
 function choose(i){
  if(!frames[i].hidden)return;
  frames.forEach((n,k)=>n.hidden=k!==i);
  links.forEach((a,k)=>a.classList.toggle('active',k===i));
  $('#caseCaption').textContent='My photographs · '+captions[i];
  if(!reduced.matches)frames[i].animate([{clipPath:'inset(0 0 95%)'},{clipPath:'inset(0)'}],{duration:330,easing:'cubic-bezier(.15,.72,.3,1)'});
 }
 links[0].classList.add('active');
 links.forEach((a,i)=>{
  a.onpointerenter=e=>{if(e.pointerType!=='touch')choose(i)};
  a.onfocus=()=>choose(i);
 });
}
if($('.gate')){
 function update(){
    const confidence=Number($('.confidence').value);
    const pending=confidence<80||$('.flag').checked;
    $('.val').textContent=(confidence/100).toFixed(2);
    const next=pending?'pending_review':'accepted';
    if($('.result').textContent!==next)enter($('.trace'));
    $('.status').textContent=pending?'required':'passed';
    $('.result').textContent=next;
 }
 $('.gate').addEventListener('input',update);
 window.addEventListener('pageshow',update);
}
const examples=[
 ['Route to the primary provider.','Check the response against the contract.','Pass review and accept the result.'],
 ['The primary provider reports a transient failure.','Retry the same provider within the request budget.','Validate the new response and pass review.'],
 ['The primary response breaks the output contract.','Route to the fallback provider and validate again.','Mark the request pending if the fallback asks for review.'],
 ['The primary provider fails permanently.','The fallback also fails.','Record both attempts and return a failure.']
];
document.querySelectorAll('.modes button').forEach((b,i,list)=>b.onclick=()=>{
 list.forEach(el=>el.setAttribute('aria-pressed',el===b));
 $('#path').replaceChildren(...examples[i].map(t=>Object.assign(document.createElement('li'),{textContent:t})));
 enter($('#path'));
});
$('#print')?.addEventListener('click',()=>window.print());