/* The phone menu, and pausing the drawn light when it is off screen. */
(() => {
  const button = document.querySelector('.menu-button'), menu = document.getElementById('menu'), bar = document.querySelector('.bar');
  const isOpen = () => button.getAttribute('aria-expanded') === 'true';
  const set = (open) => { button.setAttribute('aria-expanded', open); button.setAttribute('aria-label', open ? 'Close menu' : 'Open menu'); bar.classList.toggle('open', open); };
  button.addEventListener('click', () => set(!isOpen()));
  menu.addEventListener('click', (e) => { if (e.target.closest('a')) set(false); });
  document.addEventListener('keydown', (e) => { if (e.key === 'Escape' && isOpen()) { set(false); button.focus(); } });
  document.addEventListener('pointerdown', (e) => { if (isOpen() && !bar.contains(e.target)) set(false); });
  bar.addEventListener('focusout', (e) => { if (isOpen() && e.relatedTarget && !bar.contains(e.relatedTarget)) set(false); });
  matchMedia('(min-width: 941px)').addEventListener('change', () => set(false));

  const io = new IntersectionObserver((all) => all.forEach((e) => e.target.classList.toggle('seen', e.isIntersecting)), { rootMargin: '0px 0px -15% 0px' });
  document.querySelectorAll('.track, .ringed').forEach((el) => io.observe(el));

  const top = () => bar.classList.toggle('stuck', scrollY > 24);
  addEventListener('scroll', top, { passive: true }); top();
})();

const viewer = document.querySelector('dialog');
const enlarged = viewer.querySelector('img');
const pan = viewer.querySelector('.pan');
document.querySelectorAll('figure').forEach(figure => {
  const img = figure.querySelector('img');
  const button = document.createElement('button');
  button.className = 'zoom';
  button.innerHTML = '<span>Enlarge +</span>';
  button.setAttribute('aria-haspopup','dialog');
  button.setAttribute('aria-label','Enlarge ' + img.alt.split('.')[0]);
  button.addEventListener('click', () => {
    enlarged.src = img.src;
    enlarged.alt = img.alt;
    enlarged.width = Number(img.getAttribute('width')) / (figure.matches('.phone') ? 3 : 2);
    viewer.showModal();
    pan.scrollTo(0,0);
  });
  figure.append(button);
});
viewer.addEventListener('click', event => {
  if (event.target === viewer) viewer.close();
});
