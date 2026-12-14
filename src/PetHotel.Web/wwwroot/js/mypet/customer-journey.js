const artwork = document.querySelector('[data-journey-art]');
const motion = matchMedia('(prefers-reduced-motion: no-preference)');

if (artwork && motion.matches && !navigator.connection?.saveData) {
    const observer = new IntersectionObserver(async ([entry]) => {
        if (!entry.isIntersecting) return;
        observer.disconnect();
        try {
            const three = await import('/lib/mypet/three.module.min.js');
            if (motion.matches) createScene(three, artwork);
        } catch {
            // The photo and medallion remain visible when WebGL is unavailable.
        }
    });
    observer.observe(artwork);
}

function createScene(three, artwork) {
    const canvas = artwork.querySelector('[data-journey-canvas]');
    const renderer = new three.WebGLRenderer({ canvas, alpha: true, antialias: true, powerPreference: 'low-power' });
    renderer.setPixelRatio(Math.min(devicePixelRatio, 1.4));
    const scene = new three.Scene();
    const camera = new three.OrthographicCamera(-2, 2, 2, -2, .1, 20);
    camera.position.z = 6;
    scene.add(new three.HemisphereLight(0xfff4dc, 0x567f68, 2.7));
    const light = new three.DirectionalLight(0xffe5b2, 3.1);
    light.position.set(-2, 4, 5);
    scene.add(light);

    const pin = new three.Group();
    const gold = new three.MeshStandardMaterial({ color: 0xe2bb72, roughness: .29, metalness: .67 });
    const enamel = new three.MeshStandardMaterial({ color: 0x366c56, roughness: .32, metalness: .19 });
    const orb = new three.SphereGeometry(1, 16, 12);
    const face = new three.Mesh(new three.CylinderGeometry(.55, .55, .125, 48), gold);
    face.rotation.x = Math.PI / 2;
    pin.add(face);
    const rim = new three.Mesh(new three.TorusGeometry(.485, .021, 12, 48), enamel);
    rim.position.z = .079;
    pin.add(rim);

    const paw = [
        [-.205, .092, .078, .101], [-.073, .196, .074, .102], [.076, .192, .075, .102],
        [.209, .088, .076, .101], [0, -.107, .181, .143]
    ];
    for (const [x, y, width, height] of paw) {
        const pad = new three.Mesh(orb, enamel);
        pad.position.set(x, y, .075);
        pad.scale.set(width, height, .027);
        pin.add(pad);
    }
    scene.add(pin);

    const frame = new three.Group();
    const arc = new three.Mesh(new three.TorusGeometry(1.5, .009, 8, 68, Math.PI * 1.44), gold);
    frame.rotation.set(.28, -.38, -.58);
    frame.add(arc);
    const seed = new three.Mesh(orb, gold);
    seed.position.set(-1.5, 0, 0);
    seed.scale.setScalar(.061);
    frame.add(seed);
    scene.add(frame);

    let targetX = 0;
    let targetY = 0;
    let frameId = 0;
    let enteredAt;
    const listeners = new AbortController();
    const options = { signal: listeners.signal };
    function draw(now) {
        frameId = 0;
        if (!motion.matches || document.hidden) return;
        enteredAt ??= now;
        const progress = Math.min(1, (now - enteredAt) / 1350);
        const settle = (1 - progress) ** 3;
        const x = -.21 + targetY * .25;
        const y = -.28 + targetX * .36;
        pin.rotation.x += (x - pin.rotation.x) * .11;
        pin.rotation.y += (y + settle * 2.3 - pin.rotation.y) * .11;
        pin.rotation.z = -.17 - settle * .27;
        pin.position.y = -.98 + settle * .48;
        frame.rotation.z = -.58 + settle * .58;
        renderer.render(scene, camera);
        if (progress < 1 || Math.abs(x - pin.rotation.x) + Math.abs(y - pin.rotation.y) > .003) schedule();
    }
    function schedule() {
        if (!frameId) frameId = requestAnimationFrame(draw);
    }
    const resize = new ResizeObserver(([entry]) => {
        const { width, height } = entry.contentRect;
        const halfWidth = 1.75 * width / Math.max(1, height);
        camera.left = -halfWidth;
        camera.right = halfWidth;
        camera.top = 1.75;
        camera.bottom = -1.75;
        camera.updateProjectionMatrix();
        pin.position.x = Math.max(.32, halfWidth - .64);
        renderer.setSize(width, height, false);
        schedule();
    });
    resize.observe(artwork);
    artwork.addEventListener('pointermove', event => {
        if (event.pointerType !== 'mouse') return;
        const bounds = artwork.getBoundingClientRect();
        targetX = (event.clientX - bounds.left) / bounds.width - .5;
        targetY = (event.clientY - bounds.top) / bounds.height - .5;
        schedule();
    }, options);
    artwork.addEventListener('pointerleave', () => {
        targetX = targetY = 0;
        schedule();
    }, options);
    document.addEventListener('visibilitychange', schedule, options);
    canvas.addEventListener('webglcontextlost', dispose, options);
    motion.addEventListener('change', () => { if (!motion.matches) dispose(); }, options);
    window.addEventListener('pagehide', event => { if (!event.persisted) dispose(); }, options);

    artwork.dataset.sceneReady = '';
    window.gsap?.fromTo(canvas, { opacity: 0, scale: .94 }, { opacity: 1, scale: 1, duration: .7, ease: 'power2.out', clearProps: 'opacity,transform' });
    function dispose() {
        listeners.abort();
        resize.disconnect();
        cancelAnimationFrame(frameId);
        window.gsap?.killTweensOf(canvas);
        const geometry = new Set();
        scene.traverse(object => { if (object.geometry) geometry.add(object.geometry); });
        geometry.forEach(item => item.dispose());
        enamel.dispose();
        gold.dispose();
        renderer.dispose();
        delete artwork.dataset.sceneReady;
    }
}
