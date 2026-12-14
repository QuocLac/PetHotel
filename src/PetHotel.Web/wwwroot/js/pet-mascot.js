// Original MyPet procedural puppy. One small renderer; no external model or asset.
const root = document.querySelector('[data-pet-mascot]');
if (root) {
  const canvas = root.querySelector('[data-mascot-canvas]');
  const stage = root.querySelector('.pet-mascot-stage');
  const controls = root.querySelector('[data-mascot-controls]');
  const waveButton = root.querySelector('[data-mascot-wave]');
  const pauseButton = root.querySelector('[data-mascot-pause]');
  const pauseIcon = root.querySelector('[data-mascot-pause-icon]');
  const reduced = matchMedia('(prefers-reduced-motion: reduce)');
  const connection = navigator.connection;
  const abort = new AbortController();
  const on = (target, name, handler, options = {}) => target?.addEventListener(name, handler, { ...options, signal: abort.signal });
  const geometries = new Set(), materials = new Set(), textures = new Set();
  let renderer, scene, camera, dog, head, chest, tail, greetingLeg, eyes = [];
  let raf = 0, previous = 0, elapsed = 0, waveElapsed = -1, frames = 0;
  let visible = typeof IntersectionObserver !== 'function', userPaused = false, disposed = false, pending = false, failed = false;
  let pointerRect, pointerX = 0, pointerY = 0, gazeX = 0, gazeY = 0;
  const lowMotion = () => reduced.matches || connection?.saveData === true;
  const busy = () => !!document.activeElement?.closest('input,textarea,select,[role="dialog"]')
    || document.body.classList.contains('ws-sidebar-open')
    || !!document.querySelector('.ws-disclosure[open],.ws-search-suggestions:not([hidden]),dialog[open]');
  function motionState() {
    if (lowMotion()) return 'reduced';
    if (document.hidden) return 'hidden';
    if (!visible) return 'offscreen';
    if (busy() || userPaused && waveElapsed < 0) return 'paused';
    return 'playing';
  }
  function setState(value) { if (root.dataset.mascotMotion !== value) root.dataset.mascotMotion = value; }
  function disposeGpu() {
    cancelAnimationFrame(raf); raf = 0; previous = 0;
    canvas.removeEventListener('webglcontextlost', contextLost);
    for (const resource of geometries) resource.dispose();
    for (const resource of materials) resource.dispose();
    for (const resource of textures) resource.dispose();
    geometries.clear(); materials.clear(); textures.clear();
    if (renderer) { renderer.renderLists.dispose(); renderer.dispose(); renderer.forceContextLoss(); }
    renderer = scene = camera = dog = head = chest = tail = greetingLeg = undefined; eyes = [];
    root.dataset.mascotRenderer = 'fallback'; controls.hidden = true;
  }
  function tearDown(state = 'paused') {
    if (disposed) return;
    disposed = true; disposeGpu(); intersection?.disconnect(); resize?.disconnect(); abort.abort(); setState(state);
  }
  function contextLost(event) { event.preventDefault(); tearDown('paused'); }
  function pose(dt) {
    elapsed += dt;
    if (waveElapsed >= 0) { waveElapsed += dt; if (waveElapsed >= 2.7) waveElapsed = -1; }
    const envelope = waveElapsed < 0 ? 0 : Math.min(1, waveElapsed / .32, (2.7 - waveElapsed) / .4);
    gazeX += (pointerX - gazeX) * .09; gazeY += (pointerY - gazeY) * .09;
    dog.position.y = .012 * Math.sin(elapsed * 1.8);
    chest.scale.y = 1 + .013 * Math.sin(elapsed * 1.8);
    head.rotation.y = gazeX * .2;
    head.rotation.x = -.025 + gazeY * .09;
    head.rotation.z = Math.sin(elapsed * .7) * .025 + envelope * .045;
    tail.rotation.y = Math.sin(elapsed * (envelope ? 11 : 5)) * (envelope ? .52 : .26);
    tail.rotation.z = Math.sin(elapsed * 3.3) * .07;
    greetingLeg.rotation.z = -.06 - envelope * (1.85 + .22 * Math.sin(waveElapsed * 15));
    greetingLeg.rotation.x = envelope * .28;
    const blinkPhase = elapsed % 4.9;
    const blink = blinkPhase > 4.6 ? Math.max(.07, Math.abs(Math.cos((blinkPhase - 4.6) / .3 * Math.PI))) : 1;
    for (const eye of eyes) eye.scale.y = blink;
  }
  function paint() {
    if (!renderer || document.hidden || !visible || disposed) return;
    renderer.render(scene, camera); root.dataset.mascotFrames = String(++frames);
  }
  function tick(now) {
    raf = 0;
    if (!renderer || disposed || motionState() !== 'playing') { sync(); return; }
    if (!previous || now - previous >= 1000 / 30 - .5) {
      const dt = previous ? Math.min(.08, (now - previous) / 1000) : 0;
      previous = now; pose(dt); paint();
    }
    if (motionState() === 'playing') raf = requestAnimationFrame(tick);
    else sync();
  }
  function sync() {
    if (disposed) return;
    const state = motionState(); setState(state);
    if (lowMotion()) { if (renderer) disposeGpu(); return; }
    if (!renderer) { if (visible && !failed) initialize(); return; }
    cancelAnimationFrame(raf); raf = 0; previous = 0;
    if (state === 'playing') raf = requestAnimationFrame(tick);
    else if (state === 'paused') paint();
  }
  function resizeStage() {
    pointerRect = root.getBoundingClientRect();
    if (!renderer || !camera) return;
    const width = Math.max(1, stage.clientWidth), height = Math.max(1, stage.clientHeight), aspect = width / height, span = 3.4;
    renderer.setPixelRatio(Math.min(devicePixelRatio || 1, 1.25)); renderer.setSize(width, height, false);
    camera.left = -span * aspect / 2; camera.right = span * aspect / 2; camera.top = span / 2; camera.bottom = -span / 2; camera.updateProjectionMatrix();
    paint();
  }
  async function initialize() {
    if (pending || renderer || disposed || lowMotion() || failed) return;
    pending = true;
    try {
      const T = await import('/lib/mypet/three.module.min.js');
      if (disposed || lowMotion() || !visible) return;
      renderer = new T.WebGLRenderer({ canvas, alpha: true, antialias: true, powerPreference: 'low-power', precision: 'mediump' });
      renderer.setClearColor(0x000000, 0); renderer.outputColorSpace = T.SRGBColorSpace;
      renderer.toneMapping = T.ACESFilmicToneMapping; renderer.toneMappingExposure = 1.02;
      scene = new T.Scene(); camera = new T.OrthographicCamera(-1.8, 1.8, 1.8, -1.8, .1, 30);
      camera.position.set(2.4, 2.7, 7); camera.lookAt(0, 1.15, 0);
      scene.add(new T.HemisphereLight(0xfffbef, 0x92b9ba, 2.2));
      const key = new T.DirectionalLight(0xffefd5, 3.3); key.position.set(-3, 5, 5); scene.add(key);
      const rim = new T.DirectionalLight(0xe1f8ff, 2.8); rim.position.set(4, 3, -3); scene.add(rim);
      const fill = new T.DirectionalLight(0xffffff, .8); fill.position.set(3, 2, 5); scene.add(fill);
      const geo = value => { geometries.add(value); return value; };
      const mat = value => { materials.add(value); return value; };
      const fur = mat(new T.MeshStandardMaterial({ color: 0xe8ad75, roughness: .62 }));
      const warm = mat(new T.MeshStandardMaterial({ color: 0xd88f58, roughness: .65 }));
      const cream = mat(new T.MeshStandardMaterial({ color: 0xffefcf, roughness: .58 }));
      const pink = mat(new T.MeshStandardMaterial({ color: 0xe8a6a0, roughness: .58 }));
      const teal = mat(new T.MeshStandardMaterial({ color: 0x245660, roughness: .5 }));
      const glossy = mat(new T.MeshPhysicalMaterial({ color: 0x172126, roughness: .09, clearcoat: 1, clearcoatRoughness: .07 }));
      const white = mat(new T.MeshBasicMaterial({ color: 0xffffff }));
      const mouthMaterial = mat(new T.MeshStandardMaterial({ color: 0x754c3c, roughness: .7 }));
      const gold = mat(new T.MeshStandardMaterial({ color: 0xe5c382, roughness: .32, metalness: .35 }));
      const sphere = geo(new T.SphereGeometry(1, 32, 22));
      function ellipsoid(parent, material, scale, position, rotation) {
        const mesh = new T.Mesh(sphere, material); mesh.scale.set(...scale); mesh.position.set(...position);
        if (rotation) mesh.rotation.set(...rotation); parent.add(mesh); return mesh;
      }
      const cylinder = geo(new T.CylinderGeometry(1, 1, 1, 64));
      const glass = mat(new T.MeshPhysicalMaterial({ color: 0xd8ece8, roughness: .2, metalness: .06, clearcoat: 1, transparent: true, opacity: .6, depthWrite: false }));
      const glassLow = mat(new T.MeshPhysicalMaterial({ color: 0xb9d9d9, roughness: .3, transparent: true, opacity: .26, depthWrite: false }));
      function plinth(material, radius, height, y, x = 0, z = 0) {
        const mesh = new T.Mesh(cylinder, material); mesh.scale.set(radius, height, radius); mesh.position.set(x, y, z); scene.add(mesh);
      }
      plinth(glassLow, 1.18, .09, .035, -.05, -.06); plinth(glass, 1.1, .15, .13); plinth(cream, .88, .045, .225);
      const ring = new T.Mesh(geo(new T.TorusGeometry(1.09, .012, 8, 64)), mat(new T.MeshBasicMaterial({ color: 0xffffff, transparent: true, opacity: .8 })));
      ring.rotation.x = Math.PI / 2; ring.position.y = .209; scene.add(ring);
      const shadowCanvas = document.createElement('canvas'); shadowCanvas.width = shadowCanvas.height = 128;
      const shadowContext = shadowCanvas.getContext('2d');
      const gradient = shadowContext.createRadialGradient(64, 64, 10, 64, 64, 64); gradient.addColorStop(0, 'rgba(48,62,55,.3)'); gradient.addColorStop(1, 'rgba(48,62,55,0)');
      shadowContext.fillStyle = gradient; shadowContext.fillRect(0, 0, 128, 128);
      const shadowTexture = new T.CanvasTexture(shadowCanvas); textures.add(shadowTexture);
      const shadow = new T.Mesh(geo(new T.PlaneGeometry(2.1, 1.75)), mat(new T.MeshBasicMaterial({ map: shadowTexture, transparent: true, depthWrite: false })));
      shadow.rotation.x = -Math.PI / 2; shadow.position.y = .253; scene.add(shadow);
      dog = new T.Group(); dog.rotation.y = -.22; scene.add(dog);
      chest = new T.Group(); dog.add(chest);
      ellipsoid(chest, fur, [.49, .67, .4], [0, .94, -.06]);
      ellipsoid(chest, cream, [.32, .46, .115], [0, .91, .3]);
      ellipsoid(dog, warm, [.29, .31, .34], [-.43, .52, -.06]);
      ellipsoid(dog, fur, [.29, .31, .34], [.43, .52, -.06]);
      ellipsoid(dog, cream, [.22, .13, .29], [-.48, .34, .1]);
      ellipsoid(dog, cream, [.22, .13, .29], [.48, .34, .1]);
      const armGeometry = geo(new T.CapsuleGeometry(.12, .35, 6, 16));
      for (const side of [-1, 1]) {
        const leg = new T.Group(); leg.position.set(side * .26, 1.05, .27); leg.rotation.z = side * .06; dog.add(leg);
        const arm = new T.Mesh(armGeometry, cream); arm.position.set(0, -.25, 0); leg.add(arm);
        ellipsoid(leg, cream, [.17, .135, .235], [0, -.65, .07]);
        for (const offset of [-.05, .035]) ellipsoid(leg, warm, [.007, .024, .014], [offset, -.67, .29]);
        if (side === -1) greetingLeg = leg;
      }
      tail = new T.Group(); tail.position.set(.29, .68, -.35); dog.add(tail);
      const tailPath = new T.CatmullRomCurve3([new T.Vector3(0, 0, 0), new T.Vector3(.33, .05, -.06), new T.Vector3(.53, .29, 0), new T.Vector3(.45, .43, .12)]);
      tail.add(new T.Mesh(geo(new T.TubeGeometry(tailPath, 18, .115, 10, false)), fur));
      ellipsoid(tail, cream, [.145, .15, .14], [.45, .43, .12]);
      head = new T.Group(); head.position.set(0, 1.72, .11); dog.add(head);
      ellipsoid(head, fur, [.65, .53, .51], [0, 0, 0]);
      ellipsoid(head, cream, [.19, .42, .052], [0, .16, .469]);
      ellipsoid(head, fur, [.205, .14, .2], [-.54, -.19, .05], [0, 0, -.35]);
      ellipsoid(head, fur, [.205, .14, .2], [.54, -.19, .05], [0, 0, .35]);
      const earShape = new T.Shape(); earShape.moveTo(-.23, -.25); earShape.quadraticCurveTo(-.3, .02, -.18, .57); earShape.quadraticCurveTo(-.13, .72, -.025, .57); earShape.quadraticCurveTo(.18, .15, .24, -.24); earShape.quadraticCurveTo(0, -.38, -.23, -.25);
      const earGeometry = geo(new T.ExtrudeGeometry(earShape, { depth: .1, bevelEnabled: true, bevelSize: .04, bevelThickness: .04, bevelSegments: 3, steps: 1, curveSegments: 14 }));
      for (const side of [-1, 1]) {
        const ear = new T.Group(); ear.position.set(side * .45, .35, -.11); ear.scale.y = .72; ear.rotation.z = -side * .2; ear.rotation.y = side * .1; head.add(ear);
        ear.add(new T.Mesh(earGeometry, fur)); const inner = new T.Mesh(earGeometry, pink); inner.scale.set(.6, .66, .38); inner.position.set(0, .025, .11); ear.add(inner);
      }
      ellipsoid(head, cream, [.29, .22, .22], [-.205, -.19, .43]); ellipsoid(head, cream, [.29, .22, .22], [.205, -.19, .43]);
      ellipsoid(head, glossy, [.125, .085, .095], [0, -.11, .67]);
      for (const side of [-1, 1]) {
        const eye = new T.Group(); eye.position.set(side * .29, .08, .455); head.add(eye); eyes.push(eye);
        ellipsoid(eye, glossy, [.075, .095, .06], [0, 0, .015]);
        ellipsoid(eye, white, [.02, .024, .009], [-.018, .031, .07]);
        ellipsoid(head, warm, [.097, .026, .03], [side * .29, .24, .451], [0, 0, -side * .13]);
        const smile = new T.QuadraticBezierCurve3(new T.Vector3(0, -.25, .656), new T.Vector3(side * .11, -.36, .635), new T.Vector3(side * .21, -.26, .602));
        head.add(new T.Mesh(geo(new T.TubeGeometry(smile, 12, .012, 6, false)), mouthMaterial));
      }
      ellipsoid(head, pink, [.065, .09, .035], [0, -.32, .63]);
      const collar = new T.Mesh(geo(new T.TorusGeometry(.36, .055, 10, 40)), teal); collar.rotation.x = Math.PI / 2; collar.position.set(0, 1.36, .03); dog.add(collar);
      const scarf = new T.Shape(); scarf.moveTo(-.34, 0); scarf.quadraticCurveTo(0, .06, .34, 0); scarf.lineTo(.055, -.34); scarf.quadraticCurveTo(0, -.41, -.055, -.34); scarf.lineTo(-.34, 0);
      const bandana = new T.Mesh(geo(new T.ExtrudeGeometry(scarf, { depth: .025, bevelEnabled: true, bevelSize: .015, bevelThickness: .015, bevelSegments: 2, steps: 1 })), teal); bandana.position.set(0, 1.36, .36); dog.add(bandana);
      ellipsoid(dog, gold, [.045, .045, .014], [0, 1.13, .414]);
      canvas.addEventListener('webglcontextlost', contextLost, { signal: abort.signal });
      pose(0); resizeStage(); paint(); root.dataset.mascotRenderer = 'three'; controls.hidden = false; sync();
    } catch {
      failed = true; disposeGpu(); setState('paused');
    } finally { pending = false; }
  }
  const intersection = typeof IntersectionObserver === 'function' ? new IntersectionObserver(entries => { visible = entries[0].isIntersecting; sync(); }, { threshold: .12 }) : null;
  const resize = typeof ResizeObserver === 'function' ? new ResizeObserver(resizeStage) : null;
  intersection?.observe(root); resize?.observe(stage);
  on(root, 'pointerenter', () => { pointerRect = root.getBoundingClientRect(); });
  on(root, 'pointermove', event => {
    if (userPaused || lowMotion() || event.pointerType !== 'mouse' || !pointerRect) return;
    pointerX = Math.max(-1, Math.min(1, (event.clientX - pointerRect.left) / pointerRect.width * 2 - 1));
    pointerY = Math.max(-1, Math.min(1, (event.clientY - pointerRect.top) / pointerRect.height * 2 - 1));
  }, { passive: true });
  on(root, 'pointerleave', () => { pointerX = pointerY = 0; });
  on(waveButton, 'click', () => {
    if (!renderer || lowMotion() || disposed) return;
    waveElapsed = 0; root.dataset.waveCount = String(Number(root.dataset.waveCount || 0) + 1); sync();
  });
  on(pauseButton, 'click', () => {
    userPaused = !userPaused; if (userPaused) waveElapsed = -1;
    pauseButton.setAttribute('aria-pressed', String(userPaused));
    pauseButton.title = userPaused ? 'Tiếp tục linh vật' : 'Tạm dừng linh vật';
    pauseIcon.setAttribute('d', userPaused ? 'm9 5 10 7-10 7Z' : 'M8 5v14M16 5v14'); sync();
  });
  on(document, 'visibilitychange', sync); on(document, 'focusin', sync); on(document, 'focusout', () => queueMicrotask(sync));
  on(document, 'mypet:overlaychange', sync); on(reduced, 'change', sync); on(connection, 'change', sync); on(window, 'resize', resizeStage);
  on(window, 'pagehide', () => tearDown('hidden'), { once: true });
  sync();
}
