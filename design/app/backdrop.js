// The slow, silky light behind the glass. Drawn small and stretched, because it is all blur anyway,
// so it costs almost nothing. It flows a little faster while the crew works and stops when nobody is looking.
const FRAG = `precision highp float;
uniform vec2 size; uniform float t; uniform float power;
float hash(vec2 p) { p = fract(p * vec2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x * p.y); }
float noise(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * f * (f * (f * 6. - 15.) + 10.);
  return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y); }
float fbm(vec2 p) { float v = 0., a = .5; for (int i = 0; i < 3; i++) { v += a * noise(p); p = mat2(.8, .6, -.6, .8) * p * 2.03 + 7.1; a *= .38; } return (v / .7622 - .5) * 1.3 + .52; }
void main() {
  vec2 uv = gl_FragCoord.xy / size, p = (uv - .5) * vec2(size.x / size.y, 1.);
  p = mat2(.82, -.57, .57, .82) * p;               // everything drifts along one diagonal
  vec2 s = p * vec2(.8, 1.9);                     // stretched into long folds, like cloth
  vec2 q = vec2(fbm(s + vec2(0, t)), fbm(s + vec2(5.2, 1.3 - t * .7)));
  vec2 r = vec2(fbm(s + 2.1 * q + vec2(1.7, 9.2 + t * .5)), fbm(s + 2.1 * q + vec2(8.3, 2.8)));
  float f = fbm(s + 2.3 * r);
  float fold = smoothstep(.42, .78, f + .28 * (r.x - .5));
  float silk = pow(smoothstep(.34, .74, r.y), 2.);
  vec3 c = mix(vec3(.062, .026, .130), vec3(.170, .066, .350), smoothstep(.2, .7, f));
  c += vec3(.300, .095, .640) * fold * (.55 + .25 * power);
  c += vec3(.060, .110, .480) * silk * .34;
  c += vec3(.640, .110, .400) * pow(smoothstep(.50, .80, q.x), 2.) * .55;     // magenta folds
  c += vec3(.620, .210, .100) * pow(smoothstep(.54, .82, q.y * .6 + r.x * .4), 2.) * .45; // a little ember
  float edge = length((uv - .5) * vec2(1.25, 1.05));
  c *= mix(.72, 1.15, smoothstep(.08, .72, edge)); // darker where the text sits
  c = .92 * c / (1. + c * .5); float l = dot(c, vec3(.3, .59, .11)); c /= 1. + max(0., l - .15) * 5.;                         // no spot gets too bright to read on
  gl_FragColor = vec4(c, 1.);
}`;

export function startBackdrop() {
  const cv = document.createElement('canvas'); cv.className = 'backdrop'; cv.setAttribute('aria-hidden', 'true');
  document.body.prepend(cv);
  // Fine grain on top hides the banding that dark gradients get.
  const g = document.createElement('canvas'); g.width = g.height = 160; const x = g.getContext('2d'), d = x.createImageData(160, 160);
  for (let i = 0; i < d.data.length; i += 4) { d.data[i] = d.data[i + 1] = d.data[i + 2] = Math.random() * 255; d.data[i + 3] = 8; }
  x.putImageData(d, 0, 0);
  const grain = document.createElement('div'); grain.className = 'grain'; grain.style.backgroundImage = `url(${g.toDataURL()})`; cv.after(grain);

  const gl = cv.getContext('webgl', { antialias: false, alpha: false, powerPreference: 'low-power' });
  if (!gl) { cv.remove(); return; } // the CSS gradient behind it stays
  const sh = (type, src) => { const s = gl.createShader(type); gl.shaderSource(s, src); gl.compileShader(s); return s; };
  const pr = gl.createProgram(); gl.attachShader(pr, sh(gl.VERTEX_SHADER, 'attribute vec2 a; void main() { gl_Position = vec4(a, 0., 1.); }')); gl.attachShader(pr, sh(gl.FRAGMENT_SHADER, FRAG)); gl.linkProgram(pr);
  if (!gl.getProgramParameter(pr, gl.LINK_STATUS)) { console.error(gl.getProgramInfoLog(pr)); cv.remove(); return; }
  gl.useProgram(pr); gl.bindBuffer(gl.ARRAY_BUFFER, gl.createBuffer()); gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([-1, -1, 3, -1, -1, 3]), gl.STATIC_DRAW);
  gl.enableVertexAttribArray(0); gl.bindAttribLocation(pr, 0, 'a'); gl.vertexAttribPointer(gl.getAttribLocation(pr, 'a'), 2, gl.FLOAT, false, 0, 0);
  const u = (n) => gl.getUniformLocation(pr, n), size = u('size'), time = u('t'), pow = u('power');
  let t = 40 + Math.random() * 200, power = 0, last = 0, lost = false;
  const fit = () => { cv.width = Math.max(64, Math.round(innerWidth / 7)); cv.height = Math.max(40, Math.round(innerHeight / 7)); gl.viewport(0, 0, cv.width, cv.height); paint(); };
  const paint = () => { if (lost) return; gl.uniform2f(size, cv.width, cv.height); gl.uniform1f(time, t); gl.uniform1f(pow, power); gl.drawArrays(gl.TRIANGLES, 0, 3); };
  cv.addEventListener('webglcontextlost', () => { lost = true; cv.remove(); });
  addEventListener('resize', fit); fit();
  const still = matchMedia('(prefers-reduced-motion: reduce)');
  const loop = (now) => {
    if (lost) return; requestAnimationFrame(loop);
    if (still.matches || now - last < 40) return;    // 25 pictures a second are plenty for something this slow
    const dt = Math.min(now - last, 100) / 1000; last = now;
    power += ((document.body.classList.contains('live') ? 1 : 0) - power) * dt * .8;
    t += dt * (.018 + .026 * power); paint();
  };
  requestAnimationFrame(loop);
}
