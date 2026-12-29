/* The light on the page.
   1. Silk: the app's own slow backdrop (design/app/backdrop.js), dimmed so text stays easy to read.
   2. Beams: one light becomes many. The crew scene has a canvas and four markers that say where the light goes:
      data-a  the outer end of the single beam      data-b  where one light meets many
      data-f0 / data-f1  the two outer edges of the coloured fan
   Everything stops when it is off screen or the tab is hidden, and draws one still picture for reduced motion.
   The panoramic curtains below use Canvas 2D independently of WebGL. */
(() => {
  const still = matchMedia('(prefers-reduced-motion: reduce)');
  const CREW = ['a65bff', '5f83ff', 'e25cff', '3fc4ff', '8d6bff', 'ff5cb8', '4f9dff', 'c79aff'].flatMap((h) => [0, 2, 4].map((i) => (parseInt(h.slice(i, i + 2), 16) / 255) ** 1.35));

  const program = (gl, vert, frag) => {
    const pr = gl.createProgram();
    for (const [type, src] of [[gl.VERTEX_SHADER, vert], [gl.FRAGMENT_SHADER, frag]]) { const s = gl.createShader(type); gl.shaderSource(s, src); gl.compileShader(s); gl.attachShader(pr, s); }
    gl.bindAttribLocation(pr, 0, 'a'); gl.linkProgram(pr);
    if (!gl.getProgramParameter(pr, gl.LINK_STATUS)) { if (!gl.isContextLost()) console.warn('Light is off:', gl.getProgramInfoLog(pr)); return null; }
    const seen = {}; return { pr, u: (n) => (seen[n] ??= gl.getUniformLocation(pr, n)) };
  };
  const buffer = (gl, data) => { const b = gl.createBuffer(); gl.bindBuffer(gl.ARRAY_BUFFER, b); gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(data), gl.STATIC_DRAW); return b; };
  const FULL = 'attribute vec2 a; void main() { gl_Position = vec4(a, 0., 1.); }';
  const NOISE = `
float hash(vec2 p) { p = fract(p * vec2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x * p.y); }
float noise(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * f * (f * (f * 6. - 15.) + 10.);
  return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y); }`;

  /* ---------- silk */
  const SILK = `precision highp float;
uniform vec2 size; uniform float t;${NOISE}
float fbm(vec2 p) { float v = 0., a = .5; for (int i = 0; i < 3; i++) { v += a * noise(p); p = mat2(.8, .6, -.6, .8) * p * 2.03 + 7.1; a *= .38; } return (v / .7622 - .5) * 1.3 + .52; }
void main() {
  vec2 uv = gl_FragCoord.xy / size, p = (uv - .5) * vec2(size.x / size.y, 1.);
  p = mat2(.82, -.57, .57, .82) * p; vec2 s = p * vec2(.8, 1.9);
  vec2 q = vec2(fbm(s + vec2(0, t)), fbm(s + vec2(5.2, 1.3 - t * .7)));
  vec2 r = vec2(fbm(s + 2.1 * q + vec2(1.7, 9.2 + t * .5)), fbm(s + 2.1 * q + vec2(8.3, 2.8)));
  float f = fbm(s + 2.3 * r), fold = smoothstep(.42, .78, f + .28 * (r.x - .5)), silk = pow(smoothstep(.34, .74, r.y), 2.);
  vec3 c = mix(vec3(.040, .018, .085), vec3(.150, .058, .320), smoothstep(.2, .7, f));
  c += vec3(.300, .095, .640) * fold * .55 + vec3(.060, .110, .480) * silk * .34;
  c += vec3(.640, .110, .400) * pow(smoothstep(.50, .80, q.x), 2.) * .40;
  float edge = length((uv - .5) * vec2(1.25, 1.05));
  c *= mix(.30, .56, smoothstep(.08, .74, edge));
  gl_FragColor = vec4(c + (hash(gl_FragCoord.xy) - .5) / 200., 1.);
}`;
  const silk = () => {
    const cv = document.querySelector('.silk'), gl = cv.getContext('webgl', { antialias: false, alpha: false, powerPreference: 'low-power', failIfMajorPerformanceCaveat: true });
    const p = gl && program(gl, FULL, SILK); if (!p) return cv.remove();
    gl.useProgram(p.pr); buffer(gl, [-1, -1, 3, -1, -1, 3]); gl.enableVertexAttribArray(0); gl.vertexAttribPointer(0, 2, gl.FLOAT, false, 0, 0);
    let t = 61, w = 0, h = 0;
    const paint = () => { gl.uniform2f(p.u('size'), cv.width, cv.height); gl.uniform1f(p.u('t'), t); gl.drawArrays(gl.TRIANGLES, 0, 3); };
    const fit = () => {
      if (innerWidth === w && Math.abs(innerHeight - h) < 120) return; // a phone's address bar sliding away is not a new size
      w = innerWidth; h = innerHeight; cv.width = Math.max(64, Math.round(w / 7)); cv.height = Math.max(40, Math.round(h / 7)); gl.viewport(0, 0, cv.width, cv.height); paint();
    };
    cv.addEventListener('webglcontextlost', () => { gone = true; cv.remove(); });
    let gone = false; addEventListener('resize', fit); fit();
    return { on: () => !gone, step: (dt) => { t += dt * .02; paint(); } };
  };

  /* ---------- beams. All positions are CSS pixels inside the canvas, y pointing down. */
  const BEAM = `precision highp float;
uniform vec2 size, A, B, dir; uniform float px, half_, wa, wb, t, lit, reach; uniform vec3 C[8];${NOISE}
void main() {
  vec2 p = vec2(gl_FragCoord.x, size.y * px - gl_FragCoord.y) / px; vec3 col = vec3(0);
  float haze = .55 + .9 * noise(p * .0052 + vec2(-t * .10, t * .03)) * noise(p * .013 + vec2(-t * .16, 3.));

  // the single beam
  vec2 ab = B - A; float L = length(ab); vec2 u = ab / L, d = p - A; float q = dot(d, u) / L, y = d.x * u.y - d.y * u.x, qc = clamp(q, 0., 1.);
  float w = mix(wa, wb, qc), core = exp(-y * y / (w * w)), halo = exp(-abs(y) / (w * 1.5 + 7.));
  float along = smoothstep(-.015, .10, q) * (1. - smoothstep(.97, 1.004, q));
  float grain = .72 + .5 * noise(vec2(y / w * 3.2, q * 2. - t * .1));
  float strength = mix(clamp(14. / wa, .10, .62), clamp(9. / wb, .75, 1.35), pow(qc, 1.6));
  col += (vec3(.93, .84, 1.) * core * grain + vec3(.46, .20, 1.) * halo * .34) * along * strength * haze * smoothstep(0., .5, lit) * 1.25;

  // the fan: eight soft blades, each brighter on one edge
  vec2 f = p - B; float r = length(f), a = atan(dir.x * f.y - dir.y * f.x, dot(dir, f)), s = (a / half_ * .5 + .5) * 8.;
  float front = clamp((lit - .3) / .7, 0., 1.); front = front * front * (3. - 2. * front);
  float far = exp(-r / reach) * (1. - smoothstep(front * reach * 3. * .75, front * reach * 3. + 1., r)) * smoothstep(0., 16., r);
  float mist = .60 + .8 * noise(vec2(a * 9., r * .004 - t * .12)) * haze, thread = .82 + .36 * noise(vec2(a * 46., r * .0016 - t * .05));
  for (int i = 0; i < 8; i++) {
    float n = float(i), x = s - n - .5 - .10 * sin(t * .23 + n * 2.4), soft = .20 + 9. / (r + 14.);
    float blade = smoothstep(-.62 - soft, -.38 + soft * .5, x) * exp(-max(x + .30, 0.) * 2.3);
    float rim = exp(-pow((x + .36) / (.085 + 2.2 / (r + 10.)), 2.));
    float pulse = .80 + .20 * sin(t * (.31 + .05 * n) + n * 1.9);
    col += C[i] * (blade * 1.5 * mist * thread + rim * .26) * pulse * far;
  }

  // where they meet
  float hot = smoothstep(.15, .5, lit);
  col += (vec3(1.) * exp(-r * r / 34.) * 1.6 + vec3(.86, .68, 1.) * exp(-r / 15.) * .7 + vec3(.48, .18, 1.) * exp(-r / 80.) * .34) * hot;
  col = 1. - exp(-col * 1.15);
  vec2 e = min(p, size - p); col *= smoothstep(0., 170., p.y) * smoothstep(0., 280., size.y - p.y);
  col += (hash(gl_FragCoord.xy + fract(t)) - .5) / 170. * step(.012, max(col.r, col.b));
  col = max(col, 0.); gl_FragColor = vec4(col, max(col.r, max(col.g, col.b)));
}`;
  // Dust: every mote lives inside the beam or inside one colour of the fan. a = four random numbers.
  const DUST = `precision highp float; attribute vec4 a;
uniform vec2 size, A, B, dir; uniform float px, half_, wa, wb, t, lit, reach, flow; uniform vec3 C[8]; varying vec4 v;
void main() {
  vec2 p; vec3 c; float glow, life = fract(a.x + t * (.006 + .012 * a.w) * flow);
  if (a.z < .42) { vec2 u = normalize(B - A), n = vec2(-u.y, u.x); float g = (a.y - .5) * 2.6; g *= abs(g) * .8;
    p = mix(A, B, life) + n * g * (mix(wa, wb, life) * 1.25 + 5.) + vec2(0, sin(t * .4 + a.w * 40.) * 4.); c = vec3(.95, .88, 1.); glow = smoothstep(0., .5, lit) * .9; }
  else { float ang = (a.y - .5) * 2. * half_ * .96, r = pow(life, .75) * reach * 1.9 + 14.; vec2 side = vec2(-dir.y, dir.x);
    p = B + (dir * cos(ang) + side * sin(ang)) * r + vec2(0, sin(t * .3 + a.w * 50.) * 5.);
    int k = int(floor(a.y * 7.999)); c = C[0]; for (int i = 1; i < 8; i++) if (i == k) c = C[i]; c = mix(c, vec3(1), .45); glow = exp(-r / reach) * smoothstep(.55, 1., lit); }
  glow *= smoothstep(0., .08, life) * smoothstep(1., .85, life) * (.55 + .45 * sin(t * (.7 + a.w) + a.x * 60.)) * smoothstep(0., 150., min(p.y, size.y - p.y));
  float big = pow(a.w, 7.); v = vec4(c, glow * mix(.85, .30, big));
  gl_Position = vec4(p.x / size.x * 2. - 1., 1. - p.y / size.y * 2., 0., 1.); gl_PointSize = (1.7 + 5.5 * big) * max(px, .8);
}`;
  const MOTE = 'precision highp float; varying vec4 v; void main() { float d = length(gl_PointCoord - .5) * 2., o = smoothstep(1., .25, d) * v.a; gl_FragColor = vec4(v.rgb * o, o); }';

  const beam = (scene) => {
    const cv = scene.querySelector('.light'), gl = cv.getContext('webgl', { antialias: false, alpha: true, premultipliedAlpha: true, failIfMajorPerformanceCaveat: true });
    const p = gl && program(gl, FULL, BEAM), m = p && program(gl, DUST, MOTE); if (!m) return;
    const full = buffer(gl, [-1, -1, 3, -1, -1, 3]);
    let seed = 7; const rnd = () => (seed = (seed * 16807) % 2147483647) / 2147483647;
    const MOTES = 260, dust = buffer(gl, Array.from({ length: MOTES * 4 }, rnd));
    gl.enableVertexAttribArray(0); gl.enable(gl.BLEND); gl.blendFunc(gl.ONE, gl.ONE_MINUS_SRC_ALPHA);
    let g, t = 20, lit = 1, seen = false, gone = false;
    const set = scene.dataset, at = (name) => { const b = scene.querySelector(`[data-${name}]`).getBoundingClientRect(), c = cv.getBoundingClientRect(); return [b.left + b.width / 2 - c.left, b.top + b.height / 2 - c.top]; };

    const paint = () => {
      if (gone || !g) return;
      gl.clearColor(0, 0, 0, 0); gl.clear(gl.COLOR_BUFFER_BIT);
      for (const [q, buf, n, mode, count] of [[p, full, 2, gl.TRIANGLES, 3], [m, dust, 4, gl.POINTS, MOTES]]) {
        gl.useProgram(q.pr); gl.bindBuffer(gl.ARRAY_BUFFER, buf); gl.vertexAttribPointer(0, n, gl.FLOAT, false, 0, 0);
        for (const k of ['size', 'A', 'B', 'dir']) gl.uniform2fv(q.u(k), g[k]);
        for (const k of ['px', 'half_', 'wa', 'wb', 'reach']) gl.uniform1f(q.u(k), g[k]);
        gl.uniform1f(q.u('t'), t); gl.uniform1f(q.u('lit'), lit); gl.uniform1f(q.u('flow'), +set.flow); gl.uniform3fv(q.u('C[0]'), CREW);
        gl.drawArrays(mode, 0, count);
      }
    };
    const fit = () => {
      const W = cv.clientWidth, H = cv.clientHeight; if (!W || !H) return;
      const px = Math.min(devicePixelRatio || 1, 1.5, Math.sqrt(1.5e6 / (W * H))); // soft light needs few pixels
      const w = Math.round(W * px), h = Math.round(H * px); if (cv.width !== w || cv.height !== h) { cv.width = w; cv.height = h; gl.viewport(0, 0, w, h); }
      const A = at('a'), B = at('b'), f = [at('f0'), at('f1')].map((q) => Math.atan2(q[1] - B[1], q[0] - B[0]));
      const spread = Math.atan2(Math.sin(f[1] - f[0]), Math.cos(f[1] - f[0])), mid = f[0] + spread / 2, k = Math.min(1, W / 900);
      g = { size: [W, H], px, A, B, dir: [Math.cos(mid), Math.sin(mid)], half_: Math.abs(spread) / 2 * +set.spread, wa: +set.wa * Math.max(.6, k), wb: +set.wb, reach: Math.max(260, W * .5) };
      paint();
    };
    new ResizeObserver(fit).observe(cv); scene.querySelectorAll('img').forEach((i) => i.addEventListener('load', fit));
    if (document.fonts) document.fonts.ready.then(fit);
    new IntersectionObserver(([e]) => { seen = e.isIntersecting; }, { rootMargin: '0px 0px -12% 0px' }).observe(cv);
    cv.addEventListener('webglcontextlost', () => { gone = true; cv.remove(); scene.classList.remove('lit'); });
    fit(); scene.classList.add('lit');
    return { on: () => seen && !gone, step: (dt) => { t += dt; lit = Math.min(1, lit + dt / 2.4); paint(); }, rest: () => { lit = 1; paint(); } };
  };

  /* ---------- one clock for everything, 30 pictures a second at most */
  const lights = [silk(), ...[...document.querySelectorAll('.scene[data-flow]')].map(beam)].filter(Boolean);
  if (!lights.length) return;
  let id = 0, last = 0;
  const loop = (now) => {
    id = requestAnimationFrame(loop); if (now - last < 31) return;
    const dt = Math.min(now - last, 90) / 1000; last = now;
    for (const l of lights) if (l.on()) l.step(dt);
  };
  const run = () => {
    cancelAnimationFrame(id); id = 0;
    if (still.matches) lights.forEach((l) => l.rest && l.rest()); else if (!document.hidden) id = requestAnimationFrame(loop);
  };
  document.addEventListener('visibilitychange', run); still.addEventListener('change', run); run();
})();

