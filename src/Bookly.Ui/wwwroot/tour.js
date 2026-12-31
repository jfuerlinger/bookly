// Keeps the spotlight on an element of the page and the explanation beside it.
const gap = 12;
let frame = 0;

export function show(selector, spot, card) {
  hide();
  let target = null;
  let last = '';

  const follow = () => {
    frame = requestAnimationFrame(follow);
    if (selector && !target?.isConnected) {
      // The page may still be loading
      target = document.querySelector(selector);
      if (target) {
        // Only as far as the explanation needs space, so that the rest of the page stays in view
        const { top, bottom } = target.getBoundingClientRect();
        const bar = document.querySelector('.app-bar');
        const covered = getComputedStyle(bar).position === 'sticky' ? bar.offsetHeight : 0;
        const missing = Math.ceil(bottom + 3 * gap + card.offsetHeight - innerHeight) + 1;
        scrollBy({ top: Math.min(Math.max(missing, 0), top - covered - 2 * gap), behavior: 'instant' });
      }
    }
    const box = target?.getBoundingClientRect();
    const view = document.documentElement;
    const state = [box?.left, box?.top, box?.width, box?.height, view.clientWidth, innerHeight, card.offsetWidth, card.offsetHeight].join();
    if (state === last)
      return;
    last = state;
    spot.hidden = !box;
    if (box) {
      Object.assign(spot.style, {
        left: `${box.left - gap / 2}px`, top: `${box.top - gap / 2}px`,
        width: `${box.width + gap}px`, height: `${box.height + gap}px`,
      });
    }
    const { left, top, arrow } = place(box, card.offsetWidth, card.offsetHeight, view.clientWidth, innerHeight);
    Object.assign(card.style, { left: `${left}px`, top: `${top}px` });
    card.toggleAttribute('data-arrow', !!arrow);
    if (arrow) {
      card.dataset.arrow = arrow;
      // At the middle of the element, but never on the round corners of the card
      const [middle, size] = arrow === 'left' ? [box.top + box.height / 2 - top, card.offsetHeight] : [box.left + box.width / 2 - left, card.offsetWidth];
      card.style.setProperty('--arrow', `${Math.max(24, Math.min(middle, size - 44)) - 10}px`);
    }
  };
  follow();
}

export function hide() {
  cancelAnimationFrame(frame);
}

function place(box, width, height, viewWidth, viewHeight) {
  const clamp = (value, size, limit) => Math.max(gap, Math.min(value, limit - size - gap));
  if (!box)
    return { left: (viewWidth - width) / 2, top: (viewHeight - height) / 2 };

  const left = clamp(box.left, width, viewWidth);
  const bottom = viewHeight - height - gap;
  if (box.bottom + 2 * gap <= bottom)
    // On a phone always near the thumb, with the page visible in between
    return { left, top: viewWidth < 768 ? bottom : box.bottom + 2 * gap, arrow: 'top' };
  if (box.right + 2 * gap + width + gap <= viewWidth)
    return { left: box.right + 2 * gap, top: clamp(box.top, height, viewHeight), arrow: 'left' };
  if (box.top - 2 * gap - height >= gap)
    return { left, top: box.top - 2 * gap - height, arrow: 'bottom' };
  return { left, top: bottom };
}
