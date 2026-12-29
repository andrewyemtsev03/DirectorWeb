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
  // High silk in the wings, leaving the title area dark.
  float wing = smoothstep(.18, .54, abs(uv.x-.5)) * smoothstep(.48, 1., uv.y);
  c += wing * (vec3(.10,.05,.26) + vec3(.14,.05,.28)*fold + vec3(.05,.10,.24)*silk);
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

/* Sample the folds into a floating-point scanline. Quantize only the final
   composite: dithering hundreds of faint additive gradients made a grid. */
function paintCurtain(canvas, source) {
  const w = canvas.clientWidth, h = canvas.clientHeight;
  if (!w || !h) return;
  const scale = Math.min(1.6, devicePixelRatio, Math.sqrt(2.4e6 / (w*h)));
  const W = canvas.width = Math.round(w*scale);
  const H = canvas.height = Math.round(h*scale);
  const ctx = canvas.getContext('2d');
  if (!ctx) return;
  // CSS flips the same field in the finale. Rasterize only once per resize.
  if (source && source.width === W && source.height === H) {
    ctx.drawImage(source,0,0);
    return;
  }
  const frame = ctx.createImageData(W,H), data = frame.data;
  const line = new Float32Array(H*3);
  let seed = 731;
  const rand = () => (seed = seed * 16807 % 2147483647) / 2147483647;
  const mobile = w < 700;

  // Light across the fabric: broad falloff, narrow crest and fine filaments.
  const profile = new Float32Array(2048);
  for (let i=0; i<profile.length; i++) {
    const d = (i-600)/600, a = Math.abs(d);
    const weave = .87 + .07*Math.sin(67*d) + .04*Math.sin(153*d) + .02*Math.sin(381*d);
    profile[i] = weave*(.56*Math.exp(-a*(d<0?10:2.8)) + .18*Math.exp(-a*2.8))
      + .62*Math.exp(-a*65) + .33*Math.exp(-Math.abs(d-.16)*84)
      + .09*Math.exp(-Math.abs(d-.39)*66);
  }

  const foldsFor = side => {
    const left = side<0;
    // Outside height, inner bend, width and RGB radiance in stage coordinates.
    return [
      [-625, -148, 280, 28, 13, 78],
      [left?-429:-490, -46, 175, 42, 22, 115],
      [left?-325:-260, 12, 126, left?113:64, 41, 171, '#dfb6ff'],
      [left?-165:-126, 54, 97, ...(left?[183,35,103]:[34,128,183]), left?'#ff87c6':'#73eaff'],
      [left?-20:16, -123, 109, 62, 39, 163, '#8d80ff'],
      [left?164:106, -87, 130, ...(left?[34,69,137]:[130,31,148])],
      [318, 18, 219, 62, 22, 138],
      [489, 121, 252, 52, 25, 108]
    ];
  };
  const heightAt = (x, side, end, bow) =>
    end*x*x*x + (mobile?bow*.56+38:bow)*3*x*x*(1-x)
    + (end*.07+side*25)*Math.sin(6*x+side)*x*(1-x);
  for (const side of [-1,1]) {
    const left = side < 0;
    const folds = foldsFor(side);
    const half = Math.floor(W/2);
    for (let px=left?0:half; px<(left?half:W); px++) {
      line.fill(0);
      const x = Math.abs((px+.5)*2/W-1);
      const strength = Math.min(1,x*x*20) * (1.85-.68*x**6);
      for (const [end,bow,width,r,g,b] of folds) {
        const y = heightAt(x,side,end,bow);
        const center = (.5+y/1000)*H;
        const spread = (6+width*(.8*x*x+.24*x))*H/1000;
        const first = Math.max(0,Math.ceil(center-spread));
        const last = Math.min(H,Math.floor(center+spread*2.41));
        const gain = strength*(.9+.32*Math.sin(x*7+end*.03)+.17*x);
        for (let j=first; j<last; j++) {
          const amount = profile[Math.floor(600+600*(j-center)/spread)]*gain;
          line[j*3] += amount*r;
          line[j*3+1] += amount*g;
          line[j*3+2] += amount*b;
        }
      }
      for(let j=0, i=4*px; j<H; j++,i+=4*W) {
        const r=line[3*j], g=line[3*j+1], b=line[3*j+2];
        const peak=Math.max(r,g,b);
        if (peak<.1) continue;
        // Soft rolloff at crossings retains colour in the highlights.
        const a=peak/(1+peak/340);
        const k=255/peak;
        const white=Math.min(.8,peak/1100);
        data[i]=r*k*(1-white)+255*white;
        data[i+1]=g*k*(1-white)+255*white;
        data[i+2]=b*k*(1-white)+255*white;
        data[i+3]=a+rand()-.5;
      }
    }
  }
  ctx.putImageData(frame,0,0);
  ctx.translate(W/2,H/2);
  ctx.scale(W/1600,H/1000);
  ctx.globalCompositeOperation='lighter';
  // A few long, hairline reflections tracing the crests.
  for (const side of [-1,1]) {
    ctx.save();
    ctx.scale(side,1);
    for (const [end,bow,,,,,color] of foldsFor(side)) {
      if (!color) continue;
      const gradient = ctx.createLinearGradient(0,0,800,0);
      gradient.addColorStop(0,'#ffffff00');
      gradient.addColorStop(.3,'#ffcfff80');
      gradient.addColorStop(.68,color+'88');
      gradient.addColorStop(1,color+'00');
      ctx.strokeStyle=gradient;
      for (let i=0; i<5; i++){
        ctx.beginPath();
        for(let x=0; x<=1.001; x+=.01){
          ctx.lineTo(x*800,heightAt(x,side,end,bow)+i*i*1.55*x);
        }
        ctx.lineWidth=mobile?2:1;
        ctx.globalAlpha=.94/(1+i);
        ctx.stroke();
      }
    }
    ctx.restore();
  }
  for(let i=0;i<4700;i++){
    const x = rand()*1600-800, y = (rand()-.5)*(100+Math.abs(x))*rand();
    const r = .32 + rand()**6*1.45;
    ctx.fillStyle = i%4 ? '#af78ff' : '#ffeaff';
    ctx.globalAlpha = rand()**3*.74*Math.min(1,Math.abs(x)/195);
    ctx.fillRect(x,y,r*(mobile?3:1.4),r);
  }
}
const curtains = new ResizeObserver(entries => {
  const source = entries[0].target;
  paintCurtain(source);
  for (const entry of entries.slice(1)) paintCurtain(entry.target,source);
});
document.querySelectorAll('.curtain').forEach(canvas => curtains.observe(canvas));