/* Thin additive strands follow a few shared folds. Paint only on resize,
   then move the whole field slowly around its fixed central origin in CSS. */
function paintCurtain(canvas) {
  const w = canvas.clientWidth, h = canvas.clientHeight;
  const scale = Math.min(2, devicePixelRatio, Math.sqrt(4e6 / (w*h)));
  canvas.width = Math.round(w*scale);
  canvas.height = Math.round(h*scale);
  const ctx = canvas.getContext('2d', { willReadFrequently:true });
  if (!ctx) return;
  ctx.translate(canvas.width/2,canvas.height/2);
  ctx.scale(canvas.width/1600,canvas.height/1000);
  ctx.globalCompositeOperation = 'lighter';
  let seed = 731;
  const rand = () => (seed = seed * 16807 % 2147483647) / 2147483647;
  const mobile = w < 700;
  for (const side of [-1,1]) {
    ctx.save();
    ctx.scale(side,1);
    const colors = side < 0
      ? ['#763cff','#bb54ff','#ff46ae','#894aff','#507cff','#ad65ff']
      : ['#754aff','#8155ff','#41baff','#5355ff','#c949ff','#9472ff'];
    // Endpoint, bend at the second control point, spread and tint.
    const folds = [[-470,10,270,0],[-316,-15,138,1],[-186,55,95,2],
      [-62,-92,122,3],[60,-119,115,4],[268,-12,250,0],[440,103,245,5]];
    for (const [end,bend,width,index] of folds) {
      const color = colors[index];
      const glow = ctx.createLinearGradient(0,0,820,0);
      glow.addColorStop(0,'#f4dcff');
      glow.addColorStop(.22,'#8a42ff');
      glow.addColorStop(.8,color);
      glow.addColorStop(1,color+'80');
      ctx.strokeStyle = glow;
      for (let i=0; i<230; i++) {
        const f = rand()**2;
        const y = end + width*f + (side*12);
        const bow = bend + 50*f + 22*Math.sin(f*4+side) + rand()*5;
        ctx.beginPath();
        ctx.moveTo(0,0);
        ctx.bezierCurveTo(310,y*.042,545,mobile ? bow*.5+48 : bow,830,y);
        ctx.lineWidth = i<38 ? 12+rand()*34 : .4+rand()*.85;
        ctx.globalAlpha = (i<38 ? .013 : .092*rand()**3+.008)*(1-f*.85);
        ctx.stroke();
        if (i===39 || i===40) { ctx.globalAlpha=.45; ctx.stroke(); }
      }
    }
    for(let i=0;i<3200;i++){
      const x = rand()*804, y = (rand()-.5)*(80+x)*rand();
      const r = .32 + rand()**6*1.45;
      ctx.fillStyle = i%4 ? '#af78ff' : '#ffeaff';
      ctx.globalAlpha = rand()**3*.78;
      ctx.fillRect(x,y,r*(mobile?3:1.4),r);
    }
    ctx.restore();
  }
}
const curtains = new ResizeObserver(entries => entries.forEach(e => paintCurtain(e.target)));
document.querySelectorAll('.curtain').forEach(canvas => curtains.observe(canvas));
