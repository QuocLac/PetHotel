// Editorial motion, no autoplay, no media playback, no scroll hijacking.
const root = document.querySelector('[data-brand-home]');
if (root && window.gsap) {
    const gsap=window.gsap, ST=window.ScrollTrigger;
    const reduced=matchMedia('(prefers-reduced-motion: reduce)');
    const connection=navigator.connection;
    let mm;
    function setup(){
        mm?.revert();mm=null;
        if(reduced.matches||connection?.saveData||!ST)return;
        gsap.registerPlugin(ST);
        mm=gsap.matchMedia();
        mm.add('(prefers-reduced-motion: no-preference)',()=>{
            gsap.to(root.querySelector('.brand-scroll-progress span'),{scaleX:1,ease:'none',scrollTrigger:{trigger:root,start:'top top',end:'bottom bottom',scrub:.3}});
            for(const element of root.querySelectorAll('[data-brand-reveal]')){
                gsap.fromTo(element,{y:18,opacity:.82},{y:0,opacity:1,duration:.65,ease:'power2.out',clearProps:'transform,opacity',scrollTrigger:{trigger:element,start:'top 92%',once:true}});
            }
        });
        mm.add('(min-width: 1000px) and (prefers-reduced-motion: no-preference)',()=>{
            for(const figure of root.querySelectorAll('[data-brand-parallax]')){
                gsap.fromTo(figure.querySelector('img'),{scale:1.075,yPercent:-2},{scale:1.075,yPercent:2,ease:'none',scrollTrigger:{trigger:figure,start:'top bottom',end:'bottom top',scrub:.7}});
            }
        });
    }
    reduced.addEventListener('change',setup);
    connection?.addEventListener?.('change',setup);
    window.addEventListener('pagehide',()=>{mm?.revert();mm=null;});
    window.addEventListener('pageshow',e=>{if(e.persisted)setup();});
    setup();
}
