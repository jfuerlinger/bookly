// Copies the value of [data-copy] on click. This has to happen in the browser: Safari refuses the
// clipboard as soon as the answer of the server lies between the tap and the copying.
const timers = new WeakMap();

document.addEventListener('click', async ({ target }) => {
  const button = target.closest?.('[data-copy]');
  if (!button) return;

  let copied = true;
  try {
    await navigator.clipboard.writeText(button.dataset.copy);
  } catch {
    copied = false;
  }
  const status = button.nextElementSibling;
  button.classList.toggle('is-copied', copied);
  status.textContent = copied ? 'Kopiert' : 'Kopieren nicht möglich';
  clearTimeout(timers.get(button));
  timers.set(button, setTimeout(() => {
    button.classList.remove('is-copied');
    status.textContent = '';
  }, 2000));
});
