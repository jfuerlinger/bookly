// Position of the device, rounded before it leaves the browser: Bookly only needs the rough area.
const round = value => Math.round(value * 100) / 100;

export function locate() {
  return new Promise(resolve => {
    if (!navigator.geolocation) {
      resolve({ error: 'unsupported' });
      return;
    }
    navigator.geolocation.getCurrentPosition(
      ({ coords }) => resolve({ latitude: round(coords.latitude), longitude: round(coords.longitude) }),
      error => resolve({ error: error.code === error.PERMISSION_DENIED ? 'denied' : 'unavailable' }),
      { timeout: 20000, maximumAge: 600000 });
  });
}
