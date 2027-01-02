// Gives the area behind the cover of a book a faint shade of this cover. The share of the color is set in app.css.
const size = 24;

function averageColor(image) {
  const canvas = new OffscreenCanvas(size, size);
  const context = canvas.getContext('2d', { willReadFrequently: true });
  context.drawImage(image, 0, 0, size, size);
  const { data } = context.getImageData(0, 0, size, size);
  const sum = [0, 0, 0];
  let total = 0;
  for (let i = 0; i < data.length; i += 4) {
    const rgb = data.subarray(i, i + 3);
    // Strong colors count more, otherwise most covers end up as the same brown or gray
    const weight = (Math.max(...rgb) - Math.min(...rgb) + 8) * data[i + 3];
    rgb.forEach((value, channel) => { sum[channel] += value * weight; });
    total += weight;
  }
  return total ? `rgb(${sum.map(value => Math.round(value / total)).join(' ')})` : null;
}

// "load" does not bubble, but it can be captured
document.addEventListener('load', ({ target }) => {
  const stage = target instanceof HTMLImageElement && target.closest('.detail-cover');
  if (!stage) return;
  try {
    const color = averageColor(target);
    if (color) stage.style.setProperty('--tint', color);
  } catch {
    // The neutral area is fine as well
  }
}, true);
