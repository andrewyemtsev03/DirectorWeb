(() => {
  const bar = document.querySelector('header.bar');
  if (!bar || !window.IntersectionObserver) return;
  const destinations = new Map();
  for (const link of bar.querySelectorAll('#menu a[href^="#"]')) {
    const section = document.getElementById(link.hash.slice(1));
    if (section) destinations.set(section, link);
  }

  // Watch a narrow strip below the sticky header, including after anchor jumps.
  let observer;
  function observeSections() {
    observer?.disconnect();
    const top = Math.min(bar.offsetHeight + 32, innerHeight - 1);
    const bottom = innerHeight - top - 1;
    observer = new IntersectionObserver(entries => {
      for (const entry of entries) {
        const link = destinations.get(entry.target);
        if (entry.isIntersecting) link.setAttribute('aria-current', 'location');
        else link.removeAttribute('aria-current');
      }
    }, { rootMargin: `-${top}px 0px -${bottom}px 0px` });
    for (const section of destinations.keys()) observer.observe(section);
  }
  observeSections();
  window.addEventListener('resize', observeSections);
})();
